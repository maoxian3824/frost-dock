using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

public static class M32
{
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int cb);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RCRECT r);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr mon, ref MONINFO mi);
    [DllImport("user32.dll")] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", EntryPoint = "GetClassLongPtr")] public static extern IntPtr GetClassLongPtr(IntPtr h, int idx);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder exeName, ref int size);
    [StructLayout(LayoutKind.Sequential)] public struct CopyDataStruct { public IntPtr dwData; public int cbData; public IntPtr lpData; }
    [StructLayout(LayoutKind.Sequential)] public struct RCRECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct MONINFO { public int cb; public RCRECT rMon, rWork; public uint flags; }
}

public static class MacIconFactory
{
    private const int S = 160;

    private static GraphicsPath Squircle(RectangleF rect, float n)
    {
        float cx = rect.Left + rect.Width / 2f;
        float cy = rect.Top + rect.Height / 2f;
        float a = rect.Width / 2f;
        float b = rect.Height / 2f;
        float p = 2f / n;
        List<PointF> pts = new List<PointF>();
        for (int i = 0; i < 160; i++)
        {
            double t = i * Math.PI * 2.0 / 160.0;
            double ct = Math.Cos(t), st = Math.Sin(t);
            float x = cx + a * (float)(Math.Sign(ct) * Math.Pow(Math.Abs(ct), p));
            float y = cy + b * (float)(Math.Sign(st) * Math.Pow(Math.Abs(st), p));
            pts.Add(new PointF(x, y));
        }
        GraphicsPath gp = new GraphicsPath();
        gp.AddPolygon(pts.ToArray());
        gp.CloseFigure();
        return gp;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float rad)
    {
        float d = rad * 2;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private static void DrawBase(Graphics g, Color c1, Color c2)
    {
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        using (LinearGradientBrush br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, S), c1, c2))
            g.FillPath(br, path);
    }

    private static void BorderHighlight(Graphics g)
    {
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        using (Pen p = new Pen(Color.FromArgb(80, Color.White), 2.5f))
            g.DrawPath(p, path);
    }

    private static Bitmap NewCanvas(out Graphics g)
    {
        Bitmap b = new Bitmap(S, S);
        g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        return b;
    }

    public static Bitmap Finder()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        {
            g.SetClip(path);
            using (Brush left = new SolidBrush(Color.FromArgb(92, 194, 255)))
                g.FillRectangle(left, 0, 0, S / 2 + 6, S);
            using (Brush right = new SolidBrush(Color.FromArgb(28, 122, 244)))
                g.FillPolygon(right, new Point[] { new Point(S / 2 + 4, 0), new Point(S, 0), new Point(S, S), new Point(S / 2 - 4, S) });
            using (Pen nose = new Pen(Color.FromArgb(18, 56, 112), 5.5f))
                g.DrawLine(nose, S / 2 + 4, S * 0.28f, S / 2 - 3, S * 0.56f);
            using (Brush eye = new SolidBrush(Color.FromArgb(18, 56, 112)))
            {
                g.FillPath(eye, RoundedRect(new RectangleF(S * 0.27f, S * 0.30f, 8, S * 0.17f), 4));
                g.FillPath(eye, RoundedRect(new RectangleF(S * 0.70f, S * 0.30f, 8, S * 0.17f), 4));
            }
            using (Pen smile = new Pen(Color.FromArgb(18, 56, 112), 6f))
            {
                smile.StartCap = LineCap.Round;
                smile.EndCap = LineCap.Round;
                g.DrawBezier(smile, S * 0.30f, S * 0.64f, S * 0.40f, S * 0.77f, S * 0.60f, S * 0.77f, S * 0.70f, S * 0.64f);
            }
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Safari()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(246, 247, 250), Color.FromArgb(216, 222, 232));

        float cx = S / 2f, cy = S / 2f, r = S * 0.39f;
        using (GraphicsPath circle = new GraphicsPath())
        {
            circle.AddEllipse(cx - r, cy - r, r * 2, r * 2);
            using (LinearGradientBrush blue = new LinearGradientBrush(new PointF(0, cy - r), new PointF(0, cy + r), Color.FromArgb(38, 204, 252), Color.FromArgb(14, 102, 244)))
                g.FillPath(blue, circle);

            for (int i = 0; i < 72; i++)
            {
                double ang = i * 5 * Math.PI / 180.0;
                float len = i % 6 == 0 ? 9 : 5;
                using (Pen p = new Pen(Color.FromArgb(210, Color.White), i % 6 == 0 ? 2.2f : 1.3f))
                {
                    float x1 = cx + (float)Math.Cos(ang) * (r - 4);
                    float y1 = cy + (float)Math.Sin(ang) * (r - 4);
                    float x2 = cx + (float)Math.Cos(ang) * (r - 4 - len);
                    float y2 = cy + (float)Math.Sin(ang) * (r - 4 - len);
                    g.DrawLine(p, x1, y1, x2, y2);
                }
            }

            double a1 = -Math.PI / 4;
            double a2 = 3 * Math.PI / 4;
            float tipR = r * 0.78f, sideW = 10f;
            float nx = (float)Math.Cos(a1 + Math.PI / 2) * sideW;
            float ny = (float)Math.Sin(a1 + Math.PI / 2) * sideW;
            PointF tip1 = new PointF(cx + (float)Math.Cos(a1) * tipR, cy + (float)Math.Sin(a1) * tipR);
            PointF tip2 = new PointF(cx + (float)Math.Cos(a2) * tipR, cy + (float)Math.Sin(a2) * tipR);
            PointF cL = new PointF(cx - nx, cy - ny);
            PointF cR = new PointF(cx + nx, cy + ny);

            using (Brush red = new SolidBrush(Color.FromArgb(255, 59, 48)))
                g.FillPolygon(red, new PointF[] { tip1, cL, cR });
            using (Brush white = new SolidBrush(Color.FromArgb(250, 250, 252)))
                g.FillPolygon(white, new PointF[] { tip2, cL, cR });
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Notes()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        using (GraphicsPath path = Squircle(new RectangleF(4, 4, S - 8, S - 8), 5))
        {
            g.SetClip(path);
            using (Brush bg = new SolidBrush(Color.FromArgb(252, 251, 246)))
                g.FillRectangle(bg, 0, 0, S, S);
            using (LinearGradientBrush top = new LinearGradientBrush(new Point(0, 0), new Point(0, 40), Color.FromArgb(253, 214, 94), Color.FromArgb(242, 184, 36)))
                g.FillRectangle(top, 0, 0, S, S * 0.25f);
            using (Pen line = new Pen(Color.FromArgb(215, 214, 210), 4f))
            {
                line.StartCap = LineCap.Round; line.EndCap = LineCap.Round;
                g.DrawLine(line, S * 0.18f, S * 0.41f, S * 0.82f, S * 0.41f);
                g.DrawLine(line, S * 0.18f, S * 0.56f, S * 0.82f, S * 0.56f);
                g.DrawLine(line, S * 0.18f, S * 0.71f, S * 0.62f, S * 0.71f);
            }
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Calculator()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(72, 72, 78), Color.FromArgb(34, 34, 38));
        float startX = S * 0.17f, startY = S * 0.16f, btn = S * 0.185f, gap = S * 0.07f;
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                Color c = Color.FromArgb(214, 214, 220);
                if (row == 0 && col == 0) c = Color.FromArgb(160, 160, 168);
                else if (col == 0) c = Color.FromArgb(150, 150, 158);
                if (row == 2 && col == 2) c = Color.FromArgb(255, 159, 10);
                using (Brush br = new SolidBrush(c))
                    g.FillPath(br, RoundedRect(new RectangleF(startX + col * (btn + gap), startY + row * (btn + gap), btn, btn), 6));
            }
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Terminal()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(62, 63, 68), Color.FromArgb(22, 23, 26));
        using (Font f = new Font("Consolas", S * 0.25f, FontStyle.Bold))
        using (Brush b = new SolidBrush(Color.White))
            g.DrawString(">_", f, b, S * 0.17f, S * 0.25f);
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap AppStore()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(42, 184, 255), Color.FromArgb(20, 118, 240));
        using (Pen p = new Pen(Color.White, S * 0.052f))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            g.DrawLine(p, S * 0.45f, S * 0.30f, S * 0.30f, S * 0.72f);
            g.DrawLine(p, S * 0.55f, S * 0.30f, S * 0.70f, S * 0.72f);
            g.DrawLine(p, S * 0.28f, S * 0.56f, S * 0.72f, S * 0.56f);
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap SettingsGear()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(224, 228, 235), Color.FromArgb(174, 181, 192));

        float cx = S / 2f, cy = S / 2f;
        List<PointF> pts = new List<PointF>();
        int teeth = 8;
        double step = Math.PI * 2 / teeth;
        for (int i = 0; i < teeth; i++)
        {
            double a = i * step;
            double[] angles = { a - step * 0.13, a + step * 0.13, a + step * 0.25, a + step * 0.37 };
            double[] radii = { S * 0.24f, S * 0.24f, S * 0.33f, S * 0.33f };
            // order: root start, tooth start, tooth end, root end
            angles = new double[] { a - step * 0.36, a - step * 0.18, a + step * 0.18, a + step * 0.36 };
            radii = new double[] { S * 0.235f, S * 0.32f, S * 0.32f, S * 0.235f };
            for (int k = 0; k < 4; k++)
                pts.Add(new PointF(cx + (float)Math.Cos(angles[k]) * (float)radii[k], cy + (float)Math.Sin(angles[k]) * (float)radii[k]));
        }

        using (GraphicsPath gear = new GraphicsPath())
        {
            gear.FillMode = FillMode.Winding;
            gear.AddPolygon(pts.ToArray());
            GraphicsPath hole = new GraphicsPath();
            hole.AddEllipse(cx - S * 0.10f, cy - S * 0.10f, S * 0.20f, S * 0.20f);
            hole.Reverse();
            gear.AddPath(hole, false);
            using (LinearGradientBrush br = new LinearGradientBrush(new PointF(0, 30), new PointF(0, 130), Color.FromArgb(132, 139, 150), Color.FromArgb(88, 94, 105)))
                g.FillPath(br, gear);
        }
        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap Toolbox()
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(255, 174, 46), Color.FromArgb(238, 118, 12));

        // 手柄
        using (Pen hp = new Pen(Color.FromArgb(255, 246, 232), 10f))
        {
            hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round;
            g.DrawLine(hp, S * 0.36f, S * 0.34f, S * 0.64f, S * 0.34f);
            g.DrawLine(hp, S * 0.36f, S * 0.34f, S * 0.36f, S * 0.44f);
            g.DrawLine(hp, S * 0.64f, S * 0.34f, S * 0.64f, S * 0.44f);
        }
        // 箱体
        using (Brush body = new SolidBrush(Color.FromArgb(255, 246, 232)))
            g.FillPath(body, RoundedRect(new RectangleF(S * 0.2f, S * 0.4f, S * 0.6f, S * 0.38f), 10));
        using (Brush band = new SolidBrush(Color.FromArgb(238, 122, 16)))
            g.FillRectangle(band, S * 0.2f, S * 0.52f, S * 0.6f, S * 0.08f);
        using (Brush latch = new SolidBrush(Color.FromArgb(120, 85, 40)))
            g.FillRectangle(latch, S * 0.46f, S * 0.49f, S * 0.08f, S * 0.14f);

        BorderHighlight(g);
        g.Dispose();
        return bmp;
    }

    public static Bitmap WrapInSquircle(Bitmap icon)
    {
        Graphics g;
        Bitmap bmp = NewCanvas(out g);
        DrawBase(g, Color.FromArgb(252, 252, 253), Color.FromArgb(233, 235, 240));
        BorderHighlight(g);
        int pad = (int)(S * 0.19);
        g.DrawImage(icon, pad, pad, S - 2 * pad, S - 2 * pad);
        g.Dispose();
        return bmp;
    }
}

public class MacAppItem
{
    public string Name;
    public string Command;
    public string ProcessName;
    public bool AlwaysNewWindow;
    public Bitmap Icon;
}

public class DockEntry
{
    public string Key;
    public string Name;
    public MacAppItem Pinned;
    public IntPtr Hwnd;
    public Bitmap Icon;
    public float CurSize = 48f;
    public float CurLeft = 0f;
    public float BaseCenterX = 0f;
    public float BounceTime = 0f;
    public bool IsRunning = false;
    public bool IsToolbox = false;
}

public class ToolboxForm : Form
{
    private class ToolDef { public string Name; public string Action; public int Kind; public Bitmap Icon; }
    private List<ToolDef> tools = new List<ToolDef>();
    private Form dockRef;
    private int hoverIndex = -1;
    private FrostDockForm dockOwner;

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, uint dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);


    private IntPtr hookId = IntPtr.Zero;
    private HookProc hookCb;
    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] private struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr dwExtraInfo; }


    public ToolboxForm(Form dock)
    {
        dockRef = dock;
        dockOwner = dock as FrostDockForm;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Width = 432;
        Height = 228;
        KeyPreview = true;
        DoubleBuffered = true;

        AddTool("屏幕截图", "ms-screenclip:", 0);
        AddTool("任务管理器", "taskmgr.exe", 1);
        AddTool("控制面板", "control.exe", 2);
        AddTool("设备管理器", "devmgmt.msc", 3);
        AddTool("系统信息", "msinfo32.exe", 4);
        AddTool("下载目录", "folder:downloads", 5);
        AddTool("临时目录", "folder:temp", 6);
        AddTool("画图工具", "mspaint.exe", 7);

        hookCb = MouseHookProc;
        System.Windows.Forms.Timer rt = new System.Windows.Forms.Timer { Interval = 250 };
        rt.Tick += delegate { if (Visible) RenderPanel(); };
        rt.Start();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetWindowDisplayAffinity(Handle, 0x0); // 允许截屏与远程采集看到工具箱
    }

    private void AddTool(string name, string action, int kind)
    {
        Bitmap ic = dockOwner != null ? dockOwner.LoadToolboxIcon(kind) : null;
        tools.Add(new ToolDef { Name = name, Action = action, Kind = kind, Icon = ic });
    }

    private Rectangle CellRect(int i)
    {
        int col = i % 4, row = i / 4;
        return new Rectangle(14 + col * 102, 12 + row * 102, 98, 96);
    }

    protected override void OnPaint(PaintEventArgs e) { }


    public void RenderPanel()
    {
        int w = Width, h = Height;
        using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

                float r = 22f, dd = r * 2;
                GraphicsPath path = new GraphicsPath();
                RectangleF brc = new RectangleF(0, 0, w, h);
                path.AddArc(0, 0, dd, dd, 180, 90); path.AddArc(w - dd, 0, dd, dd, 270, 90);
                path.AddArc(w - dd, h - dd, dd, dd, 0, 90); path.AddArc(0, h - dd, dd, dd, 90, 90);
                path.CloseFigure();

                bool light = dockOwner == null || dockOwner.LightTheme;
                using (Bitmap bgBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (Graphics gb = Graphics.FromImage(bgBmp))
                        gb.CopyFromScreen(Left, Top, 0, 0, new Size(w, h));
                    FrostDockForm.BoxBlurInPlace(bgBmp, 14);
                    FrostDockForm.BoxBlurInPlace(bgBmp, 14);
                    FrostDockForm.BoxBlurInPlace(bgBmp, 14);
                    g.SetClip(path);
                    g.DrawImageUnscaled(bgBmp, 0, 0);
                    using (Brush tb = new SolidBrush(light ? Color.FromArgb(115, 246, 247, 252) : Color.FromArgb(135, 28, 28, 34)))
                        g.FillRectangle(tb, 0, 0, w, h);
                }
                using (Pen bp = new Pen(light ? Color.FromArgb(170, 255, 255, 255) : Color.FromArgb(80, 255, 255, 255), 1.6f))
                    g.DrawPath(bp, path);

                for (int i = 0; i < tools.Count; i++)
                {
                    Rectangle rc = CellRect(i);
                    if (i == hoverIndex)
                    {
                        using (GraphicsPath hp = new GraphicsPath())
                        {
                            RectangleF hr = new RectangleF(rc.X + 3, rc.Y + 1, rc.Width - 6, rc.Height - 4);
                            float hd = 24;
                            hp.AddArc(hr.X, hr.Y, hd, hd, 180, 90); hp.AddArc(hr.Right - hd, hr.Y, hd, hd, 270, 90);
                            hp.AddArc(hr.Right - hd, hr.Bottom - hd, hd, hd, 0, 90); hp.AddArc(hr.X, hr.Bottom - hd, hd, hd, 90, 90);
                            hp.CloseFigure();
                            using (Brush hb = new SolidBrush(light ? Color.FromArgb(40, 80, 120, 200) : Color.FromArgb(55, 255, 255, 255)))
                                g.FillPath(hb, hp);
                        }
                    }
                    if (tools[i].Icon != null) g.DrawImage(tools[i].Icon, rc.X + (rc.Width - 56) / 2f, rc.Y + 4, 56f, 56f);
                    using (Font f = new Font("YouYuan", 10f))
                    using (Brush tb = new SolidBrush(light ? Color.FromArgb(40, 42, 50) : Color.FromArgb(238, 238, 244)))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                        g.DrawString(tools[i].Name, f, tb, new RectangleF(rc.X, rc.Y + 62, rc.Width, 24), sf);
                }
            }

            BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            int bc = bd.Stride * h;
            byte[] px = new byte[bc];
            Marshal.Copy(bd.Scan0, px, 0, bc);
            b.UnlockBits(bd);

            IntPtr sdc = GetDC(IntPtr.Zero), mdc = CreateCompatibleDC(sdc);
            BITMAPINFOHEADER bmi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            IntPtr bits;
            IntPtr dibBmp = CreateDIBSection(sdc, ref bmi, 0, out bits, IntPtr.Zero, 0);
            if (dibBmp != IntPtr.Zero && bits != IntPtr.Zero)
            {
                Marshal.Copy(px, 0, bits, bc);
                IntPtr old = SelectObject(mdc, dibBmp);
                POINT dst = new POINT { X = Left, Y = Top }, src = new POINT();
                SIZE sz = new SIZE { cx = w, cy = h };
                BLENDFUNCTION bl = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, sdc, ref dst, ref sz, mdc, ref src, 0, ref bl, 2);
                SelectObject(mdc, old); DeleteObject(dibBmp);
            }
            DeleteDC(mdc); ReleaseDC(IntPtr.Zero, sdc);
        }
    }

    protected override CreateParams CreateParams
    {
        get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x08000000; return cp; } // 分层|工具窗口|不激活
    }

    private int HitCell(Point pt)
    {
        for (int i = 0; i < tools.Count; i++) if (CellRect(i).Contains(pt)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = HitCell(e.Location);
        Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
        if (h != hoverIndex) { hoverIndex = h; RenderPanel(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        int idx = HitCell(e.Location);
        if (idx < 0) return;
        RunTool(tools[idx]);
    }

    private void RunTool(ToolDef t)
    {
        try
        {
            if (t.Action == "folder:downloads")
                Process.Start("explorer.exe", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Downloads");
            else if (t.Action == "folder:temp")
                Process.Start("explorer.exe", System.IO.Path.GetTempPath());
            else if (t.Action.EndsWith(".msc"))
                Process.Start(new ProcessStartInfo(t.Action) { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo(t.Action) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("启动失败：" + ex.Message, "工具箱");
        }
        Hide();
        if (dockRef is FrostDockForm) ((FrostDockForm)dockRef).NotifyToolboxHidden();
    }

    // 不再因失焦或移动鼠标自动关闭；仅在明确点击外部、关闭按钮或工具箱图标时关闭
    private void CloseToolbox()
    {
        if (!IsHandleCreated) return;
        BeginInvoke(new Action(delegate
        {
            if (Visible) Hide();
            if (dockRef is FrostDockForm) ((FrostDockForm)dockRef).NotifyToolboxHidden();
        }));
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) InstallHook();
        else UninstallHook();
    }

    private void InstallHook()
    {
        if (hookId == IntPtr.Zero) hookId = SetWindowsHookEx(14, hookCb, IntPtr.Zero, 0);
    }

    private void UninstallHook()
    {
        if (hookId != IntPtr.Zero) { UnhookWindowsHookEx(hookId); hookId = IntPtr.Zero; }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UninstallHook();
        base.OnHandleDestroyed(e);
    }

    private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && Visible && wParam.ToInt32() == 0x0201) // WM_LBUTTONDOWN
        {
            MSLLHOOKSTRUCT hs = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
            Point p = new Point(hs.pt.X, hs.pt.Y);
            Rectangle tr = new Rectangle(Left, Top, Width, Height);
            Rectangle dr = (dockRef != null && !dockRef.IsDisposed)
                ? new Rectangle(dockRef.Left, dockRef.Top, dockRef.Width, dockRef.Height)
                : Rectangle.Empty;
            if (!tr.Contains(p) && !dr.Contains(p)) CloseToolbox();
        }
        return CallNextHookEx(hookId, nCode, wParam, lParam);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Hide(); if (dockRef is FrostDockForm) ((FrostDockForm)dockRef).NotifyToolboxHidden(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}

public class FrostDockForm : Form
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, uint dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int X, int Y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int i);

    private float BaseSize = 48f;
    private const float MaxGrow = 20f;
    private const float MagRadius = 125f;
    private int Spacing = 9;
    private int SepSlot = 16;
    private float PadX = 20f;
    private float CornerRadius = 28f;
    private int bottomGap = 8;
    private float rawBaseSize = 48f;
    private int rawSpacing = 9;
    private int rawSepSlot = 16;
    private int rawBottomGap = 8;
    private float lastK = 1f;
    private Rectangle lastDockWa = Rectangle.Empty;
    private int themeMode = 0; // 0=跟随系统, 1=浅色, 2=深色

    private List<MacAppItem> pinned = new List<MacAppItem>();
    private List<DockEntry> entries = new List<DockEntry>();
    private System.Windows.Forms.Timer tickTimer;
    private System.Windows.Forms.Timer syncTimer;
    private ToolTip toolTip = new ToolTip();
    private ContextMenuStrip barMenu = new ContextMenuStrip();
    private ContextMenuStrip winMenu = new ContextMenuStrip();
    private IntPtr menuWinHwnd = IntPtr.Zero;
    private bool isLight = true;
    private int fixedTop;
    private ToolboxForm toolbox;
    private DateTime lastBgCapture = DateTime.MinValue;
    private Bitmap bgCache;
    private DateTime lastBgRefresh = DateTime.MinValue;
    private long lastTickStamp = Stopwatch.GetTimestamp();
    private bool hiddenByFullScreen = false;
    private bool manualHidden = false;
    private bool hideOnMaximized = false;
    private DockEntry pinMenuTarget;
    private ToolStripMenuItem unpinCustomMenu;
    private ToolStripMenuItem pinWinMenuItem;
    private HashSet<string> customPinnedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> removedPinKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private Timer fsTimer;

    public FrostDockForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Black;
        Font = new Font("Microsoft YaHei UI", 9f);
        Width = 600;
        Height = 96;
        Text = "FrostDock";

        LoadSettings();
        BaseSize = rawBaseSize;
        Spacing = rawSpacing;
        SepSlot = rawSepSlot;
        bottomGap = rawBottomGap;
        SaveSettings();
        isLight = ComputeThemeLight();
        BuildPinned();
        LoadInitialEntries();
        fixedTop = Screen.PrimaryScreen.WorkingArea.Bottom - Height - bottomGap;
        SyncWindows(true);
        AdaptToScreen();

        ToolStripMenuItem mAuto = new ToolStripMenuItem("主题：跟随系统");
        ToolStripMenuItem mLight = new ToolStripMenuItem("主题：浅色磨砂");
        ToolStripMenuItem mDark = new ToolStripMenuItem("主题：深色磨砂");
        mAuto.Click += delegate { SetThemeMode(0); };
        mLight.Click += delegate { SetThemeMode(1); };
        mDark.Click += delegate { SetThemeMode(2); };
        barMenu.Items.Add(mAuto);
        barMenu.Items.Add(mLight);
        barMenu.Items.Add(mDark);
        barMenu.Items.Add(new ToolStripSeparator());
        barMenu.Opening += delegate
        {
            mAuto.Checked = (themeMode == 0);
            mLight.Checked = (themeMode == 1);
            mDark.Checked = (themeMode == 2);
            if (unpinCustomMenu != null) unpinCustomMenu.Visible = pinMenuTarget != null && pinMenuTarget.Pinned != null && pinMenuTarget.Pinned.Command != "__toolbox__";
        };
        barMenu.Items.Add("打开工具箱", null, delegate { ToggleToolbox(); });
        ToolStripMenuItem hidemaxMenu = new ToolStripMenuItem("最大化窗口时自动隐藏");
        hidemaxMenu.Checked = hideOnMaximized;
        hidemaxMenu.Click += delegate { hideOnMaximized = !hideOnMaximized; hidemaxMenu.Checked = hideOnMaximized; CheckFullScreenAutoHide(); SaveSettings(); };
        barMenu.Items.Add(hidemaxMenu);
        barMenu.Items.Add("一键显示/隐藏（Ctrl+Alt+D）", null, delegate { ToggleAllByHotkey(); });
        barMenu.Items.Add(new ToolStripSeparator());
        barMenu.Items.Add("添加固定图标…", null, delegate { ShowAddPinnedDialog(); });
        unpinCustomMenu = new ToolStripMenuItem("取消固定此图标");
        unpinCustomMenu.Click += delegate { if (pinMenuTarget != null && pinMenuTarget.Pinned != null) RemovePinnedIcon(pinMenuTarget.Pinned); };
        barMenu.Items.Add(unpinCustomMenu);
        barMenu.Items.Add("恢复默认固定图标", null, delegate { ResetDefaultPinned(); });
        barMenu.Items.Add("退出 Dock", null, delegate { Close(); });

        winMenu.Items.Add("切换到该窗口", null, delegate { FocusWindow(menuWinHwnd); });
        winMenu.Items.Add("最小化", null, delegate { if (menuWinHwnd != IntPtr.Zero) M32.ShowWindow(menuWinHwnd, 6); });
        winMenu.Items.Add("关闭窗口", null, delegate { if (menuWinHwnd != IntPtr.Zero) M32.PostMessage(menuWinHwnd, 0x0010, IntPtr.Zero, IntPtr.Zero); });
        winMenu.Items.Add(new ToolStripSeparator());
        pinWinMenuItem = new ToolStripMenuItem("固定到 Dock");
        pinWinMenuItem.Click += delegate { if (menuWinHwnd != IntPtr.Zero) PinWindow(menuWinHwnd); };
        winMenu.Items.Add(pinWinMenuItem);
        winMenu.Opening += delegate { pinWinMenuItem.Enabled = menuWinHwnd != IntPtr.Zero && !IsWindowAlreadyPinned(menuWinHwnd); };

        AllowDrop = true;
        DragEnter += delegate(object s, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        };
        DragDrop += delegate(object s, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            bool changed = false;
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f) ?? "";
                if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) || ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                    if (AddCustomPinned(f)) changed = true;
            }
            if (changed) RefreshAfterPinnedChange();
        };

        tickTimer = new System.Windows.Forms.Timer();
        tickTimer.Interval = 16;
        tickTimer.Tick += OnTick;
        tickTimer.Start();

        syncTimer = new System.Windows.Forms.Timer();
        syncTimer.Interval = 1000;
        syncTimer.Tick += delegate { AdaptToScreen(); SyncWindows(false); ApplyThemeIfNeeded(); };
        syncTimer.Start();

        fsTimer = new Timer { Interval = 500 };
        fsTimer.Tick += delegate { CheckFullScreenAutoHide(); };
        fsTimer.Start();


        Shown += delegate
        {
            M32.RegisterHotKey(Handle, 1001, 0x3, 0x44); // Ctrl+Alt+D
            SetWindowDisplayAffinity(Handle, 0x0);
            SetWindowPos(Handle, (IntPtr)(-1), CenterLeft(Width), fixedTop, Width, Height, 0x0040);
            RenderAndPush();
        };
    }

    private static bool IsFullScreenAppActive(IntPtr ownHwnd)
    {
        IntPtr fg = M32.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == ownHwnd || !M32.IsWindowVisible(fg) || M32.IsIconic(fg)) return false;
        StringBuilder cls = new StringBuilder(128);
        M32.GetClassName(fg, cls, cls.Capacity);
        string c = cls.ToString();
        if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return false;

        M32.RCRECT r;
        if (!M32.GetWindowRect(fg, out r)) return false;
        IntPtr mon = M32.MonitorFromWindow(fg, 1);
        M32.MONINFO mi = new M32.MONINFO();
        mi.cb = Marshal.SizeOf(typeof(M32.MONINFO));
        if (!M32.GetMonitorInfo(mon, ref mi)) return false;
        return r.L <= mi.rMon.L + 2 && r.T <= mi.rMon.T + 2
            && r.R >= mi.rMon.R - 2 && r.B >= mi.rMon.B - 2;
    }

    private static bool IsMaximizedNormalApp(IntPtr ownHwnd)
    {
        IntPtr fg = M32.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == ownHwnd || !M32.IsWindowVisible(fg) || M32.IsIconic(fg) || !M32.IsZoomed(fg)) return false;
        StringBuilder cls = new StringBuilder(128);
        M32.GetClassName(fg, cls, cls.Capacity);
        string c = cls.ToString();
        return !(c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd");
    }

    private void CheckFullScreenAutoHide()
    {
        if (!IsHandleCreated) return;
        hiddenByFullScreen = IsFullScreenAppActive(Handle) || (hideOnMaximized && IsMaximizedNormalApp(Handle));
        SyncVisibility();
    }

    private void SyncVisibility()
    {
        if (!IsHandleCreated) return;
        bool shouldShow = !(hiddenByFullScreen || manualHidden);
        bool vis = M32.IsWindowVisible(Handle);
        if (shouldShow && !vis)
        {
            M32.ShowWindow(Handle, 4);
            SetWindowPos(Handle, (IntPtr)(-1), CenterLeft(Width), fixedTop, Width, Height, 0x0050);
            RenderAndPush();
        }
        else if (!shouldShow && vis)
        {
            if (toolbox != null && toolbox.Visible) toolbox.Hide();
            M32.ShowWindow(Handle, 0);
        }
    }

    private void ToggleAllByHotkey()
    {
        IntPtr clockHwnd = M32.FindWindow(null, "FrostClockWidget");
        bool anyVisible = M32.IsWindowVisible(Handle) || (clockHwnd != IntPtr.Zero && M32.IsWindowVisible(clockHwnd));
        manualHidden = anyVisible;
        SyncVisibility();
        if (clockHwnd != IntPtr.Zero)
            M32.PostMessage(clockHwnd, 0x8063, new IntPtr(manualHidden ? 1 : 0), IntPtr.Zero);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == 1001) // WM_HOTKEY
        {
            ToggleAllByHotkey();
            return;
        }
        if (m.Msg == 0x004A) // WM_COPYDATA
        {
            try
            {
                M32.CopyDataStruct cds = (M32.CopyDataStruct)Marshal.PtrToStructure(m.LParam, typeof(M32.CopyDataStruct));
                string payload = Marshal.PtrToStringUni(cds.lpData);
                if (!string.IsNullOrEmpty(payload) && payload.StartsWith("pin:", StringComparison.Ordinal))
                {
                    PinExternalFile(payload.Substring(4));
                    RenderAndPush(true);
                }
            }
            catch { }
            return;
        }
        base.WndProc(ref m);
    }

    private int CenterLeft(int w)
    {
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        return wa.Left + (wa.Width - w) / 2;
    }

    private void AdaptToScreen()
    {
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        float dpiScale = 1f;
        try { using (Graphics g = CreateGraphics()) dpiScale = g.DpiX / 96f; } catch { }
        if (dpiScale < 0.5f) dpiScale = 1f;

        int n = entries.Count > 0 ? entries.Count : pinned.Count;
        float natW = 40f + (n > 0 ? n * rawBaseSize + (n - 1) * rawSpacing : 0f) + (pinned.Count > 0 ? rawSepSlot - rawSpacing : 0f);
        float maxW = Math.Max(200f, wa.Width - 24f);
        float fit = natW > maxW ? maxW / natW : 1f;
        float k = dpiScale * fit;
        if (k > 1.25f) k = 1.25f;
        if (k < 0.4f) k = 0.4f;

        int newH = (int)Math.Round(96f * k);
        int newGap = (int)Math.Round(rawBottomGap * k);
        int newTop = wa.Bottom - newH - newGap;
        bool sizeChanged = (Math.Abs(k - lastK) > 0.001f);

        if (sizeChanged)
        {
            lastK = k;
            Height = newH;
            BaseSize = rawBaseSize * k;
            Spacing = Math.Max(2, (int)Math.Round(rawSpacing * k));
            SepSlot = Math.Max(6, (int)Math.Round(rawSepSlot * k));
            PadX = 20f * k;
        }
        if (fixedTop != newTop || sizeChanged || wa != lastDockWa)
        {
            fixedTop = newTop;
            lastDockWa = wa;
            if (IsHandleCreated)
            {
                SyncWindows(true);
                if (sizeChanged)
                    foreach (DockEntry d in entries) d.CurSize = BaseSize;
                LayoutEntries();
                RenderAndPush();
            }
        }
    }

    private void BuildPinned()
    {
        pinned.Clear();
        LoadRemovedPins();
        string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string edgeExe = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";
        if (!System.IO.File.Exists(edgeExe))
        {
            string e2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe");
            if (System.IO.File.Exists(e2)) edgeExe = e2;
        }

        pinned.Add(new MacAppItem { Name = "此电脑", Command = "explorer_thispc", ProcessName = "explorer", AlwaysNewWindow = true, Icon = LoadDllIcon(Path.Combine(windir, @"System32\imageres.dll"), 109) });
        pinned.Add(new MacAppItem { Name = "Edge 浏览器", Command = edgeExe, ProcessName = "msedge", AlwaysNewWindow = false, Icon = LoadExeIcon(edgeExe) });
        pinned.Add(new MacAppItem { Name = "记事本", Command = "notepad.exe", ProcessName = "notepad", AlwaysNewWindow = false, Icon = LoadAppxIcon("Microsoft.WindowsNotepad_*", new string[] { "*AppList.targetsize-256_altform-unplated.png" }, Path.Combine(windir, @"System32\notepad.exe")) });
        pinned.Add(new MacAppItem { Name = "计算器", Command = "calc.exe", ProcessName = "CalculatorApp", AlwaysNewWindow = false, Icon = LoadAppxIcon("Microsoft.WindowsCalculator_*", new string[] { "*AppList.targetsize-256_altform-unplated.png" }, Path.Combine(windir, @"System32\calc.exe")) });
        pinned.Add(new MacAppItem { Name = "终端", Command = "wt.exe", ProcessName = "WindowsTerminal", AlwaysNewWindow = false, Icon = LoadAppxIcon("Microsoft.WindowsTerminal_*", new string[] { "*targetsize-256_altform-unplated.png", "*Square44x44Logo.targetsize-256.png", "*Square150x150Logo.scale-200.png" }, Path.Combine(windir, @"System32\cmd.exe")) });
        pinned.Add(new MacAppItem { Name = "应用商店", Command = "ms-windows-store:", ProcessName = "WinStore.App", AlwaysNewWindow = true, Icon = LoadAppxIcon("Microsoft.WindowsStore_*", new string[] { "*AppList.targetsize-256_altform-unplated.png", "*Square150x150Logo.scale-200.png" }, null) });
        pinned.Add(new MacAppItem { Name = "系统设置", Command = "ms-settings:", ProcessName = "SystemSettings", AlwaysNewWindow = false, Icon = LoadExeIcon(Path.Combine(windir, @"ImmersiveControlPanel\SystemSettings.exe")) });
        LoadCustomPinnedFromDisk();
        pinned.Add(new MacAppItem { Name = "工具箱", Command = "__toolbox__", ProcessName = "__toolbox__", AlwaysNewWindow = true, Icon = MacIconFactory.Toolbox() });
        ApplyRemovedPins();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint PrivateExtractIcons(string szFileName, int nIconIndex, int cxIcon, int cyIcon, IntPtr[] phicon, int[] piconid, uint nIcons, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    internal Bitmap LoadDllIcon(string dllPath, int iconIndex)
    {
        try
        {
            IntPtr[] handles = new IntPtr[1];
            int[] ids = new int[1];
            uint cnt = PrivateExtractIcons(dllPath, -Math.Abs(iconIndex), 256, 256, handles, ids, 1, 0);
            if (cnt > 0 && handles[0] != IntPtr.Zero)
            {
                using (Icon ic = (Icon)Icon.FromHandle(handles[0]).Clone())
                {
                    DestroyIcon(handles[0]);
                    return NormalizeIcon(ic.ToBitmap());
                }
            }
        }
        catch { }
        return LoadExeIcon(dllPath);
    }

    private Bitmap ExtractLargeExeIcon(string exePath)
    {
        if (string.IsNullOrEmpty(exePath) || !System.IO.File.Exists(exePath)) return null;
        try
        {
            IntPtr[] handles = new IntPtr[1]; int[] ids = new int[1];
            uint cnt = PrivateExtractIcons(exePath, 0, 256, 256, handles, ids, 1, 0);
            if (cnt > 0 && handles[0] != IntPtr.Zero)
            {
                using (Icon ic = (Icon)Icon.FromHandle(handles[0]).Clone())
                {
                    DestroyIcon(handles[0]);
                    return ic.ToBitmap();
                }
            }
        }
        catch { }
        return null;
    }

    private Bitmap LoadExeIcon(string exePath)
    {
        try
        {
            Bitmap big = ExtractLargeExeIcon(exePath);
            if (big != null)
            {
                bool ok = IsUsableIcon(big);
                if (ok) return NormalizeIcon(big);
                big.Dispose();
            }
            if (!string.IsNullOrEmpty(exePath) && System.IO.File.Exists(exePath))
            {
                using (Icon ic = Icon.ExtractAssociatedIcon(exePath))
                    if (ic != null) return NormalizeIcon(ic.ToBitmap());
            }
        }
        catch { }
        return FallbackTile("App");
    }

    private Bitmap LoadAppxIcon(string pkgPrefix, string[] patterns, string fallbackExe)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        List<string> pkgNames = new List<string>();
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
            {
                if (key != null)
                    foreach (string name in key.GetSubKeyNames())
                        if (name.StartsWith(pkgPrefix.TrimEnd('*'), StringComparison.OrdinalIgnoreCase)) pkgNames.Add(name);
            }
        }
        catch { }

        pkgNames.Sort(StringComparer.OrdinalIgnoreCase);
        foreach (string pkgName in pkgNames)
        {
            string pkgDir = Path.Combine(root, pkgName);
            foreach (string pattern in patterns)
            {
                try
                {
                    string[] files = Directory.GetFiles(pkgDir, pattern, SearchOption.AllDirectories);
                    List<string> filtered = new List<string>();
                    foreach (string f in files) if (!Path.GetFileName(f).Contains("_contrast")) filtered.Add(f);
                    if (filtered.Count > 0)
                    {
                        filtered.Sort(StringComparer.OrdinalIgnoreCase);
                        using (Bitmap b = new Bitmap(filtered[filtered.Count - 1]))
                            return NormalizeIcon(CloneBitmap(b));
                    }
                }
                catch { }
            }
        }
        if (!string.IsNullOrEmpty(fallbackExe)) return LoadExeIcon(fallbackExe);
        return FallbackTile("S");
    }

    internal Bitmap LoadDllIconByIndex(string dllPath, int index)
    {
        try
        {
            IntPtr[] handles = new IntPtr[1]; int[] ids = new int[1];
            uint cnt = PrivateExtractIcons(dllPath, index, 256, 256, handles, ids, 1, 0);
            if (cnt > 0 && handles[0] != IntPtr.Zero)
            {
                using (Icon ic = (Icon)Icon.FromHandle(handles[0]).Clone())
                {
                    DestroyIcon(handles[0]);
                    return NormalizeIcon(ic.ToBitmap());
                }
            }
        }
        catch { }
        return null;
    }

    internal Bitmap LoadToolboxIcon(int kind)
    {
        string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string sys32 = Path.Combine(windir, "System32");
        string imageres = Path.Combine(sys32, "imageres.dll");
        try
        {
            switch (kind)
            {
                case 0: // 屏幕截图：Snipping Tool 官方无底板图标
                {
                    Bitmap b = LoadAppxAssetsIcon("Microsoft.ScreenSketch_*", new string[] { "*AppList.targetsize-256_altform-unplated.png", "*targetsize-256_altform-unplated.png" });
                    return b != null ? b : LoadDllIcon(imageres, 498);
                }
                case 1: // 任务管理器：taskmgr.exe 官方图标资源 30651
                    return LoadDllIcon(Path.Combine(sys32, "taskmgr.exe"), 30651);
                case 2: // 控制面板：官方图标资源 27
                    return LoadDllIcon(imageres, 27);
                case 3: // 设备管理器：蓝屏显示器图标（正索引 104）
                    return LoadDllIconByIndex(imageres, 104);
                case 4: // 系统信息：msinfo32.exe 索引 0 原版图标
                    return LoadDllIcon(Path.Combine(sys32, "msinfo32.exe"), 0);
                case 5: // 下载目录：带白色向下箭头的下载文件夹（正索引 175）
                    return LoadDllIconByIndex(imageres, 175);
                case 6: // 临时目录：经典黄色文件夹（正索引 3）
                    return LoadDllIconByIndex(imageres, 3);
                default: // 画图工具：Win11 调色盘官方无底板图标
                {
                    Bitmap b = LoadAppxAssetsIcon("Microsoft.Paint_*", new string[] { "*AppList.targetsize-256_altform-unplated.png", "*targetsize-256_altform-unplated.png" });
                    return b != null ? b : LoadExeIcon(Path.Combine(sys32, "mspaint.exe"));
                }
            }
        }
        catch { return null; }
    }

    private Bitmap LoadAppxAssetsIcon(string pkgPrefix, string[] patterns)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        List<string> pkgNames = new List<string>();
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
            {
                if (key != null)
                    foreach (string name in key.GetSubKeyNames())
                        if (name.StartsWith(pkgPrefix.TrimEnd('*'), StringComparison.OrdinalIgnoreCase)) pkgNames.Add(name);
            }
        }
        catch { }
        pkgNames.Sort(StringComparer.OrdinalIgnoreCase);
        foreach (string pkgName in pkgNames)
        {
            string assetsDir = Path.Combine(Path.Combine(root, pkgName), "Assets");
            foreach (string pattern in patterns)
            {
                try
                {
                    string[] files = Directory.GetFiles(assetsDir, pattern, SearchOption.TopDirectoryOnly);
                    List<string> filtered = new List<string>();
                    foreach (string f in files) if (!Path.GetFileName(f).Contains("_contrast")) filtered.Add(f);
                    if (filtered.Count > 0)
                    {
                        filtered.Sort(StringComparer.OrdinalIgnoreCase);
                        using (Bitmap b = new Bitmap(filtered[filtered.Count - 1]))
                            return NormalizeIcon(CloneBitmap(b));
                    }
                }
                catch { }
            }
        }
        return null;
    }

    private Bitmap CloneBitmap(Bitmap b)
    {
        Bitmap c = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(c)) g.DrawImageUnscaled(b, 0, 0);
        return c;
    }

    private Bitmap FallbackTile(string txt)
    {
        Bitmap b = new Bitmap(64, 64);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush br = new SolidBrush(Color.FromArgb(0, 120, 215))) g.FillEllipse(br, 4, 4, 56, 56);
            using (Font f = new Font("Arial", 22, FontStyle.Bold))
            using (Brush w = new SolidBrush(Color.White)) g.DrawString(txt.Substring(0, 1), f, w, 22, 18);
        }
        return b;
    }

    private void LoadInitialEntries()
    {
        entries.Clear();
        foreach (MacAppItem app in pinned)
            entries.Add(new DockEntry { Key = "P:" + app.Name, Name = app.Name, Pinned = app, Icon = (Bitmap)app.Icon.Clone(), CurSize = BaseSize, IsRunning = app.Command == "__toolbox__" ? false : IsAppRunning(app), IsToolbox = app.Command == "__toolbox__" });
    }

    private void SyncWindows(bool force)
    {
        List<KeyValuePair<IntPtr, string>> wins = EnumWindowsList();
        HashSet<string> winKeys = new HashSet<string>();
        foreach (var kv in wins) winKeys.Add("W:" + kv.Key.ToInt64());

        List<DockEntry> next = new List<DockEntry>();
        foreach (DockEntry e in entries)
        {
            if (e.Pinned != null) { e.IsRunning = e.Pinned.Command == "__toolbox__" ? (toolbox != null && toolbox.Visible) : IsAppRunning(e.Pinned); next.Add(e); }
            else if (winKeys.Contains(e.Key)) { e.Name = GetTitleOf(e.Hwnd); next.Add(e); }
            else if (e.Icon != null) e.Icon.Dispose();
        }

        HashSet<string> existing = new HashSet<string>();
        foreach (DockEntry e in next) existing.Add(e.Key);
        foreach (var kv in wins)
        {
            string k = "W:" + kv.Key.ToInt64();
            if (!existing.Contains(k))
                next.Add(new DockEntry { Key = k, Name = kv.Value, Hwnd = kv.Key, Icon = GetWindowIconWrapped(kv.Key), CurSize = BaseSize, IsRunning = true });
        }
        bool same = next.Count == entries.Count;
        if (same)
            for (int i = 0; i < next.Count; i++)
                if (!ReferenceEquals(next[i], entries[i])) { same = false; break; }
        entries = next;

        bool hasUnpinnedWin = pinned.Count > 0 && entries.Count > pinned.Count;
        float bx = PadX;
        for (int i = 0; i < entries.Count; i++)
        {
            entries[i].BaseCenterX = bx + BaseSize / 2f;
            bx += BaseSize + Spacing;
            if (hasUnpinnedWin && i == pinned.Count - 1) bx += SepSlot - Spacing;
        }
        if (force || !same) { LayoutEntries(); if (IsHandleCreated && Visible) RenderAndPush(); }
    }

    private void LayoutEntries()
    {
        bool hasUnpinnedWin = pinned.Count > 0 && entries.Count > pinned.Count;
        float sum = PadX * 2;
        for (int i = 0; i < entries.Count; i++)
        {
            sum += entries[i].CurSize;
            if (i < entries.Count - 1) sum += Spacing;
            if (hasUnpinnedWin && i == pinned.Count - 1) sum += SepSlot - Spacing;
        }
        int newW = (int)Math.Round(sum);
        SetWindowPos(Handle, (IntPtr)(-1), CenterLeft(newW), fixedTop, newW, Height, 0x0040); // SHOWWINDOW|NOACTIVATE

        float x = PadX;
        for (int i = 0; i < entries.Count; i++)
        {
            entries[i].CurLeft = x;
            x += entries[i].CurSize + Spacing;
            if (hasUnpinnedWin && i == pinned.Count - 1) x += SepSlot - Spacing;
        }
    }

    private float BaseSizeVal() { return BaseSize; }
    private float MagRadiusVal() { return MagRadius * lastK; }

    private void OnTick(object sender, EventArgs e)
    {
        if (hiddenByFullScreen) { lastTickStamp = Stopwatch.GetTimestamp(); return; }
        long nowStamp = Stopwatch.GetTimestamp();
        float dt = (float)(nowStamp - lastTickStamp) / Stopwatch.Frequency;
        lastTickStamp = nowStamp;
        if (dt <= 0f || dt > 0.05f) dt = 0.016f;
        float smooth = 1f - (float)Math.Exp(-dt * 22f);
        Point local = PointToClient(Cursor.Position);
        bool inZone = local.Y >= -18 && local.Y <= Height + 18 && local.X >= 0 && local.X <= Width;
        bool changed = false;

        for (int i = 0; i < entries.Count; i++)
        {
            DockEntry d = entries[i];
            float target = BaseSizeVal();
            if (inZone)
            {
                float dist = Math.Abs(local.X - d.BaseCenterX);
                float mr = MagRadiusVal();
                if (dist < mr)
                {
                    float u = dist / mr;
                    target = BaseSizeVal() + MaxGrow * lastK * (0.5f + 0.5f * (float)Math.Cos(Math.PI * u));
                }
            }
            float diff = target - d.CurSize;
            if (Math.Abs(diff) > 0.06f) { d.CurSize += diff * smooth; changed = true; }
            else if (d.CurSize != target) { d.CurSize = target; changed = true; }

            if (d.BounceTime > 0f)
            {
                d.BounceTime += dt;
                if (d.BounceTime >= 0.72f) d.BounceTime = 0f;
                changed = true;
            }
        }
        if (changed)
        {
            LayoutEntries();
            RenderAndPush(false); // 动画帧复用缓存底板，避免自截残影和卡顿
        }
        else if ((DateTime.Now - lastBgRefresh).TotalMilliseconds > 600)
        {
            RenderAndPush(true); // 静止时隔 600ms 才刷新一次底层磨砂背景
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        toolTip.Hide(this);
    }

    private DockEntry HitTest(Point pt)
    {
        foreach (DockEntry d in entries)
            if (pt.X >= d.CurLeft - 6 && pt.X <= d.CurLeft + d.CurSize + 6 && pt.Y >= 0 && pt.Y <= Height - 4)
                return d;
        return null;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        DockEntry hit = HitTest(e.Location);
        if (e.Button == MouseButtons.Left && hit != null)
        {
            if (!hit.IsToolbox) hit.BounceTime = 0.0001f; // 点击立即起跳，不等启动结果
            RenderAndPush(false);
            if (hit.Pinned != null) ClickPinned(hit);
            else ClickWindow(hit);
        }
        RenderAndPush(false);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            DockEntry hit = HitTest(e.Location);
            pinMenuTarget = (hit != null && hit.Pinned != null) ? hit : null;
            if (hit != null && hit.Hwnd != IntPtr.Zero)
            {
                menuWinHwnd = hit.Hwnd;
                winMenu.Show(this, e.Location);
            }
            else barMenu.Show(this, e.Location);
        }
        base.OnMouseUp(e);
    }

    private void ClickWindow(DockEntry hit)
    {
        IntPtr h = hit.Hwnd;
        if (!IsWindow(h)) return;
        if (M32.IsIconic(h)) FocusWindow(h);
        else if (M32.GetForegroundWindow() == h) M32.ShowWindow(h, 6);
        else FocusWindow(h);
    }

    private void ToggleToolbox()
    {
        if (toolbox == null || toolbox.IsDisposed) toolbox = new ToolboxForm(this);
        if (toolbox.Visible)
        {
            toolbox.Hide();
            SyncToolboxDot(false);
        }
        else
        {
            SyncToolboxDot(true);
            toolbox.Location = new Point(CenterLeft(toolbox.Width), fixedTop - toolbox.Height - 8);
            toolbox.Show(); // CreateParams 带 WS_EX_NOACTIVATE，显示但不抢焦点
            toolbox.RenderPanel();
        }
    }

    public bool LightTheme { get { return isLight; } }

    public void NotifyToolboxHidden()
    {
        SyncToolboxDot(false);
    }

    private void SyncToolboxDot(bool state)
    {
        foreach (DockEntry d in entries)
            if (d.IsToolbox) { d.IsRunning = state; break; }
    }

    private string PinnedFilePath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pinned_apps.ini"); }
    }

    private bool IsCustomPinned(MacAppItem app)
    {
        return app != null && app.Command != null && customPinnedKeys.Contains(app.Command);
    }

    private static string ResolveShortcut(string lnkPath)
    {
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return null;
            object shell = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            if (sc != null)
            {
                object tp = sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null);
                string s = tp as string;
                if (!string.IsNullOrEmpty(s) && File.Exists(s)) return s;
            }
        }
        catch { }
        return null;
    }

    private void LoadCustomPinnedFromDisk()
    {
        try
        {
            if (!File.Exists(PinnedFilePath)) return;
            foreach (string line in File.ReadAllLines(PinnedFilePath, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split(new char[] { '\t' }, 2);
                string path = parts[0].Trim();
                string name = parts.Length > 1 ? parts[1].Trim() : null;
                if (path.Length > 0) AddCustomPinned(path, name);
            }
        }
        catch { }
    }

    private void SaveCustomPinned()
    {
        try
        {
            List<string> lines = new List<string>();
            foreach (MacAppItem app in pinned)
                if (IsCustomPinned(app)) lines.Add(app.Command + "\t" + app.Name);
            File.WriteAllLines(PinnedFilePath, lines.ToArray(), Encoding.UTF8);
        }
        catch { }
    }

    private bool AddCustomPinned(string rawPath) { return AddCustomPinned(rawPath, null); }

    private bool AddCustomPinned(string rawPath, string customName)
    {
        if (string.IsNullOrWhiteSpace(rawPath)) return false;
        string full = rawPath.Trim().Trim('"');
        if (string.Equals(full, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) return false;

        string exeTarget = null;
        if (full.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            exeTarget = ResolveShortcut(full);
            if (!string.IsNullOrEmpty(exeTarget)) full = exeTarget;
        }
        if (!File.Exists(full)) return false;

        string procName = Path.GetFileNameWithoutExtension(full);
        foreach (MacAppItem a in pinned)
        {
            if (a.Command == "__toolbox__") continue;
            if (string.Equals(a.Command, full, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(procName) && string.Equals(a.ProcessName, procName, StringComparison.OrdinalIgnoreCase)) return false;
        }

        string name = customName;
        if (string.IsNullOrEmpty(name))
        {
            try
            {
                FileVersionInfo vi = FileVersionInfo.GetVersionInfo(full);
                if (vi != null && !string.IsNullOrEmpty(vi.FileDescription)) name = vi.FileDescription.Trim();
            }
            catch { }
        }
        if (string.IsNullOrEmpty(name)) name = procName;

        Bitmap ic = LoadExeIcon(full);
        MacAppItem item = new MacAppItem { Name = name, Command = full, ProcessName = procName, AlwaysNewWindow = false, Icon = ic };
        int tbIdx = pinned.FindIndex(a => a.Command == "__toolbox__");
        if (tbIdx >= 0) pinned.Insert(tbIdx, item); else pinned.Add(item);
        customPinnedKeys.Add(full);
        return true;
    }

    private string RemovedPinsFilePath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "removed_pins.ini"); }
    }

    private void LoadRemovedPins()
    {
        removedPinKeys.Clear();
        try
        {
            if (!File.Exists(RemovedPinsFilePath)) return;
            foreach (string line in File.ReadAllLines(RemovedPinsFilePath, Encoding.UTF8))
            {
                string k = line.Trim();
                if (k.Length > 0) removedPinKeys.Add(k);
            }
        }
        catch { }
    }

    private void SaveRemovedPins()
    {
        try { File.WriteAllLines(RemovedPinsFilePath, new List<string>(removedPinKeys).ToArray(), Encoding.UTF8); }
        catch { }
    }

    private void ApplyRemovedPins()
    {
        if (removedPinKeys.Count == 0) return;
        for (int i = pinned.Count - 1; i >= 0; i--)
        {
            MacAppItem a = pinned[i];
            if (a.Command != "__toolbox__" && removedPinKeys.Contains(a.Command))
            {
                customPinnedKeys.Remove(a.Command);
                pinned.RemoveAt(i);
            }
        }
    }

    private void RemovePinnedIcon(MacAppItem app)
    {
        if (app == null || app.Command == "__toolbox__") return;
        customPinnedKeys.Remove(app.Command);
        removedPinKeys.Add(app.Command);
        pinned.Remove(app);
        RefreshAfterPinnedChange();
    }

    private void ResetDefaultPinned()
    {
        customPinnedKeys.Clear();
        removedPinKeys.Clear();
        SaveCustomPinned();
        SaveRemovedPins();
        BuildPinned();
        RefreshAfterPinnedChange();
    }

    private void RefreshAfterPinnedChange()
    {
        SaveCustomPinned();
        SaveRemovedPins();
        LoadInitialEntries();
        SyncWindows(true);
        AdaptToScreen();
        LayoutEntries();
        RenderAndPush(true);
    }

    public void PinExternalFile(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && AddCustomPinned(path))
            {
                RefreshAfterPinnedChange();
                foreach (DockEntry de in entries)
                {
                    if (de.Pinned != null && IsCustomPinned(de.Pinned) && path.IndexOf(de.Pinned.ProcessName, StringComparison.OrdinalIgnoreCase) >= 0)
                        de.BounceTime = 0.0001f;
                }
                RenderAndPush(false);
            }
        }
        catch { }
    }

    private void ShowAddPinnedDialog()
    {
        using (OpenFileDialog ofd = new OpenFileDialog())
        {
            ofd.Title = "选择要固定到 Dock 的应用";
            ofd.Filter = "应用程序与快捷方式 (*.exe;*.lnk)|*.exe;*.lnk|所有文件 (*.*)|*.*";
            ofd.Multiselect = true;
            if (ofd.ShowDialog(this) != DialogResult.OK) return;
            bool changed = false;
            foreach (string f in ofd.FileNames) if (AddCustomPinned(f)) changed = true;
            if (changed) RefreshAfterPinnedChange();
        }
    }

    private bool IsWindowAlreadyPinned(IntPtr hWnd)
    {
        uint pid; M32.GetWindowThreadProcessId(hWnd, out pid);
        string exePath = GetWindowExePath(hWnd, pid);
        string pName = !string.IsNullOrEmpty(exePath) ? Path.GetFileNameWithoutExtension(exePath) : null;
        foreach (MacAppItem a in pinned)
        {
            if (a.Command == "__toolbox__") continue;
            if (!string.IsNullOrEmpty(exePath) && string.Equals(a.Command, exePath, StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrEmpty(pName) && string.Equals(a.ProcessName, pName, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void PinWindow(IntPtr hWnd)
    {
        uint pid; M32.GetWindowThreadProcessId(hWnd, out pid);
        string exePath = GetWindowExePath(hWnd, pid);
        if (!string.IsNullOrEmpty(exePath) && AddCustomPinned(exePath)) RefreshAfterPinnedChange();
    }

    private void ClickPinned(DockEntry entry)
    {
        MacAppItem app = entry.Pinned;
        if (app.Command == "__toolbox__")
        {
            ToggleToolbox();
            return;
        }
        if (!app.AlwaysNewWindow)
        {
            foreach (Process p in Process.GetProcessesByName(app.ProcessName))
            {
                if (p.MainWindowHandle != IntPtr.Zero)
                {
                    if (M32.GetForegroundWindow() == p.MainWindowHandle)
                        M32.ShowWindow(p.MainWindowHandle, 6);
                    else
                        FocusWindow(p.MainWindowHandle);
                    return;
                }
            }
        }
        string cmd = app.Command;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                if (cmd == "explorer_thispc")
                    Process.Start("explorer.exe", "shell:MyComputerFolder");
                else if (cmd == "wt.exe")
                {
                    try { Process.Start(new ProcessStartInfo("wt.exe") { UseShellExecute = true }); }
                    catch { Process.Start("cmd.exe"); }
                }
                else
                    Process.Start(new ProcessStartInfo(cmd) { UseShellExecute = true });
            }
            catch { }
        });

    }

    private void FocusWindow(IntPtr h)
    {
        if (h == IntPtr.Zero) return;
        if (M32.IsIconic(h)) M32.ShowWindow(h, 9);
        M32.SetForegroundWindow(h);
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

    private bool WindowTreeHasPid(IntPtr h, HashSet<uint> pids, int depth)
    {
        if (h == IntPtr.Zero || depth > 4) return false;
        uint pid; M32.GetWindowThreadProcessId(h, out pid);
        if (pids.Contains(pid)) return true;
        IntPtr child = M32.GetWindow(h, 5);
        int guard = 0;
        while (child != IntPtr.Zero && guard++ < 50)
        {
            if (WindowTreeHasPid(child, pids, depth + 1)) return true;
            child = M32.GetWindow(child, 2);
        }
        return false;
    }

    private bool HasVisibleWindowForPids(HashSet<uint> pids)
    {
        bool found = false;
        M32.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!M32.IsWindowVisible(h) || h == Handle) return true;
            if (WindowTreeHasPid(h, pids, 0)) { found = true; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private List<KeyValuePair<IntPtr, string>> EnumWindowsList()
    {
        List<KeyValuePair<IntPtr, string>> list = new List<KeyValuePair<IntPtr, string>>();
        HashSet<uint> pinnedPids = new HashSet<uint>();
        foreach (MacAppItem app in pinned)
        {
            if (app.Command == "__toolbox__") continue;
            try { foreach (Process proc in Process.GetProcessesByName(app.ProcessName)) pinnedPids.Add((uint)proc.Id); } catch { }
        }
        M32.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (h == Handle) return true;
            if (pinnedPids.Count > 0 && WindowTreeHasPid(h, pinnedPids, 0)) return true;
            if (!M32.IsWindowVisible(h)) return true;
            if (M32.GetWindow(h, 4) != IntPtr.Zero) return true;
            int ex = M32.GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;
            int cloaked = 0;
            M32.DwmGetWindowAttribute(h, 14, out cloaked, 4);
            if (cloaked != 0) return true;
            int len = M32.GetWindowTextLength(h);
            if (len == 0) return true;
            StringBuilder sb = new StringBuilder(len + 1);
            M32.GetWindowText(h, sb, sb.Capacity);
            string t = sb.ToString().Trim();
            if (t == "FrostClockWidget") return true;
            if (toolbox != null && toolbox.IsHandleCreated && h == toolbox.Handle) return true;
            if (t.Length > 0) list.Add(new KeyValuePair<IntPtr, string>(h, t));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private string GetTitleOf(IntPtr h)
    {
        int len = M32.GetWindowTextLength(h);
        if (len == 0) return "窗口";
        StringBuilder sb = new StringBuilder(len + 1);
        M32.GetWindowText(h, sb, sb.Capacity);
        string s = sb.ToString();
        return s.Length > 22 ? s.Substring(0, 21) + "…" : s;
    }

    private bool IsAppRunning(MacAppItem app)
    {
        try
        {
            HashSet<uint> pids = new HashSet<uint>();
            foreach (Process proc in Process.GetProcessesByName(app.ProcessName))
            {
                if (proc.MainWindowHandle != IntPtr.Zero) return true;
                pids.Add((uint)proc.Id);
            }
            if (pids.Count > 0 && HasVisibleWindowForPids(pids)) return true;
        }
        catch { }
        return false;
    }

    private bool IsUsableIcon(Bitmap b)
    {
        if (b == null || b.Width <= 0 || b.Height <= 0) return false;
        try
        {
            using (Bitmap t = new Bitmap(16, 16, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(t)) { g.DrawImage(b, 0, 0, 16, 16); }
                var bd = t.LockBits(new Rectangle(0, 0, 16, 16), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                byte[] px = new byte[bd.Stride * 16];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                t.UnlockBits(bd);
                for (int i = 3; i < px.Length; i += 4) if (px[i] > 20) return true;
            }
        }
        catch { }
        return false;
    }

    private string GetExePathForPid(uint pid)
    {
        try { string p = Process.GetProcessById((int)pid).MainModule.FileName; if (!string.IsNullOrEmpty(p)) return p; } catch { }
        IntPtr hp = M32.OpenProcess(0x1000, false, pid);
        if (hp != IntPtr.Zero)
        {
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (M32.QueryFullProcessImageName(hp, 0, sb, ref size)) return sb.ToString();
            }
            catch { }
            finally { M32.CloseHandle(hp); }
        }
        return null;
    }

    private string GetWindowExePath(IntPtr hWnd, uint pid)
    {
        string exePath = GetExePathForPid(pid);
        if (!string.IsNullOrEmpty(exePath) && exePath.IndexOf("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) < 0)
            return exePath;
        IntPtr child = M32.GetWindow(hWnd, 5);
        int guard = 0;
        while (child != IntPtr.Zero && guard++ < 50)
        {
            uint cpid; M32.GetWindowThreadProcessId(child, out cpid);
            if (cpid != pid)
            {
                string cp = GetExePathForPid(cpid);
                if (!string.IsNullOrEmpty(cp) && cp.IndexOf("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) < 0) return cp;
            }
            child = M32.GetWindow(child, 2);
        }
        return exePath;
    }

    private Bitmap GetWindowIconWrapped(IntPtr hWnd)
    {
        Bitmap found = null;
        try
        {
            uint pid; M32.GetWindowThreadProcessId(hWnd, out pid);
            string exePath = GetWindowExePath(hWnd, pid);

            List<Bitmap> wmCands = new List<Bitmap>();
            int[] wmIconTypes = new int[] { 1, 2, 0 };
            foreach (int wt in wmIconTypes)
            {
                IntPtr res;
                M32.SendMessageTimeout(hWnd, 0x007F, (IntPtr)wt, IntPtr.Zero, 2, 100, out res);
                if (res == IntPtr.Zero) continue;
                try
                {
                    using (Icon ic = (Icon)Icon.FromHandle(res).Clone())
                    {
                        Bitmap b = ic.ToBitmap();
                        if (IsUsableIcon(b)) wmCands.Add(b); else b.Dispose();
                    }
                }
                catch { }
            }
            foreach (Bitmap b in wmCands)
                if (b.Width >= 64) { found = b; break; }

            if (found == null)
            {
                Bitmap big = ExtractLargeExeIcon(exePath);
                if (big != null)
                {
                    if (IsUsableIcon(big)) found = big; else big.Dispose();
                }
            }

            if (found == null)
            {
                foreach (Bitmap b in wmCands)
                {
                    if (!ReferenceEquals(b, found)) { found = b; break; }
                }
            }
            foreach (Bitmap b in wmCands)
                if (!ReferenceEquals(b, found)) b.Dispose();

            if (found == null)
            {
                foreach (int clsIdx in new int[] { -14, -34 })
                {
                    IntPtr hc = IntPtr.Zero;
                    try { hc = M32.GetClassLongPtr(hWnd, clsIdx); } catch { }
                    if (hc == IntPtr.Zero) continue;
                    try
                    {
                        using (Icon ic = (Icon)Icon.FromHandle(hc).Clone())
                        {
                            Bitmap b = ic.ToBitmap();
                            if (IsUsableIcon(b)) { found = b; break; }
                            b.Dispose();
                        }
                    }
                    catch { }
                }
            }

            if (found == null && !string.IsNullOrEmpty(exePath) && System.IO.File.Exists(exePath))
            {
                try
                {
                    using (Icon ic = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ic != null)
                        {
                            Bitmap b = ic.ToBitmap();
                            if (IsUsableIcon(b)) found = b; else b.Dispose();
                        }
                    }
                }
                catch { }
            }

            if (found == null)
            {
                try { using (Icon ic = (Icon)SystemIcons.Application.Clone()) found = ic.ToBitmap(); } catch { }
            }
        }
        catch { }
        if (found == null) return new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        return NormalizeIcon(found);
    }

    // 裁掉透明边距并按宽高比居中缩放到统一 128x128 画布，保证图标视觉大小与中心一致
    private Bitmap NormalizeIcon(Bitmap src)
    {
        const int C = 128, pad = 4;
        Bitmap dst = new Bitmap(C, C, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        if (src == null) return dst;

        int minX = src.Width, minY = src.Height, maxX = -1, maxY = -1;
        BitmapData bd = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        int stride = bd.Stride;
        byte[] px = new byte[stride * src.Height];
        Marshal.Copy(bd.Scan0, px, 0, px.Length);
        src.UnlockBits(bd);

        for (int y = 0; y < src.Height; y++)
        {
            int row = y * stride;
            for (int x = 0; x < src.Width; x++)
            {
                if (px[row + x * 4 + 3] > 20)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        Rectangle crop = (maxX >= minX && maxY >= minY) ? new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1) : new Rectangle(0, 0, src.Width, src.Height);
        int avail = C - pad * 2;
        float scale = Math.Min(avail / (float)crop.Width, avail / (float)crop.Height);
        int dw = Math.Max(1, (int)Math.Round(crop.Width * scale));
        int dh = Math.Max(1, (int)Math.Round(crop.Height * scale));
        Rectangle dr = new Rectangle((C - dw) / 2, (C - dh) / 2, dw, dh);

        using (Graphics g = Graphics.FromImage(dst))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.DrawImage(src, dr, crop, GraphicsUnit.Pixel);
        }
        src.Dispose();
        return dst;
    }

    private Bitmap CaptureBackgroundBlurred(int w, int h, int radius)
    {
        Bitmap bg = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bg))
            g.CopyFromScreen(Left, Top, 0, 0, new Size(w, h));
        BoxBlurInPlace(bg, radius);
        BoxBlurInPlace(bg, radius);
        BoxBlurInPlace(bg, radius);
        return bg;
    }

    public static void BoxBlurInPlace(Bitmap bmp, int r)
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
            int row = y * stride;
            int a = 0, rr = 0, gg = 0, bb = 0;
            for (int x = -r; x <= r; x++)
            {
                int xx = x < 0 ? 0 : (x >= w ? w - 1 : x);
                int p = src[row + xx];
                a += (p >> 24) & 0xFF; rr += (p >> 16) & 0xFF; gg += (p >> 8) & 0xFF; bb += p & 0xFF;
            }
            for (int x = 0; x < w; x++)
            {
                tmp[y * w + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                int addX = x + r + 1; if (addX >= w) addX = w - 1;
                int subX = x - r; if (subX < 0) subX = 0;
                int pa = src[row + addX], ps = src[row + subX];
                a += ((pa >> 24) & 0xFF) - ((ps >> 24) & 0xFF);
                rr += ((pa >> 16) & 0xFF) - ((ps >> 16) & 0xFF);
                gg += ((pa >> 8) & 0xFF) - ((ps >> 8) & 0xFF);
                bb += (pa & 0xFF) - (ps & 0xFF);
            }
        }
        for (int x = 0; x < w; x++)
        {
            int a = 0, rr = 0, gg = 0, bb = 0;
            for (int y = -r; y <= r; y++)
            {
                int yy = y < 0 ? 0 : (y >= h ? h - 1 : y);
                int p = tmp[yy * w + x];
                a += (p >> 24) & 0xFF; rr += (p >> 16) & 0xFF; gg += (p >> 8) & 0xFF; bb += p & 0xFF;
            }
            for (int y = 0; y < h; y++)
            {
                dst[y * stride + x] = (a / div << 24) | (rr / div << 16) | (gg / div << 8) | (bb / div);
                int addY = y + r + 1; if (addY >= h) addY = h - 1;
                int subY = y - r; if (subY < 0) subY = 0;
                int pa = tmp[addY * w + x], ps = tmp[subY * w + x];
                a += ((pa >> 24) & 0xFF) - ((ps >> 24) & 0xFF);
                rr += ((pa >> 16) & 0xFF) - ((ps >> 16) & 0xFF);
                gg += ((pa >> 8) & 0xFF) - ((ps >> 8) & 0xFF);
                bb += (pa & 0xFF) - (ps & 0xFF);
            }
        }
        Marshal.Copy(dst, 0, data.Scan0, dst.Length);
        bmp.UnlockBits(data);
    }

    private void RenderAndPush() { RenderAndPush(true); }

    private void RenderAndPush(bool refreshBg)
    {
        if (hiddenByFullScreen) return;
        lastBgCapture = DateTime.Now;
        int w = Width, h = Height;
        if (bgCache == null || bgCache.Width != w || bgCache.Height != h || (refreshBg && (DateTime.Now - lastBgRefresh).TotalMilliseconds > 450))
        {
            if (bgCache != null) bgCache.Dispose();
            bgCache = CaptureBackgroundBlurred(w, h, 14);
            lastBgRefresh = DateTime.Now;
        }
        using (Bitmap canvas = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                                float cardTop = h - 86f * (Height / 96f);
                float ckScale = Height / 96f;
                using (GraphicsPath path = RoundedPath(new RectangleF(0f, cardTop, w, 86f * ckScale), CornerRadius * ckScale))
                {
                    g.SetClip(path);
                    g.DrawImageUnscaled(bgCache, 0, 0);

                    Color tint = isLight ? Color.FromArgb(95, 246, 247, 252) : Color.FromArgb(115, 28, 28, 34);
                    using (Brush tb = new SolidBrush(tint))
                        g.FillRectangle(tb, 0, 0, w, h);

                    using (Pen hp = new Pen(isLight ? Color.FromArgb(170, 255, 255, 255) : Color.FromArgb(80, 255, 255, 255), 2f))
                        g.DrawPath(hp, path);
                }
                g.ResetClip();

                bool showSep = pinned.Count > 0 && entries.Count > pinned.Count;
                for (int i = 0; i < entries.Count; i++)
                {
                    DockEntry d = entries[i];
                    if (showSep && i == pinned.Count - 1)
                    {
                        float sepX = d.CurLeft + d.CurSize + Spacing / 2f + (SepSlot - Spacing) / 2f;
                        using (Pen sp = new Pen(isLight ? Color.FromArgb(95, 60, 65, 80) : Color.FromArgb(95, 230, 230, 240), 1.5f))
                            g.DrawLine(sp, sepX, h - 64f * ckScale, sepX, h - 18f * ckScale);
                    }

                    int size = (int)Math.Round(d.CurSize);
                    int cx = (int)Math.Round(d.CurLeft + d.CurSize / 2f);
                    float bo = 0f;
                    if (d.BounceTime > 0f)
                        bo = -(float)Math.Abs(Math.Sin(d.BounceTime * 8.5)) * 11f * lastK * (1f - d.BounceTime / 0.72f);
                    int x = cx - size / 2;
                    int iconBottom = (int)Math.Round(h - 22f * ckScale) + (int)Math.Round(bo); // 固定下边缘基线，只往上放大
                    int y = iconBottom - size;

                    if (d.Icon != null) g.DrawImage(d.Icon, x, y, size, size);

                    if (d.IsRunning)
                    {
                        using (Brush dot = new SolidBrush(isLight ? Color.FromArgb(195, 45, 48, 55) : Color.FromArgb(220, 240, 240, 245)))
                            g.FillEllipse(dot, cx - 2f * ckScale, h - 19f * ckScale, 4f * ckScale, 4f * ckScale);
                    }

                }
            }

            PushLayeredBitmap(canvas);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }
    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

    private void PushLayeredBitmap(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        int byteCount = bd.Stride * h;
        byte[] pixels = new byte[byteCount];
        Marshal.Copy(bd.Scan0, pixels, 0, byteCount);
        bmp.UnlockBits(bd);

        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        BITMAPINFOHEADER bmi = new BITMAPINFOHEADER();
        bmi.biSize = 40; bmi.biWidth = w; bmi.biHeight = -h;
        bmi.biPlanes = 1; bmi.biBitCount = 32; bmi.biCompression = 0;
        IntPtr bitsPtr;
        IntPtr hBmp = CreateDIBSection(screenDc, ref bmi, 0, out bitsPtr, IntPtr.Zero, 0);
        if (hBmp == IntPtr.Zero || bitsPtr == IntPtr.Zero) return;
        Marshal.Copy(pixels, 0, bitsPtr, byteCount);

        IntPtr oldBmp = SelectObject(memDc, hBmp);
        POINT loc = new POINT { X = Left, Y = Top };
        SIZE sz = new SIZE { cx = w, cy = h };
        POINT src = new POINT { X = 0, Y = 0 };
        BLENDFUNCTION blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };

        bool ok = UpdateLayeredWindow(Handle, screenDc, ref loc, ref sz, memDc, ref src, 0, ref blend, 2);

        SelectObject(memDc, oldBmp);
        DeleteObject(hBmp);
        DeleteDC(memDc);
        ReleaseDC(IntPtr.Zero, screenDc);
    }

    private static GraphicsPath RoundedPath(RectangleF bounds, float radius)
    {
        float d = radius * 2f;
        GraphicsPath gp = new GraphicsPath();
        gp.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        gp.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        gp.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        gp.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        gp.CloseFigure();
        return gp;
    }


    private string SettingsPath()
    {
        return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.ExecutablePath), "settings.ini");
    }

    private void LoadSettings()
    {
        try
        {
            string path = SettingsPath();
            if (!System.IO.File.Exists(path)) return;
            foreach (string line in System.IO.File.ReadAllLines(path, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                float fv; int iv;
                switch (k)
                {
                    case "themeMode": if (int.TryParse(v, out iv)) themeMode = Math.Max(0, Math.Min(2, iv)); break;
                    case "baseSize": if (float.TryParse(v, out fv) && fv >= 24 && fv <= 80) rawBaseSize = fv; break;
                    case "spacing": if (int.TryParse(v, out iv) && iv >= 2 && iv <= 30) rawSpacing = iv; break;
                    case "sepSlot": if (int.TryParse(v, out iv) && iv >= 6 && iv <= 40) rawSepSlot = iv; break;
                    case "cornerRadius": if (float.TryParse(v, out fv) && fv >= 4 && fv <= 48) CornerRadius = fv; break;
                    case "bottomGap": if (int.TryParse(v, out iv) && iv >= 0 && iv <= 80) rawBottomGap = iv; break;
                    case "hidemax": if (int.TryParse(v, out iv)) hideOnMaximized = (iv != 0); break;
                }
            }
        }
        catch { }
    }

    private void SaveSettings()
    {
        try
        {
            string content = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "themeMode={0}\nbaseSize={1}\nspacing={2}\nsepSlot={3}\ncornerRadius={4}\nbottomGap={5}\nhidemax={6}\n",
                themeMode, rawBaseSize, rawSpacing, rawSepSlot, CornerRadius, rawBottomGap, hideOnMaximized ? 1 : 0);
            System.IO.File.WriteAllText(SettingsPath(), content, Encoding.UTF8);
        }
        catch { }
    }

    private bool IsSystemLight()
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
        return true;
    }

    private bool ComputeThemeLight()
    {
        if (themeMode == 1) return true;
        if (themeMode == 2) return false;
        return IsSystemLight();
    }

    private void ApplyThemeIfNeeded()
    {
        bool target = ComputeThemeLight();
        if (target != isLight)
        {
            isLight = target;
            lastBgCapture = DateTime.MinValue;
            RenderAndPush();
            if (toolbox != null && toolbox.Visible) toolbox.RenderPanel();
        }
    }

    private void SetThemeMode(int mode)
    {
        themeMode = mode;
        ApplyThemeIfNeeded();
        SaveSettings();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (IsHandleCreated) M32.UnregisterHotKey(Handle, 1001);
        if (bgCache != null) { bgCache.Dispose(); bgCache = null; }
        if (toolbox != null) toolbox.Close();
        tickTimer.Stop();
        syncTimer.Stop();
        SaveSettings();
        base.OnFormClosing(e);
    }

    private static void AppendPinToIniFallback(string target)
    {
        try
        {
            string ini = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pinned_apps.ini");
            List<string> lines = File.Exists(ini) ? new List<string>(File.ReadAllLines(ini, Encoding.UTF8)) : new List<string>();
            string prefix = target + "\t";
            foreach (string l in lines) if (l.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
            lines.Add(target + "\t" + Path.GetFileNameWithoutExtension(target));
            File.WriteAllLines(ini, lines.ToArray(), Encoding.UTF8);
        }
        catch { }
    }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args != null && args.Length >= 2 && string.Equals(args[0], "--pin", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(args[1]))
        {
            string target = args[1];
            IntPtr h = M32.FindWindow(null, "FrostDock");
            if (h != IntPtr.Zero)
            {
                byte[] bytes = Encoding.Unicode.GetBytes("pin:" + target + "\0");
                IntPtr pMem = Marshal.AllocHGlobal(bytes.Length);
                IntPtr pCds = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(M32.CopyDataStruct)));
                try
                {
                    Marshal.Copy(bytes, 0, pMem, bytes.Length);
                    M32.CopyDataStruct cds = new M32.CopyDataStruct { dwData = new IntPtr(1), cbData = bytes.Length, lpData = pMem };
                    Marshal.StructureToPtr(cds, pCds, false);
                    IntPtr res;
                    M32.SendMessageTimeout(h, 0x004A, IntPtr.Zero, pCds, 0x0002, 5000, out res);
                }
                finally
                {
                    Marshal.FreeHGlobal(pMem);
                    Marshal.FreeHGlobal(pCds);
                }
                return;
            }
            AppendPinToIniFallback(target);
            return;
        }
        M32.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new FrostDockForm());
    }
}
