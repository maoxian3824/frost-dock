using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

public class ClockWidgetForm : Form
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }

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
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }

    private const int LW = 196;
    private const int LH = 196;
    private int W = 196;
    private int H = 196;
    private float uiScale = 1f;
    private Rectangle lastWa = Rectangle.Empty;
    private int lastDpi = 96;

    private Timer renderTimer;
    private Timer bgTimer;
    private Timer themeTimer;
    private Timer fullTimer;
    private bool hiddenByFullScreen = false;
    private bool manualHidden = false;
    private bool hideOnMaximized = false;
    private Bitmap bgCache;

    private bool isDragging = false;
    private Point dragOffset;

    private int style = 0;      // 0 模拟表盘, 1 数字时钟
    private int themeMode = 0;  // 0 跟随系统, 1 浅色, 2 深色
    private bool isLight = false;
    private bool isTopMost = true;

    private ContextMenuStrip menu = new ContextMenuStrip();

    public ClockWidgetForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Width = W;
        Height = H;
        DoubleBuffered = true;
        Font = new Font("Microsoft YaHei UI", 9f);
        Text = "FrostClockWidget";
        uiScale = GetDpiScale();
        W = (int)Math.Round(LW * uiScale);
        H = (int)Math.Round(LH * uiScale);

        LoadSettings();
        TopMost = isTopMost;
        isLight = ComputeLight();

        BuildMenu();

        renderTimer = new Timer { Interval = 30 };
        renderTimer.Tick += delegate { RenderFrame(); };
        renderTimer.Start();

        bgTimer = new Timer { Interval = 280 };
        bgTimer.Tick += delegate { RefreshBackground(); RenderFrame(); };
        bgTimer.Start();

        themeTimer = new Timer { Interval = 1000 };
        themeTimer.Tick += delegate
        {
            bool l = ComputeLight();
            bool themeChanged = (l != isLight);
            isLight = l;
            Screen scr = IsHandleCreated ? Screen.FromHandle(Handle) : Screen.PrimaryScreen;
            Rectangle wa = scr.WorkingArea;
            int dpi = (int)Math.Round(GetDpiScale() * 96f);
            if (wa != lastWa || dpi != lastDpi)
            {
                lastWa = wa;
                lastDpi = dpi;
                uiScale = dpi / 96f;
                if (uiScale < 0.5f) uiScale = 0.5f;
                W = (int)Math.Round(LW * uiScale);
                H = (int)Math.Round(LH * uiScale);
                if (IsHandleCreated)
                {
                    SetWindowPos(Handle, IntPtr.Zero, Left, Top, W, H, 0x0040);
                    ClampToWorkingArea(scr);
                    RefreshBackground();
                }
                RenderFrame();
            }
            else if (themeChanged)
            {
                RenderFrame();
            }
        };
        themeTimer.Start();

        fullTimer = new Timer { Interval = 500 };
        fullTimer.Tick += delegate { CheckFullScreenAutoHide(); };
        fullTimer.Start();
    }

    private void BuildMenu()
    {
        ToolStripMenuItem styleItem = new ToolStripMenuItem(style == 0 ? "切换为数字时钟" : "切换为模拟表盘");
        styleItem.Click += delegate
        {
            style = (style == 0) ? 1 : 0;
            styleItem.Text = style == 0 ? "切换为数字时钟" : "切换为模拟表盘";
            SaveSettings();
        };

        ToolStripMenuItem mAuto = new ToolStripMenuItem("主题：跟随系统");
        ToolStripMenuItem mLight = new ToolStripMenuItem("主题：浅色");
        ToolStripMenuItem mDark = new ToolStripMenuItem("主题：深色");
        mAuto.Click += delegate { SetTheme(0); };
        mLight.Click += delegate { SetTheme(1); };
        mDark.Click += delegate { SetTheme(2); };
        menu.Items.Add(styleItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(mAuto);
        menu.Items.Add(mLight);
        menu.Items.Add(mDark);
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem topItem = new ToolStripMenuItem("总在最前显示");
        topItem.Checked = isTopMost;
        topItem.Click += delegate
        {
            isTopMost = !isTopMost;
            TopMost = isTopMost;
            SetWindowPos(Handle, isTopMost ? (IntPtr)(-1) : (IntPtr)(-2), Left, Top, Width, Height, 0x0013);
            SaveSettings();
        };
        menu.Items.Add(topItem);

        ToolStripMenuItem hidemaxItem = new ToolStripMenuItem("最大化窗口时自动隐藏");
        hidemaxItem.Click += delegate { hideOnMaximized = !hideOnMaximized; CheckFullScreenAutoHide(); SaveSettings(); };
        menu.Items.Add(hidemaxItem);
        menu.Items.Add("显示/隐藏热键：Ctrl+Alt+D", null, delegate { manualHidden = !manualHidden; SyncVisibility(); });
        hidemaxItem.CheckOnClick = false;

        menu.Items.Add("移到右上角", null, delegate
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            SetWindowPos(Handle, IntPtr.Zero, wa.Right - Width - (int)Math.Round(24 * uiScale), wa.Top + (int)Math.Round(20 * uiScale), Width, Height, 0x0040);
            RefreshBackground();
            RenderFrame();
            SaveSettings();
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出时钟小组件", null, delegate { Close(); });

        menu.Opening += delegate
        {
            mAuto.Checked = themeMode == 0;
            mLight.Checked = themeMode == 1;
            mDark.Checked = themeMode == 2;
            topItem.Checked = isTopMost;
            hidemaxItem.Checked = hideOnMaximized;
        };
    }

    private void SetTheme(int mode)
    {
        themeMode = mode;
        isLight = ComputeLight();
        RenderFrame();
        SaveSettings();
    }

    private bool ComputeLight()
    {
        if (themeMode == 1) return true;
        if (themeMode == 2) return false;
        return IsSystemLight();
    }

    private static bool IsSystemLight()
    {
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                if (key != null)
                {
                    object val = key.GetValue("AppsUseLightTheme");
                    if (val is int) return (int)val == 1;
                }
            }
        }
        catch { }
        return false;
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
        MONITORINFO mi = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO)) };
        if (!GetMonitorInfo(mon, ref mi)) return false;
        return r.Left <= mi.rcMonitor.Left + 2 && r.Top <= mi.rcMonitor.Top + 2
            && r.Right >= mi.rcMonitor.Right - 2 && r.Bottom >= mi.rcMonitor.Bottom - 2;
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

    private void CheckFullScreenAutoHide()
    {
        if (!IsHandleCreated) return;
        hiddenByFullScreen = IsFullScreenAppActive(Handle) || (hideOnMaximized && IsMaximizedNormalApp());
        SyncVisibility();
    }

    private void SyncVisibility()
    {
        if (!IsHandleCreated) return;
        bool shouldShow = !(hiddenByFullScreen || manualHidden);
        bool vis = IsWindowVisible(Handle);
        if (shouldShow && !vis)
        {
            ShowWindow(Handle, 4);
            SetWindowPos(Handle, new IntPtr(-1), Left, Top, Width, Height, 0x0013);
            RefreshBackground();
            RenderFrame();
        }
        else if (!shouldShow && vis)
        {
            ShowWindow(Handle, 0);
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x8063) // WM_APP+99：0 恢复显示，非 0 手动隐藏
        {
            manualHidden = (m.WParam.ToInt32() != 0);
            SyncVisibility();
            return;
        }
        base.WndProc(ref m);
    }

    private string SettingsPath()
    {
        return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "clock_settings.ini");
    }

    private float GetDpiScale()
    {
        try { using (Graphics g = CreateGraphics()) { float d = g.DpiX / 96f; return d > 0.5f ? d : 1f; } }
        catch { return 1f; }
    }

    private void ClampToWorkingArea(Screen screen)
    {
        Rectangle wa = (screen != null ? screen : Screen.PrimaryScreen).WorkingArea;
        int x = Math.Min(Math.Max(Left, wa.Left + 4), Math.Max(wa.Left + 4, wa.Right - W - 4));
        int y = Math.Min(Math.Max(Top, wa.Top + 4), Math.Max(wa.Top + 4, wa.Bottom - H - 4));
        if (x != Left || y != Top)
        {
            Location = new Point(x, y);
            if (IsHandleCreated) { RefreshBackground(); RenderFrame(); }
        }
    }

    private void LoadSettings()
    {
        try
        {
            string p = SettingsPath();
            int x = 0, y = 0;
            bool hasX = false, hasY = false;
            if (File.Exists(p))
            {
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
                        case "style": style = Math.Max(0, Math.Min(1, v)); break;
                        case "themeMode": themeMode = Math.Max(0, Math.Min(2, v)); break;
                        case "topmost": isTopMost = (v != 0); break;
                        case "hidemax": hideOnMaximized = (v != 0); break;
                    }
                }
            }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (!hasX || !hasY)
            {
                x = wa.Right - W - (int)Math.Round(24 * uiScale);
                y = wa.Top + (int)Math.Round(20 * uiScale);
            }
            Left = x;
            Top = y;
            ClampToWorkingArea(Screen.FromPoint(new Point(x + W / 2, y + H / 2)));
        }
        catch
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Left = wa.Right - W - 24;
            Top = wa.Top + 20;
        }
    }

    private void SaveSettings()
    {
        try
        {
            string s = string.Format("x={0}\ny={1}\nstyle={2}\nthemeMode={3}\ntopmost={4}\nhidemax={5}\n",
                Left, Top, style, themeMode, isTopMost ? 1 : 0, hideOnMaximized ? 1 : 0);
            File.WriteAllText(SettingsPath(), s, Encoding.UTF8);
        }
        catch { }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetWindowDisplayAffinity(Handle, 0x0);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        SetWindowDisplayAffinity(Handle, 0x0);
        ClampToWorkingArea(Screen.FromHandle(Handle));
        lastWa = Screen.FromHandle(Handle).WorkingArea;
        lastDpi = (int)Math.Round(GetDpiScale() * 96f);
        RefreshBackground();
        RenderFrame();
        SaveSettings();
    }

    protected override void OnPaint(PaintEventArgs e) { }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x00080000; // WS_EX_LAYERED
            cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
            cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            return cp;
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            isDragging = true;
            dragOffset = new Point(e.X, e.Y);
        }
        else if (e.Button == MouseButtons.Right)
        {
            menu.Show(this, e.Location);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (isDragging)
        {
            Point screenPt = PointToScreen(new Point(e.X, e.Y));
            SetWindowPos(Handle, IntPtr.Zero, screenPt.X - dragOffset.X, screenPt.Y - dragOffset.Y, Width, Height, 0x0040);
            RefreshBackground();
            RenderFrame();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (isDragging && e.Button == MouseButtons.Left)
        {
            isDragging = false;
            ClampToWorkingArea(Screen.FromHandle(Handle));
            RefreshBackground();
            RenderFrame();
            SaveSettings();
        }
    }

    private void RefreshBackground()
    {
        if (!IsHandleCreated || hiddenByFullScreen) return;
        try
        {
            Bitmap bg = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bg))
                g.CopyFromScreen(Left, Top, 0, 0, new Size(W, H));
            int br = Math.Max(6, (int)Math.Round(12 * uiScale));
            Blur(bg, br);
            Blur(bg, br);
            Blur(bg, br);
            if (bgCache != null) bgCache.Dispose();
            bgCache = bg;
        }
        catch { }
    }

    private static void Blur(Bitmap bmp, int r)
    {
        int w = bmp.Width, h = bmp.Height;
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int stride = data.Stride / 4;
        int[] src = new int[stride * h];
        int[] tmp = new int[w * h];
        int[] dst = new int[stride * h];
        Marshal.Copy(data.Scan0, src, 0, src.Length);
        int div = r * 2 + 1;
        for (int y = 0; y < h; y++)
        {
            int row = y * stride, a = 0, rr = 0, gg = 0, bb = 0;
            for (int x = -r; x <= r; x++) { int xx = Math.Min(w - 1, Math.Max(0, x)); int p = src[row + xx]; a += (p >> 24) & 255; rr += (p >> 16) & 255; gg += (p >> 8) & 255; bb += p & 255; }
            for (int x = 0; x < w; x++)
            {
                tmp[y * w + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                int ax = Math.Min(w - 1, x + r + 1), sx = Math.Max(0, x - r);
                int pa = src[row + ax], ps = src[row + sx];
                a += ((pa >> 24) & 255) - ((ps >> 24) & 255); rr += ((pa >> 16) & 255) - ((ps >> 16) & 255);
                gg += ((pa >> 8) & 255) - ((ps >> 8) & 255); bb += (pa & 255) - (ps & 255);
            }
        }
        for (int x = 0; x < w; x++)
        {
            int a = 0, rr = 0, gg = 0, bb = 0;
            for (int y = -r; y <= r; y++) { int yy = Math.Min(h - 1, Math.Max(0, y)); int p = tmp[yy * w + x]; a += (p >> 24) & 255; rr += (p >> 16) & 255; gg += (p >> 8) & 255; bb += p & 255; }
            for (int y = 0; y < h; y++)
            {
                dst[y * stride + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                int ay = Math.Min(h - 1, y + r + 1), sy = Math.Max(0, y - r);
                int pa = tmp[ay * w + x], ps = tmp[sy * w + x];
                a += ((pa >> 24) & 255) - ((ps >> 24) & 255); rr += ((pa >> 16) & 255) - ((ps >> 16) & 255);
                gg += ((pa >> 8) & 255) - ((ps >> 8) & 255); bb += (pa & 255) - (ps & 255);
            }
        }
        Marshal.Copy(dst, 0, data.Scan0, dst.Length);
        bmp.UnlockBits(data);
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

    private void RenderFrame()
    {
        if (!IsHandleCreated || (hiddenByFullScreen && !IsWindowVisible(Handle))) return;
        if (bgCache == null) RefreshBackground();
        using (Bitmap canvas = new Bitmap(W, H, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;

                using (GraphicsPath cardPath = RoundPath(new RectangleF(0, 0, W, H), 28 * uiScale))
                {
                    g.SetClip(cardPath);
                    if (bgCache != null) g.DrawImageUnscaled(bgCache, 0, 0);
                    Color tint = isLight ? Color.FromArgb(150, 246, 248, 252) : Color.FromArgb(160, 30, 30, 36);
                    using (Brush tb = new SolidBrush(tint)) g.FillRectangle(tb, 0, 0, W, H);
                    g.ResetClip();
                    using (Pen bp = new Pen(isLight ? Color.FromArgb(190, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255), 1.6f * uiScale))
                        g.DrawPath(bp, cardPath);
                }

                GraphicsState gs = g.Save();
                g.ScaleTransform(uiScale, uiScale);
                if (style == 0) DrawAnalog(g);
                else DrawDigital(g);
                g.Restore(gs);
            }
            Push(canvas);
        }
    }

    private void DrawAnalog(Graphics g)
    {
        float cx = LW / 2f, cy = LH / 2f - 10f, R = 68f;
        DateTime now = DateTime.Now;
        float sec = now.Second + now.Millisecond / 1000f;
        float min = now.Minute + sec / 60f;
        float hr = (now.Hour % 12) + min / 60f;

        Color dialBg = isLight ? Color.FromArgb(242, 252, 252, 255) : Color.FromArgb(245, 24, 24, 28);
        Color dialBorder = isLight ? Color.FromArgb(225, 228, 232, 240) : Color.FromArgb(70, 70, 78, 88);
        Color tickCol = isLight ? Color.FromArgb(60, 62, 68) : Color.FromArgb(225, 228, 235);
        Color handCol = isLight ? Color.FromArgb(28, 30, 36) : Color.FromArgb(242, 244, 248);
        Color accent = Color.FromArgb(255, 140, 0); // 经典橙色秒针

        using (Brush b = new SolidBrush(dialBg)) g.FillEllipse(b, cx - R, cy - R, R * 2, R * 2);
        using (Pen p = new Pen(dialBorder, 1.6f)) g.DrawEllipse(p, cx - R, cy - R, R * 2, R * 2);

        for (int i = 0; i < 60; i++)
        {
            double ang = (i * 6 - 90) * Math.PI / 180.0;
            bool major = (i % 5 == 0);
            float r1 = R - (major ? 12 : 8);
            float r2 = R - 4;
            using (Pen tp = new Pen(tickCol, major ? 2.6f : 1.2f))
            {
                tp.StartCap = LineCap.Round; tp.EndCap = LineCap.Round;
                g.DrawLine(tp, (float)(cx + Math.Cos(ang) * r1), (float)(cy + Math.Sin(ang) * r1), (float)(cx + Math.Cos(ang) * r2), (float)(cy + Math.Sin(ang) * r2));
            }
        }

        double hAng = (hr * 30 - 90) * Math.PI / 180.0;
        double mAng = (min * 6 - 90) * Math.PI / 180.0;
        double sAng = (sec * 6 - 90) * Math.PI / 180.0;

        using (Pen hp = new Pen(handCol, 5.5f)) { hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round; g.DrawLine(hp, cx, cy, (float)(cx + Math.Cos(hAng) * R * 0.52f), (float)(cy + Math.Sin(hAng) * R * 0.52f)); }
        using (Pen mp = new Pen(handCol, 4f)) { mp.StartCap = LineCap.Round; mp.EndCap = LineCap.Round; g.DrawLine(mp, cx, cy, (float)(cx + Math.Cos(mAng) * R * 0.76f), (float)(cy + Math.Sin(mAng) * R * 0.76f)); }

        using (Pen sp = new Pen(accent, 2f)) { sp.StartCap = LineCap.Round; sp.EndCap = LineCap.Round; g.DrawLine(sp, (float)(cx - Math.Cos(sAng) * 14), (float)(cy - Math.Sin(sAng) * 14), (float)(cx + Math.Cos(sAng) * R * 0.84f), (float)(cy + Math.Sin(sAng) * R * 0.84f)); }
        using (Brush cb = new SolidBrush(accent)) { g.FillEllipse(cb, cx - 4.5f, cy - 4.5f, 9, 9); }
        using (Brush wb = new SolidBrush(dialBg)) { g.FillEllipse(wb, cx - 2f, cy - 2f, 4, 4); }

        // 表盘下方日期文字
        string[] wd = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
        string info = now.ToString("M月d日 ") + wd[(int)now.DayOfWeek];
        using (Font f = new Font("Microsoft YaHei UI", 8.5f))
        using (Brush tb = new SolidBrush(isLight ? Color.FromArgb(90, 95, 105) : Color.FromArgb(185, 190, 200)))
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            g.DrawString(info, f, tb, new RectangleF(0, LH - 28, LW, 22), sf);
    }

    private void DrawDigital(Graphics g)
    {
        DateTime now = DateTime.Now;
        Color mainCol = isLight ? Color.FromArgb(25, 28, 36) : Color.FromArgb(245, 247, 252);
        Color subCol = isLight ? Color.FromArgb(95, 100, 112) : Color.FromArgb(185, 190, 200);
        Color accent = Color.FromArgb(255, 140, 0);
        string[] wd = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };

        using (Font small = new Font("Microsoft YaHei UI", 9.5f))
        using (Brush sb = new SolidBrush(subCol))
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            g.DrawString(wd[(int)now.DayOfWeek], small, sb, new RectangleF(0, 24, LW, 22), sf);

        string timeStr = now.ToString("HH:mm");
        using (Font big = new Font("Segoe UI", 40f, FontStyle.Bold))
        using (Brush mb = new SolidBrush(mainCol))
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            g.DrawString(timeStr, big, mb, new RectangleF(0, 46, LW, 66), sf);

        using (Font secF = new Font("Segoe UI", 12f, FontStyle.Bold))
        using (Brush ab = new SolidBrush(accent))
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            g.DrawString(now.ToString("ss"), secF, ab, new RectangleF(0, 112, LW, 24), sf);

        using (Font dF = new Font("Microsoft YaHei UI", 9.5f))
        using (Brush sb = new SolidBrush(subCol))
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            g.DrawString(now.ToString("yyyy年M月d日"), dF, sb, new RectangleF(0, 146, LW, 24), sf);
    }

    private void Push(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        int bc = bd.Stride * h;
        byte[] px = new byte[bc];
        Marshal.Copy(bd.Scan0, px, 0, bc);
        bmp.UnlockBits(bd);

        IntPtr sdc = GetDC(IntPtr.Zero), mdc = CreateCompatibleDC(sdc);
        BITMAPINFOHEADER bmi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        IntPtr bits;
        IntPtr hb = CreateDIBSection(sdc, ref bmi, 0, out bits, IntPtr.Zero, 0);
        if (hb != IntPtr.Zero && bits != IntPtr.Zero)
        {
            Marshal.Copy(px, 0, bits, bc);
            IntPtr old = SelectObject(mdc, hb);
            POINT dst = new POINT { X = Left, Y = Top }, src = new POINT();
            SIZE sz = new SIZE { cx = w, cy = h };
            BLENDFUNCTION bl = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, sdc, ref dst, ref sz, mdc, ref src, 0, ref bl, 2);
            SelectObject(mdc, old); DeleteObject(hb);
        }
        DeleteDC(mdc); ReleaseDC(IntPtr.Zero, sdc);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveSettings();
        renderTimer.Stop(); bgTimer.Stop(); themeTimer.Stop(); fullTimer.Stop();
        if (bgCache != null) bgCache.Dispose();
        base.OnFormClosing(e);
    }

    [STAThread]
    public static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ClockWidgetForm());
    }
}
