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
    private float lastK = -1f;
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

    // ---- 优化新增：磨砂引擎与渲染缓存 ----
    private BlurEngine blurEngine;
    private long bgGeneration;
    private int bgReqLeft, bgReqTop;
    private Bitmap canvasBmp;
    private Graphics canvasG;
    private IntPtr screenDc, memDc, dibBmp, dibBits;
    private byte[] pixelBuf;
    private int dibW, dibH;

    // ---- 外观参数（可配置）----
    private int blurPreset = 0;
    private int rawBlurRadius = 14;
    private int rawBlurPasses = 3;
    private int tintAlphaLight = 95;
    private int tintAlphaDark = 115;
    private bool shadowEnabled = true;
    private float rawShadowPad = 4f;      // 阴影留白，收窄到 4px
    private float shadowPad;
    private float cardH;
    private ToolStripMenuItem[] blurMenuItems;
    private ToolStripMenuItem shadowMenuItem;

    // ---- 进程快照：每轮同步刷新一次，避免固定应用的窗口被当成陌生窗口 ----
    private class ProcEntry
    {
        public List<uint> Pids = new List<uint>();
        public IntPtr MainWindow = IntPtr.Zero;
    }
    private Dictionary<string, ProcEntry> procSnapshot = new Dictionary<string, ProcEntry>(StringComparer.OrdinalIgnoreCase);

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

        blurEngine = new BlurEngine();
        blurEngine.Blurred += OnBackgroundBlurred;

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

        ToolStripMenuItem blurMenu = new ToolStripMenuItem("磨砂效果");
        blurMenuItems = new ToolStripMenuItem[BlurPresetNames.Length];
        for (int bi = 0; bi < BlurPresetNames.Length; bi++)
        {
            int captured = bi;
            ToolStripMenuItem mi = new ToolStripMenuItem(BlurPresetNames[bi]);
            mi.Click += delegate { ApplyBlurPreset(captured); };
            blurMenuItems[bi] = mi;
            blurMenu.DropDownItems.Add(mi);
        }
        barMenu.Items.Add(blurMenu);

        shadowMenuItem = new ToolStripMenuItem("显示投影");
        shadowMenuItem.Click += delegate
        {
            shadowEnabled = !shadowEnabled;
            shadowMenuItem.Checked = shadowEnabled;
            SaveSettings();
            lastK = -1f;          // 强制重算尺寸
            AdaptToScreen();
            LayoutEntries();
            RenderAndPush(true);
        };
        barMenu.Items.Add(shadowMenuItem);
        barMenu.Opening += delegate
        {
            mAuto.Checked = (themeMode == 0);
            mLight.Checked = (themeMode == 1);
            mDark.Checked = (themeMode == 2);
            if (blurMenuItems != null)
                for (int bi = 0; bi < blurMenuItems.Length; bi++)
                    if (blurMenuItems[bi] != null) blurMenuItems[bi].Checked = (bi == blurPreset);
            if (shadowMenuItem != null) shadowMenuItem.Checked = shadowEnabled;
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
            PrimeBackground();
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
        try
        {
            if (!IsHandleCreated || IsDisposed) return;
            hiddenByFullScreen = IsFullScreenAppActive(Handle) || (hideOnMaximized && IsMaximizedNormalApp(Handle));
            SyncVisibility();
        }
        catch { }
    }

    private void SyncVisibility()
    {
        try
        {
        if (!IsHandleCreated || IsDisposed) return;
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
        catch { }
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
        float natW = 40f + (n > 0 ? n * rawBaseSize + (n - 1) * rawSpacing : 0f) + (pinned.Count > 0 ? rawSepSlot - rawSpacing : 0f)
                   + (shadowEnabled ? rawShadowPad * 2f : 0f);
        float maxW = Math.Max(200f, wa.Width - 24f);
        float fit = natW > maxW ? maxW / natW : 1f;
        float k = dpiScale * fit;
        if (k > 1.25f) k = 1.25f;
        if (k < 0.4f) k = 0.4f;

        int newCardH = (int)Math.Round(86f * k);
        int newPad = shadowEnabled ? (int)Math.Round(rawShadowPad * k) : 0;
        int newGap = (int)Math.Round(rawBottomGap * k);
        int newTop = wa.Bottom - newGap - newCardH - newPad;
        bool sizeChanged = (Math.Abs(k - lastK) > 0.001f);

        if (sizeChanged)
        {
            lastK = k;
            cardH = newCardH;
            shadowPad = newPad;
            Height = newCardH + 2 * newPad;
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
        RefreshProcessSnapshot();
        entries.Clear();
        foreach (MacAppItem app in pinned)
            entries.Add(new DockEntry { Key = "P:" + app.Name, Name = app.Name, Pinned = app, Icon = (Bitmap)app.Icon.Clone(), CurSize = BaseSize, IsRunning = app.Command == "__toolbox__" ? false : IsAppRunning(app), IsToolbox = app.Command == "__toolbox__" });
    }

    private void SyncWindows(bool force)
    {
        RefreshProcessSnapshot(); // 每轮同步前必须刷新，否则新启动应用的窗口会被误当成陌生窗口挤进 Dock
        List<KeyValuePair<IntPtr, string>> wins = EnumWindowsList();
        HashSet<string> winKeys = new HashSet<string>();
        foreach (var kv in wins) winKeys.Add("W:" + kv.Key.ToInt64());

        List<DockEntry> next = new List<DockEntry>();
        foreach (DockEntry e in entries)
        {
            if (e.Pinned != null) { e.IsRunning = e.Pinned.Command == "__toolbox__" ? (toolbox != null && toolbox.Visible) : IsAppRunning(e.Pinned); next.Add(e); }
            else if (winKeys.Contains(e.Key)) { e.Name = GetTitleOf(e.Hwnd); next.Add(e); }
            else if (e.Icon != null) { e.Icon.Dispose(); DisposeScaledCache(e); }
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
        float bx = shadowPad + PadX;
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
        int newW = (int)Math.Round(sum) + (int)(shadowPad * 2);
        SetWindowPos(Handle, (IntPtr)(-1), CenterLeft(newW), fixedTop, newW, Height, 0x0040); // SHOWWINDOW|NOACTIVATE

        float x = shadowPad + PadX;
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
        float pad = shadowPad;
        float cardTop = pad;
        float cardBottom = pad + (cardH > 0f ? cardH : Height - 2f * pad);
        bool inZone = local.Y >= cardTop - 18 && local.Y <= cardBottom + 18 && local.X >= pad && local.X <= Width - pad;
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
            if (pt.X >= d.CurLeft - 6 && pt.X <= d.CurLeft + d.CurSize + 6 && pt.Y >= shadowPad && pt.Y <= shadowPad + (cardH > 0f ? cardH : Height - 2f * shadowPad) - 4)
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
            toolbox.Location = new Point(CenterLeft(toolbox.Width), (int)Math.Round(fixedTop + shadowPad - toolbox.Height - 8));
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
            ProcEntry pe;
            if (app.ProcessName != null && procSnapshot.TryGetValue(app.ProcessName, out pe))
                foreach (uint pid in pe.Pids) pinnedPids.Add(pid);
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
            if (app.ProcessName == null) return false;
            ProcEntry e;
            if (!procSnapshot.TryGetValue(app.ProcessName, out e)) return false;
            if (e.MainWindow != IntPtr.Zero) return true;
            if (e.Pids.Count > 0 && HasVisibleWindowForPids(new HashSet<uint>(e.Pids))) return true;
        }
        catch { }
        return false;
    }

    /// <summary>一次性抓取全系统进程快照，供本轮同步判断"应用是否在运行"。</summary>
    private void RefreshProcessSnapshot()
    {
        procSnapshot.Clear();
        Process[] all;
        try { all = Process.GetProcesses(); } catch { return; }
        foreach (Process p in all)
        {
            string name = null;
            uint pid = 0;
            IntPtr main = IntPtr.Zero;
            try
            {
                name = p.ProcessName;
                pid = (uint)p.Id;
                main = p.MainWindowHandle;
            }
            catch { }
            finally { p.Dispose(); }
            if (string.IsNullOrEmpty(name)) continue;
            ProcEntry e;
            if (!procSnapshot.TryGetValue(name, out e)) { e = new ProcEntry(); procSnapshot[name] = e; }
            e.Pids.Add(pid);
            if (main != IntPtr.Zero && e.MainWindow == IntPtr.Zero) e.MainWindow = main;
        }
    }

    private static void DisposeScaledCache(DockEntry e)
    {
        if (e.Scaled == null) return;
        foreach (KeyValuePair<int, Bitmap> kv in e.Scaled) if (kv.Value != null) kv.Value.Dispose();
        e.Scaled.Clear();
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

    private static readonly string[] BlurPresetNames = new string[] {
        "1. 当前正式版效果（模糊 14×3）",
        "2. 超强奶油磨砂（模糊 26×3 / 厚罩色）",
        "3. 清透玻璃（模糊 8×2 / 薄罩色）",
        "4. 浓雾磨砂（模糊 14×3 / 厚罩色）",
        "5. 纯半透明不模糊"
    };

    /// <summary>应用磨砂预设，立即重建背景并重绘。</summary>
    private void ApplyBlurPreset(int idx)
    {
        switch (idx)
        {
            case 1: rawBlurRadius = 26; rawBlurPasses = 3; tintAlphaLight = 132; tintAlphaDark = 152; break;
            case 2: rawBlurRadius = 8; rawBlurPasses = 2; tintAlphaLight = 68; tintAlphaDark = 88; break;
            case 3: rawBlurRadius = 14; rawBlurPasses = 3; tintAlphaLight = 128; tintAlphaDark = 148; break;
            case 4: rawBlurRadius = 0; rawBlurPasses = 0; tintAlphaLight = 108; tintAlphaDark = 128; break;
            default: rawBlurRadius = 14; rawBlurPasses = 3; tintAlphaLight = 95; tintAlphaDark = 115; break;
        }
        blurPreset = idx;
        SaveSettings();
        RequestBackgroundRefresh(Width, Height);
        RenderAndPush(false);
    }

    /// <summary>请求后台线程重算磨砂背景（合并多次请求）。</summary>
    private void RequestBackgroundRefresh(int w, int h)
    {
        if (blurEngine == null) return;
        bgReqLeft = Left;
        bgReqTop = Top;
        lastBgRefresh = DateTime.Now;
        blurEngine.Request(bgReqLeft, bgReqTop, w, h, rawBlurRadius, rawBlurPasses);
    }

    /// <summary>首次显示前先同步算一次背景，避免刚弹出时是一块纯色卡片。</summary>
    private void PrimeBackground()
    {
        if (blurEngine == null || bgCache != null || !IsHandleCreated || IsDisposed) return;
        int w = Width, h = Height;
        if (w <= 0 || h <= 0) return;
        Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        try
        {
            using (Graphics g = Graphics.FromImage(bmp))
                g.CopyFromScreen(Left, Top, 0, 0, new Size(w, h));
            blurEngine.BlurSync(bmp, rawBlurRadius, rawBlurPasses);
            bgCache = bmp;
        }
        catch
        {
            bmp.Dispose();
        }
    }

    /// <summary>后台线程回调：切回 UI 线程换上新背景并重绘。</summary>
    private void OnBackgroundBlurred(Bitmap bmp, long gen)
    {
        if (!IsHandleCreated || IsDisposed) { bmp.Dispose(); return; }
        try
        {
            BeginInvoke(new Action(delegate
            {
                if (gen < bgGeneration) { blurEngine.Recycle(bmp); return; }
                if (bmp.Width != Width || bmp.Height != Height) { blurEngine.Recycle(bmp); RequestBackgroundRefresh(Width, Height); return; }
                if (Left != bgReqLeft || Top != bgReqTop) { blurEngine.Recycle(bmp); RequestBackgroundRefresh(Width, Height); return; }

                Bitmap old = bgCache;
                bgCache = bmp;
                bgGeneration = gen;
                if (old != null) blurEngine.Recycle(old);
                RenderAndPush(false);
            }));
        }
        catch { bmp.Dispose(); }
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
        int w = Width, h = Height;
        if (refreshBg) RequestBackgroundRefresh(w, h);

        EnsureCanvas(w, h);
        Graphics g = canvasG;

        float pad = shadowPad;
        float cardX = pad;
        float cardY = pad;
        float cardW = w - 2f * pad;
        float cardHpx = cardH > 0f ? cardH : (h - 2f * pad);
        float cardBottom = cardY + cardHpx;
        float ckScale = cardHpx / 86f;

        if (pad > 0f) DrawShadow(g, cardX, cardY, cardW, cardHpx);

        using (GraphicsPath path = RoundedPath(new RectangleF(cardX, cardY, cardW, cardHpx), CornerRadius * lastK))
        {
            g.SetClip(path);
            if (bgCache != null) g.DrawImageUnscaled(bgCache, 0, 0);

            Color tint = isLight ? Color.FromArgb(tintAlphaLight, 246, 247, 252) : Color.FromArgb(tintAlphaDark, 28, 28, 34);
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
                    g.DrawLine(sp, sepX, cardBottom - 64f * ckScale, sepX, cardBottom - 18f * ckScale);
            }

            int size = (int)Math.Round(d.CurSize);
            int cx = (int)Math.Round(d.CurLeft + d.CurSize / 2f);
            float bo = 0f;
            if (d.BounceTime > 0f)
                bo = -(float)Math.Abs(Math.Sin(d.BounceTime * 8.5)) * 11f * lastK * (1f - d.BounceTime / 0.72f);
            int x = cx - size / 2;
            int iconBottom = (int)Math.Round(cardBottom - 22f * ckScale) + (int)Math.Round(bo); // 固定下边缘基线，只往上放大
            int y = iconBottom - size;

            Bitmap ic = GetScaledIcon(d, size);
            if (ic != null) g.DrawImageUnscaled(ic, x, y);

            if (d.IsRunning)
            {
                using (Brush dot = new SolidBrush(isLight ? Color.FromArgb(195, 45, 48, 55) : Color.FromArgb(220, 240, 240, 245)))
                    g.FillEllipse(dot, cx - 2f * ckScale, cardBottom - 19f * ckScale, 4f * ckScale, 4f * ckScale);
            }
        }

        PushLayeredBitmap(canvasBmp);
    }

    /// <summary>复用的合成画布，避免每帧新建位图与 Graphics。</summary>
    private void EnsureCanvas(int w, int h)
    {
        if (canvasBmp != null && canvasG != null && canvasBmp.Width == w && canvasBmp.Height == h) return;
        if (canvasG != null) { canvasG.Dispose(); canvasG = null; }
        if (canvasBmp != null) { canvasBmp.Dispose(); canvasBmp = null; }
        canvasBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        canvasG = Graphics.FromImage(canvasBmp);
        canvasG.CompositingMode = CompositingMode.SourceOver;
    }

    /// <summary>克制的接触投影：层数少、透明度低，并整体下沉，避免在卡片四周形成生硬的黑描边。</summary>
    private void DrawShadow(Graphics g, float cardX, float cardY, float cardW, float cardH)
    {
        float pad = shadowPad;
        if (pad <= 0f) return;
        int layers = 5;
        int baseAlpha = isLight ? 11 : 20;
        for (int i = layers; i >= 1; i--)
        {
            float t = i / (float)layers;          // 1 = 最外层
            float grow = pad * t;
            float dy = pad * 0.55f * t;          // 向下偏，顶部与两侧不压边
            int alpha = (int)(baseAlpha * (1.02f - t) / layers * 2.4f);
            if (alpha <= 0) continue;
            using (GraphicsPath p = RoundedPath(new RectangleF(cardX - grow, cardY - grow + dy, cardW + grow * 2f, cardH + grow * 2f), CornerRadius * lastK + grow))
            using (Brush b = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                g.FillPath(b, p);
        }
    }

    /// <summary>图标按目标尺寸缓存，避免每帧做一次高质量缩放。</summary>
    private Bitmap GetScaledIcon(DockEntry d, int size)
    {
        if (d.Icon == null || size <= 0) return null;
        Bitmap cached;
        if (d.Scaled != null && d.Scaled.TryGetValue(size, out cached) && cached != null) return cached;
        if (d.Scaled == null) d.Scaled = new Dictionary<int, Bitmap>();
        if (d.Scaled.Count > 24)
        {
            foreach (KeyValuePair<int, Bitmap> kv in d.Scaled) if (kv.Value != null) kv.Value.Dispose();
            d.Scaled.Clear();
        }
        Bitmap nb = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics gg = Graphics.FromImage(nb))
        {
            gg.InterpolationMode = InterpolationMode.HighQualityBilinear;
            gg.PixelOffsetMode = PixelOffsetMode.HighQuality;
            gg.DrawImage(d.Icon, new Rectangle(0, 0, size, size));
        }
        d.Scaled[size] = nb;
        return nb;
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
        if (screenDc == IntPtr.Zero) screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero) return;
        if (memDc == IntPtr.Zero) memDc = CreateCompatibleDC(screenDc);
        if (memDc == IntPtr.Zero) return;

        if (dibBmp == IntPtr.Zero || dibW != w || dibH != h)
        {
            if (dibBmp != IntPtr.Zero) { DeleteObject(dibBmp); dibBmp = IntPtr.Zero; }
            dibW = w; dibH = h;
            BITMAPINFOHEADER bmi = new BITMAPINFOHEADER();
            bmi.biSize = 40; bmi.biWidth = w; bmi.biHeight = -h;
            bmi.biPlanes = 1; bmi.biBitCount = 32; bmi.biCompression = 0;
            dibBmp = CreateDIBSection(screenDc, ref bmi, 0, out dibBits, IntPtr.Zero, 0);
            if (dibBmp == IntPtr.Zero || dibBits == IntPtr.Zero) return;
            SelectObject(memDc, dibBmp);
        }

        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        int byteCount = bd.Stride * h;
        if (pixelBuf == null || pixelBuf.Length < byteCount) pixelBuf = new byte[byteCount];
        Marshal.Copy(bd.Scan0, pixelBuf, 0, byteCount);
        Marshal.Copy(pixelBuf, 0, dibBits, byteCount); // 复用的像素缓冲，避免每帧分配
        bmp.UnlockBits(bd);

        POINT loc = new POINT { X = Left, Y = Top };
        SIZE sz = new SIZE { cx = w, cy = h };
        POINT src = new POINT { X = 0, Y = 0 };
        BLENDFUNCTION blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        UpdateLayeredWindow(Handle, screenDc, ref loc, ref sz, memDc, ref src, 0, ref blend, 2);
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
                    case "blurPreset": if (int.TryParse(v, out iv)) blurPreset = Math.Max(0, Math.Min(BlurPresetNames.Length - 1, iv)); break;
                    case "blurRadius": if (int.TryParse(v, out iv) && iv >= 0 && iv <= 60) rawBlurRadius = iv; break;
                    case "blurPasses": if (int.TryParse(v, out iv) && iv >= 0 && iv <= 6) rawBlurPasses = iv; break;
                    case "tintLight": if (int.TryParse(v, out iv) && iv >= 0 && iv <= 220) tintAlphaLight = iv; break;
                    case "tintDark": if (int.TryParse(v, out iv) && iv >= 0 && iv <= 220) tintAlphaDark = iv; break;
                    case "shadow": if (int.TryParse(v, out iv)) shadowEnabled = (iv != 0); break;
                    case "shadowPad": if (float.TryParse(v, out fv) && fv >= 0 && fv <= 32) rawShadowPad = fv; break;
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
                "themeMode={0}\nbaseSize={1}\nspacing={2}\nsepSlot={3}\ncornerRadius={4}\nbottomGap={5}\nhidemax={6}\n" +
                "blurPreset={7}\nblurRadius={8}\nblurPasses={9}\ntintLight={10}\ntintDark={11}\nshadow={12}\nshadowPad={13}\n",
                themeMode, rawBaseSize, rawSpacing, rawSepSlot, CornerRadius, rawBottomGap, hideOnMaximized ? 1 : 0,
                blurPreset, rawBlurRadius, rawBlurPasses, tintAlphaLight, tintAlphaDark, shadowEnabled ? 1 : 0, rawShadowPad);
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
        if (blurEngine != null) { blurEngine.Blurred -= OnBackgroundBlurred; blurEngine.Dispose(); blurEngine = null; }
        if (canvasG != null) { canvasG.Dispose(); canvasG = null; }
        if (canvasBmp != null) { canvasBmp.Dispose(); canvasBmp = null; }
        if (dibBmp != IntPtr.Zero) { DeleteObject(dibBmp); dibBmp = IntPtr.Zero; }
        if (memDc != IntPtr.Zero) { DeleteDC(memDc); memDc = IntPtr.Zero; }
        if (screenDc != IntPtr.Zero) { ReleaseDC(IntPtr.Zero, screenDc); screenDc = IntPtr.Zero; }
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