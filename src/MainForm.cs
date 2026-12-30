using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace ScrcpyManager
{
    public class ScrcpySession
    {
        public string Key { get; set; }
        public string DeviceId { get; set; }
        public string Kind { get; set; }
        public string AppLabel { get; set; }
        public string AppPackage { get; set; }
        public string AppIconFile { get; set; }
        public string Serial { get; set; }
        public string Arguments { get; set; }
        public bool LandscapePreferred { get; set; }
        public bool AutoLandscape { get; set; }
        public volatile bool AutoLandscapeDispatched;
        public HashSet<string> InitialVirtualDisplays;
        public bool ReturnToPreviousMainOnClose;
        public int BackgroundReturnScheduled;
        public volatile int PreviousMainTaskId;
        public string PreviousMainComponent;
        public volatile bool HasVideoTexture;
        public volatile int VideoWidth;
        public volatile int VideoHeight;
        public volatile bool AwaitFirstFrameBeforeShow;
        public volatile int AwaitFirstFrameStartTick;
        public volatile int TextureReadyTick;
        public volatile int ParsedNewDisplayId;
        public volatile int VirtualDisplayLaunchAttempts;
        public volatile int LastVirtualDisplayLaunchTick;
        public volatile bool VirtualDisplayAmStartInFlight;
        public volatile string ScreenshotDisplayId;
        public volatile string LogicalDisplayId;
        public Process Process { get; set; }
        public volatile bool Stopping;
        private readonly object _logGate = new object();
        private string _logText = "";
        private readonly List<int> _encErrorTicks = new List<int>();
        public volatile int StartedTick;
        public volatile int RecoveryAttempts;
        public volatile int LastRecoveryAttemptTick;
        public volatile bool UseSoftwareEncoder;
        public volatile bool Recovering;
        public void AppendLog(string line)
        {
            lock (_logGate)
            {
                _logText = _logText + line + "\n";
                if (_logText.Length > 12000) _logText = _logText.Substring(_logText.Length - 12000);
                if (line != null && line.IndexOf("Capture/encoding error", StringComparison.Ordinal) >= 0)
                {
                    int now = Environment.TickCount;
                    _encErrorTicks.Add(now);
                    for (int i = _encErrorTicks.Count - 1; i >= 0; i--)
                    {
                        if (unchecked(now - _encErrorTicks[i]) > 10000) _encErrorTicks.RemoveAt(i);
                    }
                }
            }
        }
        public int CountRecentEncodingErrors(int nowTick, int windowMs)
        {
            lock (_logGate)
            {
                for (int i = _encErrorTicks.Count - 1; i >= 0; i--)
                {
                    if (unchecked(nowTick - _encErrorTicks[i]) > windowMs) _encErrorTicks.RemoveAt(i);
                }
                return _encErrorTicks.Count;
            }
        }
        public string GetLog()
        {
            lock (_logGate) { return _logText; }
        }
        public string GetLastLogLine()
        {
            string log = GetLog();
            string[] lines = log.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length > 0) return line;
            }
            return "";
        }
    }
    public class ThemedButton : Button
    {
        public bool DarkTheme { get; set; }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (!DarkTheme || Enabled)
            {
                base.OnPaint(e);
                return;
            }
            ThemePalette palette = AppTheme.Dark;
            using (SolidBrush background = new SolidBrush(palette.ButtonBg))
            {
                e.Graphics.FillRectangle(background, ClientRectangle);
            }
            using (Pen border = new Pen(palette.ButtonBorder))
            {
                e.Graphics.DrawRectangle(border, 0, 0, Math.Max(0, ClientSize.Width - 1), Math.Max(0, ClientSize.Height - 1));
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, palette.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
    /// <summary>
    /// Fixed-layout application tile: the icon never moves, and the label is always laid out
    /// inside the same reserved two-line area, regardless of whether it occupies one or two lines.
    /// </summary>
    public class AppTileButton : Button
    {
        public const int TileIconSize = 48;
        private const int IconTop = 9;
        private const int LabelTop = 64;
        private const int LabelBottomPad = 5;
        private const int LabelSidePad = 5;
        private bool _hover;
        public bool Loading { get; set; }
        public float LoadingAngle { get; set; }
        public bool IsOpenSession { get; set; }
        private Image _tileImage;
        public Image TileImage { get { return _tileImage; } set { _tileImage = value; } }
        public Color NormalBackColor = Color.White;
        public Color HoverBackColor = Color.FromArgb(244, 248, 255);
        public AppTileButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Color.White;
            Cursor = Cursors.Hand;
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
            Invalidate();
            base.OnMouseLeave(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color background = this.BackColor;
            if (_hover && background.ToArgb() == NormalBackColor.ToArgb()) background = HoverBackColor;
            Color parentBg = this.Parent != null ? this.Parent.BackColor : Color.White;
            using (SolidBrush parentBrush = new SolidBrush(parentBg))
            {
                e.Graphics.FillRectangle(parentBrush, this.ClientRectangle);
            }
            RectangleF tileRect = new RectangleF(1f, 1f, Math.Max(2, ClientSize.Width - 2), Math.Max(2, ClientSize.Height - 2));
            using (GraphicsPath tilePath = OverlayDrawing.Rounded(tileRect, 15f))
            {
                using (SolidBrush brush = new SolidBrush(background)) g.FillPath(brush, tilePath);
                if (this.FlatAppearance.BorderSize > 0)
                {
                    using (Pen pen = new Pen(this.FlatAppearance.BorderColor, 1f)) g.DrawPath(pen, tilePath);
                }
            }
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            Image image = this.TileImage;
            int iconX = (this.ClientSize.Width - TileIconSize) / 2;
            if (image != null)
            {
                try { g.DrawImage(image, new Rectangle(iconX, IconTop, TileIconSize, TileIconSize)); } catch { }
            }
            if (Loading) DrawLoadingBadge(g, iconX);
            string text = this.Text;
            if (!string.IsNullOrEmpty(text))
            {
                Font font = this.Font;
                int lineHeight = font.Height;
                int labelHeight = this.ClientSize.Height - LabelTop - LabelBottomPad;
                int maxWidth = this.ClientSize.Width - LabelSidePad * 2;
                string[] lines = WrapLabel(g, text, font, maxWidth);
                int blockHeight = lines.Length * lineHeight;
                int y = LabelTop + Math.Max(0, (labelHeight - blockHeight) / 2);
                foreach (string line in lines)
                {
                    Rectangle rect = new Rectangle(LabelSidePad, y, maxWidth, lineHeight);
                    TextRenderer.DrawText(g, line, font, rect, this.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    y += lineHeight;
                }
            }
        }
        private void DrawLoadingBadge(Graphics g, int iconX)
        {
            RectangleF badge = new RectangleF(iconX + TileIconSize - 10f, IconTop + TileIconSize - 10f, 15f, 15f);
            using (GraphicsPath path = OverlayDrawing.Rounded(badge, 4.5f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(47, 107, 255)))
            {
                g.FillPath(fill, path);
            }
            RectangleF arc = new RectangleF(badge.X + 2.7f, badge.Y + 2.7f, badge.Width - 5.4f, badge.Height - 5.4f);
            using (Pen pen = new Pen(Color.White, 1.7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, arc, LoadingAngle, 250f);
            }
            double radians = (LoadingAngle + 250f) * Math.PI / 180.0;
            float cx = arc.X + arc.Width / 2f;
            float cy = arc.Y + arc.Height / 2f;
            float radius = arc.Width / 2f;
            float ex = cx + (float)Math.Cos(radians) * radius;
            float ey = cy + (float)Math.Sin(radians) * radius;
            float tx = -(float)Math.Sin(radians);
            float ty = (float)Math.Cos(radians);
            float nx = (float)Math.Cos(radians);
            float ny = (float)Math.Sin(radians);
            PointF[] arrow = new PointF[]
            {
                new PointF(ex + tx * 2.1f, ey + ty * 2.1f),
                new PointF(ex - tx * 0.7f + nx * 1.55f, ey - ty * 0.7f + ny * 1.55f),
                new PointF(ex - tx * 0.7f - nx * 1.55f, ey - ty * 0.7f - ny * 1.55f)
            };
            using (SolidBrush arrowBrush = new SolidBrush(Color.White)) g.FillPolygon(arrowBrush, arrow);
        }
        private string[] WrapLabel(Graphics g, string text, Font font, int maxWidth)
        {
            List<string> lines = new List<string>();
            string remaining = (text ?? "").Trim();
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            while (remaining.Length > 0 && lines.Count < 2)
            {
                int low = 1;
                int high = remaining.Length;
                int best = 1;
                while (low <= high)
                {
                    int mid = (low + high) / 2;
                    Size measured = TextRenderer.MeasureText(g, remaining.Substring(0, mid), font, new Size(int.MaxValue, int.MaxValue), flags);
                    if (measured.Width <= maxWidth)
                    {
                        best = mid;
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid - 1;
                    }
                }
                int take = Math.Max(1, Math.Min(best, remaining.Length));
                if (take < remaining.Length && remaining[take] != ' ')
                {
                    int space = remaining.LastIndexOf(' ', Math.Max(0, take - 1));
                    if (space > 0) take = space;
                }
                string line = remaining.Substring(0, take).TrimEnd();
                if (line.Length == 0) line = remaining.Substring(0, 1);
                lines.Add(line);
                remaining = remaining.Substring(take).TrimStart();
            }
            if (remaining.Length > 0 && lines.Count == 2)
            {
                string clipped = lines[1];
                while (clipped.Length > 0)
                {
                    string candidate = clipped + "…";
                    Size measured = TextRenderer.MeasureText(g, candidate, font, new Size(int.MaxValue, int.MaxValue), flags);
                    if (measured.Width <= maxWidth)
                    {
                        lines[1] = candidate;
                        break;
                    }
                    clipped = clipped.Substring(0, clipped.Length - 1).TrimEnd();
                }
                if (clipped.Length == 0) lines[1] = "…";
            }
            return lines.ToArray();
        }
    }
    public class MainForm : Form
    {
        private const int AppIconSize = AppTileButton.TileIconSize;
        private const int NavBarHeight = 36;
        private static readonly Color BgColor = Color.FromArgb(242, 245, 250);
        private static readonly Color TextColor = Color.FromArgb(16, 24, 40);
        private static readonly Color MutedColor = Color.FromArgb(102, 112, 133);
        private static readonly int[] SizeValues = new int[] { 0, 2560, 1920, 1600, 1280, 1024 };
        private static readonly string[] SizeLabels = new string[] { "原生（不限制）", "2560 像素（长边）", "1920 像素（长边）", "1600 像素（长边）", "1280 像素（长边）", "1024 像素（长边）" };
        private static readonly int[] FpsValues = new int[] { 0, 144, 120, 90, 60, 30 };
        private static readonly string[] FpsLabels = new string[] { "不限（跟随画面）", "144 fps", "120 fps", "90 fps", "60 fps", "30 fps" };
        private static readonly string[] CodecValues = new string[] { "h264", "h265" };
        private static readonly string[] CodecLabels = new string[] { "H.264（默认，延迟低）", "H.265（同码率画质更好）" };
        private static readonly string[] AudioValues = new string[] { "computer", "tablet", "both" };
        private static readonly string[] AudioLabels = new string[] { "仅电脑播放（默认）", "仅设备播放（电脑静音）", "两边同时播放" };
        private static readonly CompareInfo ZhCompare = CultureInfo.GetCultureInfo("zh-CN").CompareInfo;
        private readonly AppConfig _config;
        private readonly Dictionary<string, DeviceUiState> _states = new Dictionary<string, DeviceUiState>();
        private readonly Dictionary<string, ScrcpySession> _sessions = new Dictionary<string, ScrcpySession>();
        private readonly Dictionary<string, List<AppInfo>> _catalogs = new Dictionary<string, List<AppInfo>>();
        private readonly Dictionary<string, Dictionary<string, Bitmap>> _appIconBitmaps = new Dictionary<string, Dictionary<string, Bitmap>>();
        private readonly Dictionary<string, Bitmap> _decodedIconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _catalogRefreshedIds = new HashSet<string>();
        private readonly HashSet<string> _catalogRefreshingIds = new HashSet<string>();
        private readonly Dictionary<string, string> _catalogErrors = new Dictionary<string, string>();
        private readonly Dictionary<string, WindowOverlayState> _overlays = new Dictionary<string, WindowOverlayState>();
        private readonly Dictionary<string, string> _landscapeDisplayArgs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _appLaunchLoading = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private float _loadingAngle;
        private float _appCatalogSpinAngle;
        private AppLoadingOverlay _appLoadingOverlay;
        private Timer _overlayTimer;
        private ToastForm _toast;
        private string _selectedDeviceId = null;
        private string _selectedAppPackage = null;
        private bool _loadingSettings;
        private bool _updatingDeviceList;
        private bool _statusRefreshing;
        private bool _scanning;
        private bool _closing;
        private IntPtr _keyboardHook = IntPtr.Zero;
        private WindowNative.LowLevelKeyboardProc _keyboardHookProc;
        private IntPtr _fullscreenHwnd = IntPtr.Zero;
        private string _fullscreenKey = "";
        private bool _fullscreenEscapeHeld;
        private ListView _deviceList;
        private FlowLayoutPanel _appFlow;
        private ToolTip _appTip;
        private Font _appTileFont;
        private TextBox _appSearchBox;
        private Label _appCountLabel;
        private ComboBox _sizeCombo;
        private ComboBox _fpsCombo;
        private ComboBox _codecCombo;
        private ComboBox _audioCombo;
        private NumericUpDown _bitrateNum;
        private SwitchCheckBox _topCheck;
        private SwitchCheckBox _destroyAppCheck;
        private SwitchCheckBox _restoreMainCheck;
        private CheckBox _autoOpenCheck;
        private CheckBox _nightModeCheck;
        private CheckBox _detailLogCheck;
        private volatile bool _detailedLogging;
        private int _detailHeartbeatTick;
        private int _detailWatchdogGeneration;
        private volatile string _detailStage = "";
        private ModernButton _addButton;
        private ModernButton _deleteDeviceBtn;
        private ModernCardPanel _connBarPanel;
        private Label _connChannelLabel;
        private Label _connHintLabel;
        private ModernButton _connChannelSwitchBtn;
        
        private bool _channelSwitchBusy;
        private ModernButton _startScreenButton;
        private ModernButton _refreshCatalogButton;
        private ModernButton _closeAppButton;
        private ModernButton _viewLogButton;
        private LogViewerForm _logViewer;
        private Label _selectedLabel;
        private Label _statusLabel;
        private HeroBannerPanel _heroBanner;
        private ModernButton _heroFullscreenButton;
        private ModernButton _settingsButton;
        private Label _deviceCountLabel;
        private Label _statusDeviceNameLabel;
        private Label _statusDeviceSubLabel;
        private Label _metricWindowValue;
        private Label _metricFpsValue;
        private Label _metricBitrateValue;
        private Label _statusMirrorLabel;
        private SwitchCheckBox _closeToTrayCheck;
        private Timer _listFadeTimer;
        private float _listFadeProgress;
        private bool _listTransitionActive;
        private string _statusAfterFade;
        private Label _quickSizeValue;
        private Label _quickCodecValue;
        private Label _quickAudioValue;
        private Form _settingsForm;
        private ModernScrollOverlay _appScrollOverlay;
        private ModernScrollOverlay _settingsScrollOverlay;
        private Panel _settingsScrollHost;
        private ModernSlider _sizeSlider, _fpsSlider, _bitrateSlider;
        private ModernDropdown _codecDropdown, _audioDropdown;
        private bool _syncingModernSettings;
        private bool _settingsSessionActive;
        private string _settingsSessionDeviceId;
        private VideoSettings _settingsSnapshot;
        private static readonly int[] SizeSliderVals = new int[] { 1024, 1280, 1600, 1920, 2560, 0 };
        private static readonly int[] FpsSliderVals = new int[] { 30, 60, 90, 120, 144, 0 };
        private static readonly int[] BitrateSliderVals = new int[] { 2, 8, 16, 24 };
        private Timer _autoWatchTimer;
        private bool _autoWatchBusy;
        private bool _autoWatchArmed;
        private readonly HashSet<string> _autoOpenDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _watchReconnectPending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private const int ConnectorQueryUdpPort = 47824;
        private ConnectorSecurity _security;
        private readonly object _usbMapGate = new object();
        private readonly Dictionary<string, string> _usbSerialStates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DateTime> _preferUsbLocalLockUntilUtc = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, bool> _lastUsbOnlineMap = new Dictionary<string, bool>();
        private readonly Dictionary<string, DateTime> _usbUnplugFirstSeenUtc = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, bool> _usbWholeMirrorTracked = new Dictionary<string, bool>();
        private readonly HashSet<string> _usbAutoSwitchInFlight = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _usbWlanIpCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DateTime> _usbWlanIpLastQuery = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _autoUsbOnlyIds = new HashSet<string>(StringComparer.Ordinal);
        private volatile bool _usbIpQueryBusy;
                private ToolboxPopupMenu _toolboxPopup;
                private List<KeyValuePair<string, EventHandler>> _toolboxEntries;
                private int _toolboxClosedAtTick = -10000;
        private SwitchCheckBox _turnScreenOffCheck;
        private SwitchCheckBox _stayAwakeCheck;
        private SwitchCheckBox _showTouchesCheck;
        private Label _presetHintLabel;
        private readonly Dictionary<string, DateTime> _screenOffDueUtc = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private readonly HashSet<string> _screenOffFiredIds = new HashSet<string>(StringComparer.Ordinal);
        private Timer _deviceSwitchAnimTimer;
        private bool _selectionAnimating;
        private bool _suppressSelectionTransition;
        private RectangleF _animHlStartRect;
        private RectangleF _animHlTargetRect;
        private RectangleF _currentHlRect = RectangleF.Empty;
        private DateTime _selectionAnimStartedUtc;
        private DeviceConfig _pendingSwitchDevice;
        private const int DeviceSwitchDurationMs = 180;
        private bool _bossModeActive;
        private NotifyIcon _bossTrayIcon;
        private readonly List<IntPtr> _bossHiddenHandles = new List<IntPtr>();
        private const int BossHotkeyId = 0x4C4D;
        private const int WmHotkey = 0x0312;
        private bool _trayModeActive;
        private bool _allowRealClose;
        private bool _trayBalloonShown;
        private FormWindowState _trayPrevWindowState = FormWindowState.Normal;
        private ContextMenuStrip _trayMenu;
        private static readonly uint _wmRestoreFromTray = WindowNative.RegisterWindowMessage("ScrcpyManager.RestoreFromTray");
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        private DateTime _lastSecRejectLogUtc = DateTime.MinValue;
        private string _lastSecRejectReason = "";
        private const string ConnectorLinkedMessage = "SCRCPYPAD_PC_LINKED v1";
        private static readonly Regex ConnectorStateRegex = new Regex(@"^SCRCPYPAD_STATE\s+v1\s+port=(\d{1,5})\s+epoch=(\d{1,19})\s+active=([01])(?:\s|$)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex ConnectorRequestRegex = new Regex(@"^SCRCPYPAD_REQUEST\s+v1\s+seq=(\d{1,19})\s+action=([a-z_]+)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex ScrcpyTextureRegex = new Regex(@"Texture\s*\([^)]*\):\s*(\d+)\s*x\s*(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ScrcpyNewDisplayRegex = new Regex(@"New\s+display:\s*\d+x\d+/\d+\s*\(id=(\d+)\)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private readonly Dictionary<string, long> _lastConnectorEpoch = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, long> _lastConnectorRequestSeq = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _lastConnectorAck = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private DateTime _lastAdbImportUtc = DateTime.MinValue;
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SetSuspendState(
            [MarshalAs(UnmanagedType.U1)] bool hibernate,
            [MarshalAs(UnmanagedType.U1)] bool forceCritical,
            [MarshalAs(UnmanagedType.U1)] bool disableWakeEvent);
        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string systemName, string name, out LUID luid);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges,
            ref TOKEN_PRIVILEGES newState, uint bufferLength, IntPtr previousState, IntPtr returnLength);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool InitiateSystemShutdownEx(string machineName, string message,
            uint timeout, [MarshalAs(UnmanagedType.U1)] bool forceAppsClosed,
            [MarshalAs(UnmanagedType.U1)] bool rebootAfterShutdown, uint reason);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);
        [DllImport("kernel32.dll")]
        private static extern bool FreeLibrary(IntPtr hModule);
                public MainForm()
                {
                    _config = ConfigStore.Load();
                    L10n.Init(_config.UiLanguage);
                    InitConnectorSecurity();
                    BuildUi();
            EnableMainFormDragDrop();
            _nightModeCheck.Checked = _config.NightMode;
            _detailLogCheck.Checked = _config.DetailedLogging;
            _autoOpenCheck.Checked = _config.AutoOpenWholeOnOnline;
            WireEvents();
            ApplyTheme();
            _overlayTimer = new Timer();
            _overlayTimer.Interval = 150;
            _overlayTimer.Tick += delegate { UpdateScrcpyOverlays(); };
            _overlayTimer.Start();
            _autoWatchTimer = new Timer();
            // 2s keepalive for listed (paired) devices only; never scans the LAN for strangers.
            _autoWatchTimer.Interval = 2000;
            _autoWatchTimer.Tick += async delegate { CheckDelayedScreenOff(); CheckSessionEncodingHealth(); PollConnectedAdbDevicesIfDue(); await AutoWatchTickAsync(); };
            _deviceSwitchAnimTimer = new Timer();
            _deviceSwitchAnimTimer.Interval = 15;
            _deviceSwitchAnimTimer.Tick += delegate { OnDeviceSwitchAnimTick(); };
            FormClosed += delegate { StopDeviceSwitchTransitionTimer(); };
            Load += async (sender, args) => { await MainFormLoadAsync(); };
            FormClosing += MainForm_FormClosing;
            _keyboardHookProc = KeyboardHookCallback;
            _keyboardHook = WindowNative.SetWindowsHookEx(WindowNative.WH_KEYBOARD_LL,
                _keyboardHookProc, WindowNative.GetModuleHandle(null), 0);
            if (_keyboardHook == IntPtr.Zero)
                AppLog.Write("Low-level keyboard hook install failed: " + Marshal.GetLastWin32Error());
            else
                AppLog.Write("Low-level keyboard hook installed for fullscreen Esc.");
            ApplyDetailedLoggingState(_config.DetailedLogging, true);
            // Tray icon is resident in the notification area whenever LinkMirror is running,
            // independent of the CloseToTray option (which only governs the X close button).
            EnsureMainTrayIcon("LinkMirror");
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { WindowNative.ApplyWindowTitleBarTheme(Handle, _config != null && _config.NightMode); }
            catch (Exception ex) { AppLog.Write("Main window title bar theme failed: " + ex.Message); }
            try
            {
                // Ctrl+Shift+B with MOD_NOREPEAT (0x4000)
                if (!RegisterHotKey(Handle, BossHotkeyId, 0x0002 | 0x0004 | 0x4000, (uint)Keys.B))
                    AppLog.Write("Boss hotkey Ctrl+Shift+B registration failed win32=" + Marshal.GetLastWin32Error());
            }
            catch { }
        }
        protected override void OnHandleDestroyed(EventArgs e)
        {
            try { UnregisterHotKey(Handle, BossHotkeyId); } catch { }
            base.OnHandleDestroyed(e);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey && m.WParam.ToInt32() == BossHotkeyId)
            {
                try { ToggleBossMode(); } catch (Exception ex) { AppLog.Write("Boss mode failed: " + ex.Message); }
            }
            if (_wmRestoreFromTray != 0 && m.Msg == (int)_wmRestoreFromTray)
            {
                try
                {
                    if (_bossModeActive) RestoreFromBossMode();
                    if (_trayModeActive || !Visible) RestoreFromTray();
                    else
                    {
                        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                        Show();
                        BringToFront();
                        Activate();
                    }
                }
                catch (Exception ex) { AppLog.Write("Restore from tray message failed: " + ex.Message); }
            }
            base.WndProc(ref m);
        }
        private Button MakeButton(string text, int x, int y, int width, int height)
        {
            Button button = new ThemedButton();
            button.Text = text;
            button.Location = new Point(x, y);
            button.Size = new Size(width, height);
            button.UseVisualStyleBackColor = true;
            button.Tag = "button";
            return button;
        }
        private Label MakeLabel(string text, int x, int y)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.Location = new Point(x, y);
            return label;
        }
        private ModernButton MakeModernButton(string text, ModernButtonStyle variant, string iconKind, float fontSize, bool bold)
        {
            ModernButton button = new ModernButton();
            button.Text = text;
            button.AccessibleName = text;
            button.Variant = variant;
            button.IconKind = iconKind ?? "";
            button.Font = new Font("Microsoft YaHei UI", fontSize, bold ? FontStyle.Bold : FontStyle.Regular);
            button.TabStop = true;
            return button;
        }
        private Label MakeCardLabel(string text, float fontSize, FontStyle style, string role)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = new Font("Microsoft YaHei UI", fontSize, style);
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.Tag = role ?? "text";
            label.ForeColor = role == "muted" ? MutedColor : TextColor;
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }
        private Panel MakeIconTilePanel(string iconKind, int size, float radius)
        {
            Panel p = new Panel();
            p.Size = new Size(size, size);
            p.BackColor = Color.FromArgb(238, 244, 255);
            p.Tag = "icon-tile";
            p.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color tileBg = _config != null && _config.NightMode ? UiThemeColors.AccentSoftBg(true) : Color.FromArgb(238, 244, 255);
                using (GraphicsPath path = OverlayDrawing.Rounded(new RectangleF(0.5f, 0.5f, p.Width - 1, p.Height - 1), radius))
                using (SolidBrush brush = new SolidBrush(tileBg)) e.Graphics.FillPath(brush, path);
                Color fg = UiThemeColors.AccentStrong(_config != null && _config.NightMode);
                UiIcons.Draw(e.Graphics, iconKind, new RectangleF(size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f), fg);
            };
            return p;
        }
        private Panel MakeSwitchRow(string title, string subtitle, CheckBox switchBox)
        {
            Panel row = new Panel();
            row.Dock = DockStyle.Fill;
            row.Margin = new Padding(0);
            row.Tag = "soft-panel";
            row.BackColor = UiThemeColors.SoftPanelBg(false);
            Label titleLabel = MakeCardLabel(title, 9.2F, FontStyle.Bold, "text");
            titleLabel.Location = new Point(0, 3);
            titleLabel.Size = new Size(134, 19);
            titleLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            Label subLabel = MakeCardLabel(subtitle, 7.8F, FontStyle.Regular, "muted");
            subLabel.Location = new Point(0, 23);
            subLabel.Size = new Size(136, 16);
            subLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            switchBox.Size = new Size(40, 22);
            switchBox.AutoSize = false;
            switchBox.Location = new Point(158, 12);
            switchBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            switchBox.TabIndex = 0;
            row.Controls.Add(titleLabel);
            row.Controls.Add(subLabel);
            row.Controls.Add(switchBox);
            switchBox.BringToFront();
            return row;
        }
        private void BuildUi()
        {
            Text = "LinkMirror";
            ClientSize = new Size(1280, 880);
            MinimumSize = new Size(1150, 830);
            BackColor = BgColor;
            ForeColor = TextColor;
            Font = new Font("Microsoft YaHei UI", 9.5F);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            _appTileFont = new Font("Microsoft YaHei UI", 8.5F);
            _appTip = new ToolTip();
            _appTip.InitialDelay = 400;
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.Padding = new Padding(20, 18, 20, 14);
            root.Margin = new Padding(0);
            root.Tag = "layout-bg";
            root.BackColor = BgColor;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 292));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(root);
            // Left sidebar
            ModernCardPanel sideCard = new ModernCardPanel();
            sideCard.Dock = DockStyle.Fill;
            sideCard.CornerRadius = 26f;
            sideCard.Margin = new Padding(0, 0, 14, 0);
            sideCard.Padding = new Padding(16, 18, 16, 14);
            root.Controls.Add(sideCard, 0, 0);
            TableLayoutPanel sideLayout = new TableLayoutPanel();
            sideLayout.Dock = DockStyle.Fill;
            sideLayout.ColumnCount = 1;
            sideLayout.RowCount = 6;
            sideLayout.Margin = new Padding(0);
            sideLayout.Tag = "card-panel";
            sideLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            sideLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
            sideCard.Controls.Add(sideLayout);
            Panel brandPanel = new Panel();
            brandPanel.Dock = DockStyle.Fill;
            brandPanel.Margin = new Padding(0);
            brandPanel.Tag = "card-panel";
            PictureBox logoBox = new PictureBox();
            logoBox.Size = new Size(44, 44);
            logoBox.Location = new Point(0, 2);
            logoBox.SizeMode = PictureBoxSizeMode.Zoom;
            try
            {
                string logoPath = Path.Combine(RuntimeManager.RuntimeDir, "icons", "scrcpy.png");
                if (File.Exists(logoPath)) logoBox.Image = Image.FromFile(logoPath);
            }
            catch { }
            Label brandName = MakeCardLabel("LinkMirror", 15F, FontStyle.Bold, "text");
            brandName.Location = new Point(55, 1);
            brandName.Size = new Size(200, 28);
            Label brandSub = MakeCardLabel("投屏工作台", 9F, FontStyle.Regular, "muted");
            brandSub.Location = new Point(56, 31);
            brandSub.Size = new Size(200, 20);
            brandPanel.Controls.Add(logoBox);
            brandPanel.Controls.Add(brandName);
            brandPanel.Controls.Add(brandSub);
            sideLayout.Controls.Add(brandPanel, 0, 0);
            Panel devHeader = new Panel();
            devHeader.Dock = DockStyle.Fill;
            devHeader.Margin = new Padding(0, 6, 0, 0);
            devHeader.Tag = "card-panel";
            Label devicesTitle = MakeCardLabel("我的设备", 9.5F, FontStyle.Regular, "muted");
            devicesTitle.Location = new Point(2, 8);
            devicesTitle.Size = new Size(120, 22);
            _deviceCountLabel = MakeCardLabel("2 台在线", 8.5F, FontStyle.Bold, "success");
            _deviceCountLabel.TextAlign = ContentAlignment.MiddleRight;
            _deviceCountLabel.Dock = DockStyle.Right;
            _deviceCountLabel.Width = 96;
            devHeader.Controls.Add(devicesTitle);
            devHeader.Controls.Add(_deviceCountLabel);
            ModernButton toolboxBtn = MakeModernButton("工具箱", ModernButtonStyle.Outline, "", 8F, false);
            toolboxBtn.Width = 66;
            toolboxBtn.Height = 26;
            toolboxBtn.Dock = DockStyle.Right;
            toolboxBtn.Margin = new Padding(0, 2, 4, 0);
            toolboxBtn.CornerRadius = 13;
            toolboxBtn.AccessibleName = "打开工具箱";
            _deviceCountLabel.Width = 74;
            devHeader.Controls.Add(toolboxBtn);
            toolboxBtn.BringToFront();
            BuildToolboxMenu(toolboxBtn);
            sideLayout.Controls.Add(devHeader, 0, 1);
            Panel deviceListHost = new Panel();
            deviceListHost.Dock = DockStyle.Fill;
            deviceListHost.Margin = new Padding(0, 2, 0, 2);
            deviceListHost.Tag = "card-panel";
            _deviceList = new ListView();
            _deviceList.Dock = DockStyle.Fill;
            _deviceList.View = View.Tile;
            _deviceList.TileSize = new Size(246, 86);
            _deviceList.OwnerDraw = true;
            try
            {
                System.Reflection.PropertyInfo doubleBufferProp = typeof(Control).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (doubleBufferProp != null) doubleBufferProp.SetValue(_deviceList, true, null);
            }
            catch { }
            _deviceList.HandleCreated += delegate
            {
                try
                {
                    // Native ListView double buffer (LVS_EX_DOUBLEBUFFER) eliminates flicker during the selection slide animation.
                    WindowNative.SendMessage(_deviceList.Handle, 0x1036, new IntPtr(0x00010000), new IntPtr(0x00010000));
                }
                catch { }
            };
            _deviceList.FullRowSelect = true;
            _deviceList.MultiSelect = false;
            _deviceList.HideSelection = false;
            _deviceList.HeaderStyle = ColumnHeaderStyle.None;
            _deviceList.BorderStyle = BorderStyle.None;
            _deviceList.BackColor = Color.White;
            _deviceList.ForeColor = TextColor;
            _deviceList.Font = new Font("Microsoft YaHei UI", 9F);
            _deviceList.AccessibleName = "设备列表";
            _deviceList.Columns.Add("设备", 108);
            _deviceList.Columns.Add("地址", 120);
            _deviceList.Columns.Add("状态", 60);
            // Sidebar device context menu removed per user request: use explicit on-page buttons instead.
            deviceListHost.Controls.Add(_deviceList);
            sideLayout.Controls.Add(deviceListHost, 0, 2);
            TableLayoutPanel deviceTools = new TableLayoutPanel();
            deviceTools.Dock = DockStyle.Fill;
            deviceTools.ColumnCount = 2;
            deviceTools.RowCount = 1;
            deviceTools.Margin = new Padding(0, 4, 0, 6);
            deviceTools.Tag = "card-panel";
            deviceTools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            deviceTools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            deviceTools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _addButton = MakeModernButton("添加设备", ModernButtonStyle.Primary, "plus", 9.5F, true);
            _addButton.AccessibleName = "添加设备";
            _addButton.Dock = DockStyle.Fill; _addButton.Margin = new Padding(0, 0, 4, 0); _addButton.CornerRadius = 13;
            deviceTools.Controls.Add(_addButton, 0, 0);
            _deleteDeviceBtn = MakeModernButton("删除设备", ModernButtonStyle.Outline, "minus", 9.5F, true);
            _deleteDeviceBtn.AccessibleName = "删除设备";
            _deleteDeviceBtn.Dock = DockStyle.Fill; _deleteDeviceBtn.Margin = new Padding(4, 0, 0, 0); _deleteDeviceBtn.CornerRadius = 13;
            _deleteDeviceBtn.Click += RemoveDeviceClicked;
            deviceTools.Controls.Add(_deleteDeviceBtn, 1, 0);
            sideLayout.Controls.Add(deviceTools, 0, 3);
            Panel settingsBtnHost = new Panel();
            settingsBtnHost.Dock = DockStyle.Fill;
            settingsBtnHost.Margin = new Padding(0, 2, 0, 2);
            settingsBtnHost.Tag = "card-panel";
            sideLayout.Controls.Add(settingsBtnHost, 0, 4);
            _settingsButton = MakeModernButton("更多设置", ModernButtonStyle.Outline, "sliders", 9.5F, false);
            _settingsButton.Dock = DockStyle.Fill;
            _settingsButton.Margin = new Padding(0);
            _settingsButton.CornerRadius = 13;
            _settingsButton.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            _settingsButton.AccessibleName = "打开画面与音频设置";
            settingsBtnHost.Controls.Add(_settingsButton);
            ModernCardPanel prefCard = new ModernCardPanel();
            prefCard.Dock = DockStyle.Fill;
            prefCard.CornerRadius = 18f;
            prefCard.ShowBorder = false;
            prefCard.Tag = "soft-card";
            prefCard.Margin = new Padding(0, 6, 0, 0);
            prefCard.Padding = new Padding(12, 8, 12, 8);
            sideLayout.Controls.Add(prefCard, 0, 5);
            TableLayoutPanel prefRows = new TableLayoutPanel();
            prefRows.Dock = DockStyle.Fill;
            prefRows.ColumnCount = 1;
            prefRows.RowCount = 2;
            prefRows.Margin = new Padding(0);
            prefRows.Tag = "soft-panel";
            prefRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            prefRows.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            prefRows.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            _autoOpenCheck = new SwitchCheckBox();
            _autoOpenCheck.AccessibleName = "设备上线时自动打开整机投屏";
            _detailLogCheck = new SwitchCheckBox();
            _detailLogCheck.AccessibleName = "详细日志模式";
            prefRows.Controls.Add(MakeSwitchRow("上线时自动打开投屏", "设备上线自动开整机窗口", _autoOpenCheck), 0, 0);
            prefRows.Controls.Add(MakeSwitchRow("详细日志模式", "写入 [DETAIL] 诊断信息", _detailLogCheck), 0, 1);
            prefCard.Controls.Add(prefRows);
            // Right main area
            TableLayoutPanel rightRoot = new TableLayoutPanel();
            rightRoot.Dock = DockStyle.Fill;
            rightRoot.ColumnCount = 1;
            rightRoot.RowCount = 4;
            rightRoot.Margin = new Padding(0);
            rightRoot.Tag = "layout-bg";
            rightRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rightRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            rightRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 228));
            rightRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            rightRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(rightRoot, 1, 0);
            Panel headerPanel = new Panel();
            headerPanel.Dock = DockStyle.Fill;
            headerPanel.Margin = new Padding(0);
            headerPanel.Tag = "layout-bg";
            rightRoot.Controls.Add(headerPanel, 0, 0);
            Label mainTitle = MakeCardLabel("投屏工作台", 21F, FontStyle.Bold, "text");
            mainTitle.Location = new Point(2, 0);
            mainTitle.Size = new Size(340, 44);
            mainTitle.Tag = "layout-text";
            _selectedLabel = MakeCardLabel("请选择或添加设备", 9.5F, FontStyle.Regular, "muted");
            _selectedLabel.Location = new Point(4, 47);
            _selectedLabel.Size = new Size(480, 22);
            _selectedLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            headerPanel.Controls.Add(mainTitle);
            headerPanel.Controls.Add(_selectedLabel);
            FlowLayoutPanel headerTools = new FlowLayoutPanel();
            headerTools.FlowDirection = FlowDirection.RightToLeft;
            headerTools.WrapContents = false;
            headerTools.Dock = DockStyle.Right;
            headerTools.Width = 256;
            headerTools.Margin = new Padding(0);
            headerTools.Padding = new Padding(0, 8, 0, 0);
            headerTools.Tag = "layout-bg";
            headerPanel.Controls.Add(headerTools);
            _viewLogButton = MakeModernButton("查看日志", ModernButtonStyle.Outline, "log", 9F, false);
            _viewLogButton.Size = new Size(102, 38);
            _viewLogButton.Margin = new Padding(8, 0, 0, 0);
            _viewLogButton.CornerRadius = 19;
            headerTools.Controls.Add(_viewLogButton);
            Panel nightGroup = new Panel();
            nightGroup.Size = new Size(124, 38);
            nightGroup.Margin = new Padding(4, 0, 2, 0);
            nightGroup.Tag = "layout-bg";
            Label nightLabel = MakeCardLabel("夜间模式", 9F, FontStyle.Regular, "text");
            nightLabel.Location = new Point(0, 8);
            nightLabel.Size = new Size(60, 22);
            nightLabel.Tag = "layout-text";
            _nightModeCheck = new SwitchCheckBox();
            _nightModeCheck.Location = new Point(68, 8);
            _nightModeCheck.Size = new Size(40, 22);
            _nightModeCheck.AccessibleName = "夜间模式";
            _nightModeCheck.Tag = "switch-header";
            nightGroup.Controls.Add(nightLabel);
            nightGroup.Controls.Add(_nightModeCheck);
                        headerTools.Controls.Add(nightGroup);
                        ModernButton langBtn = MakeModernButton("EN", ModernButtonStyle.Outline, null, 9F, false);
                        langBtn.Name = "uiLangSwitchButton";
                        langBtn.AccessibleName = "切换语言 Language";
                        langBtn.Size = new Size(58, 38);
                        langBtn.Margin = new Padding(6, 0, 0, 0);
                        langBtn.CornerRadius = 19;
                        langBtn.Text = L10n.IsEnglish ? "中" : "EN";
                        langBtn.Click += delegate { ToggleUiLanguage(); };
                        headerTools.Controls.Add(langBtn);
                        headerTools.Width = 324;
                        L10n.StartAutoWatch();
                        headerTools.BringToFront();
            _selectedLabel.Width = 300;
            TableLayoutPanel heroRow = new TableLayoutPanel();
            heroRow.Dock = DockStyle.Fill;
            heroRow.ColumnCount = 2;
            heroRow.RowCount = 1;
            heroRow.Margin = new Padding(0);
            heroRow.Tag = "layout-bg";
            heroRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heroRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 342));
            rightRoot.Controls.Add(heroRow, 0, 1);
            _heroBanner = new HeroBannerPanel();
            _heroBanner.Dock = DockStyle.Fill;
            _heroBanner.Margin = new Padding(0, 0, 14, 10);
            _heroBanner.NightMode = _config != null && _config.NightMode;
            _startScreenButton = MakeModernButton("开始整机投屏", ModernButtonStyle.White, "whole", 9.5F, true);
            _startScreenButton.Variant = ModernButtonStyle.White;
            _startScreenButton.CornerRadius = 22;
            _heroFullscreenButton = MakeModernButton("全屏", ModernButtonStyle.Glass, "expand", 9.5F, false);
            _heroFullscreenButton.CornerRadius = 22;
            _heroFullscreenButton.AccessibleName = "全屏";
            _heroBanner.Controls.Add(_startScreenButton);
            _heroBanner.Controls.Add(_heroFullscreenButton);
            _heroBanner.PrimaryButton = _startScreenButton;
            _heroBanner.SecondaryButton = _heroFullscreenButton;
            heroRow.Controls.Add(_heroBanner, 0, 0);
            ModernCardPanel statusCard = new ModernCardPanel();
            statusCard.Dock = DockStyle.Fill;
            statusCard.CornerRadius = 26f;
            statusCard.Margin = new Padding(0, 0, 0, 10);
            heroRow.Controls.Add(statusCard, 1, 0);
            Label statusTitle = MakeCardLabel("实时状态", 11.5F, FontStyle.Bold, "text");
            statusTitle.Location = new Point(18, 10);
            statusTitle.Size = new Size(140, 24);
            Label livePill = MakeCardLabel("● LIVE", 8.5F, FontStyle.Bold, "success");
            livePill.Location = new Point(230, 10);
            livePill.Size = new Size(76, 24);
            livePill.TextAlign = ContentAlignment.MiddleRight;
            statusCard.Controls.Add(statusTitle);
            statusCard.Controls.Add(livePill);
            Panel statusIconTile = MakeIconTilePanel("tablet", 36, 10f);
            statusIconTile.Location = new Point(16, 38);
            statusCard.Controls.Add(statusIconTile);
            _statusDeviceNameLabel = MakeCardLabel("未选择设备", 10.5F, FontStyle.Bold, "text");
            _statusDeviceNameLabel.Location = new Point(62, 38);
            _statusDeviceNameLabel.Size = new Size(246, 20);
            _statusDeviceSubLabel = MakeCardLabel("", 8F, FontStyle.Regular, "muted");
            _statusDeviceSubLabel.Location = new Point(62, 57);
            _statusDeviceSubLabel.Size = new Size(246, 19);
            statusCard.Controls.Add(_statusDeviceNameLabel);
            statusCard.Controls.Add(_statusDeviceSubLabel);
            Panel metricsPanel = new Panel();
            metricsPanel.Location = new Point(16, 74);
            metricsPanel.Size = new Size(310, 52);
            metricsPanel.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            metricsPanel.Tag = "card-panel";
            TableLayoutPanel metricsTable = new TableLayoutPanel();
            metricsTable.Dock = DockStyle.Fill;
            metricsTable.ColumnCount = 3;
            metricsTable.RowCount = 2;
            metricsTable.Margin = new Padding(0);
            metricsTable.Tag = "card-panel";
            for (int i = 0; i < 3; i++) metricsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            metricsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 44F));
            metricsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 56F));
            string[] capNames = new string[] { "已开窗口", "帧率 fps", "码率 Mbps" };
            for (int i = 0; i < 3; i++)
            {
                Label cap = MakeCardLabel(capNames[i], 8F, FontStyle.Regular, "muted");
                cap.TextAlign = ContentAlignment.MiddleCenter;
                cap.Dock = DockStyle.Fill;
                metricsTable.Controls.Add(cap, i, 0);
            }
            _metricWindowValue = MakeCardLabel("0", 14F, FontStyle.Bold, "text");
            _metricFpsValue = MakeCardLabel("60", 14F, FontStyle.Bold, "text");
            _metricBitrateValue = MakeCardLabel("8", 14F, FontStyle.Bold, "text");
            Label[] vals = new Label[] { _metricWindowValue, _metricFpsValue, _metricBitrateValue };
            for (int i = 0; i < 3; i++)
            {
                vals[i].TextAlign = ContentAlignment.MiddleCenter;
                vals[i].Dock = DockStyle.Fill;
                metricsTable.Controls.Add(vals[i], i, 1);
            }
            metricsPanel.Controls.Add(metricsTable);
            metricsPanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiThemeColors.CardBorder(_config != null && _config.NightMode)))
                {
                    int w3 = metricsPanel.Width / 3;
                    e.Graphics.DrawLine(p, w3, 12, w3, metricsPanel.Height - 12);
                    e.Graphics.DrawLine(p, w3 * 2, 12, w3 * 2, metricsPanel.Height - 12);
                }
            };
            statusCard.Controls.Add(metricsPanel);
            _statusMirrorLabel = MakeCardLabel("● 整机投屏未开启", 8.5F, FontStyle.Regular, "muted");
            _statusMirrorLabel.Location = new Point(18, 187);
            _statusMirrorLabel.Size = new Size(280, 20);
            _statusMirrorLabel.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            statusCard.Controls.Add(_statusMirrorLabel);
            // Second metric row sits directly below the first so the two rows form one clean matrix.
            Panel quickMetricsPanel = new Panel();
            quickMetricsPanel.Location = new Point(16, 127);
            quickMetricsPanel.Size = new Size(310, 52);
            quickMetricsPanel.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            quickMetricsPanel.Tag = "card-panel";
            TableLayoutPanel quickMetricsTable = new TableLayoutPanel();
            quickMetricsTable.Dock = DockStyle.Fill;
            quickMetricsTable.ColumnCount = 3;
            quickMetricsTable.RowCount = 2;
            quickMetricsTable.Margin = new Padding(0);
            quickMetricsTable.Tag = "card-panel";
            for (int i = 0; i < 3; i++) quickMetricsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            quickMetricsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 44F));
            quickMetricsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 56F));
            string[] quickCaps = new string[] { "分辨率 px", "编码", "音频" };
            for (int i = 0; i < 3; i++)
            {
                Label cap = MakeCardLabel(quickCaps[i], 8F, FontStyle.Regular, "muted");
                cap.TextAlign = ContentAlignment.MiddleCenter;
                cap.Dock = DockStyle.Fill;
                quickMetricsTable.Controls.Add(cap, i, 0);
            }
            _quickSizeValue = MakeCardLabel("1920", 14F, FontStyle.Bold, "text");
            _quickCodecValue = MakeCardLabel("H.264", 14F, FontStyle.Bold, "text");
            _quickAudioValue = MakeCardLabel("电脑播放", 14F, FontStyle.Bold, "text");
            Label[] quickVals = new Label[] { _quickSizeValue, _quickCodecValue, _quickAudioValue };
            for (int i = 0; i < 3; i++)
            {
                quickVals[i].TextAlign = ContentAlignment.MiddleCenter;
                quickVals[i].Dock = DockStyle.Fill;
                quickMetricsTable.Controls.Add(quickVals[i], i, 1);
            }
            quickMetricsPanel.Controls.Add(quickMetricsTable);
            quickMetricsPanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiThemeColors.CardBorder(_config != null && _config.NightMode)))
                {
                    int w3 = quickMetricsPanel.Width / 3;
                    e.Graphics.DrawLine(p, w3, 12, w3, quickMetricsPanel.Height - 12);
                    e.Graphics.DrawLine(p, w3 * 2, 12, w3 * 2, quickMetricsPanel.Height - 12);
                }
            };
            statusCard.Controls.Add(quickMetricsPanel);
            statusCard.SizeChanged += delegate
            {
                int innerW = Math.Max(120, statusCard.ClientSize.Width - 34);
                livePill.Left = Math.Max(150, statusCard.ClientSize.Width - 18 - livePill.Width);
                metricsPanel.Width = innerW - 2;
                _statusDeviceNameLabel.Width = Math.Max(80, innerW - 46);
                _statusDeviceSubLabel.Width = Math.Max(80, innerW - 46);
                _statusMirrorLabel.Width = innerW;
                quickMetricsPanel.Width = innerW - 2;
            };
            ModernCardPanel appsCard = new ModernCardPanel();
            appsCard.Dock = DockStyle.Fill;
            appsCard.CornerRadius = 26f;
            appsCard.Margin = new Padding(0, 0, 0, 2);
            appsCard.Padding = new Padding(20, 14, 20, 10);

            // Connection channel action bar (visible on main workbench, replaces toolbox-only USB switching)
            _connBarPanel = new ModernCardPanel();
            _connBarPanel.Dock = DockStyle.Fill;
            _connBarPanel.CornerRadius = 18f;
            _connBarPanel.Margin = new Padding(0, 0, 0, 10);
            rightRoot.Controls.Add(_connBarPanel, 0, 2);

            // Two buttons placed directly on the card surface (no inner white panel overflow).
            _connChannelSwitchBtn = MakeModernButton("切到 Wi-Fi 无线", ModernButtonStyle.AccentSoft, "", 9F, true);
            _connChannelSwitchBtn.Size = new Size(156, 34);
            _connChannelSwitchBtn.Margin = new Padding(0);
            _connChannelSwitchBtn.AccessibleName = "工作台切换连接通道";
            _connChannelSwitchBtn.Click += async delegate { await TogglePreferredChannelSmartAsync(); };
            _connBarPanel.Controls.Add(_connChannelSwitchBtn);

            

            Label chCap = MakeCardLabel("连接通道", 8.5F, FontStyle.Bold, "muted");
            chCap.Location = new Point(16, 6);
            chCap.Size = new Size(62, 20);
            _connBarPanel.Controls.Add(chCap);
            _connChannelLabel = MakeCardLabel("连接通道 · 未选择设备", 10F, FontStyle.Bold, "text");
            _connChannelLabel.Location = new Point(82, 4);
            _connChannelLabel.Size = new Size(380, 24);
            _connBarPanel.Controls.Add(_connChannelLabel);
            _connHintLabel = MakeCardLabel("USB 插线自动识别；无线点左下角「添加设备」", 8F, FontStyle.Regular, "muted");
            _connHintLabel.Location = new Point(16, 28);
            _connHintLabel.Size = new Size(420, 22);
            _connBarPanel.Controls.Add(_connHintLabel);
            EventHandler layoutConnBar = delegate
            {
                int cw = _connBarPanel.ClientSize.Width, ch = _connBarPanel.ClientSize.Height;
                int btnY = Math.Max(8, (ch - _connChannelSwitchBtn.Height) / 2);
                _connChannelSwitchBtn.Location = new Point(Math.Max(20, cw - 18 - _connChannelSwitchBtn.Width), btnY);
                int tw = Math.Max(120, _connChannelSwitchBtn.Left - _connChannelLabel.Left - 24);
                _connChannelLabel.Width = tw;
                _connHintLabel.Width = Math.Max(120, _connChannelSwitchBtn.Left - 16 - 20);
            };
            _connBarPanel.SizeChanged += layoutConnBar;
            layoutConnBar(null, EventArgs.Empty);

            rightRoot.Controls.Add(appsCard, 0, 3);
            TableLayoutPanel appsLayout = new TableLayoutPanel();
            appsLayout.Dock = DockStyle.Fill;
            appsLayout.ColumnCount = 1;
            appsLayout.RowCount = 3;
            appsLayout.Margin = new Padding(0);
            appsLayout.Tag = "card-panel";
            appsLayout.BackColor = Color.White;
            appsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            appsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            appsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            appsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            appsCard.Controls.Add(appsLayout);
            Panel appsHeader = new Panel();
            appsHeader.Dock = DockStyle.Fill;
            appsHeader.Margin = new Padding(0);
            appsHeader.Tag = "card-panel";
            appsHeader.BackColor = Color.White;
            Label appsTitle = MakeCardLabel("应用投屏", 12F, FontStyle.Bold, "text");
            appsTitle.Location = new Point(0, 2);
            appsTitle.Size = new Size(200, 24);
            Label appsSub = MakeCardLabel("点击图标，直接在电脑上打开应用窗口", 8.5F, FontStyle.Regular, "muted");
            appsSub.Location = new Point(0, 26);
            appsSub.Size = new Size(340, 18);
            appsHeader.Controls.Add(appsTitle);
            appsHeader.Controls.Add(appsSub);
            FlowLayoutPanel appsTools = new FlowLayoutPanel();
            appsTools.FlowDirection = FlowDirection.RightToLeft;
            appsTools.WrapContents = false;
            appsTools.Dock = DockStyle.Right;
            appsTools.Width = 346;
            appsTools.Margin = new Padding(0);
            appsTools.Tag = "card-panel";
            _closeAppButton = MakeModernButton("关闭所有应用投屏", ModernButtonStyle.Outline, "minus", 8.5F, false);
            _closeAppButton.Size = new Size(138, 32);
            _closeAppButton.Margin = new Padding(4, 2, 0, 0);
            _refreshCatalogButton = MakeModernButton("刷新应用", ModernButtonStyle.AccentSoft, "refresh", 8.5F, false);
            _refreshCatalogButton.Size = new Size(98, 32);
            _refreshCatalogButton.Margin = new Padding(4, 2, 0, 0);
            _appCountLabel = MakeCardLabel("0 个应用", 8.5F, FontStyle.Regular, "muted");
            _appCountLabel.TextAlign = ContentAlignment.MiddleRight;
            _appCountLabel.Width = 94;
            _appCountLabel.Height = 32;
            _appCountLabel.Margin = new Padding(0, 2, 4, 0);
            appsTools.Controls.Add(_closeAppButton);
            appsTools.Controls.Add(_refreshCatalogButton);
            appsTools.Controls.Add(_appCountLabel);
            appsHeader.Controls.Add(appsTools);
            appsTools.BringToFront();
            SearchBoxPanel searchCard = new SearchBoxPanel();
            searchCard.Size = new Size(220, 34);
            searchCard.Margin = new Padding(0);
            searchCard.BackColor = UiThemeColors.CardBg(_config != null && _config.NightMode);
            searchCard.Tag = "search-box-panel";
            _appSearchBox = new TextBox();
            _appSearchBox.BorderStyle = BorderStyle.None;
            _appSearchBox.Font = new Font("Microsoft YaHei UI", 9.5F);
            _appSearchBox.AccessibleName = "搜索应用";
            _appSearchBox.Tag = "search-input";
            searchCard.Controls.Add(_appSearchBox);
            Action positionSearchText = delegate
            {
                int tx = 36;
                int tw = Math.Max(80, searchCard.ClientSize.Width - tx - 14);
                _appSearchBox.SetBounds(tx, (searchCard.ClientSize.Height - _appSearchBox.Height) / 2, tw, _appSearchBox.Height);
            };
            searchCard.SizeChanged += delegate { positionSearchText(); };
            positionSearchText();
            _appSearchBox.BringToFront();
            appsHeader.Controls.Add(searchCard);
            searchCard.BringToFront();
            Action layoutAppsHeaderSearch = delegate
            {
                if (appsHeader.IsDisposed || searchCard.IsDisposed) return;
                int rightEdge = appsTools.Left - 12;
                int minLeft = 214;
                int w = Math.Min(240, Math.Max(130, rightEdge - minLeft));
                int left = Math.Max(minLeft, rightEdge - w);
                searchCard.SetBounds(left, (appsHeader.ClientSize.Height - searchCard.Height) / 2, w, searchCard.Height);
            };
            appsHeader.Layout += delegate { layoutAppsHeaderSearch(); };
            appsHeader.SizeChanged += delegate { layoutAppsHeaderSearch(); };
            layoutAppsHeaderSearch();
            appsLayout.Controls.Add(appsHeader, 0, 0);
            Panel appClipHost = new Panel();
            appClipHost.Dock = DockStyle.Fill;
            appClipHost.Margin = new Padding(0);
            appClipHost.Padding = new Padding(0);
            appClipHost.Tag = "card-panel";
            appClipHost.BackColor = Color.White;
            appsLayout.Controls.Add(appClipHost, 0, 1);
            _appFlow = new FlowLayoutPanel();
            _appFlow.AutoScroll = true;
            _appFlow.WrapContents = true;
            _appFlow.FlowDirection = FlowDirection.LeftToRight;
            _appFlow.BorderStyle = BorderStyle.None;
            _appFlow.Padding = new Padding(2, 4, 14, 4);
            _appFlow.BackColor = Color.White;
            _appFlow.Tag = "card-panel";
            _appFlow.AccessibleName = "全部应用图标列表（单击打开）";
            appClipHost.Controls.Add(_appFlow);
            // Keep _appFlow native scrollbar outside clip bounds; set bounds and overlay thumb.
            int sbw = SystemInformation.VerticalScrollBarWidth + 4;
            _appFlow.SetBounds(0, 0, Math.Max(100, appClipHost.ClientSize.Width + sbw), Math.Max(100, appClipHost.ClientSize.Height));
            _appScrollOverlay = new ModernScrollOverlay(appClipHost, _appFlow, "card-panel", false);
            _appLoadingOverlay = new AppLoadingOverlay();
            _appLoadingOverlay.Dock = DockStyle.Fill;
            _appLoadingOverlay.Visible = false;
            _appLoadingOverlay.NightMode = _config != null && _config.NightMode;
            _appLoadingOverlay.AccessibleName = "正在加载应用列表";
            appClipHost.Controls.Add(_appLoadingOverlay);
            _appLoadingOverlay.BringToFront();
            ResizeAppFlowInsideClip(appClipHost);
            appClipHost.SizeChanged += delegate { ResizeAppFlowInsideClip(appClipHost); };
            ResizeAppFlowInsideClip(appClipHost);
            Panel appsFooter = new Panel();
            appsFooter.Dock = DockStyle.Fill;
            appsFooter.Margin = new Padding(0);
            appsFooter.Tag = "card-panel";
            appsFooter.BackColor = Color.White;
            Label appHint = MakeCardLabel("按使用频率排序 · 绿色名称表示窗口正在投屏", 8F, FontStyle.Regular, "muted");
            appHint.Location = new Point(0, 1);
            appHint.Dock = DockStyle.Left;
            appHint.Width = 320;
            _statusLabel = MakeCardLabel("就绪", 8.5F, FontStyle.Regular, "muted");
            _statusLabel.TextAlign = ContentAlignment.MiddleRight;
            _statusLabel.Dock = DockStyle.Right;
            _statusLabel.Width = 420;
            _statusLabel.AccessibleName = "状态栏";
            appsFooter.Controls.Add(_statusLabel);
            appsFooter.Controls.Add(appHint);
            appsLayout.Controls.Add(appsFooter, 0, 2);
            BuildSettingsWindow();
            Resize += delegate { AdjustDeviceTileSize(); };
            _deviceList.SizeChanged += delegate { AdjustDeviceTileSize(); };
            AdjustDeviceTileSize();
        }
        private void ResizeAppFlowInsideClip(Panel appClipHost)
        {
            if (_appFlow == null || _appFlow.IsDisposed) return;
            int wOuter = appClipHost.ClientSize.Width;
            if (wOuter < 80) return;
            int extra = SystemInformation.VerticalScrollBarWidth + 4;
            _appFlow.Padding = new Padding(2, 4, extra + 8, 4);
            _appFlow.ClientSize = new Size(wOuter + extra, Math.Max(10, appClipHost.ClientSize.Height));
        }
        private void AdjustDeviceTileSize()
        {
            if (_deviceList == null || _deviceList.IsDisposed) return;
            int w = _deviceList.ClientSize.Width - 6;
            if (w < 180) w = 246;
            int h = 86;
            if (_deviceList.TileSize.Width != w || _deviceList.TileSize.Height != h)
            {
                _deviceList.TileSize = new Size(w, h);
            }
        }
        private void BuildSettingsWindow()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed) return;
            Form form = new Form();
            form.Text = "画面与音频设置";
            form.ClientSize = new Size(540, 910);
            form.MinimumSize = new Size(540, 580);
            form.StartPosition = FormStartPosition.Manual;
            form.FormBorderStyle = FormBorderStyle.Sizable;
            form.MaximizeBox = false;
            form.MinimizeBox = false;
            form.ShowInTaskbar = false;
            form.KeyPreview = true;
            form.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    CancelSettingsSession();
                    form.Hide();
                }
            };
            form.Font = new Font("Microsoft YaHei UI", 9.5F);
            form.Tag = "settings-dialog";
            form.BackColor = UiThemeColors.WindowBg(false);
            form.FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    CancelSettingsSession();
                    form.Hide();
                }
            };
            // Hidden backing controls for existing config load/save logic.
            _sizeCombo = new ComboBox(); foreach (string label in SizeLabels) _sizeCombo.Items.Add(label);
            _fpsCombo = new ComboBox(); foreach (string label in FpsLabels) _fpsCombo.Items.Add(label);
            _bitrateNum = new NumericUpDown(); _bitrateNum.Minimum = 1; _bitrateNum.Maximum = 100; _bitrateNum.Value = 8;
            _codecCombo = new ComboBox(); foreach (string label in CodecLabels) _codecCombo.Items.Add(label);
            _audioCombo = new ComboBox(); foreach (string label in AudioLabels) _audioCombo.Items.Add(label);
            TableLayoutPanel rootTable = new TableLayoutPanel();
            rootTable.Dock = DockStyle.Fill;
            rootTable.ColumnCount = 1;
            rootTable.RowCount = 3;
            rootTable.Margin = new Padding(0);
            rootTable.Padding = new Padding(0);
            rootTable.Tag = "layout-bg";
            rootTable.BackColor = UiThemeColors.WindowBg(false);
            rootTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            form.Controls.Add(rootTable);
            Panel settingsClipHost = new Panel();
            settingsClipHost.Dock = DockStyle.Fill;
            settingsClipHost.Margin = new Padding(0);
            settingsClipHost.Padding = new Padding(0);
            settingsClipHost.Tag = "layout-bg";
            settingsClipHost.BackColor = UiThemeColors.WindowBg(false);
            rootTable.Controls.Add(settingsClipHost, 0, 1);
            NoFocusScrollPanel scrollHost = new NoFocusScrollPanel();
            scrollHost.AutoScroll = true;
            scrollHost.Margin = new Padding(0);
            scrollHost.Padding = new Padding(0);
            scrollHost.Tag = "scroll-host";
            scrollHost.BackColor = UiThemeColors.WindowBg(false);
            settingsClipHost.Controls.Add(scrollHost);
            settingsClipHost.SizeChanged += delegate
            {
                int ow = settingsClipHost.ClientSize.Width;
                int ex = SystemInformation.VerticalScrollBarWidth + 4;
                if (ow > 80) scrollHost.ClientSize = new Size(ow + ex, Math.Max(10, settingsClipHost.ClientSize.Height));
            };
            int sbPush = SystemInformation.VerticalScrollBarWidth + 4;
            scrollHost.ClientSize = new Size(Math.Max(120, settingsClipHost.ClientSize.Width + sbPush), Math.Max(10, settingsClipHost.ClientSize.Height));
            _settingsScrollHost = scrollHost;
            // Dock=Top so card width always follows viewport width (including scrollbar reduction).
            TableLayoutPanel contentTable = new TableLayoutPanel();
            contentTable.Dock = DockStyle.Top;
            contentTable.Height = 1028;
            contentTable.ColumnCount = 1;
            contentTable.RowCount = 4;
            contentTable.Margin = new Padding(0);
            contentTable.Padding = new Padding(0, 0, SystemInformation.VerticalScrollBarWidth + 4, 0);
            contentTable.Tag = "layout-bg";
            contentTable.BackColor = UiThemeColors.WindowBg(false);
            contentTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            contentTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 308));
            contentTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
            contentTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 246));
            contentTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 310));
            scrollHost.Controls.Add(contentTable);
            // Header row
            Panel headerArea = new Panel();
            headerArea.Dock = DockStyle.Fill;
            headerArea.Margin = new Padding(20, 2, 20, 0);
            headerArea.Tag = "layout-bg";
            Label tagLabel = MakeCardLabel("SETTINGS", 8.5F, FontStyle.Bold, "accent");
            tagLabel.Location = new Point(2, 4);
            tagLabel.Size = new Size(160, 18);
            tagLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            Label titleLabel = MakeCardLabel("设置", 17F, FontStyle.Bold, "text");
            titleLabel.Location = new Point(0, 22);
            titleLabel.Size = new Size(220, 42);
            headerArea.Controls.Add(tagLabel);
            headerArea.Controls.Add(titleLabel);
            rootTable.Controls.Add(headerArea, 0, 0);
            // Card 1: sliders
            ModernCardPanel sliderCard = new ModernCardPanel();
            sliderCard.Dock = DockStyle.Fill;
            sliderCard.Margin = new Padding(20, 0, 20, 12);
            sliderCard.CornerRadius = 22f;
            sliderCard.Padding = new Padding(20, 8, 20, 8);
            contentTable.Controls.Add(sliderCard, 0, 0);
            TableLayoutPanel sliderStack = new TableLayoutPanel();
            sliderStack.Dock = DockStyle.Fill;
            sliderStack.ColumnCount = 1;
            sliderStack.RowCount = 3;
            sliderStack.Margin = new Padding(0);
            sliderStack.Tag = "card-panel";
            sliderStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) sliderStack.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
            _sizeSlider = new ModernSlider { Caption = "分辨率上限（长边）", StopCount = SizeSliderVals.Length, TickLabels = new string[] { "1024", "1280", "1600", "1920", "2K", "原生" }, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 2), AccessibleName = "分辨率上限" };
            _fpsSlider = new ModernSlider { Caption = "帧率上限", StopCount = FpsSliderVals.Length, TickLabels = new string[] { "30", "60", "90", "120", "144", "不限" }, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 2), AccessibleName = "帧率上限" };
            _bitrateSlider = new ModernSlider { Caption = "视频码率", StopCount = BitrateSliderVals.Length, TickLabels = new string[] { "2", "8", "16", "24" }, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 2), AccessibleName = "视频码率" };
            _sizeSlider.SelectedIndexChanged += delegate
            {
                if (_syncingModernSettings) return;
                int vi = SizeSliderVals[_sizeSlider.SelectedIndex];
                _sizeCombo.SelectedIndex = Array.IndexOf(SizeValues, vi);
                SyncModernSettingsFromBackings();
            };
            _fpsSlider.SelectedIndexChanged += delegate
            {
                if (_syncingModernSettings) return;
                int fv = FpsSliderVals[_fpsSlider.SelectedIndex];
                _fpsCombo.SelectedIndex = Array.IndexOf(FpsValues, fv);
                SyncModernSettingsFromBackings();
            };
            _bitrateSlider.SelectedIndexChanged += delegate
            {
                if (_syncingModernSettings) return;
                _bitrateNum.Value = BitrateSliderVals[_bitrateSlider.SelectedIndex];
                SyncModernSettingsFromBackings();
            };
            sliderStack.Controls.Add(_sizeSlider, 0, 0);
            sliderStack.Controls.Add(_fpsSlider, 0, 1);
            sliderStack.Controls.Add(_bitrateSlider, 0, 2);
            sliderCard.Controls.Add(sliderStack);
            // Card 2: dropdowns
            ModernCardPanel dropdownCard = new ModernCardPanel();
            dropdownCard.Dock = DockStyle.Fill;
            dropdownCard.Margin = new Padding(20, 0, 20, 12);
            dropdownCard.CornerRadius = 22f;
            dropdownCard.Padding = new Padding(18, 6, 18, 6);
            contentTable.Controls.Add(dropdownCard, 0, 1);
            TableLayoutPanel ddRows = new TableLayoutPanel();
            ddRows.Dock = DockStyle.Fill;
            ddRows.ColumnCount = 1;
            ddRows.RowCount = 2;
            ddRows.Margin = new Padding(0);
            ddRows.Tag = "card-panel";
            ddRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ddRows.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            ddRows.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            dropdownCard.Controls.Add(ddRows);
            _codecDropdown = new ModernDropdown { Caption = "视频编码", Size = new Size(166, 34), Anchor = AnchorStyles.Top | AnchorStyles.Left };
            _codecDropdown.Items.AddRange(new string[] { "H.264 (默认)", "H.265 (高画质)" });
            _codecDropdown.SelectedIndexChanged += delegate
            {
                if (_syncingModernSettings) return;
                _codecCombo.SelectedIndex = _codecDropdown.SelectedIndex;
                SyncModernSettingsFromBackings();
            };
            Panel codecRow = MakeDropdownRow("视频编码", "H.264 延迟更低，H.265 压缩率更高", _codecDropdown);
            ddRows.Controls.Add(codecRow, 0, 0);
            _audioDropdown = new ModernDropdown { Caption = "投屏音频", Size = new Size(166, 34), Anchor = AnchorStyles.Top | AnchorStyles.Left };
            _audioDropdown.Items.AddRange(new string[] { "仅电脑播放", "仅设备播放", "两边同时播放" });
            _audioDropdown.SelectedIndexChanged += delegate
            {
                if (_syncingModernSettings) return;
                _audioCombo.SelectedIndex = _audioDropdown.SelectedIndex;
                SyncModernSettingsFromBackings();
            };
            Panel audioRow = MakeDropdownRow("投屏音频", "默认仅由电脑播放投屏音频", _audioDropdown);
            ddRows.Controls.Add(audioRow, 0, 1);
            // Card 3: toggle rows
            ModernCardPanel toggleCard = new ModernCardPanel();
            toggleCard.Dock = DockStyle.Fill;
            toggleCard.Margin = new Padding(20, 0, 20, 10);
            toggleCard.CornerRadius = 22f;
            toggleCard.Padding = new Padding(18, 6, 18, 6);
            contentTable.Controls.Add(toggleCard, 0, 2);
            TableLayoutPanel toggleRows = new TableLayoutPanel();
            toggleRows.Dock = DockStyle.Fill;
            toggleRows.ColumnCount = 1;
            toggleRows.RowCount = 3;
            toggleRows.Margin = new Padding(0);
            toggleRows.Tag = "card-panel";
            toggleRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) toggleRows.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
            _topCheck = new SwitchCheckBox();
            _topCheck.AccessibleName = "投屏窗口置顶";
            _topCheck.Size = new Size(40, 22);
            _topCheck.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _destroyAppCheck = new SwitchCheckBox();
            _destroyAppCheck.AccessibleName = "关闭时销毁应用";
            _destroyAppCheck.Size = new Size(40, 22);
            _destroyAppCheck.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _restoreMainCheck = new SwitchCheckBox();
            _restoreMainCheck.AccessibleName = "关闭时切回主屏原有应用";
            _restoreMainCheck.Size = new Size(40, 22);
            _restoreMainCheck.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            toggleRows.Controls.Add(MakeSettingSwitchRow("投屏窗口置顶", "始终显示在其他窗口上方", _topCheck), 0, 0);
            toggleRows.Controls.Add(MakeSettingSwitchRow("关闭时销毁应用", "不保留应用页面与后台进程", _destroyAppCheck), 0, 1);
            toggleRows.Controls.Add(MakeSettingSwitchRow("关闭时切回主屏原有应用", "结束投屏后恢复主屏界面", _restoreMainCheck), 0, 2);
            toggleCard.Controls.Add(toggleRows);
            // Card 4: presets & advanced display/control switches
            ModernCardPanel advCard = new ModernCardPanel();
            advCard.Dock = DockStyle.Fill;
            advCard.Margin = new Padding(20, 0, 20, 10);
            advCard.CornerRadius = 22f;
            advCard.Padding = new Padding(18, 8, 18, 8);
            contentTable.Controls.Add(advCard, 0, 3);
            Label advTitle = MakeCardLabel("高级画面与控制", 10.5F, FontStyle.Bold, "text");
            advTitle.Location = new Point(18, 10);
            advTitle.Size = new Size(260, 24);
            advCard.Controls.Add(advTitle);
            _presetHintLabel = MakeCardLabel("点下方场景预设快速填充参数", 8.2F, FontStyle.Regular, "muted");
            _presetHintLabel.Location = new Point(18, 34);
            _presetHintLabel.Size = new Size(400, 20);
            advCard.Controls.Add(_presetHintLabel);
            string[,] presetDefs = new string[,] { { "高清均衡", "balanced" }, { "省电阅读", "reader" }, { "高帧游戏", "game" } };
            for (int i = 0; i < 3; i++)
            {
                string pk = presetDefs[i, 1];
                ModernButton pb = MakeModernButton(presetDefs[i, 0], ModernButtonStyle.AccentSoft, "", 9F, false);
                pb.Location = new Point(18 + i * 128, 56);
                pb.Size = new Size(118, 34);
                pb.CornerRadius = 17;
                pb.AccessibleName = "场景预设-" + presetDefs[i, 0];
                string capturedPk = pk;
                pb.Click += delegate { ApplyScenePreset(capturedPk); };
                advCard.Controls.Add(pb);
            }
            TableLayoutPanel advRows = new TableLayoutPanel();
            advRows.Location = new Point(18, 96);
            advRows.Size = new Size(398, 190);
            advRows.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            advRows.ColumnCount = 1;
            advRows.RowCount = 4;
            advRows.Margin = new Padding(0);
            advRows.Tag = "card-panel";
            advRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 4; i++) advRows.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
            _turnScreenOffCheck = new SwitchCheckBox { Size = new Size(40, 22), AccessibleName = "3分钟后关闭屏幕" };
            _stayAwakeCheck = new SwitchCheckBox { Size = new Size(40, 22), AccessibleName = "投屏时保持设备唤醒" };
            _showTouchesCheck = new SwitchCheckBox { Size = new Size(40, 22), AccessibleName = "显示触摸点" };
            advRows.Controls.Add(MakeSettingSwitchRow("3 分钟后关闭屏幕", "连接设备满 3 分钟后关闭屏幕，电脑照常显示", _turnScreenOffCheck), 0, 0);
            advRows.Controls.Add(MakeSettingSwitchRow("投屏时保持设备唤醒", "防止设备休眠导致连接中断", _stayAwakeCheck), 0, 1);
            advRows.Controls.Add(MakeSettingSwitchRow("显示触摸点", "投屏画面显示手指触点（演示/教学）", _showTouchesCheck), 0, 2);
            _closeToTrayCheck = new SwitchCheckBox { Size = new Size(40, 22), Checked = _config != null && _config.CloseToTray, AccessibleName = "关闭窗口时最小化到托盘" };
            advRows.Controls.Add(MakeSettingSwitchRow("关闭窗口时最小化到托盘", "勾选后点 × 收进托盘后台运行；不勾选点 × 直接退出程序", _closeToTrayCheck), 0, 3);
            advCard.Controls.Add(advRows);
            advCard.Resize += delegate { advRows.Width = Math.Max(260, advCard.ClientSize.Width - 36); };
            advRows.Width = Math.Max(260, advCard.ClientSize.Width - 36);

            // Bottom bar with uniform-height buttons (Cancel narrower, Save wider)
            Panel bottomBar = new Panel();
            bottomBar.Dock = DockStyle.Fill;
            bottomBar.Margin = new Padding(0);
            bottomBar.Padding = new Padding(0);
            bottomBar.Tag = "layout-bg";
            rootTable.Controls.Add(bottomBar, 0, 2);
            ModernButton resetDialogBtn = MakeModernButton("恢复默认", ModernButtonStyle.Outline, "", 9.5F, false);
            resetDialogBtn.Size = new Size(104, 40);
            resetDialogBtn.Margin = new Padding(0);
            resetDialogBtn.CornerRadius = 20;
            resetDialogBtn.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            resetDialogBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            resetDialogBtn.Location = new Point(20, 14);
            resetDialogBtn.Click += delegate
            {
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null) return;
                dev.Settings = new VideoSettings();
                LoadSettingsForSelectedDevice();
                UpdateUiState();
                SyncModernSettingsFromBackings();
            };
            bottomBar.Controls.Add(resetDialogBtn);
            ModernButton cancelBtn = MakeModernButton("取消", ModernButtonStyle.Outline, "", 9.5F, false);
            cancelBtn.Size = new Size(88, 40);
            cancelBtn.Margin = new Padding(0);
            cancelBtn.CornerRadius = 20;
            cancelBtn.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            cancelBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            cancelBtn.Click += delegate { form.Hide(); CancelSettingsSession(); };
            bottomBar.Controls.Add(cancelBtn);
            ModernButton saveBtn = MakeModernButton("保存设置", ModernButtonStyle.Primary, "", 9.5F, true);
            saveBtn.Size = new Size(124, 40);
            saveBtn.Margin = new Padding(0);
            saveBtn.CornerRadius = 20;
            saveBtn.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            saveBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            saveBtn.Click += delegate { CommitSettingsSession(); form.Hide(); };
            bottomBar.Controls.Add(saveBtn);
            Action layoutBottom = delegate()
            {
                int w = bottomBar.ClientSize.Width;
                if (w < 320) return;
                int top = Math.Max(10, (bottomBar.ClientSize.Height - 40) / 2);
                saveBtn.SetBounds(w - 20 - saveBtn.Width, top, saveBtn.Width, 40);
                cancelBtn.SetBounds(saveBtn.Left - 10 - cancelBtn.Width, top, cancelBtn.Width, 40);
                resetDialogBtn.SetBounds(20, top, resetDialogBtn.Width, 40);
            };
            bottomBar.SizeChanged += delegate { layoutBottom(); };
            layoutBottom();
            saveBtn.BringToFront();
            cancelBtn.BringToFront();
            resetDialogBtn.BringToFront();
            _settingsScrollOverlay = new ModernScrollOverlay(settingsClipHost, scrollHost, "layout-bg", true);
            _settingsForm = form;
        }
        private Panel MakeDropdownRow(string title, string subtitle, ModernDropdown dropdown)
        {
            Panel row = new Panel();
            row.Dock = DockStyle.Fill;
            row.Margin = new Padding(0);
            row.Tag = "card-panel";
            Label t = MakeCardLabel(title, 10F, FontStyle.Bold, "text");
            t.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            Label sub = MakeCardLabel(subtitle, 8F, FontStyle.Regular, "muted");
            sub.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            dropdown.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            row.Controls.Add(t);
            row.Controls.Add(sub);
            row.Controls.Add(dropdown);
            dropdown.BringToFront();
            Action layoutRow = delegate()
            {
                int rh = row.ClientSize.Height;
                if (rh <= 0) return;
                t.SetBounds(0, Math.Max(2, rh / 2 - 24), 212, 22);
                sub.SetBounds(0, Math.Max(24, rh / 2 - 1), 212, 20);
                dropdown.SetBounds(row.ClientSize.Width - dropdown.Width, (rh - dropdown.Height) / 2, dropdown.Width, dropdown.Height);
            };
            row.SizeChanged += delegate { layoutRow(); };
            layoutRow();
            return row;
        }
        private Panel MakeSettingSwitchRow(string title, string subtitle, SwitchCheckBox switchBox)
        {
            Panel row = new Panel();
            row.Dock = DockStyle.Fill;
            row.Margin = new Padding(0);
            row.Tag = "card-panel";
            Label t = MakeCardLabel(title, 10F, FontStyle.Bold, "text");
            t.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            Label sub = MakeCardLabel(subtitle, 8F, FontStyle.Regular, "muted");
            sub.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            switchBox.Size = new Size(40, 22);
            switchBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            row.Controls.Add(t);
            row.Controls.Add(sub);
            row.Controls.Add(switchBox);
            switchBox.BringToFront();
            Action layoutRow = delegate()
            {
                int rh = row.ClientSize.Height;
                if (rh <= 0) return;
                int lw = Math.Max(80, row.ClientSize.Width - 64);
                t.SetBounds(0, Math.Max(2, rh / 2 - 23), lw, 22);
                sub.SetBounds(0, Math.Max(24, rh / 2 - 1), lw, 20);
                switchBox.SetBounds(row.ClientSize.Width - 44, (rh - 22) / 2, 40, 22);
            };
            row.SizeChanged += delegate { layoutRow(); };
            layoutRow();
            return row;
        }
        private static VideoSettings CloneSettingsCopy(VideoSettings s)
        {
            VideoSettings c = new VideoSettings();
            if (s == null) return c;
            c.MaxSize = s.MaxSize;
            c.MaxFps = s.MaxFps;
            c.VideoBitRateMbps = s.VideoBitRateMbps;
            c.VideoCodec = s.VideoCodec;
            c.AudioMode = s.AudioMode;
            c.AlwaysOnTop = s.AlwaysOnTop;
            c.DestroyAppOnClose = s.DestroyAppOnClose;
            c.RestorePreviousMainOnClose = s.RestorePreviousMainOnClose;
            c.TurnScreenOff = s.TurnScreenOff;
            c.StayAwake = s.StayAwake;
            c.ShowTouches = s.ShowTouches;
            return c;
        }
        private static void CopySettingsInto(VideoSettings dest, VideoSettings src)
        {
            if (dest == null || src == null) return;
            dest.MaxSize = src.MaxSize;
            dest.MaxFps = src.MaxFps;
            dest.VideoBitRateMbps = src.VideoBitRateMbps;
            dest.VideoCodec = src.VideoCodec;
            dest.AudioMode = src.AudioMode;
            dest.AlwaysOnTop = src.AlwaysOnTop;
            dest.DestroyAppOnClose = src.DestroyAppOnClose;
            dest.RestorePreviousMainOnClose = src.RestorePreviousMainOnClose;
            dest.TurnScreenOff = src.TurnScreenOff;
            dest.StayAwake = src.StayAwake;
            dest.ShowTouches = src.ShowTouches;
        }
        private void BeginSettingsSession()
        {
            DeviceConfig dev = GetSelectedDevice();
            _settingsSessionDeviceId = dev != null ? dev.Id : null;
            _settingsSnapshot = dev != null ? CloneSettingsCopy(dev.Settings) : null;
            _settingsSessionActive = true;
            SyncModernSettingsFromBackings();
        }
        private void CancelSettingsSession()
        {
            if (_settingsSessionActive && _settingsSnapshot != null && _settingsSessionDeviceId != null)
            {
                DeviceConfig dev = FindDeviceById(_settingsSessionDeviceId);
                if (dev != null) CopySettingsInto(dev.Settings, _settingsSnapshot);
            }
            _settingsSessionActive = false;
            _settingsSnapshot = null;
            LoadSettingsForSelectedDevice();
            UpdateUiState();
        }
        private void CommitSettingsSession()
        {
            _settingsSessionActive = false;
            _settingsSnapshot = null;
            if (_closeToTrayCheck != null && _config != null) _config.CloseToTray = _closeToTrayCheck.Checked;
                        SaveConfigSafe("settings-save");
                        UpdateUiState();
                        SendAudioStateToPhone(GetSelectedDevice());
                        SetStatus("画面与音频设置已保存（重新打开对应投屏窗口后生效）。");
        }
        private void SyncModernSettingsFromBackings()
        {
            if (_sizeSlider == null || _sizeCombo == null) return;
            _syncingModernSettings = true;
            try
            {
                int sv = SizeValues[Math.Max(0, _sizeCombo.SelectedIndex)];
                int sIdx = Array.IndexOf(SizeSliderVals, sv);
                if (sIdx >= 0) _sizeSlider.SelectedIndex = sIdx;
                _sizeSlider.ValueText = sv == 0 ? "原生" : sv + " px";
                int fv = FpsValues[Math.Max(0, _fpsCombo.SelectedIndex)];
                int fIdx = Array.IndexOf(FpsSliderVals, fv);
                if (fIdx >= 0) _fpsSlider.SelectedIndex = fIdx;
                _fpsSlider.ValueText = fv == 0 ? "不限" : fv + " fps";
                int bv = (int)_bitrateNum.Value;
                int nearestIdx = 0;
                int bestDiff = int.MaxValue;
                for (int i = 0; i < BitrateSliderVals.Length; i++)
                {
                    int diff = Math.Abs(BitrateSliderVals[i] - bv);
                    if (diff < bestDiff) { bestDiff = diff; nearestIdx = i; }
                }
                _bitrateSlider.SelectedIndex = nearestIdx;
                _bitrateSlider.ValueText = bv + " Mbps";
                if (_codecDropdown != null && _codecCombo.SelectedIndex >= 0)
                    _codecDropdown.SelectedIndex = Math.Min(_codecDropdown.Items.Count - 1, _codecCombo.SelectedIndex);
                if (_audioDropdown != null && _audioCombo.SelectedIndex >= 0)
                    _audioDropdown.SelectedIndex = Math.Min(_audioDropdown.Items.Count - 1, _audioCombo.SelectedIndex);
            }
            finally
            {
                _syncingModernSettings = false;
            }
        }
        private void WireEvents()
        {
            _deviceList.SelectedIndexChanged += DeviceSelectionChanged;
            _deviceList.DoubleClick += async (sender, args) => { await StartOrActivateWholeAsync(); };
            _appSearchBox.TextChanged += delegate { RenderAppList(); };
            _refreshCatalogButton.Click += async (sender, args) => { await RefreshCatalogFromButtonAsync(); };
            _closeAppButton.Click += delegate { StopAllSelectedDeviceApps(); };
            _sizeCombo.SelectedIndexChanged += SettingsControlChanged;
            _fpsCombo.SelectedIndexChanged += SettingsControlChanged;
            _bitrateNum.ValueChanged += SettingsControlChanged;
            _codecCombo.SelectedIndexChanged += SettingsControlChanged;
            _audioCombo.SelectedIndexChanged += SettingsControlChanged;
            _topCheck.CheckedChanged += SettingsControlChanged;
            _destroyAppCheck.CheckedChanged += SettingsControlChanged;
            _restoreMainCheck.CheckedChanged += SettingsControlChanged;
            if (_turnScreenOffCheck != null) _turnScreenOffCheck.CheckedChanged += SettingsControlChanged;
            if (_stayAwakeCheck != null) _stayAwakeCheck.CheckedChanged += SettingsControlChanged;
            if (_showTouchesCheck != null) _showTouchesCheck.CheckedChanged += SettingsControlChanged;
            _autoOpenCheck.CheckedChanged += AutoOpenSettingChanged;
            _nightModeCheck.CheckedChanged += NightModeChanged;
            _detailLogCheck.CheckedChanged += DetailedLoggingChanged;
            ComboBox[] themedCombos = new ComboBox[] { _sizeCombo, _fpsCombo, _codecCombo, _audioCombo };
            foreach (ComboBox combo in themedCombos)
            {
                combo.DrawMode = DrawMode.OwnerDrawFixed;
                combo.ItemHeight = 20;
                combo.DrawItem += ThemeComboDrawItem;
            }
            _deviceList.DrawItem += DeviceListDrawItem;
            _deviceList.DrawSubItem += delegate(object sender, DrawListViewSubItemEventArgs e) { e.DrawDefault = false; };
            _addButton.Click += delegate { ShowPairAddDialog(true, "", 5555); };
            _startScreenButton.Click += async (sender, args) => { await ToggleWholeMirrorFromMainAsync(); };
            _heroFullscreenButton.Click += async (sender, args) =>
            {
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null) return;
                _heroFullscreenButton.Enabled = false;
                try
                {
                    string reason = await ToggleWholeMirrorFullscreenForTabletRequestAsync(dev);
                    if (reason.Length > 0) SetStatus("切换全屏未成功，请确认整机投屏窗口已经打开。");
                }
                finally
                {
                    if (!_closing) UpdateUiState();
                }
            };
            _settingsButton.Click += delegate { ShowSettingsWindow(); };
            _viewLogButton.Click += ViewLog;
        }
        private ThemePalette CurrentPalette
        {
            get { return AppTheme.For(_config != null && _config.NightMode); }
        }
        private void HookThemedBorder(Control control)
        {
            Panel panel = control as Panel;
            if (panel != null) panel.BorderStyle = BorderStyle.None;
            control.Paint += delegate(object sender, PaintEventArgs e)
            {
                ThemePalette palette = CurrentPalette;
                using (Pen pen = new Pen(palette.CardBorder))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(0, control.ClientSize.Width - 1), Math.Max(0, control.ClientSize.Height - 1));
                }
            };
        }
        private void NightModeChanged(object sender, EventArgs e)
        {
            if (_config == null || _nightModeCheck == null) return;
            bool night = _nightModeCheck.Checked;
            if (_config.NightMode == night) return;
            _config.NightMode = night;
            SaveConfigSafe("NightMode");
            AppLog.Write("NightMode=" + (night ? "true" : "false"));
            ApplyTheme();
            SetStatus(night ? "已切换为夜间模式。" : "已切换为日间模式。");
        }
        private void DetailedLoggingChanged(object sender, EventArgs e)
        {
            if (_config == null || _detailLogCheck == null) return;
            bool enabled = _detailLogCheck.Checked;
            if (_config.DetailedLogging == enabled) return;
            _config.DetailedLogging = enabled;
            SaveConfigSafe("DetailedLogging");
            ApplyDetailedLoggingState(enabled, false);
            SetStatus(enabled ? "详细日志模式已开启：诊断信息写入管理器日志。" : "详细日志模式已关闭。");
        }
        private void ApplyDetailedLoggingState(bool enabled, bool startup)
        {
            _detailedLogging = enabled;
            int generation = System.Threading.Interlocked.Increment(ref _detailWatchdogGeneration);
            if (!enabled)
            {
                if (!startup) AppLog.Write("Detailed logging mode disabled.");
                return;
            }
            System.Threading.Interlocked.Exchange(ref _detailHeartbeatTick, Environment.TickCount);
            AppLog.Write("Detailed logging mode " + (startup ? "enabled at startup." : "enabled."));
            DetailLog("Environment: os=" + Environment.OSVersion.VersionString
                + ", pid=" + Process.GetCurrentProcess().Id
                + ", dataRoot=" + DataPaths.LocalRoot
                + ", portable=" + DataPaths.IsPortable
                + ", devices=" + (_config == null ? 0 : _config.Devices.Count)
                + ", sessions=" + _sessions.Count);
            System.Threading.Thread watchdog = new System.Threading.Thread(delegate() { DetailWatchdogLoop(generation); });
            watchdog.IsBackground = true;
            watchdog.Name = "LinkMirror-DetailWatchdog";
            watchdog.Start();
        }
        private void DetailLog(string message)
        {
            if (!_detailedLogging || string.IsNullOrEmpty(message)) return;
            try { AppLog.Write("[DETAIL] " + message); } catch { }
        }
        private void DetailWatchdogLoop(int generation)
        {
            bool stalled = false;
            int stallStartTick = 0;
            int lastStallLogTick = 0;
            while (generation == _detailWatchdogGeneration && _detailedLogging)
            {
                System.Threading.Thread.Sleep(300);
                if (generation != _detailWatchdogGeneration || !_detailedLogging) break;
                int now = Environment.TickCount;
                int last = System.Threading.Volatile.Read(ref _detailHeartbeatTick);
                int elapsed = unchecked(now - last);
                if (elapsed > 1500)
                {
                    if (!stalled)
                    {
                        stalled = true;
                        stallStartTick = unchecked(now - elapsed);
                        lastStallLogTick = now;
                        LogDetailStall(elapsed);
                    }
                    else if (unchecked(now - lastStallLogTick) >= 3000)
                    {
                        lastStallLogTick = now;
                        LogDetailStall(elapsed);
                    }
                }
                else if (stalled)
                {
                    stalled = false;
                    DetailLog("UI heartbeat recovered after ~" + unchecked(now - stallStartTick) + "ms stall.");
                }
            }
        }
        private void LogDetailStall(int elapsedMs)
        {
            try
            {
                Process process = Process.GetCurrentProcess();
                process.Refresh();
                int scrcpyCount = 0;
                try { scrcpyCount = Process.GetProcessesByName("scrcpy").Length; } catch { }
                DetailLog("UI heartbeat stalled ~" + elapsedMs + "ms: stage=" + (_detailStage ?? "")
                    + ", workingSetMB=" + (process.WorkingSet64 / 1048576)
                    + ", privateMB=" + (process.PrivateMemorySize64 / 1048576)
                    + ", threads=" + process.Threads.Count
                    + ", handles=" + process.HandleCount
                    + ", cpuSec=" + process.TotalProcessorTime.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture)
                    + ", scrcpyProcesses=" + scrcpyCount);
            }
            catch (Exception ex)
            {
                DetailLog("UI heartbeat stall logging failed: " + ex.Message);
            }
        }
        private void ApplyTheme()
        {
            if (_config == null) return;
            ThemePalette palette = CurrentPalette;
            SuspendLayout();
            try
            {
                BackColor = palette.WindowBg;
                ForeColor = palette.Text;
                foreach (Control control in Controls) ApplyThemeToControl(control, palette);
                if (_settingsForm != null && !_settingsForm.IsDisposed)
                {
                    ApplyThemeToControl(_settingsForm, palette);
                    if (_settingsForm.IsHandleCreated)
                    {
                        try { WindowNative.ApplyWindowTitleBarTheme(_settingsForm.Handle, palette.Dark); } catch { }
                    }
                }
            }
            finally
            {
                ResumeLayout(false);
            }
            ApplyThemeToAppTiles();
            if (_appFlow != null && !_appFlow.IsDisposed)
            {
                _appFlow.BackColor = palette.CardBg;
                _appFlow.Refresh();
            }
            if (_appLoadingOverlay != null && !_appLoadingOverlay.IsDisposed)
            {
                _appLoadingOverlay.NightMode = palette.Dark;
                _appLoadingOverlay.BackColor = palette.CardBg;
                _appLoadingOverlay.Invalidate();
            }
            if (_appFlow != null)
            {
                foreach (Control tileControl in _appFlow.Controls)
                {
                    if (tileControl is AppTileButton) tileControl.Refresh();
                }
            }
            if (_deviceList != null) { _deviceList.Invalidate(); _deviceList.Update(); }
            if (_heroBanner != null) _heroBanner.Invalidate();
            foreach (WindowOverlayState state in _overlays.Values)
            {
                if (state.SideBar != null) state.SideBar.ApplyTheme(palette.Dark);
                if (state.NavBar != null) state.NavBar.ApplyTheme(palette.Dark);
                if (state.Hwnd != IntPtr.Zero && WindowNative.IsWindow(state.Hwnd)) EnsureSessionTitleBarTheme(state, state.Hwnd);
            }
            if (_toast != null && !_toast.IsDisposed) _toast.ApplyTheme(palette.Dark);
            if (IsHandleCreated)
            {
                try { WindowNative.ApplyWindowTitleBarTheme(Handle, palette.Dark); }
                catch (Exception ex) { AppLog.Write("Main window title bar theme failed: " + ex.Message); }
            }
            Invalidate(true);
            if (_appFlow != null) _appFlow.Invalidate(true);
            if (_deviceList != null)
            {
                ApplyScrollbarTheme(_deviceList, palette.Dark);
                _deviceList.Invalidate();
            }
        }
        private static void ApplyScrollbarTheme(Control control, bool dark)
        {
            if (control == null || control.IsDisposed) return;
            try
            {
                IntPtr handle = control.Handle;
                if (handle != IntPtr.Zero)
                {
                    WindowNative.SetWindowTheme(handle, dark ? "DarkMode_Explorer" : null, null);
                    control.Invalidate();
                }
            }
            catch { }
        }
        private void ApplyThemeToControl(Control control, ThemePalette palette)
        {
            if (control == null) return;
            string role = control.Tag as string;
            if (control is AppTileButton) return;
            ModernButton modernButton = control as ModernButton;
            if (modernButton != null)
            {
                modernButton.NightMode = palette.Dark;
                modernButton.Invalidate();
                return;
            }
            ModernSlider modernSlider = control as ModernSlider;
            if (modernSlider != null)
            {
                modernSlider.NightMode = palette.Dark;
                modernSlider.Invalidate();
                return;
            }
            ModernDropdown modernDropdown = control as ModernDropdown;
            if (modernDropdown != null)
            {
                modernDropdown.NightMode = palette.Dark;
                modernDropdown.Invalidate();
                return;
            }
            SwitchCheckBox modernSwitch = control as SwitchCheckBox;
            if (modernSwitch != null)
            {
                modernSwitch.NightMode = palette.Dark;
                modernSwitch.Invalidate();
                return;
            }
            HeroBannerPanel hero = control as HeroBannerPanel;
            if (hero != null)
            {
                hero.NightMode = palette.Dark;
                hero.Invalidate();
                foreach (Control child in hero.Controls) ApplyThemeToControl(child, palette);
                return;
            }
            Form formControl = control as Form;
            if (formControl != null)
            {
                formControl.BackColor = palette.Dark ? UiThemeColors.WindowBg(true) : palette.DialogBg;
                formControl.ForeColor = palette.Text;
                foreach (Control child in formControl.Controls) ApplyThemeToControl(child, palette);
                formControl.Invalidate();
                return;
            }
            SearchBoxPanel sbp = control as SearchBoxPanel;
            if (sbp != null)
            {
                sbp.BackColor = palette.CardBg;
                sbp.Invalidate();
                foreach (Control child in sbp.Controls) ApplyThemeToControl(child, palette);
                return;
            }
            ModernCardPanel card = control as ModernCardPanel;
            if (card != null)
            {
                bool soft = role == "soft-card";
                card.BackColor = soft ? UiThemeColors.SoftPanelBg(palette.Dark) : palette.CardBg;
                card.BorderColor = role == "search-card" ? (palette.Dark ? palette.CardBorder : Color.FromArgb(226, 232, 242)) : palette.CardBorder;
                foreach (Control child in card.Controls) ApplyThemeToControl(child, palette);
                card.Invalidate();
                return;
            }
            if (role == "scroll-host")
            {
                control.BackColor = palette.WindowBg;
                control.ForeColor = palette.Text;
            }
            else if (role == "layout-bg" || role == "card-panel")
            {
                control.BackColor = role == "layout-bg" ? palette.WindowBg : palette.CardBg;
                control.ForeColor = palette.Text;
            }
            else if (role == "soft-panel")
            {
                control.BackColor = UiThemeColors.SoftPanelBg(palette.Dark);
                control.ForeColor = palette.Text;
            }
            else if (control is TableLayoutPanel || control is FlowLayoutPanel || control is Panel)
            {
                control.BackColor = palette.CardBg;
                control.ForeColor = palette.Text;
            }
            if (control is Label)
            {
                Label label = (Label)control;
                label.BackColor = Color.Transparent;
                if (role == "muted" || role == "layout-muted") label.ForeColor = palette.Muted;
                else if (role == "success") label.ForeColor = UiThemeColors.SuccessText(palette.Dark);
                else if (role == "accent") label.ForeColor = palette.Accent;
                else label.ForeColor = palette.Text;
            }
            else if (control is TextBoxBase)
            {
                TextBoxBase textBox = (TextBoxBase)control;
                textBox.BackColor = role == "search-input" ? palette.CardBg : palette.InputBg;
                textBox.ForeColor = palette.Text;
                textBox.BorderStyle = BorderStyle.None;
            }
            else if (control is ComboBox)
            {
                ComboBox combo = (ComboBox)control;
                combo.FlatStyle = FlatStyle.Flat;
                combo.BackColor = palette.InputBg;
                combo.ForeColor = palette.Text;
                combo.Invalidate();
            }
            else if (control is NumericUpDown)
            {
                control.BackColor = palette.InputBg;
                control.ForeColor = palette.Text;
            }
            else if (control is CheckBox)
            {
                CheckBox cb = (CheckBox)control;
                cb.BackColor = role == "check-form" ? palette.WindowBg : palette.CardBg;
                cb.ForeColor = palette.Text;
                cb.FlatStyle = FlatStyle.Flat;
            }
            else if (control is ListView)
            {
                control.BackColor = palette.CardBg;
                control.ForeColor = palette.Text;
                ((ListView)control).OwnerDraw = true;
            }
            foreach (Control child in control.Controls) ApplyThemeToControl(child, palette);
        }
        private void ApplyThemeToAppTiles()
        {
            if (_appFlow == null) return;
            ThemePalette palette = CurrentPalette;
            DeviceConfig dev = GetSelectedDevice();
            foreach (Control control in _appFlow.Controls)
            {
                AppTileButton tile = control as AppTileButton;
                if (tile != null)
                {
                    AppInfo app = tile.Tag as AppInfo;
                    if (app == null) continue;
                    bool selected = _selectedAppPackage != null && string.Equals(app.Package, _selectedAppPackage, StringComparison.OrdinalIgnoreCase);
                    bool open = dev != null && _sessions.ContainsKey(AppKey(dev.Id, app.Package));
                    tile.NormalBackColor = palette.TileBg;
                    tile.HoverBackColor = palette.TileHover;
                    tile.BackColor = selected ? palette.TileSelected : palette.TileBg;
                    tile.ForeColor = open ? palette.TileOpenText : palette.Text;
                    tile.IsOpenSession = open;
                    tile.FlatAppearance.BorderColor = palette.Dark ? Color.FromArgb(72, 118, 196) : Color.FromArgb(179, 205, 255);
                    tile.FlatAppearance.BorderSize = selected ? 1 : 0;
                    tile.Loading = dev != null && _appLaunchLoading.ContainsKey(AppKey(dev.Id, app.Package));
                    tile.LoadingAngle = _loadingAngle;
                    tile.Invalidate();
                }
                else if (control is Label)
                {
                    control.ForeColor = palette.Muted;
                }
            }
        }
        private void ThemeComboDrawItem(object sender, DrawItemEventArgs e)
        {
            if (_config == null || e.Index < 0) return;
            ComboBox combo = sender as ComboBox;
            if (combo == null) return;
            ThemePalette palette = CurrentPalette;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color background = selected ? (palette.Dark ? palette.SelectionBg : SystemColors.Highlight)
                : (combo.Enabled ? (palette.Dark ? palette.InputBg : Color.White) : palette.CardBg);
            Color foreground = selected ? (palette.Dark ? palette.Text : SystemColors.HighlightText)
                : (combo.Enabled ? palette.Text : palette.Muted);
            using (SolidBrush brush = new SolidBrush(background))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }
            string text = combo.GetItemText(combo.Items[e.Index]);
            Rectangle textRect = new Rectangle(e.Bounds.Left + 5, e.Bounds.Top, Math.Max(0, e.Bounds.Width - 7), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, combo.Font, textRect, foreground,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        private void DeviceListDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            ThemePalette palette = CurrentPalette;
            using (SolidBrush background = new SolidBrush(palette.HeaderBg))
            {
                e.Graphics.FillRectangle(background, e.Bounds);
            }
            Rectangle textRect = new Rectangle(e.Bounds.Left + 7, e.Bounds.Top, Math.Max(0, e.Bounds.Width - 10), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, _deviceList.Font, textRect, palette.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (Pen divider = new Pen(palette.CardBorder))
            {
                e.Graphics.DrawLine(divider, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
            }
        }
        private void DeviceListDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            e.DrawDefault = false;
            ThemePalette palette = CurrentPalette;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush clear = new SolidBrush(_deviceList.BackColor)) g.FillRectangle(clear, e.Bounds);
            DeviceConfig dev = e.Item.Tag as DeviceConfig;
            // Highlight follows the logical selected device instead of native ListView selection:
            // clicking blank space or another control must never make the selection shadow vanish.
            bool highlighted = dev != null ? (dev.Id == _selectedDeviceId) : e.Item.Selected;
            RectangleF rect = new RectangleF(e.Bounds.Left + 1, e.Bounds.Top + 3, Math.Max(10, e.Bounds.Width - 4), Math.Max(10, e.Bounds.Height - 6));
            if (_selectionAnimating)
            {
                DrawDeviceCardSurface(g, rect, false, palette);
                if (!_currentHlRect.IsEmpty)
                {
                    GraphicsState gs = g.Save();
                    try
                    {
                        g.SetClip(e.Bounds);
                        DrawDeviceCardSurface(g, _currentHlRect, true, palette);
                    }
                    finally { g.Restore(gs); }
                }
            }
            else
            {
                DrawDeviceCardSurface(g, rect, highlighted, palette);
            }
            RectangleF iconBox = new RectangleF(rect.Left + 11, rect.Top + (rect.Height - 38) / 2f, 38, 38);
            Color iconBg = (!_selectionAnimating && highlighted) ? (palette.Dark ? Color.FromArgb(33, 58, 108) : Color.FromArgb(221, 234, 255)) : UiThemeColors.AccentSoftBg(palette.Dark);
            using (GraphicsPath ip = OverlayDrawing.Rounded(iconBox, 11f))
            using (SolidBrush ib = new SolidBrush(iconBg)) g.FillPath(ib, ip);
            string model = dev != null ? ((dev.Model ?? "") + " " + dev.GetDisplayName()) : "";
            string iconKind = model.IndexOf("PHK", StringComparison.OrdinalIgnoreCase) >= 0 || model.IndexOf("手机", StringComparison.OrdinalIgnoreCase) >= 0 ? "phone" : "tablet";
            UiIcons.Draw(g, iconKind, new RectangleF(iconBox.Left + 9, iconBox.Top + 8, 20, 20), UiThemeColors.AccentStrong(palette.Dark));
            float textX = iconBox.Right + 11;
            float statusW = 52f;
            float maxTextW = Math.Max(40, rect.Right - textX - statusW - 6);
            string name = dev != null ? dev.GetDisplayName() : e.Item.Text;
            string addr = dev != null ? FormatDeviceAddress(dev) : (e.Item.SubItems.Count > 1 ? e.Item.SubItems[1].Text : "");
            string shownSerial = GetEffectiveSerial(dev);
            if (shownSerial.Length > 20) addr = FormatDeviceAddress(dev);
            using (Font nameFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold))
            using (Font ipFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, name, nameFont, new Rectangle((int)textX, (int)rect.Top + 9, (int)maxTextW, 20), palette.Text,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, addr, ipFont, new Rectangle((int)textX, (int)rect.Top + 29, (int)maxTextW, 19), palette.Muted,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            string chBadge = dev != null ? GetDeviceChannelBadgeText(dev) : "";
            bool chIsUsb = chBadge.IndexOf("USB", StringComparison.OrdinalIgnoreCase) >= 0 && chBadge.IndexOf("Wi-Fi", StringComparison.OrdinalIgnoreCase) < 0;
            using (Font badgeFont = new Font("Microsoft YaHei UI", 7.5F, FontStyle.Bold))
            {
                                string chDraw = L10n.T(chBadge);
                                Size measured = TextRenderer.MeasureText(g, chDraw, badgeFont);
                float bw = Math.Min(maxTextW, measured.Width + 12);
                RectangleF br = new RectangleF(textX, rect.Top + 51, Math.Max(24, bw), 20);
                Color fill = chIsUsb
                    ? (palette.Dark ? Color.FromArgb(22, 64, 44) : Color.FromArgb(231, 247, 238))
                    : (palette.Dark ? Color.FromArgb(28, 52, 94) : Color.FromArgb(234, 242, 255));
                Color fg = chIsUsb
                    ? (palette.Dark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(20, 148, 91))
                    : (palette.Dark ? Color.FromArgb(110, 160, 255) : Color.FromArgb(43, 107, 255));
                using (GraphicsPath bp = OverlayDrawing.Rounded(br, 9f))
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, bp);
                                TextRenderer.DrawText(g, chDraw, badgeFont, Rectangle.Round(br), fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
            string stateText = dev != null ? GetDeviceStateText(dev.Id) : e.Item.SubItems[2].Text;
            bool online = dev != null && (IsDeviceOnline(dev) || IsUsbDeviceOnline(dev));
            Color stateColor = online ? UiThemeColors.SuccessText(palette.Dark) : palette.Muted;
            using (SolidBrush dot = new SolidBrush(online ? UiThemeColors.SuccessDot() : Color.FromArgb(160, 172, 190)))
            {
                g.FillEllipse(dot, rect.Right - statusW - 2, rect.Top + rect.Height / 2f - 2.5f, 5.5f, 5.5f);
            }
            using (Font stateFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular))
            {
                                TextRenderer.DrawText(g, L10n.T(stateText), stateFont, new Rectangle((int)(rect.Right - statusW + 5), (int)rect.Top, (int)statusW - 6, (int)rect.Height), stateColor,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            }
        }
        private void EnsureSessionTitleBarTheme(WindowOverlayState state, IntPtr hwnd)
        {
            if (state == null || hwnd == IntPtr.Zero || !WindowNative.IsWindow(hwnd)) return;
            bool wantDark = _config != null && _config.NightMode;
            if (state.TitleBarThemeApplied && state.TitleBarThemeDark == wantDark) return;
            if (!wantDark && !state.TitleBarThemeApplied)
            {
                // A fresh window already has the normal light accent title bar; only
                // dark mode needs an explicit DWM caption color.
                state.TitleBarThemeApplied = true;
                state.TitleBarThemeDark = false;
                return;
            }
            bool ok = WindowNative.ApplyWindowTitleBarTheme(hwnd, wantDark);
            state.TitleBarThemeApplied = true;
            state.TitleBarThemeDark = wantDark;
            AppLog.Write(string.Format("Window title bar theme: hwnd=0x{0:X} {1} ({2})", hwnd.ToInt64(),
                wantDark ? "dark" : "default", ok ? "applied" : "fallback to system"));
        }
        private static string ScreenKey(string deviceId)
        {
            return "screen:" + deviceId;
        }
        private static string AppKey(string deviceId, string package)
        {
            return "app:" + deviceId + ":" + (package ?? "").ToLowerInvariant();
        }
        private DeviceConfig FindDeviceById(string id)
        {
            foreach (DeviceConfig device in _config.Devices)
            {
                if (device.Id == id) return device;
            }
            return null;
        }
        private DeviceConfig GetSelectedDevice()
        {
            return _selectedDeviceId == null ? null : FindDeviceById(_selectedDeviceId);
        }
        private AppInfo GetSelectedAppInfo(DeviceConfig device)
        {
            if (device == null || string.IsNullOrEmpty(_selectedAppPackage)) return null;
            List<AppInfo> catalog;
            if (!_catalogs.TryGetValue(device.Id, out catalog) || catalog == null) return null;
            foreach (AppInfo app in catalog)
            {
                if (string.Equals(app.Package, _selectedAppPackage, StringComparison.OrdinalIgnoreCase)) return app;
            }
            return null;
        }
        private int GetSessionCountForDevice(string deviceId)
        {
            int count = 0;
            foreach (ScrcpySession session in _sessions.Values)
            {
                if (session.DeviceId == deviceId) count++;
            }
            return count;
        }
        private void SetStatus(string text)
        {
            if (_statusLabel != null && !_statusLabel.IsDisposed) _statusLabel.Text = text;
        }
        private bool SaveConfigSafe(string context)
        {
            try
            {
                ConfigStore.Save(_config);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("Config save failed (" + context + "): " + ex.ToString());
                SetStatus("保存配置失败：" + ex.Message);
                return false;
            }
        }
        private string GetDeviceStateText(string deviceId)
        {
            foreach (ScrcpySession session in _sessions.Values)
            {
                if (session.DeviceId == deviceId) return "投屏中";
            }
            DeviceUiState state;
            if (!_states.TryGetValue(deviceId, out state)) return "未知";
            switch (state)
            {
                case DeviceUiState.Online: return "在线";
                case DeviceUiState.Offline: return "离线";
                case DeviceUiState.Unauthorized: return "未授权";
                case DeviceUiState.Checking: return "检查中";
                case DeviceUiState.Mirroring: return "投屏中";
                default: return "未知";
            }
        }
        private bool IsDeviceOnline(DeviceConfig device)
        {
            if (device == null) return false;
            DeviceUiState state;
            if (!_states.TryGetValue(device.Id, out state)) return false;
            return state == DeviceUiState.Online || state == DeviceUiState.Mirroring;
        }
        private void UpdateDeviceRow(string deviceId)
        {
            if (_deviceList == null) return;
            foreach (ListViewItem item in _deviceList.Items)
            {
                DeviceConfig dev = item.Tag as DeviceConfig;
                if (dev != null && dev.Id == deviceId && item.SubItems.Count >= 3)
                {
                    item.SubItems[2].Text = GetDeviceStateText(deviceId);
                    _deviceList.Invalidate(item.Bounds);
                }
            }
        }
        private void RebuildDeviceList()
        {
            if (_deviceList == null) return;
            if (_selectionAnimating)
            {
                StopDeviceSwitchTransitionTimer();
                _selectionAnimating = false;
                _pendingSwitchDevice = null;
            }
            _updatingDeviceList = true;
            _deviceList.BeginUpdate();
            _deviceList.Items.Clear();
            DeviceConfig chosen = null;
            foreach (DeviceConfig dev in _config.Devices)
            {
                ListViewItem item = new ListViewItem(dev.GetDisplayName());
                item.Tag = dev;
                item.SubItems.Add(FormatDeviceAddress(dev));
                item.SubItems.Add(GetDeviceStateText(dev.Id));
                _deviceList.Items.Add(item);
                if (dev.Id == _selectedDeviceId) chosen = dev;
            }
            if (chosen == null && _config.Devices.Count > 0)
            {
                chosen = _config.Devices[0];
                _selectedDeviceId = chosen.Id;
                _selectedAppPackage = null;
            }
            if (chosen == null)
            {
                _selectedDeviceId = null;
                _selectedAppPackage = null;
            }
            if (chosen != null)
            {
                foreach (ListViewItem item in _deviceList.Items)
                {
                    DeviceConfig dev = item.Tag as DeviceConfig;
                    if (dev != null && dev.Id == chosen.Id)
                    {
                        item.Selected = true;
                        item.EnsureVisible();
                        break;
                    }
                }
            }
            _deviceList.EndUpdate();
            _updatingDeviceList = false;
            LoadSettingsForSelectedDevice();
            UpdateUiState();
        }
        private void DeviceSelectionChanged(object sender, EventArgs e)
        {
            if (_updatingDeviceList) return;
            if (_deviceList == null || _deviceList.SelectedItems.Count == 0) return;
            DeviceConfig dev = _deviceList.SelectedItems[0].Tag as DeviceConfig;
            if (dev == null) return;
            if (dev.Id == _selectedDeviceId && !_selectionAnimating) return;
            if (_suppressSelectionTransition)
            {
                CommitDeviceSwitchNow(dev);
                return;
            }
            BeginDeviceSwitchTransition(dev);
        }
        private static RectangleF CardRectFromBounds(Rectangle bounds)
        {
            return new RectangleF(bounds.Left + 1, bounds.Top + 3, Math.Max(10, bounds.Width - 4), Math.Max(10, bounds.Height - 6));
        }
        private RectangleF GetCardRectForDeviceId(string deviceId)
        {
            if (_deviceList != null && !string.IsNullOrEmpty(deviceId))
            {
                foreach (ListViewItem item in _deviceList.Items)
                {
                    DeviceConfig d = item.Tag as DeviceConfig;
                    if (d != null && d.Id == deviceId) return CardRectFromBounds(item.Bounds);
                }
            }
            return RectangleF.Empty;
        }
        private void BeginDeviceSwitchTransition(DeviceConfig target)
        {
            if (target == null || _deviceList == null || _deviceList.IsDisposed) return;
            if (_selectionAnimating && !_currentHlRect.IsEmpty)
                _animHlStartRect = _currentHlRect;
            else
                _animHlStartRect = GetCardRectForDeviceId(_selectedDeviceId);
            _animHlTargetRect = GetCardRectForDeviceId(target.Id);
            if (_animHlStartRect.IsEmpty || _animHlTargetRect.IsEmpty)
            {
                StopDeviceSwitchTransitionTimer();
                _selectionAnimating = false;
                CommitDeviceSwitchNow(target);
                return;
            }
            _currentHlRect = _animHlStartRect;
            _pendingSwitchDevice = target;
            _selectionAnimating = true;
            _selectionAnimStartedUtc = DateTime.UtcNow;
            _deviceSwitchAnimTimer.Start();
            _deviceList.Invalidate();
        }
        private void OnDeviceSwitchAnimTick()
        {
            if (!_selectionAnimating || _closing || _deviceList == null || _deviceList.IsDisposed)
            {
                StopDeviceSwitchTransitionTimer();
                return;
            }
            double elapsedMs = (DateTime.UtcNow - _selectionAnimStartedUtc).TotalMilliseconds;
            double t = Math.Min(1.0, elapsedMs / DeviceSwitchDurationMs);
            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            _currentHlRect = new RectangleF(
                (float)(_animHlStartRect.X + (_animHlTargetRect.X - _animHlStartRect.X) * eased),
                (float)(_animHlStartRect.Y + (_animHlTargetRect.Y - _animHlStartRect.Y) * eased),
                (float)(_animHlStartRect.Width + (_animHlTargetRect.Width - _animHlStartRect.Width) * eased),
                (float)(_animHlStartRect.Height + (_animHlTargetRect.Height - _animHlStartRect.Height) * eased));
            _deviceList.Invalidate();
            if (t >= 1.0)
            {
                StopDeviceSwitchTransitionTimer();
                _selectionAnimating = false;
                _deviceList.Invalidate();
                DeviceConfig target = _pendingSwitchDevice;
                _pendingSwitchDevice = null;
                if (target != null) CommitDeviceSwitchNow(target);
            }
        }
        private void StopDeviceSwitchTransitionTimer()
        {
            if (_deviceSwitchAnimTimer != null) _deviceSwitchAnimTimer.Stop();
        }
        private void CommitDeviceSwitchNow(DeviceConfig dev)
        {
            if (dev == null || FindDeviceById(dev.Id) == null) return;
            _selectedDeviceId = dev.Id;
            _selectedAppPackage = null;
            // Start catalog refresh FIRST: its synchronous part (up to the first await)
            // marks refreshing and immediately paints the loading veil. Settings and
            // summary refresh below happen underneath the veil without flashing old tiles.
            RefreshCatalogOnDeviceSwitch();
            SuspendLayout();
            try
            {
                LoadSettingsForSelectedDevice();
                UpdateUiState();
            }
            finally { ResumeLayout(false); }
            if (_deviceList != null && !_deviceList.IsDisposed) _deviceList.Invalidate();
        }
        private static void DrawDeviceCardSurface(Graphics g, RectangleF rect, bool highlighted, ThemePalette palette)
        {
            if (rect.Width <= 2 || rect.Height <= 2) return;
            if (highlighted)
            {
                float[] spreads = new float[] { 5.5f, 3.2f, 1.5f };
                int[] alphas = palette.Dark ? new int[] { 28, 34, 42 } : new int[] { 10, 15, 20 };
                for (int i = 0; i < spreads.Length; i++)
                {
                    float sp = spreads[i];
                    RectangleF sr = new RectangleF(rect.Left - sp, rect.Top - sp * 0.6f + sp * 0.75f, rect.Width + sp * 2f, rect.Height + sp * 1.4f);
                    using (GraphicsPath spPath = OverlayDrawing.Rounded(sr, 15f + sp))
                    using (SolidBrush sb = new SolidBrush(palette.Dark ? Color.FromArgb(alphas[i], 0, 0, 0) : Color.FromArgb(alphas[i], 43, 93, 185)))
                        g.FillPath(sb, spPath);
                }
            }
            Color bg = highlighted ? UiThemeColors.AccentSoftBg(palette.Dark) : palette.CardBg;
            Color border = highlighted ? UiThemeColors.AccentSoftBorder(palette.Dark) : palette.CardBorder;
            using (GraphicsPath path = OverlayDrawing.Rounded(rect, 15f))
            {
                using (SolidBrush fill = new SolidBrush(bg)) g.FillPath(fill, path);
                using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }
        }
        private static int IndexOrZero(int[] values, int value)
        {
            int index = Array.IndexOf(values, value);
            return index < 0 ? 0 : index;
        }
        private static int IndexOrZero(string[] values, string value)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return 0;
        }
        private void LoadSettingsForSelectedDevice()
        {
            _loadingSettings = true;
            try
            {
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null)
                {
                    _selectedLabel.Text = "请选择或添加设备";
                    _sizeCombo.SelectedIndex = 0;
                    _fpsCombo.SelectedIndex = 0;
                    _bitrateNum.Value = 8;
                    _codecCombo.SelectedIndex = 0;
                    _audioCombo.SelectedIndex = 0;
                    _topCheck.Checked = false;
                    _destroyAppCheck.Checked = false;
                    _restoreMainCheck.Checked = true;
                    _selectedAppPackage = null;
                }
                else
                {
                    _selectedLabel.Text = string.Format("{0}   ·   {1}", dev.GetDisplayName(), FormatDeviceAddress(dev));
                    _sizeCombo.SelectedIndex = IndexOrZero(SizeValues, dev.Settings.MaxSize);
                    _fpsCombo.SelectedIndex = IndexOrZero(FpsValues, dev.Settings.MaxFps);
                    _bitrateNum.Value = Math.Min(100, Math.Max(1, dev.Settings.VideoBitRateMbps));
                    _codecCombo.SelectedIndex = IndexOrZero(CodecValues, dev.Settings.VideoCodec);
                    _audioCombo.SelectedIndex = IndexOrZero(AudioValues, dev.Settings.AudioMode);
                    _topCheck.Checked = dev.Settings.AlwaysOnTop;
                    _destroyAppCheck.Checked = dev.Settings.DestroyAppOnClose;
                    _restoreMainCheck.Checked = dev.Settings.RestorePreviousMainOnClose;
                    if (_turnScreenOffCheck != null) _turnScreenOffCheck.Checked = dev.Settings.TurnScreenOff;
                    if (_stayAwakeCheck != null) _stayAwakeCheck.Checked = dev.Settings.StayAwake;
                    if (_showTouchesCheck != null) _showTouchesCheck.Checked = dev.Settings.ShowTouches;
                }
            }
            finally
            {
                _loadingSettings = false;
                if (_closeToTrayCheck != null && _config != null) _closeToTrayCheck.Checked = _config.CloseToTray;
            }
            SyncModernSettingsFromBackings();
        }
        private static string AppImageKey(string package)
        {
            return (package ?? "").ToLowerInvariant();
        }
        private static void DisposeAppIconMap(Dictionary<string, Bitmap> map)
        {
            if (map == null) return;
            foreach (Bitmap bmp in map.Values) { try { if (bmp != null) bmp.Dispose(); } catch { } }
            map.Clear();
        }
        private Dictionary<string, Bitmap> BuildAppIconMap(List<AppInfo> catalog)
        {
            Dictionary<string, Bitmap> map = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
            foreach (AppInfo app in catalog)
            {
                string key = AppImageKey(app.Package);
                if (map.ContainsKey(key)) continue;
                Bitmap bmp = LoadAppIcon(app.IconFile);
                if (bmp == null) bmp = CreatePlaceholderIcon(app.GetDisplayLabel());
                map[key] = bmp;
            }
            return map;
        }
        private Bitmap LoadAppIcon(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                FileInfo fi = new FileInfo(path);
                string cacheKey = path + "|" + fi.LastWriteTimeUtc.Ticks;
                lock (_decodedIconCache)
                {
                    Bitmap hit;
                    if (_decodedIconCache.TryGetValue(cacheKey, out hit) && hit != null)
                        return new Bitmap(hit);
                }
                byte[] data = File.ReadAllBytes(path);
                Bitmap built;
                using (MemoryStream ms = new MemoryStream(data))
                using (Image source = Image.FromStream(ms))
                {
                    built = CreateSmoothRoundedIcon(source, 12.5f);
                }
                lock (_decodedIconCache)
                {
                    if (_decodedIconCache.Count > 900)
                    {
                        foreach (Bitmap b in _decodedIconCache.Values) { try { if (b != null) b.Dispose(); } catch { } }
                        _decodedIconCache.Clear();
                    }
                    Bitmap old;
                    if (_decodedIconCache.TryGetValue(cacheKey, out old))
                    {
                        // Another thread already cached this exact icon revision.
                        try { built.Dispose(); } catch { }
                        return new Bitmap(old);
                    }
                    _decodedIconCache[cacheKey] = built;
                    return new Bitmap(built);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("LoadAppIcon failed (" + path + "): " + ex.Message);
                return null;
            }
        }
        private static Bitmap CreateSmoothRoundedIcon(Image source, float cornerRadius)
        {
            // GDI+ SetClip is a binary pixel clip (jagged corners). Instead scale onto a
            // transparent surface, multiply per-pixel alpha by an anti-aliased rounded mask,
            // and output premultiplied PArgb so GDI+ blends the rounded edge cleanly.
            Bitmap outBmp = null;
            using (Bitmap raw = new Bitmap(AppIconSize, AppIconSize, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(raw))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    int over = 1;
                    g.DrawImage(source, new Rectangle(-over, -over, AppIconSize + over * 2, AppIconSize + over * 2), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
                }
                using (Bitmap mask = new Bitmap(AppIconSize, AppIconSize, PixelFormat.Format32bppArgb))
                {
                    using (Graphics mg = Graphics.FromImage(mask))
                    {
                        mg.Clear(Color.Transparent);
                        mg.SmoothingMode = SmoothingMode.AntiAlias;
                        mg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        using (GraphicsPath clip = OverlayDrawing.Rounded(new RectangleF(0f, 0f, AppIconSize, AppIconSize), cornerRadius))
                        using (SolidBrush white = new SolidBrush(Color.White)) mg.FillPath(white, clip);
                    }
                    outBmp = new Bitmap(AppIconSize, AppIconSize, PixelFormat.Format32bppPArgb);
                    Rectangle rect = new Rectangle(0, 0, AppIconSize, AppIconSize);
                    BitmapData rd = raw.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    BitmapData md = mask.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    BitmapData od = outBmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                    bool copied = false;
                    try
                    {
                        byte[] rb = new byte[rd.Stride * AppIconSize];
                        byte[] mb = new byte[md.Stride * AppIconSize];
                        byte[] ob = new byte[od.Stride * AppIconSize];
                        Marshal.Copy(rd.Scan0, rb, 0, rb.Length);
                        Marshal.Copy(md.Scan0, mb, 0, mb.Length);
                        for (int y = 0; y < AppIconSize; y++)
                        {
                            int rowR = y * rd.Stride;
                            int rowM = y * md.Stride;
                            int rowO = y * od.Stride;
                            for (int x = 0; x < AppIconSize; x++)
                            {
                                int ir = rowR + x * 4;
                                int im = rowM + x * 4;
                                int io = rowO + x * 4;
                                int alpha = (rb[ir + 3] * mb[im + 3] + 127) / 255;
                                if (alpha == 0) continue;
                                ob[io] = (byte)((rb[ir] * alpha + 127) / 255);
                                ob[io + 1] = (byte)((rb[ir + 1] * alpha + 127) / 255);
                                ob[io + 2] = (byte)((rb[ir + 2] * alpha + 127) / 255);
                                ob[io + 3] = (byte)alpha;
                            }
                        }
                        Marshal.Copy(ob, 0, od.Scan0, ob.Length);
                        copied = true;
                    }
                    finally
                    {
                        raw.UnlockBits(rd);
                        mask.UnlockBits(md);
                        outBmp.UnlockBits(od);
                        if (!copied) { outBmp.Dispose(); outBmp = null; }
                    }
                }
            }
            return outBmp;
        }
        private Bitmap CreatePlaceholderIcon(string label)
        {
            Bitmap bitmap = new Bitmap(AppIconSize, AppIconSize, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                int hash = 0;
                foreach (char c in (label ?? "")) hash = (hash * 31 + c) & 0x7fffffff;
                Color[] palette = new Color[]
                {
                    Color.FromArgb(64, 128, 235), Color.FromArgb(45, 170, 130), Color.FromArgb(235, 140, 60),
                    Color.FromArgb(165, 105, 220), Color.FromArgb(220, 95, 125), Color.FromArgb(70, 155, 190)
                };
                using (SolidBrush b = new SolidBrush(palette[hash % palette.Length]))
                {
                    g.FillEllipse(b, 1, 1, AppIconSize - 3, AppIconSize - 3);
                }
                string initial = string.IsNullOrEmpty(label) ? "?" : label.Substring(0, 1);
                using (Font font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold))
                using (SolidBrush white = new SolidBrush(Color.White))
                using (StringFormat format = new StringFormat())
                {
                    format.Alignment = StringAlignment.Center;
                    format.LineAlignment = StringAlignment.Center;
                    g.DrawString(initial, font, white, new RectangleF(0, 0, AppIconSize, AppIconSize), format);
                }
            }
            return bitmap;
        }
        private void ClearAppTiles()
        {
            while (_appFlow.Controls.Count > 0)
            {
                Control control = _appFlow.Controls[0];
                _appFlow.Controls.RemoveAt(0);
                control.Dispose();
            }
            _appFlow.AutoScrollPosition = new Point(0, 0);
        }
        private void AddAppFlowPlaceholder(string message)
        {
            Label placeholder = new Label();
            placeholder.Text = message;
            placeholder.AutoSize = false;
            placeholder.Size = new Size(Math.Max(320, (_appFlow != null ? _appFlow.ClientSize.Width : 700) - 40), 60);
            placeholder.Margin = new Padding(12, 16, 12, 12);
            placeholder.Tag = "muted";
            placeholder.ForeColor = CurrentPalette.Muted;
            placeholder.TextAlign = ContentAlignment.MiddleLeft;
            _appFlow.Controls.Add(placeholder);
        }
        private void UpdateAppTileSelection()
        {
            ApplyThemeToAppTiles();
        }
        private void BeginAppLoading(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _appLaunchLoading[key] = Environment.TickCount;
            ApplyLoadingToAppTiles();
            UpdateOverlayTimerSpeed();
        }
        private void EndAppLoading(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_appLaunchLoading.Remove(key))
            {
                ApplyLoadingToAppTiles();
                UpdateOverlayTimerSpeed();
            }
        }
        private void ApplyLoadingToAppTiles()
        {
            if (_appFlow == null || _appFlow.IsDisposed) return;
            DeviceConfig dev = GetSelectedDevice();
            foreach (Control control in _appFlow.Controls)
            {
                AppTileButton tile = control as AppTileButton;
                if (tile == null) continue;
                AppInfo app = tile.Tag as AppInfo;
                bool loading = dev != null && app != null && _appLaunchLoading.ContainsKey(AppKey(dev.Id, app.Package));
                bool changed = tile.Loading != loading;
                tile.Loading = loading;
                tile.LoadingAngle = _loadingAngle;
                                if (loading || changed) tile.Invalidate();
                            }
                            if (_startScreenButton != null && !_startScreenButton.IsDisposed)
                            {
                                bool screenLoading = dev != null && _appLaunchLoading.ContainsKey(ScreenKey(dev.Id));
                                bool screenChanged = _startScreenButton.Loading != screenLoading;
                                _startScreenButton.Loading = screenLoading;
                                _startScreenButton.LoadingAngle = _loadingAngle;
                                if (screenLoading || screenChanged) _startScreenButton.Invalidate();
                            }
                        }
        private void UpdateLoadingIndicators()
        {
            if (_appLaunchLoading.Count == 0) return;
            _loadingAngle += 13f;
            if (_loadingAngle >= 360f) _loadingAngle -= 360f;
            List<string> finished = null;
            foreach (KeyValuePair<string, int> item in _appLaunchLoading)
            {
                string key = item.Key;
                int elapsed = unchecked(Environment.TickCount - item.Value);
                ScrcpySession session;
                bool ready = false;
                                if (!_sessions.TryGetValue(key, out session))
                                {
                                    bool isScreenKey = key.StartsWith("screen:", StringComparison.OrdinalIgnoreCase);
                                    ready = elapsed > (isScreenKey ? 15000 : 800);
                                }
                else if (session.Stopping)
                {
                    ready = true;
                }
                else
                {
                    bool exited = false;
                    try { exited = session.Process.HasExited; } catch { }
                    if (exited)
                    {
                        ready = true;
                    }
                    else if (session.HasVideoTexture && !session.AwaitFirstFrameBeforeShow)
                    {
                        // Keep the tile badge until the window is actually revealed (not hidden off-screen).
                        if (!session.LandscapePreferred || session.VideoWidth > session.VideoHeight) ready = true;
                    }
                    if (!ready && elapsed > 7000) ready = true;
                }
                if (ready)
                {
                    if (finished == null) finished = new List<string>();
                    finished.Add(key);
                }
            }
            if (finished != null)
            {
                foreach (string key in finished)
                {
                    int since;
                    if (_appLaunchLoading.TryGetValue(key, out since))
                    {
                        AppLog.Write("App loading indicator finished: key=" + key + " elapsedMs=" + unchecked(Environment.TickCount - since));
                    }
                    _appLaunchLoading.Remove(key);
                }
                UpdateOverlayTimerSpeed();
            }
            ApplyLoadingToAppTiles();
        }
        private async void AppTile_Click(object sender, EventArgs e)
        {
            try
            {
                Button tile = sender as Button;
                if (tile == null) return;
                AppInfo app = tile.Tag as AppInfo;
                if (app == null) return;
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null) return;
                _selectedAppPackage = app.Package;
                UpdateAppTileSelection();
                UpdateUiState();
                await OpenOrActivateAppAsync(dev, app);
            }
            catch (Exception ex)
            {
                AppLog.Write("AppTile_Click failed: " + ex.ToString());
                SetStatus("打开应用失败：" + ex.Message);
            }
        }
        private void RenderAppList()
        {
            if (_appFlow == null) return;
            _appFlow.SuspendLayout();
            try
            {
                DeviceConfig dev = GetSelectedDevice();
                if (dev != null && TryRefreshExistingAppTiles(dev)) return;
                ClearAppTiles();
                if (dev == null)
                {
                    _appCountLabel.Text = "";
                    return;
                }
                List<AppInfo> catalog = null;
                _catalogs.TryGetValue(dev.Id, out catalog);
                bool refreshing = _catalogRefreshingIds.Contains(dev.Id);
                if (catalog == null || catalog.Count == 0)
                {
                    string error;
                    _catalogErrors.TryGetValue(dev.Id, out error);
                    string message = refreshing ? "正在读取应用列表…" : (error != null ? "读取失败，点击『刷新应用』重试" : "还没有应用列表，点『刷新应用』读取");
                    AddAppFlowPlaceholder(message);
                    _appCountLabel.Text = refreshing ? "读取中…" : (error != null ? "读取失败" : "0 个应用");
                    _selectedAppPackage = null;
                    return;
                }
                Dictionary<string, Bitmap> iconMap;
                if (!_appIconBitmaps.TryGetValue(dev.Id, out iconMap) || iconMap == null)
                {
                    iconMap = BuildAppIconMap(catalog);
                    _appIconBitmaps[dev.Id] = iconMap;
                }
                string query = _appSearchBox.Text.Trim();
                List<AppInfo> ordered = new List<AppInfo>(catalog);
                ordered.Sort(delegate(AppInfo a, AppInfo b)
                {
                    int ca = dev.GetLaunchCount(a.Package);
                    int cb = dev.GetLaunchCount(b.Package);
                    int compared = cb.CompareTo(ca);
                    if (compared != 0) return compared;
                    return ZhCompare.Compare(a.Label, b.Label, CompareOptions.IgnoreCase);
                });
                int shown = 0;
                foreach (AppInfo app in ordered)
                {
                    if (query.Length > 0 &&
                        app.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                        app.Package.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    bool open = _sessions.ContainsKey(AppKey(dev.Id, app.Package));
                    int count = dev.GetLaunchCount(app.Package);
                    AppTileButton tile = new AppTileButton();
                    tile.Size = new Size(112, 104);
                    tile.Margin = new Padding(4, 4, 4, 4);
                    tile.IsOpenSession = open;
                    tile.FlatAppearance.BorderColor = CurrentPalette.Accent;
                    tile.Font = _appTileFont;
                    tile.Text = app.GetDisplayLabel();
                    tile.AccessibleName = "打开应用 " + app.GetDisplayLabel();
                    tile.Tag = app;
                    tile.ForeColor = open ? CurrentPalette.TileOpenText : CurrentPalette.Text;
                    Bitmap tileIcon;
                    tile.TileImage = iconMap.TryGetValue(AppImageKey(app.Package), out tileIcon) ? tileIcon : null;
                    _appTip.SetToolTip(tile, string.Format("{0}\n{1}\n已投屏 {2} 次{3}", app.GetDisplayLabel(), app.Package, count, open ? " · 窗口已打开" : ""));
                    tile.Click += AppTile_Click;
                    _appFlow.Controls.Add(tile);
                    shown++;
                }
                if (shown == 0)
                {
                    AddAppFlowPlaceholder("没有匹配的应用");
                    _selectedAppPackage = null;
                }
                else
                {
                    bool stillVisible = false;
                    foreach (Control control in _appFlow.Controls)
                    {
                        Button tile = control as Button;
                        if (tile == null) continue;
                        AppInfo app = tile.Tag as AppInfo;
                        if (app != null && string.Equals(app.Package, _selectedAppPackage, StringComparison.OrdinalIgnoreCase))
                        {
                            stillVisible = true;
                            break;
                        }
                    }
                    if (!stillVisible) _selectedAppPackage = null;
                    UpdateAppTileSelection();
                }
                _appCountLabel.Text = query.Length > 0 ? string.Format("显示 {0} / {1}", shown, catalog.Count) : string.Format("{0} 个应用", catalog.Count);
            }
            finally
            {
                _appFlow.AutoScrollPosition = new Point(0, 0);
                _appFlow.ResumeLayout(true);
                // Full repaint avoids leftover 1px seam pixels from startup ScrollWindowEx scrolls.
                _appFlow.Invalidate(true);
                UpdateUiState();
            }
        }
        private bool IsBusy
        {
            get { return _statusRefreshing || _scanning; }
        }
        private static string ShortCodecLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            int idx = label.IndexOf('（');
            return idx > 0 ? label.Substring(0, idx) : label;
        }
                private void ToggleUiLanguage()
        {
            string next = L10n.IsEnglish ? "zh" : "en";
            _config.UiLanguage = next;
            L10n.IsEnglish = next == "en";
            SaveConfigSafe("ui-lang");

            Control[] found = Controls.Find("uiLangSwitchButton", true);
            foreach (Control c in found)
            {
                c.Text = L10n.IsEnglish ? "中" : "EN";
                try { c.Invalidate(); } catch { }
            }

            // Refresh dynamic text from logic state first, then apply display mapping in the same UI turn.
            try { RebuildDeviceList(); } catch { }
            try { RefreshConnectionBarUi(); } catch { }
            try { UpdateUiState(); } catch { }
            L10n.ApplyAllOpenForms();
        }
private void UpdateUiState()
        {
            if (_sizeCombo == null) return;
            DeviceConfig dev = GetSelectedDevice();
            bool has = dev != null;
            bool busy = IsBusy;
            _sizeCombo.Enabled = has;
            _fpsCombo.Enabled = has;
            _bitrateNum.Enabled = has;
            _codecCombo.Enabled = has;
            _audioCombo.Enabled = has;
            _topCheck.Enabled = has;
            _destroyAppCheck.Enabled = has;
            _restoreMainCheck.Enabled = has && !_destroyAppCheck.Checked;
            _addButton.Enabled = !busy;
            if (_deleteDeviceBtn != null) _deleteDeviceBtn.Enabled = has && !busy;
            bool wholeOpen = false;
            bool wholeFullscreen = false;
            if (has)
            {
                ScrcpySession whole = GetSession(ScreenKey(dev.Id));
                wholeOpen = whole != null;
                if (wholeOpen) wholeFullscreen = IsWholeMirrorFullscreen(whole);
            }
            _startScreenButton.Enabled = has && !busy;
            _startScreenButton.Text = wholeOpen ? "关闭整机投屏" : "开始整机投屏";
            _startScreenButton.AccessibleName = wholeOpen ? "关闭整机投屏" : "开始整机投屏";
            _heroFullscreenButton.Enabled = has && wholeOpen && !busy;
            _heroFullscreenButton.Text = wholeFullscreen ? "退出全屏" : "全屏";
            _heroFullscreenButton.AccessibleName = _heroFullscreenButton.Text;
            if (_heroBanner != null)
            {
                _heroBanner.MirrorOpen = wholeOpen;
                _heroBanner.DeviceName = has ? dev.GetDisplayName() : "整机窗口";
                _heroBanner.DeviceOnlineText = has ? (IsDeviceOnline(dev) ? "已连接 · 在线" : GetDeviceStateText(dev.Id)) : "未连接";
                _heroBanner.CurrentMaxFps = (has && dev.Settings != null) ? dev.Settings.MaxFps : 0;
                _heroBanner.Invalidate();
            }
            RefreshConnectionBarUi();
            if (_deviceCountLabel != null)
            {
                int onlineCount = 0;
                if (_config != null)
                {
                    foreach (DeviceConfig d in _config.Devices) if (IsDeviceOnline(d)) onlineCount++;
                }
                _deviceCountLabel.Text = onlineCount + " 台在线";
            }
            if (_statusDeviceNameLabel != null)
                _statusDeviceNameLabel.Text = has ? dev.GetDisplayName() : "未选择设备";
            if (_statusDeviceSubLabel != null)
            {
                string model = has ? (dev.Model ?? "") : "";
                _statusDeviceSubLabel.Text = has ? (GetDeviceStateText(dev.Id) + (model.Length > 0 ? " · " + model : "")) : "请先添加设备";
            }
            if (_metricWindowValue != null) _metricWindowValue.Text = has ? GetSessionCountForDevice(dev.Id).ToString() : "0";
            if (_metricFpsValue != null) _metricFpsValue.Text = has ? (dev.Settings.MaxFps > 0 ? dev.Settings.MaxFps.ToString() : "不限") : "-";
            if (_metricBitrateValue != null) _metricBitrateValue.Text = has ? dev.Settings.VideoBitRateMbps.ToString() : "-";
            if (_statusMirrorLabel != null)
            {
                _statusMirrorLabel.Text = wholeOpen ? "● 整机投屏窗口已开启" : "● 整机投屏未开启";
                _statusMirrorLabel.ForeColor = wholeOpen ? UiThemeColors.SuccessText(_config != null && _config.NightMode) : (_config != null && _config.NightMode ? UiThemeColors.Muted(true) : UiThemeColors.Muted(false));
            }
            if (_quickSizeValue != null) _quickSizeValue.Text = has ? (dev.Settings.MaxSize > 0 ? dev.Settings.MaxSize.ToString() : "原生") : "-";
            if (_quickCodecValue != null) _quickCodecValue.Text = has ? ShortCodecLabel(CodecLabels[IndexOrZero(CodecValues, dev.Settings.VideoCodec)]) : "-";
            if (_quickAudioValue != null)
            {
                string am = has ? dev.Settings.AudioMode : "";
                _quickAudioValue.Text = am == "computer" ? "电脑播放" : am == "tablet" ? "设备播放" : am == "both" ? "同时播放" : "-";
            }
            _closeAppButton.Enabled = has && HasAppSessionForDevice(dev.Id) && !busy;
            _refreshCatalogButton.Enabled = has && !busy && !_catalogRefreshingIds.Contains(dev.Id);
            _appSearchBox.Enabled = has;
            _appFlow.Enabled = has;
            if (_deviceList != null && !_deviceList.IsDisposed) _deviceList.Invalidate();
            UpdateAppLoadingOverlay();
                    if (L10n.IsEnglish) L10n.ApplyToTree(this);
        }
        private bool TryRefreshExistingAppTiles(DeviceConfig dev)
        {
            if (dev == null || _appFlow == null || _appFlow.Controls.Count == 0) return false;
            List<AppInfo> catalog;
            if (!_catalogs.TryGetValue(dev.Id, out catalog) || catalog == null || catalog.Count == 0) return false;
            Dictionary<string, Bitmap> iconMap;
            if (!_appIconBitmaps.TryGetValue(dev.Id, out iconMap) || iconMap == null) return false;
            string query = _appSearchBox != null ? _appSearchBox.Text.Trim() : "";
            List<AppInfo> ordered = new List<AppInfo>(catalog);
            ordered.Sort(delegate(AppInfo a, AppInfo b)
            {
                int ca = dev.GetLaunchCount(a.Package);
                int cb = dev.GetLaunchCount(b.Package);
                int compared = cb.CompareTo(ca);
                if (compared != 0) return compared;
                return ZhCompare.Compare(a.Label, b.Label, CompareOptions.IgnoreCase);
            });
            List<AppInfo> filtered = new List<AppInfo>();
            foreach (AppInfo app in ordered)
            {
                if (query.Length > 0 &&
                    app.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    app.Package.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                filtered.Add(app);
            }
            if (filtered.Count != _appFlow.Controls.Count) return false;
            for (int i = 0; i < filtered.Count; i++)
            {
                AppTileButton t = _appFlow.Controls[i] as AppTileButton;
                AppInfo prev = t != null ? t.Tag as AppInfo : null;
                if (t == null || prev == null || !string.Equals(prev.Package, filtered[i].Package, StringComparison.OrdinalIgnoreCase)) return false;
            }
            // Identical package sequence: reuse controls in place so UI thread never stalls.
            for (int i = 0; i < filtered.Count; i++)
            {
                AppInfo app = filtered[i];
                AppTileButton tile = (AppTileButton)_appFlow.Controls[i];
                bool open = _sessions.ContainsKey(AppKey(dev.Id, app.Package));
                tile.Tag = app;
                tile.Text = app.GetDisplayLabel();
                tile.AccessibleName = "打开应用 " + tile.Text;
                tile.ForeColor = open ? CurrentPalette.TileOpenText : CurrentPalette.Text;
                tile.IsOpenSession = open;
                Bitmap tileIcon;
                tile.TileImage = iconMap.TryGetValue(AppImageKey(app.Package), out tileIcon) ? tileIcon : null;
            }
            _appCountLabel.Text = query.Length > 0 ? string.Format("显示 {0} / {1}", filtered.Count, catalog.Count) : string.Format("{0} 个应用", catalog.Count);
            return true;
        }
        private void BeginListCrossFade(string statusTextAfter)
        {
            StopListCrossFade();
            _statusAfterFade = statusTextAfter;
            if (_closing || IsDisposed || _appLoadingOverlay == null || _appLoadingOverlay.IsDisposed || _appFlow == null || !Visible || WindowState == FormWindowState.Minimized)
            {
                _listTransitionActive = false;
                UpdateUiState();
                if (statusTextAfter != null) SetStatus(statusTextAfter);
                return;
            }
            // Pure custom-drawn shrink+fade of the ring itself (no DrawToBitmap of 141 buttons,
            // which previously stalled the UI thread for ~1.7s). List beneath is already updated.
            _listTransitionActive = true;
            _listFadeProgress = 0f;
            _appLoadingOverlay.Visible = true;
            _appLoadingOverlay.BringToFront();
            _appLoadingOverlay.BeginCrossFade();
            if (_listFadeTimer == null)
            {
                _listFadeTimer = new Timer();
                _listFadeTimer.Interval = 16;
                _listFadeTimer.Tick += delegate { OnListFadeTick(); };
            }
            _listFadeTimer.Start();
        }
        private void OnListFadeTick()
        {
            if (!_listTransitionActive || _appLoadingOverlay == null || _appLoadingOverlay.IsDisposed)
            {
                StopListCrossFade();
                UpdateUiState();
                return;
            }
            _listFadeProgress += 0.16f;
            if (_listFadeProgress >= 1f)
            {
                FinishListCrossFade();
                return;
            }
            _appLoadingOverlay.SetCrossFadeProgress(_listFadeProgress);
        }
        private void FinishListCrossFade()
        {
            if (_listFadeTimer != null) _listFadeTimer.Stop();
            _listTransitionActive = false;
            UpdateUiState(); // hide veil first, then remove layered style so no extra frame flashes
            if (_appLoadingOverlay != null && !_appLoadingOverlay.IsDisposed) _appLoadingOverlay.EndCrossFade();
            if (_appFlow != null && !_appFlow.IsDisposed) _appFlow.Invalidate(false);
            if (!string.IsNullOrEmpty(_statusAfterFade)) { SetStatus(_statusAfterFade); _statusAfterFade = null; }
        }
        private void StopListCrossFade()
        {
            if (_listFadeTimer != null) _listFadeTimer.Stop();
            _listTransitionActive = false;
            if (_appLoadingOverlay != null && !_appLoadingOverlay.IsDisposed && _appLoadingOverlay.IsCrossFading) _appLoadingOverlay.EndCrossFade();
        }
        private void UpdateAppLoadingOverlay()
        {
            if (_appLoadingOverlay == null || _appLoadingOverlay.IsDisposed) return;
            DeviceConfig dev = GetSelectedDevice();
            bool loading = dev != null && (_catalogRefreshingIds.Contains(dev.Id) || _listTransitionActive);
            if (_appLoadingOverlay.Visible != loading)
            {
                _appLoadingOverlay.Visible = loading;
                if (loading) _appLoadingOverlay.BringToFront();
            }
            if (loading && !_appLoadingOverlay.IsCrossFading)
            {
                _appLoadingOverlay.Angle = _appCatalogSpinAngle;
                _appLoadingOverlay.Invalidate();
            }
        }
        private void UpdateAppCatalogSpinnerFrame()
        {
            if (_appLoadingOverlay == null || _appLoadingOverlay.IsDisposed || !_appLoadingOverlay.Visible) return;
            _appCatalogSpinAngle += 12f;
            if (_appCatalogSpinAngle >= 360f) _appCatalogSpinAngle -= 360f;
            _appLoadingOverlay.Angle = _appCatalogSpinAngle;
        }
                private async Task ToggleWholeMirrorFromMainAsync()
                {
                    try
                    {
                        DeviceConfig dev = GetSelectedDevice();
                        if (dev == null || IsBusy) return;
                        if (_startScreenButton != null && _startScreenButton.Loading) return;
                string key = ScreenKey(dev.Id);
                ScrcpySession session = GetSession(key);
                if (session != null)
                {
                    StopSession(key, true);
                    return;
                }
                await StartOrActivateWholeAsync();
                UpdateUiState();
            }
            catch (Exception ex)
            {
                AppLog.Write("ToggleWholeMirrorFromMainAsync failed: " + ex.ToString());
                SetStatus("整机投屏操作失败：" + ex.Message);
            }
        }
        private void ShowSettingsWindow()
        {
            if (_settingsForm == null || _settingsForm.IsDisposed) BuildSettingsWindow();
            _settingsForm.ClientSize = new Size(540, 910);
            BeginSettingsSession();
            ApplyTheme();
            // Center over main window client area (the page middle).
            Rectangle wr = RectangleToScreen(this.ClientRectangle);
            Rectangle wa = Screen.FromHandle(this.Handle).WorkingArea;
            int x = wr.Left + Math.Max(0, (wr.Width - _settingsForm.Width) / 2);
            int y = wr.Top + Math.Max(0, (wr.Height - _settingsForm.Height) / 2);
            if (x + _settingsForm.Width > wa.Right) x = wa.Right - _settingsForm.Width;
            if (y + _settingsForm.Height > wa.Bottom) y = wa.Bottom - _settingsForm.Height;
            if (x < wa.Left) x = wa.Left;
            if (y < wa.Top) y = wa.Top;
            _settingsForm.Location = new Point(Math.Max(wa.Left, x), Math.Max(wa.Top, y));
            bool wasHidden = !_settingsForm.Visible;
            if (wasHidden) _settingsForm.Show(this);
            if (_settingsScrollHost != null && !_settingsScrollHost.IsDisposed)
            {
                _settingsScrollHost.AutoScrollPosition = new Point(0, 0);
                BeginInvoke(new Action(delegate
                {
                    if (_settingsScrollHost != null && !_settingsScrollHost.IsDisposed)
                        _settingsScrollHost.AutoScrollPosition = new Point(0, 0);
                }));
            }
            _settingsForm.BringToFront();
            _settingsForm.Activate();
        }
        private ScrcpySession GetSession(string key)
        {
            ScrcpySession session;
            if (_sessions.TryGetValue(key, out session)) return session;
            return null;
        }
        private bool HasAppSessionForDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return false;
            foreach (ScrcpySession session in _sessions.Values)
            {
                if (session.DeviceId == deviceId && session.Kind == "app") return true;
            }
            return false;
        }
        private void AutoOpenSettingChanged(object sender, EventArgs e)
        {
            _config.AutoOpenWholeOnOnline = _autoOpenCheck.Checked;
            SaveConfigSafe("AutoOpenWholeOnOnline");
            AppLog.Write("AutoOpenWholeOnOnline=" + _config.AutoOpenWholeOnOnline);
        }
        private sealed class ConnectorState
        {
            public bool gotReply;
            public bool active;
            public int port;
            public long epoch;
            public long requestSeq;
            public string requestAction;
            public bool usbCable;
            public bool hasUsbInfo;
            public bool preferUsb;
                        public bool hasPreferUsb;
                        public string cmode = "";
                    }
        private void InitConnectorSecurity()
        {
            int port = ConnectorSecurity.ConnectorAppUdpPort - 1; // 47823
            string envPort = Environment.GetEnvironmentVariable("SCRCPYPAD_PAIR_PORT");
            int parsedPort;
            if (!string.IsNullOrEmpty(envPort) && int.TryParse(envPort, out parsedPort) && parsedPort >= 1024 && parsedPort <= 65535)
                port = parsedPort;
            _security = new ConnectorSecurity(ConfigStore.DataDir, port);
            if (Environment.GetEnvironmentVariable("SCRCPYPAD_LOOPBACK_ONLY") == "1") _security.BindLoopbackOnly = true;
            _security.Log = delegate(string m) { AppLog.Write(m); };
            _security.GetBeaconHosts = delegate
            {
                List<string> hosts = new List<string>();
                try
                {
                    foreach (DeviceConfig d in _config.Devices)
                        if (!string.IsNullOrEmpty(d.Host) && !hosts.Contains(d.Host)) hosts.Add(d.Host);
                }
                catch { }
                return hosts;
            };
            _security.TrustedChanged += delegate
            {
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        foreach (DeviceConfig d in _config.Devices) _security.UpdateDeviceAffinity(d);
                        UpdateUiState();
                    }));
                }
                catch { }
            };
                        _security.PhoneUnpaired += delegate(string kid, string matchedHost)
                        {
                            try
                            {
                                if (IsDisposed || !IsHandleCreated) return;
                                BeginInvoke(new Action(delegate
                                {
                                    if (IsDisposed) return;
                                    try { HandlePhoneUnpairedOnUi(kid, matchedHost); } catch (Exception ex) { AppLog.Write("HandlePhoneUnpairedOnUi failed: " + ex.Message); }
                                }));
                            }
                            catch { }
                        };
                        _security.Start();
                        // Pair-first network rule: remove legacy unpaired Wi-Fi-only entries left over
            // from earlier configs (USB-backed entries and paired entries stay).
            int removedLegacy = 0;
            for (int i = _config.Devices.Count - 1; i >= 0; i--)
            {
                DeviceConfig d = _config.Devices[i];
                bool isUsbBacked = d != null && !string.IsNullOrEmpty(d.UsbSerial);
                bool isTrusted = d != null && _security.IsDeviceTrusted(d);
                if (d == null || (!isUsbBacked && !string.IsNullOrEmpty(d.Host) && !isTrusted))
                {
                    AppLog.Write("Removed unpaired network-only legacy device from list: " + (d != null ? d.GetAddress() : "(null)"));
                    _config.Devices.RemoveAt(i);
                    removedLegacy++;
                }
            }
            if (removedLegacy > 0)
            {
                AppLog.Write("Startup list cleanup removed " + removedLegacy + " unpaired network device(s).");
                SaveConfigSafe("remove-unpaired-legacy");
            }
            // Strict security is fixed ON: only paired, signed connectors can control this PC.
            bool authEnforced = !_config.RequireConnectorAuth;
            _config.RequireConnectorAuth = true;
            if (authEnforced)
            {
                AppLog.Write("Strict connector auth fixed ON; restored RequireConnectorAuth=true.");
                SaveConfigSafe("force-connector-auth");
            }
        }
        private void LogSecurityReject(string reason, string fromHost)
        {
            DateTime now = DateTime.UtcNow;
            if (reason == _lastSecRejectReason && (now - _lastSecRejectLogUtc).TotalSeconds < 5) return;
            _lastSecRejectReason = reason;
            _lastSecRejectLogUtc = now;
            AppLog.Write("Security rejected connector packet from " + fromHost + " reason=" + reason);
        }
        private ConnectorState QueryConnectorState(DeviceConfig dev, string host, int timeoutMs)
        {
            ConnectorState state = new ConnectorState();
            UdpClient udp = null;
            try
            {
                bool paired = _security != null && _security.IsDeviceTrusted(dev);
                bool allowLegacy = !paired && (_config == null || !_config.RequireConnectorAuth);
                if (!paired && !allowLegacy) return state;
                udp = new UdpClient();
                udp.Client.ReceiveTimeout = 150;
                string queryText = _security != null ? _security.WrapForDevice(dev, "SCRCPYPAD_QUERY v1") : null;
                byte[] query = Encoding.UTF8.GetBytes(queryText ?? "SCRCPYPAD_QUERY v1");
                udp.Send(query, query.Length, host, ConnectorQueryUdpPort);
                DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (DateTime.UtcNow < deadline)
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] buffer;
                    try { buffer = udp.Receive(ref remote); }
                    catch (SocketException ex)
                    {
                        if (ex.SocketErrorCode == SocketError.TimedOut) continue;
                        break;
                    }
                    string text = Encoding.UTF8.GetString(buffer).Trim();
                    string inner = null;
                    string kid = "";
                    if (text.StartsWith(SecureEnvelope.Prefix, StringComparison.Ordinal))
                    {
                        string reason = "";
                        if (_security == null || !_security.TryOpenFromHost(host, text, out inner, out kid, out reason))
                        {
                            LogSecurityReject(reason ?? "invalid", host);
                            continue;
                        }
                        _security.UpdateDeviceAffinity(dev);
                    }
                    else
                    {
                        if (!allowLegacy || !SameSavedHost(host, remote.Address.ToString()))
                        {
                            LogSecurityReject("unsigned_legacy_blocked", host);
                            continue;
                        }
                        inner = text;
                    }
                    Match requestMatch = ConnectorRequestRegex.Match(inner);
                    if (requestMatch.Success)
                    {
                        long parsedRequestSeq;
                        if (long.TryParse(requestMatch.Groups[1].Value, out parsedRequestSeq))
                        {
                            state.requestSeq = parsedRequestSeq;
                            state.requestAction = requestMatch.Groups[2].Value;
                        }
                        continue;
                    }
                    Match match = ConnectorStateRegex.Match(inner);
                    if (!match.Success) continue;
                    int replyPort;
                    long replyEpoch;
                    if (!int.TryParse(match.Groups[1].Value, out replyPort) || !long.TryParse(match.Groups[2].Value, out replyEpoch)) continue;
                    state.gotReply = true;
                    state.active = "1".Equals(match.Groups[3].Value);
                    state.port = replyPort;
                    state.epoch = replyEpoch;
                    string usbToken = SecureEnvelope.GetToken(inner, "usb");
                    if (usbToken == "0" || usbToken == "1") { state.hasUsbInfo = true; state.usbCable = usbToken == "1"; }
                                        string preferToken = SecureEnvelope.GetToken(inner, "preferUsb");
                                        if (preferToken == "0" || preferToken == "1") { state.hasPreferUsb = true; state.preferUsb = preferToken == "1"; }
                                        state.cmode = SecureEnvelope.GetToken(inner, "cmode") ?? "";
                    break;
                }
            }
            catch (Exception) { }
            finally
            {
                if (udp != null)
                {
                    try { udp.Close(); } catch { }
                }
            }
            return state;
        }
        private static bool SameSavedHost(string host, string remoteIp)
        {
            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(remoteIp)) return false;
            IPAddress saved;
            IPAddress remote;
            if (IPAddress.TryParse(host.Trim(), out saved) && IPAddress.TryParse(remoteIp.Trim(), out remote))
            {
                if (saved.IsIPv4MappedToIPv6) saved = saved.MapToIPv4();
                if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
                return saved.Equals(remote);
            }
            return string.Equals(host.Trim(), remoteIp.Trim(), StringComparison.OrdinalIgnoreCase);
        }
        private void SettingsControlChanged(object sender, EventArgs e)
        {
            if (_loadingSettings) return;
            DeviceConfig dev = GetSelectedDevice();
            if (dev == null) return;
            dev.Settings.MaxSize = SizeValues[Math.Max(0, _sizeCombo.SelectedIndex)];
            dev.Settings.MaxFps = FpsValues[Math.Max(0, _fpsCombo.SelectedIndex)];
            dev.Settings.VideoBitRateMbps = (int)_bitrateNum.Value;
            dev.Settings.VideoCodec = CodecValues[Math.Max(0, _codecCombo.SelectedIndex)];
            dev.Settings.AudioMode = AudioValues[Math.Max(0, _audioCombo.SelectedIndex)];
            dev.Settings.AlwaysOnTop = _topCheck.Checked;
            dev.Settings.DestroyAppOnClose = _destroyAppCheck.Checked;
            dev.Settings.RestorePreviousMainOnClose = _restoreMainCheck.Checked;
            if (_turnScreenOffCheck != null) dev.Settings.TurnScreenOff = _turnScreenOffCheck.Checked;
            if (_stayAwakeCheck != null) dev.Settings.StayAwake = _stayAwakeCheck.Checked;
                        if (_showTouchesCheck != null) dev.Settings.ShowTouches = _showTouchesCheck.Checked;
                        _restoreMainCheck.Enabled = !_destroyAppCheck.Checked;
                        if (!_settingsSessionActive)
                        {
                            SaveConfigSafe("settings");
                            SendAudioStateToPhone(dev);
                        }
                        SyncModernSettingsFromBackings();
                        UpdateUiState();
        }
        private async Task RefreshResidentTrayIconAfterLoadAsync()
        {
            try
            {
                // Give Explorer/UI message loop a moment, then force NIM_DELETE + NIM_ADD so
                // an early constructor NIM_ADD swallowed by Windows 11 is reliably registered.
                await Task.Delay(600);
                if (_closing || IsDisposed) return;
                EnsureMainTrayIcon("LinkMirror");
                if (_bossTrayIcon != null)
                {
                    _bossTrayIcon.Visible = false;
                    _bossTrayIcon.Visible = true;
                }
                await Task.Delay(400);
                if (_closing || IsDisposed) return;
                PromoteResidentTrayIconOnce();
                AppLog.Write("Resident tray icon refresh completed after main window load.");
            }
            catch (Exception ex) { AppLog.Write("RefreshResidentTrayIconAfterLoad failed: " + ex.Message); }
        }
        private void PromoteResidentTrayIconOnce()
        {
            if (_config == null || _config.TrayIconPromotedOnce) return;
            try
            {
                string selfExe = Application.ExecutablePath;
                string baseKeyPath = @"Control Panel\NotifyIconSettings";
                bool wrote = false;
                using (Microsoft.Win32.RegistryKey baseKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(baseKeyPath, true))
                {
                    if (baseKey != null)
                    {
                        foreach (string subName in baseKey.GetSubKeyNames())
                        {
                            using (Microsoft.Win32.RegistryKey sub = baseKey.OpenSubKey(subName, true))
                            {
                                if (sub == null) continue;
                                object ep = sub.GetValue("ExecutablePath");
                                if (ep != null && string.Equals(ep.ToString(), selfExe, StringComparison.OrdinalIgnoreCase))
                                {
                                    sub.SetValue("IsPromoted", 1, Microsoft.Win32.RegistryValueKind.DWord);
                                    wrote = true;
                                }
                            }
                        }
                    }
                }
                if (wrote)
                {
                    _config.TrayIconPromotedOnce = true;
                    SaveConfigSafe("tray-icon-promote");
                    AppLog.Write("Tray icon promoted to main taskbar notification area (IsPromoted=1).");
                }
            }
            catch (Exception ex) { AppLog.Write("PromoteResidentTrayIconOnce failed: " + ex.Message); }
        }
        private async Task MainFormLoadAsync()
        {
            Task trayInitTask = RefreshResidentTrayIconAfterLoadAsync();
            try
            {
                RebuildDeviceList();
                ShowCachedCatalogForSelected();
                if (_config.Devices.Count == 0) SetStatus("正在准备…");
                await RefreshStatusesAsync(false);
                if (_closing) return;
                KickCatalogForSelected();
                _autoWatchArmed = true;
                if (_autoWatchTimer != null && !_autoWatchTimer.Enabled) _autoWatchTimer.Start();
                if (_config.Devices.Count == 0) SetStatus("还没有设备：点「添加设备」扫描并配对；USB 数据线授权后自动显示。");
            }
            catch (Exception ex)
            {
                AppLog.Write("MainFormLoad failed: " + ex.ToString());
                SetStatus("初始化出错：" + ex.Message);
            }
        }
        private async Task RefreshStatusesAsync(bool manual)
        {
            if (_statusRefreshing || _scanning) return;
            _statusRefreshing = true;
            int imported = ImportConnectedAdbDevices();
            UpdateUiState();
            List<DeviceConfig> snapshot = _config.Devices.ToList();
            HashSet<string> activeIds = new HashSet<string>();
            foreach (ScrcpySession session in _sessions.Values) activeIds.Add(session.DeviceId);
            foreach (DeviceConfig dev in snapshot)
            {
                if (!activeIds.Contains(dev.Id)) _states[dev.Id] = DeviceUiState.Checking;
            }
            RebuildDeviceList();
            SetStatus(imported > 0 ? string.Format("检测到 {0} 台已连接的 ADB 设备，正在检查…", imported) : "正在检查设备状态…");
            List<EndpointProbe> results = null;
            try
            {
                results = await Task.Run(() =>
                {
                    List<EndpointProbe> list = new List<EndpointProbe>();
                    foreach (DeviceConfig dev in snapshot)
                    {
                        if (activeIds.Contains(dev.Id))
                        {
                            EndpointProbe activeProbe = new EndpointProbe();
                            activeProbe.Host = dev.Host;
                            activeProbe.Port = dev.Port;
                            activeProbe.Serial = GetEffectiveSerial(dev);
                            activeProbe.State = "mirroring";
                            activeProbe.Model = dev.Model;
                            list.Add(activeProbe);
                        }
                        else
                        {
                            string serial = GetEffectiveSerial(dev);
                            if (UsbDeviceService.IsUsbSerial(serial) || string.IsNullOrEmpty(dev.Host))
                                list.Add(AdbService.ProbeSerial(serial, 1800));
                            else
                            {
                                EndpointProbe netProbe = ProbeNetworkForStatus(dev, 1800);
                                if (netProbe.State != "device" && !string.IsNullOrEmpty(dev.UsbSerial) && IsUsbDeviceOnline(dev))
                                    netProbe = AdbService.ProbeSerial(dev.UsbSerial, 1000);
                                list.Add(netProbe);
                            }
                        }
                    }
                    return list;
                });
            }
            catch (Exception ex)
            {
                AppLog.Write("RefreshStatusesAsync failed: " + ex.ToString());
                _statusRefreshing = false;
                UpdateUiState();
                SetStatus("检查设备状态失败：" + ex.Message);
                return;
            }
            if (_closing) return;
            bool dirty = false;
            int online = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                DeviceConfig dev = snapshot[i];
                EndpointProbe probe = results[i];
                if (activeIds.Contains(dev.Id))
                {
                    _states[dev.Id] = DeviceUiState.Mirroring;
                    online++;
                    continue;
                }
                if (probe.State == "device")
                {
                    _states[dev.Id] = DeviceUiState.Online;
                    _watchReconnectPending.Remove(dev.Id);
                    online++;
                    if (!string.IsNullOrEmpty(probe.Model) && probe.Model != dev.Model)
                    {
                        dev.Model = probe.Model;
                        dirty = true;
                    }
                }
                else if (probe.State == "unauthorized")
                {
                    _states[dev.Id] = DeviceUiState.Unauthorized;
                }
                else
                {
                    _states[dev.Id] = DeviceUiState.Offline;
                }
            }
            if (dirty) SaveConfigSafe("refresh");
            _statusRefreshing = false;
            if (_closing) return;
            RebuildDeviceList();
            if (manual)
            {
                SetStatus(string.Format("状态刷新完成：{0} 台在线 / 共 {1} 台。", online, _config.Devices.Count));
            }
        }
                private readonly Dictionary<string, int> _unpairedUsbAbsentTicks = new Dictionary<string, int>(StringComparer.Ordinal);
                private async Task AutoWatchTickAsync()
                {
            if (_closing || !_autoWatchArmed || _autoWatchBusy || _config == null) return;
            if (IsBusy || _scanning) return;
            _autoWatchBusy = true;
            try
            {
                foreach (DeviceConfig dev in _config.Devices.ToList())
                {
                    if (_closing || !_autoWatchArmed) return;
                                                            if (IsBusy || _scanning) return;
                                                            if (!IsPairTrusted(dev))
                                                            {
                                                            if (IsUsbDeviceOnline(dev))
                                                            {
                                                            if (!string.IsNullOrEmpty(dev.Id)) _unpairedUsbAbsentTicks[dev.Id] = 0;
                                                            }
                                                            else
                                                            {
                                                            int cnt = 1;
                                                            if (!string.IsNullOrEmpty(dev.Id) && _unpairedUsbAbsentTicks.ContainsKey(dev.Id)) cnt = _unpairedUsbAbsentTicks[dev.Id] + 1;
                                                            if (!string.IsNullOrEmpty(dev.Id)) _unpairedUsbAbsentTicks[dev.Id] = cnt;
                                                            if (cnt >= 3)
                                                            {
                                                            AppLog.Write("Removed unpaired device from list after USB disconnected: " + dev.GetDisplayName());
                                                            if (!string.IsNullOrEmpty(dev.Id))
                                                            {
                                                            _unpairedUsbAbsentTicks.Remove(dev.Id);
                                                            StopSession(ScreenKey(dev.Id), false);
                                                            }
                                                            _config.Devices.Remove(dev);
                                                            SaveConfigSafe("remove-unpaired-no-usb");
                                                            RebuildDeviceList();
                                                            UpdateUiState();
                                                            continue;
                                                            }
                                                            continue;
                                                            }
                                                            }
                                                            try
                                                            {
                                                            if (!string.IsNullOrEmpty(dev.UsbSerial) && IsUsbDeviceOnline(dev))
                                        {
                                        DateTime lk;
                                        bool usbPinned = _preferUsbLocalLockUntilUtc.TryGetValue(dev.Id, out lk) && DateTime.UtcNow < lk;
                                        if (!usbPinned)
                                        {
                                        string usSerial = dev.UsbSerial;
                                        string usbPairRes = await Task.Run(delegate { return QueryPhoneModeViaUsb(usSerial); });
                                        string usbCmode = ""; bool usbPref = false;
                                        if (!string.IsNullOrEmpty(usbPairRes))
                                        {
                                            string[] parts = usbPairRes.Split('|');
                                            usbCmode = parts.Length > 0 ? parts[0] : "";
                                            usbPref = parts.Length > 1 && parts[1] == "1";
                                        }
                                        bool isUsbModePhone = !string.IsNullOrEmpty(usbCmode) ? (usbCmode == "usb") : usbPref;
                                        if (!string.IsNullOrEmpty(usbCmode) || usbPref)
                                        {
                                        if (dev.PreferUsb != isUsbModePhone)
                                        {
                                        dev.PreferUsb = isUsbModePhone;
                                        if (dev.PreferUsb && string.IsNullOrEmpty(dev.UsbSerial)) dev.UsbSerial = usSerial;
                                        SaveConfigSafe("usb-mode-bridge");
                                        AppLog.Write("Mode synced from phone via USB bridge for " + dev.GetDisplayName() + ": cmode=" + usbCmode + " preferUsb=" + dev.PreferUsb);
                                        RebuildDeviceList();
                                        UpdateUiState();
                                        }
                                        }
                                        }
                                        }
                                        }
                                        catch { }
                                        ConnectorState connector = new ConnectorState();
                    bool hasNetworkHost = !string.IsNullOrEmpty(dev.Host) && dev.Port > 0;
                    bool isPairedDev = _security != null && _security.IsDeviceTrusted(dev);
                    if (hasNetworkHost && (isPairedDev || !_config.RequireConnectorAuth))
                    {
                        connector = await Task.Run(() => QueryConnectorState(dev, dev.Host, 300));
                    }
                    if (connector.gotReply && connector.hasPreferUsb && dev.PreferUsb != connector.preferUsb)
                    {
                        DateTime lockUntil;
                        bool locallyPinned = _preferUsbLocalLockUntilUtc.TryGetValue(dev.Id, out lockUntil) && DateTime.UtcNow < lockUntil;
                        if (locallyPinned)
                        {
                            // PC just switched channel (manual or unplug auto): push preference back to phone instead of reverting.
                            SendPreferUsbStateToPhone(dev);
                        }
                        else
                        {
                            dev.PreferUsb = connector.preferUsb;
                            SaveConfigSafe("usb-pref");
                            AppLog.Write("USB preference synced from App for " + dev.GetDisplayName() + ": preferUsb=" + dev.PreferUsb);
                            if (dev.PreferUsb && string.IsNullOrEmpty(dev.UsbSerial))
                            {
                                string us = FindUsbSerialForDevice(dev);
                                if (!string.IsNullOrEmpty(us)) dev.UsbSerial = us;
                            }
                            _usbWholeMirrorTracked.Remove(dev.Id);
                            RebuildDeviceList();
                            UpdateUiState();
                        }
                    }
                    if (string.IsNullOrEmpty(dev.Host) || dev.Port <= 0)
                    {
                        UpdateUsbOnlyWatchState(dev);
                        continue;
                    }
                    if (_closing) return;
                    if (connector.gotReply)
                    {
                        DetailLog("Connector poll " + dev.Host + ": port=" + connector.port + " epoch=" + connector.epoch
                            + " active=" + connector.active + " requestSeq=" + connector.requestSeq
                            + " requestAction=" + (connector.requestAction ?? ""));
                    }
                    if (IsBusy || _scanning) return;
                    if (connector.gotReply && connector.active && connector.port >= 1024)
                    {
                        bool newEpoch = false;
                        long lastEpoch;
                        if (!_lastConnectorEpoch.TryGetValue(dev.Id, out lastEpoch) || lastEpoch != connector.epoch)
                        {
                            newEpoch = true;
                            _lastConnectorEpoch[dev.Id] = connector.epoch;
                        }
                        if (dev.Port != connector.port)
                        {
                            int oldPort = dev.Port;
                            dev.Port = connector.port;
                            SaveConfigSafe("connector-port");
                            AppLog.Write(string.Format("Connector port updated for {0}: {1} -> {2}", dev.Host, oldPort, connector.port));
                            UpdateDeviceRow(dev.Id);
                            UpdateUiState();
                        }
                        if (newEpoch)
                        {
                            _autoOpenDone.Remove(dev.Id);
                            if (GetSessionCountForDevice(dev.Id) == 0) _states[dev.Id] = DeviceUiState.Offline;
                            AppLog.Write(string.Format("Connector active from {0}: port={1} epoch={2}", dev.Host, connector.port, connector.epoch));
                        }
                    }
                    // Explicit requests come from the tablet's "整机投屏" / "全屏"
                    // buttons. Handle them before the "session already open" skip
                    // below: fullscreen toggling needs to work while the mirror is open.
                    if (connector.gotReply && connector.requestSeq > 0 && !string.IsNullOrEmpty(connector.requestAction))
                    {
                        await HandleConnectorRequestAsync(dev, connector);
                        if (_closing) return;
                    }
                    DeviceUiState previous;
                    if (!_states.TryGetValue(dev.Id, out previous)) previous = DeviceUiState.Unknown;
                    bool portOpen = await Task.Run(() => AdbService.TcpProbe(dev.Host, dev.Port, 350));
                    if (_closing) return;
                    if (IsBusy || _scanning) return;
                    bool usbLinkUp = IsUsbDeviceOnline(dev);
                    if (!portOpen && !usbLinkUp)
                    {
                        // Remember that this endpoint actually went away. Polling
                        // "adb devices" can still show the old connection briefly, so
                        // do not let that overwrite the Offline state until a probe
                        // confirms the service is reachable again.
                        _watchReconnectPending.Add(dev.Id);
                        _autoOpenDone.Remove(dev.Id);
                        if (previous != DeviceUiState.Offline)
                        {
                            _states[dev.Id] = DeviceUiState.Offline;
                            UpdateDeviceRow(dev.Id);
                            UpdateUiState();
                            AppLog.Write(string.Format("Auto watch: {0}:{1} {2} -> Offline (tcp closed)", dev.Host, dev.Port, previous));
                        }
                        continue;
                    }
                    if (GetSessionCountForDevice(dev.Id) > 0)
                    {
                        // 投屏窗口仍开着时也做 TCP 探测：adbd 被 App 重启会短暂关端口，
                        // 此时清除“已处理”标记，等旧窗口退出、端口回来后可自动打开新窗口。
                        continue;
                    }
                    bool reconnectPending = _watchReconnectPending.Contains(dev.Id);
                    if (previous == DeviceUiState.Online && !reconnectPending)
                    {
                        _autoOpenDone.Add(dev.Id);
                        continue;
                    }
                    string effectiveProbeSerial = GetEffectiveSerial(dev);
                    EndpointProbe probe = usbLinkUp
                        ? await Task.Run(() => AdbService.ProbeSerial(effectiveProbeSerial, 1500))
                        : await Task.Run(() => ProbeNetworkForStatus(dev, 1600));
                    if (_closing) return;
                    if (IsBusy || _scanning) return;
                    if (GetSessionCountForDevice(dev.Id) > 0)
                    {
                        continue;
                    }
                    DeviceUiState next;
                    if (probe.State == "device") next = DeviceUiState.Online;
                    else if (probe.State == "unauthorized") next = DeviceUiState.Unauthorized;
                    else next = DeviceUiState.Offline;
                    if (next != DeviceUiState.Online) _autoOpenDone.Remove(dev.Id);
                    if (next == DeviceUiState.Online && !string.IsNullOrEmpty(probe.Model) && probe.Model != dev.Model)
                    {
                        dev.Model = probe.Model;
                        SaveConfigSafe("auto-watch");
                    }
                    bool cameOnline = (previous == DeviceUiState.Offline || previous == DeviceUiState.Unknown || previous == DeviceUiState.Unauthorized)
                        && next == DeviceUiState.Online;
                    bool shouldAutoOpen = _config.AutoOpenWholeOnOnline && cameOnline && !_autoOpenDone.Contains(dev.Id);
                    if (shouldAutoOpen) _autoOpenDone.Add(dev.Id);
                    if (next == DeviceUiState.Online) _autoOpenDone.Add(dev.Id);
                    if (previous != next)
                    {
                        _states[dev.Id] = next;
                        UpdateDeviceRow(dev.Id);
                        UpdateUiState();
                        AppLog.Write(string.Format("Auto watch: {0}:{1} {2} -> {3}", dev.Host, dev.Port, previous, next));
                        if (next == DeviceUiState.Online)
                        {
                            SetStatus("设备上线：" + dev.GetDisplayName());
                        }
                    }
                    if (next == DeviceUiState.Online && (reconnectPending || previous == DeviceUiState.Offline || previous == DeviceUiState.Unauthorized))
                    {
                        _watchReconnectPending.Remove(dev.Id);
                    }
                    if (shouldAutoOpen)
                    {
                        AppLog.Write(string.Format("Auto watch: opening whole mirror for {0}:{1} ({2})", dev.Host, dev.Port, dev.GetDisplayName()));
                        await OpenWholeMirrorAutomaticallyAsync(dev);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("AutoWatchTickAsync failed: " + ex.ToString());
            }
            finally
            {
                _autoWatchBusy = false;
            }
        }
        private async Task OpenWholeMirrorAutomaticallyAsync(DeviceConfig dev)
        {
            if (_closing || dev == null || GetSessionCountForDevice(dev.Id) > 0) return;
            try
            {
                string key = ScreenKey(dev.Id);
                if (_sessions.ContainsKey(key)) return;
                if (IsBusy) return;
                SetStatus("设备已上线，正在自动打开整机投屏：" + dev.GetDisplayName());
                SaveConfigSafe("auto-open");
                await StartSessionAndVerifyAsync(dev, "screen", null, key);
            }
            catch (Exception ex)
            {
                AppLog.Write("OpenWholeMirrorAutomaticallyAsync failed: " + ex.ToString());
                SetStatus("自动打开整机投屏失败：" + ex.Message);
            }
        }
        private async Task<bool> ApplyAudioModeFromTabletRequestAsync(DeviceConfig dev, string action)
        {
            if (_closing || dev == null) return false;
            string mode = action == "audio_computer" ? "computer"
                : (action == "audio_tablet" ? "tablet" : "both");
            // Snapshot open mirror sessions before changing the shared audio setting.
            List<ScrcpySession> reopen = new List<ScrcpySession>();
            foreach (KeyValuePair<string, ScrcpySession> kv in _sessions)
            {
                if (kv.Value != null && kv.Value.DeviceId == dev.Id && !kv.Value.Stopping) reopen.Add(kv.Value);
            }
            dev.Settings.AudioMode = mode;
            bool prevLoading = _loadingSettings;
            _loadingSettings = true;
            try
            {
                if (dev.Id == _selectedDeviceId && _audioCombo != null)
                {
                    int idx = IndexOrZero(AudioValues, mode);
                    _audioCombo.SelectedIndex = idx;
                    if (_audioDropdown != null) _audioDropdown.SelectedIndex = idx;
                }
            }
            finally { _loadingSettings = prevLoading; }
            SaveConfigSafe("tablet-audio");
            UpdateUiState();
                        string modeLabel = mode == "computer" ? "仅电脑播放" : (mode == "tablet" ? "仅设备播放" : "两边同时播放");
                        SetStatus(L10n.IsEnglish
                            ? ("Audio switched to " + (mode == "computer" ? "PC only" : mode == "tablet" ? "Device only" : "Both")
                                + (reopen.Count > 0 ? " — reopening mirror windows…" : " (applies to new windows)"))
                            : ("已按手机请求切换投屏音频：" + modeLabel + (reopen.Count > 0 ? "，正在重开投屏窗口…" : "（下次打开窗口生效）")));
            AppLog.Write("Tablet audio mode applied: device=" + dev.Id + " mode=" + mode + " reopen=" + reopen.Count);
            foreach (ScrcpySession old in reopen)
            {
                string key = old.Key;
                string kind = old.Kind;
                string serial = old.Serial;
                AppInfo app = null;
                if (kind == "app" && !string.IsNullOrEmpty(old.AppPackage))
                {
                    List<AppInfo> cat;
                    if (_catalogs.TryGetValue(dev.Id, out cat) && cat != null)
                        app = cat.FirstOrDefault(a => string.Equals(a.Package, old.AppPackage, StringComparison.OrdinalIgnoreCase));
                    if (app == null)
                        app = new AppInfo { Package = old.AppPackage, Label = old.AppLabel, IconFile = old.AppIconFile };
                }
                old.ReturnToPreviousMainOnClose = false;
                StopSession(key, false);
                await Task.Delay(300);
                if (_closing || IsDisposed || FindDeviceById(dev.Id) == null) return false;
                if (kind == "app" && app != null) BeginAppLoading(key);
                ScrcpySession fresh = LaunchScrcpySession(dev, kind, kind == "app" ? app : null, key, serial);
                _sessions[key] = fresh;
                _states[dev.Id] = DeviceUiState.Online;
            }
            UpdateDeviceRow(dev.Id);
            UpdateUiState();
            return true;
        }
        private async Task HandleConnectorRequestAsync(DeviceConfig dev, ConnectorState connector)
        {
            if (dev == null) return;
            if (_config.RequireConnectorAuth && (_security == null || !_security.IsDeviceTrusted(dev)))
            {
                LogSecurityReject("untrusted_device_request", dev.Host ?? "");
                return;
            }
            long seq = connector.requestSeq;
            string action = connector.requestAction ?? "";
            long previousSeq;
            if (_lastConnectorRequestSeq.TryGetValue(dev.Id, out previousSeq) && previousSeq == seq)
            {
                // The tablet repeats an unacknowledged request on every query.
                // Re-send the cached receipt without executing the action twice.
                string cachedAck;
                if (_lastConnectorAck.TryGetValue(dev.Id, out cachedAck)) SendConnectorUdpForDevice(dev, cachedAck);
                return;
            }
            _lastConnectorRequestSeq[dev.Id] = seq;
            AppLog.Write(string.Format("Tablet request received from {0}: seq={1} action={2}", dev.Host, seq, action));
            bool ok = false;
            string reason = "";
            string powerAction = "";
            try
            {
                if (action == "open")
                {
                    ok = await OpenWholeMirrorForTabletRequestAsync(dev, null);
                    if (!ok) reason = "open_failed";
                }
                else if (action == "open_usb")
                {
                    string usbSerial = FindUsbSerialForDevice(dev);
                    if (string.IsNullOrEmpty(usbSerial))
                    {
                        ok = false;
                        reason = "no_usb";
                    }
                    else
                    {
                        ScrcpySession existingWhole = GetSession(ScreenKey(dev.Id));
                        if (existingWhole != null && !string.Equals(existingWhole.Serial, usbSerial, StringComparison.Ordinal))
                        {
                            AppLog.Write("Switching existing whole mirror to USB wired serial " + usbSerial);
                            StopSession(ScreenKey(dev.Id), true);
                            await Task.Delay(350);
                        }
                        ok = await OpenWholeMirrorForTabletRequestAsync(dev, usbSerial);
                        if (!ok && reason.Length == 0) reason = "open_failed";
                    }
                }
                else if (action == "fullscreen_toggle")
                {
                    reason = await ToggleWholeMirrorFullscreenForTabletRequestAsync(dev);
                    ok = reason.Length == 0;
                }
                else if (action == "close")
                {
                    string closeKey = ScreenKey(dev.Id);
                    if (GetSession(closeKey) == null)
                    {
                        AppLog.Write("Tablet request: whole mirror already closed for " + closeKey);
                        ok = true;
                    }
                    else
                    {
                        AppLog.Write("Tablet request: closing whole mirror for " + closeKey);
                        StopSession(closeKey, true);
                        ok = GetSession(closeKey) == null;
                        if (!ok) reason = "close_failed";
                    }
                }
                                else if (action == "audio_computer" || action == "audio_tablet" || action == "audio_both")
                                {
                                    ok = await ApplyAudioModeFromTabletRequestAsync(dev, action);
                                    if (!ok) reason = "audio_failed";
                                }
                                else if (action == "sleep" || action == "shutdown")
                                {
                                    // Acknowledge first, then execute shortly afterwards from a
                                    // background task so the tablet receives the receipt before
                                    // the PC suspends or powers off. No countdown delay.
                                    ok = true;
                                    powerAction = action;
                                }
                                else
                                {
                                    reason = "bad_action";
                                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Tablet request failed: " + ex.ToString());
                reason = action == "open" ? "open_failed" : "fullscreen_failed";
                ok = false;
            }
            ScrcpySession screen = GetSession(ScreenKey(dev.Id));
            bool mirrorOpen = screen != null;
            bool fullscreen = mirrorOpen && IsWholeMirrorFullscreen(screen);
                        if (!mirrorOpen && action != "open" && action != "open_usb" && action != "close" && action != "sleep" && action != "shutdown"
                            && action != "audio_computer" && action != "audio_tablet" && action != "audio_both") reason = "no_mirror";
            bool viaUsbNow = mirrorOpen && screen != null && UsbDeviceService.IsUsbSerial(screen.Serial);
            string ack = "SCRCPYPAD_ACK v1 seq=" + seq + " action=" + action
                + " ok=" + (ok ? "1" : "0") + " mirror=" + (mirrorOpen ? "1" : "0")
                + " fullscreen=" + (fullscreen ? "1" : "0")
                                + " viaUsb=" + (viaUsbNow ? "1" : "0")
                                + " audio=" + (dev.Settings.AudioMode ?? "computer")
                                + (reason.Length > 0 ? " reason=" + reason : "");
            _lastConnectorAck[dev.Id] = ack;
            SendConnectorUdpForDevice(dev, ack);
            AppLog.Write("Tablet request result: seq=" + seq + " action=" + action + " ok=" + ok
                + " mirror=" + mirrorOpen + " fullscreen=" + fullscreen
                + (reason.Length > 0 ? " reason=" + reason : ""));
            if (powerAction.Length > 0) SchedulePowerAction(powerAction);
        }
        private static bool TryEnableShutdownPrivilege(out string detail)
        {
            detail = "";
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), 0x20 | 0x8, out token))
                {
                    detail = "OpenProcessToken failed win32Error=" + Marshal.GetLastWin32Error();
                    return false;
                }
                LUID luid;
                if (!LookupPrivilegeValue(null, "SeShutdownPrivilege", out luid))
                {
                    detail = "LookupPrivilegeValue(SeShutdownPrivilege) failed win32Error=" + Marshal.GetLastWin32Error();
                    return false;
                }
                TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Luid = luid;
                tp.Attributes = 0x2; // SE_PRIVILEGE_ENABLED
                bool adjusted = AdjustTokenPrivileges(token, false, ref tp,
                    (uint)Marshal.SizeOf(typeof(TOKEN_PRIVILEGES)), IntPtr.Zero, IntPtr.Zero);
                int error = Marshal.GetLastWin32Error();
                if (!adjusted || error == 1300) // ERROR_NOT_ALL_ASSIGNED
                {
                    detail = "AdjustTokenPrivileges failed returned=" + adjusted + " win32Error=" + error;
                    return false;
                }
                detail = "SeShutdownPrivilege enabled (win32Error=" + error + ")";
                return true;
            }
            finally
            {
                if (token != IntPtr.Zero) CloseHandle(token);
            }
        }
        private void SchedulePowerAction(string action)
        {
            bool dryRun = string.Equals(Environment.GetEnvironmentVariable("SCRCPYPAD_POWER_DRYRUN"), "1", StringComparison.Ordinal);
            AppLog.Write("Power: accepted tablet " + action + " request" + (dryRun ? " [dry-run]" : "") + "; executing after ACK delay.");
            Task.Run(delegate
            {
                try
                {
                    System.Threading.Thread.Sleep(350);
                    string privilege;
                    bool privilegeOk = TryEnableShutdownPrivilege(out privilege);
                    AppLog.Write("Power: " + (privilegeOk ? "privilege ok: " : "privilege enable failed: ") + privilege);
                    if (dryRun)
                    {
                        if (action == "sleep")
                        {
                            IntPtr module = LoadLibrary("powrprof.dll");
                            bool exportFound = module != IntPtr.Zero && GetProcAddress(module, "SetSuspendState") != IntPtr.Zero;
                            if (module != IntPtr.Zero) FreeLibrary(module);
                            AppLog.Write("Power dry-run: would call SetSuspendState(hibernate=False, forceCritical=True, disableWakeEvent=False); exportFound=" + exportFound);
                        }
                        else
                        {
                            string shutdownExe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
                            AppLog.Write("Power dry-run: would run \"" + shutdownExe + " /s /t 0 /f\"; exeExists=" + File.Exists(shutdownExe));
                        }
                        return;
                    }
                    if (action == "sleep")
                    {
                        // Same request as the desktop SleepButton: pure S3 sleep,
                        // not hibernation (do NOT use rundll32 powrprof). SetSuspendState
                        // needs SeShutdownPrivilege enabled in this process first.
                        try
                        {
                            // Use the same strong-typed WinForms wrapper as the desktop
                            // SleepButton (PowerState.Suspend -> hibernate=false).
                            System.Windows.Forms.Application.SetSuspendState(
                                System.Windows.Forms.PowerState.Suspend, true, false);
                            AppLog.Write("Power: Application.SetSuspendState(Suspend,true,false) returned normally.");
                        }
                        catch (Exception ex)
                        {
                            AppLog.Write("Power: Application.SetSuspendState(Suspend,true,false) failed: " + ex.ToString());
                            bool result = SetSuspendState(false, false, false);
                            AppLog.Write("Power: fallback SetSuspendState(false,false,false) returned " + result + " win32Error=" + Marshal.GetLastWin32Error());
                        }
                    }
                    else if (action == "shutdown")
                    {
                        string shutdownExe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
                        ProcessResult result = ProcessRunner.Run(shutdownExe, "/s /t 0 /f", 5000, RuntimeManager.RuntimeDir);
                        AppLog.Write("Power: shutdown.exe exit=" + result.ExitCode + " output=" + (result.Output ?? "").Replace("\r", " ").Replace("\n", " ").Trim());
                        if (result.ExitCode != 0)
                        {
                            bool initiated = InitiateSystemShutdownEx(null, null, 0, true, false, 0);
                            AppLog.Write("Power: InitiateSystemShutdownEx fallback returned " + initiated + " win32Error=" + Marshal.GetLastWin32Error());
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write("Power action failed: " + ex.ToString());
                }
            });
        }
        private async Task<bool> OpenWholeMirrorForTabletRequestAsync(DeviceConfig dev, string usbSerialOverride = null)
        {
            if (_closing) return false;
            string key = ScreenKey(dev.Id);
            if (_sessions.ContainsKey(key))
            {
                await ActivateSessionWindowReliablyAsync(key);
                SetStatus("设备请求显示整机投屏：" + dev.GetDisplayName());
                AppLog.Write("Tablet request: whole mirror already open; activated " + key);
                return true;
            }
            if (IsBusy) return false;
            // Do not use EnsureDeviceOnlineAsync here: it shows a modal dialog on
            // failure, which would stall the background watcher.
            string targetSerial = !string.IsNullOrEmpty(usbSerialOverride) ? usbSerialOverride : GetEffectiveSerial(dev);
            bool pureUsbTarget = UsbDeviceService.IsUsbSerial(targetSerial);
            EndpointProbe probe = await Task.Run(() => pureUsbTarget
                ? AdbService.ProbeSerial(targetSerial, 2000)
                : ProbeNetworkForStatus(dev, 1600));
            if (_closing) return false;
            if (probe.State != "device" && !pureUsbTarget)
            {
                probe = await Task.Run(() => AdbService.ProbeSerial(targetSerial, 1200));
            }
            if (probe.State != "device")
            {
                _states[dev.Id] = probe.State == "unauthorized" ? DeviceUiState.Unauthorized : DeviceUiState.Offline;
                UpdateDeviceRow(dev.Id);
                UpdateUiState();
                AppLog.Write("Tablet request: device not ready, state=" + probe.State);
                return false;
            }
            _watchReconnectPending.Remove(dev.Id);
            if (!string.IsNullOrEmpty(probe.Model) && !string.Equals(probe.Model, dev.Model, StringComparison.OrdinalIgnoreCase))
            {
                dev.Model = probe.Model;
                SaveConfigSafe("tablet-request");
            }
            _states[dev.Id] = DeviceUiState.Online;
            UpdateDeviceRow(dev.Id);
            UpdateUiState();
            if (_sessions.ContainsKey(key))
            {
                ActivateSessionWindow(key);
                return true;
            }
            AppLog.Write("Tablet request: opening whole mirror for " + dev.Host + ":" + dev.Port);
            SetStatus("设备请求打开整机投屏：" + dev.GetDisplayName());
            await StartSessionAndVerifyAsync(dev, "screen", null, key, false, usbSerialOverride);
            ScrcpySession opened = GetSession(key);
            if (opened == null) return false;
            // The request came from the tablet while another desktop window
            // (e.g. Chrome) was foreground. Explicitly bring the new mirror in
            // front instead of relying on scrcpy's default window activation.
            // The SDL window can take a moment after creation before it accepts
            // foreground activation, so retry briefly.
            await ActivateSessionWindowReliablyAsync(key);
            return _sessions.ContainsKey(key);
        }
        private async Task<string> ToggleWholeMirrorFullscreenForTabletRequestAsync(DeviceConfig dev)
        {
            string key = ScreenKey(dev.Id);
            ScrcpySession session = GetSession(key);
            if (session == null || session.Process == null || session.Process.HasExited)
            {
                AppLog.Write("Tablet request: fullscreen ignored, no whole mirror for " + dev.Id);
                return "no_mirror";
            }
            bool wasFullscreen = IsWholeMirrorFullscreen(session);
            await ActivateSessionWindowReliablyAsync(key);
            await Task.Delay(160);
            if (_closing) return "fullscreen_failed";
            session.Process.Refresh();
            IntPtr hwnd = session.Process.MainWindowHandle;
            if (hwnd == IntPtr.Zero)
            {
                AppLog.Write("Tablet request: fullscreen failed, no window handle for " + key);
                return "fullscreen_failed";
            }
            bool sent = WindowNative.SendScrcpyF11(hwnd);
            AppLog.Write("Tablet request: fullscreen toggle for " + key + " sent=" + sent + " wasFullscreen=" + wasFullscreen);
            if (!sent)
            {
                return "fullscreen_failed";
            }
            bool expected = !wasFullscreen;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(1400);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(80);
                if (_closing) return "fullscreen_failed";
                if (IsWholeMirrorFullscreen(session) == expected)
                {
                    AppLog.Write("Tablet request: fullscreen now " + (expected ? "on" : "off") + " for " + key);
                    return "";
                }
            }
            AppLog.Write("Tablet request: fullscreen state did not change within timeout for " + key);
            return "fullscreen_failed";
        }
        private bool IsWholeMirrorFullscreen(ScrcpySession session)
        {
            if (session == null || session.Process == null) return false;
            try
            {
                WindowOverlayState state;
                if (_overlays.TryGetValue(session.Key, out state) && state.FullscreenActive) return true;
                session.Process.Refresh();
                IntPtr hwnd = session.Process.MainWindowHandle;
                if (hwnd == IntPtr.Zero) return false;
                WindowNative.RECT rect;
                if (WindowNative.GetWindowRect(hwnd, out rect)) return IsFullscreenMirrorWindow(hwnd, DockRect(rect));
            }
            catch { }
            return false;
        }
        private int[] GetScanPorts()
        {
            HashSet<int> ports = new HashSet<int>();
            ports.Add(5555);
            foreach (DeviceConfig dev in _config.Devices) ports.Add(dev.Port);
            return ports.ToArray();
        }
        private DeviceConfig FindDeviceByEndpoint(string host, int port)
        {
            foreach (DeviceConfig dev in _config.Devices)
            {
                if (dev.Port == port && string.Equals(dev.Host, host, StringComparison.OrdinalIgnoreCase)) return dev;
            }
            return null;
        }
        private static bool TryParseNetworkSerial(string serial, out string host, out int port)
        {
            host = "";
            port = 0;
            if (string.IsNullOrEmpty(serial)) return false;
            int colon = serial.LastIndexOf(':');
            if (colon <= 0 || colon >= serial.Length - 1) return false;
            string candidate = serial.Substring(0, colon).Trim();
            int parsedPort;
            if (!int.TryParse(serial.Substring(colon + 1).Trim(), out parsedPort) || parsedPort < 1 || parsedPort > 65535) return false;
            IPAddress address;
            if (!IPAddress.TryParse(candidate, out address) || address.AddressFamily != AddressFamily.InterNetwork) return false;
            host = address.ToString();
            port = parsedPort;
            return true;
        }
        /// <summary>
        /// Brings devices that are already connected to the shared adb server (for example a phone
        /// connected with adb pair / adb connect on a random wireless-debugging port) into the saved
        /// device list. LAN scanning alone cannot discover random ports or read adb's connection table.
        /// </summary>
        private int ImportConnectedAdbDevices()
        {
            Dictionary<string, AdbDeviceInfo> connected;
            try { connected = AdbService.GetDevices(); }
            catch (Exception ex)
            {
                AppLog.Write("Import connected ADB devices failed: " + ex.Message);
                return 0;
            }
            if (connected == null || connected.Count == 0)
            {
                lock (_usbMapGate) { _usbSerialStates.Clear(); }
                return 0;
            }
            lock (_usbMapGate)
            {
                _usbSerialStates.Clear();
                foreach (KeyValuePair<string, AdbDeviceInfo> pair in connected)
                {
                    if (UsbDeviceService.IsUsbSerial(pair.Key) && pair.Value != null)
                        _usbSerialStates[pair.Key] = pair.Value.State;
                }
            }
            ScheduleUsbWlanIpRefresh(connected);
            bool dirty = false;
            int changed = 0;
            foreach (KeyValuePair<string, AdbDeviceInfo> pair in connected)
            {
                AdbDeviceInfo info = pair.Value;
                if (info == null || (info.State != "device" && info.State != "unauthorized")) continue;
                string host;
                int port;
                if (!TryParseNetworkSerial(info.Serial, out host, out port)) continue;
                DeviceConfig dev = FindDeviceByEndpoint(host, port);
                bool becameKnownEndpoint = false;
                if (dev == null)
                {
                    // Wireless debugging picks a new random port for every session. Reuse the saved
                    // entry for the same phone/IP if there is one instead of accumulating stale ports.
                    foreach (DeviceConfig candidate in _config.Devices)
                    {
                        if (candidate == null) continue;
                        if (!string.Equals(candidate.Host, host, StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.IsNullOrEmpty(candidate.Model) || string.IsNullOrEmpty(info.Model) ||
                            string.Equals(candidate.Model, info.Model, StringComparison.OrdinalIgnoreCase))
                        {
                            dev = candidate;
                            break;
                        }
                    }
                    if (dev == null)
                    {
                        // Pair-first network rule: never auto-import unknown network ADB endpoints
                        // into the list from periodic adb devices polling.
                        DeviceConfig trustProbe = new DeviceConfig();
                        trustProbe.Host = host;
                        trustProbe.Port = port;
                        if (_security == null || !_security.IsDeviceTrusted(trustProbe)) continue;
                        dev = new DeviceConfig();
                        dev.Host = host;
                        dev.Port = port;
                        _config.Devices.Add(dev);
                        _security.UpdateDeviceAffinity(dev);
                        dirty = true;
                        changed++;
                        becameKnownEndpoint = true;
                        AppLog.Write(string.Format("Imported connected ADB device {0} state={1} model={2}", info.Serial, info.State, info.Model));
                    }
                    else if (dev.Port != port)
                    {
                        int oldPort = dev.Port;
                        dev.Port = port;
                        dirty = true;
                        changed++;
                        becameKnownEndpoint = true;
                        AppLog.Write(string.Format("Updated ADB port for connected device {0}: {1} -> {2}", host, oldPort, port));
                    }
                }
                if (info.State == "device")
                {
                    if (!string.IsNullOrEmpty(info.Model) && !string.Equals(dev.Model, info.Model, StringComparison.OrdinalIgnoreCase))
                    {
                        dev.Model = info.Model;
                        dirty = true;
                    }
                    if (!string.IsNullOrEmpty(info.Model) && dev.Name == "未授权设备")
                    {
                        dev.Name = "";
                        dirty = true;
                    }
                    if (!_watchReconnectPending.Contains(dev.Id)) _states[dev.Id] = DeviceUiState.Online;
                    SendConnectorLinked(dev);
                }
                else
                {
                    _states[dev.Id] = DeviceUiState.Unauthorized;
                    if (string.IsNullOrEmpty(dev.Model) && string.IsNullOrEmpty(dev.Name))
                    {
                        dev.Name = "未授权设备";
                        dirty = true;
                    }
                }
                if (becameKnownEndpoint)
                {
                    _selectedDeviceId = dev.Id;
                    _selectedAppPackage = null;
                }
            }
            dirty |= ImportUsbDevicesIntoList(connected);
            if (dirty) SaveConfigSafe("adb-import");
            if (changed > 0) AppLog.Write("ADB import: added/updated " + changed + " connected device(s).");
            return changed;
        }
        private void SendConnectorLinked(DeviceConfig dev)
        {
            if (dev == null || string.IsNullOrEmpty(dev.Host)) return;
            bool mirrorOpen = false;
            bool fullscreen = false;
            bool viaUsb = false;
            ScrcpySession screen = GetSession(ScreenKey(dev.Id));
            if (screen != null)
            {
                mirrorOpen = true;
                fullscreen = IsWholeMirrorFullscreen(screen);
                viaUsb = UsbDeviceService.IsUsbSerial(screen.Serial);
            }
            string preferToken = IsPreferUsbLocalLocked(dev) ? (" preferUsb=" + (dev.PreferUsb ? "1" : "0") + " cmode=" + (dev.PreferUsb ? "usb" : "wifi")) : "";
            SendConnectorUdpForDevice(dev, ConnectorLinkedMessage);
                        SendConnectorUdpForDevice(dev, "SCRCPYPAD_PC_STATE v1 mirror=" + (mirrorOpen ? "1" : "0") + " fullscreen=" + (fullscreen ? "1" : "0")
                            + " viaUsb=" + (viaUsb ? "1" : "0") + " audio=" + (dev.Settings.AudioMode ?? "computer") + preferToken);
        }

        private bool IsPreferUsbLocalLocked(DeviceConfig dev)
        {
            if (dev == null) return false;
            DateTime lockUntil;
            return _preferUsbLocalLockUntilUtc.TryGetValue(dev.Id, out lockUntil) && DateTime.UtcNow < lockUntil;
        }

        private void SendPreferUsbStateToPhone(DeviceConfig dev)
        {
            if (dev == null || string.IsNullOrEmpty(dev.Host)) return;
            try
            {
                                string inner = "SCRCPYPAD_PC_STATE v1 preferUsb=" + (dev.PreferUsb ? "1" : "0") + " cmode=" + (dev.PreferUsb ? "usb" : "wifi");
                SendConnectorUdpForDevice(dev, inner);
            }
            catch { }
        }

                private void SendAudioStateToPhone(DeviceConfig dev)
                {
                    if (dev == null || string.IsNullOrEmpty(dev.Host)) return;
                    try
                    {
                        string inner = "SCRCPYPAD_PC_STATE v1 audio=" + (dev.Settings.AudioMode ?? "computer");
                        SendConnectorUdpForDevice(dev, inner);
                    }
                    catch { }
                }
                private void MarkPreferUsbLocalOverride(DeviceConfig dev)
        {
            if (dev != null) _preferUsbLocalLockUntilUtc[dev.Id] = DateTime.UtcNow.AddSeconds(8);
        }

                        private string QueryPhoneModeViaUsb(string usbSerial)
                        {
                        if (string.IsNullOrEmpty(usbSerial)) return "";
                        try
                        {
                        ProcessResult r = ProcessRunner.Run(RuntimeManager.AdbExe,
                        "-s " + AdbService.Quote(usbSerial) + " shell am broadcast -a com.scrcpypad.connector.MODE_SYNC -n com.scrcpypad.connector/.ModeSyncReceiver",
                        3000, RuntimeManager.RuntimeDir);
                        string outText = ((r.Output ?? "") + "\n" + (r.Error ?? ""));
                        Match md = Regex.Match(outText, "data=\"([^\"]*)\"");
                        string data = md.Success ? md.Groups[1].Value : outText;
                        Match mm = Regex.Match(data, @"mode=([a-z_]+);preferUsb=([01])");
                        if (mm.Success)
                        {
                        return mm.Groups[1].Value + "|" + mm.Groups[2].Value;
                        }
                        }
                        catch { }
                        return "";
                        }

                        private void PushPhoneModeViaUsb(string usbSerial, bool preferUsb)
                        {
                            if (string.IsNullOrEmpty(usbSerial)) return;
                            try
                            {
                                ProcessRunner.Run(RuntimeManager.AdbExe,
                                    "-s " + AdbService.Quote(usbSerial) + " shell am broadcast -a com.scrcpypad.connector.MODE_SYNC -n com.scrcpypad.connector/.ModeSyncReceiver --es set_mode " + (preferUsb ? "usb" : "wifi"),
                                    3000, RuntimeManager.RuntimeDir);
                            }
                            catch { }
                        }

                        private async Task PushPreferUsbToPhoneRepeatedAsync(DeviceConfig dev)
                {
                    try
                    {
                        if (dev != null && !string.IsNullOrEmpty(dev.UsbSerial) && IsUsbDeviceOnline(dev))
                        {
                            string us = dev.UsbSerial;
                            bool pu = dev.PreferUsb;
                            await Task.Run(delegate { PushPhoneModeViaUsb(us, pu); });
                        }
                    }
                    catch { }
            for (int i = 0; i < 4; i++)
            {
                SendPreferUsbStateToPhone(dev);
                await Task.Delay(200);
            }
        }
        private void SendConnectorUdpForDevice(DeviceConfig dev, string innerMessage)
        {
            if (dev == null || string.IsNullOrEmpty(dev.Host)) return;
            string wire = _security != null ? _security.WrapForDevice(dev, innerMessage) : null;
            if (wire != null)
            {
                SendConnectorUdp(dev.Host, wire);
                return;
            }
            if (_config != null && _config.RequireConnectorAuth) return;
            SendConnectorUdp(dev.Host, innerMessage);
        }
        private static void SendConnectorUdp(string host, string message)
        {
            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(message)) return;
            UdpClient udp = null;
            try
            {
                udp = new UdpClient();
                byte[] data = Encoding.UTF8.GetBytes(message);
                udp.Send(data, data.Length, host, ConnectorQueryUdpPort);
            }
            catch { }
            finally
            {
                if (udp != null)
                {
                    try { udp.Close(); } catch { }
                }
            }
        }
                private EndpointProbe ProbeNetworkForStatus(DeviceConfig dev, int waitMs)
                {
                    if (dev == null) return new EndpointProbe { State = "offline" };
                    bool trusted = _security != null && _security.IsDeviceTrusted(dev);
                    if (trusted) return AdbService.ProbeEndpoint(dev.Host, dev.Port, waitMs);
                    // Never auto-connect unpaired network devices.
                    return AdbService.ProbeTcpOnly(dev.Host, dev.Port, Math.Min(600, waitMs));
                }

                private void DisconnectDeviceAdbConnections(DeviceConfig dev)
                {
                    if (dev == null) return;
                    HashSet<string> endpoints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    try
                    {
                        if (!string.IsNullOrEmpty(dev.Host) && dev.Port > 0)
                            endpoints.Add(dev.Host.Trim() + ":" + dev.Port);
                        string serial = GetEffectiveSerial(dev);
                        if (!string.IsNullOrEmpty(serial) && !UsbDeviceService.IsUsbSerial(serial) && serial.IndexOf(':') > 0)
                            endpoints.Add(serial.Trim());
                    }
                    catch { }
                    if (endpoints.Count == 0) return;
                    Task.Run(delegate
                    {
                        foreach (string ep in endpoints)
                        {
                            try
                            {
                                AdbService.Disconnect(ep);
                                AppLog.Write("adb disconnect " + ep + " (unpair/remove device)");
                            }
                            catch { }
                        }
                    });
                }

                private void PollConnectedAdbDevicesIfDue()
        {
            if (_closing || _autoWatchBusy || IsBusy) return;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastAdbImportUtc).TotalMilliseconds < 1500.0) return;
            _lastAdbImportUtc = now;
            int changed = ImportConnectedAdbDevices();
            TrackUsbUnplugAutoSwitch();
            if (changed > 0)
            {
                RebuildDeviceList();
                UpdateUiState();
            }
        }
        private async Task ScanLanAsync(bool manual)
        {
            if (_scanning || _statusRefreshing) return;
            _scanning = true;
            int imported = ImportConnectedAdbDevices();
            UpdateUiState();
            SetStatus("正在扫描局域网中的 ADB 端口…");
            int added = 0;
            try
            {
                int[] ports = GetScanPorts();
                List<EndpointProbe> results = await Task.Run(() =>
                {
                    List<string> addresses = DeviceDiscovery.GetScanAddresses();
                    if (addresses.Count == 0) return new List<EndpointProbe>();
                    List<HostPort> open = DeviceDiscovery.FindOpenHostPortsAsync(addresses, ports, 700).GetAwaiter().GetResult();
                    List<EndpointProbe> probes = new List<EndpointProbe>();
                    foreach (HostPort hostPort in open)
                    {
                                                EndpointProbe probe = AdbService.ProbeTcpOnly(hostPort.Host, hostPort.Port, 600);
                                                if (probe.TcpOpen) probes.Add(probe);
                    }
                    return probes;
                });
                if (_closing) return;
                bool dirty = false;
                foreach (EndpointProbe probe in results)
                {
                    DeviceConfig existing = FindDeviceByEndpoint(probe.Host, probe.Port);
                    DeviceUiState probeState = probe.State == "device" ? DeviceUiState.Online : DeviceUiState.Unauthorized;
                                        if (existing != null)
                                        {
                                            if (probe.State != "port_open") _states[existing.Id] = probeState;
                        if (probe.State == "device" && !string.IsNullOrEmpty(probe.Model) && existing.Model != probe.Model)
                        {
                            existing.Model = probe.Model;
                            dirty = true;
                        }
                    }
                    else
                    {
                        DeviceConfig scanProbe = new DeviceConfig();
                        scanProbe.Host = probe.Host;
                        scanProbe.Port = probe.Port;
                        if (_security == null || !_security.IsDeviceTrusted(scanProbe)) continue;
                        DeviceConfig dev = new DeviceConfig();
                        dev.Host = probe.Host;
                        dev.Port = probe.Port;
                        dev.Model = probe.State == "device" ? probe.Model : "";
                        if (dev.Model.Length == 0) dev.Name = "未授权设备";
                        _config.Devices.Add(dev);
                        _states[dev.Id] = probeState;
                        _selectedDeviceId = dev.Id;
                        _selectedAppPackage = null;
                        added++;
                        dirty = true;
                        AppLog.Write("Discovered device " + dev.GetAddress() + " state=" + probe.State + " model=" + probe.Model);
                    }
                }
                if (dirty) SaveConfigSafe("scan");
                _scanning = false;
                RebuildDeviceList();
                SetStatus(string.Format("检查完成：已更新列表内设备状态（新网络设备请通过「添加设备」配对后加入）。"));
                ShowCachedCatalogForSelected();
            }
            catch (Exception ex)
            {
                AppLog.Write("ScanLanAsync failed: " + ex.ToString());
                _scanning = false;
                UpdateUiState();
                SetStatus("扫描失败：" + ex.Message);
                if (manual) MessageBox.Show(this, "扫描局域网失败：" + ex.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private void RemoveDeviceClicked(object sender, EventArgs e)
        {
            if (IsBusy) return;
            DeviceConfig dev = GetSelectedDevice();
            if (dev == null) return;
            bool active = GetSessionCountForDevice(dev.Id) > 0;
            bool hasPairingKey = _security != null && _security.IsDeviceTrusted(dev);
            string removeNote = hasPairingKey
                ? "删除管理器里保存的这台设备，并同时解除它的配对授权（本机配对密钥一并删除）。"
                : "删除管理器里保存的这台设备的地址和设置。";
            string text = active
                ? string.Format("「{0}」还有投屏窗口在打开。\r\n\r\n移除会先关闭它的全部投屏窗口，并{1}\r\n不会影响设备本身，继续吗？", dev.GetDisplayName(), removeNote)
                : (hasPairingKey
                    ? string.Format("从列表移除「{0}」吗？\r\n\r\n这会{1}下次使用 App 遥控需重新通过「添加设备」配对。不会影响设备本身。", dev.GetDisplayName(), removeNote)
                    : string.Format("从管理器移除「{0}」吗？\r\n\r\n这会{1}不会影响设备本身。", dev.GetDisplayName(), removeNote));
                        if (MessageBox.Show(this, text, "移除设备", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                        List<string> revokeTokens = null;
                        if (hasPairingKey && _security != null)
                        {
                            revokeTokens = _security.BuildRevokeTokensAndRemoveForDevice(dev, 15);
                        }
                        string devHost = dev.Host;
                        RemoveDeviceLocalCleanup(dev, hasPairingKey ? "已移除设备并解除配对：" : "已移除设备：");
                        SendRevokeTokensAsync(devHost, revokeTokens);
                    }

                                        private void RemoveDeviceLocalCleanup(DeviceConfig dev, string statusPrefix)
                                        {
                                            if (dev == null) return;
                                            DisconnectDeviceAdbConnections(dev);
                                            StopAllSessionsForDevice(dev.Id);
                        string name = dev.GetDisplayName();
                        _config.Devices.Remove(dev);
                        _screenOffDueUtc.Remove(dev.Id);
                        _screenOffFiredIds.Remove(dev.Id);
                        _states.Remove(dev.Id);
                        _catalogs.Remove(dev.Id);
                        _catalogRefreshedIds.Remove(dev.Id);
                        _watchReconnectPending.Remove(dev.Id);
                        _catalogErrors.Remove(dev.Id);
                        Dictionary<string, Bitmap> removedIcons = null;
                        _appIconBitmaps.TryGetValue(dev.Id, out removedIcons);
                        _appIconBitmaps.Remove(dev.Id);
                        AppCatalogService.DeleteCache(dev.Id);
                        _selectedDeviceId = null;
                        _selectedAppPackage = null;
                        SaveConfigSafe("remove");
                        RebuildDeviceList();
                        ShowCachedCatalogForSelected();
                        UpdateUiState();
                        if (removedIcons != null)
                        {
                            var iconsToDispose = removedIcons;
                            BeginInvoke(new Action(delegate { DisposeAppIconMap(iconsToDispose); }));
                        }
                        SetStatus((string.IsNullOrEmpty(statusPrefix) ? "已移除设备：" : statusPrefix) + name);
                    }

                    private void HandlePhoneUnpairedOnUi(string kid, string matchedHost)
                    {
                        List<DeviceConfig> toRemove = new List<DeviceConfig>();
                        foreach (DeviceConfig d in _config.Devices)
                        {
                            if (d == null) continue;
                            bool match = (!string.IsNullOrEmpty(matchedHost) && ConnectorSecurity.SameHost(d.Host, matchedHost));
                            if (match) toRemove.Add(d);
                        }
                        if (_security != null) _security.RemoveTrusted(kid);
                        foreach (DeviceConfig d in toRemove)
                        {
                            AppLog.Write("Phone unpair synced removal from device list: " + d.GetAddress() + " kid=" + kid);
                            RemoveDeviceLocalCleanup(d, "手机端已断开并解除配对，已同步移除列表：");
                        }
                        if (toRemove.Count == 0 && _security != null)
                        {
                            // Key removed; ensure device list reflects updated trust state
                            UpdateUiState();
                        }
                    }
        private void SendRevokeTokensAsync(string host, List<string> tokens)
        {
            if (string.IsNullOrEmpty(host) || tokens == null || tokens.Count == 0) return;
            // Each token has a unique nonce (pre-signed before key deletion), so a packet missed by the phone
            // earlier can still be delivered later. Re-distribute over 60s in background off the UI thread.
            Task.Run(async delegate
            {
                int[] delaysMs = new int[] { 0, 300, 800, 1500, 2500, 4000, 6000, 9000, 13000, 18000, 25000, 34000, 44000, 53000, 60000 };
                try
                {
                    for (int i = 0; i < tokens.Count; i++)
                    {
                        if (i > 0 && i < delaysMs.Length)
                        {
                            int wait = delaysMs[i] - delaysMs[i - 1];
                            if (wait > 0) await Task.Delay(wait).ConfigureAwait(false);
                        }
                        SendConnectorUdp(host, tokens[i]);
                    }
                    AppLog.Write("Completed staggered PC revoke delivery to " + host + " count=" + tokens.Count);
                }
                catch (Exception ex)
                {
                    AppLog.Write("SendRevokeTokensAsync failed: " + ex.Message);
                }
            });
        }
        private int GetScreenOffDelaySeconds()
        {
            // Defaults to 180s in normal use; LINKMIRROR_SCREENOFF_DELAY_SEC only shortens in controlled tests.
            int overrideSec;
            string raw = Environment.GetEnvironmentVariable("LINKMIRROR_SCREENOFF_DELAY_SEC");
            if (!string.IsNullOrEmpty(raw) && int.TryParse(raw, out overrideSec) && overrideSec >= 2 && overrideSec < DelayedScreenOffPolicy.DefaultDelaySeconds)
                return overrideSec;
            return DelayedScreenOffPolicy.DefaultDelaySeconds;
        }
        private void CheckSessionEncodingHealth()
        {
            if (_closing || IsDisposed) return;
            try
            {
                int now = Environment.TickCount;
                foreach (ScrcpySession session in _sessions.Values.ToList())
                {
                    if (session == null || session.Process == null) continue;
                    int recent = session.CountRecentEncodingErrors(now, EncodingHealthPolicy.DefaultWindowMs);
                    if (!EncodingHealthPolicy.ShouldRecover(recent, now, session.StartedTick, session.Stopping, session.Recovering, session.RecoveryAttempts, session.LastRecoveryAttemptTick)) continue;
                    session.Recovering = true;
                    int attempt = session.RecoveryAttempts + 1;
                    session.LastRecoveryAttemptTick = now;
                    AppLog.Write("Encoding watchdog: session " + session.Key + " hit " + recent + " Capture/encoding errors within " + EncodingHealthPolicy.DefaultWindowMs + "ms; auto-recovering (attempt " + attempt + ", software encoder + max-size fallback).");
                    Task unused = RecoverSessionEncodingAsync(session, attempt);
                    GC.KeepAlive(unused);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("CheckSessionEncodingHealth failed: " + ex.Message);
            }
        }
        private async Task RecoverSessionEncodingAsync(ScrcpySession oldSession, int attempt)
        {
            string key = oldSession != null ? oldSession.Key : "";
            try
            {
                if (oldSession == null) return;
                DeviceConfig dev = FindDeviceById(oldSession.DeviceId);
                if (dev == null) { oldSession.Recovering = false; return; }
                AppInfo app = null;
                List<AppInfo> cat;
                if (_catalogs.TryGetValue(dev.Id, out cat) && cat != null)
                    app = cat.FirstOrDefault(a => string.Equals(a.Package, oldSession.AppPackage, StringComparison.OrdinalIgnoreCase));
                if (oldSession.Kind == "app" && app == null && !string.IsNullOrEmpty(oldSession.AppPackage))
                    app = new AppInfo { Package = oldSession.AppPackage, Label = oldSession.AppLabel, IconFile = oldSession.AppIconFile };
                int targetMaxSize = EncodingHealthPolicy.ComputeNextMaxSize(dev.Settings.MaxSize, attempt);
                bool useSoftware = true;
                string kind = oldSession.Kind;
                string serialOverride = oldSession.Serial;
                string label = kind == "screen" ? "整机投屏" : (string.IsNullOrEmpty(oldSession.AppLabel) ? "应用" : oldSession.AppLabel);
                // Prevent main-display task switching on the device during silent auto-recovery.
                oldSession.ReturnToPreviousMainOnClose = false;
                StopSession(key, false);
                await Task.Delay(900);
                if (_closing || IsDisposed || FindDeviceById(dev.Id) == null) return;
                if (kind == "app" && app != null) BeginAppLoading(key);
                ScrcpySession fresh = LaunchScrcpySession(dev, kind, kind == "app" ? app : null, key, serialOverride, useSoftware, targetMaxSize);
                fresh.RecoveryAttempts = attempt;
                fresh.UseSoftwareEncoder = useSoftware;
                _sessions[key] = fresh;
                _states[dev.Id] = DeviceUiState.Online;
                UpdateDeviceRow(dev.Id);
                UpdateUiState();
                SetStatus(label + "编码异常，正在自动恢复画面…");
                await Task.Delay(3500);
                if (_closing || IsDisposed) { EndAppLoading(key); return; }
                EndAppLoading(key);
                if (fresh.Process.HasExited || !_sessions.ContainsKey(key))
                {
                    AppLog.Write("Encoding watchdog recovery session exited early for " + key + ": " + fresh.GetLog());
                    SetStatus(label + "自动恢复失败，请手动重新打开。");
                }
                else
                {
                    AppLog.Write("Encoding watchdog recovery succeeded for " + key + " (max-size=" + targetMaxSize + ", softwareEncoder=" + useSoftware + ")");
                    SetStatus("已自动恢复画面：" + label);
                }
            }
            catch (Exception ex)
            {
                if (oldSession != null) oldSession.Recovering = false;
                EndAppLoading(key);
                AppLog.Write("RecoverSessionEncodingAsync failed: " + ex.ToString());
                SetStatus("自动恢复画面失败：" + ex.Message);
            }
        }
        private void CheckDelayedScreenOff()
        {
            try
            {
                DateTime now = DateTime.UtcNow;
                List<string> deviceIdsToRemove = new List<string>();
                foreach (DeviceConfig d in _config.Devices)
                {
                    if (d == null) { deviceIdsToRemove.Add(null); continue; }
                    bool enabled = d.Settings != null && d.Settings.TurnScreenOff;
                    bool hasSession = GetSessionCountForDevice(d.Id) > 0;
                    DateTime dueVal;
                    bool hasDue = _screenOffDueUtc.TryGetValue(d.Id, out dueVal);
                    DateTime? due = hasDue ? (DateTime?)dueVal : null;
                    bool fired = _screenOffFiredIds.Contains(d.Id);
                    if (DelayedScreenOffPolicy.ShouldReset(enabled, hasSession))
                    {
                        if (hasDue) _screenOffDueUtc.Remove(d.Id);
                        if (fired) _screenOffFiredIds.Remove(d.Id);
                        continue;
                    }
                    if (!hasDue)
                    {
                        // Once fired for this connection epoch, stay silent until all sessions close or switch toggles off.
                        if (!DelayedScreenOffPolicy.ShouldArm(enabled, hasSession, hasDue, fired)) continue;
                        int delaySec = GetScreenOffDelaySeconds();
                        _screenOffDueUtc[d.Id] = DelayedScreenOffPolicy.ComputeDueUtc(now, delaySec);
                        AppLog.Write("Delayed screen-off armed for " + d.GetDisplayName() + " after " + delaySec + "s of mirror session.");
                        continue;
                    }
                    if (DelayedScreenOffPolicy.ShouldTrigger(enabled, hasSession, due, fired, now))
                    {
                        _screenOffFiredIds.Add(d.Id);
                        _screenOffDueUtc.Remove(d.Id);
                        string serial = GetEffectiveSerial(d);
                        if (!string.IsNullOrEmpty(serial)) StartDelayedScreenOffCommand(serial, d.GetDisplayName());
                    }
                }
                foreach (KeyValuePair<string, DateTime> kv in _screenOffDueUtc)
                    if (FindDeviceById(kv.Key) == null) deviceIdsToRemove.Add(kv.Key);
                foreach (string id in deviceIdsToRemove)
                {
                    if (id != null) { _screenOffDueUtc.Remove(id); _screenOffFiredIds.Remove(id); }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("CheckDelayedScreenOff failed: " + ex.Message);
            }
        }
        private void StartDelayedScreenOffCommand(string serial, string label)
        {
            AppLog.Write("Delayed screen-off trigger fired for " + label + " serial=" + serial);
            Task.Run(delegate
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = RuntimeManager.AdbExe;
                    // KEYCODE_SLEEP (223) sleeps display idempotently and never wakes an already-off screen.
                    psi.Arguments = "-s " + serial + " shell input keyevent 223";
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    using (Process p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            p.WaitForExit(5000);
                            AppLog.Write("Delayed screen-off keyevent exit=" + (p.HasExited ? p.ExitCode.ToString() : "timeout") + " for " + serial);
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write("Delayed screen-off keyevent failed for " + serial + ": " + ex.Message);
                }
            });
        }
        private void StopAllSessionsForDevice(string deviceId)
        {
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, ScrcpySession> pair in _sessions)
            {
                if (pair.Value.DeviceId == deviceId) keys.Add(pair.Key);
            }
            foreach (string key in keys) StopSession(key, false);
        }
        private void ViewLog(object sender, EventArgs e)
        {
            try
            {
                if (_logViewer != null && !_logViewer.IsDisposed)
                {
                    _logViewer.ExportDiagnosticsHandler = delegate { ExportDiagnosticsInteractive(); };
                    _logViewer.RefreshLog();
                    if (_logViewer.WindowState == FormWindowState.Minimized) _logViewer.WindowState = FormWindowState.Normal;
                    _logViewer.Show();
                    _logViewer.BringToFront();
                    _logViewer.Activate();
                    return;
                }
                _logViewer = new LogViewerForm(_config != null && _config.NightMode, AppLog.LogFile);
                _logViewer.ExportDiagnosticsHandler = delegate { ExportDiagnosticsInteractive(); };
                _logViewer.FormClosed += delegate { _logViewer = null; };
                _logViewer.Show(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开日志失败：" + ex.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private async void KickCatalogForSelected()
        {
            try
            {
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null) return;
                await EnsureCatalogForDeviceAsync(dev, false);
            }
            catch (Exception ex)
            {
                AppLog.Write("KickCatalogForSelected failed: " + ex.ToString());
            }
        }
        private async void RefreshCatalogOnDeviceSwitch()
        {
            try
            {
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null || _closing) return;
                await EnsureCatalogForDeviceAsync(dev, true, false);
            }
            catch (Exception ex)
            {
                AppLog.Write("RefreshCatalogOnDeviceSwitch failed: " + ex.ToString());
            }
        }
        private async Task RefreshCatalogFromButtonAsync()
        {
            try
            {
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null || IsBusy) return;
                AppLog.Write("App catalog manual refresh requested for " + dev.GetAddress());
                await EnsureCatalogForDeviceAsync(dev, true);
            }
            catch (Exception ex)
            {
                AppLog.Write("RefreshCatalogFromButtonAsync failed: " + ex.ToString());
                SetStatus("读取应用列表失败：" + ex.Message);
            }
        }
        private void LoadLocalCatalogCache(DeviceConfig dev)
        {
            if (dev == null) return;
            List<AppInfo> cached;
            if (_catalogs.TryGetValue(dev.Id, out cached)) return;
            cached = AppCatalogService.LoadCache(dev.Id);
            if (cached != null && cached.Count > 0)
            {
                _catalogs[dev.Id] = cached;
                if (!_appIconBitmaps.ContainsKey(dev.Id)) _appIconBitmaps[dev.Id] = BuildAppIconMap(cached);
            }
        }
        private void ShowCachedCatalogForSelected()
        {
            if (_closing) return;
            DeviceConfig dev = GetSelectedDevice();
            if (dev != null)
            {
                LoadLocalCatalogCache(dev);
                UpdateUiState();
            }
            RenderAppList();
        }
        private async Task EnsureCatalogForDeviceAsync(DeviceConfig dev, bool force, bool interactive = true)
        {
            if (dev == null || _closing) return;
            LoadLocalCatalogCache(dev);
            if (_catalogRefreshingIds.Contains(dev.Id))
            {
                // Already fetching: the loading veil is already covering the grid.
                return;
            }
            if (!force && _catalogRefreshedIds.Contains(dev.Id))
            {
                if (dev.Id == _selectedDeviceId) RenderAppList();
                return;
            }
            if (!IsDeviceOnline(dev))
            {
                if (force)
                {
                    await RefreshStatusesAsync(false);
                    if (_closing) return;
                    if (!IsDeviceOnline(dev))
                    {
                        if (interactive)
                        {
                            MessageBox.Show(this, string.Format("设备当前「{0}」，无法读取应用列表。\r\n\r\n请确认电脑已连接该设备并已授权。", GetDeviceStateText(dev.Id)), "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else if (dev.Id == _selectedDeviceId)
                        {
                            SetStatus("设备当前不在线，无法刷新应用列表。");
                            RenderAppList();
                        }
                        return;
                    }
                }
                else
                {
                    if (dev.Id == _selectedDeviceId) RenderAppList();
                    return;
                }
            }
            StopListCrossFade();
            _catalogRefreshingIds.Add(dev.Id);
            UpdateOverlayTimerSpeed();
            _catalogErrors.Remove(dev.Id);
            if (dev.Id == _selectedDeviceId)
            {
                UpdateUiState();
                _appCountLabel.Text = "读取中…";
                SetStatus("正在读取设备上的全部应用与图标…");
                UpdateAppLoadingOverlay();
                if (_appLoadingOverlay != null && !_appLoadingOverlay.IsDisposed && _appLoadingOverlay.Visible)
                    _appLoadingOverlay.Update();
            }
            Dictionary<string, Bitmap> oldIcons = null;
            Dictionary<string, Bitmap> newIconsBuilt = null;
            string statusMessageAfter = null;
            Exception refreshError = null;
            try
            {
                string serial = GetEffectiveSerial(dev);
                string deviceId = dev.Id;
                Tuple<List<AppInfo>, Dictionary<string, Bitmap>> fetchedBundle = await Task.Run(delegate
                {
                    List<AppInfo> list = AppCatalogService.FetchAndCache(serial, deviceId);
                    Dictionary<string, Bitmap> icons = list != null
                        ? BuildAppIconMap(list)
                        : new Dictionary<string, Bitmap>();
                    return Tuple.Create(list, icons);
                });
                newIconsBuilt = fetchedBundle.Item2;
                if (_closing || FindDeviceById(deviceId) == null)
                {
                    DisposeAppIconMap(newIconsBuilt);
                    newIconsBuilt = null;
                    return;
                }
                List<AppInfo> fetched = fetchedBundle.Item1;
                _catalogs[deviceId] = fetched;
                PrefetchLandscapeDisplayGeometry(serial);
                WarmLauncherComponentCacheAsync(dev, fetched);
                _catalogRefreshedIds.Add(deviceId);
                _appIconBitmaps.TryGetValue(deviceId, out oldIcons);
                _appIconBitmaps[deviceId] = newIconsBuilt;
                statusMessageAfter = string.Format("应用列表已更新：{0} 个应用。", fetched.Count);
            }
            catch (Exception ex)
            {
                refreshError = ex;
                AppLog.Write("AppCatalog refresh failed: " + ex.Message + (_config != null && _config.DetailedLogging ? "\n" + ex.ToString() : ""));
                _catalogErrors[dev.Id] = ex.Message;
                if (newIconsBuilt != null)
                {
                    DisposeAppIconMap(newIconsBuilt);
                    newIconsBuilt = null;
                }
            }
            finally
            {
                _catalogRefreshingIds.Remove(dev.Id);
                UpdateOverlayTimerSpeed();
                if (!_closing)
                {
                    bool selectedNow = (dev.Id == _selectedDeviceId);
                    if (selectedNow)
                    {
                        // Rebuild/update grid in place under the still-visible veil first.
                        _catalogRefreshingIds.Add(dev.Id);
                        RenderAppList();
                        _catalogRefreshingIds.Remove(dev.Id);
                    }
                    if (selectedNow && refreshError == null && statusMessageAfter != null)
                    {
                        // Smooth cross-fade from spinner veil to the ready grid.
                        BeginListCrossFade(statusMessageAfter);
                    }
                    else
                    {
                        UpdateUiState();
                    }
                    if (selectedNow && statusMessageAfter == null)
                    {
                        if (refreshError != null)
                        {
                            SetStatus("读取应用列表失败：" + refreshError.Message);
                            if (force && interactive) MessageBox.Show(this, "读取应用列表失败：\r\n\r\n" + refreshError.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            }
            if (oldIcons != null)
            {
                DisposeAppIconMap(oldIcons);
            }
        }
        private async Task<bool> EnsureDeviceOnlineAsync(DeviceConfig dev)
        {
            if (IsDeviceOnline(dev)) return true;
            // Paired Wi-Fi phones may keep 5555 closed until asked; knock before declaring device offline.
            if (dev != null && !string.IsNullOrEmpty(dev.Host) && _security != null && _security.IsDeviceTrusted(dev))
            {
                await EnsureWirelessAdbOpenAsync(dev, null);
                if (_closing) return false;
                if (IsDeviceOnline(dev)) return true;
            }
            await RefreshStatusesAsync(false);
            if (_closing) return false;
            if (IsDeviceOnline(dev)) return true;
            MessageBox.Show(this, string.Format("设备当前「{0}」，无法打开投屏窗口。\r\n\r\n请确认设备已开机、与电脑在同一局域网，并在『刷新』后重试。", GetDeviceStateText(dev.Id)), "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        private async Task EnsureWirelessAdbOpenAsync(DeviceConfig dev, string serialOverride)
        {
            if (dev == null || _security == null || _closing) return;
            string serial = !string.IsNullOrEmpty(serialOverride) ? serialOverride : GetEffectiveSerial(dev);
            if (string.IsNullOrEmpty(serial)) return;
            if (UsbDeviceService.IsUsbSerial(serial)) return;
            if (serial.IndexOf(':') < 0 && !serial.Contains(".")) return;
            string host = (dev.Host ?? "").Trim();
            int colon = serial.LastIndexOf(':');
            if (colon > 0)
            {
                string sh = serial.Substring(0, colon).Trim();
                if (sh.Length > 0) host = sh;
            }
            if (string.IsNullOrEmpty(host)) return;
            if (!_security.IsDeviceTrusted(dev)) return;
            try
            {
                ConnectorState st = await Task.Run(delegate { return QueryConnectorState(dev, host, 350); });
                if (st != null && st.gotReply && st.port >= 1024) return;
                SetStatus("手机无线 ADB 未开启，正在通过加密配对密钥自动敲门开启并配置防火墙白名单…");
                int openPort = await _security.SendOpenAdbRequestAsync(dev, 5000);
                if (_closing || IsDisposed) return;
                if (openPort > 0)
                {
                    string hp = host + ":" + openPort;
                    AppLog.Write("Signed OPEN_ADB accepted by phone; connecting ADB to " + hp);
                    try
                    {
                        ToolResult cr = await Task.Run(delegate { return DeviceToolsService.ConnectTcp(hp); });
                        if (cr != null && !cr.Ok) AppLog.Write("Auto adb connect after OPEN_ADB failed: " + cr.Message);
                    }
                    catch (Exception ex) { AppLog.Write("Auto ConnectTcp error: " + ex.Message); }
                    SetStatus("已自动唤醒手机无线调试并配置防火墙白名单，正在打开投屏…");
                }
                else
                {
                    AppLog.Write("Auto OPEN_ADB timed out for " + host + " (phone App may not be running).");
                    SetStatus("手机未响应自动开门（若手机 App 未在后台运行，请手动在手机上点「开启连接」），正在尝试原连接…");
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("EnsureWirelessAdbOpenAsync error: " + ex.Message);
            }
        }

                private static void NormalizeDuplicateProxyEnvKeys()
                {
                    // .NET Framework 4.8 ProcessStartInfo.EnvironmentVariables throws ArgumentException
                    // when the parent shell environment has both NO_PROXY and no_proxy (or HTTP_PROXY/http_proxy).
                    // Normalize only this process's in-memory environment block (never touches system/user settings).
                    string[] bases = new string[] { "http_proxy", "https_proxy", "no_proxy", "all_proxy" };
                    foreach (string b in bases)
                    {
                        try
                        {
                            string upper = b.ToUpperInvariant();
                            string valUpper = Environment.GetEnvironmentVariable(upper);
                            string valLower = Environment.GetEnvironmentVariable(b);
                            string keep = !string.IsNullOrEmpty(valUpper) ? valUpper : valLower;
                            if (string.IsNullOrEmpty(valUpper) || string.IsNullOrEmpty(valLower))
                            {
                                if (valUpper != null) Environment.SetEnvironmentVariable(b, null);
                                else Environment.SetEnvironmentVariable(upper, null);
                            }
                            else
                            {
                                Environment.SetEnvironmentVariable(upper, null);
                                Environment.SetEnvironmentVariable(b, null);
                            }
                            if (!string.IsNullOrEmpty(keep)) Environment.SetEnvironmentVariable(upper, keep);
                        }
                        catch { }
                    }
                }

                private ScrcpySession LaunchScrcpySession(DeviceConfig dev, string kind, AppInfo app, string key, string serialOverride = null, bool forceSoftwareEncoder = false, int maxSizeOverride = 0)
        {
            bool preferLandscape = kind == "app" && app != null && dev.IsAppLandscapePreferred(app.Package);
            string serial = !string.IsNullOrEmpty(serialOverride) ? serialOverride : GetEffectiveSerial(dev);
            string landscapeNewDisplay = preferLandscape ? GetLandscapeNewDisplayArgCached(serial) : null;
            bool directLandscapeDisplay = !string.IsNullOrEmpty(landscapeNewDisplay);
            List<string> args = new List<string>();
            args.Add("--serial=" + serial);
            // Spawn the scrcpy window off-screen so its initial unrendered black frame is never
            // visible; it is moved to the screen once the first video texture is ready.
            args.Add("--window-x=-30000");
            args.Add("--window-y=-30000");
            // All windows (whole-device and every app) share the same audio setting.
            args.AddRange(dev.Settings.GetOptionArgs(dev.Settings.AudioMode));
            if (kind == "app")
            {
                // App windows isolate audio to the projected package via the patched
                // scrcpy-server (RULE_MATCH_UID). Computer-only captures just this app;
                // --audio-dup (both) also keeps it audible on the tablet.
                if (dev.Settings.AudioMode == "computer") args.Add("--audio-source=playback");
                args.Add("--window-title=" + app.GetDisplayLabel());
                // Create the virtual display with swapped (landscape) dimensions from
                // the start when this app was last viewed in landscape. This avoids
                // any portrait first frame or ROTATE_DEVICE transition.
                if (directLandscapeDisplay) args.Add("--new-display=" + landscapeNewDisplay);
                else args.Add("--new-display");
                // Do NOT pass --start-app: scrcpy-server's Controller.startApp() only waits 1s
                // for the virtual display id and aborts with "No known display id to start app"
                // on slower cold starts. We launch the app ourselves via `am start --display`
                // once this session's virtual display id is known (see MaybeLaunchAppOnVirtualDisplay).
                args.Add("--display-ime-policy=local");
                // ColorOS launcher stretches its main-screen dock while a decorated virtual
                // display is active; system decorations are unnecessary for app mirroring.
                args.Add("--no-vd-system-decorations");
                // Optional per-device behavior: by default keep the app task alive when
                // the mirror closes (Android moves it to the main display, preserving the
                // page). If the user checks "destroy app on close", omit this flag so
                // scrcpy destroys the virtual-display content as before.
                if (!dev.Settings.DestroyAppOnClose) args.Add("--no-vd-destroy-content");
                // Internal marker consumed by the bundled patched scrcpy-server; it keeps
                // the real virtual display name at the default "scrcpy".
                args.Add("--vd-name=ScrcpyPadAudio=" + app.Package);
            }
            if (forceSoftwareEncoder || maxSizeOverride > 0)
            {
                args = EncodingHealthPolicy.ApplyRecoveryArgs(args, maxSizeOverride, forceSoftwareEncoder);
            }
            string argString = ScrcpyService.JoinArguments(args);
            AppLog.Write("Launch scrcpy: " + argString);
            if (preferLandscape)
            {
                AppLog.Write("App landscape preference: "
                    + (directLandscapeDisplay ? "creating landscape virtual display " + landscapeNewDisplay : "fallback to early auto-rotate")
                    + " for " + key);
            }
            HashSet<string> virtualDisplaysBefore = new HashSet<string>(StringComparer.Ordinal);
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = RuntimeManager.ScrcpyExe;
            info.Arguments = argString;
                        info.WorkingDirectory = RuntimeManager.RuntimeDir;
                        NormalizeDuplicateProxyEnvKeys();
                        info.EnvironmentVariables["SCRCPY_ICON_DIR"] = Path.Combine(RuntimeManager.RuntimeDir, "icons");
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            ScrcpySession session = new ScrcpySession();
            session.Key = key;
            session.DeviceId = dev.Id;
            session.Kind = kind;
            session.Serial = serial;
            session.Arguments = argString;
            session.AppPackage = app != null ? app.Package : "";
            session.AppLabel = app != null ? app.GetDisplayLabel() : "";
            session.AppIconFile = app != null ? app.IconFile : "";
            session.LandscapePreferred = preferLandscape;
            session.AutoLandscape = preferLandscape && !directLandscapeDisplay;
            session.AwaitFirstFrameBeforeShow = true;
            session.AwaitFirstFrameStartTick = Environment.TickCount;
            session.InitialVirtualDisplays = virtualDisplaysBefore;
            session.ReturnToPreviousMainOnClose = kind == "app" && !dev.Settings.DestroyAppOnClose && dev.Settings.RestorePreviousMainOnClose;
            session.Process = new Process();
            session.Process.StartInfo = info;
            session.Process.EnableRaisingEvents = true;
            session.Process.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) HandleScrcpyOutputLine(session, e.Data); };
            session.Process.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) HandleScrcpyOutputLine(session, e.Data); };
            session.Process.Exited += delegate(object s, EventArgs e) { OnScrcpyProcessExited(session); };
            if (session.ReturnToPreviousMainOnClose)
            {
                string previousSerial = session.Serial;
                Task.Run(delegate
                {
                    int previousTask;
                    string previousComponent;
                    if (TryQueryMainDisplayTopComponent(previousSerial, out previousTask, out previousComponent))
                    {
                        session.PreviousMainTaskId = previousTask;
                        session.PreviousMainComponent = previousComponent;
                    }
                });
            }
            session.Process.Start();
            session.StartedTick = Environment.TickCount;
            session.Process.BeginOutputReadLine();
            session.Process.BeginErrorReadLine();
            if (kind == "app")
            {
                string serialForDisplay = session.Serial;
                Task.Run(delegate
                {
                    // Query SurfaceFlinger baseline off the UI thread so scrcpy.exe launches immediately.
                    HashSet<string> baseline = QueryScrcpyVirtualDisplayIds(serialForDisplay);
                    session.InitialVirtualDisplays = baseline;
                    ResolveAppScreenshotDisplay(session, serialForDisplay, baseline);
                });
            }
            if (session.AutoLandscape)
            {
                Task.Run(delegate { AutoRotateAppWindowEarly(session); });
            }
            return session;
        }
        private static string QueryLandscapeNewDisplayArg(string serial)
        {
            try
            {
                string quoted = AdbService.Quote(serial);
                ProcessResult size = ProcessRunner.Run(RuntimeManager.AdbExe, "-s " + quoted + " shell wm size", 3500, RuntimeManager.RuntimeDir);
                ProcessResult density = ProcessRunner.Run(RuntimeManager.AdbExe, "-s " + quoted + " shell wm density", 3500, RuntimeManager.RuntimeDir);
                if (size.ExitCode != 0 || density.ExitCode != 0)
                {
                    AppLog.Write("Landscape display geometry query failed: sizeExit=" + size.ExitCode + " densityExit=" + density.ExitCode);
                    return null;
                }
                int width = 0;
                int height = 0;
                int dpi = 0;
                foreach (Match match in Regex.Matches(size.Output ?? "", @"(\d+)\s*x\s*(\d+)"))
                {
                    int parsedWidth;
                    int parsedHeight;
                    if (int.TryParse(match.Groups[1].Value, out parsedWidth) && int.TryParse(match.Groups[2].Value, out parsedHeight))
                    {
                        // wm size prints physical size first and an override size last.
                        width = parsedWidth;
                        height = parsedHeight;
                    }
                }
                foreach (string rawLine in (density.Output ?? "").Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (rawLine.IndexOf("density", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    Match number = Regex.Match(rawLine, @"(\d+)\s*$");
                    int parsedDpi;
                    if (number.Success && int.TryParse(number.Groups[1].Value, out parsedDpi)) dpi = parsedDpi;
                }
                if (width < 100 || height < 100 || dpi < 100)
                {
                    AppLog.Write("Landscape display geometry query returned unusable values for " + serial);
                    return null;
                }
                if (width < height)
                {
                    int swap = width;
                    width = height;
                    height = swap;
                }
                string geometry = width + "x" + height + "/" + dpi;
                AppLog.Write("Landscape virtual display geometry for " + serial + ": " + geometry);
                return geometry;
            }
            catch (Exception ex)
            {
                AppLog.Write("QueryLandscapeNewDisplayArg failed: " + ex.Message);
                return null;
            }
        }
        private string GetLandscapeNewDisplayArgCached(string serial)
        {
            lock (_landscapeDisplayArgs)
            {
                string cached;
                if (_landscapeDisplayArgs.TryGetValue(serial, out cached)) return cached;
            }
            string geometry = QueryLandscapeNewDisplayArg(serial);
            if (!string.IsNullOrEmpty(geometry))
            {
                lock (_landscapeDisplayArgs) { _landscapeDisplayArgs[serial] = geometry; }
            }
            return geometry;
        }
        private void PrefetchLandscapeDisplayGeometry(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return;
            string address = serial;
            Task.Run(delegate
            {
                string geometry = QueryLandscapeNewDisplayArg(address);
                if (string.IsNullOrEmpty(geometry)) return;
                lock (_landscapeDisplayArgs) { _landscapeDisplayArgs[address] = geometry; }
            });
        }
        private static void AutoRotateAppWindowEarly(ScrcpySession session)
        {
            try
            {
                // A remembered-landscape app should receive ROTATE_DEVICE before its
                // first video frame. Do not wait for the UI overlay timer or for the
                // SurfaceFlinger screenshot-token query here: both add enough delay
                // for the app to emit a portrait texture first.
                for (int attempt = 0; attempt < 400; attempt++)
                {
                    if (session.Stopping) return;
                    try
                    {
                        if (session.Process == null || session.Process.HasExited) return;
                        session.Process.Refresh();
                        IntPtr hwnd = session.Process.MainWindowHandle;
                        if (hwnd != IntPtr.Zero && WindowNative.IsWindow(hwnd))
                        {
                            bool sent = WindowNative.SendScrcpyAltShortcut(hwnd, 0x52, 0x13, false);
                            if (sent)
                            {
                                session.AutoLandscapeDispatched = true;
                                AppLog.Write("App landscape preference: early auto-rotate sent for " + session.Key);
                                if (session.InitialVirtualDisplays != null)
                                {
                                    RefreshAppScreenshotDisplayAfterRotate(session, session.Serial, session.InitialVirtualDisplays);
                                }
                                return;
                            }
                        }
                    }
                    catch { return; }
                    System.Threading.Thread.Sleep(15);
                }
                AppLog.Write("App landscape preference: early auto-rotate window not found for " + session.Key);
            }
            catch (Exception ex)
            {
                AppLog.Write("AutoRotateAppWindowEarly failed: " + ex.Message);
            }
        }
        private void HandleScrcpyOutputLine(ScrcpySession session, string line)
        {
            session.AppendLog(line);
            if (_detailedLogging && !string.IsNullOrEmpty(line))
            {
                string shown = line.Length > 400 ? line.Substring(0, 400) + "…" : line;
                DetailLog("scrcpy[" + session.Key + "] " + shown.Replace("\r", " "));
            }
            if (session.Kind == "app" && session.ParsedNewDisplayId <= 0 && !string.IsNullOrEmpty(line))
            {
                Match vdMatch = ScrcpyNewDisplayRegex.Match(line);
                if (vdMatch.Success)
                {
                    int vdId;
                    if (int.TryParse(vdMatch.Groups[1].Value, out vdId) && vdId > 0) session.ParsedNewDisplayId = vdId;
                }
            }
            Match match = ScrcpyTextureRegex.Match(line);
            if (!match.Success) return;
            int width;
            int height;
            if (!int.TryParse(match.Groups[1].Value, out width) || !int.TryParse(match.Groups[2].Value, out height)) return;
            if (width <= 0 || height <= 0) return;
            session.VideoWidth = width;
            session.VideoHeight = height;
            session.HasVideoTexture = true;
        }
        private static HashSet<string> QueryScrcpyVirtualDisplayIds(string serial)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                string args = "-s " + AdbService.Quote(serial) + " shell dumpsys SurfaceFlinger --display-id";
                ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe, args, 4000, RuntimeManager.RuntimeDir);
                if (result.ExitCode != 0)
                {
                    AppLog.Write("Query SurfaceFlinger displays failed: exit=" + result.ExitCode + " " + AdbResultText(result));
                    return ids;
                }
                foreach (string raw in (result.Output ?? "").Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim();
                    if (!line.StartsWith("Display ", StringComparison.Ordinal)) continue;
                    if (line.IndexOf("displayName=\"scrcpy\"", StringComparison.Ordinal) < 0) continue;
                    int space = line.IndexOf(' ', 8);
                    if (space <= 8) continue;
                    string id = line.Substring(8, space - 8);
                    if (id.Length > 0) ids.Add(id);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Query SurfaceFlinger displays failed: " + ex.Message);
            }
            return ids;
        }
        private static void ResolveAppScreenshotDisplay(ScrcpySession session, string serial, HashSet<string> before)
        {
            try
            {
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    if (session.Stopping) return;
                    try
                    {
                        if (session.Process != null && session.Process.HasExited) return;
                    }
                    catch { return; }
                    HashSet<string> now = QueryScrcpyVirtualDisplayIds(serial);
                    foreach (string id in now)
                    {
                        if (before.Contains(id)) continue;
                        session.ScreenshotDisplayId = id;
                        AppLog.Write("Screenshot virtual display for " + session.Key + ": " + id);
                        string logicalId = QueryLogicalDisplayId(serial, id);
                        if (logicalId.Length > 0)
                        {
                            session.LogicalDisplayId = logicalId;
                            AppLog.Write("Logical display for " + session.Key + ": " + logicalId);
                        }
                        else
                        {
                            AppLog.Write("Logical display resolution failed for " + session.Key);
                        }
                        return;
                    }
                    System.Threading.Thread.Sleep(100);
                }
                AppLog.Write("Screenshot virtual display resolution timed out for " + session.Key);
            }
            catch (Exception ex)
            {
                AppLog.Write("ResolveAppScreenshotDisplay failed: " + ex.Message);
            }
        }
        private static void RefreshAppScreenshotDisplayAfterRotate(ScrcpySession session, string serial, HashSet<string> before)
        {
            try
            {
                System.Threading.Thread.Sleep(150);
                for (int attempt = 0; attempt < 35; attempt++)
                {
                    if (session.Stopping) return;
                    try
                    {
                        if (session.Process != null && session.Process.HasExited) return;
                    }
                    catch { return; }
                    HashSet<string> now = QueryScrcpyVirtualDisplayIds(serial);
                    foreach (string id in now)
                    {
                        if (before.Contains(id)) continue;
                        string logicalId = QueryLogicalDisplayId(serial, id);
                        if (logicalId.Length == 0) continue;
                        string previousToken = session.ScreenshotDisplayId;
                        session.ScreenshotDisplayId = id;
                        session.LogicalDisplayId = logicalId;
                        AppLog.Write("Screenshot virtual display refreshed for " + session.Key + ": "
                            + previousToken + " -> " + id + " (logical=" + logicalId + ")");
                        return;
                    }
                    System.Threading.Thread.Sleep(200);
                }
                AppLog.Write("Screenshot virtual display refresh timed out for " + session.Key);
            }
            catch (Exception ex)
            {
                AppLog.Write("RefreshAppScreenshotDisplayAfterRotate failed: " + ex.Message);
            }
        }
        private static string QueryLogicalDisplayId(string serial, string sfDisplayId)
        {
            try
            {
                string args = "-s " + AdbService.Quote(serial) + " shell dumpsys SurfaceFlinger";
                ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe, args, 6000, RuntimeManager.RuntimeDir);
                if (result.ExitCode != 0) return "";
                string[] lines = (result.Output ?? "").Replace("\r", "").Split('\n');
                string marker = "Display " + sfDisplayId + " (virtual, ";
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!lines[i].TrimStart().StartsWith(marker, StringComparison.Ordinal)) continue;
                    for (int j = i + 1; j < lines.Length && j < i + 20; j++)
                    {
                        string line = lines[j];
                        if (line.StartsWith("Display ", StringComparison.Ordinal)) break;
                        int index = line.IndexOf("layerStack=", StringComparison.Ordinal);
                        if (index < 0) continue;
                        string rest = line.Substring(index + "layerStack=".Length);
                        int end = rest.IndexOfAny(new char[] { ' ', '}', ',', '\t' });
                        string value = end > 0 ? rest.Substring(0, end) : rest.Trim();
                        if (value.Length > 0) return value;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("QueryLogicalDisplayId failed: " + ex.Message);
            }
            return "";
        }
        private static string AdbResultText(ProcessResult result)
        {
            string text = ((result.Error ?? "") + " " + (result.Output ?? "")).Trim();
            if (text.Length > 300) text = text.Substring(0, 300);
            return text;
        }
        private async Task<bool> StartSessionAndVerifyAsync(DeviceConfig dev, string kind, AppInfo app, string key, bool interactive = true, string serialOverride = null)
        {
        string displayName = kind == "screen" ? "整机投屏" : app.GetDisplayLabel();
        try
        {
                if (string.IsNullOrEmpty(serialOverride) && !_sessions.ContainsKey(key))
                {
                try
                {
                string hostProbe = !string.IsNullOrEmpty(dev.Host) ? dev.Host.Trim() : "";
                if (hostProbe.Length > 0 && _security != null && _security.IsDeviceTrusted(dev))
                {
                ConnectorState st = await Task.Run(delegate { return QueryConnectorState(dev, hostProbe, 450); });
                if (st != null && st.gotReply)
                {
                string cm = st.cmode ?? "";
                bool phoneIsUsb = cm == "usb" || (cm.Length == 0 && st.hasPreferUsb && st.preferUsb);
                if (phoneIsUsb)
                {
                string usbSer = FindUsbSerialForDevice(dev);
                if (string.IsNullOrEmpty(usbSer))
                {
                string msgUsb = "手机 App 当前选择的连接方式是「USB 数据线模式」，初次连接需使用 USB 数据线。\r\n\r\n请连接数据线，或在手机 App 上切换为 Wi-Fi 模式后再投屏。";
                if (interactive) MessageBox.Show(this, msgUsb, "按手机连接方式连接", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetStatus("手机当前为 USB 数据线模式，未连接数据线");
                return false;
                }
                serialOverride = usbSer;
                AppLog.Write("Initial session follows phone USB mode: serial=" + usbSer);
                }
                else
                {
                int wp = st.port >= 1024 ? st.port : (dev.Port >= 1024 ? dev.Port : 5555);
                serialOverride = hostProbe + ":" + wp;
                AppLog.Write("Initial session follows phone Wi-Fi mode (" + cm + "): serial=" + serialOverride);
                }
                }
                }
                }
                catch (Exception exInit) { AppLog.Write("Phone mode initial check error: " + exInit.Message); }
                }
                        if (string.IsNullOrEmpty(serialOverride) && !IsPairTrusted(dev) && string.IsNullOrEmpty(GetEffectiveSerial(dev)))
                        {
                        if (interactive) MessageBox.Show(this, "该设备尚未完成配对授权，且未连接 USB 数据线。\r\n\r\nWi-Fi 无线投屏需要先完成配对。请插数据线使用 USB 直连，或先点左下角「添加设备」完成配对。", "需要先配对", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        SetStatus("设备未配对，需配对后才能通过 Wi-Fi 连接");
                        return false;
                        }
                                                await EnsureWirelessAdbOpenAsync(dev, serialOverride);
                                                if (kind == "app" || kind == "screen")
                                                {
                                                    if (!_appLaunchLoading.ContainsKey(key)) BeginAppLoading(key);
                                                }
                ScrcpySession session = LaunchScrcpySession(dev, kind, app, key, serialOverride);
                _sessions[key] = session;
                if (kind == "screen") _autoOpenDone.Add(dev.Id);
                _states[dev.Id] = DeviceUiState.Online;
                UpdateDeviceRow(dev.Id);
                if (dev.Id == _selectedDeviceId) ApplyThemeToAppTiles();
                UpdateUiState();
                SetStatus("正在打开" + displayName + "窗口…");
                await Task.Delay(1300);
                if (_closing || IsDisposed)
                {
                    EndAppLoading(key);
                    return false;
                }
                bool tracked = _sessions.ContainsKey(key) && object.ReferenceEquals(_sessions[key], session);
                if (session.Process.HasExited || !tracked)
                {
                    if (tracked)
                    {
                        session.Stopping = true;
                        _sessions.Remove(key);
                        DisposeSessionOverlays(key);
                    }
                    EndAppLoading(key);
                    string tail = session.GetLastLogLine();
                    AppLog.Write("scrcpy failed to stay alive: " + session.GetLog());
                    _states[dev.Id] = DeviceUiState.Unknown;
                    UpdateDeviceRow(dev.Id);
                    if (dev.Id == _selectedDeviceId) ApplyThemeToAppTiles();
                    UpdateUiState();
                    if (interactive) MessageBox.Show(this, string.Format("{0}窗口启动失败：\r\n{1}\r\n\r\n完整日志：{2}", displayName, tail.Length > 0 ? tail : "进程已退出。", AppLog.LogFile), "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SetStatus("启动失败：" + displayName);
                    return false;
                }
                SetStatus(displayName + "窗口已打开。");
                DetailLog("Session ready: key=" + key + ", kind=" + kind + ", pid=" + session.Process.Id + ", hwnd=" + session.Process.MainWindowHandle.ToInt64());
                if (kind == "app" && app != null)
                {
                    dev.IncrementLaunchCount(app.Package);
                    SaveConfigSafe("app-usage");
                    if (dev.Id == _selectedDeviceId) ApplyThemeToAppTiles();
                }
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("StartSessionAndVerifyAsync failed: " + ex.ToString());
                ScrcpySession failed;
                if (_sessions.TryGetValue(key, out failed)) failed.Stopping = true;
                _sessions.Remove(key);
                DisposeSessionOverlays(key);
                EndAppLoading(key);
                UpdateDeviceRow(dev.Id);
                if (dev.Id == _selectedDeviceId) ApplyThemeToAppTiles();
                UpdateUiState();
                if (interactive) MessageBox.Show(this, "打开投屏窗口失败：" + ex.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("启动失败：" + ex.Message);
                return false;
            }
        }
        private async Task StartOrActivateWholeAsync()
        {
            try
            {
                if (IsBusy) return;
                DeviceConfig dev = GetSelectedDevice();
                if (dev == null) return;
                string key = ScreenKey(dev.Id);
                if (_sessions.ContainsKey(key))
                {
                    await ActivateSessionWindowReliablyAsync(key);
                    SetStatus("已显示整机投屏窗口。");
                    return;
                }
                                BeginAppLoading(key);
                                if (!await EnsureDeviceOnlineAsync(dev)) { EndAppLoading(key); return; }
                                if (_closing || IsDisposed) { EndAppLoading(key); return; }
                                if (_sessions.ContainsKey(key)) { ActivateSessionWindow(key); EndAppLoading(key); return; }
                                SaveConfigSafe("pre-start");
                await StartSessionAndVerifyAsync(dev, "screen", null, key);
                if (_sessions.ContainsKey(key)) await ActivateSessionWindowReliablyAsync(key);
            }
                        catch (Exception ex)
                        {
                            AppLog.Write("StartOrActivateWholeAsync failed: " + ex.ToString());
                            try { DeviceConfig d = GetSelectedDevice(); if (d != null) EndAppLoading(ScreenKey(d.Id)); } catch { }
                            SetStatus("操作失败：" + ex.Message);
                        }
        }
        private async Task OpenOrActivateAppAsync(DeviceConfig dev, AppInfo app)
        {
            try
            {
                if (IsBusy) return;
                if (dev == null || app == null) return;
                if (dev.Id != _selectedDeviceId) return;
                string key = AppKey(dev.Id, app.Package);
                if (_sessions.ContainsKey(key))
                {
                    ActivateSessionWindow(key);
                    SetStatus("已显示应用窗口：" + app.GetDisplayLabel());
                    return;
                }
                if (!await EnsureDeviceOnlineAsync(dev)) return;
                if (_closing) return;
                if (_sessions.ContainsKey(key)) { ActivateSessionWindow(key); return; }
                SaveConfigSafe("pre-start-app");
                await StartSessionAndVerifyAsync(dev, "app", app, key);
            }
            catch (Exception ex)
            {
                AppLog.Write("OpenOrActivateAppAsync failed: " + ex.ToString());
                SetStatus("操作失败：" + ex.Message);
            }
        }
        private bool ActivateSessionWindow(string key)
        {
            ScrcpySession session = GetSession(key);
            if (session == null) return false;
            try
            {
                session.Process.Refresh();
                IntPtr handle = session.Process.MainWindowHandle;
                if (handle != IntPtr.Zero)
                {
                    string activateDiag;
                    bool active = WindowNative.ForceActivateWindow(handle, out activateDiag);
                    AppLog.Write("Activate window " + key + ": " + active + " (" + activateDiag + ")");
                    return active;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Activate window failed: " + ex.Message);
            }
            return false;
        }
        private async Task<bool> ActivateSessionWindowReliablyAsync(string key)
        {
            bool active = ActivateSessionWindow(key);
            for (int attempt = 0; attempt < 8 && !active && !_closing; attempt++)
            {
                await Task.Delay(180);
                active = ActivateSessionWindow(key);
            }
            return active;
        }
        private void OnScrcpyProcessExited(ScrcpySession session)
        {
            if (session.Stopping) return;
            try
            {
                if (IsHandleCreated && !IsDisposed)
                {
                    BeginInvoke(new Action<ScrcpySession>(HandleScrcpyProcessExited), session);
                }
            }
            catch { }
        }
        private void HandleScrcpyProcessExited(ScrcpySession session)
        {
            ScrcpySession current;
            if (!_sessions.TryGetValue(session.Key, out current) || !object.ReferenceEquals(current, session)) return;
            _sessions.Remove(session.Key);
            DisposeSessionOverlays(session.Key);
            EndAppLoading(session.Key);
            ScheduleReturnPreviousMainAfterClose(session);
            AppLog.Write("scrcpy exited: key=" + session.Key + " code=" + session.Process.ExitCode + " log=" + session.GetLog());
            DeviceConfig dev = FindDeviceById(session.DeviceId);
            string name = session.Kind == "screen" ? "整机投屏" : (string.IsNullOrEmpty(session.AppLabel) ? "应用" : session.AppLabel);
            if (dev != null)
            {
                if (GetSessionCountForDevice(dev.Id) == 0) _states[dev.Id] = DeviceUiState.Online;
                UpdateDeviceRow(dev.Id);
                if (dev.Id == _selectedDeviceId) ApplyThemeToAppTiles();
            }
            UpdateUiState();
            string tail = session.GetLastLogLine();
            SetStatus(string.Format("{0}窗口已结束{1}", name, tail.Length == 0 ? "。" : "：" + tail));
        }
        private void StopSession(string key, bool updateStatus)
        {
            ScrcpySession session = GetSession(key);
            if (session == null) return;
            session.Stopping = true;
            _sessions.Remove(key);
            DisposeSessionOverlays(key);
            EndAppLoading(key);
            try
            {
                if (!session.Process.HasExited)
                {
                    try { session.Process.CloseMainWindow(); } catch { }
                    if (!session.Process.WaitForExit(2600))
                    {
                        try { session.Process.Kill(); } catch { }
                        try { session.Process.WaitForExit(1000); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("StopSession error: " + ex.Message);
            }
            ScheduleReturnPreviousMainAfterClose(session);
            DeviceConfig dev = FindDeviceById(session.DeviceId);
            string name = session.Kind == "screen" ? "整机投屏" : (string.IsNullOrEmpty(session.AppLabel) ? "应用" : session.AppLabel);
            if (dev != null)
            {
                if (GetSessionCountForDevice(dev.Id) == 0) _states[dev.Id] = DeviceUiState.Online;
                UpdateDeviceRow(dev.Id);
                if (dev.Id == _selectedDeviceId) ApplyThemeToAppTiles();
            }
            UpdateUiState();
            if (updateStatus) SetStatus("已关闭：" + name);
        }
        private void ScheduleReturnPreviousMainAfterClose(ScrcpySession session)
        {
            if (session == null || !session.ReturnToPreviousMainOnClose || string.IsNullOrWhiteSpace(session.AppPackage)) return;
            if (System.Threading.Interlocked.Exchange(ref session.BackgroundReturnScheduled, 1) != 0) return;
            string serial = session.Serial;
            string package = session.AppPackage;
            string key = session.Key;
            Task.Run(delegate
            {
                try
                {
                    bool homeSent = false;
                    for (int attempt = 0; attempt < 8; attempt++)
                    {
                        System.Threading.Thread.Sleep(attempt == 0 ? 250 : 180);
                        if (!IsPackageTopOnMainDisplay(serial, package)) continue;
                        ProcessResult home = ProcessRunner.Run(RuntimeManager.AdbExe,
                            "-s " + AdbService.Quote(serial) + " shell input keyevent KEYCODE_HOME",
                            3000, RuntimeManager.RuntimeDir);
                        AppLog.Write("Close restore: HOME " + (home.ExitCode == 0 ? "sent" : "failed exit=" + home.ExitCode) + " for " + key);
                        homeSent = home.ExitCode == 0;
                        break;
                    }
                    if (!homeSent)
                    {
                        AppLog.Write("Close restore skipped (app not foreground on main display) for " + key);
                        return;
                    }
                    int previousTask = session.PreviousMainTaskId;
                    string previousComponent = session.PreviousMainComponent ?? "";
                    int slash = previousComponent.IndexOf('/');
                    string previousPackage = slash > 0 ? previousComponent.Substring(0, slash) : previousComponent;
                    bool sameApp = string.Equals(previousPackage, package, StringComparison.OrdinalIgnoreCase);
                    bool wasLauncher = previousPackage.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (previousTask <= 0 || previousPackage.Length == 0)
                    {
                        AppLog.Write("Close restore: no previous main task captured for " + key);
                        return;
                    }
                    if (sameApp || wasLauncher)
                    {
                        AppLog.Write("Close restore: previous main task already at home or same app; no focus change for " + key);
                        return;
                    }
                    System.Threading.Thread.Sleep(160);
                    ProcessResult restore = ProcessRunner.Run(RuntimeManager.AdbExe,
                        "-s " + AdbService.Quote(serial) + " shell am task focus " + previousTask,
                        3000, RuntimeManager.RuntimeDir);
                    AppLog.Write("Close restore: am task focus " + previousTask + " (" + previousComponent + ") exit=" + restore.ExitCode + " for " + key);
                }
                catch (Exception ex)
                {
                    AppLog.Write("Close restore failed for " + key + ": " + ex.Message);
                }
            });
        }
        private static bool TryQueryMainDisplayTopComponent(string serial, out int taskId, out string component)
        {
            taskId = 0;
            component = "";
            try
            {
                ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe,
                    "-s " + AdbService.Quote(serial) + " shell dumpsys activity activities",
                    4000, RuntimeManager.RuntimeDir);
                if (result.ExitCode != 0 || string.IsNullOrEmpty(result.Output)) return false;
                Regex topRegex = new Regex(@"topResumedActivity=ActivityRecord\{\S+\s+u\d+\s+(\S+)\s+t(\d+)\}", RegexOptions.CultureInvariant);
                bool inMainDisplay = false;
                foreach (string raw in result.Output.Replace("\r", "").Split('\n'))
                {
                    string trimmed = raw.TrimStart();
                    if (trimmed.StartsWith("Display #", StringComparison.Ordinal))
                    {
                        inMainDisplay = trimmed.Length >= 10 && trimmed.StartsWith("Display #0", StringComparison.Ordinal)
                            && (trimmed.Length == 10 || char.IsWhiteSpace(trimmed[10]) || trimmed[10] == '(');
                        continue;
                    }
                    if (!inMainDisplay) continue;
                    if (!trimmed.StartsWith("topResumedActivity=", StringComparison.Ordinal)) continue;
                    Match match = topRegex.Match(trimmed);
                    if (!match.Success) return false;
                    int parsedTask;
                    if (!int.TryParse(match.Groups[2].Value, out parsedTask) || parsedTask <= 0) return false;
                    taskId = parsedTask;
                    component = match.Groups[1].Value;
                    return component.Length > 0;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }
        private static bool IsPackageTopOnMainDisplay(string serial, string package)
        {
            try
            {
                ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe,
                    "-s " + AdbService.Quote(serial) + " shell dumpsys activity activities",
                    4000, RuntimeManager.RuntimeDir);
                if (result.ExitCode != 0 || string.IsNullOrEmpty(result.Output)) return false;
                bool inMainDisplay = false;
                foreach (string raw in result.Output.Replace("\r", "").Split('\n'))
                {
                    string trimmed = raw.TrimStart();
                    if (trimmed.StartsWith("Display #", StringComparison.Ordinal))
                    {
                        inMainDisplay = trimmed.Length >= 10 && trimmed.StartsWith("Display #0", StringComparison.Ordinal)
                            && (trimmed.Length == 10 || char.IsWhiteSpace(trimmed[10]) || trimmed[10] == '(');
                        continue;
                    }
                    if (!inMainDisplay) continue;
                    if (!trimmed.StartsWith("topResumedActivity=", StringComparison.Ordinal)) continue;
                    return trimmed.IndexOf(package, StringComparison.OrdinalIgnoreCase) >= 0;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }
        private void StopAllSelectedDeviceApps()
        {
            DeviceConfig dev = GetSelectedDevice();
            if (dev == null) return;
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, ScrcpySession> pair in _sessions)
            {
                if (pair.Value.DeviceId == dev.Id && pair.Value.Kind == "app") keys.Add(pair.Key);
            }
            if (keys.Count == 0) return;
            foreach (string key in keys) StopSession(key, false);
            SetStatus(string.Format("已关闭当前设备的全部应用投屏（{0} 个）。", keys.Count));
        }
        private static readonly Dictionary<string, string> LauncherComponentCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object LauncherComponentGate = new object();
        private volatile bool _launcherComponentWarmRunning;

        private static bool TryGetCachedLauncherComponent(string serial, string pkg, out string component)
        {
            component = null;
            lock (LauncherComponentGate)
            {
                return LauncherComponentCache.TryGetValue((serial ?? "") + "|" + (pkg ?? ""), out component) && !string.IsNullOrEmpty(component);
            }
        }

        private static string QueryLauncherComponent(string serial, string pkg)
        {
            string key = (serial ?? "") + "|" + (pkg ?? "");
            string comp;
            if (TryGetCachedLauncherComponent(serial, pkg, out comp)) return comp;
            try
            {
                string args = "-s " + AdbService.Quote(serial) + " shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p " + AdbService.Quote(pkg);
                ProcessResult r = ProcessRunner.Run(RuntimeManager.AdbExe, args, 5000, RuntimeManager.RuntimeDir);
                string[] lines = (r.Output ?? "").Replace("\r", "").Split('\n');
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string s = (lines[i] ?? "").Trim();
                    if (s.Length > 2 && s.IndexOf('/') > 0)
                    {
                        lock (LauncherComponentGate) { LauncherComponentCache[key] = s; }
                        return s;
                    }
                }
            }
            catch { }
            return "";
        }

        private void WarmLauncherComponentCacheAsync(DeviceConfig dev, List<AppInfo> catalog)
        {
            if (dev == null) return;
            string serial = GetEffectiveSerial(dev);
            if (string.IsNullOrEmpty(serial) || catalog == null || catalog.Count == 0) return;
            if (_launcherComponentWarmRunning) return;
            _launcherComponentWarmRunning = true;
            Task.Run(delegate
            {
                try
                {
                    // Quietly prefetch top frequently used apps' component names at idle intervals
                    // so subsequent clicks launch with a single `am start -n` (no extra cmd VM spawn).
                    List<AppInfo> top = new List<AppInfo>(catalog);
                    top.Sort(delegate(AppInfo a, AppInfo b) { return dev.GetLaunchCount(b.Package).CompareTo(dev.GetLaunchCount(a.Package)); });
                    int limit = Math.Min(30, top.Count);
                    int done = 0;
                    for (int i = 0; i < top.Count && done < limit; i++)
                    {
                        if (_closing) break;
                        AppInfo a = top[i];
                        if (a == null || string.IsNullOrEmpty(a.Package)) continue;
                        string existing;
                        if (TryGetCachedLauncherComponent(serial, a.Package, out existing)) continue;
                        string comp = QueryLauncherComponent(serial, a.Package);
                        done++;
                        if (comp.Length > 0) System.Threading.Thread.Sleep(200);
                    }
                }
                catch { }
                finally { _launcherComponentWarmRunning = false; }
            });
        }

        private void MaybeLaunchAppOnVirtualDisplay(ScrcpySession session)
        {
            if (session == null || session.Kind != "app" || string.IsNullOrEmpty(session.AppPackage)) return;
            if (session.Stopping || session.HasVideoTexture || session.VirtualDisplayAmStartInFlight) return;
            try { if (session.Process == null || session.Process.HasExited) return; } catch { return; }
            if (session.VirtualDisplayLaunchAttempts >= 5) return;

            int now = Environment.TickCount;
            if (session.VirtualDisplayLaunchAttempts > 0 && unchecked(now - session.LastVirtualDisplayLaunchTick) < 2500) return;

            // Prefer the session-bound logical display id resolved by ResolveAppScreenshotDisplay;
            // fall back to this session's own scrcpy stdout New display (id=...) line. Never start on display 0.
            int targetDisplayId = 0;
            int logicalParsed;
            if (int.TryParse(session.LogicalDisplayId, out logicalParsed) && logicalParsed > 0) targetDisplayId = logicalParsed;
            if (targetDisplayId <= 0 && session.ParsedNewDisplayId > 0) targetDisplayId = session.ParsedNewDisplayId;
            if (targetDisplayId <= 0) return;

            session.VirtualDisplayAmStartInFlight = true;
            session.LastVirtualDisplayLaunchTick = now;
            int attempt = session.VirtualDisplayLaunchAttempts + 1;
            session.VirtualDisplayLaunchAttempts = attempt;
            string serial = session.Serial;
            string pkg = session.AppPackage;
            int dispId = targetDisplayId;

            Task.Run(delegate
            {
                try
                {
                    string didStr = dispId.ToString(CultureInfo.InvariantCulture);
                    string cachedComp;
                    string amCmd;
                    if (TryGetCachedLauncherComponent(serial, pkg, out cachedComp))
                    {
                        // Fast path (cache hit): only one `am start` invocation (~150ms total).
                        amCmd = "am start -a android.intent.action.MAIN -c android.intent.category.LAUNCHER --display " + didStr + " -n " + cachedComp;
                    }
                    else
                    {
                        // Cache miss: resolve component and launch in one device shell script, then cache.
                        string pkgArg = "'" + pkg.Replace("'", "") + "'";
                        amCmd = "C=$(cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p "
                            + pkgArg + " | tail -n 1); case \"$C\" in */*) exec am start -a android.intent.action.MAIN -c android.intent.category.LAUNCHER --display "
                            + didStr + " -n \"$C\" ;; esac";
                    }
                    ProcessResult r = ProcessRunner.Run(RuntimeManager.AdbExe, "-s " + AdbService.Quote(serial) + " shell " + AdbService.Quote(amCmd), 8000, RuntimeManager.RuntimeDir);
                    AppLog.Write("App virtual-display am start: pkg=" + pkg + " display=" + dispId + " attempt=" + attempt
                        + " exit=" + r.ExitCode + " timedOut=" + r.TimedOut);
                }
                catch (Exception ex)
                {
                    AppLog.Write("App virtual-display am start failed: pkg=" + pkg + " " + ex.Message);
                }
                finally
                {
                    session.VirtualDisplayAmStartInFlight = false;
                }
            });
        }

        private void UpdateScrcpyOverlays()
        {
            _detailStage = "overlay-tick";
            if (_detailedLogging)
            {
                System.Threading.Interlocked.Exchange(ref _detailHeartbeatTick, Environment.TickCount);
            }
            int detailStartTick = _detailedLogging ? Environment.TickCount : 0;
            if (_closing || _overlayTimer == null) return;
            try
            {
                List<string> keys = new List<string>(_sessions.Keys);
                foreach (string key in keys)
                {
                    ScrcpySession session;
                    if (!_sessions.TryGetValue(key, out session)) continue;
                    MaybeLaunchAppOnVirtualDisplay(session);
                    WindowOverlayState state;
                    if (!_overlays.TryGetValue(key, out state))
                    {
                        state = new WindowOverlayState();
                        _overlays[key] = state;
                    }
                    UpdateSessionOverlays(key, session, state);
                }
                List<string> stale = new List<string>();
                foreach (string key in _overlays.Keys)
                {
                    if (!_sessions.ContainsKey(key)) stale.Add(key);
                }
                foreach (string key in stale) DisposeSessionOverlays(key);
                UpdateLoadingIndicators();
                UpdateAppCatalogSpinnerFrame();
                UpdateOverlayTimerSpeed();
            }
            catch (Exception ex)
            {
                AppLog.Write("UpdateScrcpyOverlays failed: " + ex.ToString());
            }
            finally
            {
                _detailStage = "idle";
                if (detailStartTick != 0 && _detailedLogging)
                {
                    int elapsed = unchecked(Environment.TickCount - detailStartTick);
                    if (elapsed >= 120)
                    {
                        DetailLog("Overlay tick took " + elapsed + "ms (sessions=" + _sessions.Count
                            + ", overlays=" + _overlays.Count + ", loading=" + _appLaunchLoading.Count + ")");
                    }
                }
            }
        }
        private bool HandleDeferredFirstFrameReveal(string key, ScrcpySession session, WindowOverlayState state, IntPtr hwnd)
        {
            if (session == null || !session.AwaitFirstFrameBeforeShow) return false;
            try
            {
                if (session.Stopping || session.Process == null || session.Process.HasExited)
                {
                    session.AwaitFirstFrameBeforeShow = false;
                    return false;
                }
                int now = Environment.TickCount;
                if (session.HasVideoTexture && session.TextureReadyTick == 0) session.TextureReadyTick = now;
                // Once the first texture exists, give the renderer ~60ms to present a real frame
                // (and satisfy landscape expectation if an early rotation is still settling).
                bool stableReady = session.HasVideoTexture && session.TextureReadyTick > 0
                    && unchecked(now - session.TextureReadyTick) >= 60
                    && (!session.LandscapePreferred || session.VideoWidth > session.VideoHeight);
                bool timedOut = unchecked(now - session.AwaitFirstFrameStartTick) >= 9000;
                if (stableReady || timedOut)
                {
                    int waited = unchecked(now - session.AwaitFirstFrameStartTick);
                    session.AwaitFirstFrameBeforeShow = false;
                    WindowNative.RECT wr;
                    int w = 420;
                    int h = 760;
                    if (WindowNative.GetWindowRect(hwnd, out wr))
                    {
                        w = Math.Max(240, wr.Right - wr.Left);
                        h = Math.Max(320, wr.Bottom - wr.Top);
                    }
                    if (WindowNative.IsZoomed(hwnd)) WindowNative.ShowWindow(hwnd, WindowNative.SW_RESTORE);
                    Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
                    int tx = wa.Left + Math.Max(0, (wa.Width - w) / 2);
                    int ty = wa.Top + Math.Max(0, (wa.Height - h) / 2);
                    WindowNative.SetWindowPos(hwnd, IntPtr.Zero, tx, ty, w, h,
                        WindowNative.SWP_NOZORDER | WindowNative.SWP_NOACTIVATE);
                    WindowNative.ShowWindow(hwnd, WindowNative.SW_SHOW);
                    string diag;
                    WindowNative.ForceActivateWindow(hwnd, out diag);
                    AppLog.Write("First-frame window revealed: key=" + key + " waitedMs=" + waited
                        + (timedOut ? " (timeout fallback)" : "") + " pos=" + tx + "," + ty + " size=" + w + "x" + h);
                    return true; // next tick (20ms) places toolbars on the on-screen window
                }
                WindowNative.RECT cur;
                if (WindowNative.GetWindowRect(hwnd, out cur))
                {
                    if (cur.Left > -20000 || cur.Top > -20000)
                    {
                        if (WindowNative.IsZoomed(hwnd)) WindowNative.ShowWindow(hwnd, WindowNative.SW_RESTORE);
                        WindowNative.SetWindowPos(hwnd, IntPtr.Zero, -30000, -30000,
                            Math.Max(240, cur.Right - cur.Left), Math.Max(320, cur.Bottom - cur.Top),
                            WindowNative.SWP_NOZORDER | WindowNative.SWP_NOACTIVATE);
                    }
                }
                HideOverlayForms(state);
                HideDockHandle(state);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("HandleDeferredFirstFrameReveal error: " + ex.Message);
                session.AwaitFirstFrameBeforeShow = false;
                return false;
            }
        }
        private void UpdateSessionOverlays(string key, ScrcpySession session, WindowOverlayState state)
        {
            _detailStage = "window-discovery";
            IntPtr hwnd = state.Hwnd;
            if (hwnd != IntPtr.Zero && !WindowNative.IsWindow(hwnd))
            {
                ResetOverlayForms(state);
                state.Hwnd = IntPtr.Zero;
                hwnd = IntPtr.Zero;
            }
            if (hwnd == IntPtr.Zero)
            {
                try
                {
                    session.Process.Refresh();
                    hwnd = session.Process.MainWindowHandle;
                }
                catch { hwnd = IntPtr.Zero; }
                if (hwnd == IntPtr.Zero || !WindowNative.IsWindow(hwnd)) return;
                state.Hwnd = hwnd;
            }
            if (HandleDeferredFirstFrameReveal(key, session, state, hwnd)) return;
            _detailStage = "titlebar-theme";
            EnsureSessionTitleBarTheme(state, hwnd);
            _detailStage = "app-window-identity";
            if (session.Kind == "app") EnsureAppWindowIdentity(session, state, hwnd);
            else EnsureWholeWindowIdentity(state, hwnd);
            bool visible = WindowNative.IsWindowVisible(hwnd) && !WindowNative.IsIconic(hwnd);
            if (!visible)
            {
                if (state.DockPhase == DockPhase.Hiding || state.DockPhase == DockPhase.Showing)
                    state.DockPhase = DockPhase.Shown;
                state.DockPrevLeftDown = WindowNative.IsLeftButtonDown();
                state.DockDragMoved = false;
                state.DockCandidateValid = false;
                state.DockIdleRect = Rectangle.Empty;
                HideOverlayForms(state);
                HideDockHandle(state);
                return;
            }
            if (session.Kind == "app" && session.AutoLandscape && !session.AutoLandscapeDispatched && !state.AppAutoLandscapeAttempted)
            {
                // The app was last viewed in landscape. Send ROTATE_DEVICE as soon as
                // the SDL window exists, before the first video texture is negotiated,
                // so the portrait -> landscape resize does not rebuild the decoder.
                state.AppAutoLandscapeAttempted = true;
                AppLog.Write("App landscape preference: auto-rotate for " + key);
                RotateSessionOrientation(key, session, state);
            }
            WindowNative.RECT fullscreenRectNative;
            bool fullscreenNow = WindowNative.GetWindowRect(hwnd, out fullscreenRectNative)
                && IsFullscreenMirrorWindow(hwnd, DockRect(fullscreenRectNative));
            if (state.FullscreenActive)
            {
                if (fullscreenNow)
                {
                    HideOverlayForms(state);
                    HideDockHandle(state);
                    if (!WindowNative.IsWindowTopMost(hwnd))
                    {
                        WindowNative.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0,
                            WindowNative.SWP_NOMOVE | WindowNative.SWP_NOSIZE | WindowNative.SWP_NOACTIVATE);
                    }
                    return;
                }
                ExitFullscreenMirror(key, state, hwnd);
                return;
            }
            if (fullscreenNow)
            {
                EnterFullscreenMirror(key, state, hwnd);
                return;
            }
            _detailStage = "window-docking";
            if (UpdateWindowDocking(key, session, state, hwnd))
            {
                HideOverlayForms(state);
                return;
            }
            if (WindowNative.IsZoomed(hwnd))
            {
                // Reserve the navigation strip below a maximized mirror window instead of
                // drawing the strip over the bottom of the mirrored picture. Windows
                // keeps the window maximized (and its restore rect unchanged) when a
                // maximized window is resized with SetWindowPos.
                ReserveBottomSpaceForNavBarWhenMaximized(hwnd);
            }
            WindowNative.RECT wr;
            WindowNative.RECT cr;
            if (!WindowNative.GetWindowRect(hwnd, out wr) || !WindowNative.GetClientRect(hwnd, out cr))
            {
                HideOverlayForms(state);
                return;
            }
            int windowWidth = wr.Right - wr.Left;
            int windowHeight = wr.Bottom - wr.Top;
            int clientWidth = cr.Right - cr.Left;
            int clientHeight = cr.Bottom - cr.Top;
            if (windowWidth <= 0 || windowHeight <= 0 || clientWidth <= 0 || clientHeight <= 0)
            {
                HideOverlayForms(state);
                return;
            }
            WindowNative.POINT origin = new WindowNative.POINT();
            origin.X = 0;
            origin.Y = 0;
            if (!WindowNative.ClientToScreen(hwnd, ref origin))
            {
                HideOverlayForms(state);
                return;
            }
            Rectangle clientRect = new Rectangle(origin.X, origin.Y, clientWidth, clientHeight);
            state.LastClientRect = clientRect;
            _detailStage = "overlay-layout";
            RememberAppOrientationIfSettled(session, state);
            // Six utility buttons live in a vertical pill toolbar docked to the window's
            // right edge. Title bar itself stays completely clean and native.
            int barW = SideToolStripForm.BarWidth;
            int barH = SideToolStripForm.DefaultBarHeight;
            Rectangle sideWorkArea = Screen.FromHandle(hwnd).WorkingArea;
            int barX = clientRect.Right + 3;
            if (barX + barW > sideWorkArea.Right - 4)
            {
                // Window's right edge touches the screen edge: float inside right edge.
                barX = Math.Max(clientRect.Left + 4, clientRect.Right - barW - 4);
            }
            int barY = clientRect.Top + Math.Max(6, (clientRect.Height - barH) / 2);
            if (barY + barH > sideWorkArea.Bottom - 4) barY = Math.Max(sideWorkArea.Top + 6, sideWorkArea.Bottom - 4 - barH);
            Rectangle sideBarRect = new Rectangle(barX, barY, barW, barH);
            if (state.SideBarCustomOffsetSet)
            {
                // Tool strip stays docked to either the left or right side of the mirror window,
                // with a user-chosen vertical position along that side (not free-floating).
                int leftDockX = clientRect.Left - barW - 3;
                if (leftDockX < sideWorkArea.Left + 4) leftDockX = clientRect.Left + 4;
                int rightDockX = clientRect.Right + 3;
                if (rightDockX + barW > sideWorkArea.Right - 4) rightDockX = Math.Max(clientRect.Left + 4, clientRect.Right - barW - 4);
                int cx = state.SideBarDockLeft ? leftDockX : rightDockX;
                int minY = Math.Max(sideWorkArea.Top, Math.Min(clientRect.Top, clientRect.Bottom - barH));
                int maxY = Math.Max(minY, Math.Min(sideWorkArea.Bottom - barH, clientRect.Bottom - barH));
                int cy = Math.Max(minY, Math.Min(maxY, clientRect.Top + state.SideBarOffsetY));
                sideBarRect = new Rectangle(cx, cy, barW, barH);
            }
            if (state.SideBar == null)
            {
                state.SideBar = new SideToolStripForm(
                    delegate { HandleOverlayHardwareKey(session, "vol_down"); },
                    delegate { HandleOverlayHardwareKey(session, "vol_up"); },
                    delegate { HandleOverlayHardwareKey(session, "screen_power"); },
                    delegate { ToggleTopMost(key, session, state); },
                    delegate
                    {
                        PrepareAppOrientationPreference(session, state);
                        RotateSessionOrientation(key, session, state);
                    },
                    delegate { BeginScreenshot(key, session, state); },
                    _config.NightMode);
                state.SideBarShown = false;
                state.SideBarRect = Rectangle.Empty;
                state.SideBar.ConstrainDragPosition = delegate(Point rawDesired)
                {
                    Rectangle crNow = state.LastClientRect;
                    Rectangle wa = Screen.FromHandle(hwnd).WorkingArea;
                    int yMin = Math.Max(wa.Top, Math.Min(crNow.Top, crNow.Bottom - barH));
                    int yMax = Math.Max(yMin, Math.Min(wa.Bottom - barH, crNow.Bottom - barH));
                    int ny = Math.Max(yMin, Math.Min(yMax, rawDesired.Y));
                    int leftEdgeX = crNow.Left - barW - 3;
                    if (leftEdgeX < wa.Left + 4) leftEdgeX = crNow.Left + 4;
                    int rightEdgeX = crNow.Right + 3;
                    if (rightEdgeX + barW > wa.Right - 4) rightEdgeX = Math.Max(crNow.Left + 4, crNow.Right - barW - 4);
                    double relX = (rawDesired.X + barW / 2.0 - crNow.Left) / Math.Max(1, crNow.Width);
                    bool dockLeft;
                    if (relX < 0.45) dockLeft = true;
                    else if (relX > 0.55) dockLeft = false;
                    else dockLeft = (state.SideBar.Location.X + barW / 2) < (crNow.Left + crNow.Width / 2);
                    state.SideBarDockLeft = dockLeft;
                    state.SideBarOffsetY = ny - crNow.Top;
                    state.SideBarCustomOffsetSet = true;
                    state.SideBarRect = new Rectangle(dockLeft ? leftEdgeX : rightEdgeX, ny, barW, barH);
                    return new Point(state.SideBarRect.X, state.SideBarRect.Y);
                };
            }
            if (state.FullscreenRestoreUntilTick != 0)
            {
                if (unchecked(state.FullscreenRestoreUntilTick - Environment.TickCount) > 0)
                {
                    // SDL may restore the pre-fullscreen window style a few
                    // milliseconds after our exit tick and clear WS_EX_TOPMOST.
                    // Keep reapplying the desired topmost state briefly so a
                    // window pinned before F11 stays pinned after Esc/F11.
                    if (WindowNative.IsWindowTopMost(hwnd) != state.FullscreenRestoreTopMost)
                    {
                        WindowNative.SetWindowPos(hwnd, new IntPtr(state.FullscreenRestoreTopMost ? -1 : -2), 0, 0, 0, 0,
                            WindowNative.SWP_NOMOVE | WindowNative.SWP_NOSIZE | WindowNative.SWP_NOACTIVATE);
                    }
                }
                else state.FullscreenRestoreUntilTick = 0;
            }
            bool windowTopMost = WindowNative.IsWindowTopMost(hwnd);
            state.SideBar.PinActive = windowTopMost;
            state.LastKnownTopMost = windowTopMost;
            if (!state.SideBarShown || state.SideBarRect != sideBarRect)
            {
                state.SideBar.Place(sideBarRect);
                if (state.SideBar.IsHandleCreated)
                    WindowNative.SetWindowLongPtr(state.SideBar.Handle, WindowNative.GWLP_HWNDPARENT, hwnd);
                state.SideBarRect = sideBarRect;
                state.SideBarShown = true;
            }
            // Keep the toolbar directly above the scrcpy window (and below whatever
            // window occludes it) without disturbing other foreground apps.
            IntPtr aboveAnchor = WindowNative.GetWindow(hwnd, 3);
            if (state.SideBar != null && state.SideBar.IsHandleCreated && WindowNative.IsWindowVisible(state.SideBar.Handle))
            {
                if (aboveAnchor != state.SideBar.Handle && WindowNative.GetWindow(state.SideBar.Handle, 3) != aboveAnchor)
                {
                    WindowNative.SetWindowPos(state.SideBar.Handle, aboveAnchor, 0, 0, 0, 0,
                        WindowNative.SWP_NOMOVE | WindowNative.SWP_NOSIZE | WindowNative.SWP_NOACTIVATE);
                }
            }
            bool backOnly = session.Kind != "screen";
            // Whole-device and app windows share the same flush bottom bar in normal windowed mode:
            // rise 8px over the bottom client edge to hide the 1px dark border seam and DWM rounded
            // corner notches, with matching 8px bottom corner radius so there are no square corners
            // or gaps between the bar and the rounded window frame.
            Rectangle navRect;
            int navOverlap = 0;
            bool zoomedNow = WindowNative.IsZoomed(hwnd);
            Rectangle navWorkArea = Screen.FromHandle(hwnd).WorkingArea;
            if (zoomedNow)
            {
                int taskbarTop = navWorkArea.Bottom;
                int stripTop = taskbarTop - NavBarHeight;
                if (clientRect.Bottom <= stripTop)
                {
                    // The maximized window was shortened by ReserveBottomSpaceForNavBarWhenMaximized,
                    // leaving a real free strip between the picture and the Windows taskbar.
                    navRect = new Rectangle(clientRect.Left, stripTop, clientRect.Width, NavBarHeight);
                }
                else
                {
                    // Fallback if the OS refused the resize: never overlap the taskbar,
                    // even if that means overlaying the window edge as before.
                    navRect = new Rectangle(clientRect.Left, clientRect.Bottom - NavBarHeight, clientRect.Width, NavBarHeight);
                }
            }
            else
            {
                navOverlap = 8;
                navRect = new Rectangle(clientRect.Left, clientRect.Bottom - 8, clientRect.Width, NavBarHeight);
            }
            if (state.NavBar == null)
            {
                NavBarOverlayForm nav = new NavBarOverlayForm(delegate(NavAction action) { HandleNavAction(key, action); }, backOnly, _config.NightMode);
                nav.Show();
                WindowNative.SetWindowLongPtr(nav.Handle, WindowNative.GWLP_HWNDPARENT, hwnd);
                state.NavBar = nav;
                state.NavShown = false;
                state.NavRect = Rectangle.Empty;
            }
            bool wantRoundedNav = !zoomedNow;
            if (state.NavBar.RoundedBottom != wantRoundedNav) state.NavBar.RoundedBottom = wantRoundedNav;
            if (state.NavBar.ContentOverlapTop != navOverlap)
                state.NavBar.SetContentOverlapTop(navOverlap);
            if (!state.NavShown || state.NavRect != navRect)
            {
                WindowNative.SetWindowPos(state.NavBar.Handle, hwnd, navRect.X, navRect.Y, navRect.Width, navRect.Height, WindowNative.SWP_NOACTIVATE | WindowNative.SWP_SHOWWINDOW);
                state.NavRect = navRect;
                state.NavShown = true;
            }
            // Cover the 1px (137,137,137) border pixel row at the top of the picture with the
            // caption background color so picture meets the title bar without a dark line.
            if (!zoomedNow)
            {
                Rectangle topSeamRect = new Rectangle(clientRect.Left, clientRect.Top, clientRect.Width, 1);
                Color seamColor = _config != null && _config.NightMode ? Color.FromArgb(17, 24, 43) : Color.FromArgb(243, 243, 243);
                if (state.TopSeamCover == null)
                {
                    state.TopSeamCover = new TopSeamCoverForm(seamColor);
                    state.TopSeamCover.Show();
                    WindowNative.SetWindowLongPtr(state.TopSeamCover.Handle, WindowNative.GWLP_HWNDPARENT, hwnd);
                    state.TopSeamShown = false;
                    state.TopSeamRect = Rectangle.Empty;
                }
                state.TopSeamCover.ApplyColor(seamColor);
                if (!state.TopSeamShown || state.TopSeamRect != topSeamRect)
                {
                    WindowNative.SetWindowPos(state.TopSeamCover.Handle, hwnd, topSeamRect.X, topSeamRect.Y, topSeamRect.Width, topSeamRect.Height, WindowNative.SWP_NOACTIVATE | WindowNative.SWP_SHOWWINDOW);
                    state.TopSeamRect = topSeamRect;
                    state.TopSeamShown = true;
                }
            }
            else if (state.TopSeamCover != null && state.TopSeamShown)
            {
                if (state.TopSeamCover.IsHandleCreated) WindowNative.ShowWindow(state.TopSeamCover.Handle, WindowNative.SW_HIDE);
                state.TopSeamShown = false;
            }
        }
        private bool ReserveBottomSpaceForNavBarWhenMaximized(IntPtr hwnd)
        {
            if (!WindowNative.IsZoomed(hwnd)) return false;
            WindowNative.RECT wr;
            WindowNative.RECT cr;
            if (!WindowNative.GetWindowRect(hwnd, out wr) || !WindowNative.GetClientRect(hwnd, out cr)) return false;
            WindowNative.POINT origin = new WindowNative.POINT();
            if (!WindowNative.ClientToScreen(hwnd, ref origin)) return false;
            Rectangle workArea = Screen.FromHandle(hwnd).WorkingArea;
            int clientBottom = origin.Y + cr.Bottom;
            int wantedBottom = workArea.Bottom - NavBarHeight;
            int excess = clientBottom - wantedBottom;
            if (excess <= 0) return false;
            int outerWidth = wr.Right - wr.Left;
            int outerHeight = wr.Bottom - wr.Top - excess;
            if (outerWidth <= 0 || outerHeight <= 0) return false;
            return WindowNative.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, outerWidth, outerHeight,
                WindowNative.SWP_NOMOVE | WindowNative.SWP_NOZORDER | WindowNative.SWP_NOACTIVATE);
        }
        private void UpdateOverlayTimerSpeed()
        {
            if (_overlayTimer == null || _closing) return;
            // Screen capture of user drags must not wait 150ms: a quick drag to an
            // edge can begin and end inside one slow tick. Poll at 20ms whenever
            // mirror windows exist, and faster while a dock animation is running.
            int desired = (_sessions.Count > 0 || _overlays.Count > 0 || _appLaunchLoading.Count > 0 || _catalogRefreshingIds.Count > 0) ? 20 : 150;
            foreach (KeyValuePair<string, WindowOverlayState> pair in _overlays)
            {
                WindowOverlayState s = pair.Value;
                if (s.DockPhase == DockPhase.Hiding || s.DockPhase == DockPhase.Showing)
                {
                    desired = 15;
                    break;
                }
            }
            if (_overlayTimer.Interval != desired) _overlayTimer.Interval = desired;
        }
        private void PrepareAppOrientationPreference(ScrcpySession session, WindowOverlayState state)
        {
            if (session == null || state == null || session.Kind != "app" || !session.HasVideoTexture) return;
            // Each rotate button press toggles between the two aspects. Remember the
            // destination only after the video texture actually reaches that aspect.
            state.AppOrientationSaveLandscape = !(session.VideoWidth > session.VideoHeight);
            state.AppOrientationSavePending = true;
            state.AppOrientationSaveSinceTick = Environment.TickCount;
            state.AppOrientationSaveStableTicks = 0;
        }
        private void RememberAppOrientationIfSettled(ScrcpySession session, WindowOverlayState state)
        {
            if (!state.AppOrientationSavePending) return;
            if (session == null || !session.HasVideoTexture) return;
            int elapsed = unchecked(Environment.TickCount - state.AppOrientationSaveSinceTick);
            if (elapsed > 4500)
            {
                state.AppOrientationSavePending = false;
                AppLog.Write("App orientation preference not saved: target video texture did not arrive for " + session.Key);
                return;
            }
            bool landscape = session.VideoWidth > session.VideoHeight;
            if (landscape != state.AppOrientationSaveLandscape)
            {
                state.AppOrientationSaveStableTicks = 0;
                return;
            }
            state.AppOrientationSaveStableTicks++;
            if (state.AppOrientationSaveStableTicks < 4) return;
            state.AppOrientationSavePending = false;
            if (session.Kind != "app" || string.IsNullOrEmpty(session.AppPackage)) return;
            DeviceConfig dev = FindDeviceById(session.DeviceId);
            if (dev == null) return;
            bool changed = dev.SetAppLandscapePreferred(session.AppPackage, state.AppOrientationSaveLandscape);
            if (!changed)
            {
                AppLog.Write("App orientation preference already remembered for " + session.Key + " landscape=" + state.AppOrientationSaveLandscape);
                return;
            }
            bool saved = SaveConfigSafe("app-orientation");
            AppLog.Write("App orientation preference " + (saved ? "saved" : "save failed") + " for " + session.Key
                + " landscape=" + state.AppOrientationSaveLandscape + " texture=" + session.VideoWidth + "x" + session.VideoHeight);
        }
        private void RotateSessionOrientation(string key, ScrcpySession session, WindowOverlayState state)
        {
            try
            {
                IntPtr hwnd = state.Hwnd;
                if (hwnd == IntPtr.Zero || !WindowNative.IsWindow(hwnd)) return;
                int now = Environment.TickCount;
                if (unchecked(now - state.DockLastRotateTick) < 260) return;
                state.DockLastRotateTick = now;
                HashSet<string> appDisplayTokensBefore = null;
                if (session.Kind == "app")
                {
                    // Rotating the virtual display makes SurfaceFlinger recreate its
                    // display token. Remember the current scrcpy tokens first so the
                    // background resolver can find the newly created one afterwards.
                    try { appDisplayTokensBefore = QueryScrcpyVirtualDisplayIds(session.Serial); }
                    catch (Exception ex) { AppLog.Write("Query displays before rotate failed: " + ex.Message); }
                }
                bool ok;
                if (session.Kind == "app")
                {
                    // scrcpy MOD+r sends ROTATE_DEVICE to the server, which rotates
                    // this session's virtual display (not the tablet's main display).
                    ok = WindowNative.SendScrcpyAltShortcut(hwnd, 0x52, 0x13, false);
                }
                else
                {
                    // Whole-screen mirror: only rotate the desktop display locally
                    // (scrcpy MOD+Left / MOD+Right). The tablet main display and its
                    // rotation settings are never touched.
                    WindowNative.RECT r;
                    if (!WindowNative.GetWindowRect(hwnd, out r)) return;
                    int width = r.Right - r.Left;
                    int height = r.Bottom - r.Top;
                    if (width >= height)
                        ok = WindowNative.SendScrcpyAltShortcut(hwnd, 0x25, 0x4B, true);
                    else
                        ok = WindowNative.SendScrcpyAltShortcut(hwnd, 0x27, 0x4D, true);
                }
                AppLog.Write("Rotate orientation " + (ok ? "requested" : "post failed")
                    + " for " + key + " kind=" + session.Kind);
                if (ok && session.Kind == "app" && appDisplayTokensBefore != null)
                {
                    ScrcpySession rotated = session;
                    string rotatedSerial = session.Serial;
                    HashSet<string> baseline = appDisplayTokensBefore;
                    Task.Run(delegate { RefreshAppScreenshotDisplayAfterRotate(rotated, rotatedSerial, baseline); });
                }
                // Force the overlay timer to refresh the toolbar and bottom bar at
                // their new positions once scrcpy resizes.
                state.SideBarShown = false;
                state.NavShown = false;
                state.DockPointerOutside = false;
                state.DockOutsideSinceTick = 0;
            }
            catch (Exception ex)
            {
                AppLog.Write("RotateSessionOrientation failed: " + ex.ToString());
            }
        }
        private static Rectangle DockRect(WindowNative.RECT r)
        {
            return new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }
        private static int ClampDock(int value, int min, int max)
        {
            if (max < min) max = min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
        private static bool IsDockableWindow(IntPtr hwnd, Rectangle windowRect)
        {
            if (WindowNative.IsZoomed(hwnd)) return false;
            Screen screen = Screen.FromHandle(hwnd);
            Rectangle bounds = screen.Bounds;
            if (windowRect.Width >= bounds.Width - 2 && windowRect.Height >= bounds.Height - 2
                && Math.Abs(windowRect.Left - bounds.Left) <= 2
                && Math.Abs(windowRect.Top - bounds.Top) <= 2)
            {
                // scrcpy fullscreen / a borderless monitor-filling window: leave it alone.
                return false;
            }
            return windowRect.Width > 60 && windowRect.Height > 60;
        }
        private static DockEdge NearDockEdge(Rectangle windowRect, Rectangle workArea)
        {
            const int snap = 8;
            DockEdge best = DockEdge.None;
            int bestDistance = snap + 1;
            int left = Math.Abs(windowRect.Left - workArea.Left);
            if (left < bestDistance) { best = DockEdge.Left; bestDistance = left; }
            int right = Math.Abs(windowRect.Right - workArea.Right);
            if (right < bestDistance) { best = DockEdge.Right; bestDistance = right; }
            int top = Math.Abs(windowRect.Top - workArea.Top);
            if (top < bestDistance) { best = DockEdge.Top; bestDistance = top; }
            return best;
        }
        private static void RecordDockCandidate(WindowOverlayState state, IntPtr hwnd, Rectangle wr)
        {
            DockEdge candidateEdge = NearDockEdge(wr, Screen.FromHandle(hwnd).WorkingArea);
            if (candidateEdge == DockEdge.None)
            {
                state.DockCandidateValid = false;
                return;
            }
            state.DockCandidateValid = true;
            state.DockCandidateEdge = candidateEdge;
            state.DockCandidateRect = wr;
            state.DockCandidateTick = Environment.TickCount;
        }
        private static void ComputeDockRects(WindowOverlayState state)
        {
            const int strip = 3;
            Rectangle shown = state.DockShownRect;
            Rectangle work = state.DockWorkArea;
            Rectangle hidden;
            Rectangle handle;
            if (state.DockEdge == DockEdge.Left)
            {
                hidden = new Rectangle(work.Left - shown.Width - 2, shown.Top, shown.Width, shown.Height);
                handle = new Rectangle(work.Left, shown.Top, strip, shown.Height);
            }
            else if (state.DockEdge == DockEdge.Right)
            {
                hidden = new Rectangle(work.Right + 2, shown.Top, shown.Width, shown.Height);
                handle = new Rectangle(work.Right - strip, shown.Top, strip, shown.Height);
            }
            else
            {
                hidden = new Rectangle(shown.Left, work.Top - shown.Height - 2, shown.Width, shown.Height);
                handle = new Rectangle(shown.Left, work.Top, shown.Width, strip);
            }
            Rectangle clipped = Rectangle.Intersect(handle, work);
            if (clipped.Width > 0 && clipped.Height > 0) handle = clipped;
            state.DockHiddenRect = hidden;
            state.DockHandleRect = handle;
        }
        private void EnableDock(string key, ScrcpySession session, WindowOverlayState state, IntPtr hwnd,
            DockEdge edge, Rectangle candidateRect)
        {
            if (edge == DockEdge.None) return;
            Rectangle candidate = candidateRect;
            if (candidate.Width < 60 || candidate.Height < 60)
            {
                WindowNative.RECT current;
                if (!WindowNative.GetWindowRect(hwnd, out current)) return;
                candidate = DockRect(current);
            }
            Rectangle work = Screen.FromRectangle(candidate).WorkingArea;
            // Windows Aero Snap may have maximized a window dragged to the top,
            // or resized it into a half-screen split. Restore a normal window first,
            // then reapply the original (pre-snap) size captured during the drag.
            if (WindowNative.IsZoomed(hwnd))
            {
                WindowNative.ShowWindow(hwnd, WindowNative.SW_RESTORE);
            }
            int width = candidate.Width;
            int height = candidate.Height;
            int x = candidate.Left;
            int y = candidate.Top;
            if (edge == DockEdge.Left)
            {
                x = work.Left;
                y = ClampDock(y, work.Top, work.Bottom - height);
            }
            else if (edge == DockEdge.Right)
            {
                x = work.Right - width;
                y = ClampDock(y, work.Top, work.Bottom - height);
            }
            else
            {
                y = work.Top;
                x = ClampDock(x, work.Left, work.Right - width);
            }
            state.DockEdge = edge;
            state.DockWorkArea = work;
            state.DockShownRect = new Rectangle(x, y, width, height);
            ComputeDockRects(state);
            state.DockPhase = DockPhase.Shown;
            state.DockPointerOutside = false;
            state.DockOutsideSinceTick = 0;
            HideDockHandle(state);
            WindowNative.SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height,
                WindowNative.SWP_NOZORDER | WindowNative.SWP_NOACTIVATE);
            AppLog.Write("Edge auto-hide docked: " + key + " edge=" + edge + " rect="
                + x + "," + y + "," + width + "," + height);
        }
        private void RefreshDockGeometry(WindowOverlayState state, IntPtr hwnd, Rectangle current)
        {
            Rectangle work = state.DockWorkArea;
            int width = current.Width;
            int height = current.Height;
            int x = current.Left;
            int y = current.Top;
            if (state.DockEdge == DockEdge.Left)
            {
                x = work.Left;
                y = ClampDock(y, work.Top, work.Bottom - height);
            }
            else if (state.DockEdge == DockEdge.Right)
            {
                x = work.Right - width;
                y = ClampDock(y, work.Top, work.Bottom - height);
            }
            else
            {
                y = work.Top;
                x = ClampDock(x, work.Left, work.Right - width);
            }
            state.DockShownRect = new Rectangle(x, y, width, height);
            ComputeDockRects(state);
            WindowNative.SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height,
                WindowNative.SWP_NOZORDER | WindowNative.SWP_NOACTIVATE);
        }
        private void ClearDock(string key, WindowOverlayState state, IntPtr hwnd)
        {
            bool wasDocked = state.DockEdge != DockEdge.None;
            HideDockHandle(state);
            state.DockEdge = DockEdge.None;
            state.DockPhase = DockPhase.Normal;
            state.DockPointerOutside = false;
            state.DockOutsideSinceTick = 0;
            state.DockCandidateValid = false;
            state.DockShownRect = Rectangle.Empty;
            state.DockHiddenRect = Rectangle.Empty;
            state.DockHandleRect = Rectangle.Empty;
            state.DockWorkArea = Rectangle.Empty;
            if (wasDocked) AppLog.Write("Edge auto-hide cancelled for " + key);
        }
        private void EnsureDockHandle(WindowOverlayState state, IntPtr hwnd)
        {
            if (state.DockHandle != null && !state.DockHandle.IsDisposed) return;
            DockHandleForm handle = new DockHandleForm();
            handle.Show();
            WindowNative.SetWindowLongPtr(handle.Handle, WindowNative.GWLP_HWNDPARENT, hwnd);
            WindowNative.ShowWindow(handle.Handle, WindowNative.SW_HIDE);
            state.DockHandle = handle;
            state.DockHandleShown = false;
        }
        private void ShowDockHandle(WindowOverlayState state, IntPtr hwnd)
        {
            EnsureDockHandle(state, hwnd);
            if (state.DockHandle == null) return;
            Rectangle r = state.DockHandleRect;
            if (r.Width <= 0 || r.Height <= 0) return;
            WindowNative.SetWindowPos(state.DockHandle.Handle, hwnd, r.X, r.Y, r.Width, r.Height,
                WindowNative.SWP_NOACTIVATE | WindowNative.SWP_SHOWWINDOW);
            state.DockHandleShown = true;
        }
        private void HideDockHandle(WindowOverlayState state)
        {
            if (state.DockHandle != null && state.DockHandleShown)
            {
                if (state.DockHandle.IsHandleCreated)
                    WindowNative.ShowWindow(state.DockHandle.Handle, WindowNative.SW_HIDE);
                state.DockHandleShown = false;
            }
        }
        private void StartDockAnimation(WindowOverlayState state, IntPtr hwnd, bool hide)
        {
            WindowNative.RECT current;
            if (!WindowNative.GetWindowRect(hwnd, out current)) return;
            state.DockAnimFrom = DockRect(current);
            state.DockAnimTo = hide ? state.DockHiddenRect : state.DockShownRect;
            state.DockAnimStartTick = Environment.TickCount;
            state.DockPhase = hide ? DockPhase.Hiding : DockPhase.Showing;
            state.DockPointerOutside = false;
            state.DockOutsideSinceTick = 0;
            HideDockHandle(state);
        }
        private bool UpdateWindowDocking(string key, ScrcpySession session, WindowOverlayState state, IntPtr hwnd)
        {
            WindowNative.RECT wrNative;
            if (!WindowNative.GetWindowRect(hwnd, out wrNative))
            {
                HideDockHandle(state);
                return false;
            }
            Rectangle wr = DockRect(wrNative);
            bool leftDown = WindowNative.IsLeftButtonDown();
            bool wasDown = state.DockPrevLeftDown;
            Point cursor = WindowNative.GetCursorPosition();
            bool enabledNow = false;
            bool normalOrShown = state.DockPhase == DockPhase.Normal || state.DockPhase == DockPhase.Shown;
            if (leftDown && !wasDown)
            {
                state.DockPressCursor = cursor;
                state.DockPointerMoved = false;
                // Compare against the last idle rect, not the rect of this first
                // down sample: the user may already have moved the window before
                // the timer first saw the pressed button.
                Rectangle baseline = (state.DockEdge == DockEdge.None
                    && state.DockPhase == DockPhase.Normal
                    && state.DockIdleRect.Width > 0) ? state.DockIdleRect : wr;
                state.DockPressRect = baseline;
                state.DockDragMoved = !wr.Equals(baseline);
                state.DockCandidateValid = false;
                state.DockCandidateTick = 0;
                if (state.DockDragMoved && normalOrShown && IsDockableWindow(hwnd, wr))
                    RecordDockCandidate(state, hwnd, wr);
            }
            if (leftDown && wasDown)
            {
                if (!state.DockPointerMoved
                    && Math.Abs(cursor.X - state.DockPressCursor.X) + Math.Abs(cursor.Y - state.DockPressCursor.Y) >= 8)
                {
                    state.DockPointerMoved = true;
                }
                if (normalOrShown)
                {
                    if (!state.DockDragMoved && !wr.Equals(state.DockPressRect))
                        state.DockDragMoved = true;
                    if (state.DockDragMoved && IsDockableWindow(hwnd, wr))
                        RecordDockCandidate(state, hwnd, wr);
                }
            }
            else if (!leftDown && wasDown)
            {
                // Catch pointer travel during the final tick before release as well.
                if (!state.DockPointerMoved
                    && Math.Abs(cursor.X - state.DockPressCursor.X) + Math.Abs(cursor.Y - state.DockPressCursor.Y) >= 8)
                {
                    state.DockPointerMoved = true;
                }
                // Also catch movement which happened between the last down sample
                // and this release sample.
                if (state.DockEdge == DockEdge.None && state.DockPhase == DockPhase.Normal
                    && state.DockIdleRect.Width > 0 && !wr.Equals(state.DockIdleRect))
                    state.DockDragMoved = true;
                if (state.DockDragMoved && state.DockPointerMoved && normalOrShown)
                {
                    bool did = false;
                    if (state.DockCandidateValid
                        && unchecked(Environment.TickCount - state.DockCandidateTick) < 1200)
                    {
                        EnableDock(key, session, state, hwnd, state.DockCandidateEdge, state.DockCandidateRect);
                        did = true;
                    }
                    else if (IsDockableWindow(hwnd, wr))
                    {
                        // Fallback when a fast drop was not observed during the drag.
                        DockEdge fallback = NearDockEdge(wr, Screen.FromHandle(hwnd).WorkingArea);
                        if (fallback != DockEdge.None)
                        {
                            EnableDock(key, session, state, hwnd, fallback, wr);
                            did = true;
                        }
                    }
                    if (!did && WindowNative.IsZoomed(hwnd) && state.DockPointerMoved
                        && state.DockIdleRect.Width > 60 && state.DockIdleRect.Height > 60)
                    {
                        // The whole drag and Aero Snap maximizing happened between
                        // two samples: recover the pre-drag rect and dock at the top.
                        // Require real pointer travel: a plain click on the native
                        // Maximize button (or double-clicking the title bar) also makes
                        // the window zoomed, but must stay a normal maximize.
                        EnableDock(key, session, state, hwnd, DockEdge.Top, state.DockIdleRect);
                        did = true;
                    }
                    if (did) enabledNow = true;
                    else if (state.DockEdge != DockEdge.None)
                        ClearDock(key, state, hwnd);
                }
                state.DockDragMoved = false;
                state.DockCandidateValid = false;
                state.DockPressRect = Rectangle.Empty;
                state.DockPointerMoved = false;
                state.DockPressCursor = Point.Empty;
            }
            else if (!leftDown && !wasDown)
            {
                // Idle fallback: catch a quick move that completed between two
                // samples (no down sample was seen at all).  If the window went
                // from its previous idle position to a screen edge, dock it now.
                if (state.DockPhase == DockPhase.Normal && state.DockEdge == DockEdge.None)
                {
                    bool moved = state.DockIdleRect.Width > 0 && !wr.Equals(state.DockIdleRect);
                    if (moved && IsDockableWindow(hwnd, wr))
                    {
                        DockEdge fallback = NearDockEdge(wr, Screen.FromHandle(hwnd).WorkingArea);
                        if (fallback != DockEdge.None)
                        {
                            EnableDock(key, session, state, hwnd, fallback, wr);
                            enabledNow = true;
                        }
                    }
                }
            }
            state.DockPrevLeftDown = leftDown;
            if (enabledNow && WindowNative.GetWindowRect(hwnd, out wrNative))
                wr = DockRect(wrNative);
            if (state.DockEdge == DockEdge.None)
            {
                HideDockHandle(state);
                if (state.DockPhase != DockPhase.Normal) state.DockPhase = DockPhase.Normal;
                if (!leftDown) state.DockIdleRect = wr;
                return false;
            }
            if (state.DockPhase == DockPhase.Hiding || state.DockPhase == DockPhase.Showing)
            {
                const int duration = 160;
                double t = unchecked(Environment.TickCount - state.DockAnimStartTick) / (double)duration;
                if (t < 0.0) t = 0.0;
                if (t > 1.0) t = 1.0;
                double eased = t * t * (3.0 - 2.0 * t);
                int x = state.DockAnimFrom.X
                    + (int)Math.Round((state.DockAnimTo.X - state.DockAnimFrom.X) * eased);
                int y = state.DockAnimFrom.Y
                    + (int)Math.Round((state.DockAnimTo.Y - state.DockAnimFrom.Y) * eased);
                if (t >= 1.0)
                {
                    x = state.DockAnimTo.X;
                    y = state.DockAnimTo.Y;
                }
                WindowNative.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0,
                    WindowNative.SWP_NOSIZE | WindowNative.SWP_NOZORDER | WindowNative.SWP_NOACTIVATE);
                if (t >= 1.0)
                {
                    if (state.DockPhase == DockPhase.Hiding)
                    {
                        state.DockPhase = DockPhase.Hidden;
                        state.DockHideForeground = WindowNative.GetForegroundWindow() == hwnd;
                        ShowDockHandle(state, hwnd);
                    }
                    else
                    {
                        state.DockPhase = DockPhase.Shown;
                        state.DockPointerOutside = false;
                        state.DockOutsideSinceTick = 0;
                    }
                }
                return true;
            }
            if (state.DockPhase == DockPhase.Hidden)
            {
                ShowDockHandle(state, hwnd);
                bool foreground = WindowNative.GetForegroundWindow() == hwnd;
                // Only a *new* foreground activation brings a hidden window back.
                // If it was already foreground when it hid (mouse simply left the
                // window without clicking elsewhere), do not re-show it at once.
                bool reveal = foreground && !state.DockHideForeground;
                if (!foreground) state.DockHideForeground = false;
                if (!reveal && state.DockHandleRect.Contains(cursor))
                {
                    WindowNative.POINT point = new WindowNative.POINT();
                    point.X = cursor.X;
                    point.Y = cursor.Y;
                    IntPtr hit = WindowNative.WindowFromPoint(point);
                    if ((state.DockHandle != null && hit == state.DockHandle.Handle) || hit == hwnd)
                        reveal = true;
                }
                if (reveal) StartDockAnimation(state, hwnd, false);
                return true;
            }
            // DockPhase.Shown: the window is visible and flush with the edge.
            if (!leftDown && WindowNative.IsZoomed(hwnd))
            {
                ClearDock(key, state, hwnd);
                return false;
            }
            if (!leftDown && !IsDockableWindow(hwnd, wr))
            {
                ClearDock(key, state, hwnd);
                return false;
            }
            if (!leftDown
                && (wr.Width != state.DockShownRect.Width || wr.Height != state.DockShownRect.Height))
            {
                // Orientation switch or a resize by the OS: keep the window docked
                // at the same edge using its new client size.
                RefreshDockGeometry(state, hwnd, wr);
                state.DockPointerOutside = false;
                state.DockOutsideSinceTick = 0;
                if (WindowNative.GetWindowRect(hwnd, out wrNative)) wr = DockRect(wrNative);
            }
            else if (!leftDown
                && (wr.Left != state.DockShownRect.Left || wr.Top != state.DockShownRect.Top))
            {
                ClearDock(key, state, hwnd);
                return false;
            }
            bool inside = wr.Contains(cursor)
                || (state.NavShown && state.NavRect.Contains(cursor));
            if (inside || leftDown)
            {
                state.DockPointerOutside = false;
                state.DockOutsideSinceTick = 0;
            }
            else if (!state.DockPointerOutside)
            {
                state.DockPointerOutside = true;
                state.DockOutsideSinceTick = Environment.TickCount;
            }
            else if (unchecked(Environment.TickCount - state.DockOutsideSinceTick) >= 650)
            {
                StartDockAnimation(state, hwnd, true);
                return true;
            }
            return false;
        }
        private static bool IsFullscreenMirrorWindow(IntPtr hwnd, Rectangle windowRect)
        {
            if (windowRect.Width <= 0 || windowRect.Height <= 0) return false;
            Rectangle bounds = Screen.FromHandle(hwnd).Bounds;
            if (windowRect.Left > bounds.Left || windowRect.Top > bounds.Top
                || windowRect.Right < bounds.Right || windowRect.Bottom < bounds.Bottom)
                return false;
            return WindowNative.IsBorderlessWindow(hwnd);
        }
        private void EnterFullscreenMirror(string key, WindowOverlayState state, IntPtr hwnd)
        {
            try
            {
                if (state.DockEdge != DockEdge.None) ClearDock(key, state, hwnd);
                // SDL clears WS_EX_TOPMOST when it enters fullscreen, so use the
                // topmost state remembered from the last normal/maximized tick.
                state.FullscreenWasTopmost = state.LastKnownTopMost;
                state.FullscreenActive = true;
                state.FullscreenRestoreUntilTick = 0;
                state.FullscreenRestoreTopMost = state.FullscreenWasTopmost;
                state.DockIdleRect = Rectangle.Empty;
                state.DockDragMoved = false;
                state.DockCandidateValid = false;
                state.DockPressRect = Rectangle.Empty;
                HideOverlayForms(state);
                HideDockHandle(state);
                WindowNative.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0,
                    WindowNative.SWP_NOMOVE | WindowNative.SWP_NOSIZE | WindowNative.SWP_NOACTIVATE);
                _fullscreenHwnd = hwnd;
                _fullscreenKey = key;
                _fullscreenEscapeHeld = false;
                AppLog.Write("Fullscreen entered for " + key + " wasTopmost=" + state.FullscreenWasTopmost);
            }
            catch (Exception ex)
            {
                AppLog.Write("EnterFullscreenMirror failed: " + ex.Message);
            }
        }
        private void ExitFullscreenMirror(string key, WindowOverlayState state, IntPtr hwnd)
        {
            try
            {
                state.FullscreenActive = false;
                bool wantTopMost = state.FullscreenWasTopmost;
                state.FullscreenWasTopmost = false;
                state.LastKnownTopMost = wantTopMost;
                state.FullscreenRestoreTopMost = wantTopMost;
                state.FullscreenRestoreUntilTick = unchecked(Environment.TickCount + 800);
                if (WindowNative.IsWindowTopMost(hwnd) != wantTopMost)
                {
                    WindowNative.SetWindowPos(hwnd, new IntPtr(wantTopMost ? -1 : -2), 0, 0, 0, 0,
                        WindowNative.SWP_NOMOVE | WindowNative.SWP_NOSIZE
                        | WindowNative.SWP_NOACTIVATE | WindowNative.SWP_SHOWWINDOW);
                }
                if (_fullscreenHwnd == hwnd)
                {
                    _fullscreenHwnd = IntPtr.Zero;
                    _fullscreenKey = "";
                    _fullscreenEscapeHeld = false;
                }
                state.DockIdleRect = Rectangle.Empty;
                state.DockPrevLeftDown = WindowNative.IsLeftButtonDown();
                state.DockDragMoved = false;
                state.DockCandidateValid = false;
                state.DockPressRect = Rectangle.Empty;
                HideOverlayForms(state);
                HideDockHandle(state);
                AppLog.Write("Fullscreen exited for " + key + " topmost=" + wantTopMost);
            }
            catch (Exception ex)
            {
                AppLog.Write("ExitFullscreenMirror failed: " + ex.Message);
            }
        }
        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && _fullscreenHwnd != IntPtr.Zero)
                {
                    int msg = wParam.ToInt32();
                    bool down = msg == (int)WindowNative.WM_KEYDOWN || msg == (int)WindowNative.WM_SYSKEYDOWN;
                    bool up = msg == (int)WindowNative.WM_KEYUP || msg == (int)WindowNative.WM_SYSKEYUP;
                    if (down || up)
                    {
                        WindowNative.KBDLLHOOKSTRUCT key = (WindowNative.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                            lParam, typeof(WindowNative.KBDLLHOOKSTRUCT));
                        if (key.vkCode == (uint)WindowNative.VK_ESCAPE)
                        {
                            if (WindowNative.GetForegroundWindow() == _fullscreenHwnd)
                            {
                                if (down)
                                {
                                    if (!_fullscreenEscapeHeld)
                                    {
                                        _fullscreenEscapeHeld = true;
                                        IntPtr target = _fullscreenHwnd;
                                        string keyName = _fullscreenKey;
                                        AppLog.Write("Fullscreen Esc exit requested for " + keyName);
                                        WindowNative.SendScrcpyF11(target);
                                    }
                                    return new IntPtr(1);
                                }
                                if (up)
                                {
                                    _fullscreenEscapeHeld = false;
                                    return new IntPtr(1);
                                }
                            }
                            else if (up)
                            {
                                _fullscreenEscapeHeld = false;
                            }
                        }
                    }
                }
            }
            catch { }
            return WindowNative.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }
        private void EnsureAppWindowIdentity(ScrcpySession session, WindowOverlayState state, IntPtr hwnd)
        {
            try
            {
                string wanted = session.AppLabel ?? "";
                if (wanted.Length > 0)
                {
                    StringBuilder current = new StringBuilder(512);
                    WindowNative.GetWindowText(hwnd, current, current.Capacity);
                    if (!string.Equals(current.ToString(), wanted, StringComparison.Ordinal))
                    {
                        WindowNative.SetWindowText(hwnd, wanted);
                    }
                }
                if (!state.IconApplied && !string.IsNullOrEmpty(session.AppIconFile))
                {
                    IntPtr small = WindowCapture.CreateIconHandle(session.AppIconFile, 32);
                    IntPtr big = WindowCapture.CreateIconHandle(session.AppIconFile, 64);
                    if (small != IntPtr.Zero) WindowNative.SendMessage(hwnd, WindowNative.WM_SETICON, new IntPtr(0), small);
                    if (big != IntPtr.Zero) WindowNative.SendMessage(hwnd, WindowNative.WM_SETICON, new IntPtr(1), big);
                    state.SmallIcon = small;
                    state.BigIcon = big;
                    state.IconApplied = small != IntPtr.Zero || big != IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("EnsureAppWindowIdentity failed: " + ex.Message);
            }
        }
        private static IntPtr CreateHiconFromStream(System.IO.Stream stream, int size)
        {
            using (Image source = Image.FromStream(stream))
            using (Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(source, new Rectangle(0, 0, size, size));
                return bitmap.GetHicon();
            }
        }
        private void EnsureWholeWindowIdentity(WindowOverlayState state, IntPtr hwnd)
        {
            try
            {
                if (state.IconApplied || hwnd == IntPtr.Zero || !WindowNative.IsWindow(hwnd)) return;
                IntPtr small = IntPtr.Zero, big = IntPtr.Zero;
                System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (System.IO.Stream s1 = asm.GetManifestResourceStream("ScrcpyWholeMirror.png"))
                {
                    if (s1 != null) small = CreateHiconFromStream(s1, 32);
                }
                using (System.IO.Stream s2 = asm.GetManifestResourceStream("ScrcpyWholeMirror.png"))
                {
                    if (s2 != null) big = CreateHiconFromStream(s2, 64);
                }
                if (small != IntPtr.Zero) WindowNative.SendMessage(hwnd, WindowNative.WM_SETICON, new IntPtr(0), small);
                if (big != IntPtr.Zero) WindowNative.SendMessage(hwnd, WindowNative.WM_SETICON, new IntPtr(1), big);
                state.SmallIcon = small;
                state.BigIcon = big;
                state.IconApplied = small != IntPtr.Zero || big != IntPtr.Zero;
            }
            catch (Exception ex)
            {
                AppLog.Write("EnsureWholeWindowIdentity failed: " + ex.Message);
            }
        }
        private void ToggleTopMost(string key, ScrcpySession session, WindowOverlayState state)
        {
            try
            {
                if (state.Hwnd == IntPtr.Zero || !WindowNative.IsWindow(state.Hwnd)) return;
                bool wasTopMost = WindowNative.IsWindowTopMost(state.Hwnd);
                IntPtr insertAfter = wasTopMost ? new IntPtr(-2) : new IntPtr(-1);
                WindowNative.SetWindowPos(state.Hwnd, insertAfter, 0, 0, 0, 0, WindowNative.SWP_NOMOVE | WindowNative.SWP_NOSIZE | WindowNative.SWP_NOACTIVATE);
                bool nowTopMost = WindowNative.IsWindowTopMost(state.Hwnd);
                if (state.SideBar != null) state.SideBar.PinActive = nowTopMost;
                state.LastKnownTopMost = nowTopMost;
                state.FullscreenRestoreUntilTick = 0;
                AppLog.Write("Always-on-top " + (nowTopMost ? "ON" : "OFF") + " for " + key);
                state.SideBarShown = false;
                state.NavShown = false;
                if (!_closing) UpdateScrcpyOverlays();
            }
            catch (Exception ex)
            {
                AppLog.Write("ToggleTopMost failed: " + ex.ToString());
            }
        }
        private void HideOverlayForms(WindowOverlayState state)
        {
            if (state.SideBar != null && state.SideBarShown)
            {
                if (state.SideBar.IsHandleCreated) WindowNative.ShowWindow(state.SideBar.Handle, WindowNative.SW_HIDE);
                state.SideBarShown = false;
            }
            if (state.NavBar != null && state.NavShown)
            {
                if (state.NavBar.IsHandleCreated) WindowNative.ShowWindow(state.NavBar.Handle, WindowNative.SW_HIDE);
                state.NavShown = false;
            }
            if (state.TopSeamCover != null && state.TopSeamShown)
            {
                if (state.TopSeamCover.IsHandleCreated) WindowNative.ShowWindow(state.TopSeamCover.Handle, WindowNative.SW_HIDE);
                state.TopSeamShown = false;
            }
        }
        private void ResetOverlayForms(WindowOverlayState state)
        {
            if (state.TopSeamCover != null)
            {
                try { if (state.TopSeamCover.IsHandleCreated) state.TopSeamCover.Close(); } catch { }
                try { state.TopSeamCover.Dispose(); } catch { }
                state.TopSeamCover = null;
            }
            if (state.SideBar != null)
            {
                try { if (state.SideBar.IsHandleCreated) state.SideBar.Close(); } catch { }
                try { state.SideBar.Dispose(); } catch { }
                state.SideBar = null;
            }
            if (state.NavBar != null)
            {
                try { if (state.NavBar.IsHandleCreated) state.NavBar.Close(); } catch { }
                try { state.NavBar.Dispose(); } catch { }
                state.NavBar = null;
            }
            if (state.SmallIcon != IntPtr.Zero)
            {
                try { WindowNative.DestroyIcon(state.SmallIcon); } catch { }
                state.SmallIcon = IntPtr.Zero;
            }
            if (state.BigIcon != IntPtr.Zero)
            {
                try { WindowNative.DestroyIcon(state.BigIcon); } catch { }
                state.BigIcon = IntPtr.Zero;
            }
            state.IconApplied = false;
            state.TitleBarThemeApplied = false;
            state.TitleBarThemeDark = false;
            state.SideBarShown = false;
            state.NavShown = false;
            state.TopSeamShown = false;
            state.SideBarRect = Rectangle.Empty;
            state.NavRect = Rectangle.Empty;
            state.TopSeamRect = Rectangle.Empty;
            HideDockHandle(state);
            if (state.DockHandle != null)
            {
                try { if (state.DockHandle.IsHandleCreated) state.DockHandle.Close(); } catch { }
                try { state.DockHandle.Dispose(); } catch { }
                state.DockHandle = null;
            }
            state.DockHandleShown = false;
            state.DockEdge = DockEdge.None;
            state.DockPhase = DockPhase.Normal;
            state.DockShownRect = Rectangle.Empty;
            state.DockHiddenRect = Rectangle.Empty;
            state.DockWorkArea = Rectangle.Empty;
            state.DockHandleRect = Rectangle.Empty;
            state.DockAnimFrom = Rectangle.Empty;
            state.DockAnimTo = Rectangle.Empty;
            state.DockAnimStartTick = 0;
            state.DockPrevLeftDown = false;
            state.DockDragMoved = false;
            state.DockCandidateValid = false;
            state.DockPointerOutside = false;
            state.DockOutsideSinceTick = 0;
            state.DockPressRect = Rectangle.Empty;
            state.DockIdleRect = Rectangle.Empty;
            state.DockHideForeground = false;
            state.DockLastRotateTick = 0;
            state.FullscreenActive = false;
            state.FullscreenWasTopmost = false;
            state.LastKnownTopMost = false;
            state.FullscreenRestoreTopMost = false;
            state.FullscreenRestoreUntilTick = 0;
            if (_fullscreenHwnd == state.Hwnd)
            {
                _fullscreenHwnd = IntPtr.Zero;
                _fullscreenKey = "";
                _fullscreenEscapeHeld = false;
            }
        }
        private void DisposeSessionOverlays(string key)
        {
            WindowOverlayState state;
            if (_overlays.TryGetValue(key, out state))
            {
                _overlays.Remove(key);
                ResetOverlayForms(state);
            }
        }
        private void DisposeAllOverlays()
        {
            List<string> keys = new List<string>(_overlays.Keys);
            foreach (string key in keys) DisposeSessionOverlays(key);
        }
        private void DisposeToast()
        {
            if (_toast != null)
            {
                try { _toast.Close(); } catch { }
                try { _toast.Dispose(); } catch { }
                _toast = null;
            }
        }
        private async void BeginScreenshot(string key, ScrcpySession session, WindowOverlayState state)
        {
            ScrcpySession current;
            WindowOverlayState live;
            if (_closing) return;
            if (!_sessions.TryGetValue(key, out current) || !object.ReferenceEquals(current, session)) return;
            if (!_overlays.TryGetValue(key, out live) || !object.ReferenceEquals(live, state)) return;
            if (state.ScreenshotBusy) return;
            if (state.Hwnd == IntPtr.Zero || !WindowNative.IsWindow(state.Hwnd)) return;
            state.ScreenshotBusy = true;
            try
            {
                IntPtr hwnd = state.Hwnd;
                if (!WindowNative.IsWindow(hwnd)) throw new InvalidOperationException("投屏窗口已经关闭。");
                string label = BuildRemoteScreenshotLabel(GetScreenshotLabel(session));
                string remotePath = await Task.Run(delegate { return SaveTabletScreenshot(session, label); });
                if (_closing || IsDisposed) return;
                SetStatus("截图已保存到设备：" + remotePath);
                Rectangle clientRect = WindowCapture.GetClientScreenRect(hwnd);
                if (clientRect.Width > 0 && clientRect.Height > 0)
                {
                    int bottom = clientRect.Bottom - 14;
                    if (_toast == null || _toast.IsDisposed)
                    {
                        _toast = new ToastForm();
                        _toast.ApplyTheme(_config.NightMode);
                    }
                    _toast.ShowToast("截图已保存到设备 · " + Path.GetFileName(remotePath), clientRect.Left + clientRect.Width / 2, bottom, hwnd);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Tablet screenshot failed: " + ex.ToString());
                try { MessageBox.Show(this, "设备截图保存失败：\r\n" + ex.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
            }
            finally
            {
                state.ScreenshotBusy = false;
                if (!_closing) UpdateScrcpyOverlays();
            }
        }
        private static string BuildRemoteScreenshotLabel(string name)
        {
            StringBuilder builder = new StringBuilder();
            foreach (char c in (name ?? ""))
            {
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
                {
                    builder.Append(c);
                }
            }
            string clean = builder.ToString().Trim('_');
            if (clean.Length > 32) clean = clean.Substring(0, 32).Trim('_');
            if (clean.Length == 0) clean = "App";
            return clean;
        }
        private string SaveTabletScreenshot(ScrcpySession session, string label)
        {
            const string remoteDir = "/sdcard/Pictures/Screenshots";
            string serial = session.Serial;
            string displayId = session.Kind == "app" ? session.ScreenshotDisplayId : "";
            if (session.Kind == "app" && string.IsNullOrEmpty(displayId))
            {
                for (int i = 0; i < 20 && string.IsNullOrEmpty(session.ScreenshotDisplayId); i++) System.Threading.Thread.Sleep(150);
                displayId = session.ScreenshotDisplayId;
            }
            if (session.Kind == "app" && string.IsNullOrEmpty(displayId))
            {
                throw new InvalidOperationException("尚未识别到该应用的虚拟显示屏，请稍后重试。");
            }
            string adbPrefix = "-s " + AdbService.Quote(serial) + " shell ";
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string fileName = "LinkMirror_" + label + "_" + stamp + ".png";
            string remotePath = remoteDir + "/" + fileName;
            ProcessResult mkdir = ProcessRunner.Run(RuntimeManager.AdbExe, adbPrefix + "mkdir -p " + remoteDir, 4000, RuntimeManager.RuntimeDir);
            if (mkdir.TimedOut || mkdir.ExitCode != 0)
            {
                throw new InvalidOperationException("无法访问设备截图目录：" + AdbResultText(mkdir));
            }
            string captureArgs = adbPrefix + "screencap -p" + (displayId.Length > 0 ? " -d " + displayId : "") + " " + remotePath;
            ProcessResult capture = ProcessRunner.Run(RuntimeManager.AdbExe, captureArgs, 12000, RuntimeManager.RuntimeDir);
            if ((capture.TimedOut || capture.ExitCode != 0) && session.Kind == "app")
            {
                // A display orientation change recreates the SurfaceFlinger token.
                // Wait briefly for the background resolver, then retry once with the
                // refreshed token instead of showing a stale-display error.
                string refreshed = displayId;
                for (int i = 0; i < 20; i++)
                {
                    string latest = session.ScreenshotDisplayId;
                    if (!string.IsNullOrEmpty(latest) && latest != displayId)
                    {
                        refreshed = latest;
                        break;
                    }
                    System.Threading.Thread.Sleep(150);
                }
                if (refreshed != displayId)
                {
                    displayId = refreshed;
                    captureArgs = adbPrefix + "screencap -p -d " + displayId + " " + remotePath;
                    capture = ProcessRunner.Run(RuntimeManager.AdbExe, captureArgs, 12000, RuntimeManager.RuntimeDir);
                }
            }
            if (capture.TimedOut || capture.ExitCode != 0)
            {
                throw new InvalidOperationException("设备截图失败：" + AdbResultText(capture));
            }
            ProcessResult fileCheck = ProcessRunner.Run(RuntimeManager.AdbExe, adbPrefix + "test -s " + remotePath, 4000, RuntimeManager.RuntimeDir);
            if (fileCheck.ExitCode != 0)
            {
                throw new InvalidOperationException("设备截图文件没有生成或为空。");
            }
            string scanArgs = adbPrefix + "am broadcast -a android.intent.action.MEDIA_SCANNER_SCAN_FILE -d file://" + remotePath;
            ProcessResult scan = ProcessRunner.Run(RuntimeManager.AdbExe, scanArgs, 5000, RuntimeManager.RuntimeDir);
            AppLog.Write("Tablet screenshot saved: " + remotePath + " (display=" + (displayId.Length > 0 ? displayId : "primary") + ", scan exit=" + scan.ExitCode + ")");
            return remotePath;
        }
        private string GetScreenshotLabel(ScrcpySession session)
        {
            if (session.Kind == "app")
            {
                if (!string.IsNullOrEmpty(session.AppLabel)) return session.AppLabel;
                if (!string.IsNullOrEmpty(session.AppPackage)) return session.AppPackage;
                return "应用";
            }
            DeviceConfig dev = FindDeviceById(session.DeviceId);
            if (dev != null) return dev.GetDisplayName();
            return session.Serial;
        }
        private void HandleNavAction(string key, NavAction action)
        {
            ScrcpySession session;
            if (!_sessions.TryGetValue(key, out session)) return;
            if (session.Kind == "app" && action != NavAction.Back) return;
            string keyCode = action == NavAction.Back ? "KEYCODE_BACK" : (action == NavAction.Home ? "KEYCODE_HOME" : "KEYCODE_APP_SWITCH");
            string serial = session.Serial;
            if (session.Kind == "app")
            {
                string displayId = session.LogicalDisplayId;
                if (string.IsNullOrEmpty(displayId))
                {
                    AppLog.Write("App back ignored: logical display unknown for " + key);
                    return;
                }
                Task.Run(delegate { HandleAppBack(session, key, serial, displayId); });
                return;
            }
            Task.Run(delegate
            {
                try
                {
                    string args = "-s " + AdbService.Quote(serial) + " shell input -d 0 keyevent " + keyCode;
                    ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe, args, 5000, RuntimeManager.RuntimeDir);
                    string output = ((result.Output ?? "") + " " + (result.Error ?? "")).Trim();
                    AppLog.Write("Nav " + keyCode + " (" + serial + "): exit=" + result.ExitCode + (output.Length > 0 ? " out=" + output : ""));
                }
                catch (Exception ex)
                {
                    AppLog.Write("Nav action failed: " + ex.ToString());
                }
            });
        }
        private void HandleAppBack(ScrcpySession session, string key, string serial, string displayId)
        {
            try
            {
                string adbPrefix = "-s " + AdbService.Quote(serial) + " shell ";
                ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe, adbPrefix + "input -d " + displayId + " keyevent KEYCODE_BACK", 5000, RuntimeManager.RuntimeDir);
                string output = ((result.Output ?? "") + " " + (result.Error ?? "")).Trim();
                AppLog.Write("App back " + session.AppPackage + " (display=" + displayId + "): exit=" + result.ExitCode + (output.Length > 0 ? " out=" + output : ""));
                if (result.TimedOut || result.ExitCode != 0) return;
                string homePackage = QueryHomePackage(serial);
                if (homePackage.Length == 0)
                {
                    AppLog.Write("App back check: could not resolve HOME package for " + serial);
                }
                int emptyCount = 0;
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    System.Threading.Thread.Sleep(160);
                    string topPackage = QueryTopResumedPackage(serial, displayId);
                    if (topPackage.Length > 0 && homePackage.Length > 0 && string.Equals(topPackage, homePackage, StringComparison.OrdinalIgnoreCase))
                    {
                        AppLog.Write("App back reached home (" + topPackage + "); closing app mirror " + key);
                        CloseAppMirrorFromBack(key, session);
                        return;
                    }
                    if (topPackage.Length == 0)
                    {
                        // With --no-vd-system-decorations the virtual display has no launcher:
                        // at the app's root level Back simply leaves the display with no activity.
                        emptyCount++;
                        if (emptyCount >= 3)
                        {
                            AppLog.Write("App back left the app display with no resumed activity; closing app mirror " + key);
                            CloseAppMirrorFromBack(key, session);
                            return;
                        }
                    }
                    else
                    {
                        emptyCount = 0;
                    }
                }
                string finalTop = QueryTopResumedPackage(serial, displayId);
                AppLog.Write("App back stayed inside app/session: display=" + displayId + " top=" + finalTop + " home=" + homePackage);
            }
            catch (Exception ex)
            {
                AppLog.Write("App back failed: " + ex.ToString());
            }
        }
        private static string QueryHomePackage(string serial)
        {
            try
            {
                string args = "-s " + AdbService.Quote(serial) + " shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME";
                ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe, args, 4000, RuntimeManager.RuntimeDir);
                if (result.ExitCode != 0) return "";
                string[] lines = (result.Output ?? "").Replace("\r", "").Split('\n');
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string line = lines[i].Trim();
                    int slash = line.IndexOf('/');
                    if (slash <= 0) continue;
                    string package = line.Substring(0, slash).Trim();
                    if (package.Length > 0 && package.IndexOf(' ') < 0) return package;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("QueryHomePackage failed: " + ex.Message);
            }
            return "";
        }
        private static string QueryTopResumedPackage(string serial, string displayId)
        {
            try
            {
                string args = "-s " + AdbService.Quote(serial) + " shell dumpsys activity activities";
                ProcessResult result = ProcessRunner.Run(RuntimeManager.AdbExe, args, 5000, RuntimeManager.RuntimeDir);
                if (result.ExitCode != 0) return "";
                string prefix = "Display #" + displayId + " ";
                bool inDisplay = false;
                foreach (string raw in (result.Output ?? "").Replace("\r", "").Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("Display #", StringComparison.Ordinal))
                    {
                        inDisplay = line.StartsWith(prefix, StringComparison.Ordinal);
                        continue;
                    }
                    if (!inDisplay || !line.StartsWith("topResumedActivity=", StringComparison.Ordinal)) continue;
                    foreach (string token in line.Split(new char[] { ' ', '{', '}' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int slash = token.IndexOf('/');
                        if (slash <= 0) continue;
                        string package = token.Substring(0, slash);
                        if (package.IndexOf('.') > 0) return package;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("QueryTopResumedPackage failed: " + ex.Message);
            }
            return "";
        }
        private void CloseAppMirrorFromBack(string key, ScrcpySession session)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(new Action(delegate
                {
                    if (_closing) return;
                    ScrcpySession current;
                    if (!_sessions.TryGetValue(key, out current) || !object.ReferenceEquals(current, session)) return;
                    StopSession(key, false);
                    string name = string.IsNullOrEmpty(session.AppLabel) ? "应用" : session.AppLabel;
                    SetStatus("已返回桌面，已关闭应用投屏：" + name);
                }));
            }
            catch (Exception ex)
            {
                AppLog.Write("CloseAppMirrorFromBack failed: " + ex.Message);
            }
        }
        private bool IsUsbDeviceOnline(DeviceConfig dev)
        {
            if (dev == null || string.IsNullOrEmpty(dev.UsbSerial)) return false;
            lock (_usbMapGate)
            {
                string st;
                return _usbSerialStates.TryGetValue(dev.UsbSerial, out st) && st == "device";
            }
        }
                private string GetEffectiveSerial(DeviceConfig dev)
                {
                    if (dev == null) return "";
                    bool usbOnline = IsUsbDeviceOnline(dev);
                    if (!IsPairTrusted(dev))
                    {
                        if (usbOnline && !string.IsNullOrEmpty(dev.UsbSerial)) return dev.UsbSerial;
                        return "";
                    }
            if (usbOnline && !string.IsNullOrEmpty(dev.UsbSerial) && (dev.PreferUsb || string.IsNullOrEmpty(dev.Host)))
                return dev.UsbSerial;
            if (!string.IsNullOrEmpty(dev.Host)) return dev.GetAddress();
            if (!string.IsNullOrEmpty(dev.UsbSerial)) return dev.UsbSerial;
            return "";
        }
        private string FormatDeviceAddress(DeviceConfig dev)
        {
            return UsbDeviceService.FormatDisplayAddress(dev.Host, dev.Port, dev.UsbSerial, IsUsbDeviceOnline(dev));
        }
        private void UpdateUsbOnlyWatchState(DeviceConfig dev)
        {
            if (IsBusy || _scanning || _closing) return;
            bool usbOnline = IsUsbDeviceOnline(dev);
            ScrcpySession existing = GetSession(ScreenKey(dev.Id));
            if (existing != null) return;
            DeviceUiState prev;
            if (!_states.TryGetValue(dev.Id, out prev)) prev = DeviceUiState.Unknown;
            DeviceUiState next = usbOnline ? DeviceUiState.Online : DeviceUiState.Offline;
            if (prev != next)
            {
                _states[dev.Id] = next;
                UpdateDeviceRow(dev.Id);
                UpdateUiState();
                if (next == DeviceUiState.Online)
                {
                    SetStatus("USB 有线设备已连接：" + dev.GetDisplayName());
                }
            }
        }
        private string GetCachedUsbWlanIp(string usbSerial)
        {
            lock (_usbMapGate)
            {
                string ip;
                return _usbWlanIpCache.TryGetValue(usbSerial, out ip) ? ip : "";
            }
        }
        private string FindUsbSerialForDevice(DeviceConfig dev)
        {
            if (dev == null) return null;
            if (!string.IsNullOrEmpty(dev.UsbSerial) && IsUsbDeviceOnline(dev)) return dev.UsbSerial;
            lock (_usbMapGate)
            {
                foreach (KeyValuePair<string, string> pair in _usbSerialStates)
                {
                    if (pair.Value != "device") continue;
                    string ip;
                    if (_usbWlanIpCache.TryGetValue(pair.Key, out ip) && !string.IsNullOrEmpty(dev.Host)
                        && string.Equals(ip, dev.Host, StringComparison.OrdinalIgnoreCase))
                        return pair.Key;
                }
            }
            return null;
        }
        private void ScheduleUsbWlanIpRefresh(Dictionary<string, AdbDeviceInfo> connected)
        {
            if (_usbIpQueryBusy) return;
            List<string> needLookup = new List<string>();
            DateTime now = DateTime.UtcNow;
            lock (_usbMapGate)
            {
                foreach (KeyValuePair<string, AdbDeviceInfo> pair in connected)
                {
                    if (!UsbDeviceService.IsUsbSerial(pair.Key) || pair.Value == null || pair.Value.State != "device") continue;
                    DateTime last;
                    if (!_usbWlanIpLastQuery.TryGetValue(pair.Key, out last) || (now - last).TotalSeconds >= 20)
                    {
                        _usbWlanIpLastQuery[pair.Key] = now;
                        needLookup.Add(pair.Key);
                    }
                }
            }
            if (needLookup.Count == 0) return;
            _usbIpQueryBusy = true;
            Task.Run(delegate
            {
                try
                {
                    foreach (string serial in needLookup)
                    {
                        string ip = AdbService.GetWlanIp(serial);
                        lock (_usbMapGate)
                        {
                            _usbWlanIpCache[serial] = ip ?? "";
                        }
                    }
                }
                catch { }
                finally { _usbIpQueryBusy = false; }
            });
        }
        private bool ImportUsbDevicesIntoList(Dictionary<string, AdbDeviceInfo> connected)
        {
            bool dirty = false;
            foreach (string usbSerial in UsbDeviceService.ExtractUsbSerials(connected))
            {
                AdbDeviceInfo info;
                if (!connected.TryGetValue(usbSerial, out info) || info == null || info.State != "device") continue;
                string wlanIp = GetCachedUsbWlanIp(usbSerial);
                DeviceConfig dev = null;
                foreach (DeviceConfig candidate in _config.Devices)
                {
                    if (string.Equals(candidate.UsbSerial, usbSerial, StringComparison.OrdinalIgnoreCase)) { dev = candidate; break; }
                }
                if (dev == null && !string.IsNullOrEmpty(wlanIp))
                {
                    foreach (DeviceConfig candidate in _config.Devices)
                    {
                        if (string.Equals(candidate.Host, wlanIp, StringComparison.OrdinalIgnoreCase)) { dev = candidate; break; }
                    }
                }
                if (dev == null)
                {
                    dev = new DeviceConfig();
                    dev.UsbSerial = usbSerial;
                    dev.Host = wlanIp ?? "";
                    dev.Port = 5555;
                    dev.Model = info.Model ?? "";
                    dev.PreferUsb = true;
                    _config.Devices.Add(dev);
                    if (string.IsNullOrEmpty(dev.Host)) _autoUsbOnlyIds.Add(dev.Id);
                    dirty = true;
                    AppLog.Write("Imported USB wired ADB device serial=" + UsbDeviceService.ShortSerial(usbSerial) + " wlanIp=" + (wlanIp ?? "(none)"));
                }
                else if (!string.IsNullOrEmpty(wlanIp) && _autoUsbOnlyIds.Contains(dev.Id))
                {
                    DeviceConfig existingWifi = null;
                    foreach (DeviceConfig candidate in _config.Devices)
                    {
                        if (!ReferenceEquals(candidate, dev) && string.Equals(candidate.Host, wlanIp, StringComparison.OrdinalIgnoreCase))
                        { existingWifi = candidate; break; }
                    }
                    if (existingWifi != null)
                    {
                        if (string.IsNullOrEmpty(existingWifi.UsbSerial)) existingWifi.UsbSerial = usbSerial;
                        if (string.IsNullOrEmpty(existingWifi.Model) && !string.IsNullOrEmpty(dev.Model)) existingWifi.Model = dev.Model;
                        _config.Devices.Remove(dev);
                        _autoUsbOnlyIds.Remove(dev.Id);
                        dev = existingWifi;
                        dirty = true;
                        AppLog.Write("Merged USB serial into existing Wi-Fi device entry " + existingWifi.Host);
                    }
                }
                if (!string.Equals(dev.UsbSerial, usbSerial, StringComparison.Ordinal))
                {
                    dev.UsbSerial = usbSerial;
                    dirty = true;
                }
                if (string.IsNullOrEmpty(dev.Host) && !string.IsNullOrEmpty(wlanIp))
                {
                    dev.Host = wlanIp;
                    _autoUsbOnlyIds.Remove(dev.Id);
                    dirty = true;
                }
                if (!string.IsNullOrEmpty(info.Model) && !string.Equals(dev.Model, info.Model, StringComparison.OrdinalIgnoreCase))
                {
                    dev.Model = info.Model;
                    dirty = true;
                }
                if (string.IsNullOrEmpty(dev.Name) && dev.Name == "未授权设备") { dev.Name = ""; dirty = true; }
                DeviceUiState curState;
                if (!_states.TryGetValue(dev.Id, out curState)) curState = DeviceUiState.Unknown;
                if (curState == DeviceUiState.Unknown || curState == DeviceUiState.Offline)
                    _states[dev.Id] = DeviceUiState.Online;
            }
            return dirty;
        }
        private static string MakeSafeFilePart(string raw)
        {
            string s = raw ?? "device";
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }

        private void ApplyScenePreset(string presetKey)
        {
            if (_sizeCombo == null || _fpsCombo == null) return;
            _loadingSettings = true;
            try
            {
                if (presetKey == "reader")
                {
                    _sizeCombo.SelectedIndex = Math.Max(0, Array.IndexOf(SizeValues, 1600));
                    _fpsCombo.SelectedIndex = Math.Max(0, Array.IndexOf(FpsValues, 30));
                    _bitrateNum.Value = 6;
                    if (_turnScreenOffCheck != null) _turnScreenOffCheck.Checked = true;
                    if (_stayAwakeCheck != null) _stayAwakeCheck.Checked = true;
                    if (_showTouchesCheck != null) _showTouchesCheck.Checked = false;
                    if (_presetHintLabel != null) _presetHintLabel.Text = "当前预设：省电阅读（可继续微调）";
                }
                else if (presetKey == "game")
                {
                    _sizeCombo.SelectedIndex = Math.Max(0, Array.IndexOf(SizeValues, 1920));
                    _fpsCombo.SelectedIndex = Math.Max(0, Array.IndexOf(FpsValues, 120));
                    _bitrateNum.Value = 24;
                    if (_turnScreenOffCheck != null) _turnScreenOffCheck.Checked = false;
                    if (_stayAwakeCheck != null) _stayAwakeCheck.Checked = true;
                    if (_showTouchesCheck != null) _showTouchesCheck.Checked = false;
                    if (_presetHintLabel != null) _presetHintLabel.Text = "当前预设：高帧游戏（可继续微调）";
                }
                else
                {
                    _sizeCombo.SelectedIndex = Math.Max(0, Array.IndexOf(SizeValues, 1920));
                    _fpsCombo.SelectedIndex = Math.Max(0, Array.IndexOf(FpsValues, 60));
                    _bitrateNum.Value = 16;
                    if (_turnScreenOffCheck != null) _turnScreenOffCheck.Checked = false;
                    if (_stayAwakeCheck != null) _stayAwakeCheck.Checked = false;
                    if (_showTouchesCheck != null) _showTouchesCheck.Checked = false;
                    if (_presetHintLabel != null) _presetHintLabel.Text = "当前预设：高清均衡（可继续微调）";
                }
            }
            finally { _loadingSettings = false; }
            SyncModernSettingsFromBackings();
            SettingsControlChanged(this, EventArgs.Empty);
            AppLog.Write("Applied scene preset: " + presetKey);
        }

                private void BuildToolboxMenu(ModernButton anchor)
                {
                    _toolboxEntries = new List<KeyValuePair<string, EventHandler>>();
                    AddToolMenuEntry("安装 APK 到设备…", delegate { ShowInstallApkDialog(null); });
                    AddToolMenuEntry("推送文件到设备…", delegate { ShowPushFilesDialog(null); });
                    AddToolMenuEntry(null, null); // separator
                    AddToolMenuEntry("批量操作（预检 + 逐台报告）…", delegate { ShowBatchActionsDialog(); });
                    AddToolMenuEntry(null, null); // separator
                    AddToolMenuEntry("Boss 键隐藏/恢复全部窗口 (Ctrl+Shift+B)", delegate { ToggleBossMode(); });
                    AddToolMenuEntry("导出脱敏诊断报告 (zip)…", delegate { ExportDiagnosticsInteractive(); });

                    anchor.Click += delegate
                    {
                        // If popup just closed due to losing focus to this very click, don't immediately reopen it.
                        if (Environment.TickCount - _toolboxClosedAtTick < 250) return;
                        if (_toolboxPopup != null && !_toolboxPopup.IsDisposed)
                        {
                            try { _toolboxPopup.Close(); } catch { }
                            _toolboxPopup = null;
                            return;
                        }
                        bool dark = _config != null && _config.NightMode;
                        ToolboxPopupMenu pop = new ToolboxPopupMenu(dark);
                        foreach (KeyValuePair<string, EventHandler> entry in _toolboxEntries)
                        {
                            if (entry.Key == null) pop.AddSeparator();
                            else pop.AddItem(entry.Key, entry.Value);
                        }
                        pop.FormClosed += delegate
                        {
                            _toolboxClosedAtTick = Environment.TickCount;
                            _toolboxPopup = null;
                        };
                        _toolboxPopup = pop;
                        pop.ShowNear(anchor, this);
                    };
                }

                private void AddToolMenuEntry(string text, EventHandler handler)
                {
                    if (_toolboxEntries == null) _toolboxEntries = new List<KeyValuePair<string, EventHandler>>();
                    _toolboxEntries.Add(new KeyValuePair<string, EventHandler>(text, handler));
                }

        private async void FinishManualAddDevice(string host, int port, string name)
        {
            if (string.IsNullOrEmpty(host)) return;
            bool manualTrusted = false;
            if (_security != null)
            {
                DeviceConfig probe = new DeviceConfig();
                probe.Host = host;
                probe.Port = port;
                manualTrusted = _security.IsDeviceTrusted(probe);
            }
            if (!manualTrusted && !UsbDeviceService.IsUsbSerial(host))
            {
                // Unpaired network endpoints cannot enter the list directly; route to pair-first flow.
                ShowPairAddDialog(true, host, port);
                SetStatus("网络设备需配对成功后才能加入列表，请在打开的窗口中完成配对。");
                return;
            }
            DeviceConfig existing = FindDeviceByEndpoint(host, port);
            if (existing == null)
            {
                existing = new DeviceConfig();
                existing.Host = host;
                existing.Port = port;
                existing.Name = name ?? "";
                _config.Devices.Add(existing);
                AppLog.Write("Added device " + existing.GetAddress());
            }
            else if (!string.IsNullOrEmpty(name))
            {
                existing.Name = name;
            }
            _selectedDeviceId = existing.Id;
            SaveConfigSafe("add-device");
            _states[existing.Id] = DeviceUiState.Checking;
            RebuildDeviceList();
            UpdateUiState();
            ShowCachedCatalogForSelected();
            SetStatus("已添加设备：" + existing.GetAddress() + "，正在连接…");
            await RefreshStatusesAsync(true);
            if (_closing || _selectedDeviceId != existing.Id) return;
            KickCatalogForSelected();
        }

        private void ShowPairAddDialog(bool scanOnOpen, string initialHost, int initialPort)
        {
            if (_security == null || IsDisposed) return;
            try
            {
                using (AddPairDeviceDialog dlg = new AddPairDeviceDialog(_security,
                    delegate { return _config != null && _config.NightMode; },
                    ScanPairCandidatesForDialogAsync,
                    AddPairedNetworkDeviceToList,
                    initialHost, initialPort))
                {
                    Rectangle wr = RectangleToScreen(ClientRectangle);
                    dlg.Location = new Point(Math.Max(0, wr.Left + (wr.Width - dlg.Width) / 2), Math.Max(0, wr.Top + (wr.Height - dlg.Height) / 2));
                    dlg.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("ShowPairAddDialog failed: " + ex.ToString());
                MessageBox.Show(this, "打开添加设备窗口失败：" + ex.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private async Task<List<PairCandidateDevice>> ScanPairCandidatesForDialogAsync(bool scanLan)
        {
            int[] ports = GetScanPorts();
            HashSet<string> listedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DeviceConfig d in _config.Devices)
                if (!string.IsNullOrEmpty(d.Host)) listedKeys.Add(d.Host.Trim() + ":" + d.Port);

            List<PairCandidateDevice> result = await Task.Run(delegate
            {
                Dictionary<string, PairCandidateDevice> merged = new Dictionary<string, PairCandidateDevice>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    Dictionary<string, AdbDeviceInfo> adbDevices = AdbService.GetDevices();
                    foreach (KeyValuePair<string, AdbDeviceInfo> kv in adbDevices)
                    {
                        AdbDeviceInfo info = kv.Value;
                        if (info == null || (info.State != "device" && info.State != "unauthorized")) continue;
                        string host;
                        int port;
                        if (!TryParseNetworkSerial(info.Serial, out host, out port)) continue;
                        PairCandidateDevice c = new PairCandidateDevice();
                        c.Host = host;
                        c.Port = port;
                        c.Model = info.Model ?? "";
                        c.State = info.State;
                        merged[host + ":" + port] = c;
                    }
                }
                catch (Exception ex) { AppLog.Write("Pair candidate adb snapshot failed: " + ex.Message); }

                if (scanLan)
                {
                    try
                    {
                        List<string> addresses = DeviceDiscovery.GetScanAddresses();
                        if (addresses.Count > 0)
                        {
                            List<HostPort> open = DeviceDiscovery.FindOpenHostPortsAsync(addresses, ports, 700).GetAwaiter().GetResult();
                            foreach (HostPort hp in open)
                            {
                                                                EndpointProbe probe = AdbService.ProbeTcpOnly(hp.Host, hp.Port, 600);
                                                                if (!probe.TcpOpen) continue;
                                string key = hp.Host + ":" + hp.Port;
                                PairCandidateDevice c;
                                if (!merged.TryGetValue(key, out c))
                                {
                                    c = new PairCandidateDevice();
                                    c.Host = hp.Host;
                                    c.Port = hp.Port;
                                    merged[key] = c;
                                }
                                if (!string.IsNullOrEmpty(probe.Model)) c.Model = probe.Model;
                                if (probe.State == "device") c.State = "device";
                                else if (c.State != "device") c.State = probe.State;
                            }
                        }
                    }
                    catch (Exception ex) { AppLog.Write("Pair candidate LAN scan failed: " + ex.Message); }
                }

                List<PairCandidateDevice> list = new List<PairCandidateDevice>(merged.Values);
                foreach (PairCandidateDevice c in list) c.AlreadyInList = listedKeys.Contains(c.Host + ":" + c.Port);
                list.Sort(delegate(PairCandidateDevice a, PairCandidateDevice b)
                {
                    int byState = string.CompareOrdinal(a.State == "device" ? "0" : "1", b.State == "device" ? "0" : "1");
                    return byState != 0 ? byState : string.CompareOrdinal(a.Host, b.Host);
                });
                return list;
            });
            return result;
        }
        private void AddPairedNetworkDeviceToList(string host, int port, string model)
        {
            if (string.IsNullOrEmpty(host)) return;
            DeviceConfig dev = FindDeviceByEndpoint(host, port);
            if (dev == null)
            {
                foreach (DeviceConfig candidate in _config.Devices)
                {
                    if (ConnectorSecurity.SameHost(candidate.Host, host)) { dev = candidate; break; }
                }
            }
            if (dev == null)
            {
                dev = new DeviceConfig();
                dev.Host = host;
                dev.Port = port >= 1024 && port <= 65535 ? port : 5555;
                _config.Devices.Add(dev);
            }
            if (!string.IsNullOrEmpty(host)) dev.Host = host;
            if (port >= 1024 && port <= 65535) dev.Port = port;
            if (!string.IsNullOrEmpty(model)) dev.Model = model;
            if (dev.Name == "未授权设备") dev.Name = "";
            if (_security != null) _security.UpdateDeviceAffinity(dev);
            _selectedDeviceId = dev.Id;
            _selectedAppPackage = null;
            _states[dev.Id] = DeviceUiState.Online;
            SaveConfigSafe("paired-add");
            RebuildDeviceList();
            UpdateUiState();
            _autoWatchArmed = true;
            if (_autoWatchTimer != null && !_autoWatchTimer.Enabled) _autoWatchTimer.Start();
            SetStatus("已配对并加入设备：" + dev.GetDisplayName());
            AppLog.Write("Pair-first onboarding completed for " + dev.GetAddress() + " model=" + dev.Model);
            KickCatalogForSelected();
        }
        private async void HandleOverlayHardwareKey(ScrcpySession session, string action)
        {
            try
            {
                if (session == null || string.IsNullOrEmpty(session.Serial)) return;
                string serial = session.Serial;
                ToolResult r = await DeviceToolsService.RunControlActionAsync(serial, action);
                AppLog.Write("Overlay title key " + action + " on " + serial + ": " + r.Message);
                SetStatus(r.Message);
            }
            catch (Exception ex)
            {
                AppLog.Write("HandleOverlayHardwareKey failed (" + action + "): " + ex.Message);
            }
        }

        private List<BatchPreflightItem> BuildOnlinePreflightItems()
        {
            List<BatchPreflightItem> list = new List<BatchPreflightItem>();
            foreach (DeviceConfig dev in _config.Devices)
            {
                bool online = IsDeviceOnline(dev) || IsUsbDeviceOnline(dev);
                DeviceUiState st;
                if (!_states.TryGetValue(dev.Id, out st)) st = DeviceUiState.Unknown;
                string stateText = st == DeviceUiState.Unauthorized ? "未授权" : (online ? "在线" : "离线");
                string connKind = IsUsbDeviceOnline(dev) ? (dev.PreferUsb ? "USB 有线" : "Wi-Fi / USB 均在线") : "Wi-Fi";
                BatchPreflightItem item = new BatchPreflightItem();
                item.Label = dev.GetDisplayName() + "（" + connKind + "）";
                item.SubLabel = stateText;
                item.CanRun = online;
                item.Note = stateText;
                item.Tag = dev;
                item.ResolvedSerial = GetEffectiveSerial(dev);
                list.Add(item);
            }
            return list;
        }

        private void ShowInstallApkDialog(string presetApk)
        {
            string apkPath = presetApk;
            if (string.IsNullOrEmpty(apkPath))
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = "选择要安装的 APK 安装包";
                    ofd.Filter = "Android 安装包 (*.apk)|*.apk";
                    ofd.Multiselect = false;
                    if (ofd.ShowDialog(this) != DialogResult.OK) return;
                    apkPath = ofd.FileName;
                }
            }
            if (!File.Exists(apkPath)) return;

            Panel extra = new Panel { BackColor = Color.Transparent };
            CheckBox replaceCheck = new CheckBox();
            replaceCheck.Text = "允许覆盖设备上已安装的同名应用（使用 adb install -r）";
            replaceCheck.Checked = true;
            replaceCheck.AutoSize = true;
            replaceCheck.Location = new Point(2, 2);
            replaceCheck.AccessibleName = "APK覆盖安装选项";
            extra.Controls.Add(replaceCheck);
            Label hint = new Label();
            hint.Text = "文件：" + apkPath + "  (" + (new FileInfo(apkPath).Length / 1024.0 / 1024.0).ToString("0.0") + " MB)\n系统会自动拦截签名冲突或降级安装（防止破坏数据）。";
            hint.AutoEllipsis = true;
            hint.Location = new Point(2, 30);
            hint.Size = new Size(604, 38);
            hint.Font = new Font("Microsoft YaHei UI", 8.5F);
            extra.Controls.Add(hint);

            BatchTaskDialog dialog = null;
            dialog = new BatchTaskDialog("安装 APK（预检确认）",
                "支持一台或多台设备并发安装（并发上限 2）。安装前请核对勾选的目标设备，装错应用可卸载。",
                _config != null && _config.NightMode,
                "确认在勾选的 {count} 台设备上安装该 APK 吗？\n文件：" + Path.GetFileName(apkPath),
                BuildOnlinePreflightItems(), 2, extra, 76,
                async delegate(string serial, string label, System.Threading.CancellationToken ct)
                {
                    if (ct.IsCancellationRequested) return ToolResult.Fail("已取消");
                    return await Task.Run(() => DeviceToolsService.InstallApk(serial, apkPath, replaceCheck.Checked));
                });
            StyleChildLabels(dialog, extra);
            ShowCenteredDialog(dialog);
        }

        private void ShowPushFilesDialog(List<string> presetFiles)
        {
            List<string> files = presetFiles;
            if (files == null || files.Count == 0)
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = "选择要推送的文件（可多选）";
                    ofd.Filter = "所有文件 (*.*)|*.*";
                    ofd.Multiselect = true;
                    if (ofd.ShowDialog(this) != DialogResult.OK) return;
                    files = new List<string>(ofd.FileNames);
                }
            }
            if (files.Count == 0) return;

            Panel extra = new Panel { BackColor = Color.Transparent };
            Label dirLabel = new Label { Text = "目标目录：", AutoSize = true, Location = new Point(2, 8) };
            TextBox dirBox = new TextBox { Text = "/sdcard/Download/LinkMirror/", Width = 330, Location = new Point(84, 4), AccessibleName = "推送目标目录" };
            CheckBox overwriteCheck = new CheckBox { Text = "覆盖远端同名文件（默认不勾选则跳过）", AutoSize = true, Location = new Point(2, 36), AccessibleName = "推送覆盖同名开关" };
            extra.Controls.Add(dirLabel);
            extra.Controls.Add(dirBox);
            extra.Controls.Add(overwriteCheck);

            string namesPreview = files.Count <= 2 ? string.Join("、", files.ConvertAll(Path.GetFileName).ToArray())
                : (Path.GetFileName(files[0]) + " 等 " + files.Count + " 个文件");

            BatchTaskDialog dialog = new BatchTaskDialog("推送文件到设备（预检确认）",
                "文件仅允许推送到 /sdcard/ 下的目录（自动拦截 .. 路径穿越）。默认不覆盖远端同名文件，保证安全。",
                _config != null && _config.NightMode,
                "将把「" + namesPreview + "」推送到勾选的 {count} 台设备。确认继续？",
                BuildOnlinePreflightItems(), 2, extra, 72,
                async delegate(string serial, string label, System.Threading.CancellationToken ct)
                {
                    string remoteDir, err;
                    if (!DeviceToolsService.ValidateRemoteDirectory(dirBox.Text, out remoteDir, out err))
                        return ToolResult.Fail(err);
                    bool overwrite = overwriteCheck.Checked;
                    return await Task.Run(() =>
                    {
                        int okCount = 0; string firstErr = "";
                        foreach (string f in files)
                        {
                            if (ct.IsCancellationRequested) break;
                            ToolResult r = DeviceToolsService.PushFile(serial, f, remoteDir, overwrite);
                            if (r.Ok) okCount++;
                            else if (firstErr.Length == 0) firstErr = r.Message;
                        }
                        if (okCount == files.Count) return ToolResult.Success("成功推送 " + okCount + " 个文件");
                        return ToolResult.Fail("成功 " + okCount + "/" + files.Count + "：" + firstErr);
                    });
                });
            StyleChildLabels(dialog, extra);
            StyleChildInputs(dialog, dirBox);
            ShowCenteredDialog(dialog);
        }

        private void StyleChildLabels(Control parent, Control child)
        {
            bool dark = _config != null && _config.NightMode;
            ThemePalette p = AppTheme.For(dark);
            parent.BackColor = p.DialogBg;
            child.BackColor = p.DialogBg;
            foreach (Control c in child.Controls)
            {
                if (c is CheckBox) { c.ForeColor = p.Text; c.BackColor = p.DialogBg; }
                if (c is Label) { c.ForeColor = p.Muted; c.BackColor = p.DialogBg; }
            }
        }

        private void StyleChildInputs(Control parent, Control input)
        {
            ThemePalette p = AppTheme.For(_config != null && _config.NightMode);
            input.BackColor = p.InputBg;
            input.ForeColor = p.Text;
            TextBox tb = input as TextBox;
            if (tb != null) tb.BorderStyle = BorderStyle.FixedSingle;
        }

        private void ShowCenteredDialog(Form dialog)
        {
            dialog.StartPosition = FormStartPosition.Manual;
            Rectangle wr = RectangleToScreen(ClientRectangle);
            Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
            int x = wr.Left + Math.Max(0, (wr.Width - dialog.Width) / 2);
            int y = wr.Top + Math.Max(0, (wr.Height - dialog.Height) / 2);
            if (x + dialog.Width > wa.Right) x = Math.Max(wa.Left, wa.Right - dialog.Width);
            if (y + dialog.Height > wa.Bottom) y = Math.Max(wa.Top, wa.Bottom - dialog.Height);
            dialog.Location = new Point(x, y);
            dialog.Show(this);
        }

        private void ShowBatchActionsDialog()
        {
            string[] actions = new string[] { "批量打开整机投屏", "批量关闭整机投屏", "批量返回桌面 (Home)", "批量返回 (Back)", "批量截图保存", "批量屏幕开关 (息屏/亮屏)" };
            Panel extra = new Panel { BackColor = Color.Transparent };
            Label actionLabel = new Label { Text = "批量动作：", AutoSize = true, Location = new Point(2, 10) };
            ComboBox actionBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(86, 5), Width = 320, AccessibleName = "批量动作选择" };
            actionBox.Items.AddRange(actions);
            actionBox.SelectedIndex = 2;
            extra.Controls.Add(actionLabel);
            extra.Controls.Add(actionBox);

            BatchTaskDialog dialog = new BatchTaskDialog("批量设备操作",
                "按预检结果勾选目标设备（离线/未授权设备已自动标为不可执行）。系统限制并发数为 2，避免多设备同时操作把 ADB 挤垮；执行中可随时点取消。",
                _config != null && _config.NightMode,
                "将对勾选的 {count} 台设备执行所选批量动作，确认开始？",
                BuildOnlinePreflightItems(), 2, extra, 46,
                async delegate(string serial, string label, System.Threading.CancellationToken ct)
                {
                    if (ct.IsCancellationRequested) return ToolResult.Fail("已取消");
                    string act = actions[Math.Max(0, actionBox.SelectedIndex)];
                    if (act.StartsWith("批量打开"))
                    {
                        DeviceConfig target = null;
                        foreach (DeviceConfig d in _config.Devices) if (GetEffectiveSerial(d) == serial || d.UsbSerial == serial || (d.Host ?? "") == label) { if (GetEffectiveSerial(d) == serial) { target = d; break; } }
                        DeviceConfig dev = FindDeviceBySerial(serial);
                        if (dev == null) return ToolResult.Fail("找不到对应设备");
                        bool ok = await OpenWholeMirrorForTabletRequestAsync(dev, UsbDeviceService.IsUsbSerial(serial) ? serial : null);
                        return ok ? ToolResult.Success("整机窗口已打开") : ToolResult.Fail("整机窗口启动失败");
                    }
                    if (act.StartsWith("批量关闭"))
                    {
                        DeviceConfig dev = FindDeviceBySerial(serial);
                        if (dev == null) return ToolResult.Fail("找不到对应设备");
                        string key = ScreenKey(dev.Id);
                        if (GetSession(key) == null) return ToolResult.Success("原本未打开整机窗口");
                        StopSession(key, false);
                        return GetSession(key) == null ? ToolResult.Success("已关闭整机窗口") : ToolResult.Fail("关闭超时");
                    }
                    if (act.StartsWith("批量返回桌面")) return await DeviceToolsService.RunControlActionAsync(serial, "home");
                    if (act.StartsWith("批量返回")) return await DeviceToolsService.RunControlActionAsync(serial, "back");
                    if (act.StartsWith("批量截图")) return await DeviceToolsService.CaptureScreenshotAsync(serial, label);
                    return await DeviceToolsService.RunControlActionAsync(serial, "screen_power");
                });
            StyleChildLabels(dialog, extra);
            StyleChildInputs(dialog, actionBox);
            ShowCenteredDialog(dialog);
        }

        private DeviceConfig FindDeviceBySerial(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return null;
            foreach (DeviceConfig d in _config.Devices)
            {
                if (string.Equals(GetEffectiveSerial(d), serial, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.UsbSerial, serial, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.GetAddress(), serial, StringComparison.OrdinalIgnoreCase))
                    return d;
            }
            return null;
        }

                private async Task SwitchUsbToWifiAsync()
                {
                    DeviceConfig dev = GetSelectedDevice();
                    if (dev == null) { SetStatus("请先选择一台设备。"); return; }
                    if (!IsPairTrusted(dev))
                    {
                        MessageBox.Show(this, "Wi-Fi 无线连接需要先完成配对授权。请先用配对码完成配对后再切换到 Wi-Fi（USB 数据线直连无需配对）。", "需要先配对才能使用 Wi-Fi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
            if (string.IsNullOrEmpty(dev.UsbSerial) || !IsUsbDeviceOnline(dev))
            {
                MessageBox.Show(this, "当前选中设备没有在线的 USB 数据线连接。\n\n请先用支持数据传输的 USB 线连接电脑并在设备上允许 USB 调试。", "USB 切换无线", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int port = dev.Port >= 1024 ? dev.Port : 5555;
            SetStatus("正在为 " + dev.GetDisplayName() + " 开启 Wi-Fi 无线 ADB…");
            ToolResult r = await Task.Run(() => DeviceToolsService.SwitchUsbToTcpIp(dev.UsbSerial, port));
            if (!r.Ok)
            {
                MessageBox.Show(this, r.Message, "USB 切换无线失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("切换无线失败：" + r.Message);
                return;
            }
            string ip = await Task.Run(() => AdbService.GetWlanIp(dev.UsbSerial));
            if (!string.IsNullOrEmpty(ip)) { dev.Host = ip; dev.Port = port; }
            dev.PreferUsb = false;
            MarkPreferUsbLocalOverride(dev);
            SaveConfigSafe("usb-to-wifi");
            await PushPreferUsbToPhoneRepeatedAsync(dev);
            await RefreshStatusesAsync(true);
            RebuildDeviceList();
            UpdateUiState();
            SetStatus(r.Message + "（Wi-Fi 通道已就绪，现在可以拔掉数据线；重开投屏窗口后走无线）");
        }

        private string GetDeviceChannelBadgeText(DeviceConfig dev)
        {
            if (dev == null) return "";
            bool usbOnline = IsUsbDeviceOnline(dev);
            bool netOnline = IsDeviceOnline(dev) && !string.IsNullOrEmpty(dev.Host);
            if (usbOnline && netOnline) return dev.PreferUsb ? "USB 有线 · Wi-Fi 备" : "Wi-Fi · USB 在线";
            if (usbOnline) return "USB 有线";
            if (IsDeviceOnline(dev)) return "Wi-Fi 无线";
            return !string.IsNullOrEmpty(dev.Host) ? "Wi-Fi 离线" : "离线";
        }

                private bool IsActiveChannelUsb(DeviceConfig dev)
                {
                    if (dev == null) return false;
                    // Priority 1: actual serial used by open whole-device or app mirror sessions of this device
                    ScrcpySession whole = GetSession(ScreenKey(dev.Id));
                    if (whole != null && !whole.Stopping && whole.Process != null && !whole.Process.HasExited)
                        return UsbDeviceService.IsUsbSerial(whole.Serial);
                    foreach (KeyValuePair<string, ScrcpySession> kv in _sessions)
                    {
                        ScrcpySession s = kv.Value;
                        if (s == null || s.Stopping || s.Process == null || s.Process.HasExited) continue;
                        DeviceConfig owner = FindDeviceBySerial(s.Serial);
                        if (owner != null && string.Equals(owner.Id, dev.Id, StringComparison.Ordinal))
                            return UsbDeviceService.IsUsbSerial(s.Serial);
                    }
                                        // Priority 2: no active session -> show the active preferred connection (single channel only)
                                        if (!IsPairTrusted(dev) && IsUsbDeviceOnline(dev) && !string.IsNullOrEmpty(dev.UsbSerial)) return true;
                                        bool usbOnline = IsUsbDeviceOnline(dev) && !string.IsNullOrEmpty(dev.UsbSerial);
                    bool netOnline = IsDeviceOnline(dev) && !string.IsNullOrEmpty(dev.Host);
                    if (usbOnline && dev.PreferUsb) return true;
                    if (netOnline) return false;
                    if (usbOnline) return true;
                    return dev.PreferUsb;
                }

                private bool IsCurrentlyOnUsbChannel(DeviceConfig dev)
                {
            if (dev == null) return false;
            return IsUsbDeviceOnline(dev) && !string.IsNullOrEmpty(dev.UsbSerial) && (dev.PreferUsb || string.IsNullOrEmpty(dev.Host));
        }

        private void RefreshConnectionBarUi()
        {
            if (_connBarPanel == null || _connChannelLabel == null || IsDisposed) return;
            DeviceConfig dev = GetSelectedDevice();
            bool busy = IsBusy || _channelSwitchBusy;
            if (dev == null)
            {
                _connChannelLabel.Text = "连接通道 · 未选择设备";
                _connHintLabel.Text = "USB 插线自动识别；无线点左下角「添加设备」";
                _connChannelSwitchBtn.Text = "切换连接通道";
                _connChannelSwitchBtn.Enabled = false;
                
                return;
            }
                        bool usbOnline = IsUsbDeviceOnline(dev);
                        bool netOnline = IsDeviceOnline(dev) && !string.IsNullOrEmpty(dev.Host);
                        bool curUsb = IsActiveChannelUsb(dev);
                        if (!usbOnline && !netOnline)
                        {
                            _connChannelLabel.Text = "当前：未连接";
                            _connHintLabel.Text = "未检测到连接";
                            _connChannelSwitchBtn.Text = "切换连接通道";
                            _connChannelSwitchBtn.Enabled = false;
                            return;
                        }
                        _connChannelLabel.Text = curUsb ? "当前：USB 数据线" : "当前：Wi-Fi 无线";
                        _connChannelSwitchBtn.Text = curUsb ? "切到 Wi-Fi 无线" : "切到 USB 有线";
                        _connHintLabel.Text = curUsb ? "数据线连接中" : "无线连接中";
                        _connChannelSwitchBtn.Enabled = !busy;
            
        }

        private async Task<string> DetectUsbSerialFreshAsync(DeviceConfig dev)
        {
            if (dev == null) return null;
            Dictionary<string, AdbDeviceInfo> all = await Task.Run(delegate
            {
                try { return AdbService.GetDevices(); }
                catch { return null; }
            });
            if (all == null) return null;

            // Refresh in-memory USB serial state map on UI thread (no config/list-selection mutation).
            lock (_usbMapGate)
            {
                _usbSerialStates.Clear();
                foreach (KeyValuePair<string, AdbDeviceInfo> pair in all)
                {
                    if (UsbDeviceService.IsUsbSerial(pair.Key) && pair.Value != null)
                        _usbSerialStates[pair.Key] = pair.Value.State;
                }
            }

            // 1) Direct saved USB serial match
            if (!string.IsNullOrEmpty(dev.UsbSerial) && all.ContainsKey(dev.UsbSerial) && all[dev.UsbSerial] != null && all[dev.UsbSerial].State == "device")
                return dev.UsbSerial;

            // 2) Match by USB device's WLAN IP (network-origin entry)
            List<string> onlineUsb = new List<string>();
            foreach (KeyValuePair<string, AdbDeviceInfo> kv in all)
            {
                if (!UsbDeviceService.IsUsbSerial(kv.Key) || kv.Value == null || kv.Value.State != "device") continue;
                onlineUsb.Add(kv.Key);
                string ip = await Task.Run(() => AdbService.GetWlanIp(kv.Key));
                if (!string.IsNullOrEmpty(ip) && !string.IsNullOrEmpty(dev.Host) && string.Equals(ip, dev.Host, StringComparison.OrdinalIgnoreCase))
                    return kv.Key;
            }

            // 3) Single USB device online with matching/empty model
            if (onlineUsb.Count == 1)
            {
                string singleModel = all[onlineUsb[0]].Model ?? "";
                if (string.IsNullOrEmpty(dev.Model) || string.IsNullOrEmpty(singleModel)
                    || singleModel.IndexOf(dev.Model, StringComparison.OrdinalIgnoreCase) >= 0
                    || dev.Model.IndexOf(singleModel, StringComparison.OrdinalIgnoreCase) >= 0)
                    return onlineUsb[0];
            }
            return null;
        }

                private bool IsPairTrusted(DeviceConfig dev)
                {
                    return dev != null && _security != null && _security.IsDeviceTrusted(dev);
                }

                private async Task TogglePreferredChannelSmartAsync()
                {
                    if (_channelSwitchBusy || IsDisposed) return;
                    DeviceConfig dev = GetSelectedDevice();
                    if (dev == null) { MessageBox.Show(this, "请先选择一台设备，再切换连接通道。", "切换连接通道", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

                                if (IsActiveChannelUsb(dev))
                                {
                        if (!IsPairTrusted(dev))
                        {
                            DialogResult goPair = MessageBox.Show(this,
                                "Wi-Fi 无线连接需要先完成配对授权（USB 数据线直连无需配对）。\r\n\r\n点「是」现在打开「添加设备」完成配对；点「否」保持当前 USB 连接。",
                                "需要先配对才能使用 Wi-Fi", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                            if (goPair == DialogResult.Yes) ShowPairAddDialog(true, dev.Host, dev.Port);
                            return;
                        }
                                    // USB -> Wi-Fi: confirm switch first
                if (MessageBox.Show(this,
                    "确定将「" + dev.GetDisplayName() + "」从 USB 有线切换为 Wi-Fi 无线吗？\r\n\r\n切换完成后电脑将通过 Wi-Fi 连接手机（需与电脑同一局域网且无线 ADB 可用），之后即可拔掉数据线。\r\n（若整机投屏当前走数据线，会自动改用 Wi-Fi 重开。）",
                    "切换到 Wi-Fi 无线", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

                _channelSwitchBusy = true;
                RefreshConnectionBarUi();
                try
                {
                    await SwitchUsbToWifiAsync();
                    ScrcpySession whole = GetSession(ScreenKey(dev.Id));
                    if (whole != null && UsbDeviceService.IsUsbSerial(whole.Serial) && !IsCurrentlyOnUsbChannel(dev))
                    {
                        StopSession(ScreenKey(dev.Id), false);
                        await Task.Delay(300);
                        await OpenWholeMirrorForTabletRequestAsync(dev, dev.GetAddress());
                    }
                }
                finally { _channelSwitchBusy = false; RefreshConnectionBarUi(); UpdateUiState(); }
                return;
            }

            // Wi-Fi -> USB: refresh USB detection on click FIRST
            _channelSwitchBusy = true;
            string prevBtnText = _connChannelSwitchBtn.Text;
            _connChannelSwitchBtn.Text = "检测 USB 中…";
            RefreshConnectionBarUi();
            _connChannelSwitchBtn.Text = "检测 USB 中…";
            string usbSerial = null;
            try { usbSerial = await DetectUsbSerialFreshAsync(dev); }
            finally { _channelSwitchBusy = false; RefreshConnectionBarUi(); }
            GC.KeepAlive(prevBtnText);

            if (string.IsNullOrEmpty(usbSerial))
            {
                MessageBox.Show(this,
                    "未检测到「" + dev.GetDisplayName() + "」当前已连接的 USB 数据线。\r\n\r\n请：\r\n1. 用支持数据传输的数据线把手机连接到电脑 USB 口（选「传输文件」或「仅充电」均可）；\r\n2. 在手机上开启「USB 调试」（设置 → 开发者选项 → USB 调试）。\r\n3. 若手机弹出「允许 USB 调试吗？」，请勾选并点「允许」。\r\n\r\n完成后再点一次本按钮即可切换。",
                    "请先连接 USB 数据线并开启 USB 调试", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this,
                "已检测到 USB 数据线连接（USB 设备：" + usbSerial + "）。\r\n\r\n确定将「" + dev.GetDisplayName() + "」切换到 USB 有线模式（数据线直连、低延迟）吗？\r\n（若整机投屏当前开在无线，会自动改用 USB 重开。）",
                "检测到 USB，确认切换？", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            dev.UsbSerial = usbSerial;
            _channelSwitchBusy = true;
            RefreshConnectionBarUi();
            try { await SwitchToUsbWiredAsync(true); }
            finally { _channelSwitchBusy = false; RefreshConnectionBarUi(); UpdateUiState(); }
        }

        private async Task SwitchToUsbWiredAsync(bool autoReopenWithoutPrompt = false)
        {
            DeviceConfig dev = GetSelectedDevice();
            if (dev == null) { SetStatus("请先选择一台设备。"); return; }
            string usbSerial = FindUsbSerialForDevice(dev);
            if (string.IsNullOrEmpty(usbSerial))
            {
                MessageBox.Show(this, "未检测到这台设备在线的 USB 数据线连接。\n\n请先用 USB 线把设备连到电脑并允许 USB 调试。", "切回 USB 有线", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            dev.UsbSerial = usbSerial;
            dev.PreferUsb = true;
            MarkPreferUsbLocalOverride(dev);
            _usbWholeMirrorTracked.Remove(dev.Id);
            SaveConfigSafe("usb-prefer");
            Task.Run(async delegate { await PushPreferUsbToPhoneRepeatedAsync(dev); });
            ScrcpySession whole = GetSession(ScreenKey(dev.Id));
            if (whole != null && !UsbDeviceService.IsUsbSerial(whole.Serial))
            {
                bool doReopen = autoReopenWithoutPrompt || MessageBox.Show(this, "整机投屏当前开在无线连接上，是否立即关闭并用 USB 有线重新打开？\n（应用投屏窗口不受影响）", "切回 USB 有线",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
                if (doReopen)
                {
                    StopSession(ScreenKey(dev.Id), false);
                    await Task.Delay(300);
                    await OpenWholeMirrorForTabletRequestAsync(dev, usbSerial);
                }
            }
            UpdateDeviceRow(dev.Id);
            UpdateUiState();
            RebuildDeviceList();
            SetStatus("已切换优先使用 USB 有线：" + dev.GetDisplayName() + "（网络 ADB 与 App 遥控保持可用）");
        }

        private void TrackUsbUnplugAutoSwitch()
        {
            if (_closing || IsBusy || _config == null || _config.Devices == null) return;
            try
            {
                foreach (DeviceConfig dev in _config.Devices.ToList())
                {
                    if (dev == null) continue;
                    ScrcpySession whole = GetSession(ScreenKey(dev.Id));
                    if (whole != null && UsbDeviceService.IsUsbSerial(whole.Serial))
                        _usbWholeMirrorTracked[dev.Id] = true;

                    bool usbNow = IsUsbDeviceOnline(dev);
                    bool prev;
                    if (!_lastUsbOnlineMap.TryGetValue(dev.Id, out prev))
                    {
                        _lastUsbOnlineMap[dev.Id] = usbNow;
                        continue;
                    }
                    _lastUsbOnlineMap[dev.Id] = usbNow;
                    if (usbNow)
                    {
                        _usbUnplugFirstSeenUtc.Remove(dev.Id);
                        continue;
                    }
                    if (!dev.PreferUsb || _usbAutoSwitchInFlight.Contains(dev.Id))
                    {
                        _usbUnplugFirstSeenUtc.Remove(dev.Id);
                        continue;
                    }

                    DateTime firstSeen;
                    if (!_usbUnplugFirstSeenUtc.TryGetValue(dev.Id, out firstSeen))
                    {
                        _usbUnplugFirstSeenUtc[dev.Id] = DateTime.UtcNow;
                        continue;
                    }
                    if ((DateTime.UtcNow - firstSeen).TotalMilliseconds >= 1000.0)
                    {
                        _usbUnplugFirstSeenUtc.Remove(dev.Id);
                        _usbAutoSwitchInFlight.Add(dev.Id);
                        bool reopenMirror = _usbWholeMirrorTracked.ContainsKey(dev.Id) && _usbWholeMirrorTracked[dev.Id];
                        _usbWholeMirrorTracked.Remove(dev.Id);
                        Task t = AutoSwitchUnpluggedUsbToWifiAsync(dev, reopenMirror);
                        GC.KeepAlive(t);
                    }
                }
            }
            catch (Exception ex) { AppLog.Write("TrackUsbUnplugAutoSwitch error: " + ex.Message); }
        }

        private async Task AutoSwitchUnpluggedUsbToWifiAsync(DeviceConfig dev, bool reopenMirror)
        {
            try
            {
                string wifiIp = !string.IsNullOrEmpty(dev.Host) ? dev.Host : GetCachedUsbWlanIp(dev.UsbSerial);
                int connectedPort = -1;
                                if (!string.IsNullOrEmpty(wifiIp) && _security != null && _security.IsDeviceTrusted(dev))
                                {
                                    List<int> candidatePorts = new List<int>();
                    if (dev.Port >= 1024 && dev.Port <= 65535) candidatePorts.Add(dev.Port);
                    if (!candidatePorts.Contains(5555)) candidatePorts.Add(5555);

                    connectedPort = await Task.Run(delegate
                    {
                        foreach (int p in candidatePorts)
                        {
                            try
                            {
                                ToolResult cr = DeviceToolsService.ConnectTcp(wifiIp + ":" + p);
                                if (cr != null && cr.Ok)
                                {
                                    EndpointProbe probe = AdbService.ProbeEndpoint(wifiIp, p, 1500);
                                    if (probe != null && probe.State == "device") return p;
                                }
                            }
                            catch { }
                        }
                        return -1;
                    });
                }

                if (_closing || IsDisposed) return;
                // Cable plugged back in during probe -> keep USB preference untouched.
                if (IsUsbDeviceOnline(dev))
                {
                    SetStatus("USB 数据线已重新连接，保持 USB 有线通道：" + dev.GetDisplayName());
                    return;
                }

                dev.PreferUsb = false;
                MarkPreferUsbLocalOverride(dev);
                _usbWholeMirrorTracked.Remove(dev.Id);
                if (connectedPort > 0 && !string.IsNullOrEmpty(wifiIp))
                {
                    dev.Host = wifiIp;
                    dev.Port = connectedPort;
                    SaveConfigSafe("usb-unplug-auto-wifi");
                    _states[dev.Id] = DeviceUiState.Online;
                    _watchReconnectPending.Remove(dev.Id);
                    if (GetSession(ScreenKey(dev.Id)) != null) StopSession(ScreenKey(dev.Id), false);
                    RebuildDeviceList();
                    UpdateUiState();
                    Task pushT = PushPreferUsbToPhoneRepeatedAsync(dev);
                    GC.KeepAlive(pushT);
                    SetStatus("USB 数据线已断开，已自动切换到 Wi-Fi 无线：" + dev.GetDisplayName());
                    AppLog.Write("USB unplug detected -> auto switched to Wi-Fi " + wifiIp + ":" + connectedPort + " for " + dev.GetDisplayName() + " (reopenMirror=" + reopenMirror + ")");

                    if (reopenMirror)
                    {
                        await Task.Delay(300);
                        if (!_closing && !IsBusy)
                            await OpenWholeMirrorForTabletRequestAsync(dev, dev.GetAddress());
                    }
                }
                else
                {
                    SaveConfigSafe("usb-unplug-no-wifi");
                    _states[dev.Id] = DeviceUiState.Offline;
                    RebuildDeviceList();
                    UpdateUiState();
                    Task pushT2 = PushPreferUsbToPhoneRepeatedAsync(dev);
                    GC.KeepAlive(pushT2);
                    SetStatus("USB 数据线已断开，Wi-Fi 暂未连上（请确认手机在同一 Wi-Fi 且无线 ADB 已开启，或重新插回数据线）");
                    AppLog.Write("USB unplug detected, Wi-Fi unreachable for " + dev.GetDisplayName() + " ip=" + wifiIp);
                }
            }
            catch (Exception ex) { AppLog.Write("AutoSwitchUnpluggedUsbToWifiAsync error: " + ex.Message); }
            finally
            {
                _usbAutoSwitchInFlight.Remove(dev.Id);
                if (!_closing && !IsDisposed) UpdateUiState();
            }
        }

        private void EnableMainFormDragDrop()
        {
            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (paths != null && paths.Length > 0) e.Effect = DragDropEffects.Copy;
                }
            };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] paths = e.Data != null ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
                if (paths == null || paths.Length == 0) return;
                List<string> apks = new List<string>();
                List<string> others = new List<string>();
                foreach (string p in paths)
                {
                    if (Directory.Exists(p)) continue;
                    if (p.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) apks.Add(p); else others.Add(p);
                }
                if (apks.Count == 1 && others.Count == 0) ShowInstallApkDialog(apks[0]);
                else if (others.Count > 0) ShowPushFilesDialog(others);
            };
        }

        public void ExportDiagnosticsInteractive()
        {
            try
            {
                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Title = "导出脱敏诊断报告";
                    sfd.Filter = "Zip 压缩包 (*.zip)|*.zip";
                    sfd.FileName = "LinkMirror-Diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
                    sfd.InitialDirectory = ConfigStore.DataDir;
                    if (sfd.ShowDialog(this) != DialogResult.OK) return;
                    List<string> sessions = new List<string>();
                    foreach (ScrcpySession s in _sessions.Values)
                        sessions.Add("kind=" + s.Kind + " serialType=" + (UsbDeviceService.IsUsbSerial(s.Serial) ? "USB" : "Network") + " pid=" + (s.Process != null ? s.Process.Id : 0));
                    string extraInfo = "scrcpy version: " + QueryVersionSafe(RuntimeManager.ScrcpyExe) + "; adb version: " + QueryVersionSafe(RuntimeManager.AdbExe);
                    string written = DiagnosticsService.ExportDiagnosticZip(sfd.FileName, "1.1", _config, _config.Devices, sessions, extraInfo);
                    SetStatus("诊断报告已导出：" + written);
                    MessageBox.Show(this, "诊断报告已导出：\n" + written + "\n\n已自动打码内网 IP、Windows 用户名、USB 序列号与配对密钥字段。\n上传到 GitHub Issue 前你可以先解压看一眼内容。",
                        "导出完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "导出诊断报告失败：\n" + ex.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string QueryVersionSafe(string exePath)
        {
            try
            {
                ProcessResult r = ProcessRunner.Run(exePath, "--version", 3000, RuntimeManager.RuntimeDir);
                string first = (r.Output ?? "").Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                return first.Trim();
            }
            catch { return "unknown"; }
        }

        private void EnsureMainTrayIcon(string tipText)
        {
            if (_bossTrayIcon == null)
            {
                if (_bossTrayIcon != null) { try { _bossTrayIcon.Dispose(); } catch { } }
                _bossTrayIcon = new NotifyIcon();
                try { _bossTrayIcon.Icon = Icon != null ? (Icon)Icon.Clone() : SystemIcons.Application; } catch { _bossTrayIcon.Icon = SystemIcons.Application; }
                if (_trayMenu == null)
                {
                    _trayMenu = new ContextMenuStrip();
                    _trayMenu.Font = new Font("Microsoft YaHei UI", 9F);
                    ToolStripMenuItem showItem = new ToolStripMenuItem("显示主界面");
                    showItem.Click += delegate { OnTrayIconActivated(); };
                    ToolStripMenuItem exitItem = new ToolStripMenuItem("退出 LinkMirror");
                    exitItem.Click += delegate { ExitApplicationFromTray(); };
                    _trayMenu.Items.Add(showItem);
                    _trayMenu.Items.Add(new ToolStripSeparator());
                    _trayMenu.Items.Add(exitItem);
                    ModernMenuStyle.Apply(_trayMenu, _config != null && _config.NightMode);
                    _trayMenu.Opening += delegate { ModernMenuStyle.Apply(_trayMenu, _config != null && _config.NightMode); };
                }
                _bossTrayIcon.ContextMenuStrip = _trayMenu;
                _bossTrayIcon.Click += delegate { OnTrayIconActivated(); };
                _bossTrayIcon.DoubleClick += delegate { OnTrayIconActivated(); };
            }
            _bossTrayIcon.Text = tipText;
            _bossTrayIcon.Visible = true;
        }
        private void DisposeMainTrayIcon()
        {
            if (_bossTrayIcon != null)
            {
                try { _bossTrayIcon.Visible = false; } catch { }
                try { _bossTrayIcon.Dispose(); } catch { }
                _bossTrayIcon = null;
            }
        }
        private void OnTrayIconActivated()
        {
            if (_closing) return;
            if (_bossModeActive) { RestoreFromBossMode(); return; }
            if (_trayModeActive || !Visible) RestoreFromTray();
            else
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Show();
                BringToFront();
                Activate();
                string diag;
                WindowNative.ForceActivateWindow(Handle, out diag);
            }
        }
        private void HideMainWindowToTray()
        {
            if (_closing || IsDisposed) return;
            _trayPrevWindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
            _trayModeActive = true;
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.Hide();
            // Hide() alone removes the window from taskbar; never touch ShowInTaskbar at runtime
            // because it calls RecreateHandle() (rebuilds 200+ child HWNDs, stalling UI ~2s).
            Hide();
            EnsureMainTrayIcon("LinkMirror");
            if (!_trayBalloonShown)
            {
                _trayBalloonShown = true;
                NotifyIcon ni = _bossTrayIcon;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    try { if (ni != null) ni.ShowBalloonTip(2500, "LinkMirror 已最小化到托盘", "主界面已收进系统托盘，单击托盘图标即可恢复主界面，右键菜单可彻底退出。", ToolTipIcon.Info); } catch { }
                });
            }
            AppLog.Write("Main window hidden to system tray (CloseToTray=true); sessions kept alive=" + _sessions.Count);
        }
        private void RestoreFromTray()
        {
            if (!_trayModeActive && Visible) return;
            _trayModeActive = false;
            if (_bossModeActive) { RestoreFromBossMode(); return; }
            if (!IsDisposed && IsHandleCreated)
            {
                Show();
                WindowState = _trayPrevWindowState == FormWindowState.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
                BringToFront();
                Activate();
                string diag;
                WindowNative.ForceActivateWindow(Handle, out diag);
            }
            EnsureMainTrayIcon("LinkMirror");
            AppLog.Write("Main window restored from system tray.");
        }
        private void ExitApplicationFromTray()
        {
            if (_closing || IsDisposed) return;
            if (_bossModeActive) RestoreFromBossMode();
            _trayModeActive = false;
            if (!Visible || WindowState == FormWindowState.Minimized)
            {
                Show();
                WindowState = FormWindowState.Normal;
            }
            BringToFront();
            Activate();
            string diag;
            WindowNative.ForceActivateWindow(Handle, out diag);
            try
            {
                _allowRealClose = true;
                Close();
            }
            finally { _allowRealClose = false; }
        }
        private void ToggleBossMode()
        {
            if (_closing) return;
            if (!_bossModeActive)
            {
                _bossHiddenHandles.Clear();
                foreach (ScrcpySession s in _sessions.Values)
                {
                    if (s.Process == null || s.Process.HasExited) continue;
                    try
                    {
                        s.Process.Refresh();
                        IntPtr hwnd = s.Process.MainWindowHandle;
                        if (hwnd != IntPtr.Zero && !_bossHiddenHandles.Contains(hwnd))
                        {
                            _bossHiddenHandles.Add(hwnd);
                            WindowNative.ShowWindow(hwnd, WindowNative.SW_HIDE);
                        }
                    }
                    catch { }
                }
                if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.Hide();
                if (_logViewer != null && !_logViewer.IsDisposed) _logViewer.Hide();
                _trayModeActive = false;
                Hide();

                EnsureMainTrayIcon("LinkMirror");
                _bossModeActive = true;
                AppLog.Write("Boss mode activated: hid " + _bossHiddenHandles.Count + " mirror window(s).");
            }
            else RestoreFromBossMode();
        }

        private void RestoreFromBossMode()
        {
            if (!_bossModeActive) return;
            _bossModeActive = false;
            foreach (IntPtr hwnd in _bossHiddenHandles)
            {
                try { if (WindowNative.IsWindow(hwnd)) WindowNative.ShowWindow(hwnd, WindowNative.SW_RESTORE); } catch { }
            }
            _bossHiddenHandles.Clear();
            EnsureMainTrayIcon("LinkMirror");
            if (!IsDisposed && IsHandleCreated)
            {
                Show();
                WindowState = FormWindowState.Normal;
                BringToFront();
                Activate();
                string diag;
                WindowNative.ForceActivateWindow(Handle, out diag);
            }
            AppLog.Write("Boss mode deactivated: restored main and mirror windows.");
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            DetailLog("MainForm closing requested; sessions=" + _sessions.Count);
            bool closeToTray = !_closing && !_allowRealClose && e.CloseReason == CloseReason.UserClosing && _config != null && _config.CloseToTray;
            if (closeToTray)
            {
                // Minimize to system tray instead of closing: do not stop mirrors or show exit prompt.
                e.Cancel = true;
                HideMainWindowToTray();
                return;
            }
            if (_sessions.Count > 0)
            {
                string text = string.Format("还有 {0} 个投屏窗口正在运行。\r\n退出 ScrcpyPad 会一并关闭它们，继续吗？", _sessions.Count);
                DetailLog("MainForm closing confirmation dialog shown for " + _sessions.Count + " session(s).");
                if (MessageBox.Show(this, text, "退出 ScrcpyPad", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    DetailLog("MainForm closing cancelled by user.");
                    e.Cancel = true;
                    return;
                }
            }
            _closing = true;
            if (_listFadeTimer != null) { try { _listFadeTimer.Stop(); _listFadeTimer.Dispose(); } catch { } _listFadeTimer = null; }
            try { AppCatalogService.DisposeAllDaemons(); } catch { }
            _trayModeActive = false;
            try { UnregisterHotKey(Handle, BossHotkeyId); } catch { }
            DisposeMainTrayIcon();
            try { if (_trayMenu != null) { _trayMenu.Dispose(); _trayMenu = null; } } catch { }
            try { if (_security != null) { _security.Dispose(); _security = null; } } catch { }
            if (_autoWatchTimer != null)
            {
                _autoWatchTimer.Stop();
                _autoWatchTimer.Dispose();
                _autoWatchTimer = null;
            }
            if (_keyboardHook != IntPtr.Zero)
            {
                WindowNative.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
            List<string> keys = new List<string>(_sessions.Keys);
            foreach (string key in keys) StopSession(key, false);
            if (_overlayTimer != null)
            {
                _overlayTimer.Stop();
                _overlayTimer.Dispose();
                _overlayTimer = null;
            }
            DisposeAllOverlays();
            DisposeToast();
            AppLog.Write("MainForm closing.");
        }
    }
}
