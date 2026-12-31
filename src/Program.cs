/*
 * Prism Pets — Zero-Injection Standalone Windows Desktop Pets
 * Copyright (C) 2026 Ming12727 (https://github.com/Ming12727)
 * SPDX-License-Identifier: GPL-3.0-only
 * Derived from RMvdesi/obsidian-prism (https://github.com/RMvdesi/obsidian-prism).
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
#if SELFTEST
using System.Drawing.Imaging;
#endif
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
#if SELFTEST
using System.Threading.Tasks;
#endif
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

[assembly: AssemblyTitle("Prism Pets")]
[assembly: AssemblyDescription("Zero-injection Windows 11 pixel desktop pets powered by DirectComposition and Edge WebView2.")]
[assembly: AssemblyCompany("Ming12727")]
[assembly: AssemblyProduct("Prism Pets")]
[assembly: AssemblyCopyright("Copyright (C) 2026 Ming12727 - GPL-3.0-only")]
[assembly: AssemblyVersion("1.1.2.0")]
[assembly: AssemblyFileVersion("1.1.2.0")]
[assembly: AssemblyInformationalVersion("1.1.2")]

namespace PrismPets
{
    public class AppConfig
    {
        public string mascot = "crab";
        public string camp = "gemini";
        public bool winter = false;
        public string habitat = "auto";
        public string theme = "dark";
        public bool autoDoze = true;
        public bool clickSound = true;
        public bool streaming = false;
        public bool topMost = true;
        public bool clickThroughLocked = false;
        public int bottomOffset = 0;
        public bool customPosition = false;
        public int windowX = 0;
        public int windowY = 0;
        public int windowWidth = 0; // 0 = full working-area width
        public int windowHeight = 340;
        public bool keyboardSync = false; // opt-in privacy-safe Raw Input typing sync
        public bool slashAutoRotate = true; // default idle slash theater rotation
        public bool windowPerch = false;
        public bool autoHideFullscreen = true;
        public bool batteryMood = true;
        public bool musicSync = false;
        public int breakReminderMinutes = 0; // 0, 25, 45, 60
        public string focusSign = "";
        public bool focusSignPinned = false;
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IntPtr ppDevices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig]
        int Activate(
            ref Guid iid,
            uint dwClsCtx,
            IntPtr pActivationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport]
    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioMeterInformation
    {
        [PreserveSig]
        int GetPeakValue(out float pfPeak);
    }

    [ComImport]
    [Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDCompositionDevice
    {
        [PreserveSig]
        int Commit();

        [PreserveSig]
        int WaitForCommitCompletion();

        [PreserveSig]
        int GetFrameStatistics(IntPtr statistics);

        [PreserveSig]
        int CreateTargetForHwnd(
            IntPtr hwnd,
            [MarshalAs(UnmanagedType.Bool)] bool topmost,
            out IDCompositionTarget target);

        [PreserveSig]
        int CreateVisual(out IDCompositionVisual visual);
    }

    [ComImport]
    [Guid("EACDD04C-117E-4E17-88F4-D1B12B0E3D89")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDCompositionTarget
    {
        [PreserveSig]
        int SetRoot(IDCompositionVisual visual);
    }

    [ComImport]
    [Guid("4D93059D-097B-4651-9A60-F0F25116E2F3")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDCompositionVisual
    {
    }

    internal class FluentMenuRenderer : ToolStripRenderer
    {
        public bool IsLight = false;

        private static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private Color BgColor { get { return IsLight ? Color.FromArgb(251, 251, 253) : Color.FromArgb(31, 32, 36); } }
        private Color HoverColor { get { return IsLight ? Color.FromArgb(238, 241, 246) : Color.FromArgb(46, 48, 55); } }
        private Color DangerHoverColor { get { return IsLight ? Color.FromArgb(252, 234, 237) : Color.FromArgb(58, 35, 39); } }
        private Color BorderColor { get { return IsLight ? Color.FromArgb(216, 221, 230) : Color.FromArgb(51, 54, 63); } }
        private Color SepColor { get { return IsLight ? Color.FromArgb(231, 235, 242) : Color.FromArgb(46, 49, 57); } }
        private Color TextColor { get { return IsLight ? Color.FromArgb(26, 29, 36) : Color.FromArgb(236, 238, 242); } }
        private Color DangerTextColor { get { return IsLight ? Color.FromArgb(196, 56, 50) : Color.FromArgb(240, 148, 142); } }
        private Color AccentColor { get { return IsLight ? Color.FromArgb(200, 100, 68) : Color.FromArgb(217, 119, 87); } }
        private Color ArrowColor { get { return IsLight ? Color.FromArgb(107, 114, 128) : Color.FromArgb(144, 150, 163); } }
        private Color DisabledColor { get { return IsLight ? Color.FromArgb(156, 163, 175) : Color.FromArgb(98, 104, 116); } }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(BgColor))
            {
                e.Graphics.FillRectangle(b, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (Convert.ToString(e.ToolStrip.Tag) == "dwm_round")
            {
                return;
            }
            Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen p = new Pen(BorderColor, 1f))
            {
                e.Graphics.DrawRectangle(p, r);
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            // Intentionally blank to remove the classic Win98 gutter divider.
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            Graphics g = e.Graphics;
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle pill = new Rectangle(5, 1, Math.Max(1, e.Item.Width - 10), Math.Max(1, e.Item.Height - 2));
            bool isDanger = (Convert.ToString(e.Item.Tag) == "danger");
            using (GraphicsPath path = CreateRoundedRect(pill, 6))
            using (SolidBrush b = new SolidBrush(isDanger ? DangerHoverColor : HoverColor))
            {
                g.FillPath(b, path);
            }
            g.SmoothingMode = prev;
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            float cx = r.X + r.Width * 0.5f + 2f;
            float cy = e.Item.Height * 0.5f;
            using (Pen p = new Pen(AccentColor, 1.75f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                PointF[] pts = new PointF[]
                {
                    new PointF(cx - 4.2f, cy + 0.1f),
                    new PointF(cx - 1.2f, cy + 3.2f),
                    new PointF(cx + 4.4f, cy - 3.2f)
                };
                g.DrawLines(p, pts);
            }
            g.SmoothingMode = prev;
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            int x1 = 12;
            int x2 = Math.Max(x1, e.Item.Width - 12);
            using (Pen p = new Pen(SepColor, 1f))
            {
                e.Graphics.DrawLine(p, x1, y, x2, y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ArrowRectangle;
            float cx = r.X + r.Width * 0.5f;
            float cy = e.Item.Height * 0.5f;
            using (Pen p = new Pen(e.Item.Enabled ? ArrowColor : DisabledColor, 1.45f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                PointF[] pts = new PointF[]
                {
                    new PointF(cx - 2.0f, cy - 3.6f),
                    new PointF(cx + 1.8f, cy),
                    new PointF(cx - 2.0f, cy + 3.6f)
                };
                g.DrawLines(p, pts);
            }
            g.SmoothingMode = prev;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Color textColor;
            if (!e.Item.Enabled)
            {
                textColor = DisabledColor;
            }
            else if (Convert.ToString(e.Item.Tag) == "danger" && e.Item.Selected)
            {
                textColor = DangerTextColor;
            }
            else
            {
                textColor = TextColor;
            }
            Rectangle textRect = new Rectangle(
                e.TextRectangle.X,
                0,
                Math.Max(1, e.TextRectangle.Width),
                Math.Max(1, e.Item.Height)
            );
            TextFormatFlags flags =
                TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.Left |
                TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, textRect, textColor, flags);
        }
    }

    public class PetOverlayForm : Form
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
        private const uint LWA_ALPHA = 0x00000002;

        private const int WM_ERASEBKGND = 0x0014;
        private const int WM_SETCURSOR = 0x0020;
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_INPUT = 0x00FF;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int SC_MINIMIZE = 0xF020;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MBUTTONUP = 0x0208;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_CAPTURECHANGED = 0x0215;
        private const int WM_POWERBROADCAST = 0x0218;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const int WM_MOUSELEAVE = 0x02A3;
        private const int WM_HOTKEY = 0x0312;

        private const int HOTKEY_BOSS_ID = 0x5001;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_P = 0x50;

        private const int SW_HIDE = 0;
        private const int SW_SHOWNOACTIVATE = 4;
        private const int GWL_STYLE = -16;
        private const int WS_CAPTION = 0x00C00000;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint GW_HWNDPREV = 3;
        private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
        private const int QUNS_PRESENTATION_MODE = 4;
        private const uint CLSCTX_ALL = 23;

        private const int PBT_APMSUSPEND = 0x0004;
        private const int PBT_APMRESUMESUSPEND = 0x0007;
        private const int PBT_APMRESUMEAUTOMATIC = 0x0012;
        private const uint AFK_DOZE_MS = 15 * 60 * 1000;

        private const uint RID_INPUT = 0x10000003;
        private const uint RIM_TYPEKEYBOARD = 1;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const ushort RI_KEY_BREAK = 0x0001;
        private const int VK_BACK = 0x08;
        private const int VK_RETURN = 0x0D;
        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;
        private const int VK_SPACE = 0x20;
        private const int VK_1 = 0x31;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;
        private const int VK_OEM_2 = 0xBF;

        private const int HTTRANSPARENT = -1;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        private const int MK_LBUTTON = 0x0001;
        private const int MK_RBUTTON = 0x0002;
        private const int MK_SHIFT = 0x0004;
        private const int MK_CONTROL = 0x0008;
        private const int MK_MBUTTON = 0x0010;
        private const int MK_XBUTTON1 = 0x0020;
        private const int MK_XBUTTON2 = 0x0040;

        private const uint TME_LEAVE = 0x00000002;
        private const int RGN_OR = 2;
#if SELFTEST
        private const uint GA_ROOT = 2;
#endif

        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWCP_ROUND = 2;

        private const int STRIP_HEIGHT = 340;
        private const string RUN_KEY_PATH = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RUN_VALUE_NAME = "PrismPetsStandalone";

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TRACKMOUSEEVENT
        {
            public int cbSize;
            public uint dwFlags;
            public IntPtr hwndTrack;
            public uint dwHoverTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWKEYBOARD
        {
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("dcomp.dll")]
        private static extern int DCompositionCreateDevice(
            IntPtr dxgiDevice,
            ref Guid iid,
            out IDCompositionDevice dcompositionDevice);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int dwAttribute,
            ref int pvAttribute,
            int cbAttribute);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int x1, int y1, int x2, int y2);

        [DllImport("gdi32.dll")]
        private static extern int CombineRgn(IntPtr hrgnDest, IntPtr hrgnSrc1, IntPtr hrgnSrc2, int fnCombineMode);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCapture(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCursor(IntPtr hCursor);

        [DllImport("user32.dll")]
        private static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT lpEventTrack);

#if SELFTEST
        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT pt);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);
#endif

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(
            RAWINPUTDEVICE[] pRawInputDevices,
            uint uiNumDevices,
            uint cbSize);

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(
            IntPtr hRawInput,
            uint uiCommand,
            IntPtr pData,
            ref uint pcbSize,
            uint cbSizeHeader);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int pquns);

        private static bool TryGetLastInputTick(out uint tick)
        {
            tick = 0;
            try
            {
                LASTINPUTINFO lii = new LASTINPUTINFO();
                lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
                if (!GetLastInputInfo(ref lii)) return false;
                tick = lii.dwTime;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private readonly string baseDir;
        private readonly string webDir;
        private readonly string dataDir;
        private readonly string configPath;
        private readonly string bondPath;
        private readonly string iconPath;
        private readonly bool selfTestMode;
        private readonly JavaScriptSerializer json;

        private AppConfig cfg;
        private IDCompositionDevice dcompDevice;
        private IDCompositionTarget dcompTarget;
        private IDCompositionVisual rootVisual;
        private CoreWebView2CompositionController compositionController;
        private CoreWebView2 coreWebView;
        private uint wv2BrowserPid = 0;
        private IntPtr wv2ShadowHwnd = IntPtr.Zero;

        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private ContextMenuStrip quickMenu;
        private bool quickMenuOpen = false;
        private FluentMenuRenderer menuRenderer;
        private Font menuFont;
#if SELFTEST
        private System.Windows.Forms.Timer selfTestTimer;
#endif
        private System.Windows.Forms.Timer idleTimer;
        private System.Windows.Forms.Timer perchTimer;
        private System.Windows.Forms.Timer audioTimer;
        private System.Windows.Forms.Timer hitTestTimer;
        private int desktopGuardTickCount = 0;
        private bool afkDozing = false;
        private bool resumeDozing = false;
        private DateTime resumeGraceUntilUtc = DateTime.MinValue;
        private uint resumeBaselineInputTick = 0;
        private bool resumeBaselineCaptured = false;

        private bool bossHotKeyRegistered = false;
        private bool bossHidden = false;
        private bool fullscreenHidden = false;
        private bool effectiveHidden = false;
        private bool isPerchedOnWindow = false;

        private bool powerInitialized = false;
        private PowerLineStatus lastPowerLineStatus = PowerLineStatus.Unknown;
        private bool lowBatteryNotified = false;

        private int activeWorkSeconds = 0;
        private bool breakPromptActive = false;

        private IAudioMeterInformation audioMeter = null;
        private DateTime audioRetryAfterUtc = DateTime.MinValue;
        private float audioAvg = 0f;
        private int lastAudioBeatTick = 0;

        private readonly object rectLock = new object();
        private List<int[]> hitRects = new List<int[]>();
        private int jsViewportW = 1;
        private int jsViewportH = 1;
        private bool jsDragging = false;
        private bool jsAirborne = false;
        private bool modalOpen = false;
        private bool moveMode = false;
        private bool mouseCaptured = false;
        private bool trackingMouse = false;
        private bool isLockedModeApplied = false;
        private bool regionIsFull = true;
        private string lastRegionSig = "";
        private bool rawInputRegistered = false;
        private int lastTypeSignalTick = 0;
        private int lastPunctSignalTick = 0;

        private bool isReady = false;
#if SELFTEST
        private bool selfTestRunning = false;
        private bool selfTestDone = false;
        private DateTime firstHitboxesAt = DateTime.MinValue;
        private string[] readyActors = new string[0];
        private string webViewVersion = "";
        private DateTime selfTestStart;
#endif

        // Tray menu checkable items
        private Dictionary<string, ToolStripMenuItem> rosterItems = new Dictionary<string, ToolStripMenuItem>();
        private Dictionary<string, ToolStripMenuItem> habitatItems = new Dictionary<string, ToolStripMenuItem>();
        private Dictionary<int, ToolStripMenuItem> offsetItems = new Dictionary<int, ToolStripMenuItem>();
        private Dictionary<int, ToolStripMenuItem> widthItems = new Dictionary<int, ToolStripMenuItem>();
        private Dictionary<int, ToolStripMenuItem> breakItems = new Dictionary<int, ToolStripMenuItem>();
        private ToolStripMenuItem moveModeTopItem;
        private ToolStripMenuItem windowPerchItem;
        private ToolStripMenuItem keyboardSyncItem;
        private ToolStripMenuItem bossHideItem;
        private ToolStripMenuItem slashAutoRotateItem;
        private ToolStripMenuItem musicSyncItem;
        private ToolStripMenuItem autoHideFsItem;
        private ToolStripMenuItem batteryMoodItem;
        private ToolStripMenuItem winterItem;
        private ToolStripMenuItem streamingItem;
        private ToolStripMenuItem autoDozeItem;
        private ToolStripMenuItem clickSoundItem;
        private ToolStripMenuItem themeLightItem;
        private ToolStripMenuItem topMostItem;
        private ToolStripMenuItem lockPassItem;
        private ToolStripMenuItem autoStartItem;

        public PetOverlayForm(bool selfTest)
        {
            selfTestMode = selfTest;
            baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            webDir = Path.Combine(baseDir, "web");
            dataDir = Path.Combine(baseDir, "data");
            configPath = Path.Combine(dataDir, "config.json");
            bondPath = Path.Combine(dataDir, "bond.json");
            iconPath = Path.Combine(baseDir, "assets", "app.ico");
            json = new JavaScriptSerializer();
            json.MaxJsonLength = 4 * 1024 * 1024;

            if (!Directory.Exists(dataDir))
            {
                Directory.CreateDirectory(dataDir);
            }

            cfg = LoadConfig();

            Text = "Prism Pets";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = cfg.topMost;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);

            ApplyWindowBounds();

            if (!selfTestMode)
            {
                BuildTrayMenu();
            }

            Load += OnFormLoad;
            Resize += OnFormResize;
            FormClosing += OnFormClosing;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOREDIRECTIONBITMAP;
                return cp;
            }
        }

        private void EnsureLayeredAlpha()
        {
            if (!IsHandleCreated) return;
            try
            {
                SetLayeredWindowAttributes(Handle, 0, 255, LWA_ALPHA);
            }
            catch
            {
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            EnsureLayeredAlpha();
        }

        protected override bool ShowWithoutActivation
        {
            get { return !modalOpen && !moveMode; }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // No GDI redirection bitmap under WS_EX_NOREDIRECTIONBITMAP.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // Visual output is hosted entirely by DirectComposition.
        }

        private static short SignedLoWord(IntPtr p)
        {
            return (short)(p.ToInt64() & 0xFFFF);
        }

        private static short SignedHiWord(IntPtr p)
        {
            return (short)((p.ToInt64() >> 16) & 0xFFFF);
        }

        private static CoreWebView2MouseEventVirtualKeys GetVirtualKeys(IntPtr wParam)
        {
            int wp = (int)(wParam.ToInt64() & 0xFFFF);
            CoreWebView2MouseEventVirtualKeys vk = CoreWebView2MouseEventVirtualKeys.None;
            if ((wp & MK_LBUTTON) != 0) vk |= CoreWebView2MouseEventVirtualKeys.LeftButton;
            if ((wp & MK_RBUTTON) != 0) vk |= CoreWebView2MouseEventVirtualKeys.RightButton;
            if ((wp & MK_SHIFT) != 0) vk |= CoreWebView2MouseEventVirtualKeys.Shift;
            if ((wp & MK_CONTROL) != 0) vk |= CoreWebView2MouseEventVirtualKeys.Control;
            if ((wp & MK_MBUTTON) != 0) vk |= CoreWebView2MouseEventVirtualKeys.MiddleButton;
            if ((wp & MK_XBUTTON1) != 0) vk |= CoreWebView2MouseEventVirtualKeys.XButton1;
            if ((wp & MK_XBUTTON2) != 0) vk |= CoreWebView2MouseEventVirtualKeys.XButton2;
            return vk;
        }

        private bool IsClientPointInHitRects(Point pt)
        {
            int cw = ClientSize.Width;
            int ch = ClientSize.Height;
            if (cw <= 0 || ch <= 0) return false;
            lock (rectLock)
            {
                if (hitRects.Count == 0) return false;
                double sx = (double)cw / (double)Math.Max(1, jsViewportW);
                double sy = (double)ch / (double)Math.Max(1, jsViewportH);
                for (int i = 0; i < hitRects.Count; i++)
                {
                    int[] r = hitRects[i];
                    if (r == null || r.Length < 4) continue;
                    double l = r[0] * sx;
                    double t = r[1] * sy;
                    double ri = r[2] * sx;
                    double b = r[3] * sy;
                    if (pt.X >= l && pt.X <= ri && pt.Y >= t && pt.Y <= b)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void EnsureMouseLeaveTracking()
        {
            if (trackingMouse || !IsHandleCreated) return;
            TRACKMOUSEEVENT tme = new TRACKMOUSEEVENT();
            tme.cbSize = Marshal.SizeOf(typeof(TRACKMOUSEEVENT));
            tme.dwFlags = TME_LEAVE;
            tme.hwndTrack = Handle;
            tme.dwHoverTime = 0;
            if (TrackMouseEvent(ref tme))
            {
                trackingMouse = true;
            }
        }

        private void SendMouse(CoreWebView2MouseEventKind kind, IntPtr wParam, uint mouseData, Point pt)
        {
            if (compositionController == null) return;
            try
            {
                compositionController.SendMouseInput(kind, GetVirtualKeys(wParam), mouseData, pt);
            }
            catch
            {
            }
        }

        private bool SetKeyboardSyncRegistered(bool enable)
        {
            if (!IsHandleCreated) return false;
            if (enable == rawInputRegistered) return true;
            try
            {
                RAWINPUTDEVICE[] rid = new RAWINPUTDEVICE[1];
                rid[0].usUsagePage = 0x01; // Generic Desktop Controls
                rid[0].usUsage = 0x06;     // Keyboard
                rid[0].dwFlags = enable ? RIDEV_INPUTSINK : RIDEV_REMOVE;
                rid[0].hwndTarget = enable ? Handle : IntPtr.Zero;
                bool ok = RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
                if (ok)
                {
                    rawInputRegistered = enable;
                }
                return ok;
            }
            catch
            {
                return false;
            }
        }

        // Privacy-by-design Raw Input handler:
        // Never logs, stores, or transmits actual typed keys — only emits anonymous
        // "type" / "?" / "!" signals to animate the desktop pet.
        private void HandleRawInput(IntPtr hRawInput)
        {
            if (!cfg.keyboardSync || !isReady || coreWebView == null) return;
            uint headerSize = (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER));
            uint minSize = headerSize + (uint)Marshal.SizeOf(typeof(RAWKEYBOARD));
            uint size = 0;
            if (GetRawInputData(hRawInput, RID_INPUT, IntPtr.Zero, ref size, headerSize) != 0)
            {
                return;
            }
            if (size < minSize || size > 1024)
            {
                return;
            }

            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                uint read = GetRawInputData(hRawInput, RID_INPUT, buf, ref size, headerSize);
                if (read < minSize) return;

                RAWINPUTHEADER hdr = (RAWINPUTHEADER)Marshal.PtrToStructure(buf, typeof(RAWINPUTHEADER));
                if (hdr.dwType != RIM_TYPEKEYBOARD) return;

                IntPtr kbPtr = IntPtr.Add(buf, (int)headerSize);
                RAWKEYBOARD kb = (RAWKEYBOARD)Marshal.PtrToStructure(kbPtr, typeof(RAWKEYBOARD));

                // Ignore key-up and sentinel fake-shift events
                if ((kb.Flags & RI_KEY_BREAK) != 0 || kb.VKey == 0xFF) return;

                // Ignore Ctrl / Alt / Win shortcuts
                if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0 ||
                    (GetAsyncKeyState(VK_MENU) & 0x8000) != 0 ||
                    (GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 ||
                    (GetAsyncKeyState(VK_RWIN) & 0x8000) != 0)
                {
                    return;
                }

                bool shiftDown = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
                int nowTick = Environment.TickCount;
                string signal = null;

                if (shiftDown && kb.VKey == VK_OEM_2)
                {
                    if (unchecked(nowTick - lastPunctSignalTick) >= 250)
                    {
                        lastPunctSignalTick = nowTick;
                        signal = "?";
                    }
                }
                else if (shiftDown && kb.VKey == VK_1)
                {
                    if (unchecked(nowTick - lastPunctSignalTick) >= 250)
                    {
                        lastPunctSignalTick = nowTick;
                        signal = "!";
                    }
                }
                else if (IsTypingVirtualKey(kb.VKey))
                {
                    if (unchecked(nowTick - lastTypeSignalTick) >= 140)
                    {
                        lastTypeSignalTick = nowTick;
                        signal = "type";
                    }
                }

                if (signal != null)
                {
                    Dictionary<string, object> msg = new Dictionary<string, object>();
                    msg["type"] = "userType";
                    msg["signal"] = signal;
                    PostToWeb(msg);
                }
            }
            catch
            {
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private static bool IsTypingVirtualKey(ushort vk)
        {
            if (vk >= 0x30 && vk <= 0x39) return true; // 0-9
            if (vk >= 0x41 && vk <= 0x5A) return true; // A-Z
            if (vk >= 0x60 && vk <= 0x69) return true; // Numpad 0-9
            if (vk == VK_SPACE || vk == VK_RETURN || vk == VK_BACK) return true;
            if (vk >= 0xBA && vk <= 0xC0) return true; // ; = , - . / `
            if (vk >= 0xDB && vk <= 0xDF) return true; // [ \ ] '
            return false;
        }

        private int HitTestMoveModeBorder(Point pt)
        {
            const int EDGE = 10;
            const int CORNER = 16;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            bool leftCorner = pt.X <= CORNER;
            bool rightCorner = pt.X >= w - CORNER;
            bool topCorner = pt.Y <= CORNER;
            bool bottomCorner = pt.Y >= h - CORNER;

            if (topCorner && leftCorner) return HTTOPLEFT;
            if (topCorner && rightCorner) return HTTOPRIGHT;
            if (bottomCorner && leftCorner) return HTBOTTOMLEFT;
            if (bottomCorner && rightCorner) return HTBOTTOMRIGHT;
            if (pt.X <= EDGE) return HTLEFT;
            if (pt.X >= w - EDGE) return HTRIGHT;
            if (pt.Y <= EDGE) return HTTOP;
            if (pt.Y >= h - EDGE) return HTBOTTOM;
            return HTCLIENT;
        }

        protected override void WndProc(ref Message m)
        {
            if (Program.WM_PRISMPETS_WAKE != 0 && m.Msg == Program.WM_PRISMPETS_WAKE)
            {
                if (!selfTestMode)
                {
                    if (bossHidden) SetBossHidden(false);
                    SendDemo("wake");
                    if (trayIcon != null)
                    {
                        try { trayIcon.ShowBalloonTip(1800, "Prism Pets", "桌宠已在运行（Ctrl+Alt+P 可一键显隐）", ToolTipIcon.Info); } catch { }
                    }
                }
                m.Result = IntPtr.Zero;
                return;
            }

            switch (m.Msg)
            {
                case WM_HOTKEY:
                    if (!selfTestMode && m.WParam.ToInt32() == HOTKEY_BOSS_ID)
                    {
                        SetBossHidden(!bossHidden);
                        m.Result = IntPtr.Zero;
                        return;
                    }
                    break;

                case WM_INPUT:
                    HandleRawInput(m.LParam);
                    break;

                case WM_GETMINMAXINFO:
                    {
                        MINMAXINFO mmi = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
                        mmi.ptMinTrackSize.X = 300;
                        mmi.ptMinTrackSize.Y = 160;
                        Marshal.StructureToPtr(mmi, m.LParam, true);
                        m.Result = IntPtr.Zero;
                        return;
                    }

                case WM_EXITSIZEMOVE:
                    if (moveMode && !modalOpen)
                    {
                        cfg.customPosition = true;
                        cfg.windowX = Left;
                        cfg.windowY = Top;
                        cfg.windowWidth = Width;
                        cfg.windowHeight = Height;
                        SaveConfig();
                        SyncMenuChecks();
                        SendBoundsUpdated();
                    }
                    break;

                case WM_POWERBROADCAST:
                    if (!selfTestMode && cfg != null && cfg.autoDoze)
                    {
                        int pwrEvt = m.WParam.ToInt32();
                        if (pwrEvt == PBT_APMSUSPEND)
                        {
                            resumeDozing = true;
                            resumeBaselineCaptured = false;
                            afkDozing = false;
                            SendSystemDoze(true, "resume");
                        }
                        else if (pwrEvt == PBT_APMRESUMEAUTOMATIC || pwrEvt == PBT_APMRESUMESUSPEND)
                        {
                            resumeDozing = true;
                            resumeBaselineCaptured = false;
                            afkDozing = false;
                            resumeGraceUntilUtc = DateTime.UtcNow.AddSeconds(2.5);
                            SendSystemDoze(true, "resume");
                        }
                    }
                    break;

                case WM_SYSCOMMAND:
                    if ((m.WParam.ToInt32() & 0xFFF0) == SC_MINIMIZE)
                    {
                        m.Result = IntPtr.Zero;
                        return;
                    }
                    break;

                case WM_ERASEBKGND:
                    m.Result = (IntPtr)1;
                    return;

                case WM_NCHITTEST:
                    if (cfg != null && cfg.clickThroughLocked && !modalOpen && !moveMode)
                    {
                        m.Result = (IntPtr)HTTRANSPARENT;
                        return;
                    }
                    if (modalOpen)
                    {
                        m.Result = (IntPtr)HTCLIENT;
                        return;
                    }
                    if (moveMode)
                    {
                        Point mp = PointToClient(new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                        m.Result = (IntPtr)HitTestMoveModeBorder(mp);
                        return;
                    }
                    if (mouseCaptured || jsDragging)
                    {
                        m.Result = (IntPtr)HTCLIENT;
                        return;
                    }
                    Point screenPt = new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam));
                    Point clientPt = PointToClient(screenPt);
                    m.Result = (IntPtr)(IsClientPointInHitRects(clientPt) ? HTCLIENT : HTTRANSPARENT);
                    return;

                case WM_SETCURSOR:
                    if (SignedLoWord(m.LParam) == HTCLIENT && compositionController != null)
                    {
                        try
                        {
                            IntPtr cur = compositionController.Cursor;
                            if (cur != IntPtr.Zero)
                            {
                                SetCursor(cur);
                                m.Result = (IntPtr)1;
                                return;
                            }
                        }
                        catch
                        {
                        }
                    }
                    break;

                case WM_MOUSEMOVE:
                    EnsureMouseLeaveTracking();
                    SendMouse(CoreWebView2MouseEventKind.Move, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    m.Result = IntPtr.Zero;
                    return;

                case WM_MOUSELEAVE:
                    trackingMouse = false;
                    SendMouse(CoreWebView2MouseEventKind.Leave, IntPtr.Zero, 0, Point.Empty);
                    m.Result = IntPtr.Zero;
                    return;

                case WM_LBUTTONDOWN:
                    SetCapture(Handle);
                    mouseCaptured = true;
                    if (compositionController != null && (modalOpen || moveMode))
                    {
                        try { compositionController.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { }
                    }
                    SendMouse(CoreWebView2MouseEventKind.LeftButtonDown, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    m.Result = IntPtr.Zero;
                    return;

                case WM_LBUTTONUP:
                    SendMouse(CoreWebView2MouseEventKind.LeftButtonUp, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    if (mouseCaptured)
                    {
                        mouseCaptured = false;
                        ReleaseCapture();
                    }
                    m.Result = IntPtr.Zero;
                    return;

                case WM_LBUTTONDBLCLK:
                    SendMouse(CoreWebView2MouseEventKind.LeftButtonDoubleClick, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    m.Result = IntPtr.Zero;
                    return;

                case WM_RBUTTONDOWN:
                    SendMouse(CoreWebView2MouseEventKind.RightButtonDown, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    m.Result = IntPtr.Zero;
                    return;

                case WM_RBUTTONUP:
                    SendMouse(CoreWebView2MouseEventKind.RightButtonUp, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    m.Result = IntPtr.Zero;
                    return;

                case WM_MBUTTONDOWN:
                    SendMouse(CoreWebView2MouseEventKind.MiddleButtonDown, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    m.Result = IntPtr.Zero;
                    return;

                case WM_MBUTTONUP:
                    SendMouse(CoreWebView2MouseEventKind.MiddleButtonUp, m.WParam, 0, new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam)));
                    m.Result = IntPtr.Zero;
                    return;

                case WM_MOUSEWHEEL:
                    {
                        Point wScreen = new Point(SignedLoWord(m.LParam), SignedHiWord(m.LParam));
                        Point wClient = PointToClient(wScreen);
                        uint delta = unchecked((uint)SignedHiWord(m.WParam));
                        SendMouse(CoreWebView2MouseEventKind.Wheel, m.WParam, delta, wClient);
                        m.Result = IntPtr.Zero;
                        return;
                    }

                case WM_CAPTURECHANGED:
                    mouseCaptured = false;
                    break;
            }

            base.WndProc(ref m);
        }

        private void OnFormResize(object sender, EventArgs e)
        {
            if (compositionController != null)
            {
                try
                {
                    compositionController.Bounds = new Rectangle(0, 0, Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
                    if (dcompDevice != null) dcompDevice.Commit();
                }
                catch
                {
                }
            }
            if (IsHandleCreated)
            {
                ApplyWindowRegion(true);
                EnsureWebView2ShadowClickThrough(false);
                if (moveMode && !modalOpen)
                {
                    SendBoundsUpdated();
                }
            }
        }

        private void ApplyWindowBounds()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (modalOpen)
            {
                Screen cur = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2));
                Bounds = (cur != null) ? cur.WorkingArea : wa;
                return;
            }

            int h = (cfg.windowHeight >= 160)
                ? Math.Min(cfg.windowHeight, SystemInformation.VirtualScreen.Height)
                : Math.Min(STRIP_HEIGHT, wa.Height);
            int w;
            if (cfg.windowWidth >= 300)
            {
                w = Math.Min(cfg.windowWidth, SystemInformation.VirtualScreen.Width);
            }
            else
            {
                w = wa.Width;
            }

            if (cfg.customPosition)
            {
                Rectangle vs = SystemInformation.VirtualScreen;
                int x = cfg.windowX;
                int y = cfg.windowY;
                if (x + w < vs.Left + 120) x = vs.Left + 120 - w;
                if (x > vs.Right - 120) x = vs.Right - 120;
                if (y < vs.Top - h + 80) y = vs.Top;
                if (y > vs.Bottom - 80) y = vs.Bottom - 80;
                Bounds = new Rectangle(x, y, w, h);
            }
            else
            {
                int left = wa.Left + (wa.Width - w) / 2;
                int top = wa.Bottom - h - cfg.bottomOffset;
                if (top < wa.Top) top = wa.Top;
                Bounds = new Rectangle(left, top, w, h);
            }
        }

        private void SetExTransparent(bool enable)
        {
            if (!IsHandleCreated) return;
            int ex = GetWindowLong(Handle, GWL_EXSTYLE);
            int next = enable ? (ex | WS_EX_TRANSPARENT) : (ex & ~WS_EX_TRANSPARENT);
            if (next != ex)
            {
                SetWindowLong(Handle, GWL_EXSTYLE, next);
            }
        }

        private void PatchWebView2WindowExStyle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            int next = ex | WS_EX_LAYERED | WS_EX_TRANSPARENT;
            if (next != ex)
            {
                SetWindowLong(hwnd, GWL_EXSTYLE, next);
            }
        }

        private void EnsureWebView2ShadowClickThrough(bool forceRescan)
        {
            if (coreWebView == null) return;
            try
            {
                if (wv2BrowserPid == 0)
                {
                    wv2BrowserPid = coreWebView.BrowserProcessId;
                }
                if (wv2BrowserPid == 0) return;

                if (!forceRescan && wv2ShadowHwnd != IntPtr.Zero && IsWindow(wv2ShadowHwnd))
                {
                    PatchWebView2WindowExStyle(wv2ShadowHwnd);
                    return;
                }

                IntPtr found = IntPtr.Zero;
                uint targetPid = wv2BrowserPid;
                EnumWindows(delegate(IntPtr h, IntPtr lParam)
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (pid == targetPid)
                    {
                        string cls = GetWindowClassName(h);
                        if (cls.StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal))
                        {
                            PatchWebView2WindowExStyle(h);
                            if (cls == "Chrome_WidgetWin_1" || found == IntPtr.Zero)
                            {
                                found = h;
                            }
                        }
                    }
                    return true;
                }, IntPtr.Zero);

                if (found != IntPtr.Zero)
                {
                    wv2ShadowHwnd = found;
                }
            }
            catch
            {
            }
        }

        private void UpdateClickThroughForPoint(Point clientPt)
        {
            if (!IsHandleCreated) return;
            bool wantInput;
            if (effectiveHidden)
            {
                wantInput = false;
            }
            else if (cfg != null && cfg.clickThroughLocked && !modalOpen && !moveMode)
            {
                wantInput = false;
            }
            else if (modalOpen || moveMode || mouseCaptured || jsDragging)
            {
                wantInput = true;
            }
            else
            {
                wantInput = IsClientPointInHitRects(clientPt);
            }
            SetExTransparent(!wantInput);
        }

        private void UpdateClickThroughFromCursor()
        {
            if (!IsHandleCreated || selfTestMode) return;
            UpdateClickThroughForPoint(PointToClient(Cursor.Position));
        }

        private void OnHitTestTimerTick(object sender, EventArgs e)
        {
            UpdateClickThroughFromCursor();
            desktopGuardTickCount++;
            if (desktopGuardTickCount >= 18)
            {
                desktopGuardTickCount = 0;
                EnsureVisibleAboveDesktop();
                EnsureWebView2ShadowClickThrough(wv2ShadowHwnd == IntPtr.Zero);
            }
        }

        private void ApplyWindowRegion(bool force)
        {
            if (!IsHandleCreated) return;

            bool lockActive = (cfg != null && cfg.clickThroughLocked && !modalOpen && !moveMode);
            isLockedModeApplied = lockActive;

            if (!regionIsFull || force)
            {
                SetWindowRgn(Handle, IntPtr.Zero, true);
                regionIsFull = true;
                lastRegionSig = lockActive ? "FULL_LOCKED" : "FULL";
                EnsureWebView2ShadowClickThrough(wv2ShadowHwnd == IntPtr.Zero);
            }

            UpdateClickThroughFromCursor();
        }

        private void InitDirectComposition()
        {
            Guid iidDevice = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3");
            int hr = DCompositionCreateDevice(IntPtr.Zero, ref iidDevice, out dcompDevice);
            if (hr != 0 || dcompDevice == null)
            {
                throw new COMException("DCompositionCreateDevice failed", hr);
            }
            hr = dcompDevice.CreateTargetForHwnd(Handle, true, out dcompTarget);
            if (hr != 0 || dcompTarget == null)
            {
                throw new COMException("CreateTargetForHwnd failed", hr);
            }
            hr = dcompDevice.CreateVisual(out rootVisual);
            if (hr != 0 || rootVisual == null)
            {
                throw new COMException("CreateVisual failed", hr);
            }
            hr = dcompTarget.SetRoot(rootVisual);
            if (hr != 0)
            {
                throw new COMException("SetRoot failed", hr);
            }
            hr = dcompDevice.Commit();
            if (hr != 0)
            {
                throw new COMException("Commit failed", hr);
            }
        }

        private async void OnFormLoad(object sender, EventArgs e)
        {
#if SELFTEST
            if (selfTestMode)
            {
                selfTestStart = DateTime.UtcNow;
                selfTestTimer = new System.Windows.Forms.Timer();
                selfTestTimer.Interval = 200;
                selfTestTimer.Tick += OnSelfTestTick;
                selfTestTimer.Start();
            }
#endif

            try
            {
                EnsureLayeredAlpha();
                InitDirectComposition();

                string profileDir = Path.Combine(dataDir, "webview2-profile");
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, profileDir);
#if SELFTEST
                webViewVersion = env.BrowserVersionString;
#endif

                compositionController = await env.CreateCoreWebView2CompositionControllerAsync(Handle);
                compositionController.DefaultBackgroundColor = Color.Transparent;
                compositionController.RootVisualTarget = rootVisual;
                compositionController.Bounds = new Rectangle(0, 0, Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
                compositionController.IsVisible = !selfTestMode;
                compositionController.CursorChanged += OnCompositionCursorChanged;
                dcompDevice.Commit();

                coreWebView = compositionController.CoreWebView2;
                EnsureWebView2ShadowClickThrough(true);
                CoreWebView2Settings settings = coreWebView.Settings;
                settings.AreDefaultContextMenusEnabled = false;
                settings.IsStatusBarEnabled = false;
                settings.IsZoomControlEnabled = false;
                settings.AreDevToolsEnabled = false;
                settings.AreBrowserAcceleratorKeysEnabled = false;

                coreWebView.SetVirtualHostNameToFolderMapping(
                    "prismpets.local",
                    webDir,
                    CoreWebView2HostResourceAccessKind.Allow
                );

                coreWebView.WebMessageReceived += OnWebMessageReceived;
                coreWebView.NavigationCompleted += OnNavigationCompleted;
                coreWebView.Navigate("https://prismpets.local/index.html");

                if (!selfTestMode && cfg.keyboardSync)
                {
                    SetKeyboardSyncRegistered(true);
                }
                if (!selfTestMode)
                {
                    bossHotKeyRegistered = RegisterHotKey(Handle, HOTKEY_BOSS_ID, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_P);

                    idleTimer = new System.Windows.Forms.Timer();
                    idleTimer.Interval = 1000;
                    idleTimer.Tick += OnIdleTimerTick;
                    idleTimer.Start();

                    perchTimer = new System.Windows.Forms.Timer();
                    perchTimer.Interval = 120;
                    perchTimer.Tick += OnPerchTimerTick;
                    SyncPerchTimerState();

                    audioTimer = new System.Windows.Forms.Timer();
                    audioTimer.Interval = 110;
                    audioTimer.Tick += OnAudioTimerTick;
                    SyncAudioTimerState();

                    hitTestTimer = new System.Windows.Forms.Timer();
                    hitTestTimer.Interval = 16;
                    hitTestTimer.Tick += OnHitTestTimerTick;
                    hitTestTimer.Start();
                    UpdateClickThroughFromCursor();
                }
            }
            catch (Exception ex)
            {
#if SELFTEST
                if (selfTestMode)
                {
                    WriteSelfTestResult(false, false, false, false, false, false, false, false, false, "", "", ex.Message);
                    Application.Exit();
                    return;
                }
#endif
                MessageBox.Show(
                    "DirectComposition / WebView2 初始化失败：\n" + ex.Message,
                    "Prism Pets",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                Application.Exit();
            }
        }

        private void OnCompositionCursorChanged(object sender, object e)
        {
            if (compositionController == null) return;
            try
            {
                IntPtr cur = compositionController.Cursor;
                if (cur != IntPtr.Zero) SetCursor(cur);
            }
            catch
            {
            }
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (e.IsSuccess)
            {
                EnsureWebView2ShadowClickThrough(true);
                SendConfigToWeb();
            }
#if SELFTEST
            else if (selfTestMode)
            {
                WriteSelfTestResult(false, false, false, false, false, false, false, false, false, "", "", "Navigation failed: " + e.WebErrorStatus.ToString());
                Application.Exit();
            }
#endif
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.WebMessageAsJson;
                Dictionary<string, object> msg = json.Deserialize<Dictionary<string, object>>(raw);
                if (msg == null) return;

                string type = GetString(msg, "type", "");
                if (type == "hitboxes")
                {
                    HandleHitboxes(msg);
                }
                else if (type == "ready")
                {
                    isReady = true;
#if SELFTEST
                    object actorsObj;
                    if (msg.TryGetValue("actors", out actorsObj) && actorsObj is object[])
                    {
                        object[] arr = (object[])actorsObj;
                        string[] names = new string[arr.Length];
                        for (int i = 0; i < arr.Length; i++) names[i] = Convert.ToString(arr[i]);
                        readyActors = names;
                    }
                    else if (actorsObj is System.Collections.ArrayList)
                    {
                        System.Collections.ArrayList list = (System.Collections.ArrayList)actorsObj;
                        string[] names = new string[list.Count];
                        for (int i = 0; i < list.Count; i++) names[i] = Convert.ToString(list[i]);
                        readyActors = names;
                    }
#endif
                    SendConfigToWeb();
                    ApplyWindowRegion(true);
                }
                else if (type == "modal")
                {
                    SetModalOpen(GetBool(msg, "open", false));
                }
                else if (type == "setMoveMode")
                {
                    SetMoveMode(GetBool(msg, "enabled", false));
                }
                else if (type == "startWindowDrag")
                {
                    BeginInvoke((MethodInvoker)delegate { DoNativeWindowDrag(); });
                }
                else if (type == "setWindowWidth")
                {
                    int w = GetInt(msg, "width", 0);
                    SetStageWidth(w);
                }
                else if (type == "snapPosition")
                {
                    string preset = GetString(msg, "preset", "reset");
                    SnapWindowPosition(preset);
                }
                else if (type == "configPatch")
                {
                    object patchObj;
                    if (msg.TryGetValue("patch", out patchObj) && patchObj is Dictionary<string, object>)
                    {
                        ApplyConfigPatch((Dictionary<string, object>)patchObj);
                    }
                }
                else if (type == "bridge")
                {
                    HandleBridgeCall(msg);
                }
                else if (type == "breakAck")
                {
                    breakPromptActive = false;
                    activeWorkSeconds = 0;
                }
                else if (type == "editFocusSign")
                {
                    BeginInvoke((MethodInvoker)delegate { ShowFocusSignDialog(); });
                }
                else if (type == "openQuickMenu")
                {
                    bool hasTower = GetBool(msg, "hasTower", false);
                    BeginInvoke((MethodInvoker)delegate { ShowQuickContextMenu(hasTower); });
                }
#if SELFTEST
                else if (type == "error")
                {
                    if (selfTestMode)
                    {
                        WriteSelfTestResult(false, false, false, false, false, false, false, false, false, "", "", GetString(msg, "message", "Web error"));
                        Application.Exit();
                    }
                }
#endif
            }
            catch
            {
            }
        }

        private void HandleHitboxes(Dictionary<string, object> msg)
        {
            int vw = GetInt(msg, "vw", 1);
            int vh = GetInt(msg, "vh", 1);
            bool dragging = GetBool(msg, "dragging", false);
            bool airborne = GetBool(msg, "airborne", false);
            bool mOpen = GetBool(msg, "modalOpen", false);

            List<int[]> parsed = new List<int[]>();
            object rectsObj;
            if (msg.TryGetValue("rects", out rectsObj))
            {
                System.Collections.IEnumerable seq = rectsObj as System.Collections.IEnumerable;
                if (seq != null && !(rectsObj is string))
                {
                    foreach (object item in seq)
                    {
                        System.Collections.IList coords = item as System.Collections.IList;
                        if (coords != null && coords.Count >= 4)
                        {
                            parsed.Add(new int[] {
                                Convert.ToInt32(coords[0]),
                                Convert.ToInt32(coords[1]),
                                Convert.ToInt32(coords[2]),
                                Convert.ToInt32(coords[3])
                            });
                        }
                    }
                }
            }

            lock (rectLock)
            {
                jsViewportW = Math.Max(1, vw);
                jsViewportH = Math.Max(1, vh);
                hitRects = parsed;
            }
#if SELFTEST
            if (parsed.Count > 0 && firstHitboxesAt == DateTime.MinValue)
            {
                firstHitboxesAt = DateTime.UtcNow;
            }
#endif
            jsDragging = dragging;
            jsAirborne = airborne;
            if (mOpen != modalOpen)
            {
                SetModalOpen(mOpen);
            }
            else
            {
                ApplyWindowRegion(false);
            }
        }

        private void SetModalOpen(bool open)
        {
            if (modalOpen == open) return;
            modalOpen = open;
            ApplyWindowBounds();
            ApplyWindowRegion(true);
            if (modalOpen)
            {
                Activate();
                if (compositionController != null)
                {
                    try { compositionController.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { }
                }
            }
        }

        private void SetMoveMode(bool on)
        {
            moveMode = on;
            if (on && cfg.windowPerch)
            {
                cfg.windowPerch = false;
                isPerchedOnWindow = false;
                SyncPerchTimerState();
                SaveConfig();
            }
            if (on && cfg.clickThroughLocked)
            {
                cfg.clickThroughLocked = false;
                SaveConfig();
            }
            UpdateEffectiveHidden();
            ApplyWindowRegion(true);
            SyncMenuChecks();

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["type"] = "moveMode";
            payload["enabled"] = on;
            payload["x"] = Left;
            payload["y"] = Top;
            payload["width"] = Width;
            payload["height"] = Height;
            payload["fullWidth"] = (cfg.windowWidth == 0);
            PostToWeb(payload);

            if (on)
            {
                Activate();
                if (compositionController != null)
                {
                    try { compositionController.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { }
                }
            }
        }

        private void DoNativeWindowDrag()
        {
            if (!IsHandleCreated) return;
            mouseCaptured = false;
            ApplyWindowRegion(true);
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
            cfg.customPosition = true;
            cfg.windowX = Left;
            cfg.windowY = Top;
            SaveConfig();
            SyncMenuChecks();
            SendBoundsUpdated();
        }

        private void SetStageWidth(int targetWidth)
        {
            int newW = 0;
            if (targetWidth >= 320)
            {
                newW = Math.Min(targetWidth, SystemInformation.VirtualScreen.Width);
            }

            if (cfg.customPosition)
            {
                int oldCenterX = Left + Width / 2;
                int actualNewW = (newW >= 320) ? newW : Screen.PrimaryScreen.WorkingArea.Width;
                cfg.windowX = oldCenterX - actualNewW / 2;
                cfg.windowY = Top;
            }
            cfg.windowWidth = newW;
            SaveConfig();
            ApplyWindowBounds();
            ApplyWindowRegion(true);
            SyncMenuChecks();
            SendBoundsUpdated();
        }

        private void SnapWindowPosition(string preset)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (preset == "taskbar")
            {
                cfg.customPosition = false;
                cfg.bottomOffset = 0;
            }
            else if (preset == "offset60")
            {
                cfg.customPosition = false;
                cfg.bottomOffset = 60;
            }
            else if (preset == "offset150")
            {
                cfg.customPosition = false;
                cfg.bottomOffset = 150;
            }
            else if (preset == "center")
            {
                int w = (cfg.windowWidth >= 300) ? Math.Min(cfg.windowWidth, wa.Width) : wa.Width;
                int h = (cfg.windowHeight >= 160) ? Math.Min(cfg.windowHeight, wa.Height) : Math.Min(STRIP_HEIGHT, wa.Height);
                cfg.customPosition = true;
                cfg.windowX = wa.Left + (wa.Width - w) / 2;
                cfg.windowY = wa.Top + (wa.Height - h) / 2;
            }
            else
            {
                cfg.customPosition = false;
                cfg.bottomOffset = 0;
                cfg.windowWidth = 0;
                cfg.windowHeight = STRIP_HEIGHT;
            }

            SaveConfig();
            ApplyWindowBounds();
            ApplyWindowRegion(true);
            SyncMenuChecks();
            SendBoundsUpdated();
        }

        private void SendBoundsUpdated()
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["type"] = "boundsUpdated";
            payload["x"] = Left;
            payload["y"] = Top;
            payload["width"] = Width;
            payload["height"] = Height;
            payload["fullWidth"] = (cfg.windowWidth == 0);
            PostToWeb(payload);
        }

        private void HandleBridgeCall(Dictionary<string, object> msg)
        {
            string id = GetString(msg, "id", "");
            string action = GetString(msg, "action", "");
            Dictionary<string, object> payload = null;
            object pObj;
            if (msg.TryGetValue("payload", out pObj) && pObj is Dictionary<string, object>)
            {
                payload = (Dictionary<string, object>)pObj;
            }

            Dictionary<string, object> result = new Dictionary<string, object>();
            if (action == "mascot-bond-load")
            {
                try
                {
                    if (File.Exists(bondPath))
                    {
                        string text = File.ReadAllText(bondPath);
                        object snap = json.DeserializeObject(text);
                        result["ok"] = true;
                        result["exists"] = true;
                        result["snapshot"] = snap;
                    }
                    else
                    {
                        result["ok"] = true;
                        result["exists"] = false;
                        result["snapshot"] = new Dictionary<string, object>();
                    }
                }
                catch
                {
                    result["ok"] = false;
                }
            }
            else if (action == "mascot-bond-sync")
            {
                try
                {
                    object snap = payload != null && payload.ContainsKey("snapshot") ? payload["snapshot"] : null;
                    if (snap != null)
                    {
                        string outJson = json.Serialize(snap);
                        File.WriteAllText(bondPath, outJson);
                    }
                    result["ok"] = true;
                }
                catch
                {
                    result["ok"] = false;
                }
            }
            else
            {
                result["ok"] = false;
            }

            Dictionary<string, object> reply = new Dictionary<string, object>();
            reply["type"] = "bridgeReply";
            reply["id"] = id;
            reply["result"] = result;
            PostToWeb(reply);
        }

        private void ApplyConfigPatch(Dictionary<string, object> patch)
        {
            bool lockChanged = false;
            if (patch.ContainsKey("mascot")) cfg.mascot = Convert.ToString(patch["mascot"]);
            if (patch.ContainsKey("camp")) cfg.camp = Convert.ToString(patch["camp"]);
            if (patch.ContainsKey("winter")) cfg.winter = Convert.ToBoolean(patch["winter"]);
            if (patch.ContainsKey("habitat")) cfg.habitat = Convert.ToString(patch["habitat"]);
            if (patch.ContainsKey("theme")) cfg.theme = Convert.ToString(patch["theme"]);
            if (patch.ContainsKey("autoDoze")) cfg.autoDoze = Convert.ToBoolean(patch["autoDoze"]);
            if (patch.ContainsKey("clickSound")) cfg.clickSound = Convert.ToBoolean(patch["clickSound"]);
            if (patch.ContainsKey("streaming")) cfg.streaming = Convert.ToBoolean(patch["streaming"]);
            if (patch.ContainsKey("clickThroughLocked"))
            {
                bool nextLock = Convert.ToBoolean(patch["clickThroughLocked"]);
                if (nextLock != cfg.clickThroughLocked)
                {
                    cfg.clickThroughLocked = nextLock;
                    lockChanged = true;
                }
            }
            if (patch.ContainsKey("keyboardSync"))
            {
                bool nextKb = Convert.ToBoolean(patch["keyboardSync"]);
                cfg.keyboardSync = nextKb;
                SetKeyboardSyncRegistered(nextKb);
            }
            if (patch.ContainsKey("slashAutoRotate"))
            {
                cfg.slashAutoRotate = Convert.ToBoolean(patch["slashAutoRotate"]);
            }
            if (patch.ContainsKey("windowPerch"))
            {
                bool nextPerch = Convert.ToBoolean(patch["windowPerch"]);
                cfg.windowPerch = nextPerch;
                if (nextPerch && moveMode) SetMoveMode(false);
                SyncPerchTimerState();
            }
            if (patch.ContainsKey("autoHideFullscreen"))
            {
                cfg.autoHideFullscreen = Convert.ToBoolean(patch["autoHideFullscreen"]);
                UpdateEffectiveHidden();
            }
            if (patch.ContainsKey("batteryMood"))
            {
                cfg.batteryMood = Convert.ToBoolean(patch["batteryMood"]);
            }
            if (patch.ContainsKey("musicSync"))
            {
                cfg.musicSync = Convert.ToBoolean(patch["musicSync"]);
                SyncAudioTimerState();
            }
            if (patch.ContainsKey("breakReminderMinutes"))
            {
                cfg.breakReminderMinutes = Math.Max(0, Convert.ToInt32(patch["breakReminderMinutes"]));
                activeWorkSeconds = 0;
                breakPromptActive = false;
            }
            if (patch.ContainsKey("focusSign"))
            {
                cfg.focusSign = Convert.ToString(patch["focusSign"]) ?? "";
            }
            if (patch.ContainsKey("focusSignPinned"))
            {
                cfg.focusSignPinned = Convert.ToBoolean(patch["focusSignPinned"]);
            }
            SaveConfig();
            if (lockChanged)
            {
                ApplyWindowRegion(true);
            }
            SyncMenuChecks();
        }

        private void PostToWeb(object obj)
        {
            try
            {
                if (coreWebView != null)
                {
                    string s = json.Serialize(obj);
                    coreWebView.PostWebMessageAsJson(s);
                }
            }
            catch
            {
            }
        }

        private void SendConfigToWeb()
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["type"] = "applyConfig";
            payload["config"] = cfg;
            PostToWeb(payload);
        }

        private void SendDemo(string cmd)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["type"] = "demo";
            payload["cmd"] = cmd;
            PostToWeb(payload);
        }

        private void SendSystemDoze(bool active, string mode)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["type"] = "systemDoze";
            payload["active"] = active;
            payload["mode"] = string.IsNullOrEmpty(mode) ? "afk" : mode;
            PostToWeb(payload);
        }

        private void SetBossHidden(bool hide)
        {
            bossHidden = hide;
            UpdateEffectiveHidden();
            SyncMenuChecks();
        }

        private void UpdateEffectiveHidden()
        {
            if (selfTestMode || !IsHandleCreated) return;
            bool nextHidden = bossHidden || (cfg != null && cfg.autoHideFullscreen && fullscreenHidden && !moveMode && !modalOpen);
            if (nextHidden == effectiveHidden) return;
            effectiveHidden = nextHidden;
            try
            {
                if (nextHidden)
                {
                    if (compositionController != null)
                    {
                        compositionController.IsVisible = false;
                        if (dcompDevice != null) dcompDevice.Commit();
                    }
                    ShowWindow(Handle, SW_HIDE);
                    Dictionary<string, object> msg = new Dictionary<string, object>();
                    msg["type"] = "hostVisibility";
                    msg["hidden"] = true;
                    PostToWeb(msg);
                }
                else
                {
                    ShowWindow(Handle, SW_SHOWNOACTIVATE);
                    if (compositionController != null)
                    {
                        compositionController.IsVisible = true;
                        if (dcompDevice != null) dcompDevice.Commit();
                    }
                    ApplyWindowRegion(true);
                    Dictionary<string, object> msg = new Dictionary<string, object>();
                    msg["type"] = "hostVisibility";
                    msg["hidden"] = false;
                    PostToWeb(msg);
                }
            }
            catch
            {
            }
        }

        private static string GetWindowClassName(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder(128);
            int n = GetClassName(hwnd, sb, sb.Capacity);
            return n > 0 ? sb.ToString() : "";
        }

        private static bool IsDesktopOrShellClass(string cls)
        {
            return cls == "Progman" ||
                cls == "WorkerW" ||
                cls == "Shell_TrayWnd" ||
                cls == "Shell_SecondaryTrayWnd" ||
                cls == "NotifyIconOverflowWindow" ||
                cls == "Windows.UI.Core.CoreWindow" ||
                cls == "TaskListThumbnailWnd" ||
                cls == "XamlExplorerHostIslandWindow";
        }

        private bool IsFullscreenAppActive()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == Handle) return false;
                if (!IsWindowVisible(fg) || IsIconic(fg)) return false;
                string cls = GetWindowClassName(fg);
                if (IsDesktopOrShellClass(cls)) return false;

                try
                {
                    int quns;
                    if (SHQueryUserNotificationState(out quns) == 0)
                    {
                        if (quns == QUNS_RUNNING_D3D_FULL_SCREEN || quns == QUNS_PRESENTATION_MODE)
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                }

                RECT r;
                if (!GetWindowRect(fg, out r)) return false;
                Screen scr = Screen.FromHandle(fg);
                if (scr == null) return false;
                Rectangle sb = scr.Bounds;
                bool coversScreen = (r.Left <= sb.Left + 1 && r.Top <= sb.Top + 1 && r.Right >= sb.Right - 1 && r.Bottom >= sb.Bottom - 1);
                if (coversScreen && (GetWindowLong(fg, GWL_STYLE) & WS_CAPTION) == 0)
                {
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private void EnsureVisibleAboveDesktop()
        {
            if (selfTestMode || !IsHandleCreated || effectiveHidden || cfg == null || !cfg.topMost) return;
            try
            {
                if (IsIconic(Handle) || !IsWindowVisible(Handle))
                {
                    ShowWindow(Handle, SW_SHOWNOACTIVATE);
                    SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                    return;
                }
                IntPtr fg = GetForegroundWindow();
                bool desktopActive = (fg == IntPtr.Zero) || IsDesktopOrShellClass(GetWindowClassName(fg));
                if (!desktopActive) return;

                IntPtr cur = GetWindow(Handle, GW_HWNDPREV);
                int hops = 0;
                while (cur != IntPtr.Zero && hops < 24)
                {
                    string cls = GetWindowClassName(cur);
                    if (cls == "Progman" || cls == "WorkerW")
                    {
                        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                        return;
                    }
                    cur = GetWindow(cur, GW_HWNDPREV);
                    hops++;
                }
            }
            catch
            {
            }
        }

        private void SyncPerchTimerState()
        {
            if (perchTimer == null) return;
            if (cfg != null && cfg.windowPerch && !selfTestMode)
            {
                if (!perchTimer.Enabled) perchTimer.Start();
            }
            else
            {
                if (perchTimer.Enabled) perchTimer.Stop();
                if (isPerchedOnWindow)
                {
                    isPerchedOnWindow = false;
                    ApplyWindowBounds();
                    ApplyWindowRegion(true);
                    SendBoundsUpdated();
                }
            }
        }

        private void OnPerchTimerTick(object sender, EventArgs e)
        {
            if (selfTestMode || cfg == null || !cfg.windowPerch) return;
            if (moveMode || modalOpen || quickMenuOpen || effectiveHidden || jsDragging || !IsHandleCreated) return;

            IntPtr fg = GetForegroundWindow();
            if (fg == Handle) return;

            bool valid = false;
            RECT r = new RECT();
            Screen scr = null;
            if (fg != IntPtr.Zero && IsWindowVisible(fg) && !IsIconic(fg) && !IsZoomed(fg))
            {
                string cls = GetWindowClassName(fg);
                if (!IsDesktopOrShellClass(cls))
                {
                    int hr = DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT)));
                    if (hr != 0)
                    {
                        if (!GetWindowRect(fg, out r)) r = new RECT();
                    }
                    scr = Screen.FromHandle(fg);
                    if (scr == null) scr = Screen.PrimaryScreen;
                    Rectangle wa = scr.WorkingArea;
                    if ((r.Right - r.Left) >= 320 && (r.Bottom - r.Top) >= 140 && (r.Top - wa.Top) >= 78)
                    {
                        valid = true;
                    }
                }
            }

            if (!valid)
            {
                if (isPerchedOnWindow)
                {
                    isPerchedOnWindow = false;
                    ApplyWindowBounds();
                    ApplyWindowRegion(true);
                    SendBoundsUpdated();
                }
                return;
            }

            Rectangle work = scr.WorkingArea;
            int winW = r.Right - r.Left;
            int targetW = Math.Max(300, Math.Min(winW, 760));
            int targetX = Math.Max(work.Left, Math.Min(work.Right - targetW, r.Left + (winW - targetW) / 2));
            int availAbove = r.Top - work.Top;
            int targetH = Math.Min(260, Math.Max(110, availAbove + 8));
            int targetY = r.Top - targetH + 6;

            if (!isPerchedOnWindow ||
                Math.Abs(Left - targetX) >= 2 ||
                Math.Abs(Top - targetY) >= 2 ||
                Math.Abs(Width - targetW) >= 2 ||
                Math.Abs(Height - targetH) >= 2)
            {
                isPerchedOnWindow = true;
                SetWindowPos(Handle, IntPtr.Zero, targetX, targetY, targetW, targetH, SWP_NOZORDER | SWP_NOACTIVATE);
                SendBoundsUpdated();
            }
        }

        private void ReleaseAudioMeter()
        {
            if (audioMeter != null)
            {
                try { Marshal.ReleaseComObject(audioMeter); } catch { }
                audioMeter = null;
            }
            audioAvg = 0f;
        }

        private bool TryGetAudioPeak(out float peak)
        {
            peak = 0f;
            if (DateTime.UtcNow < audioRetryAfterUtc) return false;
            try
            {
                if (audioMeter == null)
                {
                    Type enumType = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                    if (enumType == null)
                    {
                        audioRetryAfterUtc = DateTime.UtcNow.AddSeconds(2);
                        return false;
                    }
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType);
                    IMMDevice device = null;
                    object meterObj = null;
                    try
                    {
                        int hrDev = enumerator.GetDefaultAudioEndpoint(0, 1, out device);
                        if (hrDev != 0 || device == null)
                        {
                            audioRetryAfterUtc = DateTime.UtcNow.AddSeconds(2);
                            return false;
                        }
                        Guid iidMeter = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
                        int hrAct = device.Activate(ref iidMeter, CLSCTX_ALL, IntPtr.Zero, out meterObj);
                        if (hrAct != 0 || meterObj == null)
                        {
                            audioRetryAfterUtc = DateTime.UtcNow.AddSeconds(2);
                            return false;
                        }
                        audioMeter = (IAudioMeterInformation)meterObj;
                        meterObj = null;
                    }
                    finally
                    {
                        if (meterObj != null) try { Marshal.ReleaseComObject(meterObj); } catch { }
                        if (device != null) try { Marshal.ReleaseComObject(device); } catch { }
                        if (enumerator != null) try { Marshal.ReleaseComObject(enumerator); } catch { }
                    }
                }

                int hr = audioMeter.GetPeakValue(out peak);
                if (hr != 0)
                {
                    ReleaseAudioMeter();
                    audioRetryAfterUtc = DateTime.UtcNow.AddSeconds(2);
                    return false;
                }
                if (float.IsNaN(peak) || peak < 0f) peak = 0f;
                if (peak > 1f) peak = 1f;
                return true;
            }
            catch
            {
                ReleaseAudioMeter();
                audioRetryAfterUtc = DateTime.UtcNow.AddSeconds(2);
                return false;
            }
        }

        private void SyncAudioTimerState()
        {
            if (audioTimer == null) return;
            if (cfg != null && cfg.musicSync && !selfTestMode)
            {
                if (!audioTimer.Enabled) audioTimer.Start();
            }
            else
            {
                if (audioTimer.Enabled) audioTimer.Stop();
                ReleaseAudioMeter();
            }
        }

        private void OnAudioTimerTick(object sender, EventArgs e)
        {
            if (selfTestMode || cfg == null || !cfg.musicSync || !isReady || coreWebView == null) return;
            if (effectiveHidden || afkDozing || resumeDozing) return;
            float peak;
            if (!TryGetAudioPeak(out peak)) return;
            audioAvg = audioAvg * 0.78f + peak * 0.22f;
            int nowTick = Environment.TickCount;
            if (peak > 0.045f && (peak > audioAvg * 1.18f || peak > 0.18f) && unchecked(nowTick - lastAudioBeatTick) >= 360)
            {
                lastAudioBeatTick = nowTick;
                Dictionary<string, object> msg = new Dictionary<string, object>();
                msg["type"] = "audioBeat";
                msg["intensity"] = Math.Min(1.0, (double)peak);
                PostToWeb(msg);
            }
        }

        private void ShowFocusSignDialog()
        {
            bool isLight = IsSystemLightTheme();
            Color bg = isLight ? Color.FromArgb(251, 251, 253) : Color.FromArgb(31, 32, 36);
            Color fg = isLight ? Color.FromArgb(26, 29, 36) : Color.FromArgb(236, 238, 242);
            Color muted = isLight ? Color.FromArgb(107, 114, 128) : Color.FromArgb(144, 150, 163);
            Color inputBg = isLight ? Color.White : Color.FromArgb(41, 43, 49);
            Color accent = isLight ? Color.FromArgb(200, 100, 68) : Color.FromArgb(217, 119, 87);

            using (Form dlg = new Form())
            {
                dlg.Text = "自定义专注小招牌";
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ShowInTaskbar = false;
                dlg.StartPosition = FormStartPosition.CenterScreen;
                dlg.TopMost = true;
                dlg.ClientSize = new Size(340, 156);
                dlg.BackColor = bg;
                dlg.ForeColor = fg;
                dlg.Font = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);

                try
                {
                    int pref = DWMWCP_ROUND;
                    DwmSetWindowAttribute(dlg.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, 4);
                }
                catch { }

                Label lbl = new Label();
                lbl.Text = "输入一句简短目标（最多 24 字，留空则隐藏）：";
                lbl.ForeColor = muted;
                lbl.AutoSize = true;
                lbl.Location = new Point(16, 16);
                dlg.Controls.Add(lbl);

                TextBox tb = new TextBox();
                tb.MaxLength = 24;
                tb.Text = cfg.focusSign ?? "";
                tb.Location = new Point(16, 40);
                tb.Size = new Size(308, 26);
                tb.BackColor = inputBg;
                tb.ForeColor = fg;
                tb.BorderStyle = BorderStyle.FixedSingle;
                dlg.Controls.Add(tb);

                CheckBox chkPinned = new CheckBox();
                chkPinned.Text = "常驻显示（取消勾选则每 2 分钟浮现 8 秒）";
                chkPinned.Checked = cfg.focusSignPinned;
                chkPinned.AutoSize = true;
                chkPinned.ForeColor = fg;
                chkPinned.Location = new Point(16, 76);
                dlg.Controls.Add(chkPinned);

                Button btnClear = new Button();
                btnClear.Text = "清除";
                btnClear.FlatStyle = FlatStyle.Flat;
                btnClear.FlatAppearance.BorderColor = isLight ? Color.FromArgb(209, 213, 219) : Color.FromArgb(65, 70, 82);
                btnClear.Size = new Size(68, 30);
                btnClear.Location = new Point(16, 110);
                btnClear.Click += delegate
                {
                    cfg.focusSign = "";
                    cfg.focusSignPinned = false;
                    SaveConfig();
                    SendConfigToWeb();
                    SyncMenuChecks();
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };
                dlg.Controls.Add(btnClear);

                Button btnCancel = new Button();
                btnCancel.Text = "取消";
                btnCancel.FlatStyle = FlatStyle.Flat;
                btnCancel.FlatAppearance.BorderColor = isLight ? Color.FromArgb(209, 213, 219) : Color.FromArgb(65, 70, 82);
                btnCancel.Size = new Size(72, 30);
                btnCancel.Location = new Point(172, 110);
                btnCancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.Add(btnCancel);

                Button btnOk = new Button();
                btnOk.Text = "确定";
                btnOk.FlatStyle = FlatStyle.Flat;
                btnOk.FlatAppearance.BorderSize = 0;
                btnOk.BackColor = accent;
                btnOk.ForeColor = Color.White;
                btnOk.Size = new Size(72, 30);
                btnOk.Location = new Point(252, 110);
                btnOk.Click += delegate
                {
                    cfg.focusSign = (tb.Text ?? "").Trim();
                    cfg.focusSignPinned = chkPinned.Checked;
                    SaveConfig();
                    SendConfigToWeb();
                    SyncMenuChecks();
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };
                dlg.Controls.Add(btnOk);

                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;
                dlg.ShowDialog();
            }
        }

        private void OnIdleTimerTick(object sender, EventArgs e)
        {
            if (selfTestMode || !isReady || coreWebView == null || cfg == null) return;

            bool fsNow = cfg.autoHideFullscreen && IsFullscreenAppActive();
            if (fsNow != fullscreenHidden)
            {
                fullscreenHidden = fsNow;
                UpdateEffectiveHidden();
            }
            EnsureVisibleAboveDesktop();

            if (cfg.batteryMood && !effectiveHidden)
            {
                try
                {
                    PowerStatus ps = SystemInformation.PowerStatus;
                    if (ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery &&
                        ps.BatteryChargeStatus != BatteryChargeStatus.Unknown)
                    {
                        int pct = Math.Max(0, Math.Min(100, (int)Math.Round(ps.BatteryLifePercent * 100f)));
                        if (!powerInitialized)
                        {
                            powerInitialized = true;
                            lastPowerLineStatus = ps.PowerLineStatus;
                            if (ps.PowerLineStatus == PowerLineStatus.Offline && ps.BatteryLifePercent <= 0.20f)
                            {
                                lowBatteryNotified = true;
                                Dictionary<string, object> pMsg = new Dictionary<string, object>();
                                pMsg["type"] = "powerEvent";
                                pMsg["kind"] = "lowBattery";
                                pMsg["percent"] = pct;
                                PostToWeb(pMsg);
                            }
                        }
                        else
                        {
                            if (lastPowerLineStatus == PowerLineStatus.Offline && ps.PowerLineStatus == PowerLineStatus.Online)
                            {
                                lowBatteryNotified = false;
                                Dictionary<string, object> pMsg = new Dictionary<string, object>();
                                pMsg["type"] = "powerEvent";
                                pMsg["kind"] = "pluggedIn";
                                pMsg["percent"] = pct;
                                PostToWeb(pMsg);
                            }
                            else if (ps.PowerLineStatus == PowerLineStatus.Offline && ps.BatteryLifePercent <= 0.20f && !lowBatteryNotified)
                            {
                                lowBatteryNotified = true;
                                Dictionary<string, object> pMsg = new Dictionary<string, object>();
                                pMsg["type"] = "powerEvent";
                                pMsg["kind"] = "lowBattery";
                                pMsg["percent"] = pct;
                                PostToWeb(pMsg);
                            }
                            else if (ps.BatteryLifePercent > 0.25f)
                            {
                                lowBatteryNotified = false;
                            }
                            lastPowerLineStatus = ps.PowerLineStatus;
                        }
                    }
                }
                catch
                {
                }
            }

            uint lastTick;
            bool hasInputTick = TryGetLastInputTick(out lastTick);
            uint elapsedMs = hasInputTick ? unchecked((uint)Environment.TickCount - lastTick) : 0;

            if (cfg.autoDoze && hasInputTick)
            {
                if (resumeDozing)
                {
                    if (DateTime.UtcNow < resumeGraceUntilUtc)
                    {
                        resumeBaselineCaptured = false;
                    }
                    else if (!resumeBaselineCaptured)
                    {
                        resumeBaselineInputTick = lastTick;
                        resumeBaselineCaptured = true;
                    }
                    else if (lastTick != resumeBaselineInputTick)
                    {
                        resumeDozing = false;
                        resumeBaselineCaptured = false;
                        afkDozing = false;
                        SendSystemDoze(false, "resume");
                    }
                }
                else
                {
                    if (!afkDozing && elapsedMs >= AFK_DOZE_MS)
                    {
                        afkDozing = true;
                        SendSystemDoze(true, "afk");
                    }
                    else if (afkDozing && elapsedMs < 2000)
                    {
                        afkDozing = false;
                        SendSystemDoze(false, "afk");
                    }
                }
            }
            else if (!cfg.autoDoze && (afkDozing || resumeDozing))
            {
                string prevMode = resumeDozing ? "resume" : "afk";
                afkDozing = false;
                resumeDozing = false;
                resumeBaselineCaptured = false;
                SendSystemDoze(false, prevMode);
            }

            if (cfg.breakReminderMinutes > 0 && hasInputTick)
            {
                if (afkDozing || resumeDozing || elapsedMs >= 5 * 60 * 1000)
                {
                    activeWorkSeconds = 0;
                    if (breakPromptActive)
                    {
                        breakPromptActive = false;
                        Dictionary<string, object> rMsg = new Dictionary<string, object>();
                        rMsg["type"] = "companion";
                        rMsg["kind"] = "breakReset";
                        PostToWeb(rMsg);
                    }
                }
                else if (!effectiveHidden && !breakPromptActive && elapsedMs < 60000)
                {
                    activeWorkSeconds += 1;
                    if (activeWorkSeconds >= cfg.breakReminderMinutes * 60)
                    {
                        breakPromptActive = true;
                        Dictionary<string, object> bMsg = new Dictionary<string, object>();
                        bMsg["type"] = "companion";
                        bMsg["kind"] = "breakRemind";
                        bMsg["minutes"] = cfg.breakReminderMinutes;
                        PostToWeb(bMsg);
                    }
                }
            }
        }

        private void ShowQuickContextMenu(bool hasTower)
        {
            if (quickMenu != null)
            {
                try { quickMenu.Dispose(); } catch { }
                quickMenu = null;
            }
            if (menuFont == null) menuFont = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);
            if (menuRenderer == null) menuRenderer = new FluentMenuRenderer();
            menuRenderer.IsLight = IsSystemLightTheme();

            quickMenu = new ContextMenuStrip();
            StyleDropDown(quickMenu);
            quickMenu.Opening += delegate
            {
                quickMenuOpen = true;
                menuRenderer.IsLight = IsSystemLightTheme();
                ApplyFluentDropDownChrome(quickMenu, menuRenderer.IsLight);
            };
            quickMenu.Closed += delegate
            {
                quickMenuOpen = false;
            };

            quickMenu.Items.Add(MakeItem("喂甜甜圈", delegate { SendDemo("feedDonut"); }));
            quickMenu.Items.Add(MakeItem("喂咖啡", delegate { SendDemo("feedCoffee"); }));
            quickMenu.Items.Add(MakeItem("随机剧场", delegate { SendDemo("theater"); }));
            quickMenu.Items.Add(MakeItem("荧光棒", delegate { SendDemo("cheerSticks"); }));
            quickMenu.Items.Add(MakeItem(hasTower ? "散开" : "叠叠乐", delegate { SendDemo(hasTower ? "unstack" : "stack"); }));

            quickMenu.Items.Add(MakeSep());

            string[] cycle = new string[] { "crab", "minis", "quad", "quad-minis" };
            int curIdx = Array.IndexOf(cycle, cfg.mascot);
            string nextRoster = cycle[(curIdx + 1) % cycle.Length];
            quickMenu.Items.Add(MakeItem("切换阵容（下一组）", delegate
            {
                cfg.mascot = nextRoster;
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            }));

            ToolStripMenuItem qWinter = MakeItem("冬日围巾帽", delegate { cfg.winter = !cfg.winter; SaveConfig(); SendConfigToWeb(); SyncMenuChecks(); });
            qWinter.Checked = cfg.winter;
            quickMenu.Items.Add(qWinter);

            ToolStripMenuItem qStream = MakeItem("一直敲键盘", delegate { cfg.streaming = !cfg.streaming; SaveConfig(); SendConfigToWeb(); SyncMenuChecks(); });
            qStream.Checked = cfg.streaming;
            quickMenu.Items.Add(qStream);

            ToolStripMenuItem qKb = MakeItem("跟随打字", delegate
            {
                cfg.keyboardSync = !cfg.keyboardSync;
                SetKeyboardSyncRegistered(cfg.keyboardSync);
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            qKb.Checked = cfg.keyboardSync;
            quickMenu.Items.Add(qKb);

            ToolStripMenuItem qPerch = MakeItem("窗口栖息（坐在标题栏）", delegate
            {
                cfg.windowPerch = !cfg.windowPerch;
                if (cfg.windowPerch && moveMode) SetMoveMode(false);
                SyncPerchTimerState();
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            qPerch.Checked = cfg.windowPerch;
            quickMenu.Items.Add(qPerch);

            ToolStripMenuItem qMusic = MakeItem("音乐节拍联动", delegate
            {
                cfg.musicSync = !cfg.musicSync;
                SyncAudioTimerState();
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            qMusic.Checked = cfg.musicSync;
            quickMenu.Items.Add(qMusic);

            ToolStripMenuItem qSound = MakeItem("点击音效", delegate
            {
                cfg.clickSound = !cfg.clickSound;
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            qSound.Checked = cfg.clickSound;
            quickMenu.Items.Add(qSound);

            quickMenu.Items.Add(MakeItem("彩虹猫", delegate { SendDemo("chromaCat"); }));

            quickMenu.Items.Add(MakeSep());

            quickMenu.Items.Add(MakeItem("羁绊图鉴", delegate { SendOpenCodex(); }));
            quickMenu.Items.Add(MakeItem("调整位置", delegate { SetMoveMode(true); }));

            ToolStripMenuItem qLock = MakeItem("锁定穿透", delegate
            {
                cfg.clickThroughLocked = !cfg.clickThroughLocked;
                if (cfg.clickThroughLocked && moveMode) moveMode = false;
                SaveConfig();
                ApplyWindowRegion(true);
                SendConfigToWeb();
                SyncMenuChecks();
            });
            qLock.Checked = cfg.clickThroughLocked;
            quickMenu.Items.Add(qLock);

            try { SetForegroundWindow(Handle); } catch { }
            quickMenu.Show(Cursor.Position);
        }

        private void SendOpenCodex()
        {
            if (moveMode) SetMoveMode(false);
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["type"] = "openCodex";
            PostToWeb(payload);
        }

#if SELFTEST
        private bool IsPointOnOurForm(Point clientPt)
        {
            Point sp = PointToScreen(clientPt);
            POINT wp;
            wp.X = sp.X;
            wp.Y = sp.Y;
            IntPtr h = WindowFromPoint(wp);
            if (h == IntPtr.Zero) return false;
            IntPtr root = GetAncestor(h, GA_ROOT);
            return root == Handle;
        }

        private bool IsPointBlockedByOurProcessTree(Point clientPt)
        {
            Point sp = PointToScreen(clientPt);
            POINT wp;
            wp.X = sp.X;
            wp.Y = sp.Y;
            IntPtr h = WindowFromPoint(wp);
            if (h == IntPtr.Zero) return false;
            IntPtr root = GetAncestor(h, GA_ROOT);
            if (root == Handle) return true;
            if (wv2BrowserPid != 0)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == wv2BrowserPid) return true;
            }
            return false;
        }

        private static Color SampleScreenPixel(Point screenPt)
        {
            using (Bitmap bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(screenPt.X, screenPt.Y, 0, 0, new Size(1, 1));
                }
                return bmp.GetPixel(0, 0);
            }
        }

        private static string FormatRgb(Color c)
        {
            return c.R + "," + c.G + "," + c.B;
        }

        private async void RunSelfTestAsync(List<int[]> rectsCopy, int vw, int vh)
        {
            try
            {
                int cw = Math.Max(1, ClientSize.Width);
                int ch = Math.Max(1, ClientSize.Height);
                double sx = (double)cw / (double)vw;
                double sy = (double)ch / (double)vh;

                int[] r0 = rectsCopy[0];
                int sl = Math.Max(0, (int)Math.Floor(r0[0] * sx));
                int st = Math.Max(0, (int)Math.Floor(r0[1] * sy));
                int sr = Math.Min(cw, (int)Math.Ceiling(r0[2] * sx));
                int sb = Math.Min(ch, (int)Math.Ceiling(r0[3] * sy));

                // Top-left padding corner inside the pet's hit region is pure transparent canvas.
                Point petCornerClient = new Point(sl + 2, st + 2);
                Point petCornerScreen = PointToScreen(petCornerClient);
                Point petCenterClient = new Point((sl + sr) / 2, (st + sb) / 2);

                // Ensure visual is hidden before sampling the desktop background pixel underneath.
                compositionController.IsVisible = false;
                dcompDevice.Commit();
                await Task.Delay(120);
                Color beforeColor = SampleScreenPixel(petCornerScreen);

                // Reveal visual and apply clipping region.
                compositionController.IsVisible = true;
                dcompDevice.Commit();
                ApplyWindowRegion(true);
                EnsureWebView2ShadowClickThrough(true);
                await Task.Delay(500);

                Color afterColor = SampleScreenPixel(petCornerScreen);
                bool transparencyOk =
                    Math.Abs(afterColor.R - beforeColor.R) <= 12 &&
                    Math.Abs(afterColor.G - beforeColor.G) <= 12 &&
                    Math.Abs(afterColor.B - beforeColor.B) <= 12;

                UpdateClickThroughForPoint(petCenterClient);
                bool petHitInitial = IsPointOnOurForm(petCenterClient);
                UpdateClickThroughForPoint(new Point(10, 10));
                bool emptyLeftOk = !IsPointBlockedByOurProcessTree(new Point(10, 10));
                Point emptyRightPt = new Point(Math.Max(10, cw - 40), Math.Min(Math.Max(10, ch / 4), Math.Max(10, ch - 10)));
                UpdateClickThroughForPoint(emptyRightPt);
                bool emptyRightOk = !IsPointBlockedByOurProcessTree(emptyRightPt);
                bool emptyPassThroughOk = emptyLeftOk && emptyRightOk;
                UpdateClickThroughForPoint(petCenterClient);
                bool petHitBack = IsPointOnOurForm(petCenterClient);
                bool petHitOk = petHitInitial && petHitBack;

                // Verify Raw Input registration/unregistration API works cleanly.
                bool regOnOk = SetKeyboardSyncRegistered(true);
                bool regOffOk = SetKeyboardSyncRegistered(false);
                bool rawInputApiOk = regOnOk && regOffOk;

                // Verify Priority 1 (typing) preempts Priority 3 (slash theater).
                SendDemo("/plan");
                await Task.Delay(150);
                string slashCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && window.__prismPetsRig.getLayoutSnapshot().actors.some(function(a){return a.pose==='slashPlan';}))");
                bool slashOk = slashCheck != null && slashCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                Dictionary<string, object> typeMsg = new Dictionary<string, object>();
                typeMsg["type"] = "userType";
                typeMsg["signal"] = "type";
                PostToWeb(typeMsg);
                await Task.Delay(200);
                string writeCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && window.__prismPetsRig.getLayoutSnapshot().actors.some(function(a){return a.pose==='write';}))");
                bool writeOk = writeCheck != null && writeCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                Dictionary<string, object> qMsg = new Dictionary<string, object>();
                qMsg["type"] = "userType";
                qMsg["signal"] = "?";
                PostToWeb(qMsg);
                await Task.Delay(180);
                string qCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && window.__prismPetsRig.getLayoutSnapshot().actors.some(function(a){return a.sym==='q'||a.pose==='tilt';}))");
                bool qOk = qCheck != null && qCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;
                bool typingSyncOk = slashOk && writeOk && qOk;

                // Verify forwarded click reaches JS and triggers a real pet interaction.
                compositionController.SendMouseInput(CoreWebView2MouseEventKind.Move, CoreWebView2MouseEventVirtualKeys.None, 0, petCenterClient);
                await Task.Delay(40);
                compositionController.SendMouseInput(CoreWebView2MouseEventKind.LeftButtonDown, CoreWebView2MouseEventVirtualKeys.LeftButton, 0, petCenterClient);
                await Task.Delay(40);
                compositionController.SendMouseInput(CoreWebView2MouseEventKind.LeftButtonUp, CoreWebView2MouseEventVirtualKeys.None, 0, petCenterClient);
                await Task.Delay(220);

                string pokeCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && window.__prismPetsRig.getLayoutSnapshot().actors.some(function(a){return a.pokeCount>0;}))");
                bool clickDelivered = pokeCheck != null && pokeCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                // Verify global idle API, system doze/wake hook, and dynamic viewport sync API.
                uint dummyInputTick;
                bool lastInputOk = TryGetLastInputTick(out dummyInputTick);
                string boundsApiCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && typeof window.__prismPetsRig.syncViewportBounds==='function' && typeof window.__prismPetsRig.setSystemDoze==='function')");
                bool boundsApiOk = boundsApiCheck != null && boundsApiCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                SendSystemDoze(true, "resume");
                await Task.Delay(140);
                string dozeOnCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && window.__prismPetsRig.getLayoutSnapshot().dozing===true)");
                bool dozeOnOk = dozeOnCheck != null && dozeOnCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                SendSystemDoze(false, "resume");
                await Task.Delay(140);
                string dozeOffCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && window.__prismPetsRig.getLayoutSnapshot().dozing===false)");
                bool dozeOffOk = dozeOffCheck != null && dozeOffCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                bool idleAndBoundsOk = lastInputOk && boundsApiOk && dozeOnOk && dozeOffOk;

                // Verify fullscreen query API, WASAPI peak meter call safety, companion cues, pill & signboard UI.
                int qunsVal;
                bool qunsOk = SHQueryUserNotificationState(out qunsVal) == 0;
                float testPeak;
                bool audioApiSafe = true;
                try { TryGetAudioPeak(out testPeak); } catch { audioApiSafe = false; }

                string compApiCheck = await coreWebView.ExecuteScriptAsync("String(window.__prismPetsRig && typeof window.__prismPetsRig.onAudioBeat==='function' && typeof window.__prismPetsRig.triggerPowerCue==='function' && typeof window.__prismPetsRig.triggerBreakCue==='function')");
                bool compApiOk = compApiCheck != null && compApiCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                Dictionary<string, object> brMsg = new Dictionary<string, object>();
                brMsg["type"] = "companion";
                brMsg["kind"] = "breakRemind";
                brMsg["minutes"] = 25;
                PostToWeb(brMsg);
                await Task.Delay(120);
                string pillCheck = await coreWebView.ExecuteScriptAsync("String(document.getElementById('pet-pill') && !document.getElementById('pet-pill').hidden)");
                bool pillOk = pillCheck != null && pillCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                Dictionary<string, object> signCfg = new Dictionary<string, object>();
                signCfg["type"] = "applyConfig";
                Dictionary<string, object> signBody = new Dictionary<string, object>();
                signBody["focusSign"] = "测试专注";
                signBody["focusSignPinned"] = true;
                signCfg["config"] = signBody;
                PostToWeb(signCfg);
                await Task.Delay(120);
                string signCheck = await coreWebView.ExecuteScriptAsync("String(document.getElementById('pet-signboard') && !document.getElementById('pet-signboard').hidden)");
                bool signOk = signCheck != null && signCheck.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;

                // Restore clean test state
                Dictionary<string, object> resetBr = new Dictionary<string, object>();
                resetBr["type"] = "companion";
                resetBr["kind"] = "breakReset";
                PostToWeb(resetBr);
                Dictionary<string, object> resetSignBody = new Dictionary<string, object>();
                resetSignBody["focusSign"] = "";
                resetSignBody["focusSignPinned"] = false;
                signCfg["config"] = resetSignBody;
                PostToWeb(signCfg);

                bool companionAndAvoidanceOk = qunsOk && audioApiSafe && compApiOk && pillOk && signOk;

                bool overall = transparencyOk && petHitOk && emptyPassThroughOk && clickDelivered && rawInputApiOk && typingSyncOk && idleAndBoundsOk && companionAndAvoidanceOk;
                selfTestDone = true;
                WriteSelfTestResult(
                    overall,
                    transparencyOk,
                    petHitOk,
                    emptyPassThroughOk,
                    clickDelivered,
                    rawInputApiOk,
                    typingSyncOk,
                    idleAndBoundsOk,
                    companionAndAvoidanceOk,
                    FormatRgb(beforeColor),
                    FormatRgb(afterColor),
                    overall ? null : ("Self-test failed: writeOk=" + writeOk + ", qOk=" + qOk + ", idleAndBoundsOk=" + idleAndBoundsOk + ", comp=" + companionAndAvoidanceOk + " (quns=" + qunsOk + ",audio=" + audioApiSafe + ",api=" + compApiOk + ",pill=" + pillOk + ",sign=" + signOk + ")")
                );
            }
            catch (Exception ex)
            {
                selfTestDone = true;
                WriteSelfTestResult(false, false, false, false, false, false, false, false, false, "", "", ex.Message);
            }
            Application.Exit();
        }

        private void OnSelfTestTick(object sender, EventArgs e)
        {
            if (selfTestDone || selfTestRunning) return;
            List<int[]> rectsCopy;
            int vw;
            int vh;
            lock (rectLock)
            {
                rectsCopy = new List<int[]>(hitRects);
                vw = Math.Max(1, jsViewportW);
                vh = Math.Max(1, jsViewportH);
            }

            if (isReady && compositionController != null && coreWebView != null && rectsCopy.Count > 0 && firstHitboxesAt != DateTime.MinValue)
            {
                if ((DateTime.UtcNow - firstHitboxesAt).TotalMilliseconds < 250)
                {
                    return;
                }
                selfTestRunning = true;
                selfTestTimer.Stop();
                RunSelfTestAsync(rectsCopy, vw, vh);
                return;
            }

            if ((DateTime.UtcNow - selfTestStart).TotalSeconds >= 15.0)
            {
                selfTestDone = true;
                selfTestTimer.Stop();
                WriteSelfTestResult(false, false, false, false, false, false, false, false, false, "", "", "Timeout waiting for ready=" + isReady + ", rectCount=" + rectsCopy.Count);
                Application.Exit();
            }
        }

        private void WriteSelfTestResult(
            bool ok,
            bool transparencyOk,
            bool petHitOk,
            bool emptyPassThroughOk,
            bool clickDelivered,
            bool rawInputApiOk,
            bool typingSyncOk,
            bool idleAndBoundsOk,
            bool companionAndAvoidanceOk,
            string beforeRgb,
            string afterRgb,
            string error)
        {
            try
            {
                int rectCount = 0;
                lock (rectLock)
                {
                    rectCount = hitRects.Count;
                }
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["ok"] = ok;
                res["transparencyOk"] = transparencyOk;
                res["petHitOk"] = petHitOk;
                res["emptyPassThroughOk"] = emptyPassThroughOk;
                res["clickDelivered"] = clickDelivered;
                res["rawInputApiOk"] = rawInputApiOk;
                res["typingSyncOk"] = typingSyncOk;
                res["idleAndBoundsOk"] = idleAndBoundsOk;
                res["companionAndAvoidanceOk"] = companionAndAvoidanceOk;
                res["beforeRgb"] = beforeRgb;
                res["afterRgb"] = afterRgb;
                res["actors"] = readyActors;
                res["rectCount"] = rectCount;
                res["webViewVersion"] = webViewVersion;
                if (!string.IsNullOrEmpty(error))
                {
                    res["error"] = error;
                }
                string path = Path.Combine(dataDir, "selftest.json");
                File.WriteAllText(path, json.Serialize(res));
                if (!ok) Environment.ExitCode = 1;
            }
            catch
            {
                Environment.ExitCode = 1;
            }
        }
#endif

        private static bool IsSystemLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("AppsUseLightTheme");
                        if (v != null)
                        {
                            return Convert.ToInt32(v) != 0;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static void ApplyFluentDropDownChrome(ToolStripDropDown dd, bool isLight)
        {
            if (dd == null || !dd.IsHandleCreated) return;
            try
            {
                int pref = DWMWCP_ROUND;
                int hrCorner = DwmSetWindowAttribute(dd.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, 4);
                // COLORREF is 0x00BBGGRR
                int borderColor = isLight ? 0x00E6DDD8 : 0x003F3633;
                DwmSetWindowAttribute(dd.Handle, DWMWA_BORDER_COLOR, ref borderColor, 4);
                dd.Tag = (hrCorner == 0) ? "dwm_round" : "";
            }
            catch
            {
                dd.Tag = "";
            }
        }

        private void StyleDropDown(ToolStripDropDown dd)
        {
            if (dd == null) return;
            dd.Font = menuFont;
            dd.Renderer = menuRenderer;
            dd.Padding = new Padding(4, 6, 4, 6);
            dd.DropShadowEnabled = true;
            ToolStripDropDownMenu ddm = dd as ToolStripDropDownMenu;
            if (ddm != null)
            {
                ddm.ShowImageMargin = false;
                ddm.ShowCheckMargin = true;
            }
            dd.HandleCreated += delegate
            {
                ApplyFluentDropDownChrome(dd, menuRenderer.IsLight);
            };
            dd.Opening += delegate
            {
                ApplyFluentDropDownChrome(dd, menuRenderer.IsLight);
            };
        }

        private ToolStripMenuItem MakeItem(string text, EventHandler onClick)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Font = menuFont;
            item.Padding = new Padding(4, 5, 14, 5);
            if (onClick != null) item.Click += onClick;
            return item;
        }

        private ToolStripMenuItem MakeSubMenu(string text)
        {
            ToolStripMenuItem sub = MakeItem(text, null);
            StyleDropDown(sub.DropDown);
            return sub;
        }

        private static ToolStripSeparator MakeSep()
        {
            ToolStripSeparator sep = new ToolStripSeparator();
            sep.Margin = new Padding(0, 3, 0, 3);
            return sep;
        }

        private void BuildTrayMenu()
        {
            menuFont = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);
            menuRenderer = new FluentMenuRenderer();
            menuRenderer.IsLight = IsSystemLightTheme();

            trayMenu = new ContextMenuStrip();
            StyleDropDown(trayMenu);
            trayMenu.Opening += delegate
            {
                menuRenderer.IsLight = IsSystemLightTheme();
                ApplyFluentDropDownChrome(trayMenu, menuRenderer.IsLight);
                SyncMenuChecks();
            };

            moveModeTopItem = MakeItem("调整位置", delegate { SetMoveMode(!moveMode); });
            trayMenu.Items.Add(moveModeTopItem);

            windowPerchItem = MakeItem("窗口栖息（坐在标题栏）", delegate
            {
                cfg.windowPerch = !cfg.windowPerch;
                if (cfg.windowPerch && moveMode) SetMoveMode(false);
                SyncPerchTimerState();
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            trayMenu.Items.Add(windowPerchItem);

            keyboardSyncItem = MakeItem("跟随打字", delegate
            {
                cfg.keyboardSync = !cfg.keyboardSync;
                SetKeyboardSyncRegistered(cfg.keyboardSync);
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            trayMenu.Items.Add(keyboardSyncItem);

            bossHideItem = MakeItem("隐藏桌宠  Ctrl+Alt+P", delegate { SetBossHidden(!bossHidden); });
            trayMenu.Items.Add(bossHideItem);
            trayMenu.Items.Add(MakeSep());

            ToolStripMenuItem rosterMenu = MakeSubMenu("角色阵容");
            AddRosterItem(rosterMenu, "蟹 + 猫", "crab");
            AddRosterItem(rosterMenu, "蟹 + 猫 + 迷你蟹", "minis");
            AddRosterItem(rosterMenu, "全员四宠", "quad");
            AddRosterItem(rosterMenu, "全员 + 迷你蟹", "quad-minis");
            trayMenu.Items.Add(rosterMenu);

            ToolStripMenuItem demoMenu = MakeSubMenu("互动动作");
            AddDemoItem(demoMenu, "喂甜甜圈", "feedDonut");
            AddDemoItem(demoMenu, "喂咖啡", "feedCoffee");
            AddDemoItem(demoMenu, "随机剧场", "theater");
            demoMenu.DropDownItems.Add(MakeSep());
            AddDemoItem(demoMenu, "叠叠乐", "stack");
            AddDemoItem(demoMenu, "散开", "unstack");
            AddDemoItem(demoMenu, "抛起来", "toss");
            AddDemoItem(demoMenu, "荧光棒", "cheerSticks");
            AddDemoItem(demoMenu, "彩虹猫", "chromaCat");
            AddDemoItem(demoMenu, "小蟹骑头", "crabRide");
            AddDemoItem(demoMenu, "撞车", "bump");
            AddDemoItem(demoMenu, "跳马", "leapfrog");
            AddDemoItem(demoMenu, "着火", "onFire");
            AddDemoItem(demoMenu, "警灯", "siren");
            AddDemoItem(demoMenu, "Rickroll", "rickroll");
            demoMenu.DropDownItems.Add(MakeSep());
            AddDemoItem(demoMenu, "唤醒", "wake");
            AddDemoItem(demoMenu, "打盹", "doze");
            trayMenu.Items.Add(demoMenu);

            ToolStripMenuItem slashMenu = MakeSubMenu("斜杠剧场");
            slashAutoRotateItem = MakeItem("空闲自动轮换", delegate
            {
                cfg.slashAutoRotate = !cfg.slashAutoRotate;
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            slashMenu.DropDownItems.Add(slashAutoRotateItem);
            slashMenu.DropDownItems.Add(MakeSep());
            AddDemoItem(slashMenu, "/plan  规划", "/plan");
            AddDemoItem(slashMenu, "/goal  目标", "/goal");
            AddDemoItem(slashMenu, "/boost  加速", "/boost");
            AddDemoItem(slashMenu, "/teamwork  协作", "/teamwork");
            AddDemoItem(slashMenu, "/browser  浏览", "/browser");
            AddDemoItem(slashMenu, "/compact  压缩", "/compact");
            AddDemoItem(slashMenu, "/schedule  日程", "/schedule");
            AddDemoItem(slashMenu, "/grill-me  拷问", "/grill-me");
            AddDemoItem(slashMenu, "/learn  学习", "/learn");
            trayMenu.Items.Add(slashMenu);

            ToolStripMenuItem habMenu = MakeSubMenu("角落摆件");
            AddHabitatItem(habMenu, "随时间切换", "auto");
            habMenu.DropDownItems.Add(MakeSep());
            AddHabitatItem(habMenu, "台灯", "lamp");
            AddHabitatItem(habMenu, "灯笼", "lantern");
            AddHabitatItem(habMenu, "蜡烛", "candle");
            AddHabitatItem(habMenu, "篝火", "campfire");
            AddHabitatItem(habMenu, "水晶", "crystal");
            AddHabitatItem(habMenu, "星瓶", "starjar");
            AddHabitatItem(habMenu, "仙人掌", "cactus");
            AddHabitatItem(habMenu, "沙漏", "hourglass");
            AddHabitatItem(habMenu, "咖啡", "coffee");
            AddHabitatItem(habMenu, "书堆", "books");
            AddHabitatItem(habMenu, "黑胶", "vinyl");
            trayMenu.Items.Add(habMenu);

            trayMenu.Items.Add(MakeSep());

            winterItem = MakeItem("冬日围巾帽", delegate { cfg.winter = !cfg.winter; SaveConfig(); SendConfigToWeb(); SyncMenuChecks(); });
            trayMenu.Items.Add(winterItem);

            streamingItem = MakeItem("一直敲键盘", delegate { cfg.streaming = !cfg.streaming; SaveConfig(); SendConfigToWeb(); SyncMenuChecks(); });
            trayMenu.Items.Add(streamingItem);

            autoDozeItem = MakeItem("空闲打盹", delegate
            {
                cfg.autoDoze = !cfg.autoDoze;
                if (!cfg.autoDoze && (afkDozing || resumeDozing))
                {
                    string prevMode = resumeDozing ? "resume" : "afk";
                    afkDozing = false;
                    resumeDozing = false;
                    resumeBaselineCaptured = false;
                    SendSystemDoze(false, prevMode);
                }
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            trayMenu.Items.Add(autoDozeItem);

            clickSoundItem = MakeItem("点击音效", delegate
            {
                cfg.clickSound = !cfg.clickSound;
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            trayMenu.Items.Add(clickSoundItem);

            trayMenu.Items.Add(MakeItem("羁绊图鉴", delegate { SendOpenCodex(); }));

            ToolStripMenuItem companionMenu = MakeSubMenu("陪伴功能");
            musicSyncItem = MakeItem("音乐节拍联动", delegate
            {
                cfg.musicSync = !cfg.musicSync;
                SyncAudioTimerState();
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            companionMenu.DropDownItems.Add(musicSyncItem);
            companionMenu.DropDownItems.Add(MakeItem("专注小招牌…", delegate { ShowFocusSignDialog(); }));
            companionMenu.DropDownItems.Add(MakeSep());
            AddBreakItem(companionMenu, "关闭久坐提醒", 0);
            AddBreakItem(companionMenu, "每 25 分钟提醒", 25);
            AddBreakItem(companionMenu, "每 45 分钟提醒", 45);
            AddBreakItem(companionMenu, "每 60 分钟提醒", 60);
            trayMenu.Items.Add(companionMenu);
            trayMenu.Items.Add(MakeSep());

            ToolStripMenuItem winMenu = MakeSubMenu("窗口与偏好");
            autoHideFsItem = MakeItem("全屏自动隐藏", delegate
            {
                cfg.autoHideFullscreen = !cfg.autoHideFullscreen;
                SaveConfig();
                UpdateEffectiveHidden();
                SyncMenuChecks();
            });
            winMenu.DropDownItems.Add(autoHideFsItem);

            batteryMoodItem = MakeItem("电量与充电彩蛋", delegate
            {
                cfg.batteryMood = !cfg.batteryMood;
                SaveConfig();
                SyncMenuChecks();
            });
            winMenu.DropDownItems.Add(batteryMoodItem);
            winMenu.DropDownItems.Add(MakeSep());
            topMostItem = MakeItem("始终置顶", delegate { cfg.topMost = !cfg.topMost; TopMost = cfg.topMost; SaveConfig(); SyncMenuChecks(); });
            winMenu.DropDownItems.Add(topMostItem);

            lockPassItem = MakeItem("锁定穿透", delegate
            {
                cfg.clickThroughLocked = !cfg.clickThroughLocked;
                if (cfg.clickThroughLocked && moveMode) moveMode = false;
                SaveConfig();
                ApplyWindowRegion(true);
                SendConfigToWeb();
                SyncMenuChecks();
            });
            winMenu.DropDownItems.Add(lockPassItem);

            themeLightItem = MakeItem("浅色背景阴影", delegate
            {
                cfg.theme = (cfg.theme == "light") ? "dark" : "light";
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            winMenu.DropDownItems.Add(themeLightItem);
            winMenu.DropDownItems.Add(MakeSep());

            AddOffsetItem(winMenu, "贴底 0px", 0);
            AddOffsetItem(winMenu, "抬高 60px", 60);
            AddOffsetItem(winMenu, "抬高 150px", 150);
            winMenu.DropDownItems.Add(MakeSep());

            AddWidthItem(winMenu, "全屏宽", 0);
            AddWidthItem(winMenu, "宽 960", 960);
            AddWidthItem(winMenu, "中 680", 680);
            AddWidthItem(winMenu, "窄 420", 420);
            winMenu.DropDownItems.Add(MakeSep());

            winMenu.DropDownItems.Add(MakeItem("重置位置", delegate { SnapWindowPosition("reset"); }));

            autoStartItem = MakeItem("开机自启", delegate { ToggleAutoStart(); SyncMenuChecks(); });
            winMenu.DropDownItems.Add(autoStartItem);
            trayMenu.Items.Add(winMenu);

            trayMenu.Items.Add(MakeItem("打开目录", delegate
            {
                try { Process.Start("explorer.exe", baseDir); } catch { }
            }));

            ToolStripMenuItem exitItem = MakeItem("退出", delegate { Application.Exit(); });
            exitItem.Tag = "danger";
            trayMenu.Items.Add(exitItem);

            trayIcon = new NotifyIcon();
            trayIcon.Text = "Prism Pets";
            trayIcon.ContextMenuStrip = trayMenu;
            if (File.Exists(iconPath))
            {
                trayIcon.Icon = new Icon(iconPath);
            }
            else
            {
                trayIcon.Icon = SystemIcons.Application;
            }
            trayIcon.DoubleClick += delegate
            {
                SendDemo("wake");
                SendDemo("theater");
            };
            trayIcon.Visible = true;

            SyncMenuChecks();
        }

        private void AddRosterItem(ToolStripMenuItem parent, string label, string value)
        {
            ToolStripMenuItem item = MakeItem(label, delegate
            {
                cfg.mascot = value;
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            parent.DropDownItems.Add(item);
            rosterItems[value] = item;
        }

        private void AddDemoItem(ToolStripMenuItem parent, string label, string cmd)
        {
            parent.DropDownItems.Add(MakeItem(label, delegate { SendDemo(cmd); }));
        }

        private void AddHabitatItem(ToolStripMenuItem parent, string label, string mode)
        {
            ToolStripMenuItem item = MakeItem(label, delegate
            {
                cfg.habitat = mode;
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            parent.DropDownItems.Add(item);
            habitatItems[mode] = item;
        }

        private void AddOffsetItem(ToolStripMenuItem parent, string label, int px)
        {
            ToolStripMenuItem item = MakeItem(label, delegate
            {
                cfg.customPosition = false;
                cfg.bottomOffset = px;
                SaveConfig();
                ApplyWindowBounds();
                ApplyWindowRegion(true);
                SyncMenuChecks();
                SendBoundsUpdated();
            });
            parent.DropDownItems.Add(item);
            offsetItems[px] = item;
        }

        private void AddWidthItem(ToolStripMenuItem parent, string label, int width)
        {
            ToolStripMenuItem item = MakeItem(label, delegate { SetStageWidth(width); });
            parent.DropDownItems.Add(item);
            widthItems[width] = item;
        }

        private void AddBreakItem(ToolStripMenuItem parent, string label, int minutes)
        {
            ToolStripMenuItem item = MakeItem(label, delegate
            {
                cfg.breakReminderMinutes = minutes;
                activeWorkSeconds = 0;
                breakPromptActive = false;
                SaveConfig();
                SendConfigToWeb();
                SyncMenuChecks();
            });
            parent.DropDownItems.Add(item);
            breakItems[minutes] = item;
        }

        private void SyncMenuChecks()
        {
            if (trayMenu == null) return;
            if (moveModeTopItem != null) moveModeTopItem.Checked = moveMode;
            if (windowPerchItem != null) windowPerchItem.Checked = cfg.windowPerch;
            if (keyboardSyncItem != null) keyboardSyncItem.Checked = cfg.keyboardSync;
            if (bossHideItem != null) bossHideItem.Text = bossHidden ? "显示桌宠  Ctrl+Alt+P" : "隐藏桌宠  Ctrl+Alt+P";
            if (slashAutoRotateItem != null) slashAutoRotateItem.Checked = cfg.slashAutoRotate;
            if (musicSyncItem != null) musicSyncItem.Checked = cfg.musicSync;
            if (autoHideFsItem != null) autoHideFsItem.Checked = cfg.autoHideFullscreen;
            if (batteryMoodItem != null) batteryMoodItem.Checked = cfg.batteryMood;
            foreach (KeyValuePair<string, ToolStripMenuItem> kv in rosterItems)
            {
                kv.Value.Checked = (cfg.mascot == kv.Key);
            }
            foreach (KeyValuePair<string, ToolStripMenuItem> kv in habitatItems)
            {
                kv.Value.Checked = (cfg.habitat == kv.Key);
            }
            foreach (KeyValuePair<int, ToolStripMenuItem> kv in offsetItems)
            {
                kv.Value.Checked = (!cfg.customPosition && cfg.bottomOffset == kv.Key);
            }
            foreach (KeyValuePair<int, ToolStripMenuItem> kv in widthItems)
            {
                kv.Value.Checked = (cfg.windowWidth == kv.Key);
            }
            foreach (KeyValuePair<int, ToolStripMenuItem> kv in breakItems)
            {
                kv.Value.Checked = (cfg.breakReminderMinutes == kv.Key);
            }
            if (winterItem != null) winterItem.Checked = cfg.winter;
            if (streamingItem != null) streamingItem.Checked = cfg.streaming;
            if (autoDozeItem != null) autoDozeItem.Checked = cfg.autoDoze;
            if (clickSoundItem != null) clickSoundItem.Checked = cfg.clickSound;
            if (themeLightItem != null) themeLightItem.Checked = (cfg.theme == "light");
            if (topMostItem != null) topMostItem.Checked = cfg.topMost;
            if (lockPassItem != null) lockPassItem.Checked = cfg.clickThroughLocked;
            if (autoStartItem != null) autoStartItem.Checked = IsAutoStartEnabled();
        }

        private bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RUN_KEY_PATH, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RUN_VALUE_NAME);
                    return val != null && !string.IsNullOrEmpty(Convert.ToString(val));
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleAutoStart()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RUN_KEY_PATH, true))
                {
                    if (key == null) return;
                    if (IsAutoStartEnabled())
                    {
                        key.DeleteValue(RUN_VALUE_NAME, false);
                    }
                    else
                    {
                        key.SetValue(RUN_VALUE_NAME, "\"" + Application.ExecutablePath + "\"");
                    }
                }
            }
            catch
            {
            }
        }

        private AppConfig LoadConfig()
        {
            try
            {
                if (File.Exists(configPath))
                {
                    string text = File.ReadAllText(configPath);
                    AppConfig loaded = json.Deserialize<AppConfig>(text);
                    if (loaded != null) return loaded;
                }
            }
            catch
            {
            }
            return new AppConfig();
        }

        private void SaveConfig()
        {
            try
            {
                File.WriteAllText(configPath, json.Serialize(cfg));
            }
            catch
            {
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            SetKeyboardSyncRegistered(false);
            if (bossHotKeyRegistered && IsHandleCreated)
            {
                try { UnregisterHotKey(Handle, HOTKEY_BOSS_ID); } catch { }
                bossHotKeyRegistered = false;
            }
#if SELFTEST
            if (selfTestTimer != null) selfTestTimer.Stop();
#endif
            if (idleTimer != null)
            {
                idleTimer.Stop();
                idleTimer.Dispose();
                idleTimer = null;
            }
            if (perchTimer != null)
            {
                perchTimer.Stop();
                perchTimer.Dispose();
                perchTimer = null;
            }
            if (audioTimer != null)
            {
                audioTimer.Stop();
                audioTimer.Dispose();
                audioTimer = null;
            }
            if (hitTestTimer != null)
            {
                hitTestTimer.Stop();
                hitTestTimer.Dispose();
                hitTestTimer = null;
            }
            ReleaseAudioMeter();
            if (quickMenu != null)
            {
                try { quickMenu.Dispose(); } catch { }
                quickMenu = null;
            }
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
            }
            if (menuFont != null)
            {
                menuFont.Dispose();
                menuFont = null;
            }
            if (compositionController != null)
            {
                try { compositionController.CursorChanged -= OnCompositionCursorChanged; } catch { }
                try { compositionController.Close(); } catch { }
                compositionController = null;
                coreWebView = null;
            }
            if (rootVisual != null)
            {
                try { Marshal.ReleaseComObject(rootVisual); } catch { }
                rootVisual = null;
            }
            if (dcompTarget != null)
            {
                try { Marshal.ReleaseComObject(dcompTarget); } catch { }
                dcompTarget = null;
            }
            if (dcompDevice != null)
            {
                try { Marshal.ReleaseComObject(dcompDevice); } catch { }
                dcompDevice = null;
            }
        }

        private static string GetString(Dictionary<string, object> d, string key, string fallback)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
            return fallback;
        }

        private static bool GetBool(Dictionary<string, object> d, string key, bool fallback)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToBoolean(v); } catch { }
            }
            return fallback;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt32(v); } catch { }
            }
            return fallback;
        }
    }

    static class Program
    {
        private const int HWND_BROADCAST = 0xFFFF;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        internal static readonly int WM_PRISMPETS_WAKE = RegisterWindowMessage("PrismPetsStandalone_Wake");

        [STAThread]
        static void Main(string[] args)
        {
            bool selfTest = false;
#if SELFTEST
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--self-test", StringComparison.OrdinalIgnoreCase))
                    {
                        selfTest = true;
                    }
                }
            }
#endif

            Mutex mutex = null;
            if (!selfTest)
            {
                bool createdNew;
                mutex = new Mutex(true, @"Local\PrismPetsStandalone_SingleInstance", out createdNew);
                if (!createdNew)
                {
                    if (WM_PRISMPETS_WAKE != 0)
                    {
                        PostMessage((IntPtr)HWND_BROADCAST, WM_PRISMPETS_WAKE, IntPtr.Zero, IntPtr.Zero);
                    }
                    return;
                }
            }

            Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", "0");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PetOverlayForm(selfTest));

            if (mutex != null)
            {
                mutex.ReleaseMutex();
                mutex.Dispose();
            }
        }
    }
}
