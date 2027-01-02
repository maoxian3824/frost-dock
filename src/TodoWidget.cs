using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

public class TodoWidgetForm : Form
{
    private class TodoItem { public string Text; public bool Done; }

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }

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
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);

    private const int LW = 216, LH = 252;
    private int W = 216, H = 252;
    private float uiScale = 1f;
    private const int MaxRows = 5;

    private Timer bgTimer, fullTimer, themeTimer;
    private bool hiddenByFullScreen = false, manualHidden = false, hideOnMaximized = false;

    private readonly object bgLock = new object();
    private Bitmap bgBitmap;
    private int[] bgPrev, bgBuf1, bgBuf2;
    private bool bgBusy = false, bgAgain = false;
    private int lastBgRequestTick = 0;

    private readonly List<TodoItem> items = new List<TodoItem>();
    private int scrollTop = 0, hoverVi = -1, rightRowIndex = -1, editingIndex = -1;
    private bool suppressCommit = false;

    private TextBox txtNew, txtEdit;
    private Font fontTitle = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
    private Font fontTodo = new Font("Microsoft YaHei UI", 9.5f);
    private Font fontInfo = new Font("Microsoft YaHei UI", 8.5f);
    private Font fontPlus = new Font("Segoe UI", 11f, FontStyle.Bold);

    private Brush brushMain, brushSub, brushAccent, brushWhite;
    private Pen penAccentOutline, penCbOutline, penStrike, penDivider, penBorder, penWhiteLine;
    private Color inputBgColor;
    private bool brushIsLight;

    private int themeMode = 0;
    private bool isLight = false, isTopMost = true, lockPos = false;
    private bool isDragging = false;
    private Point dragOffset;

    private ContextMenuStrip mainMenu = new ContextMenuStrip();
    private ContextMenuStrip rowMenu = new ContextMenuStrip();
    private ToolStripMenuItem[] wItems;
    private ToolStripMenuItem mAuto, mLight, mDark, topItem, lockItem, autoStartItem;

    public TodoWidgetForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Width = W; Height = H;
        DoubleBuffered = true;
        KeyPreview = true;
        Font = new Font("Microsoft YaHei UI", 9f);
        Text = "FrostTodoWidget";
        uiScale = GetDpiScale();
        W = (int)Math.Round(LW * uiScale);
        H = (int)Math.Round(LH * uiScale);

        LoadSettings();
        LoadTodos();
        TopMost = isTopMost;
        isLight = ComputeLight();

        mainMenu.RenderMode = ToolStripRenderMode.System;
        rowMenu.RenderMode = ToolStripRenderMode.System;
        BuildMenus();

        txtNew = new TextBox { BorderStyle = BorderStyle.None, Font = fontTodo };
        Controls.Add(txtNew);
        SendMessage(txtNew.Handle, 0x1501, (IntPtr)1, "添加待办，回车确认");
        txtNew.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddFromBox(); }
            else if (e.KeyCode == Keys.Escape) { txtNew.Text = ""; }
        };

        txtEdit = new TextBox { BorderStyle = BorderStyle.FixedSingle, Font = fontTodo, Visible = false };
        Controls.Add(txtEdit);
        txtEdit.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CommitEdit(true); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; CommitEdit(false); }
        };
        txtEdit.Leave += delegate { if (!suppressCommit) CommitEdit(true); };

        LayoutInputs();
        ApplyRegion();
        ApplyThemeColors();

        bgTimer = new Timer { Interval = 1500 };
        bgTimer.Tick += delegate { RequestBackground(false); };
        bgTimer.Start();

        themeTimer = new Timer { Interval = 1000 };
        themeTimer.Tick += delegate
        {
            bool nl = ComputeLight();
            if (nl != isLight) { isLight = nl; ApplyThemeColors(); Invalidate(); }
        };
        themeTimer.Start();

        fullTimer = new Timer { Interval = 500 };
        fullTimer.Tick += delegate { CheckFullScreenAutoHide(); };
        fullTimer.Start();

        Shown += delegate { RequestBackground(true); Invalidate(); };
    }

    private void LayoutInputs()
    {
        txtNew.Location = new Point((int)(21 * uiScale), (int)(212 * uiScale));
        txtNew.Size = new Size(W - (int)(80 * uiScale), (int)(23 * uiScale));
    }

    private void ApplyRegion()
    {
        using (GraphicsPath p = RoundPath(new RectangleF(0, 0, Width, Height), 24 * uiScale))
            Region = new Region(p);
    }

    private void BuildMenus()
    {
        AddWidgetGroupMenu(mainMenu);
        mainMenu.Items.Add(new ToolStripSeparator());
        mainMenu.Items.Add("清除已完成事项", null, delegate
        {
            CommitEdit(true);
            items.RemoveAll(delegate(TodoItem it) { return it.Done; });
            ClampScroll(); SaveTodos(); Invalidate();
        });
        mainMenu.Items.Add("清空所有事项", null, delegate
        {
            CommitEdit(false);
            if (items.Count == 0) return;
            if (MessageBox.Show("确定要清空全部待办事项吗？", "待办清单", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
            {
                items.Clear(); scrollTop = 0; SaveTodos(); Invalidate();
            }
        });
        mainMenu.Items.Add(new ToolStripSeparator());

        mAuto = new ToolStripMenuItem("主题：跟随系统");
        mLight = new ToolStripMenuItem("主题：浅色");
        mDark = new ToolStripMenuItem("主题：深色");
        mAuto.Click += delegate { SetTheme(0); };
        mLight.Click += delegate { SetTheme(1); };
        mDark.Click += delegate { SetTheme(2); };
        mainMenu.Items.Add(mAuto); mainMenu.Items.Add(mLight); mainMenu.Items.Add(mDark);

        topItem = new ToolStripMenuItem("总在最前显示");
        topItem.Click += delegate
        {
            isTopMost = !isTopMost; TopMost = isTopMost;
            SetWindowPos(Handle, isTopMost ? (IntPtr)(-1) : (IntPtr)(-2), Left, Top, Width, Height, 0x0013);
            SaveSettings();
        };
        lockItem = new ToolStripMenuItem("锁定位置（禁止拖动）");
        lockItem.Click += delegate { lockPos = !lockPos; SaveSettings(); };
        autoStartItem = new ToolStripMenuItem("开机自动启动");
        autoStartItem.Click += delegate { ToggleAutoStart(); };
        mainMenu.Items.Add(topItem); mainMenu.Items.Add(lockItem); mainMenu.Items.Add(autoStartItem);
        mainMenu.Items.Add("移到右上角", null, delegate
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            SetWindowPos(Handle, IntPtr.Zero, wa.Right - Width - (int)(24 * uiScale), wa.Top + (int)(20 * uiScale), Width, Height, 0x0040);
            RequestBackground(true); SaveSettings();
        });
        mainMenu.Items.Add(new ToolStripSeparator());
        mainMenu.Items.Add("退出待办小组件", null, delegate { Close(); });

        mainMenu.Opening += delegate
        {
            mAuto.Checked = themeMode == 0; mLight.Checked = themeMode == 1; mDark.Checked = themeMode == 2;
            topItem.Checked = isTopMost; lockItem.Checked = lockPos; autoStartItem.Checked = IsAutoStartEnabled();
            RefreshWidgetMenuChecks();
        };

        rowMenu.Items.Add("编辑此项", null, delegate { if (ValidRow(rightRowIndex)) StartEditRow(rightRowIndex); });
        rowMenu.Items.Add("切换完成状态", null, delegate
        {
            if (ValidRow(rightRowIndex)) { items[rightRowIndex].Done = !items[rightRowIndex].Done; SaveTodos(); Invalidate(); }
        });
        rowMenu.Items.Add("删除此项", null, delegate
        {
            if (ValidRow(rightRowIndex)) { CommitEdit(false); items.RemoveAt(rightRowIndex); ClampScroll(); SaveTodos(); Invalidate(); }
        });
    }

    private bool ValidRow(int i) { return i >= 0 && i < items.Count; }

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
                object v = k.GetValue("FrostTodoWidget");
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
                if (IsAutoStartEnabled()) k.DeleteValue("FrostTodoWidget", false);
                else k.SetValue("FrostTodoWidget", "\"" + Application.ExecutablePath + "\"");
            }
        }
        catch { }
    }

    private void AddFromBox()
    {
        CommitEdit(true);
        string t = txtNew.Text.Trim();
        if (t.Length == 0) return;
        items.Add(new TodoItem { Text = t, Done = false });
        txtNew.Text = "";
        scrollTop = Math.Max(0, items.Count - MaxRows);
        SaveTodos();
        Invalidate();
    }

    private void StartEditRow(int idx)
    {
        CommitEdit(true);
        editingIndex = idx;
        suppressCommit = false;
        txtEdit.Text = items[idx].Text;
        int vi = idx - scrollTop;
        float ry = 52 + vi * 29.5f;
        txtEdit.Location = new Point((int)(41 * uiScale), (int)((ry + 3) * uiScale));
        txtEdit.Size = new Size(W - (int)(96 * uiScale), (int)(23 * uiScale));
        ApplyEditColors();
        txtEdit.Visible = true;
        txtEdit.BringToFront();
        txtEdit.Focus();
        txtEdit.SelectAll();
        Invalidate();
    }

    private void CommitEdit(bool save)
    {
        if (editingIndex < 0) return;
        int idx = editingIndex;
        string text = txtEdit.Text.Trim();
        suppressCommit = true;
        editingIndex = -1;
        txtEdit.Visible = false;
        suppressCommit = false;
        if (save && ValidRow(idx))
        {
            if (text.Length == 0) { items.RemoveAt(idx); ClampScroll(); }
            else items[idx].Text = text;
            SaveTodos();
        }
        Invalidate();
    }

    private void ApplyEditColors()
    {
        txtEdit.BackColor = inputBgColor;
        txtEdit.ForeColor = isLight ? Color.FromArgb(28, 31, 38) : Color.FromArgb(242, 244, 248);
    }

    private void ApplyThemeColors()
    {
        ApplyBrushes();
        inputBgColor = isLight ? Color.FromArgb(255, 255, 255) : Color.FromArgb(46, 47, 60);
        txtNew.BackColor = inputBgColor;
        txtNew.ForeColor = isLight ? Color.FromArgb(28, 31, 38) : Color.FromArgb(242, 244, 248);
        ApplyEditColors();
    }

    private void ApplyBrushes()
    {
        if (brushMain != null && brushIsLight == isLight) return;
        DisposeBrushes();
        brushIsLight = isLight;
        brushMain = new SolidBrush(isLight ? Color.FromArgb(26, 29, 36) : Color.FromArgb(244, 246, 250));
        brushSub = new SolidBrush(isLight ? Color.FromArgb(110, 115, 126) : Color.FromArgb(170, 176, 190));
        brushAccent = new SolidBrush(Color.FromArgb(255, 132, 0));
        brushWhite = new SolidBrush(Color.White);
        penAccentOutline = new Pen(Color.FromArgb(255, 132, 0), 1.5f);
        penCbOutline = new Pen(isLight ? Color.FromArgb(160, 165, 178) : Color.FromArgb(120, 128, 145), 1.5f);
        penStrike = new Pen(isLight ? Color.FromArgb(150, 155, 165) : Color.FromArgb(150, 158, 172), 1.2f);
        penDivider = new Pen(isLight ? Color.FromArgb(45, 40, 50, 65) : Color.FromArgb(32, 255, 255, 255), 1f);
        penBorder = new Pen(isLight ? Color.FromArgb(170, 255, 255, 255) : Color.FromArgb(55, 255, 255, 255), 1.2f);
        penWhiteLine = new Pen(Color.White, 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    }

    private void DisposeBrushes()
    {
        if (brushMain != null) brushMain.Dispose();
        if (brushSub != null) brushSub.Dispose();
        if (brushAccent != null) brushAccent.Dispose();
        if (brushWhite != null) brushWhite.Dispose();
        if (penAccentOutline != null) penAccentOutline.Dispose();
        if (penCbOutline != null) penCbOutline.Dispose();
        if (penStrike != null) penStrike.Dispose();
        if (penDivider != null) penDivider.Dispose();
        if (penBorder != null) penBorder.Dispose();
        if (penWhiteLine != null) penWhiteLine.Dispose();
        brushMain = null;
    }

    private float RowY(int vi) { return 52f + vi * 29.5f; }

    private void ClampScroll()
    {
        int maxS = Math.Max(0, items.Count - MaxRows);
        if (scrollTop > maxS) scrollTop = maxS;
        if (scrollTop < 0) scrollTop = 0;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        Bitmap bg;
        lock (bgLock) bg = bgBitmap;
        if (bg != null) g.DrawImage(bg, 0, 0, W, H);
        using (Brush tint = new SolidBrush(isLight ? Color.FromArgb(192, 248, 249, 253) : Color.FromArgb(206, 24, 25, 33)))
            g.FillRectangle(tint, 0, 0, W, H);

        g.ScaleTransform(uiScale, uiScale);
        using (GraphicsPath cp = RoundPath(new RectangleF(0.8f, 0.8f, LW - 1.6f, LH - 1.6f), 23f))
            g.DrawPath(penBorder, cp);

        using (StringFormat sfL = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
        using (StringFormat sfR = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
        using (StringFormat sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.DrawString("待办清单", fontTitle, brushMain, new RectangleF(18, 12, 110, 26), sfL);
            int doneCnt = 0;
            foreach (TodoItem it in items) if (it.Done) doneCnt++;
            g.DrawString(doneCnt + "/" + items.Count, fontInfo, brushSub, new RectangleF(LW - 68, 13, 48, 24), sfR);
            g.DrawLine(penDivider, 14, 46, LW - 14, 46);

            using (StringFormat sfTodo = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            {
                if (items.Count == 0)
                {
                    g.DrawString("还没有待办事项\n在下面输入后按回车添加", fontInfo, brushSub, new RectangleF(10, 85, LW - 20, 56), sfC);
                }
                for (int vi = 0; vi < MaxRows; vi++)
                {
                    int ii = scrollTop + vi;
                    if (ii < 0 || ii >= items.Count) break;
                    TodoItem it = items[ii];
                    float ry = RowY(vi);

                    if (hoverVi == vi && editingIndex != ii)
                    {
                        using (Brush hb = new SolidBrush(isLight ? Color.FromArgb(22, 30, 40, 55) : Color.FromArgb(18, 255, 255, 255)))
                        using (GraphicsPath hr = RoundPath(new RectangleF(12, ry, LW - 24, 28), 8f))
                            g.FillPath(hb, hr);
                    }

                    RectangleF cbRect = new RectangleF(17, ry + 6, 16, 16);
                    using (GraphicsPath cb = RoundPath(cbRect, 4.5f))
                    {
                        if (it.Done)
                        {
                            g.FillPath(brushAccent, cb);
                            g.DrawLines(penWhiteLine, new PointF[] { new PointF(20.5f, ry + 14f), new PointF(23.4f, ry + 17f), new PointF(29.6f, ry + 10.6f) });
                        }
                        else g.DrawPath(penCbOutline, cb);
                    }

                    Brush tb = it.Done ? brushSub : brushMain;
                    RectangleF textRect = new RectangleF(42, ry + 2, LW - 98, 24);
                    g.DrawString(it.Text, fontTodo, tb, textRect, sfTodo);
                    if (it.Done)
                    {
                        SizeF sz = g.MeasureString(it.Text, fontTodo, new SizeF(LW - 98, 60), new StringFormat(StringFormatFlags.NoWrap));
                        float endX = Math.Min(LW - 56, 42 + sz.Width);
                        g.DrawLine(penStrike, 42, ry + 14, endX, ry + 14);
                    }

                    if (hoverVi == vi && editingIndex != ii)
                        g.DrawString("×", fontInfo, brushSub, new RectangleF(LW - 29, ry + 4, 18, 20), sfC);
                }
            }

            if (items.Count > MaxRows)
            {
                float trackH = 140f;
                float thumbH = Math.Max(20f, trackH * MaxRows / items.Count);
                float thumbY = 54f + (trackH - thumbH) * (scrollTop / (float)(items.Count - MaxRows));
                using (Brush tbBg = new SolidBrush(isLight ? Color.FromArgb(30, 40, 50, 65) : Color.FromArgb(28, 255, 255, 255)))
                    g.FillRectangle(tbBg, LW - 6f, 54f, 2.5f, trackH);
                g.FillRectangle(brushAccent, LW - 6f, thumbY, 2.5f, thumbH);
            }

            using (GraphicsPath pill = RoundPath(new RectangleF(14, 208, LW - 62, 28), 9f))
            {
                using (Brush pb = new SolidBrush(inputBgColor)) g.FillPath(pb, pill);
                using (Pen pp = new Pen(isLight ? Color.FromArgb(35, 30, 40, 55) : Color.FromArgb(30, 255, 255, 255), 1f))
                    g.DrawPath(pp, pill);
            }
            g.FillEllipse(brushAccent, LW - 34, 211, 22, 22);
            g.DrawLine(penWhiteLine, LW - 28f, 222f, LW - 18f, 222f);
            g.DrawLine(penWhiteLine, LW - 23f, 217f, LW - 23f, 227f);
        }
        base.OnPaint(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        float lx = e.X / uiScale, ly = e.Y / uiScale;

        if (e.Button == MouseButtons.Right)
        {
            int vi = GetVisibleRowAt(lx, ly);
            if (vi >= 0)
            {
                rightRowIndex = scrollTop + vi;
                rowMenu.Show(this, e.Location);
            }
            else mainMenu.Show(this, e.Location);
            return;
        }
        if (e.Button != MouseButtons.Left) return;

        float dPlus = (float)Math.Sqrt((lx - (LW - 23)) * (lx - (LW - 23)) + (ly - 222) * (ly - 222));
        if (dPlus <= 14)
        {
            CommitEdit(true);
            AddFromBox();
            return;
        }

        int rowVi = GetVisibleRowAt(lx, ly);
        if (rowVi >= 0)
        {
            int idx = scrollTop + rowVi;
            float ry = RowY(rowVi);
            if (lx >= 14 && lx <= 35 && ly >= ry + 4 && ly <= ry + 24)
            {
                CommitEdit(true);
                items[idx].Done = !items[idx].Done;
                SaveTodos(); Invalidate();
                return;
            }
            if (lx >= LW - 31 && lx <= LW - 10 && ly >= ry + 2 && ly <= ry + 26)
            {
                CommitEdit(false);
                items.RemoveAt(idx);
                ClampScroll(); SaveTodos(); Invalidate();
                return;
            }
            if (lx >= 36 && lx < LW - 32)
            {
                StartEditRow(idx);
                return;
            }
        }

        CommitEdit(true);
        if (!lockPos) { isDragging = true; dragOffset = new Point(e.X, e.Y); }
    }

    private int GetVisibleRowAt(float lx, float ly)
    {
        if (ly < 50 || ly > 202 || lx < 10 || lx > LW - 10) return -1;
        int vi = (int)Math.Floor((ly - 52f) / 29.5f);
        if (vi < 0 || vi >= MaxRows) return -1;
        return (scrollTop + vi) < items.Count ? vi : -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        float lx = e.X / uiScale, ly = e.Y / uiScale;
        int vi = GetVisibleRowAt(lx, ly);
        bool overClose = vi >= 0 && lx >= LW - 31;
        bool overCb = vi >= 0 && lx >= 14 && lx <= 35;
        Cursor cur = (overClose || overCb) ? Cursors.Hand : Cursors.Default;
        if (Cursor != cur) Cursor = cur;
        if (vi != hoverVi) { hoverVi = vi; Invalidate(); }
        if (isDragging && !lockPos)
        {
            Point sp = PointToScreen(new Point(e.X, e.Y));
            SetWindowPos(Handle, IntPtr.Zero, sp.X - dragOffset.X, sp.Y - dragOffset.Y, Width, Height, 0x0040);
            RequestBackground(false);
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hoverVi != -1) { hoverVi = -1; Invalidate(); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (items.Count <= MaxRows) return;
        CommitEdit(true);
        scrollTop -= e.Delta / 120;
        ClampScroll();
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (isDragging && e.Button == MouseButtons.Left)
        {
            isDragging = false;
            RequestBackground(true);
            SaveSettings();
        }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (IsHandleCreated) ApplyRegion();
    }

    protected override CreateParams CreateParams
    {
        get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x00000080; return cp; }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x8063)
        {
            CommitEdit(true);
            manualHidden = (m.WParam.ToInt32() != 0);
            SyncVisibility();
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { SetWindowDisplayAffinity(Handle, 0x0); } catch { }
        ApplyRegion();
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
                RequestBackground(true); Invalidate();
            }
            else if (!shouldShow && vis) ShowWindow(Handle, 0);
        }
        catch { }
    }

    private void SetTheme(int m)
    {
        themeMode = m;
        bool nl = ComputeLight();
        if (nl != isLight) { isLight = nl; ApplyThemeColors(); RequestBackground(true); }
        Invalidate(); SaveSettings();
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

    private string TodoFilePath() { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "todo_items.ini"); }
    private string SettingsPath() { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "todo_settings.ini"); }

    private void LoadTodos()
    {
        try
        {
            string p = TodoFilePath();
            if (!File.Exists(p)) return;
            foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
            {
                int bar = line.IndexOf('|');
                if (bar < 0) continue;
                bool done = line.Substring(0, bar).Trim() == "1";
                string b64 = line.Substring(bar + 1).Trim();
                string txt = Encoding.UTF8.GetString(Convert.FromBase64String(b64)).Trim();
                if (txt.Length > 0) items.Add(new TodoItem { Text = txt, Done = done });
            }
        }
        catch { }
    }

    private void SaveTodos()
    {
        try
        {
            List<string> lines = new List<string>();
            foreach (TodoItem it in items)
                lines.Add((it.Done ? "1|" : "0|") + Convert.ToBase64String(Encoding.UTF8.GetBytes(it.Text)));
            File.WriteAllLines(TodoFilePath(), lines.ToArray(), Encoding.UTF8);
        }
        catch { }
    }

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
                    int v;
                    if (k == "x" && int.TryParse(line.Substring(eq + 1).Trim(), out v)) { x = v; hasX = true; }
                    else if (k == "y" && int.TryParse(line.Substring(eq + 1).Trim(), out v)) { y = v; hasY = true; }
                    else if (k == "themeMode" && int.TryParse(line.Substring(eq + 1).Trim(), out v)) themeMode = Math.Max(0, Math.Min(2, v));
                    else if (k == "topmost") isTopMost = (line.Substring(eq + 1).Trim() == "1");
                    else if (k == "lockPos") lockPos = (line.Substring(eq + 1).Trim() == "1");
                    else if (k == "hidemax") hideOnMaximized = (line.Substring(eq + 1).Trim() == "1");
                }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (!hasX || !hasY) { x = wa.Left + (int)(24 * uiScale); y = wa.Top + (int)(20 * uiScale); }
            Left = x; Top = y;
        }
        catch { Left = 40; Top = 40; }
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
                        Bitmap old = bgBitmap;
                        bgBitmap = result;
                        if (old != null && IsHandleCreated)
                        {
                            try { BeginInvoke(new Action<Bitmap>(DisposeBitmapSafe), old); } catch { old.Dispose(); }
                        }
                        else if (old != null) old.Dispose();
                        try { BeginInvoke(new Action(Invalidate)); } catch { }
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

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        CommitEdit(true);
        SaveSettings();
        SaveTodos();
        bgTimer.Stop(); fullTimer.Stop(); themeTimer.Stop();
        lock (bgLock) { if (bgBitmap != null) { bgBitmap.Dispose(); bgBitmap = null; } }
        DisposeBrushes();
        fontTitle.Dispose(); fontTodo.Dispose(); fontInfo.Dispose(); fontPlus.Dispose();
        base.OnFormClosing(e);
    }

    [STAThread]
    public static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TodoWidgetForm());
    }
}
