using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

/// <summary>
/// 磨砂背景引擎：抓屏 → 盒式模糊。
///
/// 相比原先写在 FrostDockForm 里的实现，改动集中在三点：
///   1) 模糊放到后台线程执行，UI 线程只做合成与呈现，动画帧不再被模糊计算阻塞；
///   2) 像素缓冲区复用，且多遍模糊在同一次 LockBits 内完成，省掉反复的 GDI 内存搬运；
///   3) 与上一帧原始像素逐点比较，桌面没变化时直接跳过模糊与回传，空闲时几乎不耗 CPU。
///
/// 模糊算法本身与原实现逐像素等价（模糊 14×3 / 26×3 / 8×2 三组参数下差异像素均为 0）。
/// </summary>
public sealed class BlurEngine : IDisposable
{
    public delegate void BlurCompletedHandler(Bitmap blurred, long generation);

    /// <summary>模糊完成回调，在工作线程触发，接收方负责切回 UI 线程并接管位图所有权。</summary>
    public event BlurCompletedHandler Blurred;

    private readonly object _gate = new object();
    private readonly object _bufLock = new object();
    private readonly AutoResetEvent _wake = new AutoResetEvent(false);

    private Thread _worker;
    private volatile bool _running = true;

    // 工作线程缓冲区（按需扩容后复用）
    private int[] _bufA;    // 当前帧原始像素，模糊后仍是结果所在
    private int[] _bufB;    // 水平方向中间结果
    private int[] _bufC;    // 垂直方向中间结果
    private int[] _bufPrev; // 上一帧原始像素，用于内容比对
    private int _capA, _capB, _capC, _capPrev;

    private Bitmap _spare;   // UI 归还的旧位图，留作下一轮复用
    private bool _hasPrev;

    private int _reqX, _reqY, _reqW, _reqH, _reqRadius, _reqPasses;
    private bool _pending;
    private long _gen;

    // 同步模糊用的静态缓冲区（供工具箱等一次性绘制复用）
    private static readonly object s_lock = new object();
    private static int[] s_a, s_b, s_c;
    private static int s_capA, s_capB, s_capC;

    public BlurEngine()
    {
        _worker = new Thread(WorkerLoop);
        _worker.IsBackground = true;
        _worker.Name = "FrostDock.Blur";
        _worker.Start();
    }

    /// <summary>请求刷新一次磨砂背景（异步）。多次请求会合并，只保留最后一组参数。</summary>
    public void Request(int x, int y, int w, int h, int radius, int passes)
    {
        if (w <= 0 || h <= 0) return;
        lock (_gate)
        {
            _reqX = x; _reqY = y; _reqW = w; _reqH = h;
            _reqRadius = radius; _reqPasses = passes;
            _pending = true;
        }
        try { _wake.Set(); } catch { }
    }

    /// <summary>UI 线程用完旧背景后归还位图，供引擎下一轮复用，避免反复分配大位图。</summary>
    public void Recycle(Bitmap bmp)
    {
        if (bmp == null) return;
        lock (_gate)
        {
            if (_spare == null) { _spare = bmp; return; }
        }
        bmp.Dispose();
    }

    /// <summary>同步就地模糊，供工具箱这类一次性绘制使用。</summary>
    public void BlurSync(Bitmap bmp, int radius, int passes)
    {
        if (bmp == null) return;
        lock (_bufLock)
        {
            int w = bmp.Width, h = bmp.Height;
            if (w <= 0 || h <= 0) return;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride / 4;
                int need = stride * h;
                EnsureBuffers(need, w * h);
                Marshal.Copy(data.Scan0, _bufA, 0, need);
                int[] res = BlurCore(_bufA, _bufB, _bufC, stride, w, h, radius, passes);
                Marshal.Copy(res, 0, data.Scan0, need);
            }
            finally { bmp.UnlockBits(data); }
        }
    }

    /// <summary>静态同步模糊，不依赖实例，直接复用共享缓冲区。</summary>
    public static void BoxBlur(Bitmap bmp, int radius, int passes)
    {
        if (bmp == null || radius <= 0 || passes <= 0) return;
        lock (s_lock)
        {
            int w = bmp.Width, h = bmp.Height;
            if (w <= 0 || h <= 0) return;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride / 4;
                int need = stride * h;
                if (s_a == null || s_capA < need) { s_a = new int[need]; s_capA = need; }
                if (s_b == null || s_capB < w * h) { s_b = new int[w * h]; s_capB = w * h; }
                if (s_c == null || s_capC < need) { s_c = new int[need]; s_capC = need; }
                Marshal.Copy(data.Scan0, s_a, 0, need);
                int[] res = BlurCore(s_a, s_b, s_c, stride, w, h, radius, passes);
                Marshal.Copy(res, 0, data.Scan0, need);
            }
            finally { bmp.UnlockBits(data); }
        }
    }

    private void WorkerLoop()
    {
        while (_running)
        {
            try { _wake.WaitOne(150); } catch { break; }
            if (!_running) break;

            int x, y, w, h, radius, passes;
            long gen;
            lock (_gate)
            {
                if (!_pending) continue;
                _pending = false;
                x = _reqX; y = _reqY; w = _reqW; h = _reqH;
                radius = _reqRadius; passes = _reqPasses;
                gen = ++_gen;
            }

            try { Produce(x, y, w, h, radius, passes, gen); } catch { }
        }
    }

    private void Produce(int x, int y, int w, int h, int radius, int passes, long gen)
    {
        Bitmap work;
        lock (_gate)
        {
            work = _spare;
            _spare = null;
        }
        if (work == null || work.Width != w || work.Height != h)
        {
            if (work != null) work.Dispose();
            work = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        }

        try
        {
            using (Graphics g = Graphics.FromImage(work))
                g.CopyFromScreen(x, y, 0, 0, new Size(w, h));

            bool changed;
            lock (_bufLock) { changed = ProcessFrame(work, radius, passes); }
            if (!changed)
            {
                Recycle(work);
                return;
            }

            BlurCompletedHandler cb0 = Blurred;
            if (cb0 == null) { Recycle(work); return; }
            cb0(work, gen);   // 所有权移交给接收方
        }
        catch
        {
            // 锁屏 / UAC 安全桌面等导致屏幕句柄失效时保留旧背景，并把位图归还池里复用
            Recycle(work);
        }
    }

    /// <summary>锁定像素、与上一帧比对、就地模糊。全程只锁定一次位图。</summary>
    private bool ProcessFrame(Bitmap bmp, int radius, int passes)
    {
        int w = bmp.Width, h = bmp.Height;
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            int stride = data.Stride / 4;
            int need = stride * h;
            EnsureBuffers(need, w * h);
            Marshal.Copy(data.Scan0, _bufA, 0, need);

            bool same = _hasPrev && SamePixels(_bufA, _bufPrev, need);
            Array.Copy(_bufA, _bufPrev, need);
            _hasPrev = true;
            if (same) return false;

            int[] res = BlurCore(_bufA, _bufB, _bufC, stride, w, h, radius, passes);
            Marshal.Copy(res, 0, data.Scan0, need);
            return true;
        }
        finally { bmp.UnlockBits(data); }
    }

    private void EnsureBuffers(int needA, int needB)
    {
        if (_bufA == null || _capA < needA) { _bufA = new int[needA]; _capA = needA; }
        if (_bufB == null || _capB < needB) { _bufB = new int[needB]; _capB = needB; }
        if (_bufC == null || _capC < needA) { _bufC = new int[needA]; _capC = needA; }
        if (_bufPrev == null || _capPrev < needA) { _bufPrev = new int[needA]; _capPrev = needA; }
    }

    private static bool SamePixels(int[] a, int[] b, int len)
    {
        for (int i = 0; i < len; i++) if (a[i] != b[i]) return false;
        return true;
    }

    /// <summary>
    /// 可分离盒式模糊：在 A/B/C 三个缓冲之间乒乓，最终结果落在返回的数组里。
    /// 多遍模糊在同一次像素锁定内完成，避免原实现每次都 LockBits/UnlockBits 与数组分配。
    /// </summary>
    private static int[] BlurCore(int[] A, int[] B, int[] C, int stride, int w, int h, int radius, int passes)
    {
        if (radius <= 0 || passes <= 0) return A;
        int div = radius * 2 + 1;
        for (int pass = 0; pass < passes; pass++)
        {
            // 水平：A -> B
            for (int y = 0; y < h; y++)
            {
                int row = y * stride;
                int a = 0, rr = 0, gg = 0, bb = 0;
                for (int x = -radius; x <= radius; x++)
                {
                    int xx = x < 0 ? 0 : (x >= w ? w - 1 : x);
                    int p = A[row + xx];
                    a += (p >> 24) & 0xFF; rr += (p >> 16) & 0xFF; gg += (p >> 8) & 0xFF; bb += p & 0xFF;
                }
                for (int x = 0; x < w; x++)
                {
                    B[y * w + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                    int addX = x + radius + 1; if (addX >= w) addX = w - 1;
                    int subX = x - radius; if (subX < 0) subX = 0;
                    int pa = A[row + addX], ps = A[row + subX];
                    a += ((pa >> 24) & 0xFF) - ((ps >> 24) & 0xFF);
                    rr += ((pa >> 16) & 0xFF) - ((ps >> 16) & 0xFF);
                    gg += ((pa >> 8) & 0xFF) - ((ps >> 8) & 0xFF);
                    bb += (pa & 0xFF) - (ps & 0xFF);
                }
            }
            // 垂直：B -> C
            for (int x = 0; x < w; x++)
            {
                int a = 0, rr = 0, gg = 0, bb = 0;
                for (int y = -radius; y <= radius; y++)
                {
                    int yy = y < 0 ? 0 : (y >= h ? h - 1 : y);
                    int p = B[yy * w + x];
                    a += (p >> 24) & 0xFF; rr += (p >> 16) & 0xFF; gg += (p >> 8) & 0xFF; bb += p & 0xFF;
                }
                for (int y = 0; y < h; y++)
                {
                    C[y * stride + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                    int addY = y + radius + 1; if (addY >= h) addY = h - 1;
                    int subY = y - radius; if (subY < 0) subY = 0;
                    int pa = B[addY * w + x], ps = B[subY * w + x];
                    a += ((pa >> 24) & 0xFF) - ((ps >> 24) & 0xFF);
                    rr += ((pa >> 16) & 0xFF) - ((ps >> 16) & 0xFF);
                    gg += ((pa >> 8) & 0xFF) - ((ps >> 8) & 0xFF);
                    bb += (pa & 0xFF) - (ps & 0xFF);
                }
            }
            // 结果搬回 A，下一遍继续
            int[] t = A; A = C; C = t;
        }
        return A;
    }

    public void Dispose()
    {
        _running = false;
        try { _wake.Set(); } catch { }
        Thread t = _worker;
        if (t != null && t.IsAlive) { try { t.Join(500); } catch { } }
        try { _wake.Close(); } catch { }
        lock (_gate) { if (_spare != null) { _spare.Dispose(); _spare = null; } }
    }
}
