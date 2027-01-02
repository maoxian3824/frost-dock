using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

public class MonitorWidgetForm : Form
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
    [StructLayout(LayoutKind.Sequential)] private struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    [StructLayout(LayoutKind.Sequential)] private struct FILETIME { public uint dwLow, dwHigh; }

    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, uint dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int X, int Y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] private static extern void CopyMemory(IntPtr dest, IntPtr src, int count);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

    private const int LW = 210, LH = 190;
    private int W = 210, H = 190;
    private float uiScale = 1f;
    private int lastDpi = 96;

    private Timer renderTimer, bgTimer, sampleTimer;
    private bool hiddenByFullScreen = false, manualHidden = false, hideOnMaximized = false;

    private readonly object bgLock = new object();
    private Bitmap bgCache;
    private int[] bgPrev, bgBuf1, bgBuf2;
    private bool bgBusy = false, bgAgain = false;
    private int lastBgRequestTick = 0;

    private Bitmap canvas;
    private int lastCanvasW, lastCanvasH;
    private IntPtr dibScreenDc = IntPtr.Zero, dibMemDc = IntPtr.Zero, dibBitmap = IntPtr.Zero, dibOldObj = IntPtr.Zero, dibBits = IntPtr.Zero;
    private int dibW = 0, dibH = 0;

    private readonly object dataLock = new object();
    private double cpuPct = 0, memPct = 0, memUsedGb = 0, memTotalGb = 0;
    private double netDownBps = 0, netUpBps = 0;
    private readonly List<double> cpuHist = new List<double>();
    private ulong prevIdle, prevKernel, prevUser;
    private bool hasPrevCpu = false;
    private long prevRx = 0, prevTx = 0;
    private bool hasPrevNet = false;
    private bool sampleBusy = false;

    private Font fontTitle = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
    private Font fontLabel = new Font("Microsoft YaHei UI", 8.5f);
    private Font fontBig = new Font("Segoe UI", 23f, FontStyle.Bold);
    private Font fontNet = new Font("Segoe UI", 9.5f, FontStyle.Bold);

    private Brush brushMain, brushSub, brushAccent, brushBlue, brushGreen, brushRecess, brushHistBg;
    private Pen penCpuLine, penGrid;

    private int themeMode = 0;
    private bool isLight = false, isTopMost = true, lockPos = false;
    private bool isDragging = false;
    private Point dragOffset;

    private ContextMenuStrip menu = new ContextMenuStrip();

    public MonitorWidgetForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Width = W; Height = H;
        DoubleBuffered = true;
        Font = new Font("Microsoft YaHei UI", 9f);
        Text = "FrostMonitorWidget";
        uiScale = GetDpiScale();
        W = (int)Math.Round(LW * uiScale);
        H = (int)Math.Round(LH * uiScale);

        LoadSettings();
        TopMost = isTopMost;
        isLight = ComputeLight();

        menu.RenderMode = ToolStripRenderMode.System;
        BuildMenu();

        renderTimer = new Timer { Interval = 500 };
        renderTimer.Tick += delegate { RenderFrame(); };
        renderTimer.Start();

        bgTimer = new Timer { Interval = 1500 };
        bgTimer.Tick += delegate { RequestBackground(false); };
        bgTimer.Start();

        sampleTimer = new Timer { Interval = 1000 };
        sampleTimer.Tick += delegate { SampleMetricsAsync(); };
        sampleTimer.Start();
        SampleMetricsAsync();
    }

    private void BuildMenu()
    {
        AddWidgetGroupMenu(menu);

        ToolStripMenuItem mAuto = new ToolStripMenuItem("主题：跟随系统");
        ToolStripMenuItem mLight = new ToolStripMenuItem("主题：浅色");
        ToolStripMenuItem mDark = new ToolStripMenuItem("主题：深色");
        mAuto.Click += delegate { SetTheme(0); };
        mLight.Click += delegate { SetTheme(1); };
        mDark.Click += delegate { SetTheme(2); };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(mAuto); menu.Items.Add(mLight); menu.Items.Add(mDark);

        ToolStripMenuItem topItem = new ToolStripMenuItem("总在最前显示");
        topItem.Click += delegate
        {
            isTopMost = !isTopMost;
            TopMost = isTopMost;
            SetWindowPos(Handle, isTopMost ? (IntPtr)(-1) : (IntPtr)(-2), Left, Top, Width, Height, 0x0013);
            SaveSettings();
        };

        ToolStripMenuItem lockItem = new ToolStripMenuItem("锁定位置（禁止拖动）");
        lockItem.Click += delegate { lockPos = !lockPos; SaveSettings(); };

        ToolStripMenuItem autoStartItem = new ToolStripMenuItem("开机自动启动");
        autoStartItem.Click += delegate { ToggleAutoStart(); };

        menu.Items.Add(topItem); menu.Items.Add(lockItem); menu.Items.Add(autoStartItem);
        menu.Items.Add("移到右上角", null, delegate
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            SetWindowPos(Handle, IntPtr.Zero, wa.Right - Width - (int)(24 * uiScale), wa.Top + (int)(20 * uiScale), Width, Height, 0x0040);
            RequestBackground(true);
            RenderFrame();
            SaveSettings();
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出性能小组件", null, delegate { Close(); });

        menu.Opening += delegate
        {
            mAuto.Checked = themeMode == 0; mLight.Checked = themeMode == 1; mDark.Checked = themeMode == 2;
            topItem.Checked = isTopMost; lockItem.Checked = lockPos;
            autoStartItem.Checked = IsAutoStartEnabled();
            RefreshWidgetMenuChecks();
        };
    }

    private static readonly string[] WTitles = { "FrostClockWidget", "FrostMonitorWidget", "FrostWeatherWidget", "FrostTodoWidget" };
    private static readonly string[] WNames = { "时钟小组件", "性能监控小组件", "天气小组件", "待办清单小组件" };
    private static readonly string[] WExes = { "ClockWidget.exe", "MonitorWidget.exe", "WeatherWidget.exe", "TodoWidget.exe" };
    private ToolStripMenuItem[] wItems;

    private void AddWidgetGroupMenu(ContextMenuStrip target)
    {
        ToolStripMenuItem root = new ToolStripMenuItem("小组件");
        wItems = new ToolStripMenuItem[4];
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            wItems[i] = new ToolStripMenuItem(WNames[i]);
            wItems[i].Click += delegate { ToggleSiblingWidget(idx); };
            root.DropDownItems.Add(wItems[i]);
        }
        target.Items.Add(root);
        target.Items.Add("一键开启全部小组件", null, delegate { OpenAllWidgets(); });
    }

    private void RefreshWidgetMenuChecks()
    {
        if (wItems == null) return;
        for (int i = 0; i < 4; i++)
        {
            IntPtr h = FindWindow(null, WTitles[i]);
            wItems[i].Checked = (h != IntPtr.Zero && IsWindowVisible(h));
        }
    }

    internal static void ToggleSiblingWidget(int idx)
    {
        IntPtr h = FindWindow(null, WTitles[idx]);
        if (h == IntPtr.Zero)
        {
            string exe = FindSiblingExe(WExes[idx]);
            if (exe != null) { try { Process.Start(exe); } catch { } }
            return;
        }
        bool vis = IsWindowVisible(h);
        PostMessage(h, 0x8063, new IntPtr(vis ? 1 : 0), IntPtr.Zero);
    }

    internal static void OpenAllWidgets()
    {
        for (int i = 0; i < 4; i++)
        {
            IntPtr h = FindWindow(null, WTitles[i]);
            if (h == IntPtr.Zero)
            {
                string exe = FindSiblingExe(WExes[i]);
                if (exe != null) { try { Process.Start(exe); } catch { } }
            }
            else if (!IsWindowVisible(h))
            {
                PostMessage(h, 0x8063, IntPtr.Zero, IntPtr.Zero);
            }
        }
    }

    private static string FindSiblingExe(string exeName)
    {
        try
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            string p1 = Path.Combine(dir, exeName);
            if (File.Exists(p1)) return p1;
            string parent = Directory.GetParent(dir) != null ? Directory.GetParent(dir).FullName : null;
            if (parent != null)
            {
                string p2 = Path.Combine(parent, exeName);
                if (File.Exists(p2)) return p2;
                foreach (string sub in Directory.GetDirectories(parent))
                {
                    string p3 = Path.Combine(sub, exeName);
                    if (File.Exists(p3)) return p3;
                }
            }
        }
        catch { }
        return null;
    }

    private string AutoStartRunName() { return "FrostMonitorWidget"; }
    private bool IsAutoStartEnabled()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
            {
                if (k == null) return false;
                object v = k.GetValue(AutoStartRunName());
                return v != null && v.ToString().IndexOf(Path.GetFileName(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        catch { return false; }
    }
    private void ToggleAutoStart()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                if (k == null) return;
                if (IsAutoStartEnabled()) k.DeleteValue(AutoStartRunName(), false);
                else k.SetValue(AutoStartRunName(), "\"" + Application.ExecutablePath + "\"");
            }
        }
        catch { }
    }

    private void SetTheme(int m)
    {
        themeMode = m;
        bool nl = ComputeLight();
        if (nl != isLight) { isLight = nl; RequestBackground(true); }
        RenderFrame();
        SaveSettings();
    }

    private bool ComputeLight()
    {
        if (themeMode == 1) return true;
        if (themeMode == 2) return false;
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                if (key != null && key.GetValue("AppsUseLightTheme") is int) return (int)key.GetValue("AppsUseLightTheme") == 1;
            }
        }
        catch { }
        return false;
    }

    private void SampleMetricsAsync()
    {
        if (sampleBusy) return;
        sampleBusy = true;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                FILETIME idle, kernel, user;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    ulong i = ((ulong)idle.dwHigh << 32) | idle.dwLow;
                    ulong k = ((ulong)kernel.dwHigh << 32) | kernel.dwLow;
                    ulong u = ((ulong)user.dwHigh << 32) | user.dwLow;
                    lock (dataLock)
                    {
                        if (hasPrevCpu)
                        {
                            ulong dk = k - prevKernel, du = u - prevUser, di = i - prevIdle;
                            double tot = (double)(dk + du);
                            if (tot > 0) cpuPct = Math.Max(0, Math.Min(100, (tot - di) * 100.0 / tot));
                        }
                        prevIdle = i; prevKernel = k; prevUser = u; hasPrevCpu = true;
                    }
                }

                MEMORYSTATUSEX ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref ms))
                    lock (dataLock)
                    {
                        memPct = ms.dwMemoryLoad;
                        memTotalGb = ms.ullTotalPhys / (1024.0 * 1024 * 1024);
                        memUsedGb = (ms.ullTotalPhys - ms.ullAvailPhys) / (1024.0 * 1024 * 1024);
                    }

                long rx = 0, tx = 0;
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    try
                    {
                        IPv4InterfaceStatistics st = ni.GetIPv4Statistics();
                        rx += st.BytesReceived; tx += st.BytesSent;
                    }
                    catch { }
                }
                lock (dataLock)
                {
                    if (hasPrevNet)
                    {
                        netDownBps = Math.Max(0, rx - prevRx);
                        netUpBps = Math.Max(0, tx - prevTx);
                    }
                    prevRx = rx; prevTx = tx; hasPrevNet = true;
                    cpuHist.Add(cpuPct);
                    while (cpuHist.Count > 60) cpuHist.RemoveAt(0);
                }
            }
            catch { }
            finally { sampleBusy = false; }
        });
    }

    private static string FormatBps(double bps)
    {
        if (bps >= 1024 * 1024) return (bps / (1024.0 * 1024)).ToString("0.0") + " MB/s";
        return (bps / 1024.0).ToString("0") + " KB/s";
    }

    private void EnsureBrushes()
    {
        if (brushMain != null && brushIsLight == isLight) return;
        if (brushMain != null) DisposeBrushes();
        brushIsLight = isLight;
        Color main = isLight ? Color.FromArgb(25, 28, 36) : Color.FromArgb(245, 247, 252);
        Color sub = isLight ? Color.FromArgb(105, 110, 122) : Color.FromArgb(176, 182, 196);
        Color accent = Color.FromArgb(255, 132, 0);
        brushMain = new SolidBrush(main);
        brushSub = new SolidBrush(sub);
        brushAccent = new SolidBrush(accent);
        brushBlue = new SolidBrush(isLight ? Color.FromArgb(25, 125, 210) : Color.FromArgb(88, 196, 255));
        brushGreen = new SolidBrush(isLight ? Color.FromArgb(30, 150, 90) : Color.FromArgb(80, 220, 150));
        brushRecess = new SolidBrush(isLight ? Color.FromArgb(120, 220, 228, 238) : Color.FromArgb(110, 12, 13, 18));
        brushHistBg = new SolidBrush(Color.FromArgb(52, accent));

        penCpuLine = new Pen(accent, 2f);
        penCpuLine.StartCap = penCpuLine.EndCap = LineCap.Round;
        penGrid = new Pen(isLight ? Color.FromArgb(35, 30, 40, 55) : Color.FromArgb(35, 255, 255, 255), 1f);
        penGrid.DashStyle = DashStyle.Dash;
    }
    private bool brushIsLight;

    private void DisposeBrushes()
    {
        Brush[] bs = { brushMain, brushSub, brushAccent, brushBlue, brushGreen, brushRecess, brushHistBg };
        foreach (Brush b in bs) if (b != null) b.Dispose();
        if (penCpuLine != null) penCpuLine.Dispose();
        if (penGrid != null) penGrid.Dispose();
        brushMain = null;
    }

    private void RenderFrame()
    {
        if (!IsHandleCreated || (hiddenByFullScreen && !IsWindowVisible(Handle))) return;
        EnsureBrushes();

        Bitmap bg;
        lock (bgLock) bg = bgCache;
        if (bg == null) RequestBackground(true);

        if (canvas == null || lastCanvasW != W || lastCanvasH != H)
        {
            if (canvas != null) canvas.Dispose();
            canvas = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            lastCanvasW = W; lastCanvasH = H;
        }

        double cPct, mPct, mUsed, mTot, nDown, nUp;
        double[] hist;
        lock (dataLock)
        {
            cPct = cpuPct; mPct = memPct; mUsed = memUsedGb; mTot = memTotalGb; nDown = netDownBps; nUp = netUpBps;
            hist = cpuHist.ToArray();
        }

        using (Graphics g = Graphics.FromImage(canvas))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            using (GraphicsPath cardPath = RoundPath(new RectangleF(0, 0, W, H), 26 * uiScale))
            {
                g.SetClip(cardPath);
                if (bg != null) g.DrawImage(bg, 0, 0, W, H);
                Color tint = isLight ? Color.FromArgb(140, 246, 248, 252) : Color.FromArgb(136, 24, 25, 32);
                using (Brush tb = new SolidBrush(tint)) g.FillRectangle(tb, 0, 0, W, H);
                using (Pen bp = new Pen(isLight ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(58, 255, 255, 255), 1.2f * uiScale))
                    g.DrawPath(bp, cardPath);
                g.ResetClip();
            }

            g.ScaleTransform(uiScale, uiScale);
            using (StringFormat sfL = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            using (StringFormat sfR = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("系统状态", fontTitle, brushSub, new RectangleF(15, 10, 100, 22), sfL);
                g.FillEllipse(brushGreen, LW - 24, 18, 7, 7);

                g.DrawString("CPU", fontLabel, brushSub, new RectangleF(15, 32, 60, 20), sfL);
                g.DrawString(Math.Round(cPct).ToString() + "%", fontBig, brushMain, new RectangleF(13, 50, 92, 38), sfL);

                g.DrawString(string.Format("内存 {0:0.0}/{1:0}G", mUsed, mTot), fontLabel, brushSub, new RectangleF(110, 32, 85, 20), sfL);
                g.DrawString(Math.Round(mPct).ToString() + "%", fontBig, brushMain, new RectangleF(108, 50, 90, 38), sfL);

                RectangleF box = new RectangleF(14, 92, LW - 28, 50);
                using (GraphicsPath bp = RoundPath(box, 9f))
                {
                    g.SetClip(bp);
                    g.FillRectangle(brushRecess, box);
                    g.DrawLine(penGrid, box.Left, box.Top + box.Height * 0.5f, box.Right, box.Top + box.Height * 0.5f);

                    if (hist.Length >= 2)
                    {
                        PointF[] pts = new PointF[hist.Length];
                        for (int i = 0; i < hist.Length; i++)
                        {
                            float x = box.Right - 5 - (hist.Length - 1 - i) * (box.Width - 10) / 59f;
                            float y = box.Bottom - 4 - (float)(Math.Min(100, hist[i]) / 100.0) * (box.Height - 10);
                            pts[i] = new PointF(x, y);
                        }
                        using (GraphicsPath curve = new GraphicsPath())
                        {
                            curve.AddCurve(pts, 0.3f);
                            using (Pen linePen = new Pen(Color.FromArgb(255, 140, 30), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                g.DrawPath(linePen, curve);

                            GraphicsPath fillP = (GraphicsPath)curve.Clone();
                            fillP.AddLine(pts[pts.Length - 1].X, box.Bottom, pts[0].X, box.Bottom);
                            fillP.CloseFigure();
                            using (LinearGradientBrush fb = new LinearGradientBrush(new PointF(0, box.Top), new PointF(0, box.Bottom), Color.FromArgb(85, 255, 140, 30), Color.FromArgb(5, 255, 140, 30)))
                                g.FillPath(fb, fillP);
                        }
                        PointF lastPt = pts[pts.Length - 1];
                        g.FillEllipse(brushAccent, lastPt.X - 2.8f, lastPt.Y - 2.8f, 5.6f, 5.6f);
                    }
                    g.ResetClip();
                }

                using (StringFormat sfNL = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("↓ " + FormatBps(nDown), fontNet, brushBlue, new RectangleF(16, 149, 95, 24), sfNL);
                    g.DrawString("↑ " + FormatBps(nUp), fontNet, brushAccent, new RectangleF(112, 149, 85, 24), sfNL);
                }
            }
        }
        Push(canvas);
    }

    private static GraphicsPath RoundPath(RectangleF r, float radius)
    {
        float d = radius * 2;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private static bool IsFullScreenAppActive(IntPtr ownHwnd)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == ownHwnd || !IsWindowVisible(fg) || IsIconic(fg)) return false;
        StringBuilder cls = new StringBuilder(128);
        GetClassName(fg, cls, cls.Capacity);
        string c = cls.ToString();
        if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return false;
        RECT r;
        if (!GetWindowRect(fg, out r)) return false;
        IntPtr mon = MonitorFromWindow(fg, 1);
        MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
        if (!GetMonitorInfo(mon, ref mi)) return false;
        return r.Left <= mi.rcMonitor.Left + 2 && r.Top <= mi.rcMonitor.Top + 2 && r.Right >= mi.rcMonitor.Right - 2 && r.Bottom >= mi.rcMonitor.Bottom - 2;
    }

    private static bool IsMaximizedNormalApp()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || !IsWindowVisible(fg) || IsIconic(fg) || !IsZoomed(fg)) return false;
        StringBuilder cls = new StringBuilder(128);
        GetClassName(fg, cls, cls.Capacity);
        string c = cls.ToString();
        return !(c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd");
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }

    private void CheckFullScreenAutoHide()
    {
        if (!IsHandleCreated) return;
        try
        {
            IntPtr fg = GetForegroundWindow();
            bool full = IsFullScreenAppActive(Handle);
            hiddenByFullScreen = full || (hideOnMaximized && IsMaximizedNormalApp());
            SyncVisibility();
        }
        catch { }
    }

    private void SyncVisibility()
    {
        if (!IsHandleCreated) return;
        try
        {
            bool shouldShow = !(hiddenByFullScreen || manualHidden);
            bool vis = IsWindowVisible(Handle);
            if (shouldShow && !vis)
            {
                ShowWindow(Handle, 4);
                SetWindowPos(Handle, isTopMost ? new IntPtr(-1) : new IntPtr(-2), Left, Top, Width, Height, 0x0013);
                RequestBackground(true);
                RenderFrame();
            }
            else if (!shouldShow && vis) ShowWindow(Handle, 0);
        }
        catch { }
    }

    private Timer fullTimer;
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        fullTimer = new Timer { Interval = 500 };
        fullTimer.Tick += delegate { CheckFullScreenAutoHide(); };
        fullTimer.Start();
        try { SetWindowDisplayAffinity(Handle, 0x0); } catch { }
        lastDpi = (int)(GetDpiScale() * 96);
        RequestBackground(true);
        RenderFrame();
        SaveSettings();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x8063)
        {
            manualHidden = (m.WParam.ToInt32() != 0);
            SyncVisibility();
            return;
        }
        base.WndProc(ref m);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { SetWindowDisplayAffinity(Handle, 0x0); } catch { }
    }

    protected override void OnPaint(PaintEventArgs e) { }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) { isDragging = !lockPos; dragOffset = new Point(e.X, e.Y); }
        else if (e.Button == MouseButtons.Right) menu.Show(this, e.Location);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (isDragging && !lockPos)
        {
            Point sp = PointToScreen(new Point(e.X, e.Y));
            SetWindowPos(Handle, IntPtr.Zero, sp.X - dragOffset.X, sp.Y - dragOffset.Y, Width, Height, 0x0040);
            RenderFrame();
            RequestBackground(false);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (isDragging && e.Button == MouseButtons.Left)
        {
            isDragging = false;
            RequestBackground(true);
            RenderFrame();
            SaveSettings();
        }
    }

    private string SettingsPath() { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "monitor_settings.ini"); }

    private void LoadSettings()
    {
        try
        {
            string p = SettingsPath();
            bool hasX = false, hasY = false;
            int x = 0, y = 0;
            if (File.Exists(p))
                foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    int v; int.TryParse(line.Substring(eq + 1).Trim(), out v);
                    switch (k)
                    {
                        case "x": x = v; hasX = true; break;
                        case "y": y = v; hasY = true; break;
                        case "themeMode": themeMode = Math.Max(0, Math.Min(2, v)); break;
                        case "topmost": isTopMost = (v != 0); break;
                        case "lockPos": lockPos = (v != 0); break;
                        case "hidemax": hideOnMaximized = (v != 0); break;
                    }
                }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (!hasX || !hasY) { x = wa.Right - W - (int)(24 * uiScale); y = wa.Top + (int)(20 * uiScale); }
            Left = x; Top = y;
        }
        catch
        {
            Left = 40; Top = 40;
        }
    }

    private void SaveSettings()
    {
        try
        {
            string s = string.Format("x={0}\ny={1}\nthemeMode={2}\ntopmost={3}\nlockPos={4}\nhidemax={5}\n",
                Left, Top, themeMode, isTopMost ? 1 : 0, lockPos ? 1 : 0, hideOnMaximized ? 1 : 0);
            File.WriteAllText(SettingsPath(), s, Encoding.UTF8);
        }
        catch { }
    }

    private float GetDpiScale()
    {
        try { using (Graphics g = CreateGraphics()) { float d = g.DpiX / 96f; return d > 0.5f ? d : 1f; } }
        catch { return 1f; }
    }

    private void RequestBackground(bool force)
    {
        if (!IsHandleCreated || hiddenByFullScreen || manualHidden || !IsWindowVisible(Handle)) return;
        if (!force)
        {
            int nowTick = Environment.TickCount;
            if (nowTick - lastBgRequestTick < 400) return;
        }
        lastBgRequestTick = Environment.TickCount;
        lock (bgLock)
        {
            if (bgBusy) { bgAgain = true; return; }
            bgBusy = true;
        }
        int rx = Left, ry = Top, rw = W, rh = H;
        int rad = Math.Max(4, (int)Math.Round(10 * uiScale));
        ThreadPool.QueueUserWorkItem(delegate { BackgroundWorkerProc(rx, ry, rw, rh, rad); });
    }

    private void BackgroundWorkerProc(int rx, int ry, int rw, int rh, int rad)
    {
        try
        {
            while (true)
            {
                Bitmap result = CaptureAndBlur(rx, ry, rw, rh, rad);
                lock (bgLock)
                {
                    if (result != null)
                    {
                        Bitmap old = bgCache;
                        bgCache = result;
                        if (old != null && IsHandleCreated)
                        {
                            try { BeginInvoke(new Action<Bitmap>(DisposeBitmapSafe), old); } catch { old.Dispose(); }
                        }
                        else if (old != null) old.Dispose();
                        try { BeginInvoke(new Action(RenderFrame)); } catch { }
                    }
                    if (bgAgain) bgAgain = false;
                    else { bgBusy = false; return; }
                }
            }
        }
        catch { lock (bgLock) { bgBusy = false; bgAgain = false; } }
    }

    private void DisposeBitmapSafe(Bitmap b) { if (b != null) b.Dispose(); }

    private Bitmap CaptureAndBlur(int x, int y, int w, int h, int radius)
    {
        if (w <= 0 || h <= 0) return null;
        Bitmap raw = null;
        try
        {
            raw = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(raw)) g.CopyFromScreen(x, y, 0, 0, new Size(w, h));
            BitmapData bd = raw.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int stride = bd.Stride / 4;
            try
            {
                int count = w * h;
                if (bgPrev == null || bgPrev.Length != count) { bgPrev = new int[count]; bgBuf1 = new int[count]; bgBuf2 = new int[count]; }
                int[] a = bgBuf1;
                if (stride == w) Marshal.Copy(bd.Scan0, a, 0, count);
                else for (int r = 0; r < h; r++) Marshal.Copy(IntPtr.Add(bd.Scan0, r * stride * 4), a, r * w, w);
                bool same = SamePixels(a, bgPrev, count);
                if (!same)
                {
                    Array.Copy(a, bgPrev, count);
                    BoxBlurBuffer(a, bgBuf2, w, h, radius, 2);
                    if (stride == w) Marshal.Copy(a, 0, bd.Scan0, count);
                    else for (int r = 0; r < h; r++) Marshal.Copy(a, r * w, IntPtr.Add(bd.Scan0, r * stride * 4), w);
                }
                else
                {
                    raw.UnlockBits(bd);
                    raw.Dispose();
                    return null;
                }
            }
            finally { if (raw != null) raw.UnlockBits(bd); }
            return raw;
        }
        catch { if (raw != null) raw.Dispose(); return null; }
    }

    private static bool SamePixels(int[] a, int[] b, int len)
    {
        for (int i = 0; i < len; i++) if (a[i] != b[i]) return false;
        return true;
    }

    private static void BoxBlurBuffer(int[] A, int[] B, int w, int h, int radius, int passes)
    {
        if (radius <= 0 || passes <= 0) return;
        int div = radius * 2 + 1;
        for (int pass = 0; pass < passes; pass++)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w, a = 0, rr = 0, gg = 0, bb = 0;
                for (int x = -radius; x <= radius; x++)
                {
                    int xx = Math.Min(w - 1, Math.Max(0, x));
                    int p = A[row + xx];
                    a += (p >> 24) & 255; rr += (p >> 16) & 255; gg += (p >> 8) & 255; bb += p & 255;
                }
                for (int x = 0; x < w; x++)
                {
                    B[row + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                    int ax = Math.Min(w - 1, x + radius + 1), sx = Math.Max(0, x - radius);
                    int pa = A[row + ax], ps = A[row + sx];
                    a += ((pa >> 24) & 255) - ((ps >> 24) & 255); rr += ((pa >> 16) & 255) - ((ps >> 16) & 255);
                    gg += ((pa >> 8) & 255) - ((ps >> 8) & 255); bb += (pa & 255) - (ps & 255);
                }
            }
            for (int x = 0; x < w; x++)
            {
                int a = 0, rr = 0, gg = 0, bb = 0;
                for (int y = -radius; y <= radius; y++)
                {
                    int yy = Math.Min(h - 1, Math.Max(0, y));
                    int p = B[yy * w + x];
                    a += (p >> 24) & 255; rr += (p >> 16) & 255; gg += (p >> 8) & 255; bb += p & 255;
                }
                for (int y = 0; y < h; y++)
                {
                    A[y * w + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                    int ay = Math.Min(h - 1, y + radius + 1), sy = Math.Max(0, y - radius);
                    int pa = B[ay * w + x], ps = B[sy * w + x];
                    a += ((pa >> 24) & 255) - ((ps >> 24) & 255); rr += ((pa >> 16) & 255) - ((ps >> 16) & 255);
                    gg += ((pa >> 8) & 255) - ((ps >> 8) & 255); bb += (pa & 255) - (ps & 255);
                }
            }
        }
    }

    private void Push(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        if (dibMemDc == IntPtr.Zero || dibW != w || dibH != h)
        {
            ReleaseDib();
            dibScreenDc = GetDC(IntPtr.Zero);
            dibMemDc = CreateCompatibleDC(dibScreenDc);
            BITMAPINFOHEADER bmi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            dibBitmap = CreateDIBSection(dibScreenDc, ref bmi, 0, out dibBits, IntPtr.Zero, 0);
            if (dibBitmap == IntPtr.Zero || dibBits == IntPtr.Zero) { ReleaseDib(); return; }
            dibOldObj = SelectObject(dibMemDc, dibBitmap);
            dibW = w; dibH = h;
        }
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        int rowBytes = w * 4;
        if (bd.Stride == rowBytes) CopyMemory(dibBits, bd.Scan0, rowBytes * h);
        else for (int r = 0; r < h; r++) CopyMemory(IntPtr.Add(dibBits, r * rowBytes), IntPtr.Add(bd.Scan0, r * bd.Stride), rowBytes);
        bmp.UnlockBits(bd);
        POINT dst = new POINT { X = Left, Y = Top }, src = new POINT();
        SIZE sz = new SIZE { cx = w, cy = h };
        BLENDFUNCTION bl = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        UpdateLayeredWindow(Handle, dibScreenDc, ref dst, ref sz, dibMemDc, ref src, 0, ref bl, 2);
    }

    private void ReleaseDib()
    {
        if (dibMemDc != IntPtr.Zero && dibOldObj != IntPtr.Zero) { SelectObject(dibMemDc, dibOldObj); dibOldObj = IntPtr.Zero; }
        if (dibBitmap != IntPtr.Zero) { DeleteObject(dibBitmap); dibBitmap = IntPtr.Zero; }
        if (dibMemDc != IntPtr.Zero) { DeleteDC(dibMemDc); dibMemDc = IntPtr.Zero; }
        if (dibScreenDc != IntPtr.Zero) { ReleaseDC(IntPtr.Zero, dibScreenDc); dibScreenDc = IntPtr.Zero; }
        dibBits = IntPtr.Zero; dibW = dibH = 0;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveSettings();
        renderTimer.Stop(); bgTimer.Stop(); sampleTimer.Stop();
        if (fullTimer != null) fullTimer.Stop();
        lock (bgLock) { if (bgCache != null) { bgCache.Dispose(); bgCache = null; } }
        if (canvas != null) canvas.Dispose();
        ReleaseDib();
        DisposeBrushes();
        fontTitle.Dispose(); fontLabel.Dispose(); fontBig.Dispose(); fontNet.Dispose();
        base.OnFormClosing(e);
    }

    [STAThread]
    public static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MonitorWidgetForm());
    }
}
