using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

public class WeatherWidgetForm : Form
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }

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
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] private static extern void CopyMemory(IntPtr dest, IntPtr src, int count);

    private const int LW = 214, LH = 232;
    private int W = 214, H = 232;
    private float uiScale = 1f;

    private Timer bgTimer, refreshTimer, fullTimer;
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

    private readonly object weatherLock = new object();
    private string cityName = "";
    private double lat = 0, lon = 0;
    private bool hasWeather = false, loading = false, isDay = true;
    private double curTemp = 0, hiT = 0, loT = 0;
    private int curCode = 0;
    private string[] dayNames = new string[4];
    private int[] dCodes = new int[4];
    private double[] dMax = new double[4], dMin = new double[4];
    private string statusNote = "加载中…";
    private DateTime lastFetchOk = DateTime.MinValue;

    private Font fontCity = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
    private Font fontCond = new Font("Microsoft YaHei UI", 9f);
    private Font fontTemp = new Font("Segoe UI", 38f, FontStyle.Regular);
    private Font fontHiLo = new Font("Microsoft YaHei UI", 8.5f);
    private Font fontDay = new Font("Microsoft YaHei UI", 8.5f);
    private Font fontMax = new Font("Segoe UI", 10f, FontStyle.Bold);
    private Font fontMin = new Font("Segoe UI", 9f, FontStyle.Regular);

    private Brush brushMain, brushSub, brushAccent, brushDimIcon, brushCloudMain, brushCloudBack, brushWater, brushSun, brushMoon, brushBolt;
    private Pen penSunRay, penRain, penDivider;

    private int themeMode = 0;
    private bool isLight = false, isTopMost = true, lockPos = false;
    private bool isDragging = false;
    private Point dragOffset;

    private ContextMenuStrip menu = new ContextMenuStrip();
    private ToolStripMenuItem[] wItems;

    public WeatherWidgetForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Width = W; Height = H;
        DoubleBuffered = true;
        Font = new Font("Microsoft YaHei UI", 9f);
        Text = "FrostWeatherWidget";
        uiScale = GetDpiScale();
        W = (int)Math.Round(LW * uiScale);
        H = (int)Math.Round(LH * uiScale);

        LoadSettings();
        TopMost = isTopMost;
        isLight = ComputeLight();

        menu.RenderMode = ToolStripRenderMode.System;
        BuildMenu();

        bgTimer = new Timer { Interval = 1500 };
        bgTimer.Tick += delegate { RequestBackground(false); };
        bgTimer.Start();

        refreshTimer = new Timer { Interval = 60000 };
        refreshTimer.Tick += delegate
        {
            if (DateTime.Now - lastFetchOk >= TimeSpan.FromMinutes(15)) FetchWeatherAsync(false);
        };
        refreshTimer.Start();

        fullTimer = new Timer { Interval = 500 };
        fullTimer.Tick += delegate { CheckFullScreenAutoHide(); };
        fullTimer.Start();

        FetchWeatherAsync(string.IsNullOrEmpty(cityName));
    }

    private void BuildMenu()
    {
        AddWidgetGroupMenu(menu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("立即刷新天气", null, delegate { FetchWeatherAsync(false); });
        menu.Items.Add("设置城市…", null, delegate { ShowCityDialog(); });
        menu.Items.Add("自动定位城市", null, delegate
        {
            lock (weatherLock) cityName = "";
            FetchWeatherAsync(true);
        });
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem mAuto = new ToolStripMenuItem("主题：跟随系统");
        ToolStripMenuItem mLight = new ToolStripMenuItem("主题：浅色");
        ToolStripMenuItem mDark = new ToolStripMenuItem("主题：深色");
        mAuto.Click += delegate { SetTheme(0); };
        mLight.Click += delegate { SetTheme(1); };
        mDark.Click += delegate { SetTheme(2); };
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
            RequestBackground(true); RenderFrame(); SaveSettings();
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出天气小组件", null, delegate { Close(); });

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
        PostMessage(h, 0x8063, new IntPtr(IsWindowVisible(h) ? 1 : 0), IntPtr.Zero);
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
            else if (!IsWindowVisible(h)) PostMessage(h, 0x8063, IntPtr.Zero, IntPtr.Zero);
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

    private bool IsAutoStartEnabled()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
            {
                if (k == null) return false;
                object v = k.GetValue("FrostWeatherWidget");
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
                if (IsAutoStartEnabled()) k.DeleteValue("FrostWeatherWidget", false);
                else k.SetValue("FrostWeatherWidget", "\"" + Application.ExecutablePath + "\"");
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

    private static string HttpGetString(string url, int timeoutMs)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "GET";
        req.Timeout = timeoutMs;
        req.ReadWriteTimeout = timeoutMs;
        req.Proxy = null;
        req.UserAgent = "FrostWeatherWidget/1.0";
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        using (Stream s = resp.GetResponseStream())
        using (MemoryStream ms = new MemoryStream())
        {
            s.CopyTo(ms);
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }

    private void FetchWeatherAsync(bool locate)
    {
        lock (weatherLock)
        {
            if (loading) return;
            loading = true;
            if (!hasWeather) statusNote = "加载中…";
        }
        RenderFrame();
        ThreadPool.QueueUserWorkItem(delegate
        {
            string newStatus = "";
            try
            {
                string cName, cLat, cLon;
                lock (weatherLock) { cName = cityName; cLat = lat.ToString("0.####", CultureInfo.InvariantCulture); cLon = lon.ToString("0.####", CultureInfo.InvariantCulture); }

                if (locate || string.IsNullOrEmpty(cName))
                {
                    cName = ""; double plat = 39.9042, plon = 116.4074;
                    try
                    {
                        string geoJson = HttpGetString("http://ip-api.com/json/?lang=zh-CN", 7000);
                        JavaScriptSerializer js0 = new JavaScriptSerializer();
                        IDictionary gd = js0.DeserializeObject(geoJson) as IDictionary;
                        if (gd != null && gd.Contains("city") && gd.Contains("lat"))
                        {
                            string rawCity = Convert.ToString(gd["city"]);
                            if (rawCity.Length > 1 && rawCity.EndsWith("市")) rawCity = rawCity.Substring(0, rawCity.Length - 1);
                            cName = rawCity;
                            plat = Convert.ToDouble(gd["lat"]);
                            plon = Convert.ToDouble(gd["lon"]);
                        }
                    }
                    catch { }
                    if (string.IsNullOrEmpty(cName)) { cName = "北京"; plat = 39.9042; plon = 116.4074; }
                    lock (weatherLock) { cityName = cName; lat = plat; lon = plon; }
                    cLat = plat.ToString("0.####", CultureInfo.InvariantCulture);
                    cLon = plon.ToString("0.####", CultureInfo.InvariantCulture);
                }

                string url = string.Format(CultureInfo.InvariantCulture,
                    "http://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4",
                    cLat, cLon);
                string json = HttpGetString(url, 9000);
                JavaScriptSerializer js = new JavaScriptSerializer();
                IDictionary root = js.DeserializeObject(json) as IDictionary;
                if (root == null || !root.Contains("current") || !root.Contains("daily")) throw new Exception("bad json");

                IDictionary cur = root["current"] as IDictionary;
                IDictionary daily = root["daily"] as IDictionary;
                IList codes = daily["weather_code"] as IList;
                IList tmax = daily["temperature_2m_max"] as IList;
                IList tmin = daily["temperature_2m_min"] as IList;
                IList times = daily["time"] as IList;

                string[] dn = new string[4];
                int[] dc = new int[4];
                double[] dmx = new double[4], dmn = new double[4];
                string[] wd = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
                for (int i = 0; i < 4; i++)
                {
                    dc[i] = Convert.ToInt32(codes[i]);
                    dmx[i] = Convert.ToDouble(tmax[i]);
                    dmn[i] = Convert.ToDouble(tmin[i]);
                    DateTime d; DateTime.TryParse(Convert.ToString(times[i]), out d);
                    dn[i] = (i == 0) ? "今天" : wd[(int)d.DayOfWeek];
                }

                lock (weatherLock)
                {
                    curTemp = Convert.ToDouble(cur["temperature_2m"]);
                    curCode = Convert.ToInt32(cur["weather_code"]);
                    isDay = cur.Contains("is_day") && Convert.ToInt32(cur["is_day"]) == 1;
                    hiT = dmx[0]; loT = dmn[0];
                    dayNames = dn; dCodes = dc; dMax = dmx; dMin = dmn;
                    hasWeather = true;
                    statusNote = "";
                    lastFetchOk = DateTime.Now;
                }
            }
            catch
            {
                lock (weatherLock) { newStatus = hasWeather ? "更新失败 · 稍后重试" : "获取失败，点右键刷新"; statusNote = newStatus; }
            }
            finally
            {
                lock (weatherLock) loading = false;
            }
            if (IsHandleCreated)
            {
                try { BeginInvoke(new Action(delegate { SaveSettings(); RenderFrame(); })); } catch { }
            }
        });
    }

    private void ShowCityDialog()
    {
        Form dlg = new Form();
        dlg.Text = "设置天气城市";
        dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
        dlg.MaximizeBox = false; dlg.MinimizeBox = false;
        dlg.StartPosition = FormStartPosition.CenterScreen;
        dlg.TopMost = true;
        dlg.ClientSize = new Size(300, 120);
        dlg.Font = new Font("Microsoft YaHei UI", 9f);

        Label lbl = new Label { Left = 14, Top = 14, Width = 272, Text = "输入城市名（支持中文或拼音，如 宁波 / Ningbo）：" };
        TextBox tb = new TextBox { Left = 14, Top = 40, Width = 272 };
        lock (weatherLock) tb.Text = cityName;
        Button ok = new Button { Left = 120, Top = 80, Width = 78, Text = "确定", DialogResult = DialogResult.OK };
        Button cancel = new Button { Left = 208, Top = 80, Width = 78, Text = "取消", DialogResult = DialogResult.Cancel };
        dlg.Controls.Add(lbl); dlg.Controls.Add(tb); dlg.Controls.Add(ok); dlg.Controls.Add(cancel);
        dlg.AcceptButton = ok; dlg.CancelButton = cancel;
        dlg.Shown += delegate { tb.Focus(); tb.SelectAll(); };

        if (dlg.ShowDialog() == DialogResult.OK)
        {
            string query = tb.Text.Trim();
            if (query.Length > 0)
            {
                lock (weatherLock) statusNote = "查找城市中…";
                RenderFrame();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        string u = "http://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(query) + "&count=1&language=zh&format=json";
                        JavaScriptSerializer js = new JavaScriptSerializer();
                        IDictionary root = js.DeserializeObject(HttpGetString(u, 9000)) as IDictionary;
                        IList res = root != null && root.Contains("results") ? root["results"] as IList : null;
                        if (res != null && res.Count > 0)
                        {
                            IDictionary r0 = res[0] as IDictionary;
                            string nm = Convert.ToString(r0["name"]);
                            double la = Convert.ToDouble(r0["latitude"]);
                            double lo = Convert.ToDouble(r0["longitude"]);
                            lock (weatherLock) { cityName = nm; lat = la; lon = lo; }
                            FetchWeatherAsync(false);
                        }
                        else
                        {
                            lock (weatherLock) statusNote = "未找到该城市";
                            if (IsHandleCreated) BeginInvoke(new Action(RenderFrame));
                        }
                    }
                    catch
                    {
                        lock (weatherLock) statusNote = "查找失败，请重试";
                        if (IsHandleCreated) BeginInvoke(new Action(RenderFrame));
                    }
                });
            }
        }
        dlg.Dispose();
    }

    private static string CodeText(int code)
    {
        switch (code)
        {
            case 0: return "晴";
            case 1: return "大部晴朗";
            case 2: return "局部多云";
            case 3: return "阴";
            case 45: case 48: return "雾";
            case 51: case 53: case 55: return "毛毛雨";
            case 61: case 63: case 65: return "雨";
            case 71: case 73: case 75: case 77: return "雪";
            case 80: case 81: case 82: return "阵雨";
            case 95: case 96: case 99: return "雷阵雨";
            default: return "多云";
        }
    }

    private static int IconKind(int code)
    {
        if (code == 0) return 0;
        if (code == 1 || code == 2) return 1;
        if (code == 3) return 2;
        if (code == 45 || code == 48) return 3;
        if (code >= 51 && code <= 57) return 4;
        if ((code >= 61 && code <= 67) || (code >= 80 && code <= 82)) return 4;
        if ((code >= 71 && code <= 77) || code == 85 || code == 86) return 5;
        if (code >= 95) return 6;
        return 1;
    }

    private void EnsureBrushes()
    {
        if (brushMain != null && brushIsLight == isLight) return;
        if (brushMain != null) DisposeBrushes();
        brushIsLight = isLight;

        brushMain = new SolidBrush(isLight ? Color.FromArgb(25, 28, 36) : Color.FromArgb(246, 248, 252));
        brushSub = new SolidBrush(isLight ? Color.FromArgb(105, 110, 122) : Color.FromArgb(178, 184, 198));
        brushAccent = new SolidBrush(Color.FromArgb(255, 140, 25));
        brushDimIcon = new SolidBrush(Color.FromArgb(40, 140, 200, 255));
        brushCloudMain = new SolidBrush(isLight ? Color.FromArgb(248, 252, 255, 255) : Color.FromArgb(240, 232, 238, 248));
        brushCloudBack = new SolidBrush(isLight ? Color.FromArgb(210, 196, 206, 220) : Color.FromArgb(160, 130, 140, 160));
        brushWater = new SolidBrush(Color.FromArgb(60, 165, 250));
        brushSun = new SolidBrush(Color.FromArgb(255, 196, 45));
        brushMoon = new SolidBrush(Color.FromArgb(255, 214, 110));
        brushBolt = new SolidBrush(Color.FromArgb(255, 205, 40));

        penSunRay = new Pen(Color.FromArgb(255, 188, 40), 2.4f);
        penSunRay.StartCap = penSunRay.EndCap = LineCap.Round;
        penRain = new Pen(Color.FromArgb(75, 165, 255), 2.2f);
        penRain.StartCap = penRain.EndCap = LineCap.Round;
        penDivider = new Pen(isLight ? Color.FromArgb(40, 40, 50, 65) : Color.FromArgb(35, 255, 255, 255), 1f);
    }
    private bool brushIsLight;

    private void DisposeBrushes()
    {
        Brush[] bs = { brushMain, brushSub, brushAccent, brushDimIcon, brushCloudMain, brushCloudBack, brushWater, brushSun, brushMoon, brushBolt };
        foreach (Brush b in bs) if (b != null) b.Dispose();
        if (penSunRay != null) penSunRay.Dispose();
        if (penRain != null) penRain.Dispose();
        if (penDivider != null) penDivider.Dispose();
        brushMain = null;
    }

    private void DrawCloud(Graphics g, float cx, float cy, float r, Brush b)
    {
        g.FillEllipse(b, cx - r * 0.95f, cy - r * 0.1f, r * 0.9f, r * 0.8f);
        g.FillEllipse(b, cx - r * 0.5f, cy - r * 0.62f, r * 1.15f, r * 1.1f);
        g.FillEllipse(b, cx + r * 0.05f, cy - r * 0.25f, r * 0.92f, r * 0.86f);
        using (GraphicsPath p = RoundPath(new RectangleF(cx - r * 0.52f, cy + r * 0.05f, r * 1.04f, r * 0.62f), r * 0.3f))
            g.FillPath(b, p);
    }

    private void DrawSun(Graphics g, float cx, float cy, float r)
    {
        using (Brush glow = new SolidBrush(Color.FromArgb(45, 255, 190, 40)))
            g.FillEllipse(glow, cx - r * 0.72f, cy - r * 0.72f, r * 1.44f, r * 1.44f);
        using (Pen p = (Pen)penSunRay.Clone())
        {
            p.Width = Math.Max(1.4f, r * 0.1f);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4.0;
                g.DrawLine(p, (float)(cx + Math.Cos(a) * r * 0.62f), (float)(cy + Math.Sin(a) * r * 0.62f),
                    (float)(cx + Math.Cos(a) * r * 0.88f), (float)(cy + Math.Sin(a) * r * 0.88f));
            }
        }
        g.FillEllipse(brushSun, cx - r * 0.42f, cy - r * 0.42f, r * 0.84f, r * 0.84f);
    }

    private void DrawMoon(Graphics g, float cx, float cy, float r)
    {
        // 数值采样双圆交点构造新月路径
        float R1 = r * 0.75f, R2 = r * 0.66f, dx = r * 0.34f, dy = -r * 0.16f;
        double d = Math.Sqrt(dx * dx + dy * dy);
        double a = (R1 * R1 - R2 * R2 + d * d) / (2 * d);
        double h = Math.Sqrt(Math.Max(0, R1 * R1 - a * a));
        double baseAng = Math.Atan2(dy, dx);
        double offAng = Math.Atan2(h, a);
        double angTop = baseAng - offAng, angBot = baseAng + offAng;

        List<PointF> poly = new List<PointF>();
        // 沿外圆左侧从下角走到上角（逆时针长弧）
        double endA = angTop + Math.PI * 2;
        double step = (endA - angBot) / 40.0;
        for (int i = 0; i <= 40; i++)
        {
            double t = angBot + i * step;
            poly.Add(new PointF((float)(cx + Math.Cos(t) * R1), (float)(cy + Math.Sin(t) * R1)));
        }
        // 内圆弧（圆心在偏移处）从上角回到下角
        double innerTop = Math.Atan2(Math.Sin(angTop) * R1 - dy, Math.Cos(angTop) * R1 - dx);
        double innerBot = Math.Atan2(Math.Sin(angBot) * R1 - dy, Math.Cos(angBot) * R1 - dx);
        if (innerBot < innerTop) innerBot += Math.PI * 2;
        double iStep = (innerBot - innerTop) / 40.0;
        for (int i = 0; i <= 40; i++)
        {
            double t = innerTop + i * iStep;
            poly.Add(new PointF((float)(cx + dx + Math.Cos(t) * R2), (float)(cy + dy + Math.Sin(t) * R2)));
        }
        g.FillPolygon(brushMoon, poly.ToArray());
    }

    private void DrawWeatherIcon(Graphics g, int code, bool day, float cx, float cy, float r)
    {
        int kind = IconKind(code);
        if (kind == 0)
        {
            if (day) DrawSun(g, cx, cy, r);
            else DrawMoon(g, cx, cy, r);
        }
        else if (kind == 1)
        {
            if (day) DrawSun(g, cx - r * 0.32f, cy - r * 0.3f, r * 0.72f);
            else DrawMoon(g, cx - r * 0.32f, cy - r * 0.3f, r * 0.78f);
            DrawCloud(g, cx + r * 0.12f, cy + r * 0.2f, r * 0.78f, brushCloudMain);
        }
        else if (kind == 2)
        {
            DrawCloud(g, cx - r * 0.15f, cy - r * 0.12f, r * 0.72f, brushCloudBack);
            DrawCloud(g, cx + r * 0.12f, cy + r * 0.22f, r * 0.85f, brushCloudMain);
        }
        else if (kind == 3)
        {
            DrawCloud(g, cx, cy - r * 0.16f, r * 0.82f, brushCloudMain);
            using (Pen fp = new Pen(isLight ? Color.FromArgb(150, 120, 130, 145) : Color.FromArgb(180, 185, 200, 220), Math.Max(1.3f, r * 0.12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = 0; i < 3; i++)
                {
                    float y = cy + r * 0.52f + i * r * 0.26f;
                    float w = (i % 2 == 0) ? r * 1.3f : r * 0.95f;
                    g.DrawLine(fp, cx - w / 2f, y, cx + w / 2f, y);
                }
            }
        }
        else if (kind == 4)
        {
            DrawCloud(g, cx, cy - r * 0.22f, r * 0.82f, brushCloudMain);
            float sw = Math.Max(1.2f, r * 0.11f);
            using (Pen rp = new Pen(penRain.Color, sw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = -1; i <= 1; i++)
                {
                    float x = cx + i * r * 0.48f;
                    g.DrawLine(rp, x, cy + r * 0.48f, x - r * 0.14f, cy + r * 0.92f);
                }
            }
        }
        else if (kind == 5)
        {
            DrawCloud(g, cx, cy - r * 0.22f, r * 0.82f, brushCloudMain);
            using (Pen sp = new Pen(Color.FromArgb(170, 220, 255), Math.Max(1.1f, r * 0.08f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = -1; i <= 1; i++)
                {
                    float x = cx + i * r * 0.48f, y = cy + r * 0.7f, sr = r * 0.14f;
                    g.DrawLine(sp, x - sr, y, x + sr, y);
                    g.DrawLine(sp, x, y - sr, x, y + sr);
                    g.DrawLine(sp, x - sr * 0.7f, y - sr * 0.7f, x + sr * 0.7f, y + sr * 0.7f);
                    g.DrawLine(sp, x - sr * 0.7f, y + sr * 0.7f, x + sr * 0.7f, y - sr * 0.7f);
                }
            }
        }
        else
        {
            DrawCloud(g, cx, cy - r * 0.25f, r * 0.82f, brushCloudMain);
            PointF[] bolt = {
                new PointF(cx + r * 0.05f, cy + r * 0.36f), new PointF(cx - r * 0.24f, cy + r * 0.78f),
                new PointF(cx - r * 0.02f, cy + r * 0.78f), new PointF(cx - r * 0.12f, cy + r * 1.08f),
                new PointF(cx + r * 0.3f, cy + r * 0.62f), new PointF(cx + r * 0.08f, cy + r * 0.62f),
                new PointF(cx + r * 0.28f, cy + r * 0.36f)
            };
            g.FillPolygon(brushBolt, bolt);
        }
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

        string cn, cond, note;
        bool hw, day;
        double tNow, hT, lT;
        int cCode;
        string[] dNames; int[] dCodesL; double[] dMaxL, dMinL;
        lock (weatherLock)
        {
            cn = string.IsNullOrEmpty(cityName) ? "定位中…" : cityName;
            cCode = curCode; hw = hasWeather; day = isDay;
            tNow = curTemp; hT = hiT; lT = loT;
            cond = CodeText(curCode); note = statusNote;
            dNames = (string[])dayNames.Clone(); dCodesL = (int[])dCodes.Clone();
            dMaxL = (double[])dMax.Clone(); dMinL = (double[])dMin.Clone();
        }

        using (Graphics g = Graphics.FromImage(canvas))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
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
            using (StringFormat sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(cn, fontCity, brushMain, new RectangleF(16, 13, 120, 26), sfL);
                g.DrawString(note.Length > 0 ? note : cond, fontCond, note.Length > 0 ? brushAccent : brushSub, new RectangleF(16, 37, 118, 20), sfL);

                if (hw) DrawWeatherIcon(g, cCode, day, 169f, 40f, 27f);

                string tempText = hw ? Math.Round(tNow).ToString() + "°" : "--°";
                g.DrawString(tempText, fontTemp, brushMain, new RectangleF(13, 54, 105, 54), sfL);
                string hiLo = hw ? string.Format("最高 {0}°   最低 {1}°", Math.Round(hT), Math.Round(lT)) : "正在获取天气预报…";
                g.DrawString(hiLo, fontHiLo, brushSub, new RectangleF(16, 111, 180, 20), sfL);

                g.DrawLine(penDivider, 16, 139, LW - 16, 139);

                float colW = (LW - 20f) / 4f;
                for (int i = 0; i < 4; i++)
                {
                    float cx = 10 + colW * i + colW / 2f;
                    string dn = hw ? dNames[i] : (i == 0 ? "今天" : "周" + "一二三四五六"[i]);
                    g.DrawString(dn, fontDay, brushSub, new RectangleF(cx - colW / 2, 144, colW, 20), sfC);
                    if (hw)
                    {
                        DrawWeatherIcon(g, dCodesL[i], true, cx, 176f, 12.5f);
                        g.DrawString(Math.Round(dMaxL[i]).ToString() + "°", fontMax, brushMain, new RectangleF(cx - colW / 2, 195, colW, 20), sfC);
                        g.DrawString(Math.Round(dMinL[i]).ToString() + "°", fontMin, brushSub, new RectangleF(cx - colW / 2, 211, colW, 18), sfC);
                    }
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

    private void CheckFullScreenAutoHide()
    {
        if (!IsHandleCreated) return;
        try
        {
            hiddenByFullScreen = IsFullScreenAppActive(Handle) || (hideOnMaximized && IsMaximizedNormalApp());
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
                RequestBackground(true); RenderFrame();
            }
            else if (!shouldShow && vis) ShowWindow(Handle, 0);
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x8063) { manualHidden = (m.WParam.ToInt32() != 0); SyncVisibility(); return; }
        base.WndProc(ref m);
    }

    protected override CreateParams CreateParams
    {
        get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000; return cp; }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { SetWindowDisplayAffinity(Handle, 0x0); } catch { }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try { SetWindowDisplayAffinity(Handle, 0x0); } catch { }
        RequestBackground(true);
        RenderFrame();
        SaveSettings();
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
            RenderFrame(); RequestBackground(false);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (isDragging && e.Button == MouseButtons.Left)
        {
            isDragging = false; RequestBackground(true); RenderFrame(); SaveSettings();
        }
    }

    private string SettingsPath() { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "weather_settings.ini"); }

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
                    string vs = line.Substring(eq + 1).Trim();
                    int v;
                    switch (k)
                    {
                        case "x": if (int.TryParse(vs, out v)) { x = v; hasX = true; } break;
                        case "y": if (int.TryParse(vs, out v)) { y = v; hasY = true; } break;
                        case "themeMode": if (int.TryParse(vs, out v)) themeMode = Math.Max(0, Math.Min(2, v)); break;
                        case "topmost": isTopMost = (vs == "1"); break;
                        case "lockPos": lockPos = (vs == "1"); break;
                        case "hidemax": hideOnMaximized = (vs == "1"); break;
                        case "city": cityName = vs; break;
                        case "lat": double.TryParse(vs, NumberStyles.Float, CultureInfo.InvariantCulture, out lat); break;
                        case "lon": double.TryParse(vs, NumberStyles.Float, CultureInfo.InvariantCulture, out lon); break;
                    }
                }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (!hasX || !hasY) { x = wa.Right - W - (int)(24 * uiScale); y = wa.Top + (int)(222 * uiScale); }
            Left = x; Top = y;
        }
        catch { Left = 60; Top = 60; }
    }

    private void SaveSettings()
    {
        try
        {
            string cn, la, lo;
            lock (weatherLock) { cn = cityName; la = lat.ToString("0.####", CultureInfo.InvariantCulture); lo = lon.ToString("0.####", CultureInfo.InvariantCulture); }
            string s = string.Format("x={0}\ny={1}\nthemeMode={2}\ntopmost={3}\nlockPos={4}\nhidemax={5}\ncity={6}\nlat={7}\nlon={8}\n",
                Left, Top, themeMode, isTopMost ? 1 : 0, lockPos ? 1 : 0, hideOnMaximized ? 1 : 0, cn, la, lo);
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
        lock (bgLock) { if (bgBusy) { bgAgain = true; return; } bgBusy = true; }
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
                        if (old != null && IsHandleCreated) { try { BeginInvoke(new Action<Bitmap>(DisposeBitmapSafe), old); } catch { old.Dispose(); } }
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
                else { raw.UnlockBits(bd); raw.Dispose(); return null; }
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
                    int xx = Math.Min(w - 1, Math.Max(0, x)); int p = A[row + xx];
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
                    int yy = Math.Min(h - 1, Math.Max(0, y)); int p = B[yy * w + x];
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
        bgTimer.Stop(); refreshTimer.Stop(); fullTimer.Stop();
        lock (bgLock) { if (bgCache != null) { bgCache.Dispose(); bgCache = null; } }
        if (canvas != null) canvas.Dispose();
        ReleaseDib(); DisposeBrushes();
        fontCity.Dispose(); fontCond.Dispose(); fontTemp.Dispose(); fontHiLo.Dispose();
        fontDay.Dispose(); fontMax.Dispose(); fontMin.Dispose();
        base.OnFormClosing(e);
    }

    [STAThread]
    public static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new WeatherWidgetForm());
    }
}
