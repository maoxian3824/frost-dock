using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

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
                    BlurEngine.BoxBlur(bgBmp, 14, 3);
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