using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

public class ClockWidgetForm : Form
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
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
    [DllImport("user32.dll")] private static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] private static extern void CopyMemory(IntPtr dest, IntPtr src, int count);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }

    private const string HanziGrid = "二十三一十三分零九一五二一十一分点零零一二七九点点十六八五一四十分点五二分六点点五三六四一二零十十七二五四三整一三一七二三九二五分十十一九六二二一四十八分分九分十二分九三分七零二一四一三分二十十一零三";
    private static readonly string[] HanziPaths = { "0c2636", "0c10111d24", "13182e585d", "13212e545d", "1d21575a5d", "03212e3f5d", "0e262e454c", "03212e565d", "1d272e4b4d", "1d212e444d", "0e17414c", "1317415b5d", "132642515d", "0326505c5d", "1d21505a5d", "1d2730334c", "0921424552", "091030314f", "13272f4b4d", "0c2642445d", "0c1832415d", "0e1746505b5d", "0e272d2f3b5d", "03172d425c5d", "0e213e4a5a5d", "0c212d30335d", "1d213b424555", "0e212d30565d", "13263e424b4d", "0326464a535d", "0c1738415d", "09213c4a5b5d", "091838425152", "09183c415c5d", "0c1735424955", "0918292f334d", "13173c414555", "1d27354a565d", "0c2138414b5d", "0e17384a4e5d", "132634414d", "0c26494a5b5d", "0e262b4a5155", "03272b4a5455", "0e171e1f5a5d", "1d212b2f3f5d", "09173441454c", "1321344a565d", "09172b2f4b5d", "03182b2f3d5d", "1d2628424f", "1d273f505b5d", "1d273f505152", "0c183f4a5c5d", "0c17224a5a5d", "1d26282f3f40", "03171c2f4552", "0e182830565d", "0c10224a4b4d", "09181c4a4e52", "0b1736", "142757595d", "0b262e324d", "14172e354c", "00212e5a5d", "0010111c4c", "00272e454c", "00272e565d", "14182e4b5d", "0b212e535d", "0018424c", "1421425b5d", "23274a5155", "1421425455", "232742494c", "23262f3352", "23272f454c", "232741565d", "0b182f4b4f", "00272f3d55", "0017464a55", "14262d41595d", "14173b415152", "0b174650545d", "14212d4a5a5d", "0017232f334f", "23273e41455d", "23263e41565d", "1426324a4b52", "232646505355", "14263c4a4d", "23263c41434d", "0b173c414752", "23262930354f", "14183541494c", "0b1829303f52", "001035424555", "00183842565d", "232635414b5d", "0026354a535d", "23262b414c", "00184950595d", "1426344a585d", "141834415c5d", "14212b2f4952", "14171e1f3f55", "0b263441454d", "23262b42565d", "0018344a4b52", "001834505355", "0b1722424c", "14173f42595d", "14213f505152", "142733415c5d", "00263f505a5d", "232628303f5d", "001722304555", "00102842565d", "0b101c414b4d", "1421222f535d", "052736", "022757595d", "05182e3b40", "05272e5c5d", "0521575a5d", "02262e334d", "05272e454f", "02212e314c", "02172e4b52", "051011444d", "05272f4d", "0217505b5d", "02184a585d", "05181f5455", "02171f345d", "022130334f", "0526414555", "02272f3a4f", "0218304b5d", "0226414452", "02183b4152", "05182d50595d", "021832505155", "052123425c5d", "05212d505a5d", "05182d303340", "05183e42454d", "0210144a565d", "02262d414b4c", "05103b4a4e4f", "02263c4152", "021738505b5d", "0527384a5155", "021038425c5d", "02263842494d", "0517292f3f5d", "052629304552", "02272942565d", "052735424b52", "02273c50535d", "0517494a4d", "05273441434c", "0517344a5155", "05102b305455", "0226344a5a5d", "05102b303f4d", "05213442454f", "05263442565d", "0526494a4b4f", "02273442535d", "052728424c", "052128505b5d", "05182241474f", "05212241545d", "02263f42494d", "02181c30335d", "0517222f4555", "02213f4a565d", "0527334a4b4c", "02263f414e52", "1e2136", "1e21575b5d", "1e272e3e4f", "1e212e5c5d", "1e262e344c", "1e272e3355", "1e212e454d", "1e262e3a4c", "1e262e4b52", "1e272e535d", "1e21415d", "1e2741595d", "1e2641464f", "1e2730384f", "1e2630495d", "1e2130335d", "1e27414555", "1e214a565d", "1e21304b5d", "1e21505355", "1e2123415d", "1e212d2f595d", "1e21324a5152", "1e27324a5c5d", "1e2147505a5d", "1e212d303f52", "1e2123304552", "1e213e41565d", "1e26464a4b55", "1e212330444d", "1e2629505d", "1e213850595d", "1e2729505155", "1e2738415c5d", "1e2129305a5d", "1e2629303f4f", "1e21292f454c", "1e213541565d", "1e2729414b55", "1e2735415355", "1e26495052", "1e212b30394d", "1e272b30585d", "1e21494a5c5d", "1e2134414952", "1e212b303f55", "1e213442454c", "1e27494a565d", "1e262b414b5d", "1e2149505355", "1e273f5055", "1e273f41484c", "1e262842585d", "1e273f50545d", "1e2628305a5d", "1e21222f3f4f", "1e213341454c", "1e213341565d", "1e263f424b52", "1e273f505355", "0a1036", "2227575b5d", "1c272e474c", "0a17575c5d", "2226575a5d", "0a182e3f40", "1c262e454d", "0a172e3a4f", "0a102e4b4d", "1c212e445d", "1c26505d", "1c26424855", "0a17303e4c", "2227505455", "222742495d", "2226303f52", "0a18414555", "1c2741565d", "0a17414b55", "0a101f535d", "22272d3052", "0a263250595d", "0a263242515d", "1c212d415c5d", "0a172d505a5d", "1c272d303340", "0a213e42455d", "1c263e42565d", "0a21464a4b4f", "1c273242535d", "0a17384252", "22263550595d", "1c2638505152", "1c2635425c5d", "0a272930344c", "1c26292f3f5d", "1c213c42455d", "0a263c42565d", "22263c424b52", "1c273c42535d", "0a27345052", "222734425b5d", "0a263441585d", "1c2749505c5d", "0a272b30494d", "0a262b303f4d", "0a262b30454d", "0a18344a565d", "2227344a4b52", "22272b4a4e55", "22273f5055", "0a273f4a5b5d", "2226334a585d", "222628303552", "1c2122305a5d", "222728303f40", "22272841454c", "1c212242565d", "1c213f424b4d", "22272850535d", "252636", "1a2157595d", "1a2757585d", "1a212e3855", "1a212e345d", "1a262e3340", "25272e454f", "1a272e3a52", "1a212e4b5d", "25262e4e5d", "2527304f", "1a264a595d", "1a212f3b4d", "1a2641545d", "25274a5a5d", "1a2730334d", "1a2630454d", "1a21303140", "2527424b4c", "1a262f4e5d", "25262d304c", "1a27464a5b5d", "1a272d41475d", "1a272d305c5d", "1a26464a5a5d", "25272d2f3f4f", "1a212d2f454c", "1a212d2f314f", "2527324a4b55", "1a21464a4e4f", "25263c4a4c", "1a273c41595d", "25263842585d", "252738415c5d", "1a273c505a5d", "2527292f3340", "1a2138424555", "1a272942565d", "25273c424b4d", "1a2735505355", "1a2649505d", "1a27494a5b5d", "2526494a515d", "2526494a5c5d", "25272b4a5a5d", "25262b2f334f", "1a272b304552", "1a21494a565d", "25262b4a4b55", "2527344a535d", "25263f414f", "1a2628304855", "1a26282f3e4f", "1a2133425455", "1a263f42495d", "252628303352", "252733424552", "2527284a565d", "252628414b55", "252733415355", "152136", "1521575b5d", "152757585d", "1518575c5d", "15272e5a5d", "15262e3f4d", "15262e454f", "15262e3a52", "15172e4b4f", "15262e3d52", "15273040", "152142434f", "15181f324c", "1521425c5d", "15184a5a5d", "1526303f52", "151842455d", "152741565d", "1518424b4c", "15174a535d", "151832424c", "15183e414855", "15273b50585d", "1517474a5c5d", "1518474a5a5d", "15182d30334f", "15213e414555", "1518324a565d", "1521464a4b55", "15263e4a4e52", "1527293040", "151829303740", "15273c41475d", "15183c415c5d", "151829414955", "1526292f3f4f", "15272930454c", "1521384a565d", "1521384a4b4f", "15273841444d", "1527494a55", "1527344a5b5d", "15184950585d", "1526344a5455", "1518344a5a5d", "15262b303352", "15212b414552", "15171e1f3140", "15272b424b4d", "15181e1f4e52", "15181c4255", "15212230434f", "15183f41474c", "1521284a5455", "1521224a5a5d", "15181c1f284d", "15263f41455d", "15263350565d", "1518282f4b5d", "151828424e5d", "1b2736", "1b27575b5d", "1b212e4752", "1b262e3c4f", "1b21575a5d", "1b212e3340", "1b272e454f", "1b272e315d", "1b272e4b52", "1b212e3d4f", "1b214a52", "1b274a595d", "1b2641585d", "1b2750545d", "1b26505a5d", "1b262f334f", "1b262f4555", "1b2650565d", "1b212f4b55", "1b2741535d", "1b2646505d", "1b213b425b5d", "1b2146505155", "1b263b4a5c5d", "1b212d2f344d", "1b272d303f4d", "1b213b414555", "1b262d50565d", "1b262d424b4d", "1b273241444d", "1b26384155", "1b2638505b5d", "1b213c50585d", "1b213c415c5d", "1b213c42494d", "1b2729303f55", "1b213542454d", "1b26384a565d", "1b26294a4b52", "1b2635414e5d", "1b27345052", "1b213442595d", "1b212b2f3e52", "1b212b425c5d", "1b2134424955", "1b212b2f3f40", "1b213442454f", "1b21494a565d", "1b26494a4b5d", "1b213450535d", "1b2733505d", "1b27284a595d", "1b26282f5152", "1b27334a545d", "1b21284a5a5d", "1b27282f3355", "1b273f42454d", "1b21334a565d", "1b2733414b52", "1b2728424e5d", "161736", "1627575b5d", "16272e3b55", "16272e5c5d", "0817575a5d", "08212e3f4d", "16212e454c", "16262e314d", "08212e4b55", "16262e4e55", "16264a52", "082742484f", "162742465d", "162130385d", "08262f494f", "1621303f40", "08212f455d", "0810193a4d", "16262f4b4d", "16171f5355", "1627325052", "16273241595d", "16272d41474f", "081047505c5d", "1618474a5a5d", "08212d30335d", "16213b42454d", "16274750565d", "1626464a4b5d", "08172d50535d", "08213c4155", "16173550595d", "08213c4a515d", "16213c505c5d", "08273841494c", "082629303f4f", "16272942455d", "0827292f3155", "16183c424b4f", "16262950535d", "0810495052", "08101e2f3740", "0826344a585d", "082634505c5d", "161734425a5d", "08181e303355", "162734424552", "08101e41565d", "162134414b5d", "082634414e52", "0827334255", "081722424855", "16273f50515d", "081722505c5d", "081822505a5d", "0826282f3f55", "082728424555", "08103342565d", "0817282f4b4f", "08273f414e55", "0d1736", "192157595d", "042757585d", "0417575c5d", "1921575a5d", "01172e3355", "0d102e4552", "1f212e3a4c", "04172e4b4c", "0d102e4e52", "0d18414d", "1921505b5d", "192141474c", "04171f3c4d", "011030344f", "0427303f52", "0d2742454c", "1f2750565d", "0117191b55", "1f274a535d", "1926464a4f", "0d1747505b5d", "1f213e505155", "192123505c5d", "0d10234a5a5d", "01212d303f4f", "0d272d42455d", "04173b42565d", "0127464a4b4f", "0d274650535d", "0d1038414c", "0d2135425b5d", "19273c50585d", "19263c4a5455", "0410354a5a5d", "0410292f3f4d", "04173542454d", "0d183541565d", "042629414b4f", "041835415355", "0118344252", "04174950595d", "1f262b2f585d", "0d181e415c5d", "0d171e505a5d", "19212b2f334d", "0d181e1f254f", "1926494a565d", "0d102b424b55", "0d10494a4e55", "04181c304c", "19212241595d", "0d103f4a515d", "042122505c5d", "192122415a5d", "1f272830334f", "0d2728304552", "0d172230314c", "0d273f414b52", "01273f50535d", "04091836", "0d1d212e5b5d", "04091857585d", "011d212e354d", "0d13262e5a5d", "0409262e3f4d", "011d272e455d", "191d272e565d", "0d13172e4b55", "0103102e535d", "0d0e274252", "040e21414855", "010c2642464c", "0d0e18505c5d", "010e274a5a5d", "04091830335d", "040e272f4552", "0d0e184a565d", "0113262f4b52", "010c18304e4f", "040e272d4252", "010e2646505b5d", "0d13214750585d", "0413213e4a5455", "010921474a5a5d", "0d13172330334d", "191d273b414555", "041327474a565d", "191d26474a4b52", "0413273b4a5355", "0d1d27354a4f", "040c183c41434f", "0103173c42474d", "0d1327354a5c5d", "0409273c41494c", "010c2629303f4f", "191d262941454d", "0413263c42565d", "191d2738414b55", "191d2135415355", "040c212b3040", "0d131734505b5d", "0d13171e50515d", "011d26494a5455", "041d263442494f", "0d13181e2f3f4d", "04092134414555", "010e173450565d", "041d212b2f4b4f", "191d26344a4e4f", "04091833505d", "041327284a5b5d", "0103262830474d", "0d13212830545d", "0d0e263f505a5d", "011d26282f3f4d", "0d1d213341454f", "010327284a565d", "010327284a4b4d", "011317282f4e5d", "0d142636", "040b102e374c", "1f23262e515d", "011426575c5d", "011427575a5d", "1f23272e3f4c", "1f23272e4555", "0123262e3a5d", "1923262e4b55", "0114172e444f", "0114171940", "0d14174a5b5d", "0d23272f585d", "1f2327303c4d", "040b174a5a5d", "040b181f334c", "1923262f454d", "0d142750565d", "040b17414b55", "19232730444c", "04232632505d", "0d23274750595d", "1f23274650515d", "1f23272d4a545d", "1923263e415a5d", "010b172d30334d", "0114273241454f", "0d23263b4a565d", "012327464a4b4d", "0123262d50535d", "1f2326354a55", "0423273c4a5b5d", "0d141738424755", "19232729303552", "0114183c505a5d", "1f232729303352", "0d14173c414555", "0d23273c42565d", "19232638424b4f", "19232629505355", "19232734414f", "1f2327494a595d", "0d14264950515d", "041427494a5455", "0114262b305a5d", "0414272b2f335d", "1f23272b41454c", "192327494a565d", "0423272b424b4d", "0123262b505355", "0423263f5052", "1f23273350595d", "192326334a5152", "1f23273f41545d", "04232728505a5d", "01141728303355", "040b173f414555", "0114172250565d", "01142122304b5d", "0114172850535d" };

    private static readonly string[] SkinNames = { "经典模拟表盘", "经典数字时钟", "活字汉字矩阵", "机械翻牌时钟", "滚轮数字时钟", "日晷进度光环" };
    private static readonly string[] WeekShort = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
    private static readonly string[] WeekFull = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };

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

    private readonly object bgLock = new object();
    private Bitmap bgCache;
    private int[] bgPrev;
    private int[] bgBuf1;
    private int[] bgBuf2;
    private bool bgBusy = false;
    private bool bgAgain = false;
    private int lastBgRequestTick = 0;

    private Bitmap canvas;
    private int lastCanvasW, lastCanvasH;

    private IntPtr dibScreenDc = IntPtr.Zero;
    private IntPtr dibMemDc = IntPtr.Zero;
    private IntPtr dibBitmap = IntPtr.Zero;
    private IntPtr dibOldObj = IntPtr.Zero;
    private IntPtr dibBits = IntPtr.Zero;
    private int dibW = 0, dibH = 0;

    private Font fontInfo = new Font("Microsoft YaHei UI", 9.5f);
    private Font fontSmall = new Font("Microsoft YaHei UI", 8.5f);
    private Font fontTime = new Font("Segoe UI", 40f, FontStyle.Bold);
    private Font fontTime12 = new Font("Segoe UI", 32f, FontStyle.Bold);
    private Font fontSec = new Font("Segoe UI", 15f, FontStyle.Bold);
    private Font fontSec12 = new Font("Segoe UI", 12.5f, FontStyle.Bold);
    private Font fontAmPm = new Font("Segoe UI", 10f, FontStyle.Bold);
    private Font fontHanzi = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
    private Font fontFlap = new Font("Segoe UI", 31f, FontStyle.Bold);
    private Font fontOdo = new Font("Segoe UI", 36f, FontStyle.Bold);
    private Font fontHaloTime = new Font("Segoe UI", 25f, FontStyle.Bold);

    private Pen penHour, penMin, penSec, penHourShadow, penMinShadow, penSecShadow;
    private Brush brushMain, brushSub, brushAccent, brushWatermark, brushRecess, brushCenterDot;
    private Pen penTrackRing, penTileBorder, penHinge;
    private Brush[] hanziFadeBrushes;
    private Brush[] hanziGlowBrushes;
    private Brush[] odoFadeBrushes;
    private Brush[] odoVeilBrushes;
    private Pen[] haloSegPens;

    private Bitmap dialFaceCache;
    private bool dialFaceBuilt = false, dialFaceLight = false;
    private Bitmap[] flapFaces;
    private bool flapFacesBuilt = false, flapFacesLight = false;

    private int style = 0;      // 0 表盘, 1 数字, 2 活字, 3 翻牌, 4 滚轮, 5 日晷
    private int themeMode = 0;
    private bool isLight = false;
    private bool isTopMost = true;
    private bool hour12 = false;
    private bool showSeconds = true;
    private bool lockPos = false;

    private long lastDrawnTickKey = -1;

    private int[] flapCur = { -1, -1, -1, -1 };
    private int[] flapPrev = new int[4];
    private long[] flapStartMs = new long[4];
    private static readonly int[] flapDelays = { 0, 45, 115, 160 };
    private const int FlapDurMs = 300;

    private float[] odoPos = new float[4];
    private float[] odoTarget = new float[4];
    private bool odoInit = false;

    private bool[] hanziTarget = new bool[100];
    private float[] hanziAlpha = new float[100];
    private int lastHanziMinKey = -1;

    private bool focusActive = false;
    private DateTime focusEnd;
    private DateTime focusDoneUntil = DateTime.MinValue;
    private bool focusSecondChime = false;
    private static readonly int FocusMinutes = 25;
    private static readonly RectangleF FocusBtnRect = new RectangleF(58f, 164f, 80f, 23f);

    private bool isDragging = false;
    private Point dragOffset;
    private Point mouseDownScreen;

    private ToolStripMenuItem[] skinMenuItems;
    private ToolStripMenuItem hour12Item, secItem, focusMenuItem;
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

        menu.RenderMode = ToolStripRenderMode.System;
        BuildMenu();

        renderTimer = new Timer();
        renderTimer.Tick += delegate { OnRenderTick(); };
        ApplyRenderInterval();

        bgTimer = new Timer { Interval = 1500 };
        bgTimer.Tick += delegate { RequestBackground(false); };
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
                InvalidateVisualCaches();
                if (IsHandleCreated)
                {
                    SetWindowPos(Handle, IntPtr.Zero, Left, Top, W, H, 0x0040);
                    ClampToWorkingArea(scr);
                    RequestBackground(true);
                }
                RenderFrame();
            }
            else if (themeChanged)
            {
                InvalidateVisualCaches();
                RequestBackground(true);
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
        ToolStripMenuItem skinRoot = new ToolStripMenuItem("皮肤样式（双击小组件可换肤）");
        skinMenuItems = new ToolStripMenuItem[SkinNames.Length];
        for (int i = 0; i < SkinNames.Length; i++)
        {
            int idx = i;
            skinMenuItems[i] = new ToolStripMenuItem(SkinNames[i]);
            skinMenuItems[i].Click += delegate { SetStyle(idx); };
            skinRoot.DropDownItems.Add(skinMenuItems[i]);
        }
        menu.Items.Add(skinRoot);

        menu.Items.Add("下一种皮肤", null, delegate { SetStyle((style + 1) % SkinNames.Length); });

        hour12Item = new ToolStripMenuItem("使用 12 小时制（AM/PM）");
        hour12Item.Click += delegate
        {
            hour12 = !hour12;
            ResetVisualStates();
            SaveSettings();
            RenderFrame();
        };

        secItem = new ToolStripMenuItem("显示秒数");
        secItem.Click += delegate
        {
            showSeconds = !showSeconds;
            ApplyRenderInterval();
            ResetVisualStates();
            SaveSettings();
            RenderFrame();
        };
        menu.Items.Add(secItem);
        menu.Items.Add(hour12Item);

        focusMenuItem = new ToolStripMenuItem("开始 25 分钟专注", null, delegate { ToggleFocus(); });
        menu.Items.Add(focusMenuItem);
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem mAuto = new ToolStripMenuItem("主题：跟随系统");
        ToolStripMenuItem mLight = new ToolStripMenuItem("主题：浅色");
        ToolStripMenuItem mDark = new ToolStripMenuItem("主题：深色");
        mAuto.Click += delegate { SetTheme(0); };
        mLight.Click += delegate { SetTheme(1); };
        mDark.Click += delegate { SetTheme(2); };
        menu.Items.Add(mAuto);
        menu.Items.Add(mLight);
        menu.Items.Add(mDark);
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem topItem = new ToolStripMenuItem("总在最前显示");
        topItem.Click += delegate
        {
            isTopMost = !isTopMost;
            TopMost = isTopMost;
            SetWindowPos(Handle, isTopMost ? (IntPtr)(-1) : (IntPtr)(-2), Left, Top, Width, Height, 0x0013);
            SaveSettings();
        };
        menu.Items.Add(topItem);

        ToolStripMenuItem lockItem = new ToolStripMenuItem("锁定位置（禁止拖动）");
        lockItem.Click += delegate { lockPos = !lockPos; SaveSettings(); };

        ToolStripMenuItem hidemaxItem = new ToolStripMenuItem("最大化窗口时自动隐藏");
        hidemaxItem.Click += delegate { hideOnMaximized = !hideOnMaximized; CheckFullScreenAutoHide(); SaveSettings(); };
        menu.Items.Add(lockItem);
        menu.Items.Add(hidemaxItem);
        menu.Items.Add("隐藏 / 显示（热键 Ctrl+Alt+D）", null, delegate
        {
            manualHidden = !manualHidden;
            SyncVisibility();
        });

        menu.Items.Add(new ToolStripSeparator());
        AddWidgetGroupMenu(menu);

        menu.Items.Add("移到右上角", null, delegate
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            SetWindowPos(Handle, IntPtr.Zero, wa.Right - Width - (int)Math.Round(24 * uiScale), wa.Top + (int)Math.Round(20 * uiScale), Width, Height, 0x0040);
            RequestBackground(true);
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
            hour12Item.Checked = hour12;
            secItem.Checked = showSeconds;
            lockItem.Checked = lockPos;
            for (int i = 0; i < skinMenuItems.Length; i++) skinMenuItems[i].Checked = (style == i);
            hour12Item.Visible = (style == 1 || style == 3 || style == 4);
            secItem.Visible = (style == 0 || style == 1 || style == 3 || style == 4);
            focusMenuItem.Visible = (style == 5);
            focusMenuItem.Text = focusActive ? "取消专注倒计时" : "开始 25 分钟专注";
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

    private static void ToggleSiblingWidget(int idx)
    {
        IntPtr h = FindWindow(null, WTitles[idx]);
        if (h == IntPtr.Zero)
        {
            string exe = FindSiblingExe(WExes[idx]);
            if (exe != null) { try { System.Diagnostics.Process.Start(exe); } catch { } }
            return;
        }
        PostMessage(h, 0x8063, new IntPtr(IsWindowVisible(h) ? 1 : 0), IntPtr.Zero);
    }

    private static void OpenAllWidgets()
    {
        for (int i = 0; i < 4; i++)
        {
            IntPtr h = FindWindow(null, WTitles[i]);
            if (h == IntPtr.Zero)
            {
                string exe = FindSiblingExe(WExes[i]);
                if (exe != null) { try { System.Diagnostics.Process.Start(exe); } catch { } }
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

    private static void ForwardWidgetHotkey(int hideFlag)
    {
        for (int i = 1; i < WTitles.Length; i++)
        {
            IntPtr h = FindWindow(null, WTitles[i]);
            if (h != IntPtr.Zero) PostMessage(h, 0x8063, new IntPtr(hideFlag), IntPtr.Zero);
        }
    }

    private void SetStyle(int s)
    {
        style = Math.Max(0, Math.Min(SkinNames.Length - 1, s));
        ApplyRenderInterval();
        ResetVisualStates();
        SaveSettings();
        RenderFrame();
    }

    private void ResetVisualStates()
    {
        lastDrawnTickKey = -1;
        for (int i = 0; i < 4; i++) { flapCur[i] = -1; flapStartMs[i] = 0; }
        odoInit = false;
        lastHanziMinKey = -1;
    }

    private void ApplyRenderInterval()
    {
        int ms;
        switch (style)
        {
            case 0: ms = showSeconds ? 33 : 200; break;
            case 1: ms = 200; break;
            case 5: ms = 50; break;
            default: ms = 33; break;
        }
        renderTimer.Interval = ms;
        if (IsHandleCreated && !renderTimer.Enabled) renderTimer.Start();
    }

    private long CurrentTickKey()
    {
        DateTime now = DateTime.Now;
        if (style == 0)
        {
            if (showSeconds) return (now.Hour % 12) * 36000000L + now.Minute * 600000L + now.Second * 10000L + now.Millisecond / 25;
            return now.Hour * 10000L + now.Minute * 100L;
        }
        if (style == 1)
        {
            if (showSeconds) return now.Hour * 10000L + now.Minute * 100L + now.Second;
            return now.Hour * 100L + now.Minute;
        }
        return now.Ticks;
    }

    private void OnRenderTick()
    {
        if (style == 0 || style == 1)
        {
            long k = CurrentTickKey();
            if (k == lastDrawnTickKey) return;
            lastDrawnTickKey = k;
            RenderFrame();
            return;
        }
        if (style == 2) { TickHanzi(); return; }
        if (style == 3) { TickFlap(); return; }
        if (style == 4) { TickOdo(); return; }
        if (style == 5)
        {
            TickHalo();
            RenderFrame();
        }
    }

    private static int Hour12Of(int h24)
    {
        int r = h24 % 12;
        return r == 0 ? 12 : r;
    }

    private void GetNumDigits(out int[] d)
    {
        DateTime now = DateTime.Now;
        int h = hour12 ? Hour12Of(now.Hour) : now.Hour;
        int m = now.Minute;
        d = new int[] { h / 10, h % 10, m / 10, m % 10 };
    }

    private void SetTheme(int mode)
    {
        themeMode = mode;
        bool newLight = ComputeLight();
        if (newLight != isLight)
        {
            isLight = newLight;
            InvalidateVisualCaches();
            RequestBackground(true);
        }
        RenderFrame();
        SaveSettings();
    }

    private void InvalidateVisualCaches()
    {
        lastCanvasW = 0;
        lastCanvasH = 0;
        dialFaceBuilt = false;
        flapFacesBuilt = false;
        if (dialFaceCache != null) { dialFaceCache.Dispose(); dialFaceCache = null; }
        DisposeFlapFaces();
        ResetVisualStates();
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
        MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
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
                RequestBackground(true);
                RenderFrame();
            }
            else if (!shouldShow && vis)
            {
                ShowWindow(Handle, 0);
            }
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x8063)
        {
            int hf = m.WParam.ToInt32();
            manualHidden = (hf != 0);
            SyncVisibility();
            ForwardWidgetHotkey(hf);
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
            if (IsHandleCreated) { RequestBackground(true); RenderFrame(); }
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
                        case "style": style = Math.Max(0, Math.Min(5, v)); break;
                        case "themeMode": themeMode = Math.Max(0, Math.Min(2, v)); break;
                        case "topmost": isTopMost = (v != 0); break;
                        case "hidemax": hideOnMaximized = (v != 0); break;
                        case "hour12": hour12 = (v != 0); break;
                        case "showSeconds": showSeconds = (v != 0); break;
                        case "lockPos": lockPos = (v != 0); break;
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
            string s = string.Format("x={0}\ny={1}\nstyle={2}\nthemeMode={3}\ntopmost={4}\nhidemax={5}\nhour12={6}\nshowSeconds={7}\nlockPos={8}\n",
                Left, Top, style, themeMode, isTopMost ? 1 : 0, hideOnMaximized ? 1 : 0, hour12 ? 1 : 0, showSeconds ? 1 : 0, lockPos ? 1 : 0);
            File.WriteAllText(SettingsPath(), s, Encoding.UTF8);
        }
        catch { }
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
        ClampToWorkingArea(Screen.FromHandle(Handle));
        lastWa = Screen.FromHandle(Handle).WorkingArea;
        lastDpi = (int)Math.Round(GetDpiScale() * 96f);
        ApplyRenderInterval();
        RequestBackground(true);
        RenderFrame();
        SaveSettings();
    }

    protected override void OnPaint(PaintEventArgs e) { }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x00080000;
            cp.ExStyle |= 0x00000080;
            cp.ExStyle |= 0x08000000;
            return cp;
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        mouseDownScreen = PointToScreen(new Point(e.X, e.Y));
        if (e.Button == MouseButtons.Left)
        {
            isDragging = !lockPos;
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
        if (isDragging && !lockPos)
        {
            Point screenPt = PointToScreen(new Point(e.X, e.Y));
            int nx = screenPt.X - dragOffset.X, ny = screenPt.Y - dragOffset.Y;
            SetWindowPos(Handle, IntPtr.Zero, nx, ny, Width, Height, 0x0040);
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
            Point upScreen = PointToScreen(new Point(e.X, e.Y));
            double moved = Math.Abs(upScreen.X - mouseDownScreen.X) + Math.Abs(upScreen.Y - mouseDownScreen.Y);
            if (moved < 5)
            {
                float lx = (e.X) / uiScale, ly = (e.Y) / uiScale;
                if (style == 5 && FocusBtnRect.Contains(lx, ly))
                    ToggleFocus();
            }
            ClampToWorkingArea(Screen.FromHandle(Handle));
            RequestBackground(true);
            RenderFrame();
            SaveSettings();
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left)
        {
            float lx = e.X / uiScale, ly = e.Y / uiScale;
            if (style == 5 && FocusBtnRect.Contains(lx, ly)) return;
            isDragging = false;
            SetStyle((style + 1) % SkinNames.Length);
        }
    }

    private void ToggleFocus()
    {
        if (focusActive)
        {
            focusActive = false;
            focusDoneUntil = DateTime.MinValue;
        }
        else
        {
            focusActive = true;
            focusEnd = DateTime.Now.AddMinutes(FocusMinutes);
            focusDoneUntil = DateTime.MinValue;
            focusSecondChime = false;
        }
        RenderFrame();
    }

    private void TickHalo()
    {
        DateTime now = DateTime.Now;
        if (focusActive && now >= focusEnd)
        {
            focusActive = false;
            focusDoneUntil = now.AddSeconds(4.5);
            focusSecondChime = false;
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        }
        if (!focusActive && now < focusDoneUntil && !focusSecondChime && (focusDoneUntil - now).TotalSeconds < 3.2)
        {
            focusSecondChime = true;
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        }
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
        int rad = Math.Max(4, (int)Math.Round(9 * uiScale));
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
                    if (bgAgain) { bgAgain = false; }
                    else { bgBusy = false; return; }
                }
            }
        }
        catch
        {
            lock (bgLock) { bgBusy = false; bgAgain = false; }
        }
    }

    private void DisposeBitmapSafe(Bitmap b)
    {
        if (b != null) b.Dispose();
    }

    private Bitmap CaptureAndBlur(int x, int y, int w, int h, int radius)
    {
        if (w <= 0 || h <= 0) return null;
        Bitmap raw = null;
        try
        {
            raw = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(raw))
                g.CopyFromScreen(x, y, 0, 0, new Size(w, h));

            BitmapData bd = raw.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int stride = bd.Stride / 4;
            try
            {
                int count = w * h;
                if (bgPrev == null || bgPrev.Length != count) { bgPrev = new int[count]; bgBuf1 = new int[count]; bgBuf2 = new int[count]; }
                int[] a = bgBuf1;
                if (stride == w)
                    Marshal.Copy(bd.Scan0, a, 0, count);
                else
                    for (int r = 0; r < h; r++) Marshal.Copy(IntPtr.Add(bd.Scan0, r * stride * 4), a, r * w, w);

                bool same = SamePixels(a, bgPrev, count);
                if (!same)
                {
                    Array.Copy(a, bgPrev, count);
                    BoxBlurBuffer(a, bgBuf2, w, h, radius, 2);
                    if (stride == w)
                        Marshal.Copy(a, 0, bd.Scan0, count);
                    else
                        for (int r = 0; r < h; r++) Marshal.Copy(a, r * w, IntPtr.Add(bd.Scan0, r * stride * 4), w);
                }
                else
                {
                    raw.UnlockBits(bd);
                    raw.Dispose();
                    return null;
                }
            }
            finally
            {
                if (raw != null) raw.UnlockBits(bd);
            }
            return raw;
        }
        catch
        {
            if (raw != null) raw.Dispose();
            return null;
        }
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

    private void EnsureThemeBrushes()
    {
        if (brushesLightInitialized && brushesLightValue == isLight) return;
        DisposeThemeBrushes();
        brushesLightInitialized = true;
        brushesLightValue = isLight;

        Color mainCol = isLight ? Color.FromArgb(24, 28, 36) : Color.FromArgb(246, 248, 252);
        Color subCol = isLight ? Color.FromArgb(105, 110, 122) : Color.FromArgb(176, 182, 196);
        Color accent = Color.FromArgb(255, 132, 0);
        Color dimCol = isLight ? Color.FromArgb(58, 45, 55, 72) : Color.FromArgb(42, 225, 232, 245);

        brushMain = new SolidBrush(mainCol);
        brushSub = new SolidBrush(subCol);
        brushAccent = new SolidBrush(accent);
        brushWatermark = new SolidBrush(dimCol);
        brushRecess = new SolidBrush(isLight ? Color.FromArgb(150, 222, 228, 238) : Color.FromArgb(120, 10, 11, 16));
        brushCenterDot = new SolidBrush(isLight ? Color.White : Color.FromArgb(24, 25, 31));

        penHour = MakeHandPen(mainCol, 6.0f);
        penMin = MakeHandPen(mainCol, 4.2f);
        penSec = MakeHandPen(accent, 2.0f);
        penHourShadow = MakeHandPen(Color.FromArgb(isLight ? 32 : 70, 0, 0, 0), 6.0f);
        penMinShadow = MakeHandPen(Color.FromArgb(isLight ? 32 : 70, 0, 0, 0), 4.2f);
        penSecShadow = MakeHandPen(Color.FromArgb(40, 0, 0, 0), 2.0f);

        penTrackRing = new Pen(isLight ? Color.FromArgb(40, 30, 40, 55) : Color.FromArgb(40, 255, 255, 255), 7f);
        penTrackRing.StartCap = penTrackRing.EndCap = LineCap.Round;

        penTileBorder = new Pen(isLight ? Color.FromArgb(200, 200, 210, 224) : Color.FromArgb(42, 255, 255, 255), 1f);
        penHinge = new Pen(isLight ? Color.FromArgb(110, 160, 170, 185) : Color.FromArgb(180, 8, 9, 13), 1.4f);

        hanziFadeBrushes = new Brush[17];
        hanziGlowBrushes = new Brush[17];
        Color litCol = isLight ? Color.FromArgb(235, 96, 42) : Color.FromArgb(255, 176, 72);
        for (int i = 0; i <= 16; i++)
        {
            float t = i / 16f;
            Color c = LerpColor(dimCol, litCol, t);
            hanziFadeBrushes[i] = new SolidBrush(c);
            hanziGlowBrushes[i] = new SolidBrush(Color.FromArgb((int)(52 * t), accent.R, accent.G, accent.B));
        }

        odoFadeBrushes = new Brush[11];
        for (int i = 0; i <= 10; i++)
            odoFadeBrushes[i] = new SolidBrush(Color.FromArgb((int)(mainCol.A * (0.34 + 0.66 * i / 10.0)), mainCol));

        Color veilCol = isLight ? Color.FromArgb(226, 233, 241) : Color.FromArgb(22, 23, 31);
        odoVeilBrushes = new Brush[7];
        for (int i = 0; i < 7; i++)
            odoVeilBrushes[i] = new SolidBrush(Color.FromArgb((int)(255 * (1 - i / 6.0) * 0.88), veilCol));

        Color[] stops = {
            Color.FromArgb(255, 145, 58), Color.FromArgb(255, 186, 66), Color.FromArgb(245, 118, 82),
            Color.FromArgb(148, 108, 240), Color.FromArgb(78, 140, 255), Color.FromArgb(255, 145, 58)
        };
        haloSegPens = new Pen[40];
        for (int i = 0; i < 40; i++)
        {
            float u = i / 39f * (stops.Length - 1);
            int idx = Math.Min(stops.Length - 2, (int)u);
            Color c = LerpColor(stops[idx], stops[idx + 1], u - idx);
            haloSegPens[i] = new Pen(c, 7f) { StartCap = LineCap.Flat, EndCap = (i == 0 || i == 39) ? LineCap.Round : LineCap.Flat };
        }
    }

    private static Color LerpColor(Color a, Color b, float t)
    {
        if (t < 0) t = 0; if (t > 1) t = 1;
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    private bool brushesLightInitialized = false;
    private bool brushesLightValue;

    private static Pen MakeHandPen(Color c, float width)
    {
        Pen p = new Pen(c, width);
        p.StartCap = LineCap.Round;
        p.EndCap = LineCap.Round;
        return p;
    }

    private void DisposeThemeBrushes()
    {
        if (brushMain != null) brushMain.Dispose();
        if (brushSub != null) brushSub.Dispose();
        if (brushAccent != null) brushAccent.Dispose();
        if (brushWatermark != null) brushWatermark.Dispose();
        if (brushRecess != null) brushRecess.Dispose();
        if (brushCenterDot != null) brushCenterDot.Dispose();
        Pen[] ps = { penHour, penMin, penSec, penHourShadow, penMinShadow, penSecShadow, penTrackRing, penTileBorder, penHinge };
        foreach (Pen p in ps) if (p != null) p.Dispose();
        DisposeBrushArray(hanziFadeBrushes); hanziFadeBrushes = null;
        DisposeBrushArray(hanziGlowBrushes); hanziGlowBrushes = null;
        DisposeBrushArray(odoFadeBrushes); odoFadeBrushes = null;
        DisposeBrushArray(odoVeilBrushes); odoVeilBrushes = null;
        if (haloSegPens != null) { foreach (Pen p in haloSegPens) if (p != null) p.Dispose(); haloSegPens = null; }
    }

    private static void DisposeBrushArray(Brush[] arr)
    {
        if (arr != null) foreach (Brush b in arr) if (b != null) b.Dispose();
    }

    private void RenderFrame()
    {
        if (!IsHandleCreated || (hiddenByFullScreen && !IsWindowVisible(Handle))) return;
        EnsureThemeBrushes();

        Bitmap bg = bgCache;
        if (bg == null) RequestBackground(true);

        if (canvas == null || lastCanvasW != W || lastCanvasH != H)
        {
            if (canvas != null) canvas.Dispose();
            canvas = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            lastCanvasW = W;
            lastCanvasH = H;
        }

        using (Graphics g = Graphics.FromImage(canvas))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            float rad = 28 * uiScale;
            using (GraphicsPath cardPath = RoundPath(new RectangleF(0, 0, W, H), rad))
            {
                g.SetClip(cardPath);
                if (bg != null) g.DrawImage(bg, 0, 0, W, H);
                Color tint = isLight ? Color.FromArgb(134, 246, 248, 252) : Color.FromArgb(130, 24, 25, 32);
                using (Brush tb = new SolidBrush(tint)) g.FillRectangle(tb, 0, 0, W, H);

                Color rimTop = isLight ? Color.FromArgb(215, 255, 255, 255) : Color.FromArgb(86, 255, 255, 255);
                Color rimBot = isLight ? Color.FromArgb(90, 160, 170, 190) : Color.FromArgb(24, 255, 255, 255);
                using (LinearGradientBrush rimBr = new LinearGradientBrush(new PointF(0, 0), new PointF(W * 0.6f, H), rimTop, rimBot))
                using (Pen bp = new Pen(rimBr, 1.3f * uiScale))
                    g.DrawPath(bp, cardPath);
                g.ResetClip();
            }

            switch (style)
            {
                case 0: DrawAnalog(g); break;
                case 1: DrawDigital(g); break;
                case 2: DrawHanzi(g); break;
                case 3: DrawFlap(g); break;
                case 4: DrawOdo(g); break;
                default: DrawHalo(g); break;
            }
        }
        Push(canvas);
    }

    private void DrawAnalog(Graphics g)
    {
        g.ScaleTransform(uiScale, uiScale);
        if (dialFaceCache == null || !dialFaceBuilt || dialFaceLight != isLight)
            BuildDialFace();
        g.DrawImage(dialFaceCache, 0, 0, LW, LH);

        float cx = LW / 2f, cy = 84f, R = 66f;
        DateTime now = DateTime.Now;
        float sec = now.Second + now.Millisecond / 1000f;
        float min = now.Minute + (showSeconds ? sec / 60f : 0f);
        float hr = (now.Hour % 12) + min / 60f;

        double hAng = (hr * 30 - 90) * Math.PI / 180.0;
        double mAng = (min * 6 - 90) * Math.PI / 180.0;

        DrawHand(g, hAng, cx, cy, R * 0.52f, 5f, penHourShadow, penHour);
        DrawHand(g, mAng, cx, cy, R * 0.76f, 6f, penMinShadow, penMin);

        if (showSeconds)
        {
            double sAng = (sec * 6 - 90) * Math.PI / 180.0;
            float tx = (float)(cx - Math.Cos(sAng) * 15), ty = (float)(cy - Math.Sin(sAng) * 15);
            float sx = (float)(cx + Math.Cos(sAng) * R * 0.84f), sy = (float)(cy + Math.Sin(sAng) * R * 0.84f);
            g.DrawLine(penSecShadow, tx + 1.5f, ty + 2f, sx + 1.5f, sy + 2f);
            g.DrawLine(penSec, tx, ty, sx, sy);
        }

        Color centerCol = showSeconds ? Color.FromArgb(255, 132, 0) : (isLight ? Color.FromArgb(28, 30, 36) : Color.FromArgb(242, 244, 248));
        using (Brush cb = new SolidBrush(centerCol)) g.FillEllipse(cb, cx - 4.8f, cy - 4.8f, 9.6f, 9.6f);
        g.FillEllipse(brushCenterDot, cx - 1.8f, cy - 1.8f, 3.6f, 3.6f);

        string info = now.ToString("M月d日 ") + WeekShort[(int)now.DayOfWeek];
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(info, fontInfo, brushSub, new RectangleF(0, 160, LW, 22), sf);
    }

    private static void DrawHand(Graphics g, double ang, float cx, float cy, float len, float backLen, Pen shadow, Pen main)
    {
        float tx = (float)(cx - Math.Cos(ang) * backLen), ty = (float)(cy - Math.Sin(ang) * backLen);
        float x2 = (float)(cx + Math.Cos(ang) * len), y2 = (float)(cy + Math.Sin(ang) * len);
        g.DrawLine(shadow, tx + 1.5f, ty + 2f, x2 + 1.5f, y2 + 2f);
        g.DrawLine(main, tx, ty, x2, y2);
    }

    private void BuildDialFace()
    {
        if (dialFaceCache != null) dialFaceCache.Dispose();
        dialFaceCache = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        using (Graphics fg = Graphics.FromImage(dialFaceCache))
        {
            fg.SmoothingMode = SmoothingMode.AntiAlias;
            fg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            fg.ScaleTransform(uiScale, uiScale);

            float cx = LW / 2f, cy = 84f, R = 66f;
            Color dialFill = isLight ? Color.FromArgb(242, 250, 252, 255) : Color.FromArgb(246, 24, 25, 31);
            Color borderCol = isLight ? Color.FromArgb(210, 210, 218, 228) : Color.FromArgb(55, 255, 255, 255);
            using (Brush b = new SolidBrush(dialFill)) fg.FillEllipse(b, cx - R, cy - R, R * 2, R * 2);
            using (Pen p = new Pen(borderCol, 1.4f)) fg.DrawEllipse(p, cx - R + 0.7f, cy - R + 0.7f, R * 2 - 1.4f, R * 2 - 1.4f);

            using (Pen majorPen = MakeHandPen(isLight ? Color.FromArgb(45, 48, 56) : Color.FromArgb(228, 232, 240), 3f))
            using (Pen minorPen = MakeHandPen(isLight ? Color.FromArgb(155, 160, 172) : Color.FromArgb(125, 132, 145), 1.4f))
            {
                for (int i = 0; i < 60; i++)
                {
                    double ang = (i * 6 - 90) * Math.PI / 180.0;
                    bool major = (i % 5 == 0);
                    float r1 = R - (major ? 11.5f : 7f);
                    float r2 = R - 4f;
                    Pen tp = major ? majorPen : minorPen;
                    fg.DrawLine(tp, (float)(cx + Math.Cos(ang) * r1), (float)(cy + Math.Sin(ang) * r1), (float)(cx + Math.Cos(ang) * r2), (float)(cy + Math.Sin(ang) * r2));
                }
            }
        }
        dialFaceBuilt = true;
        dialFaceLight = isLight;
    }

    private void DrawDigital(Graphics g)
    {
        g.ScaleTransform(uiScale, uiScale);
        DateTime now = DateTime.Now;

        using (StringFormat sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            string topLine = now.ToString("M月d日 ") + WeekFull[(int)now.DayOfWeek];
            g.DrawString(topLine, fontInfo, brushSub, new RectangleF(0, 28, LW, 26), sfC);
        }

        int hVal = hour12 ? Hour12Of(now.Hour) : now.Hour;
        string timeStr = hour12 ? (hVal.ToString("00") + ":" + now.Minute.ToString("00")) : now.ToString("HH:mm");

        Font fTime = hour12 ? fontTime12 : fontTime;
        Font fSec = hour12 ? fontSec12 : fontSec;
        using (StringFormat sfTight = new StringFormat(StringFormat.GenericTypographic))
        {
            SizeF timeSize = g.MeasureString(timeStr, fTime, 1000, sfTight);
            string secStr = ":" + now.Second.ToString("00");
            string apStr = hour12 ? (now.Hour < 12 ? "AM" : "PM") : null;
            SizeF secSize = showSeconds ? g.MeasureString(secStr, fSec, 500, sfTight) : SizeF.Empty;
            SizeF apSize = hour12 ? g.MeasureString(apStr, fontAmPm, 500, sfTight) : SizeF.Empty;

            float gapSec = showSeconds ? 4f : 0f;
            float gapAp = hour12 ? 7f : 0f;
            float groupW = timeSize.Width + gapSec + (showSeconds ? secSize.Width : 0f) + gapAp + (hour12 ? apSize.Width : 0f);
            float startX = (LW - groupW) / 2f;
            float bandY = 58f, bandH = 68f;

            using (StringFormat sfNear = new StringFormat(StringFormat.GenericTypographic))
            {
                sfNear.Alignment = StringAlignment.Near;
                sfNear.LineAlignment = StringAlignment.Center;
                g.DrawString(timeStr, fTime, brushMain, new RectangleF(startX, bandY, timeSize.Width + 12f, bandH), sfNear);
                float cursorX = startX + timeSize.Width + gapSec;
                if (showSeconds)
                {
                    g.DrawString(secStr, fSec, brushAccent, new RectangleF(cursorX, bandY, secSize.Width + 12f, bandH), sfNear);
                    cursorX += secSize.Width + gapAp;
                }
                if (hour12)
                    g.DrawString(apStr, fontAmPm, brushSub, new RectangleF(cursorX, bandY, apSize.Width + 12f, bandH), sfNear);
            }
        }

        float barW = 20f, barH = 3.6f;
        using (GraphicsPath bar = RoundPath(new RectangleF((LW - barW) / 2f, 140f, barW, barH), barH / 2f))
            g.FillPath(brushAccent, bar);
    }

    private void TickHanzi()
    {
        DateTime now = DateTime.Now;
        int minKey = now.Hour * 100 + now.Minute;
        if (minKey != lastHanziMinKey)
        {
            lastHanziMinKey = minKey;
            int h12 = Hour12Of(now.Hour);
            int idx = (h12 - 1) * 60 + now.Minute;
            for (int c = 0; c < 100; c++) hanziTarget[c] = false;
            string hex = HanziPaths[idx];
            for (int k = 0; k < hex.Length; k += 2)
            {
                int cell = Convert.ToInt32(hex.Substring(k, 2), 16);
                hanziTarget[cell] = true;
            }
        }

        bool moving = false;
        for (int c = 0; c < 100; c++)
        {
            float target = hanziTarget[c] ? 1f : 0f;
            float diff = target - hanziAlpha[c];
            if (Math.Abs(diff) > 0.012f)
            {
                hanziAlpha[c] += diff * 0.28f;
                moving = true;
            }
            else if (hanziAlpha[c] != target)
            {
                hanziAlpha[c] = target;
                moving = true;
            }
        }
        if (moving) RenderFrame();
    }

    private void DrawHanzi(Graphics g)
    {
        g.ScaleTransform(uiScale, uiScale);
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            float x0 = 15f, y0 = 14f, pitchX = 16.6f, pitchY = 15.4f;
            for (int r = 0; r < 10; r++)
            {
                for (int c = 0; c < 10; c++)
                {
                    int idx = r * 10 + c;
                    float cx = x0 + c * pitchX + pitchX / 2f;
                    float cy = y0 + r * pitchY + pitchY / 2f;
                    float a = hanziAlpha[idx];
                    int step = Math.Max(0, Math.Min(16, (int)Math.Round(a * 16f)));
                    RectangleF cellRect = new RectangleF(cx - 7.5f, cy - 7.5f, 15f, 15f);
                    if (step > 0)
                    {
                        using (GraphicsPath gp = RoundPath(cellRect, 4.5f))
                            g.FillPath(hanziGlowBrushes[step], gp);
                    }
                    g.DrawString(HanziGrid[idx].ToString(), fontHanzi, hanziFadeBrushes[step], new RectangleF(cx - 10, cy - 10, 20, 20), sf);
                }
            }

            DateTime now = DateTime.Now;
            string apText = (now.Hour < 12 ? "上午" : "下午") + " · " + WeekShort[(int)now.DayOfWeek];
            g.DrawString(apText, fontSmall, brushSub, new RectangleF(0, 176, LW, 18), sf);
        }
    }

    private static readonly float[] ColXs = { 12f, 54f, 104f, 146f };
    private const float TileW = 38f, TileH = 62f, TileTopY = 56f, FlapHingeY = 87f;

    private void BuildFlapFaces()
    {
        DisposeFlapFaces();
        int twp = Math.Max(2, (int)Math.Round(TileW * uiScale));
        int thp = Math.Max(2, (int)Math.Round(TileH * uiScale));
        flapFaces = new Bitmap[10];
        Color bgCol = isLight ? Color.FromArgb(248, 250, 252, 255) : Color.FromArgb(248, 22, 23, 30);
        Color borderCol = isLight ? Color.FromArgb(205, 200, 210, 224) : Color.FromArgb(45, 255, 255, 255);
        Color textCol = isLight ? Color.FromArgb(28, 31, 40) : Color.FromArgb(246, 248, 252);

        for (int d = 0; d < 10; d++)
        {
            Bitmap b = new Bitmap(twp, thp, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(uiScale, uiScale);
                using (GraphicsPath rp = RoundPath(new RectangleF(0.5f, 0.5f, TileW - 1f, TileH - 1f), 7f))
                {
                    using (Brush bb = new SolidBrush(bgCol)) g.FillPath(bb, rp);
                    using (Pen pp = new Pen(borderCol, 1f)) g.DrawPath(pp, rp);
                    g.SetClip(rp);
                }
                using (Brush tb = new SolidBrush(textCol))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(d.ToString(), fontFlap, tb, new RectangleF(0, -2f, TileW, TileH), sf);
            }
            flapFaces[d] = b;
        }
        flapFacesBuilt = true;
        flapFacesLight = isLight;
    }

    private void DisposeFlapFaces()
    {
        if (flapFaces != null) { foreach (Bitmap b in flapFaces) if (b != null) b.Dispose(); flapFaces = null; }
        flapFacesBuilt = false;
    }

    private void TickFlap()
    {
        int[] d = new int[4];
        GetNumDigits(out d);
        long now = Environment.TickCount;
        bool justInit = false;
        for (int i = 0; i < 4; i++)
        {
            if (flapCur[i] < 0)
            {
                justInit = true;
                flapCur[i] = d[i];
                flapPrev[i] = d[i];
                flapStartMs[i] = -100000;
            }
            else if (flapCur[i] != d[i])
            {
                flapPrev[i] = flapCur[i];
                flapCur[i] = d[i];
                flapStartMs[i] = now;
            }
        }
        bool animating = false;
        for (int i = 0; i < 4; i++)
            if (now - flapStartMs[i] < FlapDurMs + flapDelays[i] + 30) animating = true;
        if (justInit || animating) RenderFrame();
    }

    private void DrawFlap(Graphics g)
    {
        if (flapFaces == null || !flapFacesBuilt || flapFacesLight != isLight) BuildFlapFaces();
        g.ScaleTransform(uiScale, uiScale);
        long now = Environment.TickCount;
        float halfH = TileH / 2f;
        float hingeY = FlapHingeY;

        for (int i = 0; i < 4; i++)
        {
            float x = ColXs[i];
            int prevD = flapPrev[i] < 0 ? flapCur[i] : flapPrev[i];
            int curD = flapCur[i] < 0 ? 0 : flapCur[i];

            float e = (now - flapStartMs[i] - flapDelays[i]) / (float)FlapDurMs;
            if (e < 0) e = 0; if (e > 1) e = 1;
            if (flapPrev[i] == flapCur[i]) e = 1;

            RectangleF topClip = new RectangleF(x, TileTopY, TileW, halfH);
            RectangleF botClip = new RectangleF(x, TileTopY + halfH, TileW, halfH);
            GraphicsState gs = g.Save();
            g.SetClip(topClip);
            g.DrawImage(flapFaces[curD], new RectangleF(x, TileTopY, TileW, TileH));
            g.Restore(gs);

            gs = g.Save();
            g.SetClip(botClip);
            g.DrawImage(flapFaces[e >= 1f ? curD : prevD], new RectangleF(x, TileTopY, TileW, TileH));
            g.Restore(gs);

            if (e > 0f && e < 1f)
            {
                if (e < 0.5f)
                {
                    float u = e * 2f;
                    float curH = halfH * (float)Math.Cos(u * Math.PI / 2.0);
                    if (curH > 0.05f)
                    {
                        RectangleF dst = new RectangleF(x, hingeY - curH, TileW, curH);
                        gs = g.Save();
                        g.SetClip(dst);
                        g.DrawImage(flapFaces[prevD], new RectangleF(x, TileTopY, TileW, TileH));
                        using (Brush sh = new SolidBrush(Color.FromArgb((int)(110 * u), 0, 0, 0)))
                            g.FillRectangle(sh, dst);
                        g.Restore(gs);
                    }
                }
                else
                {
                    float u = (e - 0.5f) * 2f;
                    float curH = halfH * (float)Math.Sin(u * Math.PI / 2.0);
                    if (curH > 0.05f)
                    {
                        RectangleF srcR = new RectangleF(0, flapFaces[curD].Height / 2f, flapFaces[curD].Width, flapFaces[curD].Height / 2f);
                        RectangleF dst = new RectangleF(x, hingeY, TileW, curH);
                        gs = g.Save();
                        g.SetClip(dst);
                        g.DrawImage(flapFaces[curD], dst, srcR, GraphicsUnit.Pixel);
                        using (Brush sh = new SolidBrush(Color.FromArgb((int)(120 * (1 - u)), 0, 0, 0)))
                            g.FillRectangle(sh, dst);
                        g.Restore(gs);
                    }
                }
            }

            using (GraphicsPath rp = RoundPath(new RectangleF(x, TileTopY, TileW, TileH), 7f))
                g.DrawPath(penTileBorder, rp);
            using (Pen gapP = new Pen(isLight ? Color.FromArgb(190, 140, 150, 165) : Color.FromArgb(235, 6, 7, 11), 2f))
                g.DrawLine(gapP, x + 1f, hingeY, x + TileW - 1f, hingeY);
            using (Pen hlP = new Pen(Color.FromArgb(isLight ? 150 : 26, 255, 255, 255), 1f))
                g.DrawLine(hlP, x + 2f, hingeY + 1.6f, x + TileW - 2f, hingeY + 1.6f);
            using (Brush nb = new SolidBrush(isLight ? Color.FromArgb(120, 120, 132, 150) : Color.FromArgb(130, 160, 170, 190)))
            {
                g.FillRectangle(nb, x - 0.5f, hingeY - 3.5f, 2.5f, 7f);
                g.FillRectangle(nb, x + TileW - 2f, hingeY - 3.5f, 2.5f, 7f);
            }
        }

        g.FillEllipse(brushAccent, 98f - 2.5f, 80f - 2.5f, 5f, 5f);
        g.FillEllipse(brushAccent, 98f - 2.5f, 94f - 2.5f, 5f, 5f);

        DateTime dt = DateTime.Now;
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            string dateLine = dt.ToString("M月d日 ") + WeekShort[(int)dt.DayOfWeek];
            g.DrawString(dateLine, fontInfo, brushSub, new RectangleF(0, 133, LW, 22), sf);
            if (showSeconds)
                g.DrawString(dt.ToString("ss"), fontAmPm, brushAccent, new RectangleF(0, 158, LW, 22), sf);
        }
    }

    private void TickOdo()
    {
        int[] d = new int[4];
        GetNumDigits(out d);
        bool moving = false;
        for (int i = 0; i < 4; i++)
        {
            if (!odoInit)
            {
                odoPos[i] = d[i];
                odoTarget[i] = d[i];
            }
            else
            {
                int cur = ((int)Math.Round(odoTarget[i])) % 10;
                if (cur < 0) cur += 10;
                if (cur != d[i])
                {
                    int delta = (d[i] - cur + 10) % 10;
                    odoTarget[i] += delta;
                }
            }
            float diff = odoTarget[i] - odoPos[i];
            if (Math.Abs(diff) > 0.004f)
            {
                odoPos[i] += diff * 0.24f;
                moving = true;
            }
            else if (odoPos[i] != odoTarget[i])
            {
                odoPos[i] = odoTarget[i];
                moving = true;
            }
        }
        odoInit = true;
        if (moving) RenderFrame();
    }

    private void DrawOdo(Graphics g)
    {
        g.ScaleTransform(uiScale, uiScale);
        float winTop = 46f, winH = 86f, cy = winTop + winH / 2f;
        const float pitch = 41f;
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            for (int i = 0; i < 4; i++)
            {
                float x = ColXs[i];
                GraphicsState gs = g.Save();
                using (GraphicsPath clipPath = RoundPath(new RectangleF(x, winTop, TileW, winH), 8f))
                {
                    g.SetClip(clipPath);
                    g.FillRectangle(brushRecess, new RectangleF(x, winTop, TileW, winH));

                    float p = odoPos[i];
                    int baseInt = (int)Math.Floor(p);
                    for (int k = baseInt - 2; k <= baseInt + 2; k++)
                    {
                        float dy = (k - p) * pitch;
                        float dist = Math.Abs(k - p);
                        if (dist > 1.35f) continue;
                        int bIdx = Math.Max(0, Math.Min(10, (int)Math.Round((1 - dist * 0.85f) * 10)));
                        int digit = ((k % 10) + 10) % 10;
                        float yCenter = cy + dy;
                        g.DrawString(digit.ToString(), fontOdo, odoFadeBrushes[bIdx], new RectangleF(x - 5, yCenter - 30, TileW + 10, 60), sf);
                    }

                    float bandH = 17f / 7f;
                    for (int s = 0; s < 7; s++)
                    {
                        g.FillRectangle(odoVeilBrushes[s], new RectangleF(x, winTop + s * bandH, TileW, bandH + 1f));
                        g.FillRectangle(odoVeilBrushes[s], new RectangleF(x, winTop + winH - (s + 1) * bandH, TileW, bandH + 1f));
                    }
                    g.ResetClip();
                }
                using (GraphicsPath rp = RoundPath(new RectangleF(x, winTop, TileW, winH), 8f))
                    g.DrawPath(penTileBorder, rp);
                g.Restore(gs);
            }
        }

        g.FillEllipse(brushAccent, 98f - 2.5f, cy - 15f, 5f, 5f);
        g.FillEllipse(brushAccent, 98f - 2.5f, cy + 10f, 5f, 5f);

        DateTime now = DateTime.Now;
        using (StringFormat sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            string line = now.ToString("M月d日 ") + WeekShort[(int)now.DayOfWeek];
            g.DrawString(line, fontInfo, brushSub, new RectangleF(0, 146, LW, 24), sfC);
            if (hour12)
                g.DrawString(now.Hour < 12 ? "AM" : "PM", fontAmPm, brushAccent, new RectangleF(0, 168, LW, 20), sfC);
        }
    }

    private void DrawHalo(Graphics g)
    {
        g.ScaleTransform(uiScale, uiScale);
        DateTime now = DateTime.Now;
        float cx = 98f, cy = 84f, R = 72f;

        g.DrawEllipse(penTrackRing, cx - R, cy - R, R * 2, R * 2);

        float frac;
        Color dotCol = Color.FromArgb(255, 132, 0);
        if (focusActive)
        {
            double remSec = (focusEnd - now).TotalSeconds;
            frac = (float)Math.Max(0, Math.Min(1, remSec / (FocusMinutes * 60.0)));
            if (frac > 0.002f)
            {
                using (Pen fp = MakeHandPen(dotCol, 7f)) g.DrawArc(fp, cx - R, cy - R, R * 2, R * 2, -90f, frac * 360f);
            }
        }
        else
        {
            double daySec = now.Hour * 3600 + now.Minute * 60 + now.Second + now.Millisecond / 1000.0;
            frac = (float)(daySec / 86400.0);
            float sweepTotal = frac * 360f;
            for (int s = 0; s < 40; s++)
            {
                float segStart = s * 9f;
                if (segStart >= sweepTotal) break;
                float segSweep = Math.Min(9.4f, sweepTotal - segStart);
                haloSegPens[s].EndCap = (segStart + segSweep >= sweepTotal - 0.1f) ? LineCap.Round : LineCap.Flat;
                g.DrawArc(haloSegPens[s], cx - R, cy - R, R * 2, R * 2, -90f + segStart, segSweep);
            }
            double tipAng = (-90 + sweepTotal) * Math.PI / 180.0;
            dotCol = Color.FromArgb(255, 160, 60);
        }

        double tipA = (-90 + frac * 360) * Math.PI / 180.0;
        float tx = (float)(cx + Math.Cos(tipA) * R), ty = (float)(cy + Math.Sin(tipA) * R);
        using (Brush glow = new SolidBrush(Color.FromArgb(70, dotCol))) g.FillEllipse(glow, tx - 7f, ty - 7f, 14f, 14f);
        g.FillEllipse(brushAccent, tx - 4f, ty - 4f, 8f, 8f);

        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            string centerText, subText;
            Brush subBrush = brushSub;
            if (focusActive)
            {
                TimeSpan rem = focusEnd - now;
                if (rem.TotalSeconds < 0) rem = TimeSpan.Zero;
                centerText = ((int)rem.TotalMinutes).ToString("00") + ":" + rem.Seconds.ToString("00");
                subText = "专注中 · 加油";
                subBrush = brushAccent;
            }
            else if (now < focusDoneUntil)
            {
                centerText = now.ToString("HH:mm");
                subText = "专注完成！";
                subBrush = brushAccent;
            }
            else
            {
                centerText = now.ToString("HH:mm");
                subText = now.ToString("M月d日 ") + WeekShort[(int)now.DayOfWeek];
            }
            g.DrawString(centerText, fontHaloTime, brushMain, new RectangleF(18, 56, LW - 36, 46), sf);
            g.DrawString(subText, fontSmall, subBrush, new RectangleF(18, 101, LW - 36, 20), sf);
        }

        bool active = focusActive;
        using (GraphicsPath pill = RoundPath(FocusBtnRect, 11.5f))
        {
            Color pc = active ? Color.FromArgb(255, 132, 0) : (isLight ? Color.FromArgb(40, 255, 132, 0) : Color.FromArgb(48, 255, 150, 40));
            using (Brush pb = new SolidBrush(pc)) g.FillPath(pb, pill);
        }
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            string label = active ? "取消专注" : "25分钟专注";
            Brush tb = active ? brushMain : brushAccent;
            if (active) tb = new SolidBrush(isLight ? Color.White : Color.White);
            g.DrawString(label, fontSmall, tb, FocusBtnRect, sf);
            if (active) tb.Dispose();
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
            if (dibBitmap == IntPtr.Zero || dibBits == IntPtr.Zero)
            {
                ReleaseDib();
                return;
            }
            dibOldObj = SelectObject(dibMemDc, dibBitmap);
            dibW = w;
            dibH = h;
        }

        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        int rowBytes = w * 4;
        if (bd.Stride == rowBytes)
        {
            CopyMemory(dibBits, bd.Scan0, rowBytes * h);
        }
        else
        {
            for (int r = 0; r < h; r++)
                CopyMemory(IntPtr.Add(dibBits, r * rowBytes), IntPtr.Add(bd.Scan0, r * bd.Stride), rowBytes);
        }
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
        dibBits = IntPtr.Zero;
        dibW = dibH = 0;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveSettings();
        renderTimer.Stop(); bgTimer.Stop(); themeTimer.Stop(); fullTimer.Stop();
        lock (bgLock)
        {
            if (bgCache != null) { bgCache.Dispose(); bgCache = null; }
        }
        if (canvas != null) canvas.Dispose();
        if (dialFaceCache != null) dialFaceCache.Dispose();
        DisposeFlapFaces();
        ReleaseDib();
        DisposeThemeBrushes();
        fontInfo.Dispose(); fontSmall.Dispose(); fontTime.Dispose(); fontTime12.Dispose();
        fontSec.Dispose(); fontSec12.Dispose(); fontAmPm.Dispose(); fontHanzi.Dispose();
        fontFlap.Dispose(); fontOdo.Dispose(); fontHaloTime.Dispose();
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
