using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
namespace ScrcpyManager
{
    internal static class WindowNative
    {
        public const int GWLP_HWNDPARENT = -8;
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WM_SETICON = 0x0080;
        public const int DWMWA_CAPTION_BUTTON_BOUNDS = 5;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_BORDER_COLOR = 34;
        public const int DWMWA_CAPTION_COLOR = 35;
        public const int DWMWA_TEXT_COLOR = 36;
        public const int DWMWA_COLOR_DEFAULT = unchecked((int)0xFFFFFFFF);
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int SW_HIDE = 0;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_SHOW = 5;
        public const int SW_RESTORE = 9;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint WM_KEYDOWN = 0x0100;
        public const uint WM_KEYUP = 0x0101;
        public const uint WM_SYSKEYDOWN = 0x0104;
        public const uint WM_SYSKEYUP = 0x0105;
        public const int VK_MENU = 0x12;
        public const int VK_LBUTTON = 0x01;
        public const int VK_F11 = 0x7A;
        public const int VK_ESCAPE = 0x1B;
        public const int WH_KEYBOARD_LL = 13;
        public const int GWL_STYLE = -16;
        public const long WS_CAPTION = 0x00C00000L;
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE_WIN
        {
            public int cx;
            public int cy;
        }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")]
        public static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);
        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr newValue);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        public static bool IsWindowTopMost(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return false;
            return (GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64() & (long)WS_EX_TOPMOST) != 0L;
        }
        public static bool IsBorderlessWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return false;
            return (GetWindowLongPtr(hWnd, GWL_STYLE).ToInt64() & WS_CAPTION) == 0L;
        }
        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);
        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hWnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE_WIN psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }
        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool SetWindowText(IntPtr hWnd, string text);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT rect, int size);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
        private static int ToColorRef(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }
        /// <summary>
        /// Applies (or resets) the Windows 11 native title-bar colors for one top-level
        /// window. Lights returns to the user's normal accent color; dark uses the
        /// ScrcpyPad night title-bar palette. Unsupported older Windows builds simply
        /// keep their system title bar.
        /// </summary>
        public static bool ApplyWindowTitleBarTheme(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
            ThemePalette palette = AppTheme.For(dark);
            int darkValue = dark ? 1 : 0;
            int hrDark = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkValue, sizeof(int));
            int captionValue = dark ? ToColorRef(palette.TitleBar) : DWMWA_COLOR_DEFAULT;
            int hrCaption = DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionValue, sizeof(int));
            int textValue = dark ? ToColorRef(palette.TitleBarText) : DWMWA_COLOR_DEFAULT;
            int hrText = DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref textValue, sizeof(int));
            int borderValue = dark ? ToColorRef(palette.TitleBar) : DWMWA_COLOR_DEFAULT;
            int hrBorder = DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderValue, sizeof(int));
            return hrDark == 0 || hrCaption == 0 || hrText == 0 || hrBorder == 0;
        }
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint RegisterWindowMessage(string lpString);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern IntPtr SetActiveWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern IntPtr SetFocus(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool PeekMessage(out NativeMessage msg, IntPtr hWnd, uint msgFilterMin, uint msgFilterMax, uint removeMsg);
        [StructLayout(LayoutKind.Sequential)]
        public struct NativeMessage
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }
        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(POINT point);
        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);
        public static bool IsLeftButtonDown()
        {
            return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        }
        public static Point GetCursorPosition()
        {
            POINT point;
            if (GetCursorPos(out point)) return new Point(point.X, point.Y);
            return new Point(-32000, -32000);
        }
        private static IntPtr KeyLParam(int scan, bool extended, bool up)
        {
            uint value = 1u | ((uint)scan << 16);
            if (extended) value |= 1u << 24;
            if (up) value |= (1u << 30) | (1u << 31);
            return new IntPtr(unchecked((int)value));
        }
        /// <summary>
        /// Sends an Alt+key shortcut to a specific scrcpy SDL window without
        /// activating it. scrcpy handles Alt+R / Alt+Left / Alt+Right as
        /// device rotation / client display rotation respectively.
        /// </summary>
        public static bool SendScrcpyAltShortcut(IntPtr hwnd, int vk, int scan, bool extended)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
            bool ok = PostMessage(hwnd, WM_KEYDOWN, new IntPtr(VK_MENU), KeyLParam(0x38, false, false));
            ok &= PostMessage(hwnd, WM_KEYDOWN, new IntPtr(vk), KeyLParam(scan, extended, false));
            ok &= PostMessage(hwnd, WM_KEYUP, new IntPtr(vk), KeyLParam(scan, extended, true));
            ok &= PostMessage(hwnd, WM_KEYUP, new IntPtr(VK_MENU), KeyLParam(0x38, false, true));
            return ok;
        }
        /// <summary>
        /// Sends F11 to the scrcpy SDL window to leave its borderless fullscreen
        /// mode (the same key scrcpy handles for toggling fullscreen).
        /// </summary>
        public static bool SendScrcpyF11(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
            bool ok = PostMessage(hwnd, WM_KEYDOWN, new IntPtr(VK_F11), KeyLParam(0x57, false, false));
            System.Threading.Thread.Sleep(35);
            ok &= PostMessage(hwnd, WM_KEYUP, new IntPtr(VK_F11), KeyLParam(0x57, false, true));
            return ok;
        }
        /// <summary>
        /// Bring an existing scrcpy window to the foreground even when ScrcpyPad
        /// itself is a background process (for example when the request came from
        /// the tablet). SetForegroundWindow alone is often rejected by Windows'
        /// foreground lock, so first raise the window to the top of the Z-order;
        /// for non-pinned windows a quick topmost/non-topmost flip keeps it above
        /// the previously foreground window. If the window is already topmost
        /// (Always-on-top or scrcpy fullscreen), leave it topmost.
        /// </summary>
        public static bool ForceActivateWindow(IntPtr hwnd, out string diagnostics)
        {
            diagnostics = "";
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
            // The WinForms UI thread may already have input-queue attachments
            // (Accessibility/IME/etc.), in which case AttachThreadInput to the
            // foreground app's thread returns false. A fresh worker thread has
            // no such baggage and can attach to both queues, as verified on this
            // machine where Chrome was foreground before the tablet request.
            ActivationOutcome outcome = new ActivationOutcome();
            System.Threading.Thread worker = new System.Threading.Thread(delegate()
            {
                outcome.ok = ForceActivateWindowWorker(hwnd, out outcome.diagnostics);
            });
            worker.IsBackground = true;
            worker.Start();
            if (!worker.Join(900))
            {
                diagnostics = "worker timeout";
                return false;
            }
            diagnostics = outcome.diagnostics;
            return outcome.ok;
        }
        private sealed class ActivationOutcome
        {
            public bool ok;
            public string diagnostics = "";
        }
        private static bool ForceActivateWindowWorker(IntPtr hwnd, out string diagnostics)
        {
            diagnostics = "";
            // A fresh worker thread has no message queue yet. AttachThreadInput
            // needs one on the calling thread; otherwise the attach to the
            // foreground thread fails even though attaching to the target succeeds
            // (observed as attachFg=False, attachTarget=True on this machine).
            NativeMessage queueSeed;
            PeekMessage(out queueSeed, IntPtr.Zero, 0, 0, 0);
            bool wasTopMost = IsWindowTopMost(hwnd);
            if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
            else ShowWindow(hwnd, SW_SHOW);
            IntPtr foreground = GetForegroundWindow();
            uint foregroundPid;
            uint foregroundThread = foreground == IntPtr.Zero ? 0 : GetWindowThreadProcessId(foreground, out foregroundPid);
            uint targetPid;
            uint targetThread = GetWindowThreadProcessId(hwnd, out targetPid);
            uint currentThread = GetCurrentThreadId();
            bool attachedForeground = false;
            bool attachedTarget = false;
            bool foregroundOk = false;
            IntPtr activeResult = IntPtr.Zero;
            IntPtr focusResult = IntPtr.Zero;
            IntPtr foregroundAfter = IntPtr.Zero;
            try
            {
                if (foregroundThread != 0 && foregroundThread != currentThread)
                    attachedForeground = AttachThreadInput(currentThread, foregroundThread, true);
                if (targetThread != 0 && targetThread != currentThread && targetThread != foregroundThread)
                    attachedTarget = AttachThreadInput(currentThread, targetThread, true);
                BringWindowToTop(hwnd);
                foregroundOk = SetForegroundWindow(hwnd);
                focusResult = SetFocus(hwnd);
                activeResult = SetActiveWindow(hwnd);
                foregroundAfter = GetForegroundWindow();
                diagnostics = string.Format("hwnd={0} wasTopMost={1} fgThread={2} targetThread={3} currentThread={4} attachFg={5} attachTarget={6} setForeground={7} setActive={8} setFocus={9} fgAfter={10}",
                    hwnd.ToInt64(), wasTopMost, foregroundThread, targetThread, currentThread, attachedForeground, attachedTarget, foregroundOk, activeResult.ToInt64(), focusResult.ToInt64(), foregroundAfter.ToInt64());
                bool activated = foregroundOk || foregroundAfter == hwnd;
                if (!activated)
                {
                    // Visual fallback: even if Windows rejects keyboard focus,
                    // leave the window above other normal windows. Only the
                    // non-topmost case needs the temporary topmost flip.
                    SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    if (!wasTopMost)
                    {
                        SetWindowPos(hwnd, new IntPtr(-2), 0, 0, 0, 0,
                            SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    }
                    BringWindowToTop(hwnd);
                    diagnostics += " fallback=topOfZOrder";
                }
                return activated;
            }
            catch (Exception ex)
            {
                diagnostics = "exception=" + ex.Message;
                return false;
            }
            finally
            {
                if (attachedTarget) AttachThreadInput(currentThread, targetThread, false);
                if (attachedForeground) AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }
    internal static class OverlayDrawing
    {
        public static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0.1f || rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            float maxR = Math.Min(rect.Width, rect.Height) / 2f;
            if (radius > maxR) radius = maxR;
            float diameter = radius * 2f;
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180f, 90f);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270f, 90f);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }
    }
    public static class WindowCapture
    {
        public static Rectangle GetClientScreenRect(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return Rectangle.Empty;
            WindowNative.RECT client;
            if (!WindowNative.GetClientRect(hwnd, out client)) return Rectangle.Empty;
            WindowNative.POINT origin = new WindowNative.POINT();
            origin.X = 0;
            origin.Y = 0;
            if (!WindowNative.ClientToScreen(hwnd, ref origin)) return Rectangle.Empty;
            return new Rectangle(origin.X, origin.Y, client.Right - client.Left, client.Bottom - client.Top);
        }
        public static bool CaptureClient(IntPtr hwnd, string filePath)
        {
            WindowNative.RECT client;
            if (WindowNative.GetClientRect(hwnd, out client))
            {
                int width = client.Right - client.Left;
                int height = client.Bottom - client.Top;
                if (width > 0 && height > 0)
                {
                    using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
                    {
                        bool printed;
                        using (Graphics g = Graphics.FromImage(bitmap))
                        {
                            IntPtr hdc = g.GetHdc();
                            try
                            {
                                // PW_CLIENTONLY | PW_RENDERFULLCONTENT: direct, occlusion-safe
                                // capture of the scrcpy window's client area (excludes overlays).
                                printed = WindowNative.PrintWindow(hwnd, hdc, 3u);
                            }
                            finally
                            {
                                g.ReleaseHdc(hdc);
                            }
                        }
                        if (printed)
                        {
                            bitmap.Save(filePath, ImageFormat.Png);
                            return true;
                        }
                    }
                }
            }
            // Fallback for windows which cannot be captured by PrintWindow.
            Rectangle rect = GetClientScreenRect(hwnd);
            if (rect.Width <= 0 || rect.Height <= 0) return false;
            using (Bitmap bitmap = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.CopyFromScreen(rect.Location, Point.Empty, rect.Size, CopyPixelOperation.SourceCopy);
                }
                bitmap.Save(filePath, ImageFormat.Png);
            }
            return true;
        }
        public static IntPtr CreateIconHandle(string iconFile, int size)
        {
            try
            {
                if (string.IsNullOrEmpty(iconFile) || !File.Exists(iconFile)) return IntPtr.Zero;
                byte[] bytes = File.ReadAllBytes(iconFile);
                using (MemoryStream stream = new MemoryStream(bytes))
                using (Image source = Image.FromStream(stream))
                using (Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.DrawImage(source, new Rectangle(0, 0, size, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
                    }
                    return bitmap.GetHicon();
                }
            }
            catch
            {
                return IntPtr.Zero;
            }
        }
    }
    public class WindowOverlayState
    {
        public IntPtr Hwnd;
        public IntPtr SmallIcon;
        public IntPtr BigIcon;
        public bool IconApplied;
        public bool TitleBarThemeApplied;
        public bool TitleBarThemeDark;
        public SideToolStripForm SideBar;
        public NavBarOverlayForm NavBar;
        public Rectangle SideBarRect;
        public Rectangle NavRect;
        public bool SideBarShown;
        public bool SideBarCustomOffsetSet;
        public bool SideBarDockLeft;
        public int SideBarOffsetY;
        public Rectangle LastClientRect;
        public TopSeamCoverForm TopSeamCover;
        public Rectangle TopSeamRect;
        public bool TopSeamShown;
        public bool NavShown;
        public bool ScreenshotBusy;
        public DockEdge DockEdge;
        public DockPhase DockPhase;
        public Rectangle DockShownRect;
        public Rectangle DockHiddenRect;
        public Rectangle DockWorkArea;
        public Rectangle DockHandleRect;
        public Rectangle DockAnimFrom;
        public Rectangle DockAnimTo;
        public int DockAnimStartTick;
        public DockHandleForm DockHandle;
        public bool DockHandleShown;
        public bool DockPrevLeftDown;
        public bool DockDragMoved;
        public bool DockCandidateValid;
        public DockEdge DockCandidateEdge;
        public Rectangle DockCandidateRect;
        public int DockCandidateTick;
        public bool DockPointerOutside;
        public int DockOutsideSinceTick;
        public int DockLastRotateTick;
        public Rectangle DockPressRect;
        public Rectangle DockIdleRect;
        public Point DockPressCursor;
        public bool DockPointerMoved;
        public bool DockHideForeground;
        public bool FullscreenActive;
        public bool FullscreenWasTopmost;
        public bool LastKnownTopMost;
        public bool FullscreenRestoreTopMost;
        public int FullscreenRestoreUntilTick;
        public bool AppAutoLandscapeAttempted;
        public bool AppOrientationSavePending;
        public bool AppOrientationSaveLandscape;
        public int AppOrientationSaveSinceTick;
        public int AppOrientationSaveStableTicks;
    }
    public enum TitleBarGlyph
    {
        Pin,
        Rotate,
        Screenshot,
        VolumeDown,
        VolumeUp,
        ScreenPower
    }
    public enum DockEdge
    {
        None,
        Left,
        Right,
        Top
    }
    public enum DockPhase
    {
        Normal,
        Shown,
        Hiding,
        Hidden,
        Showing
    }
    public class TitleBarButtonForm : Form
    {
        private bool _hover;
        private bool _pressed;
        private bool _active;
        private bool _darkTheme;
        private TitleBarGlyph _glyph;
        private readonly ToolTip _tip;
        private int _placedX;
        private int _placedY;
        private int _placedWidth;
        private int _placedHeight;
        public event EventHandler ButtonClicked;
        public TitleBarButtonForm(TitleBarGlyph glyph)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            _glyph = glyph;
            Text = GlyphTitle(glyph);
            BackColor = Color.Black;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            AccessibleName = GlyphAccessible(glyph);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _tip = new ToolTip();
            _tip.SetToolTip(this, GlyphTip(glyph));
        }
        private static string GlyphTitle(TitleBarGlyph glyph)
        {
            switch (glyph)
            {
                case TitleBarGlyph.Pin: return "置顶";
                case TitleBarGlyph.Rotate: return "横竖屏";
                case TitleBarGlyph.VolumeDown: return "音量-";
                case TitleBarGlyph.VolumeUp: return "音量+";
                case TitleBarGlyph.ScreenPower: return "屏幕开关";
                default: return "截图";
            }
        }
        private static string GlyphAccessible(TitleBarGlyph glyph)
        {
            switch (glyph)
            {
                case TitleBarGlyph.Pin: return "始终显示在最上层";
                case TitleBarGlyph.Rotate: return "切换横屏竖屏";
                case TitleBarGlyph.VolumeDown: return "音量-";
                case TitleBarGlyph.VolumeUp: return "音量+";
                case TitleBarGlyph.ScreenPower: return "屏幕开关";
                default: return "投屏窗口截图";
            }
        }
        private static string GlyphTip(TitleBarGlyph glyph)
        {
            switch (glyph)
            {
                case TitleBarGlyph.Pin: return "始终显示在最上层";
                case TitleBarGlyph.Rotate: return "切换横屏/竖屏";
                case TitleBarGlyph.VolumeDown: return "降低设备音量";
                case TitleBarGlyph.VolumeUp: return "提高设备音量";
                case TitleBarGlyph.ScreenPower: return "切换设备屏幕亮灭（仅控制设备屏幕）";
                default: return "截图：保存当前投屏窗口画面";
            }
        }
        public TitleBarGlyph Glyph
        {
            get { return _glyph; }
            set
            {
                _glyph = value;
                Render();
            }
        }
        public bool Active
        {
            get { return _active; }
            set
            {
                if (_active != value)
                {
                    _active = value;
                    Render();
                }
            }
        }
        public bool DarkTheme
        {
            get { return _darkTheme; }
            set
            {
                if (_darkTheme != value)
                {
                    _darkTheme = value;
                    Render();
                }
            }
        }
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WindowNative.WS_EX_NOACTIVATE | WindowNative.WS_EX_TOOLWINDOW | WindowNative.WS_EX_LAYERED;
                return cp;
            }
        }
        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Render();
            base.OnMouseEnter(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Render();
            base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Render();
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            bool inside = ClientRectangle.Contains(e.Location);
            _pressed = false;
            Render();
            if (!inside) return;
            EventHandler handler = ButtonClicked;
            if (handler != null) handler(this, EventArgs.Empty);
        }
        public void Place(int x, int y, int width, int height)
        {
            _placedX = x;
            _placedY = y;
            _placedWidth = Math.Max(1, width);
            _placedHeight = Math.Max(1, height);
            if (!IsHandleCreated)
            {
                IntPtr created = Handle;
            }
            Render();
        }
        private void Render()
        {
            if (!IsHandleCreated || _placedWidth <= 0 || _placedHeight <= 0) return;
            int width = _placedWidth;
            int height = _placedHeight;
            using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.FromArgb(0, 0, 0, 0));
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    if (_hover || _active)
                    {
                        Color fill;
                        if (_darkTheme)
                        {
                            if (_active)
                            {
                                fill = _pressed ? Color.FromArgb(43, 74, 120)
                                    : (_hover ? Color.FromArgb(36, 65, 107) : Color.FromArgb(30, 52, 85));
                            }
                            else
                            {
                                fill = _pressed ? Color.FromArgb(42, 54, 72) : Color.FromArgb(34, 46, 64);
                            }
                        }
                        else
                        {
                            if (_active)
                            {
                                fill = _pressed ? Color.FromArgb(194, 216, 250)
                                    : (_hover ? Color.FromArgb(208, 226, 253) : Color.FromArgb(220, 233, 254));
                            }
                            else
                            {
                                fill = _pressed ? Color.FromArgb(215, 220, 228) : Color.FromArgb(232, 234, 238);
                            }
                        }
                        using (GraphicsPath background = OverlayDrawing.Rounded(new RectangleF(2f, 2.5f, width - 4f, height - 5f), 4f))
                        using (SolidBrush brush = new SolidBrush(fill))
                        {
                            g.FillPath(brush, background);
                        }
                    }
                    Color ink;
                    if (_darkTheme)
                    {
                        ink = _active ? Color.FromArgb(125, 183, 255)
                            : (_pressed ? Color.FromArgb(255, 255, 255) : Color.FromArgb(241, 245, 251));
                    }
                    else
                    {
                        ink = _active ? Color.FromArgb(37, 99, 235)
                            : (_pressed ? Color.FromArgb(16, 16, 16) : Color.FromArgb(32, 32, 32));
                    }
                    float cx = width / 2f;
                    float cy = height / 2f;
                    if (_glyph == TitleBarGlyph.Pin) DrawPin(g, cx, cy, ink);
                    else if (_glyph == TitleBarGlyph.Rotate) DrawRotate(g, cx, cy, ink);
                    else if (_glyph == TitleBarGlyph.VolumeDown) DrawVolumeSpeaker(g, cx, cy, ink, false);
                    else if (_glyph == TitleBarGlyph.VolumeUp) DrawVolumeSpeaker(g, cx, cy, ink, true);
                    else if (_glyph == TitleBarGlyph.ScreenPower) DrawPowerGlyph(g, cx, cy, ink);
                    else DrawScreenshot(g, cx, cy, ink);
                }
                PushLayered(bitmap);
            }
        }
        private void PushLayered(Bitmap bitmap)
        {
            int w = bitmap.Width;
            int h = bitmap.Height;
            byte[] premul = new byte[w * h * 4];
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, premul, 0, premul.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            // Layered windows with alpha=0 pixels pass mouse clicks through; raise only
            // fully transparent pixels to alpha=1 (premultiplied RGB stays 0, so they are
            // still visually invisible) without disturbing anti-aliased edge pixels.
            for (int i = 3; i < premul.Length; i += 4)
            {
                if (premul[i] == 0) premul[i] = 1;
            }
            IntPtr hdcScreen = WindowNative.GetDC(IntPtr.Zero);
            IntPtr hdcMem = WindowNative.CreateCompatibleDC(hdcScreen);
            WindowNative.BITMAPINFOHEADER bmi = new WindowNative.BITMAPINFOHEADER();
            bmi.biSize = 40;
            bmi.biWidth = w;
            bmi.biHeight = -h;
            bmi.biPlanes = 1;
            bmi.biBitCount = 32;
            bmi.biCompression = 0;
            IntPtr bitsPtr;
            IntPtr hBitmap = WindowNative.CreateDIBSection(hdcMem, ref bmi, 0, out bitsPtr, IntPtr.Zero, 0);
            IntPtr oldBitmap = IntPtr.Zero;
            try
            {
                if (hBitmap == IntPtr.Zero || bitsPtr == IntPtr.Zero) return;
                System.Runtime.InteropServices.Marshal.Copy(premul, 0, bitsPtr, premul.Length);
                oldBitmap = WindowNative.SelectObject(hdcMem, hBitmap);
                WindowNative.POINT dst = new WindowNative.POINT();
                dst.X = _placedX;
                dst.Y = _placedY;
                WindowNative.SIZE_WIN size = new WindowNative.SIZE_WIN();
                size.cx = w;
                size.cy = h;
                WindowNative.POINT src = new WindowNative.POINT();
                WindowNative.BLENDFUNCTION blend = new WindowNative.BLENDFUNCTION();
                blend.BlendOp = 0;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = 1;
                WindowNative.UpdateLayeredWindow(Handle, hdcScreen, ref dst, ref size, hdcMem, ref src, 0, ref blend, 2);
            }
            finally
            {
                WindowNative.SelectObject(hdcMem, oldBitmap);
                WindowNative.DeleteObject(hBitmap);
                WindowNative.DeleteDC(hdcMem);
                WindowNative.ReleaseDC(IntPtr.Zero, hdcScreen);
            }
            WindowNative.ShowWindow(Handle, WindowNative.SW_SHOWNOACTIVATE);
            // Z-order relative to the owner scrcpy window is maintained centrally in
            // MainForm.UpdateSessionOverlays; never pass owner as hWndInsertAfter here
            // (that would place this window BELOW the scrcpy window and hide it).
        }
        internal static void DrawVolumeSpeaker(Graphics g, float cx, float cy, Color ink, bool plus)
        {
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = new Pen(ink, 1.55f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    using (GraphicsPath cone = new GraphicsPath())
                    {
                        cone.AddLines(new PointF[]
                        {
                            new PointF(cx - 8.0f, cy - 2.7f),
                            new PointF(cx - 4.8f, cy - 2.7f),
                            new PointF(cx - 0.8f, cy - 6.5f),
                            new PointF(cx - 0.8f, cy + 6.5f),
                            new PointF(cx - 4.8f, cy + 2.7f),
                            new PointF(cx - 8.0f, cy + 2.7f)
                        });
                        cone.CloseFigure();
                        g.DrawPath(pen, cone);
                    }
                    g.DrawLine(pen, cx + 1.7f, cy, cx + 6.9f, cy);
                    if (plus) g.DrawLine(pen, cx + 4.3f, cy - 2.6f, cx + 4.3f, cy + 2.6f);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
        internal static void DrawPowerGlyph(Graphics g, float cx, float cy, Color ink)
        {
            GraphicsState state = g.Save();
            try
            {
                using (Pen pen = new Pen(ink, 1.55f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, cx - 6.2f, cy - 5.2f, 12.4f, 12.4f, -50f, 280f);
                    g.DrawLine(pen, cx, cy - 7.8f, cx, cy - 0.2f);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
        internal static void DrawPin(Graphics g, float cx, float cy, Color ink)
        {
            GraphicsState state = g.Save();
            try
            {
                using (Pen pen = new Pen(ink, 1.55f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    using (GraphicsPath cap = OverlayDrawing.Rounded(new RectangleF(cx - 5.8f, cy - 7.0f, 11.6f, 2.6f), 1.2f))
                    {
                        g.DrawPath(pen, cap);
                    }
                    using (GraphicsPath body = new GraphicsPath())
                    {
                        body.AddLines(new PointF[]
                        {
                            new PointF(cx - 3.8f, cy - 4.4f),
                            new PointF(cx + 3.8f, cy - 4.4f),
                            new PointF(cx + 2.8f, cy + 1.6f),
                            new PointF(cx - 2.8f, cy + 1.6f)
                        });
                        body.CloseFigure();
                        g.DrawPath(pen, body);
                    }
                    g.DrawLine(pen, cx, cy + 1.5f, cx, cy + 7.4f);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
        internal static void DrawScreenshot(Graphics g, float cx, float cy, Color ink)
        {
            GraphicsState state = g.Save();
            try
            {
                using (Pen pen = new Pen(ink, 1.55f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    PointF[][] corners = new PointF[][]
                    {
                        new PointF[] { new PointF(cx - 7.2f, cy - 3.4f), new PointF(cx - 7.2f, cy - 7.2f), new PointF(cx - 3.4f, cy - 7.2f) },
                        new PointF[] { new PointF(cx + 3.4f, cy - 7.2f), new PointF(cx + 7.2f, cy - 7.2f), new PointF(cx + 7.2f, cy - 3.4f) },
                        new PointF[] { new PointF(cx + 7.2f, cy + 3.4f), new PointF(cx + 7.2f, cy + 7.2f), new PointF(cx + 3.4f, cy + 7.2f) },
                        new PointF[] { new PointF(cx - 3.4f, cy + 7.2f), new PointF(cx - 7.2f, cy + 7.2f), new PointF(cx - 7.2f, cy + 3.4f) }
                    };
                    foreach (PointF[] corner in corners) g.DrawLines(pen, corner);
                    using (SolidBrush dot = new SolidBrush(ink))
                        g.FillEllipse(dot, cx - 1.45f, cy - 1.45f, 2.9f, 2.9f);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
        internal static void DrawRotate(Graphics g, float cx, float cy, Color ink)
        {
            GraphicsState state = g.Save();
            try
            {
                const float radius = 6.2f;
                float startAngle = 35f;
                float sweepAngle = 285f;
                float endAngle = startAngle + sweepAngle;
                using (Pen pen = new Pen(ink, 1.55f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawArc(pen, cx - radius, cy - radius, radius * 2f, radius * 2f, startAngle, sweepAngle);
                    double a = endAngle * Math.PI / 180.0;
                    float ex = cx + (float)(Math.Cos(a) * radius);
                    float ey = cy + (float)(Math.Sin(a) * radius);
                    double dir = (endAngle + 90.0) * Math.PI / 180.0;
                    const float wing = 4.0f;
                    const double spread = 0.62;
                    g.DrawLine(pen, ex, ey, ex - (float)(Math.Cos(dir - spread) * wing), ey - (float)(Math.Sin(dir - spread) * wing));
                    g.DrawLine(pen, ex, ey, ex - (float)(Math.Cos(dir + spread) * wing), ey - (float)(Math.Sin(dir + spread) * wing));
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
    }
    public enum NavAction
    {
        Back,
        Home,
        Recents
    }
    public class DockHandleForm : Form
    {
        public DockHandleForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(128, 128, 128);
            Opacity = 0.9;
            TabStop = false;
            Text = "贴边把手";
            AccessibleName = "贴边隐藏的投屏窗口把手，鼠标移到这里可唤出";
        }
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WindowNative.WS_EX_NOACTIVATE | WindowNative.WS_EX_TOOLWINDOW | WindowNative.WS_EX_LAYERED;
                return cp;
            }
        }
    }
    public class NavGlyphButton : Button
    {
        private NavAction _action;
        private bool _hover;
        private bool _pressed;
        private bool _lightStyle;
        public NavAction Action
        {
            get { return _action; }
            set
            {
                _action = value;
                AccessibleName = value == NavAction.Back ? "返回" : (value == NavAction.Home ? "主页" : "多任务");
                Invalidate();
            }
        }
        public NavGlyphButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Color.FromArgb(22, 29, 43);
            TabStop = false;
            Cursor = Cursors.Hand;
            Text = "";
        }
        public bool LightStyle
        {
            get { return _lightStyle; }
            set
            {
                _lightStyle = value;
                BackColor = value ? Color.FromArgb(243, 243, 243) : Color.FromArgb(22, 29, 43);
                Invalidate();
            }
        }
        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush barBrush = new SolidBrush(BackColor)) g.FillRectangle(barBrush, ClientRectangle);
            if (_pressed || _hover)
            {
                Color background;
                if (_lightStyle) background = _pressed ? Color.FromArgb(215, 220, 228) : Color.FromArgb(232, 235, 240);
                else background = _pressed ? Color.FromArgb(48, 61, 83) : Color.FromArgb(35, 47, 67);
                using (GraphicsPath hoverPath = OverlayDrawing.Rounded(new RectangleF(1.5f, 1.5f, ClientSize.Width - 3f, ClientSize.Height - 3f), 6f))
                using (SolidBrush brush = new SolidBrush(background))
                {
                    g.FillPath(brush, hoverPath);
                }
            }
            Color ink;
            if (_lightStyle) ink = (_hover || _pressed) ? Color.FromArgb(32, 32, 32) : Color.FromArgb(76, 76, 76);
            else ink = (_hover || _pressed) ? Color.FromArgb(125, 211, 252) : Color.FromArgb(237, 242, 250);
            float cx = ClientSize.Width / 2f;
            float cy = ClientSize.Height / 2f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Bar and hit targets were reduced together; scale the vector glyphs
            // around the button center so the icons do not look oversized inside them.
            const float glyphScale = 0.8f;
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(glyphScale, glyphScale);
            g.TranslateTransform(-cx, -cy);
            using (Pen pen = new Pen(ink, _lightStyle ? 1.8f : 2.2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (_action == NavAction.Back)
                {
                    if (_lightStyle)
                    {
                        // OPPO-style rounded outline left triangle for the app back bar.
                        using (GraphicsPath triangle = new GraphicsPath())
                        {
                            triangle.AddLines(new PointF[]
                            {
                                new PointF(cx + 6f, cy - 7.5f),
                                new PointF(cx - 6f, cy),
                                new PointF(cx + 6f, cy + 7.5f)
                            });
                            triangle.CloseFigure();
                            g.DrawPath(pen, triangle);
                        }
                    }
                    else
                    {
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(cx + 5f, cy - 8f),
                            new PointF(cx - 4f, cy),
                            new PointF(cx + 5f, cy + 8f)
                        });
                    }
                }
                else if (_action == NavAction.Home)
                {
                    g.DrawEllipse(pen, cx - 8.5f, cy - 8.5f, 17f, 17f);
                }
                else
                {
                    using (GraphicsPath back = OverlayDrawing.Rounded(new RectangleF(cx - 1.5f, cy - 9f, 11f, 11f), 2.6f))
                    using (GraphicsPath front = OverlayDrawing.Rounded(new RectangleF(cx - 8.5f, cy - 2.5f, 11f, 11f), 2.6f))
                    {
                        g.DrawPath(pen, back);
                        g.DrawPath(pen, front);
                    }
                }
            }
        }
    }
    public class NavBarOverlayForm : Form
    {
        private readonly NavGlyphButton _back;
        private readonly NavGlyphButton _home;
        private readonly NavGlyphButton _recents;
        private readonly ToolTip _tip;
        private readonly bool _backOnly;
        private bool _darkTheme;
        private int _contentOverlapTop;
        private bool _roundedBottom = true;
        public NavBarOverlayForm(Action<NavAction> onAction, bool backOnly, bool darkMode)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            Text = "导航栏";
            AutoScaleMode = AutoScaleMode.None;
            _backOnly = backOnly;
            _contentOverlapTop = backOnly ? 8 : 0;
            BackColor = Color.FromArgb(243, 243, 243);
            Padding = new Padding(0, 1, 0, 0);
            DoubleBuffered = true;
            AccessibleName = backOnly ? "应用返回栏" : "整机导航栏";
            _back = new NavGlyphButton();
            _back.Action = NavAction.Back;
            _back.Click += delegate { if (onAction != null) onAction(NavAction.Back); };
            _tip = new ToolTip();
            _tip.SetToolTip(_back, "返回");
            if (!backOnly)
            {
                _home = new NavGlyphButton();
                _home.Action = NavAction.Home;
                _recents = new NavGlyphButton();
                _recents.Action = NavAction.Recents;
                _home.Click += delegate { if (onAction != null) onAction(NavAction.Home); };
                _recents.Click += delegate { if (onAction != null) onAction(NavAction.Recents); };
                // Visual and tab order: left = Recents, middle = Home, right = Back.
                Controls.Add(_recents);
                Controls.Add(_home);
                _tip.SetToolTip(_home, "主页");
                _tip.SetToolTip(_recents, "多任务");
            }
            Controls.Add(_back);
            LayoutButtons();
            ApplyTheme(darkMode);
        }
        public void ApplyTheme(bool darkMode)
        {
            _darkTheme = darkMode;
            BackColor = darkMode ? Color.FromArgb(22, 29, 43) : Color.FromArgb(243, 243, 243);
            if (_back != null) _back.LightStyle = !darkMode;
            if (_home != null) _home.LightStyle = !darkMode;
            if (_recents != null) _recents.LightStyle = !darkMode;
            Invalidate(true);
        }
        /// <summary>Height of the bar's top edge which overlaps rounded window content (0 when the bar is fully outside the picture).</summary>
        public int ContentOverlapTop
        {
            get { return _contentOverlapTop; }
        }
        public void SetContentOverlapTop(int overlapPx)
        {
            int wanted = Math.Max(0, overlapPx);
            if (_contentOverlapTop == wanted) return;
            _contentOverlapTop = wanted;
            LayoutButtons();
            Invalidate();
        }
        public bool RoundedBottom
        {
            get { return _roundedBottom; }
            set { if (_roundedBottom != value) { _roundedBottom = value; UpdateRoundedRegion(); } }
        }
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WindowNative.WS_EX_NOACTIVATE | WindowNative.WS_EX_TOOLWINDOW;
                return cp;
            }
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutButtons();
            UpdateRoundedRegion();
        }
        private void UpdateRoundedRegion()
        {
            if (_roundedBottom && ClientSize.Width > 8 && ClientSize.Height > 8)
            {
                int width = ClientSize.Width;
                int height = ClientSize.Height;
                int radius = 8;
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddLine(0, 0, width, 0);
                    path.AddLine(width, 0, width, height - radius);
                    path.AddArc(width - radius * 2, height - radius * 2, radius * 2, radius * 2, 0f, 90f);
                    path.AddLine(width - radius, height, radius, height);
                    path.AddArc(0, height - radius * 2, radius * 2, radius * 2, 90f, 90f);
                    path.AddLine(0, height - radius, 0, 0);
                    path.CloseFigure();
                    Region = new Region(path);
                }
            }
            else
            {
                Region = null;
            }
        }
        private void LayoutButtons()
        {
            if (_back == null) return;
            int width = ClientSize.Width;
            int height = ClientSize.Height;
            // Compact, centered group close together for easy mouse reach (not stretched across the bar).
            const int buttonWidth = 52;
            const int buttonHeight = 28;
            const int gap = 4;
            int groupWidth = buttonWidth * 3 + gap * 2;
            int startX = Math.Max(0, (width - groupWidth) / 2);
            // Center inside the full bar height. The top overlap strip only hides the
            // window's rounded-corner seam; subtracting it from centering height used to
            // push the icons 4px below the bar's vertical center in windowed mode.
            int top = Math.Max(0, (height - buttonHeight) / 2);
            if (_home == null || _recents == null)
            {
                _back.SetBounds(Math.Max(0, (width - buttonWidth) / 2), top, buttonWidth, buttonHeight);
                return;
            }
            _recents.SetBounds(startX, top, buttonWidth, buttonHeight);
            _home.SetBounds(startX + buttonWidth + gap, top, buttonWidth, buttonHeight);
            _back.SetBounds(startX + (buttonWidth + gap) * 2, top, buttonWidth, buttonHeight);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (SolidBrush brush = new SolidBrush(BackColor)) e.Graphics.FillRectangle(brush, ClientRectangle);
        }
    }
    /// <summary>1px strip painted in caption background color over the 1px non-client border seam at the top of video content.</summary>
    public class TopSeamCoverForm : Form
    {
        public TopSeamCoverForm(Color color)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            Size = new Size(200, 1);
            BackColor = color;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            Text = "";
        }
        public void ApplyColor(Color color)
        {
            if (BackColor != color) { BackColor = color; Invalidate(); }
        }
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WindowNative.WS_EX_NOACTIVATE | WindowNative.WS_EX_TOOLWINDOW;
                return cp;
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, e.ClipRectangle);
        }
    }
    public class ToastForm : Form
    {
        private readonly Label _label;
        private readonly Timer _hideTimer;
        private bool _darkTheme;
        public ToastForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            Text = "截图提示";
            BackColor = Color.FromArgb(30, 41, 59);
            Padding = new Padding(16, 8, 16, 8);
            DoubleBuffered = true;
            TopMost = true;
            _label = new Label();
            _label.AutoSize = false;
            _label.Dock = DockStyle.Fill;
            _label.BackColor = Color.Transparent;
            _label.ForeColor = Color.FromArgb(248, 250, 252);
            _label.Font = new Font("Microsoft YaHei UI", 9.5F);
            _label.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(_label);
            _hideTimer = new Timer();
            _hideTimer.Interval = 2200;
            _hideTimer.Tick += delegate { _hideTimer.Stop(); Hide(); };
        }
        public void ApplyTheme(bool darkMode)
        {
            _darkTheme = darkMode;
            BackColor = darkMode ? Color.FromArgb(22, 30, 44) : Color.FromArgb(30, 41, 59);
            _label.ForeColor = Color.FromArgb(248, 250, 252);
            Invalidate(true);
        }
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WindowNative.WS_EX_NOACTIVATE | WindowNative.WS_EX_TOOLWINDOW;
                return cp;
            }
        }
        public void ShowToast(string text, int centerX, int bottomY, IntPtr owner)
        {
            _label.Text = text;
            Size measured = TextRenderer.MeasureText(text, _label.Font);
            int width = Math.Max(220, Math.Min(620, measured.Width + 44));
            int height = measured.Height + 24;
            this.Size = new Size(width, height);
            int x = centerX - width / 2;
            int y = bottomY - height;
            IntPtr handle = this.Handle;
            if (!Visible) Show();
            WindowNative.SetWindowPos(handle, new IntPtr(-1), x, y, width, height, WindowNative.SWP_NOACTIVATE | WindowNative.SWP_SHOWWINDOW);
            Invalidate();
            _hideTimer.Stop();
            _hideTimer.Start();
        }
    }

    /// <summary>
    /// Vertical pill toolbar attached to the right side of a scrcpy window. Holds the six
    /// mirror utility buttons in equal, evenly spaced slots without touching the title bar.
    /// </summary>
    public class SideToolStripForm : Form
    {
        public const int BarWidth = 44;
        public const int HandleHeight = 24;
        public const int ButtonSlotHeight = 40;
        private const int PadVertical = 7;
        public static readonly int DefaultBarHeight = HandleHeight + 6 * ButtonSlotHeight + PadVertical;
        public event Action<Point> HandleDragged;
        public Func<Point, Point> ConstrainDragPosition;

        private readonly SideToolItemButton _pin;
        private readonly SideToolItemButton _rotate;
        private readonly SideToolItemButton _shot;
        private readonly SideToolItemButton _volDown;
        private readonly SideToolItemButton _volUp;
        private readonly SideToolItemButton _power;
        private bool _darkTheme;
        private bool _pinActive;
        private bool _draggingHandle;
        private bool _handleHover;
        private Point _dragCursorStart;
        private Point _dragFormStart;
        private readonly ToolTip _tip = new ToolTip();

        public SideToolStripForm(
            Action onVolDown, Action onVolUp, Action onPower,
            Action onPin, Action onRotate, Action onShot, bool darkMode)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            Text = "投屏快捷工具栏";
            AccessibleName = "投屏快捷工具栏";
            Size = new Size(BarWidth, DefaultBarHeight);
            DoubleBuffered = true;
            BackColor = darkMode ? Color.FromArgb(30, 38, 54) : Color.FromArgb(248, 250, 253);

            _volUp = MakeButton(TitleBarGlyph.VolumeUp, "提高设备音量", "音量+");
            _volDown = MakeButton(TitleBarGlyph.VolumeDown, "降低设备音量", "音量-");
            _power = MakeButton(TitleBarGlyph.ScreenPower, "切换设备屏幕亮灭（仅控制设备屏幕）", "屏幕开关");
            _pin = MakeButton(TitleBarGlyph.Pin, "始终显示在最上层", "始终显示在最上层");
            _rotate = MakeButton(TitleBarGlyph.Rotate, "切换横屏/竖屏", "切换横屏竖屏");
            _shot = MakeButton(TitleBarGlyph.Screenshot, "截图：保存当前投屏窗口画面", "投屏窗口截图");

            if (onVolDown != null) _volDown.Click += delegate { onVolDown(); };
            if (onVolUp != null) _volUp.Click += delegate { onVolUp(); };
            if (onPower != null) _power.Click += delegate { onPower(); };
            if (onPin != null) _pin.Click += delegate { onPin(); };
            if (onRotate != null) _rotate.Click += delegate { onRotate(); };
            if (onShot != null) _shot.Click += delegate { onShot(); };

            ApplyTheme(darkMode);
        }
        private SideToolItemButton MakeButton(TitleBarGlyph glyph, string tipText, string accessible)
        {
            SideToolItemButton b = new SideToolItemButton(glyph);
            b.AccessibleName = accessible;
            b.SetBounds(4, HandleHeight + Controls.Count * ButtonSlotHeight, BarWidth - 8, ButtonSlotHeight);
            _tip.SetToolTip(b, tipText);
            Controls.Add(b);
            return b;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y >= 0 && e.Y < HandleHeight)
            {
                _draggingHandle = true;
                _dragCursorStart = Cursor.Position;
                _dragFormStart = Location;
                Capture = true;
                Invalidate();
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingHandle)
            {
                Point cur = Cursor.Position;
                Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
                Point raw = new Point(_dragFormStart.X + (cur.X - _dragCursorStart.X), _dragFormStart.Y + (cur.Y - _dragCursorStart.Y));
                Point constrained = ConstrainDragPosition != null ? ConstrainDragPosition(raw) : raw;
                int nx = constrained.X;
                int ny = constrained.Y;
                nx = Math.Max(wa.Left, Math.Min(Math.Max(wa.Left, wa.Right - Width), nx));
                ny = Math.Max(wa.Top, Math.Min(Math.Max(wa.Top, wa.Bottom - Height), ny));
                if (Location.X != nx || Location.Y != ny)
                {
                    SetBounds(nx, ny, Width, Height);
                    if (HandleDragged != null) HandleDragged(new Point(nx, ny));
                }
                return;
            }
            bool hover = e.Y >= 0 && e.Y < HandleHeight;
            Cursor = hover ? Cursors.SizeAll : Cursors.Default;
            if (hover != _handleHover) { _handleHover = hover; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingHandle)
            {
                _draggingHandle = false;
                Capture = false;
                if (HandleDragged != null) HandleDragged(Location);
                Invalidate();
            }
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_draggingHandle)
            {
                Cursor = Cursors.Default;
                if (_handleHover) { _handleHover = false; Invalidate(); }
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { try { _tip.Dispose(); } catch { } }
            base.Dispose(disposing);
        }
        public bool PinActive
        {
            get { return _pinActive; }
            set
            {
                if (_pinActive != value)
                {
                    _pinActive = value;
                    _pin.Active = value;
                }
            }
        }
        public void ApplyTheme(bool darkMode)
        {
            _darkTheme = darkMode;
            BackColor = darkMode ? Color.FromArgb(30, 38, 54) : Color.FromArgb(248, 250, 253);
            foreach (Control c in Controls)
            {
                SideToolItemButton b = c as SideToolItemButton;
                if (b != null) b.DarkTheme = darkMode;
            }
            Invalidate(true);
        }
        public void Place(Rectangle rect)
        {
            if (!IsHandleCreated)
            {
                IntPtr h = Handle;
            }
            SetBounds(rect.X, rect.Y, rect.Width, rect.Height);
            if (!Visible) Show();
            WindowNative.ShowWindow(Handle, WindowNative.SW_SHOWNOACTIVATE);
        }
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WindowNative.WS_EX_NOACTIVATE | WindowNative.WS_EX_TOOLWINDOW;
                return cp;
            }
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 4 && Height > 4)
            {
                using (GraphicsPath p = OverlayDrawing.Rounded(new RectangleF(0f, 0f, Width, Height), 15f))
                {
                    Region old = Region;
                    Region = new Region(p);
                    if (old != null) old.Dispose();
                }
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            // Top drag handle: three rounded horizontal bars (≡).
            Color handleInk = (_handleHover || _draggingHandle)
                ? UiThemeColors.Accent(_darkTheme)
                : (_darkTheme ? Color.FromArgb(140, 154, 180) : Color.FromArgb(146, 158, 178));
            float hx = Width / 2f;
            float hy = HandleHeight / 2f - 1f;
            using (Pen hp = new Pen(handleInk, 1.8f))
            {
                hp.StartCap = LineCap.Round;
                hp.EndCap = LineCap.Round;
                e.Graphics.DrawLine(hp, hx - 8f, hy - 4f, hx + 8f, hy - 4f);
                e.Graphics.DrawLine(hp, hx - 8f, hy, hx + 8f, hy);
                e.Graphics.DrawLine(hp, hx - 8f, hy + 4f, hx + 8f, hy + 4f);
            }
            using (Pen sep = new Pen(_darkTheme ? Color.FromArgb(48, 60, 82) : Color.FromArgb(232, 237, 245), 1f))
                e.Graphics.DrawLine(sep, 8f, HandleHeight - 0.5f, Width - 9f, HandleHeight - 0.5f);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = OverlayDrawing.Rounded(rect, 15f))
            using (Pen border = new Pen(_darkTheme ? Color.FromArgb(64, 80, 108) : Color.FromArgb(216, 225, 238), 1f))
            {
                e.Graphics.DrawPath(border, path);
            }
        }
    }

    internal class SideToolItemButton : Control
    {
        private readonly TitleBarGlyph _glyph;
        private bool _hover;
        private bool _pressed;
        private bool _active;
        private bool _darkTheme;
        public bool Active
        {
            get { return _active; }
            set { if (_active != value) { _active = value; Invalidate(); } }
        }
        public bool DarkTheme
        {
            get { return _darkTheme; }
            set { if (_darkTheme != value) { _darkTheme = value; Invalidate(); } }
        }
        public SideToolItemButton(TitleBarGlyph glyph)
        {
            _glyph = glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            // Base Control.WndProc already raises Click for StandardClick controls.
            base.OnMouseUp(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Color.FromArgb(248, 250, 253);
            using (SolidBrush bg = new SolidBrush(parentBg)) g.FillRectangle(bg, ClientRectangle);
            if (_hover || _active)
            {
                Color fill;
                if (_darkTheme)
                {
                    fill = _active ? (_hover ? Color.FromArgb(36, 65, 107) : Color.FromArgb(30, 52, 85))
                        : (_pressed ? Color.FromArgb(42, 54, 72) : Color.FromArgb(44, 58, 82));
                }
                else
                {
                    fill = _active ? (_hover ? Color.FromArgb(208, 226, 253) : Color.FromArgb(220, 233, 254))
                        : (_pressed ? Color.FromArgb(215, 220, 228) : Color.FromArgb(234, 237, 242));
                }
                using (GraphicsPath p = OverlayDrawing.Rounded(new RectangleF(1f, 2f, Width - 2f, Height - 4f), 10f))
                using (SolidBrush fb = new SolidBrush(fill)) g.FillPath(fb, p);
            }
            Color ink;
            if (_darkTheme) ink = _active ? Color.FromArgb(125, 183, 255) : Color.FromArgb(236, 242, 250);
            else ink = _active ? Color.FromArgb(37, 99, 235) : Color.FromArgb(42, 48, 60);
            GraphicsState gs = g.Save();
            g.TranslateTransform(Width / 2f, Height / 2f);
            g.ScaleTransform(1.1f, 1.1f);
            switch (_glyph)
            {
                case TitleBarGlyph.Pin: TitleBarButtonForm.DrawPin(g, 0f, 0f, ink); break;
                case TitleBarGlyph.Rotate: TitleBarButtonForm.DrawRotate(g, 0f, 0f, ink); break;
                case TitleBarGlyph.VolumeDown: TitleBarButtonForm.DrawVolumeSpeaker(g, 0f, 0f, ink, false); break;
                case TitleBarGlyph.VolumeUp: TitleBarButtonForm.DrawVolumeSpeaker(g, 0f, 0f, ink, true); break;
                case TitleBarGlyph.ScreenPower: TitleBarButtonForm.DrawPowerGlyph(g, 0f, 0f, ink); break;
                default: TitleBarButtonForm.DrawScreenshot(g, 0f, 0f, ink); break;
            }
            g.Restore(gs);
        }
    }
}
