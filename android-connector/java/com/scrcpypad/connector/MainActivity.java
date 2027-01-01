package com.scrcpypad.connector;
import android.app.Activity;
import android.app.AlertDialog;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.BroadcastReceiver;
import android.content.IntentFilter;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.Outline;
import android.graphics.PorterDuff;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.Drawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.StateListDrawable;
import android.net.ConnectivityManager;
import android.net.LinkAddress;
import android.net.LinkProperties;
import android.net.Network;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;
import android.text.Editable;
import android.text.InputType;
import android.text.TextWatcher;
import android.util.Log;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewOutlineProvider;
import android.view.Window;
import android.view.WindowManager;
import android.widget.Button;
import android.widget.CompoundButton;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.Switch;
import android.widget.TextView;
import android.widget.Toast;
import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.InterfaceAddress;
import java.net.NetworkInterface;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Enumeration;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Set;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;
/**
 * LinkMirror 连接助手。
 *
 * 有 root：启动即通过 su 按需开启 ADB TCP（默认 5555，可在 App 内改端口）；
 *         成功后向局域网广播端口，电脑端 LinkMirror 仅接受已保存设备 IP 的通知。
 * 无 root：Android 不允许普通 App 启停 adbd，界面展示实时状态与无线调试/USB 手动配置指引。
 */
public class MainActivity extends Activity {
    private static final String PREFS_NAME = "scrcpypad_connector";
    private static final String PREF_PORT = "port";
    private static final String PREF_EPOCH = "connection_epoch";
    private static final String PREF_MODE = "connection_mode";
    private static final String PREF_DARK_MODE = "ui_dark_mode";
    private static final String PREF_GUIDE_DISMISSED_PREFIX = "guide_dismissed_";
    private static final String CHOICE_ADB = "adb";
    private static final String CHOICE_ROOT = "root";
    private static final String CHOICE_USB = "usb";
    private static final String FIND_REQ_PREFIX = "SCRCPYPAD_FIND_REQ v1";
    private static final String FIND_ACK_PREFIX = "SCRCPYPAD_FIND_ACK v1 ";
    private static final int DEFAULT_PORT = 5555;
    private static final int MIN_PORT = 1024;
    private static final int MAX_PORT = 65535;
    private static final int UDP_QUERY_PORT = 47824;
    private static final int UDP_PAIR_PORT = 47823;
    private static final String TAG_SEC = "LinkMirrorSec";
    private static final String QUERY_PREFIX = "SCRCPYPAD_QUERY v1";
    private static final String STATE_PREFIX = "SCRCPYPAD_STATE v1 ";
    private static final String REQUEST_PREFIX = "SCRCPYPAD_REQUEST v1 ";
    private static final String ACK_PREFIX = "SCRCPYPAD_ACK v1 ";
    private static final String PC_STATE_PREFIX = "SCRCPYPAD_PC_STATE v1 ";
    private static final int MODE_UNKNOWN = -1;
    private static final int MODE_NO_ROOT = 0;
    private static final int MODE_ROOT_OK = 1;
    private static final int MODE_ROOT_FAILED = 2;
    private static final int MODE_DISCONNECTED = 3;
    // Hero 渐变固定色（日/夜均保持方案 A 的云蓝渐变）
    private static final int HERO_START = Color.parseColor("#1F63FF");
    private static final int HERO_END = Color.parseColor("#3B82FF");
    private static final int HERO_TEXT = Color.WHITE;
    private static final int HERO_MUTED = Color.parseColor("#E3ECFF");
    private static final int HERO_PILL_BG = Color.parseColor("#33FFFFFF");
    private static final int HERO_STROKE = Color.parseColor("#59FFFFFF");
    // 主题色板：随日夜间模式刷新（实例字段，所有渲染方法直接读取当前主题）
    private int COLOR_BG;
    private int COLOR_CARD;
    private int COLOR_CARD_SOFT;
    private int COLOR_TEXT;
    private int COLOR_MUTED;
    private int COLOR_ACCENT;
    private int COLOR_ACCENT_DARK;
    private int COLOR_BORDER;
    private int COLOR_GREEN_BG;
    private int COLOR_GREEN_TEXT;
    private int COLOR_GREEN_DOT;
    private int COLOR_AMBER_BG;
    private int COLOR_AMBER_TEXT;
    private int COLOR_BLUE_SOFT;
    private int COLOR_RED_BG;
    private int COLOR_RED_TEXT;
    private int COLOR_RED_STROKE;
    private final ExecutorService executor = Executors.newSingleThreadExecutor();
    private final Handler uiHandler = new Handler(Looper.getMainLooper());
        private TextView langSwitchLabel;
        private final Runnable langWatchRunnable = new Runnable() {
            @Override
            public void run() {
                applyLanguageOverlay();
                uiHandler.postDelayed(this, 1500);
            }
        };
    private final AtomicBoolean busy = new AtomicBoolean(false);
    private volatile boolean destroyed = false;
    private boolean forceNoRoot = false;
    private String connectionMode = "";
    private boolean chooserVisible = false;
    private SharedPreferences prefs;
    private volatile int port = DEFAULT_PORT;
    private volatile boolean rootGranted = false;
    private volatile int activePort = 0;
    private volatile long connectionEpoch = 0L;
    private volatile DatagramSocket querySocket;
    private volatile long pcLinkedAt = 0L;
    private volatile long lastRevokedAtMs = 0L;
    private volatile String pcLinkedIp = "";
    private final Object pcRequestLock = new Object();
    private long pcRequestSeq = System.currentTimeMillis();
    private long pendingPcRequestSeq = 0L;
    private String pendingPcRequestAction = "";
    private volatile long pendingPcRequestAt = 0L;
    private volatile String pendingPcRequestIp = "";
    private volatile boolean pcMirrorOpen = false;
    private volatile boolean pcFullscreen = false;
    private volatile boolean pcViaUsb = false;
    private volatile boolean usbCableConnected = false;
    private volatile boolean usbAdbActive = false;
    private volatile boolean usbCableUnknown = false;
    private volatile Boolean lastUsbBroadcastConnected = null;
    private volatile String lastSysUsbState = "";
    private volatile long networkSwitchedRecentlyAt = 0L;
    private String lastObservedLocalIp = "";
    private int currentTab = 0;
    private final int[] tabIconRes = new int[]{R.drawable.ic_nav_link, R.drawable.ic_nav_monitor, R.drawable.ic_nav_settings};
    private final String[] tabTitles = new String[]{"连接", "遥控", "设置"};
    private ScrollView[] tabPages = new ScrollView[0];
    private LinearLayout bottomNavBar;
    private LinearLayout[] tabItems = new LinearLayout[0];
    private ImageView[] tabIcons = new ImageView[0];
    private TextView[] tabLabels = new TextView[0];
    private View[] tabIndicators = new View[0];
    private boolean usbPreferWired = true;
    private volatile long pcTimeOffsetMs = 0L;
    private volatile String discoveredPcIp = "";
    private volatile long discoveredPcAt = 0L;
        private PairedPcStore pcStore;
        // Phone-shows-code pairing session (PC types the 6-digit code shown here)
        private final Object pairCodeLock = new Object();
        private String phonePairCode = "";
        private String phonePairSaltHex = "";
        private long phonePairExpireAtMs = 0L;
        private int phonePairFails = 0;
        private boolean phonePairActive = false;
        private String phonePairNotice = "";
        private static final int PHONE_PAIR_MAX_FAILS = 5;
        private static final long PHONE_PAIR_TTL_MS = 5L * 60L * 1000L;
        private TextView pairCodeBigInline;
        private TextView pairCodeBigDialog;
        private AlertDialog pairCodeDialogRef;
        private TextView pairCodeStateDialog;
        // On-demand wireless ADB gate (iptables whitelist chain LM_GUARD)
        private static final String LM_GUARD_CHAIN = "LM_GUARD";
        private static final long ADB_GUARD_IDLE_MS = 10L * 60L * 1000L;
        private volatile boolean adbGuardActive = false;
        private volatile long adbGuardLastActiveAtMs = 0L;
private volatile long lastGuardRefreshAtMs = 0L;
        private boolean adbGuardActionRunning = false;
        private final Object adbGuardLock = new Object();
    private final SecureEnvelope.NonceCache nonceCache = new SecureEnvelope.NonceCache();
    private TextView liveUsbValue;
    private TextView liveSecValue;
    private BroadcastReceiver usbStateReceiver;
    private volatile String pcActionError = "";
    private volatile long pcActionErrorAt = 0L;
    private volatile String pcActionErrorAction = "";
    private volatile String lastPowerAction = "";
    private volatile long lastPowerAcceptedAt = 0L;
    private EnsureResult lastResult;
    private LiveSnapshot lastLive;
    private boolean activityActive = false;
    private boolean pollInFlight = false;
    private String workingTitle = "正在连接…";
    private String workingDetail = "正在通过 SukiSU 检查并申请 root 权限…";
    private TextView statusText;
    private TextView detailText;
    private TextView badgeText;
    private TextView ipText;
    private Button connectButton;
    private Button disconnectButton;
    private Button mirrorButton;
    private Button fullscreenButton;
    private TextView mirrorStatusText;
        private Button sleepPcButton;
        private LinearLayout audioCard;
        private TextView audioStatusText;
        private Button[] audioModeButtons;
        private String audioModeUi = "";
        private String audioModePending = "";
    private Button shutdownPcButton;
    private TextView powerStatusText;
    private LinearLayout liveCard;
    private LinearLayout liveModeRow;
    private LinearLayout liveRootRow;
    private LinearLayout liveDebugRow;
    private LinearLayout liveAdbdRow;
    private LinearLayout livePortRow;
    private LinearLayout livePcRow;
    private LinearLayout liveWirelessRow;
    private TextView liveModeValue;
    private LinearLayout actionRow;
    private LinearLayout modeChooserRow;
    private Button modeSwitchButton;
    private Button modeAdbButton;
    private Button modeRootButton;
    private Button modeUsbButton;
    private Button portApplyButton;
    private Button portMinusButton;
    private Button portPlusButton;
    private EditText portInput;
    private LinearLayout guideCard;
    private LinearLayout tipsCard;
    private LinearLayout portCard;
    private TextView liveRootValue;
    private TextView liveDebugValue;
    private TextView liveAdbdValue;
    private TextView livePortValue;
    private TextView livePcValue;
    private TextView liveWirelessValue;
    private TextView guideStepProgress;
    private TextView guideStepTitle;
    private TextView guideStepBody;
    private TextView guideHeaderTitle;
    private TextView guideNoteText;
    private LinearLayout guideExtraPanel;
    private TextView guideExtraStatus;
    private Button guideUsbPairToggleButton;
    private LinearLayout guideInlinePairPanel;
    private EditText guideLmCodeInput;
    private EditText guideLmIpInput;
    private LinearLayout guideLmIpRow;
    private TextView guideLmIpToggle;
    private TextView guideLmStatus;
    private Button guideLmPairBtn;
    private Button guideSnoozeLinkButton;
    private Button guideBackLinkButton;
    private boolean usbPairExpanded = false;
    private volatile long lastFindAckAtMs = 0L;
    private Button guideSettingsButton;
    private Button guidePrevButton;
    private Button guideNextButton;
    private int guideStepIndex = 0;
    private boolean adbGuideDismissed = false;
    private boolean darkMode = false;
    private boolean updatingDarkSwitch = false;
    private Switch darkModeSwitch;
    private ImageView darkModeIcon;
    private ScrollView mainScrollView;
    private View statusDot;
    private boolean tipsExpanded = false;
    private TextView tipsBody;
    private TextView tipsSummary;
    private TextView tipsToggleText;
    private TextView modeChooserLabel;
    private LinearLayout ipTile;
    private LinearLayout[] livePairRows = new LinearLayout[0];
    private AlertDialog modeDialog;
    private AlertDialog transientDialog;
    private static final int ADB_GUIDE_STEPS = 4;
    private static final int USB_GUIDE_STEPS = 3;
    private static final long PC_LINK_FRESH_MS = 7000L;
    private final Runnable statusPollRunnable = new Runnable() {
        @Override
        public void run() {
            pollStatusNow();
        }
    };
    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
                prefs = getSharedPreferences(PREFS_NAME, MODE_PRIVATE);
                L10n.init(this, prefs);
                usbPreferWired = prefs.getBoolean("usb_prefer_wired", true);
        currentTab = prefs.getInt("selected_tab", 0);
        lastObservedLocalIp = getWifiIp();
        pcStore = new PairedPcStore(this);
        darkMode = prefs.getBoolean(PREF_DARK_MODE, false);
        applyPalette();
        setupWindow();
        port = normalizePort(prefs.getInt(PREF_PORT, DEFAULT_PORT));
        forceNoRoot = getIntent() != null && getIntent().getBooleanExtra("force_no_root", false);
        connectionMode = prefs.getString(PREF_MODE, "");
        if (forceNoRoot) connectionMode = CHOICE_ADB;
        adbGuideDismissed = prefs.getBoolean(dismissKey(connectionMode), false);
                buildUi();
                updateIpText();
                applyLiveUi();
                applyLanguageOverlay();
                uiHandler.removeCallbacks(langWatchRunnable);
                uiHandler.postDelayed(langWatchRunnable, 1500);
                startQueryResponder();
                registerUsbReceiver();
                registerInternalModeSyncReceiver();
                if (CHOICE_ADB.equals(connectionMode)) {
            enterAdbMode();
        } else if (CHOICE_USB.equals(connectionMode)) {
            enterUsbMode();
        } else if (CHOICE_ROOT.equals(connectionMode)) {
            startAutoConnect();
        } else {
            showModeChooser();
        }
    }
    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        forceNoRoot = intent != null && intent.getBooleanExtra("force_no_root", false);
        updateIpText();
        if (forceNoRoot) {
            connectionMode = CHOICE_ADB;
            if (!isAdbMode() || lastResult == null || lastResult.mode != MODE_NO_ROOT) {
                enterAdbMode();
            } else {
                scheduleStatusPoll(150);
                applyLiveUi();
            }
            return;
        }
        if (chooserVisible) return;
        String savedMode = prefs == null ? "" : prefs.getString(PREF_MODE, "");
        if (savedMode.length() == 0) {
            connectionMode = "";
            showModeChooser();
            return;
        }
        if (!savedMode.equals(connectionMode)) {
            connectionMode = savedMode;
            if (CHOICE_ADB.equals(savedMode)) {
                enterAdbMode();
                return;
            }
            rootGranted = false;
            activePort = 0;
            connectionEpoch = 0L;
            startEnsure();
            return;
        }
        if (CHOICE_ADB.equals(connectionMode)) {
            scheduleStatusPoll(150);
            applyLiveUi();
            return;
        }
        if (hasActiveConnectionInMemory()) {
            // 已经在连接中：从桌面/图标返回时只刷新状态，不再重启 adbd，避免投屏断开重载。
            if (lastResult == null || lastResult.mode != MODE_ROOT_OK) {
                startAutoConnect();
            } else {
                applyLiveUi();
                scheduleStatusPoll(150);
            }
            return;
        }
        startAutoConnect();
    }
    @Override
    public void onConfigurationChanged(Configuration newConfig) {
        super.onConfigurationChanged(newConfig);
        if (destroyed) return;
        dismissTransientDialogs(false);
        rebuildUiPreservingState();
        if (chooserVisible && modeDialog != null) {
            showModeDialog();
        }
    }
    @Override
    protected void onResume() {
        super.onResume();
        activityActive = true;
        if (!chooserVisible) scheduleStatusPoll(250);
    }
    @Override
    protected void onPause() {
        activityActive = false;
        uiHandler.removeCallbacks(statusPollRunnable);
        super.onPause();
    }
    @Override
    protected void onDestroy() {
        destroyed = true;
        activityActive = false;
                unregisterUsbReceiver();
                unregisterInternalModeSyncReceiver();
                dismissTransientDialogs(true);
        try {
            DatagramSocket socket = querySocket;
            querySocket = null;
            if (socket != null) socket.close();
        } catch (Exception ignored) {
        }
        uiHandler.removeCallbacksAndMessages(null);
        executor.shutdownNow();
        super.onDestroy();
    }
    private void applyPalette() {
        if (darkMode) {
            COLOR_BG = Color.parseColor("#0F172A");
            COLOR_CARD = Color.parseColor("#16223A");
            COLOR_CARD_SOFT = Color.parseColor("#1C2B48");
            COLOR_TEXT = Color.parseColor("#EEF3FC");
            COLOR_MUTED = Color.parseColor("#94A3B8");
            COLOR_ACCENT = Color.parseColor("#4F8CFF");
            COLOR_ACCENT_DARK = Color.parseColor("#3B74E8");
            COLOR_BORDER = Color.parseColor("#28385C");
            COLOR_GREEN_BG = Color.parseColor("#14352E");
            COLOR_GREEN_TEXT = Color.parseColor("#34D399");
            COLOR_GREEN_DOT = Color.parseColor("#34D399");
            COLOR_AMBER_BG = Color.parseColor("#3B2F1B");
            COLOR_AMBER_TEXT = Color.parseColor("#FBBF24");
            COLOR_BLUE_SOFT = Color.parseColor("#1D325B");
            COLOR_RED_BG = Color.parseColor("#3B1F2B");
            COLOR_RED_TEXT = Color.parseColor("#FB7185");
            COLOR_RED_STROKE = Color.parseColor("#5B2C3D");
        } else {
            COLOR_BG = Color.parseColor("#F3F6FB");
            COLOR_CARD = Color.parseColor("#FFFFFF");
            COLOR_CARD_SOFT = Color.parseColor("#F5F8FD");
            COLOR_TEXT = Color.parseColor("#0F172A");
            COLOR_MUTED = Color.parseColor("#64748B");
            COLOR_ACCENT = Color.parseColor("#2F6BFF");
            COLOR_ACCENT_DARK = Color.parseColor("#1F55D6");
            COLOR_BORDER = Color.parseColor("#E5ECF6");
            COLOR_GREEN_BG = Color.parseColor("#E7F7EF");
            COLOR_GREEN_TEXT = Color.parseColor("#0D9F5D");
            COLOR_GREEN_DOT = Color.parseColor("#12B76A");
            COLOR_AMBER_BG = Color.parseColor("#FFF4E0");
            COLOR_AMBER_TEXT = Color.parseColor("#B45309");
            COLOR_BLUE_SOFT = Color.parseColor("#EAF1FF");
            COLOR_RED_BG = Color.parseColor("#FFF0F0");
            COLOR_RED_TEXT = Color.parseColor("#E5484D");
            COLOR_RED_STROKE = Color.parseColor("#FFD2D2");
        }
    }
    private void setupWindow() {
        Window window = getWindow();
        window.setBackgroundDrawable(new ColorDrawable(COLOR_BG));
        window.setStatusBarColor(COLOR_BG);
        window.setNavigationBarColor(COLOR_BG);
        window.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_NOTHING);
        int flags = View.SYSTEM_UI_FLAG_LAYOUT_STABLE;
        if (!darkMode) {
            flags |= View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR | View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR;
        }
        window.getDecorView().setSystemUiVisibility(flags);
    }
    private void setupImeOverlayKeepBottomNav(final View root) {
        if (mainScrollView == null || root == null) return;
        final int origPadBottom = mainScrollView.getPaddingBottom();
        root.getViewTreeObserver().addOnGlobalLayoutListener(new android.view.ViewTreeObserver.OnGlobalLayoutListener() {
            @Override
            public void onGlobalLayout() {
                if (destroyed || mainScrollView == null || bottomNavBar == null) return;
                int imeH = 0;
                try {
                    if (android.os.Build.VERSION.SDK_INT >= 30) {
                        android.view.WindowInsets ins = root.getRootWindowInsets();
                        if (ins != null) imeH = ins.getInsets(android.view.WindowInsets.Type.ime()).bottom;
                    }
                } catch (Exception ignored) {}
                if (imeH <= 0) {
                    android.graphics.Rect r = new android.graphics.Rect();
                    root.getWindowVisibleDisplayFrame(r);
                    int diff = root.getHeight() - r.bottom;
                    if (diff > dp(100)) imeH = diff;
                }
                if (imeH <= dp(80)) {
                    if (mainScrollView.getPaddingBottom() != origPadBottom) {
                        mainScrollView.setPadding(mainScrollView.getPaddingLeft(), mainScrollView.getPaddingTop(), mainScrollView.getPaddingRight(), origPadBottom);
                    }
                    return;
                }
                // Pad ONLY the content ScrollView so content can scroll above keyboard;
                // bottomNavBar and its container stay untouched at screen bottom under the keyboard.
                if (mainScrollView.getPaddingBottom() != origPadBottom + imeH) {
                    mainScrollView.setPadding(mainScrollView.getPaddingLeft(), mainScrollView.getPaddingTop(), mainScrollView.getPaddingRight(), origPadBottom + imeH);
                }
                final View focused = getCurrentFocus();
                if (focused != null && focused instanceof EditText) {
                    final int finalImeH = imeH;
                    mainScrollView.postDelayed(new Runnable() {
                        @Override
                        public void run() {
                            if (destroyed || mainScrollView == null || focused == null) return;
                            int[] loc = new int[2];
                            focused.getLocationInWindow(loc);
                            int focusBottom = loc[1] + focused.getHeight();
                            int kbTop = root.getHeight() - finalImeH;
                            int overlap = focusBottom - kbTop + dp(20);
                            if (overlap > 0) mainScrollView.smoothScrollBy(0, overlap);
                        }
                    }, 60);
                }
            }
        });
    }
    private int dp(int value) {
        return (int) TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, value, getResources().getDisplayMetrics());
    }
    private TextView makeText(String text, float sp, int color, boolean bold) {
        TextView view = new TextView(this);
        view.setText(text);
        view.setTextSize(TypedValue.COMPLEX_UNIT_SP, sp);
        view.setTextColor(color);
        view.setLineSpacing(dp(3), 1.05f);
        view.setTypeface(bold ? Typeface.create("sans-serif-medium", Typeface.BOLD) : Typeface.create("sans-serif", Typeface.NORMAL));
        return view;
    }
    private LinearLayout makeCard() {
        LinearLayout card = new LinearLayout(this);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(18), dp(17), dp(18), dp(18));
        card.setBackground(rounded(COLOR_CARD, 24, 1, COLOR_BORDER));
        card.setElevation(darkMode ? 0 : dp(1));
        return card;
    }
    private GradientDrawable rounded(int fill, float radiusDp, int strokeWidth, int strokeColor) {
        GradientDrawable drawable = new GradientDrawable();
        drawable.setColor(fill);
        drawable.setCornerRadius(dp(Math.round(radiusDp)));
        if (strokeWidth > 0) drawable.setStroke(dp(strokeWidth), strokeColor);
        return drawable;
    }
    private GradientDrawable oval(int fill) {
        GradientDrawable drawable = new GradientDrawable();
        drawable.setShape(GradientDrawable.OVAL);
        drawable.setColor(fill);
        return drawable;
    }
    private GradientDrawable heroGradient() {
        GradientDrawable drawable = new GradientDrawable(GradientDrawable.Orientation.LEFT_RIGHT, new int[]{HERO_START, HERO_END});
        drawable.setCornerRadius(dp(26));
        return drawable;
    }
    private Drawable stateBackground(int normalFill, int pressedFill, float radiusDp, int strokeWidth, int strokeColor) {
        StateListDrawable states = new StateListDrawable();
        states.addState(new int[]{android.R.attr.state_pressed}, rounded(pressedFill, radiusDp, strokeWidth, strokeColor));
        states.addState(new int[]{}, rounded(normalFill, radiusDp, strokeWidth, strokeColor));
        return states;
    }
    private void installPressFeedback(final Button button) {
        button.setOnTouchListener(new View.OnTouchListener() {
            @Override
            public boolean onTouch(View v, MotionEvent event) {
                int action = event.getActionMasked();
                if (action == MotionEvent.ACTION_DOWN && v.isEnabled()) {
                    v.animate().cancel();
                    v.animate().scaleX(0.975f).scaleY(0.975f).setDuration(65).start();
                } else if (action == MotionEvent.ACTION_UP || action == MotionEvent.ACTION_CANCEL) {
                    v.animate().cancel();
                    v.animate().scaleX(1f).scaleY(1f).setDuration(110).start();
                }
                return false;
            }
        });
    }
    private LinearLayout.LayoutParams matchWrap(int topMarginDp) {
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        params.topMargin = dp(topMarginDp);
        return params;
    }
    private LinearLayout.LayoutParams matchHeight(int heightDp, int topMarginDp) {
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(heightDp));
        params.topMargin = dp(topMarginDp);
        return params;
    }
    private LinearLayout.LayoutParams wrapSelf(int topMarginDp) {
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        params.topMargin = dp(topMarginDp);
        return params;
    }
    private void styleButton(Button button, int normalFill, int pressedFill, float radiusDp, int strokeW, int strokeColor, int textColor, float textSp) {
        button.setAllCaps(false);
        button.setTextSize(TypedValue.COMPLEX_UNIT_SP, textSp);
        button.setTypeface(Typeface.create("sans-serif-medium", Typeface.BOLD));
        button.setGravity(Gravity.CENTER);
        button.setTextColor(textColor);
        button.setMinHeight(0);
        button.setMinimumHeight(0);
        button.setMinWidth(0);
        button.setMinimumWidth(0);
        button.setPadding(dp(12), dp(6), dp(12), dp(6));
        button.setBackground(stateBackground(normalFill, pressedFill, radiusDp, strokeW, strokeColor));
        button.setStateListAnimator(null);
    }
    private Button makeButton(String label, boolean primary) {
        Button button = new Button(this);
        button.setText(label);
        if (primary) {
            styleButton(button, COLOR_ACCENT, COLOR_ACCENT_DARK, 14, 0, COLOR_ACCENT, Color.WHITE, 14.5f);
        } else {
            styleButton(button, COLOR_CARD, COLOR_BLUE_SOFT, 14, 1, COLOR_BORDER, COLOR_TEXT, 14.5f);
        }
        button.setMinimumHeight(dp(44));
        installPressFeedback(button);
        return button;
    }
    private Button makeSoftBlueButton(String label) {
        Button button = makeButton(label, false);
        int pressed = darkMode ? Color.parseColor("#264575") : Color.parseColor("#D9E7FF");
        styleButton(button, COLOR_BLUE_SOFT, pressed, 14, 1, darkMode ? COLOR_BORDER : Color.parseColor("#D6E4FF"), COLOR_ACCENT, 14);
        return button;
    }
    private Button makeDangerButton() {
        Button button = makeButton("断开连接", false);
        int pressed = darkMode ? Color.parseColor("#4D2635") : Color.parseColor("#FFE0E0");
        styleButton(button, COLOR_RED_BG, pressed, 14, 1, COLOR_RED_STROKE, COLOR_RED_TEXT, 14);
        return button;
    }
    private Button makeHeroPrimaryButton(String label) {
        Button button = makeButton(label, false);
        styleHeroPrimaryButton(button);
        return button;
    }
    private void styleHeroPrimaryButton(Button button) {
        styleButton(button, Color.WHITE, Color.parseColor("#E8F0FF"), 24, 0, Color.WHITE, Color.parseColor("#1F63FF"), 15);
    }
    private Button makeHeroSecondaryButton(String label) {
        Button button = makeButton(label, false);
        styleHeroSecondaryButton(button);
        return button;
    }
    private void styleHeroSecondaryButton(Button button) {
        styleButton(button, Color.parseColor("#26FFFFFF"), Color.parseColor("#40FFFFFF"), 22, 1, HERO_STROKE, HERO_TEXT, 13.5f);
    }
    private Button makeSmallButton(String label) {
        Button button = makeButton(label, false);
        styleButton(button, COLOR_CARD_SOFT, COLOR_BLUE_SOFT, 14, 1, COLOR_BORDER, COLOR_TEXT, 22);
        button.setPadding(0, 0, 0, 0);
        return button;
    }
    private LinearLayout addCardHeader(LinearLayout card, String title, int iconRes, int iconTint, int iconBg) {
        LinearLayout row = new LinearLayout(this);
        row.setOrientation(LinearLayout.HORIZONTAL);
        row.setGravity(Gravity.CENTER_VERTICAL);
        if (iconRes != 0) {
            FrameLayout badge = new FrameLayout(this);
            badge.setBackground(rounded(iconBg, 12, 0, iconBg));
            ImageView icon = new ImageView(this);
            icon.setImageResource(iconRes);
            icon.setColorFilter(iconTint);
            badge.addView(icon, new FrameLayout.LayoutParams(dp(22), dp(22), Gravity.CENTER));
            LinearLayout.LayoutParams badgeLp = new LinearLayout.LayoutParams(dp(38), dp(38));
            badgeLp.rightMargin = dp(11);
            row.addView(badge, badgeLp);
        }
        TextView titleView = makeText(title, 16.5f, COLOR_TEXT, true);
        row.addView(titleView, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
        card.addView(row, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        return row;
    }
    private Drawable makeSwitchTrack() {
        StateListDrawable states = new StateListDrawable();
        GradientDrawable on = rounded(darkMode ? COLOR_ACCENT : Color.parseColor("#2F6BFF"), 14, 0, 0);
        on.setSize(dp(42), dp(25));
        GradientDrawable off = rounded(darkMode ? Color.parseColor("#334155") : Color.parseColor("#CBD5E1"), 14, 0, 0);
        off.setSize(dp(42), dp(25));
        states.addState(new int[]{android.R.attr.state_checked}, on);
        states.addState(new int[]{}, off);
        return states;
    }
    private Drawable makeSwitchThumb() {
        GradientDrawable thumb = oval(Color.WHITE);
        thumb.setSize(dp(19), dp(19));
        return thumb;
    }
    private void setDarkMode(boolean enabled) {
        if (darkMode == enabled) return;
        darkMode = enabled;
        if (prefs != null) prefs.edit().putBoolean(PREF_DARK_MODE, darkMode).apply();
        applyPalette();
        setupWindow();
        dismissTransientDialogs(true);
        rebuildUiPreservingState();
        if (chooserVisible) showModeDialog();
    }
    private void rebuildUiPreservingState() {
        if (destroyed) return;
        int savedScrollY = mainScrollView != null ? mainScrollView.getScrollY() : 0;
        String savedPortText = portInput != null ? portInput.getText().toString() : String.valueOf(port);
        String savedLmCode = guideLmCodeInput != null ? guideLmCodeInput.getText().toString() : "";
        buildUi();
        if (portInput != null && savedPortText != null && savedPortText.length() > 0) {
            portInput.setText(savedPortText);
            portInput.setSelection(portInput.getText().length());
        }
        if (guideLmCodeInput != null && savedLmCode != null && savedLmCode.length() > 0) {
            guideLmCodeInput.setText(savedLmCode);
            guideLmCodeInput.setSelection(guideLmCodeInput.getText().length());
        }
        renderGuideStep();
        if (chooserVisible) {
            renderModeChooser();
        } else if (busy.get()) {
            renderWorkingState();
        } else if (lastResult != null) {
            renderResult(lastResult);
        } else {
            renderWorkingState();
        }
        updateIpText();
        applyLiveUi();
        final int targetScroll = savedScrollY;
        if (mainScrollView != null) {
            mainScrollView.post(new Runnable() {
                @Override
                public void run() {
                    if (mainScrollView != null && !destroyed) mainScrollView.scrollTo(0, targetScroll);
                }
            });
        }
    }
    private void dismissTransientDialogs(boolean dismissModeDialog) {
        dismissKeyboard();
        try {
            if (transientDialog != null && transientDialog.isShowing()) transientDialog.dismiss();
        } catch (Exception ignored) {
        }
        transientDialog = null;
        if (dismissModeDialog) {
            try {
                if (modeDialog != null && modeDialog.isShowing()) modeDialog.dismiss();
            } catch (Exception ignored) {
            }
            modeDialog = null;
        }
    }
    private boolean isWideLayout() {
        Configuration config = getResources().getConfiguration();
        return config.screenWidthDp >= 840
                || (config.orientation == Configuration.ORIENTATION_LANDSCAPE && config.screenWidthDp >= 720);
    }
    private void buildUi() {
        boolean wide = isWideLayout();
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(COLOR_BG);
        FrameLayout pageHost = new FrameLayout(this);
        pageHost.setBackgroundColor(COLOR_BG);
        LinearLayout[] pageBodies = new LinearLayout[3];
        tabPages = new ScrollView[3];
        for (int pIdx = 0; pIdx < 3; pIdx++) {
            ScrollView psv = new ScrollView(this);
            psv.setFillViewport(true);
            psv.setBackgroundColor(COLOR_BG);
            psv.setVerticalScrollBarEnabled(false);
            psv.setClipToPadding(false);
            LinearLayout pbody = new LinearLayout(this);
            pbody.setOrientation(LinearLayout.VERTICAL);
            pbody.setPadding(dp(wide ? 24 : 16), dp(14), dp(wide ? 24 : 16), dp(20));
            psv.addView(pbody, new ScrollView.LayoutParams(ScrollView.LayoutParams.MATCH_PARENT, ScrollView.LayoutParams.WRAP_CONTENT));
            pageHost.addView(psv, new FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.MATCH_PARENT));
            tabPages[pIdx] = psv;
            pageBodies[pIdx] = pbody;
        }
        // 1. 顶部头部（跨 Tab 常驻）：圆角 App Logo + 标题副标题 + 夜间模式开关胶囊
        LinearLayout header = new LinearLayout(this);
        header.setBackgroundColor(COLOR_BG);
        header.setPadding(dp(wide ? 24 : 16), dp(14), dp(wide ? 24 : 16), dp(10));
        header.setOrientation(LinearLayout.HORIZONTAL);
        header.setGravity(Gravity.CENTER_VERTICAL);
        ImageView appIcon = new ImageView(this);
        appIcon.setImageResource(R.drawable.ic_launcher);
        int iconSize = dp(wide ? 56 : 50);
        appIcon.setClipToOutline(true);
        appIcon.setOutlineProvider(new ViewOutlineProvider() {
            @Override
            public void getOutline(View view, Outline outline) {
                outline.setRoundRect(0, 0, view.getWidth(), view.getHeight(), dp(15));
            }
        });
        header.addView(appIcon, new LinearLayout.LayoutParams(iconSize, iconSize));
        LinearLayout titleCol = new LinearLayout(this);
        titleCol.setOrientation(LinearLayout.VERTICAL);
        LinearLayout.LayoutParams titleColLp = new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f);
        titleColLp.leftMargin = dp(13);
        titleColLp.rightMargin = dp(8);
        header.addView(titleCol, titleColLp);
        titleCol.addView(makeText("连镜助手", wide ? 25 : 22, COLOR_TEXT, true));
        titleCol.addView(makeText("LinkMirror · 连接安卓设备与电脑", 13, COLOR_MUTED, false), matchWrap(2));
        LinearLayout darkPill = new LinearLayout(this);
        darkPill.setOrientation(LinearLayout.HORIZONTAL);
        darkPill.setGravity(Gravity.CENTER_VERTICAL);
        darkPill.setPadding(dp(10), dp(5), dp(6), dp(5));
        darkPill.setBackground(stateBackground(COLOR_CARD, COLOR_BLUE_SOFT, 22, 1, COLOR_BORDER));
        darkPill.setClickable(true);
        darkPill.setFocusable(true);
        darkModeIcon = new ImageView(this);
        darkModeIcon.setImageResource(darkMode ? R.drawable.ic_sun : R.drawable.ic_moon);
        darkModeIcon.setColorFilter(COLOR_ACCENT);
        darkPill.addView(darkModeIcon, new LinearLayout.LayoutParams(dp(15), dp(15)));
        TextView darkLabel = makeText("夜间模式", 12, COLOR_TEXT, true);
        LinearLayout.LayoutParams darkLabelLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        darkLabelLp.leftMargin = dp(5);
        darkPill.addView(darkLabel, darkLabelLp);
        darkModeSwitch = new Switch(this);
        darkModeSwitch.setContentDescription("夜间模式");
        darkModeSwitch.setSwitchMinWidth(dp(40));
        darkModeSwitch.setThumbDrawable(makeSwitchThumb());
        darkModeSwitch.setTrackDrawable(makeSwitchTrack());
        darkModeSwitch.setSplitTrack(false);
        darkModeSwitch.setPadding(dp(8), 0, 0, 0);
        updatingDarkSwitch = true;
        darkModeSwitch.setChecked(darkMode);
        updatingDarkSwitch = false;
        darkModeSwitch.setOnCheckedChangeListener(new CompoundButton.OnCheckedChangeListener() {
            @Override
            public void onCheckedChanged(CompoundButton buttonView, boolean isChecked) {
                if (updatingDarkSwitch) return;
                setDarkMode(isChecked);
            }
        });
        darkPill.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                if (darkModeSwitch != null) darkModeSwitch.toggle();
            }
        });
                LinearLayout langPill = new LinearLayout(this);
                langPill.setOrientation(LinearLayout.HORIZONTAL);
                langPill.setGravity(Gravity.CENTER);
                        langPill.setPadding(dp(12), dp(5), dp(12), dp(5));
                        langPill.setMinimumWidth(dp(50));
                langPill.setBackground(stateBackground(COLOR_CARD, COLOR_BLUE_SOFT, 22, 1, COLOR_BORDER));
                langPill.setClickable(true);
                langPill.setFocusable(true);
                langSwitchLabel = makeText(L10n.isEn() ? "中" : "EN", 12, COLOR_ACCENT, true);
                langPill.addView(langSwitchLabel, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT));
                langPill.setOnClickListener(new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        L10n.toggle();
                        langSwitchLabel.setText(L10n.isEn() ? "中" : "EN");
                        rebuildUiPreservingState();
                        if (chooserVisible) renderModeChooser();
                        applyLanguageOverlay();
                        L10n.applyAll(MainActivity.this);
                    }
                });
                LinearLayout.LayoutParams langLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, dp(40));
                langLp.rightMargin = dp(8);
                header.addView(langPill, langLp);
                header.addView(darkPill, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, dp(40)));
        root.addView(header, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        root.addView(pageHost, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, 0, 1f));
        // 2. 连接状态 Hero 卡：蓝色渐变 + 胶囊徽标 + 在线圆点 + 胶囊按钮
        LinearLayout statusCard = makeCard();
        statusCard.setPadding(dp(20), dp(20), dp(20), dp(20));
        statusCard.setBackground(heroGradient());
        statusCard.setElevation(darkMode ? 0 : dp(3));
        badgeText = makeText("正在检测 Root…", 12, HERO_TEXT, true);
        badgeText.setPadding(dp(11), dp(5), dp(11), dp(5));
        badgeText.setBackground(rounded(HERO_PILL_BG, 15, 1, HERO_STROKE));
        statusCard.addView(badgeText, wrapSelf(0));
        LinearLayout heroTitleRow = new LinearLayout(this);
        heroTitleRow.setOrientation(LinearLayout.HORIZONTAL);
        heroTitleRow.setGravity(Gravity.CENTER_VERTICAL);
        statusDot = new View(this);
        statusDot.setBackground(oval(Color.parseColor("#4ADE80")));
        LinearLayout.LayoutParams dotLp = new LinearLayout.LayoutParams(dp(10), dp(10));
        dotLp.rightMargin = dp(9);
        heroTitleRow.addView(statusDot, dotLp);
        statusText = makeText("正在准备…", 23, HERO_TEXT, true);
        heroTitleRow.addView(statusText, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
        statusCard.addView(heroTitleRow, matchWrap(14));
        detailText = makeText("", 13, HERO_MUTED, false);
        detailText.setLineSpacing(dp(4), 1.08f);
        statusCard.addView(detailText, matchWrap(8));
        actionRow = new LinearLayout(this);
        actionRow.setOrientation(LinearLayout.HORIZONTAL);
        actionRow.setBaselineAligned(false);
        actionRow.setGravity(Gravity.CENTER_VERTICAL);
        statusCard.addView(actionRow, matchWrap(16));
        connectButton = makeHeroPrimaryButton("正在连接…");
        connectButton.setEnabled(false);
        connectButton.setAlpha(0.6f);
        connectButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                if (isAdbMode() || isUsbMode() || forceNoRoot) {
                    scheduleStatusPoll(120);
                    updateIpText();
                    applyLiveUi();
                } else {
                    startEnsure();
                }
            }
        });
        actionRow.addView(connectButton, new LinearLayout.LayoutParams(0, dp(48), 1f));
        disconnectButton = makeHeroSecondaryButton("断开连接");
        disconnectButton.setVisibility(View.GONE);
        disconnectButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                confirmDisconnectAndUnpair();
            }
        });
        LinearLayout.LayoutParams discLp = new LinearLayout.LayoutParams(dp(108), dp(48));
        discLp.leftMargin = dp(10);
        actionRow.addView(disconnectButton, discLp);
        modeSwitchButton = makeHeroSecondaryButton("切换连接方式");
        modeSwitchButton.setVisibility(View.GONE);
        modeSwitchButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                showModeChooser();
            }
        });
                statusCard.addView(modeSwitchButton, matchHeight(40, 10));
                TextView pairCodeHeroBtn = makeHeroPrimaryButton("配对码");
                pairCodeHeroBtn.setContentDescription("配对码");
                pairCodeHeroBtn.setOnClickListener(new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        showPairDialog();
                    }
                });
                statusCard.addView(pairCodeHeroBtn, matchHeight(46, 10));
        // 内嵌选择区作为弹窗关闭后的兜底（首次未选模式时也可直接点击）
        modeChooserRow = new LinearLayout(this);
        modeChooserRow.setOrientation(LinearLayout.VERTICAL);
        modeChooserRow.setPadding(dp(14), dp(13), dp(14), dp(14));
        modeChooserRow.setBackground(rounded(Color.parseColor("#24FFFFFF"), 20, 1, HERO_STROKE));
        modeChooserRow.setVisibility(View.GONE);
        modeChooserLabel = makeText("请选择连接方式（选择后会记住，之后可随时切换）", 12, HERO_TEXT, true);
        modeChooserRow.addView(modeChooserLabel, matchWrap(0));
        modeUsbButton = makeHeroPrimaryButton("USB 数据线连接（有线最简单）");
        modeUsbButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                chooseUsbMode();
            }
        });
        LinearLayout.LayoutParams modeUsbLp = matchWrap(8);
        modeUsbLp.height = dp(46);
        modeChooserRow.addView(modeUsbButton, modeUsbLp);
        modeAdbButton = makeHeroSecondaryButton("Wi-Fi 无线 · ADB 手动（免 Root）");
        modeAdbButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                chooseAdbMode();
            }
        });
        LinearLayout.LayoutParams modeAdbLp = matchWrap(8);
        modeAdbLp.height = dp(46);
        modeChooserRow.addView(modeAdbButton, modeAdbLp);
        modeRootButton = makeHeroSecondaryButton("Wi-Fi 无线 · Root 自动");
        modeRootButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                chooseRootMode();
            }
        });
        LinearLayout.LayoutParams modeRootLp = matchWrap(8);
        modeRootLp.height = dp(46);
        modeChooserRow.addView(modeRootButton, modeRootLp);
        statusCard.addView(modeChooserRow, matchWrap(14));
        // 3. 设备实时状态：2 列紧凑指标块（圆角浅底 + 指标小字 + 状态色粗体值）
        liveCard = makeCard();
        LinearLayout liveHeader = addCardHeader(liveCard, "实时状态", 0, COLOR_ACCENT, COLOR_BLUE_SOFT);
        TextView liveTag = makeText("LIVE · 实时刷新", 11, COLOR_GREEN_TEXT, true);
        liveTag.setPadding(dp(9), dp(4), dp(9), dp(4));
        liveTag.setBackground(rounded(COLOR_GREEN_BG, 12, 0, COLOR_GREEN_BG));
        liveHeader.addView(liveTag, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        LinearLayout pair1 = makeStatusPair(liveCard, 12);
        liveModeValue = addStatusTile(pair1, "连接模式", "ADB 手动 · 不申请 root");
        liveModeRow = (LinearLayout) liveModeValue.getParent();
        liveModeRow.setVisibility(View.GONE);
        liveRootValue = addStatusTile(pair1, "Root 权限", "检测中…");
        liveRootRow = (LinearLayout) liveRootValue.getParent();
        LinearLayout pair2 = makeStatusPair(liveCard, 10);
        liveDebugValue = addStatusTile(pair2, "系统 USB 调试", "检测中…");
        liveDebugRow = (LinearLayout) liveDebugValue.getParent();
        liveWirelessValue = addStatusTile(pair2, "无线调试", "检测中…");
        liveWirelessRow = (LinearLayout) liveWirelessValue.getParent();
        LinearLayout pair3 = makeStatusPair(liveCard, 10);
        liveAdbdValue = addStatusTile(pair3, "adbd 服务", "检测中…");
        liveAdbdRow = (LinearLayout) liveAdbdValue.getParent();
        livePortValue = addStatusTile(pair3, "ADB 端口", "检测中…");
        livePortRow = (LinearLayout) livePortValue.getParent();
        LinearLayout pair4 = makeStatusPair(liveCard, 10);
        livePcValue = addStatusTile(pair4, "电脑连接", "检测中…");
        livePcRow = (LinearLayout) livePcValue.getParent();
        ipTile = buildIpTile(pair4);
        LinearLayout pair5 = makeStatusPair(liveCard, 10);
        liveUsbValue = addStatusTile(pair5, "USB 有线", "未连接数据线");
                liveSecValue = null;
        // Put the 4 most frequently checked tiles (PC link, Wi-Fi IP, USB cable, link security)
        // in rows 1-2 so portrait phones show them on the first screen without scrolling.
        LinearLayout[] visualOrder = new LinearLayout[]{pair4, pair5, pair1, pair3, pair2};
        for (int i = 0; i < visualOrder.length; i++) {
            liveCard.removeView(visualOrder[i]);
            liveCard.addView(visualOrder[i]);
        }
        livePairRows = visualOrder;
        // 4. 电脑端整机投屏卡片（独立显示器+信号徽标）
        LinearLayout pcCard = makeCard();
        addCardHeader(pcCard, "电脑端整机投屏", R.drawable.ic_whole_mirror, COLOR_ACCENT, COLOR_BLUE_SOFT);
        mirrorStatusText = makeText("", 13, COLOR_MUTED, false);
        pcCard.addView(mirrorStatusText, matchWrap(10));
        LinearLayout pcButtonRow = new LinearLayout(this);
        pcButtonRow.setOrientation(LinearLayout.HORIZONTAL);
        pcCard.addView(pcButtonRow, matchWrap(12));
        mirrorButton = makeButton("整机投屏", true);
        mirrorButton.setPadding(dp(6), dp(6), dp(6), dp(6));
        mirrorButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                requestPcAction(pcMirrorOpen ? "close" : "open");
            }
        });
        pcButtonRow.addView(mirrorButton, new LinearLayout.LayoutParams(0, dp(48), 1f));
        fullscreenButton = makeButton("全屏", false);
        fullscreenButton.setPadding(dp(6), dp(6), dp(6), dp(6));
        fullscreenButton.setTextColor(COLOR_ACCENT);
        fullscreenButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                requestPcAction("fullscreen_toggle");
            }
        });
        LinearLayout.LayoutParams fullscreenLp = new LinearLayout.LayoutParams(0, dp(48), 1f);
        fullscreenLp.leftMargin = dp(10);
        pcButtonRow.addView(fullscreenButton, fullscreenLp);
                // 4b. 投屏音频卡片：三档切换（仅电脑 / 仅设备 / 两边同时）
                audioCard = makeCard();
                addCardHeader(audioCard, "投屏音频", 0, COLOR_ACCENT, COLOR_BLUE_SOFT);
                audioStatusText = makeText("选择电脑端投屏声音输出（切换后自动重开投屏窗口）", 12, COLOR_MUTED, false);
                audioCard.addView(audioStatusText, matchWrap(8));
                LinearLayout audioRow = new LinearLayout(this);
                audioRow.setOrientation(LinearLayout.HORIZONTAL);
                audioCard.addView(audioRow, matchWrap(12));
                String[] audioLabels = new String[]{"仅电脑", "仅设备", "两边同时"};
                final String[] audioModes = new String[]{"computer", "tablet", "both"};
                audioModeButtons = new Button[3];
                for (int ai = 0; ai < 3; ai++) {
                    final String mode = audioModes[ai];
                    Button ab = makeButton(audioLabels[ai], false);
                    ab.setTextSize(TypedValue.COMPLEX_UNIT_SP, 12.5f);
                    ab.setPadding(dp(4), dp(6), dp(4), dp(6));
                    ab.setContentDescription("audio-mode-" + mode);
                    ab.setOnClickListener(new View.OnClickListener() {
                        @Override
                        public void onClick(View v) {
                            if (audioModeUi.equals(mode)) return;
                            if (!isPcLinkedFresh()) {
                                requestPcAction("audio_" + mode);
                                return;
                            }
                            audioModePending = mode;
                            requestPcAction("audio_" + mode);
                            applyAudioModeUi();
                        }
                    });
                    audioModeButtons[ai] = ab;
                    LinearLayout.LayoutParams alp = new LinearLayout.LayoutParams(0, dp(42), 1f);
                    if (ai > 0) alp.leftMargin = dp(7);
                    audioRow.addView(ab, alp);
                }
                // 5. 电脑电源卡片：浅蓝睡眠 + 浅红关机
                LinearLayout powerCard = makeCard();
        addCardHeader(powerCard, "电脑电源", R.drawable.ic_power, COLOR_ACCENT, COLOR_BLUE_SOFT);
        powerStatusText = makeText("", 13, COLOR_MUTED, false);
        powerCard.addView(powerStatusText, matchWrap(10));
        LinearLayout powerRow = new LinearLayout(this);
        powerRow.setOrientation(LinearLayout.HORIZONTAL);
        powerCard.addView(powerRow, matchWrap(12));
        sleepPcButton = makeSoftBlueButton("电脑睡眠");
        sleepPcButton.setPadding(dp(6), dp(6), dp(6), dp(6));
        sleepPcButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                confirmSleepPc();
            }
        });
        powerRow.addView(sleepPcButton, new LinearLayout.LayoutParams(0, dp(48), 1f));
        shutdownPcButton = makeDangerButton();
        shutdownPcButton.setText("电脑关机");
        shutdownPcButton.setPadding(dp(6), dp(6), dp(6), dp(6));
        shutdownPcButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                confirmShutdownPc();
            }
        });
        LinearLayout.LayoutParams shutdownLp = new LinearLayout.LayoutParams(0, dp(48), 1f);
        shutdownLp.leftMargin = dp(10);
        powerRow.addView(shutdownPcButton, shutdownLp);
        // 6. ADB 端口设置卡片：步进器 + 应用并重连
        portCard = makeCard();
        portCard.setVisibility(View.GONE);
        addCardHeader(portCard, "ADB 端口设置", 0, COLOR_ACCENT, COLOR_BLUE_SOFT);
        LinearLayout portRow = new LinearLayout(this);
        portRow.setOrientation(LinearLayout.HORIZONTAL);
        portRow.setGravity(Gravity.CENTER_VERTICAL);
        portCard.addView(portRow, matchWrap(12));
        portMinusButton = makeSmallButton("−");
        portMinusButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                stepPort(-1);
            }
        });
        portRow.addView(portMinusButton, new LinearLayout.LayoutParams(dp(48), dp(48)));
        portInput = new EditText(this);
        portInput.setInputType(InputType.TYPE_CLASS_NUMBER);
        portInput.setText(String.valueOf(port));
        portInput.setTextSize(TypedValue.COMPLEX_UNIT_SP, 18);
        portInput.setTypeface(Typeface.create("monospace", Typeface.BOLD));
        portInput.setTextColor(COLOR_TEXT);
        portInput.setHintTextColor(COLOR_MUTED);
        portInput.setGravity(Gravity.CENTER);
        portInput.setSingleLine(true);
        portInput.setSelectAllOnFocus(true);
        portInput.setPadding(dp(6), 0, dp(6), 0);
        portInput.setBackground(stateBackground(COLOR_CARD_SOFT, COLOR_BLUE_SOFT, 14, 1, COLOR_BORDER));
        LinearLayout.LayoutParams inputLp = new LinearLayout.LayoutParams(0, dp(48), 1f);
        inputLp.leftMargin = dp(10);
        inputLp.rightMargin = dp(10);
        portRow.addView(portInput, inputLp);
        portPlusButton = makeSmallButton("+");
        portPlusButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                stepPort(1);
            }
        });
        portRow.addView(portPlusButton, new LinearLayout.LayoutParams(dp(48), dp(48)));
        LinearLayout portApplyRow = new LinearLayout(this);
        portApplyRow.setOrientation(LinearLayout.HORIZONTAL);
        portApplyRow.setGravity(Gravity.CENTER_VERTICAL);
        portCard.addView(portApplyRow, matchWrap(12));
        TextView portHint = makeText("范围 1024–65535，默认 5555", 12, COLOR_MUTED, false);
        portApplyRow.addView(portHint, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
        portApplyButton = makeButton("应用并重连", true);
        portApplyButton.setTextSize(TypedValue.COMPLEX_UNIT_SP, 14);
        portApplyButton.setPadding(dp(16), dp(4), dp(16), dp(4));
        portApplyButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                applyPortFromInput();
            }
        });
        LinearLayout.LayoutParams applyLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, dp(42));
        applyLp.leftMargin = dp(10);
        portApplyRow.addView(portApplyButton, applyLp);
        // 7. 首次连接引导卡（USB 有线 3 步 / Wi-Fi ADB 手动 4 步 / Root 配对收尾；配对码内嵌最后一步）
        guideCard = makeCard();
        guideCard.setVisibility(View.GONE);
        LinearLayout guideHeaderRow = addCardHeader(guideCard, "连接引导", 0, COLOR_ACCENT, COLOR_BLUE_SOFT);
        for (int i = 0; i < guideHeaderRow.getChildCount(); i++) {
            if (guideHeaderRow.getChildAt(i) instanceof TextView) {
                guideHeaderTitle = (TextView) guideHeaderRow.getChildAt(i);
                break;
            }
        }
        guideStepProgress = makeText("步骤 1 / 4", 12, COLOR_ACCENT, true);
        guideStepProgress.setPadding(dp(10), dp(4), dp(10), dp(4));
        guideStepProgress.setBackground(rounded(COLOR_BLUE_SOFT, 12, 0, COLOR_BLUE_SOFT));
        guideCard.addView(guideStepProgress, wrapSelf(12));
        guideStepTitle = makeText("", 18, COLOR_TEXT, true);
        guideCard.addView(guideStepTitle, matchWrap(8));
        guideStepBody = makeText("", 13, COLOR_MUTED, false);
        guideCard.addView(guideStepBody, matchWrap(6));
        guideSettingsButton = makeSoftBlueButton("打开开发者选项");
        guideSettingsButton.setTextSize(TypedValue.COMPLEX_UNIT_SP, 14);
        guideSettingsButton.setContentDescription("guide-settings-button");
        guideSettingsButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                onGuideSettingsClick();
            }
        });
        guideCard.addView(guideSettingsButton, matchHeight(44, 12));
        guideExtraPanel = new LinearLayout(this);
        guideExtraPanel.setOrientation(LinearLayout.VERTICAL);
        guideExtraPanel.setVisibility(View.GONE);
        guideCard.addView(guideExtraPanel, matchWrap(10));
        guideExtraStatus = makeText("", 13, COLOR_MUTED, false);
        guideExtraStatus.setContentDescription("guide-extra-status");
        guideExtraStatus.setPadding(dp(12), dp(10), dp(12), dp(10));
        guideExtraStatus.setBackground(rounded(COLOR_CARD_SOFT, 12, 1, COLOR_BORDER));
        guideExtraPanel.addView(guideExtraStatus, matchWrap(4));
        guideUsbPairToggleButton = makeSoftBlueButton("开启手机遥控（可选安全配对）▾");
        guideUsbPairToggleButton.setTextSize(TypedValue.COMPLEX_UNIT_SP, 13);
        guideUsbPairToggleButton.setContentDescription("usb-toggle-pair");
        guideUsbPairToggleButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                usbPairExpanded = !usbPairExpanded;
                renderGuideStep();
            }
        });
        guideExtraPanel.addView(guideUsbPairToggleButton, matchHeight(42, 10));

        guideInlinePairPanel = new LinearLayout(this);
        guideInlinePairPanel.setOrientation(LinearLayout.VERTICAL);
        guideInlinePairPanel.setVisibility(View.GONE);
        guideInlinePairPanel.setContentDescription("inline-pair-panel");
        guideCard.addView(guideInlinePairPanel, matchWrap(10));
        LinearLayout lmBox = new LinearLayout(this);
        lmBox.setOrientation(LinearLayout.VERTICAL);
        lmBox.setPadding(dp(12), dp(10), dp(12), dp(10));
        lmBox.setBackground(rounded(COLOR_BLUE_SOFT, 12, 0, COLOR_BLUE_SOFT));
        lmBox.addView(makeText("1. 下方大号数字是本机配对码，请在电脑上输入（不用在本机打字）\n2. 在电脑左下角点「添加设备」，在窗口②输入这 6 位\n3. 配对后防火墙只放行这台电脑连接，日常投屏不用重复输码", 12, COLOR_TEXT, false));
        guideInlinePairPanel.addView(lmBox, matchWrap(10));
        guideLmCodeInput = makeGuideInput("输入电脑显示的 6 位配对码", "", true);
        guideLmCodeInput.setTextSize(TypedValue.COMPLEX_UNIT_SP, 20);
        guideLmCodeInput.setGravity(Gravity.CENTER);
        guideLmCodeInput.setTypeface(Typeface.create("monospace", Typeface.BOLD));
        guideLmCodeInput.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(6)});
        guideLmCodeInput.setImeOptions(android.view.inputmethod.EditorInfo.IME_ACTION_GO);
        guideLmCodeInput.setContentDescription("inline-pair-code");
        guideInlinePairPanel.addView(guideLmCodeInput, matchHeight(50, 2));
        guideLmCodeInput.setVisibility(View.GONE);
        pairCodeBigInline = makeText("------", 36, COLOR_ACCENT, true);
        pairCodeBigInline.setGravity(Gravity.CENTER);
        pairCodeBigInline.setTypeface(Typeface.create("monospace", Typeface.BOLD));
        pairCodeBigInline.setBackground(rounded(COLOR_CARD_SOFT, 16, 1, COLOR_BORDER));
        pairCodeBigInline.setContentDescription("phone-pair-code-inline");
        pairCodeBigInline.setLetterSpacing(0.12f);
        guideInlinePairPanel.addView(pairCodeBigInline, matchHeight(68, 8));
        guideLmIpToggle = makeText("电脑 IP：自动识别（点此修改）", 12, COLOR_ACCENT, false);
        guideLmIpToggle.setContentDescription("inline-pair-ip-toggle");
        guideLmIpToggle.setPadding(dp(4), dp(8), dp(4), dp(4));
        guideLmIpToggle.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                boolean expand = guideLmIpRow.getVisibility() != View.VISIBLE;
                guideLmIpRow.setVisibility(expand ? View.VISIBLE : View.GONE);
                if (expand && guideLmIpInput != null) {
                    guideLmIpInput.requestFocus();
                    guideLmIpInput.setSelection(guideLmIpInput.getText().length());
                }
            }
        });
        guideInlinePairPanel.addView(guideLmIpToggle, matchWrap(0));
        guideLmIpToggle.setVisibility(View.GONE);
        guideLmIpRow = new LinearLayout(this);
        guideLmIpRow.setOrientation(LinearLayout.HORIZONTAL);
        guideLmIpRow.setGravity(Gravity.CENTER_VERTICAL);
        guideLmIpRow.setVisibility(View.GONE);
        guideLmIpRow.addView(makeText("电脑 IP", 13, COLOR_MUTED, false), new LinearLayout.LayoutParams(dp(62), LinearLayout.LayoutParams.WRAP_CONTENT));
        guideLmIpInput = makeGuideInput("电脑局域网 IP（留空自动广播）", "", false);
        guideLmIpInput.setInputType(InputType.TYPE_CLASS_NUMBER | InputType.TYPE_NUMBER_FLAG_DECIMAL);
        guideLmIpRow.addView(guideLmIpInput, new LinearLayout.LayoutParams(0, dp(44), 1f));
        guideInlinePairPanel.addView(guideLmIpRow, matchWrap(4));
        guideLmIpRow.setVisibility(View.GONE);
        guideLmStatus = makeText("配对码准备中…", 12, COLOR_MUTED, false);
        guideLmStatus.setContentDescription("inline-pair-status");
        guideInlinePairPanel.addView(guideLmStatus, matchWrap(8));
        guideLmPairBtn = makeButton("换一个新的配对码", true);
        guideLmPairBtn.setContentDescription("inline-pair-refresh");
        guideLmPairBtn.setOnClickListener(new View.OnClickListener() {
        @Override
        public void onClick(View v) {
        startPhonePairSession();
        }
        });
        guideInlinePairPanel.addView(guideLmPairBtn, matchHeight(46, 6));
        guideLmCodeInput.setOnEditorActionListener(new TextView.OnEditorActionListener() {
            @Override
            public boolean onEditorAction(TextView v, int actionId, android.view.KeyEvent event) {
                if (actionId == android.view.inputmethod.EditorInfo.IME_ACTION_GO) {
                    triggerInlinePair();
                    return true;
                }
                return false;
            }
        });
        LinearLayout lmFootRow = new LinearLayout(this);
        lmFootRow.setOrientation(LinearLayout.HORIZONTAL);
        guideBackLinkButton = makeSoftBlueButton("‹ 上一步");
        guideBackLinkButton.setTextSize(TypedValue.COMPLEX_UNIT_SP, 12);
        guideBackLinkButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                if (guideStepIndex > 0) {
                    guideStepIndex--;
                    renderGuideStep();
                }
            }
        });
        guideSnoozeLinkButton = makeSoftBlueButton("稍后配对（收起引导）");
        guideSnoozeLinkButton.setTextSize(TypedValue.COMPLEX_UNIT_SP, 12);
        guideSnoozeLinkButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                dismissCurrentGuide();
            }
        });
        lmFootRow.addView(guideBackLinkButton, new LinearLayout.LayoutParams(0, dp(38), 1f));
        LinearLayout.LayoutParams snzLp = new LinearLayout.LayoutParams(0, dp(38), 1.3f);
        snzLp.leftMargin = dp(8);
        lmFootRow.addView(guideSnoozeLinkButton, snzLp);
        guideInlinePairPanel.addView(lmFootRow, matchWrap(10));
        LinearLayout guideNavRow = new LinearLayout(this);
        guideNavRow.setOrientation(LinearLayout.HORIZONTAL);
        guideNavRow.setBaselineAligned(false);
        guidePrevButton = makeButton("上一步", false);
        guideNextButton = makeButton("下一步", true);
        guidePrevButton.setTextSize(TypedValue.COMPLEX_UNIT_SP, 14);
        guideNextButton.setTextSize(TypedValue.COMPLEX_UNIT_SP, 14);
        guidePrevButton.setContentDescription("guide-prev");
        guideNextButton.setContentDescription("guide-next");
        guidePrevButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                stepGuide(-1);
            }
        });
        guideNextButton.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                if (isUsbMode() && guideStepIndex == USB_GUIDE_STEPS - 1) {
                    dismissCurrentGuide();
                } else {
                    stepGuide(1);
                }
            }
        });
        guideNavRow.addView(guidePrevButton, new LinearLayout.LayoutParams(0, dp(46), 1f));
        LinearLayout.LayoutParams nextLp = new LinearLayout.LayoutParams(0, dp(46), 1f);
        nextLp.leftMargin = dp(10);
        guideNavRow.addView(guideNextButton, nextLp);
        guideCard.addView(guideNavRow, matchWrap(14));
        guideNoteText = makeText("配对成功自动收起。", 12, COLOR_AMBER_TEXT, false);
        guideNoteText.setPadding(dp(12), dp(10), dp(12), dp(10));
        guideNoteText.setBackground(rounded(COLOR_AMBER_BG, 12, 0, COLOR_AMBER_BG));
        guideCard.addView(guideNoteText, matchWrap(12));
        // 8. 使用提示：默认收起折叠面板
        tipsCard = makeCard();
        LinearLayout tipsHeader = addCardHeader(tipsCard, "使用提示", 0, COLOR_ACCENT, COLOR_BLUE_SOFT);
        tipsToggleText = makeText(tipsExpanded ? "收起 ▴" : "展开 ▾", 13, COLOR_ACCENT, true);
        tipsToggleText.setPadding(dp(8), dp(4), 0, dp(4));
        tipsHeader.addView(tipsToggleText, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        tipsSummary = makeText("模式选择 · 配对 · 遥控", 12, COLOR_MUTED, false);
        tipsCard.addView(tipsSummary, matchWrap(6));
        tipsBody = makeText("• 手机选哪种连接方式，初次投屏就走哪种。\n• 点上方「配对码」出示配对码给电脑配对。\n• USB 插线直连免配对；断开连接会解除配对。\n• 整机窗口、全屏与电脑电源在「遥控」页操作。\n• 同一局域网使用更稳定，夜间模式在右上角。", 13, COLOR_MUTED, false);
        tipsBody.setLineSpacing(dp(5), 1.08f);
        tipsBody.setVisibility(tipsExpanded ? View.VISIBLE : View.GONE);
        tipsSummary.setVisibility(tipsExpanded ? View.GONE : View.VISIBLE);
        tipsCard.addView(tipsBody, matchWrap(8));
        View.OnClickListener tipsToggle = new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                toggleTips();
            }
        };
        tipsHeader.setOnClickListener(tipsToggle);
        tipsToggleText.setOnClickListener(tipsToggle);
        tipsSummary.setOnClickListener(tipsToggle);
        TextView footer = makeText("连镜助手 v1.2 · LinkMirror\n局域网遥控采用配对加密认证；经典 ADB 端口为明文协议，仅在可信网络开启。", 12, COLOR_MUTED, false);
        footer.setGravity(Gravity.CENTER);
        footer.setLineSpacing(dp(4), 1.1f);
        // 第 1 页「连接」：Hero 状态大卡 + 首次连接引导（紧随 Hero 首屏可见）+ 实时状态
        pageBodies[0].addView(statusCard, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        pageBodies[0].addView(guideCard, matchWrap(14));
        pageBodies[0].addView(liveCard, matchWrap(14));
        // 第 2 页「遥控」：整机投屏 / 全屏 / USB 有线 + 电脑电源，一屏看完
                pageBodies[1].addView(pcCard, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
                pageBodies[1].addView(audioCard, matchWrap(14));
                pageBodies[1].addView(powerCard, matchWrap(14));
        // 第 3 页「设置」：端口参数 + 使用提示 + 版本与数据说明
        pageBodies[2].addView(portCard, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        pageBodies[2].addView(tipsCard, matchWrap(14));
        pageBodies[2].addView(footer, matchWrap(14));
        // 底部固定导航栏：1px 分隔线 + 图标 + 文字 + 顶部选中短横条
        LinearLayout bottomWrap = new LinearLayout(this);
        bottomWrap.setOrientation(LinearLayout.VERTICAL);
        View divider = new View(this);
        divider.setBackgroundColor(COLOR_BORDER);
        bottomWrap.addView(divider, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(1)));
        bottomNavBar = new LinearLayout(this);
        bottomNavBar.setOrientation(LinearLayout.HORIZONTAL);
        bottomNavBar.setGravity(Gravity.CENTER_VERTICAL);
        bottomNavBar.setBackgroundColor(COLOR_CARD);
        bottomWrap.addView(bottomNavBar, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(64)));
        tabItems = new LinearLayout[3];
        tabIcons = new ImageView[3];
        tabLabels = new TextView[3];
        tabIndicators = new View[3];
        for (int i = 0; i < 3; i++) {
            final int tabIndex = i;
            LinearLayout item = new LinearLayout(this);
            item.setOrientation(LinearLayout.VERTICAL);
            item.setGravity(Gravity.CENTER_HORIZONTAL | Gravity.CENTER_VERTICAL);
            item.setPadding(dp(4), dp(4), dp(4), dp(4));
            item.setClickable(true);
            item.setFocusable(true);
            item.setContentDescription("底部导航-" + tabTitles[i]);
            View indicator = new View(this);
            indicator.setBackground(rounded(COLOR_ACCENT, 2, 0, COLOR_ACCENT));
            LinearLayout.LayoutParams indLp = new LinearLayout.LayoutParams(dp(24), dp(3));
            item.addView(indicator, indLp);
            ImageView icon = new ImageView(this);
            icon.setImageResource(tabIconRes[i]);
            LinearLayout.LayoutParams iconLp = new LinearLayout.LayoutParams(dp(23), dp(23));
            iconLp.topMargin = dp(5);
            item.addView(icon, iconLp);
            TextView label = makeText(tabTitles[i], 11, COLOR_MUTED, false);
            LinearLayout.LayoutParams lblLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT);
            lblLp.topMargin = dp(2);
            item.addView(label, lblLp);
            item.setOnClickListener(new View.OnClickListener() {
                @Override
                public void onClick(View v) {
                    selectTab(tabIndex, true);
                }
            });
            bottomNavBar.addView(item, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.MATCH_PARENT, 1f));
            tabItems[i] = item;
            tabIcons[i] = icon;
            tabLabels[i] = label;
            tabIndicators[i] = indicator;
        }
        root.addView(bottomWrap, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        setContentView(root);
        setupImeOverlayKeepBottomNav(root);
        selectTab(currentTab, false);
        updateIpText();
        renderGuideStep();
        applyLiveUi();
    }
    private void selectTab(int index, boolean persist) {
        if (tabPages == null || tabPages.length < 3) return;
        int target = Math.max(0, Math.min(2, index));
        currentTab = target;
        for (int i = 0; i < tabPages.length; i++) {
            if (tabPages[i] != null) tabPages[i].setVisibility(i == target ? View.VISIBLE : View.GONE);
        }
        mainScrollView = tabPages[currentTab];
        if (persist) prefs.edit().putInt("selected_tab", currentTab).apply();
        applyBottomNavStyle();
    }
    private void applyBottomNavStyle() {
        if (tabItems == null || tabItems.length < 3 || tabIcons == null || tabLabels == null || tabIndicators == null) return;
        for (int i = 0; i < 3; i++) {
            if (tabItems[i] == null) continue;
            boolean active = (i == currentTab);
            int tint = active ? COLOR_ACCENT : COLOR_MUTED;
            tabLabels[i].setTextColor(tint);
            tabLabels[i].setTypeface(Typeface.DEFAULT, active ? Typeface.BOLD : Typeface.NORMAL);
            tabIcons[i].setImageResource(tabIconRes[i]);
            tabIcons[i].setColorFilter(tint, PorterDuff.Mode.SRC_IN);
            // INVISIBLE (not GONE) keeps icon vertical position steady when switching tabs.
            tabIndicators[i].setVisibility(active ? View.VISIBLE : View.INVISIBLE);
            tabItems[i].setBackgroundColor(COLOR_CARD);
        }
    }
    private LinearLayout makeStatusPair(LinearLayout parent, int topMarginDp) {
        LinearLayout pair = new LinearLayout(this);
        pair.setOrientation(LinearLayout.HORIZONTAL);
        pair.setGravity(Gravity.TOP);
        parent.addView(pair, matchWrap(topMarginDp));
        return pair;
    }
    private TextView addStatusTile(LinearLayout parent, String label, String initial) {
        LinearLayout tile = new LinearLayout(this);
        tile.setOrientation(LinearLayout.VERTICAL);
        tile.setGravity(Gravity.TOP);
        tile.setPadding(dp(12), dp(10), dp(12), dp(10));
        tile.setBackground(rounded(COLOR_CARD_SOFT, 16, 1, COLOR_BORDER));
        TextView labelView = makeText(label, 12, COLOR_MUTED, false);
        tile.addView(labelView, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        TextView valueView = makeText(initial, 13, COLOR_MUTED, true);
        valueView.setMaxLines(2);
        valueView.setEllipsize(android.text.TextUtils.TruncateAt.END);
        LinearLayout.LayoutParams valLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        valLp.topMargin = dp(4);
        tile.addView(valueView, valLp);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(0, dp(78), 1f);
        if (parent.getChildCount() > 0) lp.leftMargin = dp(10);
        parent.addView(tile, lp);
        return valueView;
    }
    private LinearLayout buildIpTile(LinearLayout parent) {
        LinearLayout tile = new LinearLayout(this);
        tile.setOrientation(LinearLayout.VERTICAL);
        tile.setGravity(Gravity.TOP);
        tile.setPadding(dp(12), dp(10), dp(12), dp(10));
        tile.setBackground(rounded(COLOR_BLUE_SOFT, 16, 0, COLOR_BLUE_SOFT));
        tile.addView(makeText("本机 Wi-Fi 地址", 12, COLOR_MUTED, false));
        ipText = makeText("获取中…", 14, COLOR_ACCENT, true);
        ipText.setTypeface(Typeface.create("monospace", Typeface.BOLD));
        ipText.setMaxLines(1);
        ipText.setEllipsize(android.text.TextUtils.TruncateAt.END);
        LinearLayout.LayoutParams valLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        valLp.topMargin = dp(4);
        tile.addView(ipText, valLp);
        tile.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                String ip = getWifiIp();
                if (ip.length() > 0) copyToClipboard("本机 Wi-Fi 地址", ip, "已复制 IP：" + ip);
            }
        });
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(0, dp(78), 1f);
        lp.leftMargin = dp(10);
        parent.addView(tile, lp);
        return tile;
    }
    private void syncLivePairs() {
        for (LinearLayout pair : livePairRows) {
            if (pair == null) continue;
            int visibleCount = 0;
            int firstVisible = -1;
            for (int i = 0; i < pair.getChildCount(); i++) {
                if (pair.getChildAt(i).getVisibility() != View.GONE) {
                    if (firstVisible < 0) firstVisible = i;
                    visibleCount++;
                }
            }
            pair.setVisibility(visibleCount > 0 ? View.VISIBLE : View.GONE);
            if (visibleCount == 1 && firstVisible >= 0) {
                View child = pair.getChildAt(firstVisible);
                LinearLayout.LayoutParams lp = (LinearLayout.LayoutParams) child.getLayoutParams();
                if (lp.leftMargin != 0 || lp.rightMargin != 0) {
                    lp.leftMargin = 0;
                    lp.rightMargin = 0;
                    child.setLayoutParams(lp);
                }
            } else if (visibleCount > 1) {
                boolean seenFirst = false;
                for (int i = 0; i < pair.getChildCount(); i++) {
                    View child = pair.getChildAt(i);
                    if (child.getVisibility() == View.GONE) continue;
                    LinearLayout.LayoutParams lp = (LinearLayout.LayoutParams) child.getLayoutParams();
                    int wantLeft = seenFirst ? dp(10) : 0;
                    if (lp.leftMargin != wantLeft) {
                        lp.leftMargin = wantLeft;
                        child.setLayoutParams(lp);
                    }
                    seenFirst = true;
                }
            }
        }
    }
    private void toggleTips() {
        tipsExpanded = !tipsExpanded;
        if (tipsBody != null) tipsBody.setVisibility(tipsExpanded ? View.VISIBLE : View.GONE);
        if (tipsSummary != null) tipsSummary.setVisibility(tipsExpanded ? View.GONE : View.VISIBLE);
        if (tipsToggleText != null) tipsToggleText.setText(tipsExpanded ? "收起 ▴" : "展开 ▾");
    }
    private void styleHeroBadge(int fill, int strokeColor, int textColor) {
        if (badgeText != null) {
            badgeText.setTextColor(textColor);
            badgeText.setBackground(rounded(fill, 15, 1, strokeColor));
        }
    }
    private void setStatusDotColor(int color) {
        if (statusDot != null) statusDot.setBackground(oval(color));
    }
    private EditText makeGuideInput(String hint, String value, boolean numeric) {
        EditText input = new EditText(this);
        input.setHint(hint);
        input.setHintTextColor(COLOR_MUTED);
        input.setTextColor(COLOR_TEXT);
        input.setTextSize(TypedValue.COMPLEX_UNIT_SP, 15);
        input.setTypeface(Typeface.create("monospace", Typeface.NORMAL));
        input.setSingleLine(true);
        input.setInputType(numeric ? InputType.TYPE_CLASS_NUMBER : InputType.TYPE_CLASS_TEXT);
        input.setPadding(dp(12), dp(8), dp(12), dp(8));
        input.setBackground(rounded(COLOR_CARD_SOFT, 12, 1, COLOR_BORDER));
        input.setMinHeight(dp(44));
        if (value != null && value.length() > 0) {
            input.setText(value);
            input.setSelection(input.getText().length());
        }
        return input;
    }
    private void addGuideInputRow(LinearLayout parent, String labelText, EditText input) {
        LinearLayout row = new LinearLayout(this);
        row.setOrientation(LinearLayout.HORIZONTAL);
        row.setGravity(Gravity.CENTER_VERTICAL);
        row.addView(makeText(labelText, 13, COLOR_MUTED, false), new LinearLayout.LayoutParams(dp(86), LinearLayout.LayoutParams.WRAP_CONTENT));
        row.addView(input, new LinearLayout.LayoutParams(0, dp(44), 1f));
        parent.addView(row, matchWrap(8));
    }
    private void renderGuideStep() {
        if (guideCard == null || guideStepTitle == null) return;
        boolean usb = isUsbMode();
        boolean adb = isAdbMode();
        if (usb) {
            guideHeaderTitle.setText("USB 有线 · 连接引导");
            if (guideStepIndex < 0) guideStepIndex = 0;
            if (guideStepIndex >= USB_GUIDE_STEPS) guideStepIndex = USB_GUIDE_STEPS - 1;
            guideStepProgress.setText("第 " + (guideStepIndex + 1) + " 步 / 共 " + USB_GUIDE_STEPS + " 步");
            guideSettingsButton.setVisibility(guideStepIndex <= 1 ? View.VISIBLE : View.GONE);
            guideSettingsButton.setText("打开开发者选项");
            guideExtraPanel.setVisibility(guideStepIndex >= 1 ? View.VISIBLE : View.GONE);
            guideUsbPairToggleButton.setVisibility(guideStepIndex == 2 ? View.VISIBLE : View.GONE);
            guideUsbPairToggleButton.setText(usbPairExpanded ? "收起安全配对（纯投屏不用输）▴" : "开启手机遥控（可选安全配对）▾");
            guideInlinePairPanel.setVisibility(guideStepIndex == 2 && usbPairExpanded ? View.VISIBLE : View.GONE);
            ((View) guidePrevButton.getParent()).setVisibility(guideStepIndex < USB_GUIDE_STEPS - 1 ? View.VISIBLE : View.VISIBLE);
            guidePrevButton.setVisibility(guideStepIndex > 0 ? View.VISIBLE : View.GONE);
            guideNextButton.setVisibility(View.VISIBLE);
            guideNextButton.setText(guideStepIndex == USB_GUIDE_STEPS - 1 ? "纯投屏·收起引导" : "下一步");
            if (guideStepIndex == 0) {
                guideStepTitle.setText("第 1 步：开启开发者选项");
                guideStepBody.setText("设置 → 关于手机 → 连点「版本号」7 次开启开发者模式，然后点「下一步」。");
                guideExtraStatus.setText("");
            } else if (guideStepIndex == 1) {
                guideStepTitle.setText("第 2 步：打开「USB 调试」");
                guideStepBody.setText("打开「USB 调试」开关（无需开启无线调试）。");
            } else {
                guideStepTitle.setText("第 3 步：用数据线连接电脑");
                guideStepBody.setText("数据线连接电脑并点「允许调试」，电脑即可免配对投屏。");
            }
            refreshGuideExtraStatus();
            guideNoteText.setText("USB 投屏免配对；手机遥控可点上方「配对码」选配。");
        } else if (adb) {
            guideHeaderTitle.setText("Wi-Fi 无线 · 连接引导");
            if (guideStepIndex < 0) guideStepIndex = 0;
            if (guideStepIndex >= ADB_GUIDE_STEPS) guideStepIndex = ADB_GUIDE_STEPS - 1;
            guideStepProgress.setText("第 " + (guideStepIndex + 1) + " 步 / 共 " + ADB_GUIDE_STEPS + " 步");
            guideSettingsButton.setVisibility(guideStepIndex <= 2 ? View.VISIBLE : View.GONE);
            if (guideStepIndex == 0) guideSettingsButton.setText("打开开发者选项");
            else if (guideStepIndex == 1) guideSettingsButton.setText("打开无线调试设置");
            else guideSettingsButton.setText("打开无线调试（查看系统配对码）");
            guideUsbPairToggleButton.setVisibility(View.GONE);
            guideExtraPanel.setVisibility(guideStepIndex == 1 || guideStepIndex == 2 ? View.VISIBLE : View.GONE);
            guideInlinePairPanel.setVisibility(guideStepIndex == 3 ? View.VISIBLE : View.GONE);
            ((View) guidePrevButton.getParent()).setVisibility(guideStepIndex < ADB_GUIDE_STEPS - 1 ? View.VISIBLE : View.GONE);
            guidePrevButton.setVisibility(guideStepIndex > 0 ? View.VISIBLE : View.GONE);
            guideNextButton.setVisibility(View.VISIBLE);
            guideNextButton.setText(guideStepIndex == 2 ? "电脑已连接，下一步 →" : "下一步");
            guideBackLinkButton.setVisibility(View.VISIBLE);
            guideLmPairBtn.setText("换一个新的配对码");
            if (guideStepIndex == 0) {
                guideStepTitle.setText("第 1 步：开启开发者选项");
                guideStepBody.setText("设置 → 关于手机 → 连点「版本号」7 次开启开发者模式，然后点「下一步」。");
            } else if (guideStepIndex == 1) {
                guideStepTitle.setText("第 2 步：打开「无线调试」");
                guideStepBody.setText("开启「无线调试」，与电脑连接同一 Wi-Fi。");
            } else if (guideStepIndex == 2) {
                guideStepTitle.setText("第 3 步：电脑连接手机（ADB）");
                guideStepBody.setText("电脑点「添加设备」→ 手动配对，填入系统弹窗的 IP 端口和配对码。");
            } else {
                guideStepTitle.setText("第 4 步：把下方配对码输入到电脑");
                guideStepBody.setText("在电脑「添加设备」②输入下方 6 位配对码。");
            }
            refreshGuideExtraStatus();
            guideNoteText.setText("第 3 步用系统配对码，第 4 步用本 App 配对码。");
        } else {
            guideHeaderTitle.setText("开启成功，还差一步安全配对");
            guideStepProgress.setText("安全配对 · 最后一步");
            guideStepTitle.setText("把本机显示的 6 位配对码输入到电脑");
            guideStepBody.setText("在电脑「添加设备」中输入下方 6 位配对码。");
            guideSettingsButton.setVisibility(View.GONE);
            guideExtraPanel.setVisibility(View.GONE);
            guideInlinePairPanel.setVisibility(View.VISIBLE);
            guideBackLinkButton.setVisibility(View.GONE);
            ((View) guidePrevButton.getParent()).setVisibility(View.GONE);
            guideLmPairBtn.setText("换一个新的配对码");
            guideNoteText.setText("在电脑输入配对码，配对成功自动收起。");
            }
            if (guideInlinePairPanel != null && guideInlinePairPanel.getVisibility() == View.VISIBLE) {
            ensurePhonePairSessionActive();
            refreshPhonePairCodeUi();
            }
    }
    private void refreshGuideExtraStatus() {
        if (guideExtraStatus == null) return;
        LiveSnapshot s = lastLive;
        if (isUsbMode()) {
            if (usbCableConnected && usbAdbActive) {
                guideExtraStatus.setText("✓ USB 状态：数据线已连接 · USB ADB 已就绪（电脑可直接投屏）");
                guideExtraStatus.setTextColor(COLOR_GREEN_TEXT);
            } else if (usbCableConnected) {
                guideExtraStatus.setText("数据线已插入，请在手机弹窗点「允许 USB 调试」或检查 USB 调试开关");
                guideExtraStatus.setTextColor(COLOR_AMBER_TEXT);
            } else if (s != null && s.valid && s.adbEnabled) {
                guideExtraStatus.setText("USB 调试已开启 · 等待插入数据线连接电脑");
                guideExtraStatus.setTextColor(COLOR_ACCENT);
            } else if (getGlobalInt("adb_enabled", 0) == 1) {
                guideExtraStatus.setText("USB 调试已开启 · 等待插入数据线连接电脑");
                guideExtraStatus.setTextColor(COLOR_ACCENT);
            } else {
                guideExtraStatus.setText("尚未检测到「USB 调试」开启，请在开发者选项中打开");
                guideExtraStatus.setTextColor(COLOR_AMBER_TEXT);
            }
        } else if (isAdbMode()) {
            if (guideStepIndex == 1) {
                boolean running = s != null && s.valid && "running".equals(s.adbd);
                guideExtraStatus.setText(running ? "✓ ADB 服务运行中（无线调试已开启）" : "状态提示：若已打开无线调试，点「重新检测状态」可刷新");
                guideExtraStatus.setTextColor(running ? COLOR_GREEN_TEXT : COLOR_MUTED);
            } else {
                guideExtraStatus.setText("提示：电脑①点「连接并添加」成功后，点下方「电脑已连接，下一步 →」出示本机配对码给电脑输入。");
                guideExtraStatus.setTextColor(COLOR_MUTED);
            }
        }
    }
    private void stepGuide(int delta) {
        int max = isUsbMode() ? USB_GUIDE_STEPS : ADB_GUIDE_STEPS;
        guideStepIndex = Math.max(0, Math.min(max - 1, guideStepIndex + delta));
        renderGuideStep();
    }
    private void onGuideSettingsClick() {
        if (isAdbMode() && guideStepIndex >= 1) openWirelessDebugSettings();
        else openDeveloperSettings();
    }
    private void openWirelessDebugSettings() {
        try {
            startActivity(new Intent("android.settings.WIRELESS_DEBUGGING_SETTINGS"));
        } catch (Exception ex) {
            openDeveloperSettings();
        }
    }
    private void triggerInlinePair() {
        if (guideLmPairBtn == null || !guideLmPairBtn.isEnabled()) return;
        dismissKeyboard();
        guideLmPairBtn.setEnabled(false);
        String ip = guideLmIpInput != null ? guideLmIpInput.getText().toString().trim() : "";
        if (ip.length() == 0 && discoveredPcIp != null) ip = discoveredPcIp;
        String code = guideLmCodeInput != null ? guideLmCodeInput.getText().toString().trim() : "";
        startPairingAttempt(ip, code, guideLmStatus, null, guideLmPairBtn, new Runnable() {
            @Override
            public void run() {
                onInlinePairSuccess();
            }
        });
    }
    private void onInlinePairSuccess() {
        dismissKeyboard();
        adbGuideDismissed = true;
        usbPairExpanded = false;
        if (prefs != null) prefs.edit().putBoolean(dismissKey(connectionMode), true).apply();
        if (guideLmCodeInput != null) guideLmCodeInput.setText("");
        if (guideLmStatus != null) {
            guideLmStatus.setText("输入 6 位配对码后点开始配对（也可按键盘回车）。");
            guideLmStatus.setTextColor(COLOR_MUTED);
        }
        setGuideVisible(false);
        applyLiveUi();
    }
    private String dismissKey(String mode) {
        return PREF_GUIDE_DISMISSED_PREFIX + (mode == null ? "" : mode);
    }
    private void dismissCurrentGuide() {
        dismissKeyboard();
        adbGuideDismissed = true;
        if (prefs != null) prefs.edit().putBoolean(dismissKey(connectionMode), true).apply();
        setGuideVisible(false);
        Toast.makeText(this, L10n.t("已收起引导，需要配对时可点上方「配对码」"),  Toast.LENGTH_SHORT).show();
    }
    private boolean isPcLinkedFresh() {
        long linkedAt = pcLinkedAt;
        String ip = pcLinkedIp;
        return linkedAt > 0L && ip != null && ip.length() > 0 && (System.currentTimeMillis() - linkedAt) <= PC_LINK_FRESH_MS;
    }
    private void setGuideVisible(boolean visible) {
        if (guideCard == null) return;
        boolean modeReady = isUsbMode() || isAdbMode()
                || (CHOICE_ROOT.equals(connectionMode) && rootGranted && lastResult != null && lastResult.mode == MODE_ROOT_OK && !busy.get());
        boolean pairedAny = pcStore != null && pcStore.hasAny();
        boolean show = visible && modeReady && !chooserVisible && !adbGuideDismissed;
        if (isUsbMode()) {
            // USB 有线已连接（数据线已插入且 USB ADB 已就绪）时不显示连接引导；未连接时才显示
            show = show && !(usbCableConnected && usbAdbActive);
        } else {
            show = show && !pairedAny && !isPcLinkedFresh();
        }
        guideCard.setVisibility(show ? View.VISIBLE : View.GONE);
        if (show) renderGuideStep();
    }
    private void setPortControlsEnabled(boolean enabled) {
        if (portInput != null) portInput.setEnabled(enabled);
        if (portApplyButton != null) portApplyButton.setEnabled(enabled);
        if (portMinusButton != null) portMinusButton.setEnabled(enabled);
        if (portPlusButton != null) portPlusButton.setEnabled(enabled);
    }
    private void openDeveloperSettings() {
        try {
            startActivity(new Intent(Settings.ACTION_APPLICATION_DEVELOPMENT_SETTINGS));
        } catch (Exception ex) {
            try {
                startActivity(new Intent(Settings.ACTION_SETTINGS));
            } catch (Exception ex2) {
                Toast.makeText(this, L10n.t("无法打开系统设置，请手动进入 设置 → 开发者选项"),  Toast.LENGTH_LONG).show();
            }
        }
    }
    private String getWifiIp() {
        try {
            ConnectivityManager cm = (ConnectivityManager) getSystemService(CONNECTIVITY_SERVICE);
            if (cm != null) {
                Network active = cm.getActiveNetwork();
                if (active != null) {
                    LinkProperties props = cm.getLinkProperties(active);
                    if (props != null) {
                        for (LinkAddress address : props.getLinkAddresses()) {
                            InetAddress inet = address.getAddress();
                            if (inet instanceof Inet4Address && !inet.isLoopbackAddress()) {
                                String ip = inet.getHostAddress();
                                if (ip != null && (ip.startsWith("192.168.") || ip.startsWith("10.") || ip.startsWith("172."))) return ip;
                            }
                        }
                    }
                }
            }
        } catch (Exception ignored) {
        }
        try {
            String fallback = "";
            Enumeration<NetworkInterface> interfaces = NetworkInterface.getNetworkInterfaces();
            if (interfaces != null) {
                for (NetworkInterface ni : Collections.list(interfaces)) {
                    if (!ni.isUp() || ni.isLoopback()) continue;
                    for (InetAddress inet : Collections.list(ni.getInetAddresses())) {
                        if (!(inet instanceof Inet4Address) || inet.isLoopbackAddress()) continue;
                        String ip = inet.getHostAddress();
                        if (ip == null) continue;
                        String name = ni.getName() == null ? "" : ni.getName();
                        if (name.startsWith("wlan") || name.startsWith("wifi")) return ip;
                        if (fallback.length() == 0) fallback = ip;
                    }
                }
            }
            return fallback;
        } catch (Exception ignored) {
            return "";
        }
    }
    private void updateIpText() {
        if (ipText == null) return;
        String ip = getWifiIp();
        ipText.setText(ip.length() == 0 ? "未获取到 Wi-Fi 地址" : ip);
    }
    private int normalizePort(int value) {
        if (value < MIN_PORT || value > MAX_PORT) return DEFAULT_PORT;
        return value;
    }
    private int parsePort(String text) {
        if (text == null) return -1;
        String clean = text.trim();
        if (clean.length() == 0) return -1;
        try {
            int value = Integer.parseInt(clean);
            return value >= MIN_PORT && value <= MAX_PORT ? value : -1;
        } catch (Exception ex) {
            return -1;
        }
    }
    private void stepPort(int delta) {
        if (busy.get() || portInput == null) return;
        int current = parsePort(portInput.getText().toString());
        if (current < 0) current = port;
        int next = Math.max(MIN_PORT, Math.min(MAX_PORT, current + delta));
        portInput.setText(String.valueOf(next));
        portInput.setSelection(portInput.getText().length());
    }
    private void startWorking(String title, String detail) {
        // 处理期间先向电脑端报告“未激活”，避免 PC 在 adbd 重启中途误判。
        activePort = 0;
        connectionEpoch = 0L;
        workingTitle = title;
        workingDetail = detail;
        renderWorkingState();
    }
    private void renderWorkingState() {
        if (destroyed || connectButton == null) return;
        chooserVisible = false;
        if (liveCard != null) liveCard.setVisibility(View.VISIBLE);
        if (actionRow != null) actionRow.setVisibility(View.VISIBLE);
        if (modeChooserRow != null) modeChooserRow.setVisibility(View.GONE);
        styleHeroPrimaryButton(connectButton);
        if (disconnectButton != null) styleHeroSecondaryButton(disconnectButton);
        if (modeSwitchButton != null) {
            styleHeroSecondaryButton(modeSwitchButton);
            modeSwitchButton.setVisibility(forceNoRoot ? View.GONE : View.VISIBLE);
            modeSwitchButton.setEnabled(false);
            modeSwitchButton.setAlpha(0.6f);
            modeSwitchButton.setText("切换连接方式");
        }
        connectButton.setEnabled(false);
        connectButton.setAlpha(0.65f);
        connectButton.setText("正在处理…");
        if (disconnectButton != null) {
            disconnectButton.setVisibility(View.GONE);
            disconnectButton.setEnabled(false);
        }
        setPortControlsEnabled(false);
        if (portCard != null) portCard.setVisibility(rootGranted && !isAdbMode() ? View.VISIBLE : View.GONE);
        if (badgeText != null) badgeText.setText("连接处理中…");
        styleHeroBadge(HERO_PILL_BG, HERO_STROKE, HERO_TEXT);
        setStatusDotColor(Color.parseColor("#FBBF24"));
        if (statusText != null) {
            statusText.setText(workingTitle);
            statusText.setTextColor(HERO_TEXT);
        }
        if (detailText != null) {
            detailText.setText(workingDetail);
            detailText.setTextColor(HERO_MUTED);
        }
        setGuideVisible(false);
        updateIpText();
        applyLiveUi();
    }
    private boolean hasActiveConnectionInMemory() {
        int current = activePort;
        return current >= MIN_PORT && current <= MAX_PORT;
    }
    private boolean isAdbMode() {
        return CHOICE_ADB.equals(connectionMode);
    }
    private boolean isUsbMode() {
        return CHOICE_USB.equals(connectionMode);
    }
    /**
     * Shows the first-use mode chooser without touching su / root or changing the saved
     * choice yet. Selecting ADB shows only the manual steps; only selecting Root may
     * request root permission.
     */
    private void showModeChooser() {
        if (destroyed || busy.get()) return;
        chooserVisible = true;
        rootGranted = false;
        activePort = 0;
        connectionEpoch = 0L;
        lastResult = null;
        if (uiHandler != null) uiHandler.removeCallbacks(statusPollRunnable);
        renderModeChooser();
        showModeDialog();
    }
    private void renderModeChooser() {
        if (destroyed || statusText == null) return;
        updateIpText();
        chooserVisible = true;
        styleHeroPrimaryButton(modeUsbButton);
        styleHeroSecondaryButton(modeAdbButton);
        styleHeroSecondaryButton(modeRootButton);
        if (badgeText != null) badgeText.setText("选择连接方式");
        styleHeroBadge(HERO_PILL_BG, HERO_STROKE, HERO_TEXT);
        setStatusDotColor(Color.parseColor("#93C5FD"));
        statusText.setText("让这台设备连接到电脑");
        statusText.setTextColor(HERO_TEXT);
        detailText.setText("有数据线选 USB 有线最省事（免配对投屏）；没数据线可选 Wi-Fi 无线连接。");
        detailText.setTextColor(HERO_MUTED);
        if (actionRow != null) actionRow.setVisibility(View.GONE);
        if (modeChooserRow != null) modeChooserRow.setVisibility(View.VISIBLE);
        if (modeSwitchButton != null) {
            modeSwitchButton.setVisibility(View.GONE);
            modeSwitchButton.setEnabled(false);
        }
        if (liveCard != null) liveCard.setVisibility(View.GONE);
        if (portCard != null) portCard.setVisibility(View.GONE);
        if (guideCard != null) guideCard.setVisibility(View.GONE);
        setPortControlsEnabled(false);
        if (connectButton != null) {
            connectButton.setEnabled(false);
            connectButton.setAlpha(0.55f);
        }
        if (disconnectButton != null) {
            disconnectButton.setVisibility(View.GONE);
            disconnectButton.setEnabled(false);
        }
        if (modeUsbButton != null) modeUsbButton.setEnabled(true);
        if (modeAdbButton != null) modeAdbButton.setEnabled(true);
        if (modeRootButton != null) modeRootButton.setEnabled(true);
        if (liveModeRow != null) liveModeRow.setVisibility(View.GONE);
        if (liveRootRow != null) liveRootRow.setVisibility(View.VISIBLE);
        syncLivePairs();
    }
    private void chooseAdbMode() {
        if (destroyed || busy.get()) return;
        dismissModeDialogOnly();
        forceNoRoot = false;
        if (prefs != null) prefs.edit().putString(PREF_MODE, CHOICE_ADB).apply();
        usbPreferWired = false;
        if (prefs != null) prefs.edit().putBoolean("usb_prefer_wired", false).apply();
        connectionMode = CHOICE_ADB;
        if (prefs != null) prefs.edit().putString("last_wifi_mode", CHOICE_ADB).apply();
        chooserVisible = false;
        adbGuideDismissed = pcStore != null && pcStore.hasAny();
        guideStepIndex = 0;
        rootGranted = false;
        activePort = 0;
        connectionEpoch = 0L;
        closeLeftoverRootTcpPortAsync();
        EnsureResult result = new EnsureResult();
        result.mode = MODE_NO_ROOT;
        result.reason = "Wi-Fi ADB 手动模式";
        lastResult = result;
        renderResult(result);
        Toast.makeText(this, L10n.t("已选择 Wi-Fi 无线 · ADB 手动"),  Toast.LENGTH_SHORT).show();
        scheduleStatusPoll(150);
    }
    private void closeLeftoverRootTcpPortAsync() {
            new Thread(new Runnable() {
                @Override
                public void run() {
                    try {
                        RootExec id = runSu("id", 10);
                        if (!id.ok || id.output.indexOf("uid=0") < 0) return;
                        String tcpPortProp = runSu("getprop service.adb.tcp.port", 8).output.trim();
                        if (tcpPortProp.length() == 0) return;
                        runSu(buildLmGuardCleanupScript() + "setprop service.adb.tcp.port \"\"; stop adbd; sleep 1; start adbd", 25);
                        Log.i(TAG_SEC, "Closed leftover Root TCP ADB port=" + tcpPortProp + " on entering manual ADB mode");
                        uiHandler.post(new Runnable() {
                            @Override
                            public void run() {
                                if (destroyed || !isAdbMode()) return;
                                Toast.makeText(MainActivity.this, L10n.t("已自动关闭 Root 遗留的网络 ADB 端口（5555），避免与手动模式并存"),  Toast.LENGTH_LONG).show();
                                scheduleStatusPoll(300);
                            }
                        });
                    } catch (Exception ignored) {}
                }
            }, "close-leftover-root-adb").start();
        }
        private String currentConnectionModeToken() {
                if (isUsbMode()) return "usb";
                if (isAdbMode()) return "wifi_adb";
                return "wifi_root";
            }
            private void applySyncedModeFromPc(String targetMode) {
                if (destroyed || targetMode == null || targetMode.equals(connectionMode)) return;
                if (busy.get()) {
                    uiHandler.postDelayed(new Runnable() {
                        @Override
                        public void run() {
                            if (!destroyed && busy.get() == false) applySyncedModeFromPc(targetMode);
                        }
                    }, 800);
                    return;
                }
                Log.i(TAG_SEC, "Applying connection mode sync from PC: " + targetMode);
                if (CHOICE_USB.equals(targetMode)) chooseUsbMode();
                else if (CHOICE_ADB.equals(targetMode)) chooseAdbMode();
                else chooseRootMode();
            }
            private void applyUsbModeWirelessLockdown() {
                new Thread(new Runnable() {
                    @Override
                    public void run() {
                        try {
                            RootExec id = runSu("id", 10);
                            if (!id.ok || id.output.indexOf("uid=0") < 0) return;
                            // Soft apply first without killing adbd so an active USB session survives.
                            runSu(buildLmGuardCleanupScript() + "settings put global adb_wifi_enabled 0; setprop service.adb.tcp.port \"\"", 15);
                            Thread.sleep(800);
                            String propLeft = runSu("getprop service.adb.tcp.port", 8).output.trim();
                            if (propLeft.length() > 0) {
                                // Some ROMs need adbd restart to drop TCP listener.
                                runSu("setprop ctl.restart adbd", 12);
                                Thread.sleep(1200);
                            }
                            String wifiOn = runSu("settings get global adb_wifi_enabled", 8).output.trim();
                            Log.i(TAG_SEC, "USB mode wireless lockdown applied: tcpPortLeft=" + propLeft.length() + " wifiEnabled=" + wifiOn);
                            uiHandler.post(new Runnable() {
                                @Override
                                public void run() {
                                    if (!destroyed && isUsbMode()) scheduleStatusPoll(200);
                                }
                            });
                        } catch (Exception ignored) {}
                    }
                }, "usb-mode-wireless-lockdown").start();
            }
            private void chooseUsbMode() {
        if (destroyed || busy.get()) return;
        dismissModeDialogOnly();
        forceNoRoot = false;
        if (prefs != null) prefs.edit().putString(PREF_MODE, CHOICE_USB).apply();
        usbPreferWired = true;
        if (prefs != null) prefs.edit().putBoolean("usb_prefer_wired", true).apply();
        connectionMode = CHOICE_USB;
        applyUsbModeWirelessLockdown();
        chooserVisible = false;
        adbGuideDismissed = prefs != null && prefs.getBoolean(dismissKey(CHOICE_USB), false);
        guideStepIndex = 0;
        usbPairExpanded = false;
        rootGranted = false;
        activePort = 0;
        connectionEpoch = 0L;
        EnsureResult result = new EnsureResult();
        result.mode = MODE_NO_ROOT;
        result.reason = "USB 数据线模式";
        lastResult = result;
        renderResult(result);
        Toast.makeText(this, L10n.t("已选择 USB 数据线连接（有线）"),  Toast.LENGTH_SHORT).show();
        scheduleStatusPoll(150);
    }
    private void chooseRootMode() {
        if (destroyed || busy.get()) return;
        dismissModeDialogOnly();
        forceNoRoot = false;
        if (prefs != null) prefs.edit().putString(PREF_MODE, CHOICE_ROOT).apply();
        usbPreferWired = false;
        if (prefs != null) prefs.edit().putBoolean("usb_prefer_wired", false).apply();
        connectionMode = CHOICE_ROOT;
        if (prefs != null) prefs.edit().putString("last_wifi_mode", CHOICE_ROOT).apply();
        chooserVisible = false;
        adbGuideDismissed = pcStore != null && pcStore.hasAny();
        guideStepIndex = 0;
        rootGranted = false;
        activePort = 0;
        connectionEpoch = 0L;
        lastResult = null;
        Toast.makeText(this, L10n.t("已选择 Root 自动模式，正在申请 root 权限…"),  Toast.LENGTH_SHORT).show();
        startEnsure();
    }
    private void enterAdbMode() {
        if (destroyed) return;
        chooserVisible = false;
        adbGuideDismissed = prefs != null && prefs.getBoolean(dismissKey(CHOICE_ADB), false);
        guideStepIndex = 0;
        rootGranted = false;
        activePort = 0;
        connectionEpoch = 0L;
        EnsureResult result = new EnsureResult();
        result.mode = MODE_NO_ROOT;
        result.reason = "Wi-Fi ADB 手动模式";
        lastResult = result;
        renderResult(result);
        scheduleStatusPoll(150);
    }
    private void enterUsbMode() {
    if (destroyed) return;
    applyUsbModeWirelessLockdown();
    chooserVisible = false;
        adbGuideDismissed = prefs != null && prefs.getBoolean(dismissKey(CHOICE_USB), false);
        guideStepIndex = 0;
        rootGranted = false;
        activePort = 0;
        connectionEpoch = 0L;
        EnsureResult result = new EnsureResult();
        result.mode = MODE_NO_ROOT;
        result.reason = "USB 数据线模式";
        lastResult = result;
        renderResult(result);
        scheduleStatusPoll(150);
    }
    /**
     * 自动启动/重新打开 App 时调用：在后台探测保存的端口是否已经在监听。
     * 已监听说明网络 ADB 还开着，直接接管，不重启 adbd（避免投屏断开重载）；
     * 未监听才走 enableConnection 通过 root 开启。
     */
    private void startAutoConnect() {
        if (destroyed || chooserVisible || !CHOICE_ROOT.equals(connectionMode) || !busy.compareAndSet(false, true)) return;
        lastResult = null;
        final int targetPort = port;
        startWorking("正在连接…", forceNoRoot ? "正在检查…" : "正在检查现有连接；若未开启则通过 SukiSU 检查并申请 root 权限开启…");
        executor.execute(new Runnable() {
            @Override
            public void run() {
                final boolean existing = !forceNoRoot && isLocalPortOpen(targetPort);
                if (existing) {
                    uiHandler.post(new Runnable() {
                        @Override
                        public void run() {
                            finishAdoptExisting(targetPort);
                        }
                    });
                    return;
                }
                final EnsureResult result = enableConnection(targetPort);
                if (destroyed) return;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        finishAction(result);
                    }
                });
            }
        });
    }
    private void finishAdoptExisting(int adoptedPort) {
        busy.set(false);
        if (destroyed) return;
        rootGranted = true;
        activePort = adoptedPort;
        long savedEpoch = prefs == null ? 0L : prefs.getLong(PREF_EPOCH, 0L);
        connectionEpoch = savedEpoch;
        if (connectionEpoch <= 0L) {
            connectionEpoch = System.currentTimeMillis();
            if (prefs != null) prefs.edit().putLong(PREF_EPOCH, connectionEpoch).apply();
        }
        EnsureResult result = new EnsureResult();
        result.mode = MODE_ROOT_OK;
        result.rootAvailable = true;
        result.requestedPort = adoptedPort;
        result.port = String.valueOf(adoptedPort);
        result.adbdState = "running";
        result.adbEnabled = getGlobalInt("adb_enabled", 0) == 1;
        result.epoch = connectionEpoch;
        lastResult = result;
        try { applyGuardForKnownPcs(adoptedPort, null); } catch (Exception ignored) {}
        if (portInput != null) portInput.setText(String.valueOf(port));
        renderResult(result);
        scheduleStatusPoll(200);
    }
    private void startEnsure() {
        if (destroyed || chooserVisible || !CHOICE_ROOT.equals(connectionMode) || !busy.compareAndSet(false, true)) return;
        lastResult = null;
        startWorking("正在连接…", forceNoRoot ? "正在检查…" : "正在通过 SukiSU 检查并申请 root 权限；首次使用时请在设备上点「允许」。");
        final int targetPort = port;
        executor.execute(new Runnable() {
            @Override
            public void run() {
                final EnsureResult result = enableConnection(targetPort);
                if (destroyed) return;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        finishAction(result);
                    }
                });
            }
        });
    }
    private void confirmDisconnectAndUnpair() {
        if (destroyed || busy.get()) return;
        int count = pcStore != null ? pcStore.list().size() : 0;
        String detail = count > 0 ? ("当前本机保存了 " + count + " 条配对记录，将一并清除。") : "当前没有已保存的配对记录。";
        showModernConfirm("断开连接并解除配对？",
                "将断开与电脑的连接，清除本机配对密钥。" + detail + "\n\n有 Root 权限时会一并关闭网络 ADB 端口并清空防火墙白名单；再次使用需重新配对或手动开启。",
                "断开并解除配对", true, new Runnable() {
                    @Override
                    public void run() {
                        executeDisconnectAndUnpair();
                    }
                });
    }
    private void executeDisconnectAndUnpair() {
        if (destroyed) return;
        List<PairedPcStore.Entry> toNotifyUnpair = pcStore != null ? new ArrayList<PairedPcStore.Entry>(pcStore.list()) : new ArrayList<PairedPcStore.Entry>();
        if (pcStore != null) pcStore.clearAll();
        notifyPcsUnpairAsync(toNotifyUnpair);
        pcMirrorOpen = false;
        pcFullscreen = false;
        pcLinkedAt = 0L;
        pcLinkedIp = "";
        lastRevokedAtMs = 0L;
        applyLiveUi();
        applyPcMirrorUi();
        if (!rootGranted) {
        Toast.makeText(this, L10n.t("已断开连接并解除本机配对（未获 Root，系统调试开关未改动）"),  Toast.LENGTH_LONG).show();
        return;
        }
        if (!busy.compareAndSet(false, true)) return;
        lastResult = null;
        startWorking("正在断开…", "正在关闭本机网络 ADB，电脑端投屏会断开；本机配对已解除…");
        executor.execute(new Runnable() {
            @Override
            public void run() {
                final EnsureResult result = disconnectConnection();
                if (destroyed) return;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        finishAction(result);
                    }
                });
            }
        });
    }
    private void startDisconnect() {
        if (destroyed || chooserVisible || isAdbMode() || !rootGranted || !busy.compareAndSet(false, true)) return;
        lastResult = null;
        startWorking("正在断开…", "正在关闭本机网络 ADB 并重启 adbd，电脑端投屏会断开…");
        executor.execute(new Runnable() {
            @Override
            public void run() {
                final EnsureResult result = disconnectConnection();
                if (destroyed) return;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        finishAction(result);
                    }
                });
            }
        });
    }
    private void applyPortFromInput() {
        if (destroyed || busy.get() || chooserVisible || isAdbMode() || portInput == null) return;
        String raw = portInput.getText().toString().trim();
        int newPort;
        try {
            newPort = Integer.parseInt(raw);
        } catch (Exception ex) {
            Toast.makeText(this, L10n.t("请输入 1024–65535 的端口号"),  Toast.LENGTH_SHORT).show();
            return;
        }
        if (newPort < MIN_PORT || newPort > MAX_PORT) {
            Toast.makeText(this, L10n.t("端口范围是 1024–65535"),  Toast.LENGTH_SHORT).show();
            return;
        }
        if (!rootGranted) {
            Toast.makeText(this, L10n.t("需要 root 才能设置网络 ADB 端口"),  Toast.LENGTH_SHORT).show();
            return;
        }
        if (!busy.compareAndSet(false, true)) return;
        lastResult = null;
        final int targetPort = newPort;
        startWorking("正在应用端口 " + targetPort + "…", "正在写入 service.adb.tcp.port，重启 adbd 并通知电脑端…");
        executor.execute(new Runnable() {
            @Override
            public void run() {
                final EnsureResult result = enableConnection(targetPort);
                if (destroyed) return;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        finishAction(result);
                    }
                });
            }
        });
    }
    private void finishAction(final EnsureResult result) {
        busy.set(false);
        if (destroyed) return;
        if (result.rootAvailable) rootGranted = true;
        else if (result.mode == MODE_NO_ROOT) rootGranted = false;
        lastResult = result;
        if (result.mode == MODE_ROOT_OK && result.requestedPort >= MIN_PORT && result.requestedPort <= MAX_PORT) {
            port = result.requestedPort;
            if (prefs != null) prefs.edit().putInt(PREF_PORT, port).putLong(PREF_EPOCH, result.epoch).apply();
        }
        if (portInput != null) portInput.setText(String.valueOf(port));
        renderResult(result);
                if (result.mode == MODE_ROOT_OK) {
                    Toast.makeText(this, L10n.t("已开启端口 " + port + "，等待电脑端自动连接"), Toast.LENGTH_SHORT).show();
                    // Pair-code dialog is opened manually via the "配对码" button in the connection card (never auto-popped here).
                } else if (result.mode == MODE_DISCONNECTED) {
            Toast.makeText(this, L10n.t("已断开网络 ADB 与电脑投屏"),  Toast.LENGTH_SHORT).show();
        } else if (result.mode == MODE_ROOT_FAILED) {
            Toast.makeText(this, L10n.t(result.reason.length() > 0 ? result.reason : "操作失败"),  Toast.LENGTH_SHORT).show();
        }
        scheduleStatusPoll(250);
    }
    private void renderResult(final EnsureResult result) {
        if (destroyed || result == null || connectButton == null) return;
        updateIpText();
        chooserVisible = false;
        if (modeChooserRow != null) modeChooserRow.setVisibility(View.GONE);
        if (liveCard != null) liveCard.setVisibility(View.VISIBLE);
        if (actionRow != null) actionRow.setVisibility(View.VISIBLE);
        styleHeroPrimaryButton(connectButton);
        if (disconnectButton != null) styleHeroSecondaryButton(disconnectButton);
        if (modeSwitchButton != null) {
            styleHeroSecondaryButton(modeSwitchButton);
            modeSwitchButton.setVisibility(forceNoRoot ? View.GONE : View.VISIBLE);
            modeSwitchButton.setEnabled(true);
            modeSwitchButton.setAlpha(1f);
            modeSwitchButton.setText(isUsbMode() ? "切换连接方式（当前：USB 数据线）" : (isAdbMode() ? "切换连接方式（当前：Wi-Fi · ADB 手动）" : "切换连接方式（当前：Wi-Fi · Root 自动）"));
        }
        connectButton.setEnabled(true);
        connectButton.setAlpha(1f);
        if (disconnectButton != null) {
            disconnectButton.setVisibility(View.GONE);
            disconnectButton.setEnabled(true);
        }
        setPortControlsEnabled(true);
        statusText.setTextColor(HERO_TEXT);
        detailText.setTextColor(HERO_MUTED);
        if (result.mode == MODE_ROOT_OK) {
            badgeText.setText("SukiSU · Root 已授权");
            styleHeroBadge(Color.WHITE, Color.WHITE, Color.parseColor("#1F63FF"));
            setStatusDotColor(Color.parseColor("#4ADE80"));
            statusText.setText("已开启投屏连接");
            StringBuilder detail = new StringBuilder();
            detail.append("端口 ").append(result.requestedPort).append(" 已开启监听。");
            if (result.enabledByApp && result.adbEnabled) detail.append(" USB 调试已开。");
            detailText.setText(detail.toString());
            connectButton.setText("重新开启连接");
            if (disconnectButton != null) disconnectButton.setVisibility(View.VISIBLE);
            portCard.setVisibility(isAdbMode() ? View.GONE : View.VISIBLE);
            setGuideVisible(false);
        } else if (result.mode == MODE_DISCONNECTED) {
            badgeText.setText("SukiSU · Root 已授权");
            styleHeroBadge(HERO_PILL_BG, HERO_STROKE, HERO_TEXT);
            setStatusDotColor(Color.parseColor("#E2E8F0"));
            statusText.setText("已断开投屏连接");
            detailText.setText("已关闭网络 ADB。");
            connectButton.setText("开启连接");
            portCard.setVisibility(rootGranted && !isAdbMode() ? View.VISIBLE : View.GONE);
            setGuideVisible(false);
        } else if (result.mode == MODE_NO_ROOT) {
            if (isUsbMode()) {
                badgeText.setText("USB 数据线（有线）");
                styleHeroBadge(HERO_PILL_BG, HERO_STROKE, HERO_TEXT);
                setStatusDotColor(Color.parseColor("#93C5FD"));
                statusText.setText("USB 数据线连接");
                detailText.setText("开启 USB 调试并插线即可投屏。");
                connectButton.setText("重新检测状态");
                portCard.setVisibility(View.GONE);
                setGuideVisible(true);
            } else if (isAdbMode()) {
                badgeText.setText(forceNoRoot ? "ADB 手动 · 无 root 演示" : "Wi-Fi 无线 · ADB 手动");
                styleHeroBadge(HERO_PILL_BG, HERO_STROKE, HERO_TEXT);
                setStatusDotColor(Color.parseColor("#93C5FD"));
                statusText.setText("Wi-Fi 无线连接");
                detailText.setText("点上方「配对码」出示配对码给电脑。");
                connectButton.setText("重新检测状态");
                portCard.setVisibility(View.GONE);
                setGuideVisible(true);
            } else {
                badgeText.setText("未检测到 Root");
                styleHeroBadge(Color.parseColor("#FFF4E0"), Color.parseColor("#FFF4E0"), Color.parseColor("#B45309"));
                setStatusDotColor(Color.parseColor("#FBBF24"));
                statusText.setText("需要手动开启调试");
                detailText.setText("未获得可用 Root 权限；可点「切换连接方式」改用 USB 数据线或 Wi-Fi ADB 手动模式。");
                connectButton.setText("重试自动连接");
                portCard.setVisibility(View.GONE);
                setGuideVisible(false);
            }
        } else {
            badgeText.setText("Root 授权或执行失败");
            styleHeroBadge(Color.parseColor("#FFF4E0"), Color.parseColor("#FFF4E0"), Color.parseColor("#B45309"));
            setStatusDotColor(Color.parseColor("#FBBF24"));
            statusText.setText(result.failureTitle.length() > 0 ? result.failureTitle : "自动开启失败");
            detailText.setText(result.reason + "\n可点击「重试自动连接」或切换为 ADB 手动模式。");
            connectButton.setText("重试自动连接");
            portCard.setVisibility(rootGranted && !isAdbMode() ? View.VISIBLE : View.GONE);
            setGuideVisible(true);
        }
        applyLiveUi();
    }
    private EnsureResult enableConnection(int targetPort) {
        EnsureResult result = new EnsureResult();
        result.requestedPort = targetPort;
        try {
            if (forceNoRoot) {
                result.mode = MODE_NO_ROOT;
                result.reason = "已进入无 root 演示模式";
                return result;
            }
            RootExec idResult = runSu("id", 60);
            if (!idResult.ok || idResult.output.indexOf("uid=0") < 0) {
                result.mode = MODE_NO_ROOT;
                result.reason = "未获得 root 权限（su 不可用或请求被拒绝）";
                return result;
            }
            result.rootAvailable = true;
            String adbEnabled = runSu("settings get global adb_enabled", 10).output.trim();
            boolean enabledByApp = false;
            if (!"1".equals(adbEnabled)) {
                runSu("settings put global adb_enabled 1", 10);
                enabledByApp = true;
                adbEnabled = runSu("settings get global adb_enabled", 10).output.trim();
            }
            result.adbEnabled = "1".equals(adbEnabled);
            result.enabledByApp = enabledByApp;
            // 2 秒停机窗口让电脑端 watchdog 捕获离线→上线；随后 announce 再次告知端口。
            RootExec startResult = runSu("setprop service.adb.tcp.port " + targetPort + "; stop adbd; sleep 2; start adbd", 30);
            result.commandOutput = startResult.output;
            String actualPort = "";
            String adbd = "";
            boolean listening = false;
            for (int i = 0; i < 12; i++) {
                actualPort = runSu("getprop service.adb.tcp.port", 8).output.trim();
                adbd = runSu("getprop init.svc.adbd", 8).output.trim();
                if (String.valueOf(targetPort).equals(actualPort) && "running".equals(adbd) && isLocalPortOpen(targetPort)) {
                    listening = true;
                    break;
                }
                Thread.sleep(350);
            }
            result.port = actualPort;
            result.adbdState = adbd;
            if (listening) {
                result.mode = MODE_ROOT_OK;
                activePort = targetPort;
                connectionEpoch = Math.max(System.currentTimeMillis(), connectionEpoch + 1L);
                result.epoch = connectionEpoch;
                applyGuardForKnownPcs(targetPort, null);
                return result;
            }
            result.mode = MODE_ROOT_FAILED;
            result.failureTitle = "自动开启失败";
            StringBuilder reason = new StringBuilder();
            reason.append("root 已授权，但网络 ADB 未就绪。");
            if (!result.adbEnabled) reason.append("系统调试开关 adb_enabled 仍为关闭。");
            if (actualPort.length() > 0 && !String.valueOf(targetPort).equals(actualPort)) reason.append("当前端口为 ").append(actualPort).append("。");
            if (adbd.length() > 0) reason.append("adbd 状态：").append(adbd).append("。");
            if (startResult.output.length() > 0) reason.append("\n命令输出：").append(clip(startResult.output, 140));
            result.reason = reason.toString();
            return result;
        } catch (Exception ex) {
            result.mode = MODE_ROOT_FAILED;
            result.failureTitle = "自动开启失败";
            result.reason = "执行异常：" + ex.getClass().getSimpleName() + (ex.getMessage() == null ? "" : " " + ex.getMessage());
            return result;
        }
    }
    private EnsureResult disconnectConnection() {
        EnsureResult result = new EnsureResult();
        result.rootAvailable = true;
        result.requestedPort = port;
        try {
            adbGuardActive = false;
            RootExec clear = runSu(buildLmGuardCleanupScript() + "settings put global adb_wifi_enabled 0; setprop service.adb.tcp.port \"\"; stop adbd; sleep 1; start adbd", 25);
            result.commandOutput = clear.output;
            String actualPort = "";
            String adbd = "";
            boolean stillOpen = true;
            for (int i = 0; i < 10; i++) {
                actualPort = runSu("getprop service.adb.tcp.port", 8).output.trim();
                adbd = runSu("getprop init.svc.adbd", 8).output.trim();
                stillOpen = isLocalPortOpen(port);
                if (actualPort.length() == 0 && "running".equals(adbd) && !stillOpen) {
                    result.mode = MODE_DISCONNECTED;
                    result.port = "";
                    result.adbdState = adbd;
                    return result;
                }
                Thread.sleep(300);
            }
            result.mode = MODE_ROOT_FAILED;
            result.failureTitle = "断开失败";
            result.port = actualPort;
            result.adbdState = adbd;
            result.reason = "已执行断开命令，但网络 ADB 端口仍未关闭。当前端口：" + (actualPort.length() == 0 ? "空" : actualPort) + "，adbd：" + (adbd.length() == 0 ? "未知" : adbd) + "。";
            if (clear.output.length() > 0) result.reason += "\n命令输出：" + clip(clear.output, 140);
            return result;
        } catch (Exception ex) {
            result.mode = MODE_ROOT_FAILED;
            result.failureTitle = "断开失败";
            result.reason = "执行异常：" + ex.getClass().getSimpleName() + (ex.getMessage() == null ? "" : " " + ex.getMessage());
            return result;
        }
    }
    private void startQueryResponder() {
        if (querySocket != null) return;
        try {
            DatagramSocket socket = new DatagramSocket(null);
            socket.setReuseAddress(true);
            socket.bind(new InetSocketAddress(UDP_QUERY_PORT));
            querySocket = socket;
            Thread thread = new Thread(new Runnable() {
                @Override
                public void run() {
                    queryResponderLoop(socket);
                }
            }, "scrcpypad-query");
            thread.setDaemon(true);
            thread.start();
        } catch (Exception ex) {
            querySocket = null;
        }
    }
    private void onUsbStateBroadcast(Intent intent) {
        if (intent != null && intent.hasExtra("connected")) {
            lastUsbBroadcastConnected = Boolean.valueOf(intent.getBooleanExtra("connected", false));
            usbCableUnknown = false;
            if (!lastUsbBroadcastConnected.booleanValue()) {
                usbCableConnected = false;
                usbAdbActive = false;
            }
        }
    }
    private void applyRootUsbState(String sysUsbState, List<String> udcStates, String usbDumpText) {
        lastSysUsbState = sysUsbState == null ? "" : sysUsbState;
        // Physical USB from kernel UDC state (or dumpsys usb / sticky broadcast fallback),
        // NEVER from sys.usb.state which stays "adb" even with no cable attached.
        boolean attached = UsbNetworkTruth.resolveRootPhysicalUsb(udcStates, usbDumpText, lastUsbBroadcastConnected);
        usbCableConnected = attached;
        usbCableUnknown = false;
        usbAdbActive = attached && UsbNetworkTruth.hasAnyAdbFunction(lastSysUsbState);
    }
    private void applyNonRootUsbState(String sysUsbState) {
        lastSysUsbState = sysUsbState == null ? "" : sysUsbState;
        if (lastUsbBroadcastConnected != null) {
            usbCableConnected = lastUsbBroadcastConnected.booleanValue();
            usbCableUnknown = false;
        } else {
            // Without root or sticky broadcast evidence we must never claim a cable is plugged in.
            usbCableConnected = false;
            usbCableUnknown = UsbNetworkTruth.hasAnyAdbFunction(lastSysUsbState);
        }
        usbAdbActive = usbCableConnected && UsbNetworkTruth.hasAnyAdbFunction(lastSysUsbState);
    }
    private void registerUsbReceiver() {
        try {
            usbStateReceiver = new BroadcastReceiver() {
                @Override
                public void onReceive(Context context, Intent intent) {
                    onUsbStateBroadcast(intent);
                    scheduleStatusPoll(200);
                    uiHandler.post(new Runnable() {
                        @Override
                        public void run() {
                            if (!destroyed) applyLiveUi();
                        }
                    });
                }
            };
            IntentFilter filter = new IntentFilter("android.hardware.usb.action.USB_STATE");
            // USB_STATE is sticky: initial registration returns current state immediately.
            Intent sticky = registerReceiver(usbStateReceiver, filter);
            if (sticky != null) onUsbStateBroadcast(sticky);
        } catch (Exception ex) {
            usbStateReceiver = null;
        }
    }
        private BroadcastReceiver internalModeSyncReceiver;
        private void registerInternalModeSyncReceiver() {
            if (internalModeSyncReceiver != null) return;
            try {
                internalModeSyncReceiver = new BroadcastReceiver() {
                    @Override
                    public void onReceive(Context context, Intent intent) {
                        if (destroyed || intent == null) return;
                        String target = intent.getStringExtra("target_mode");
                        if (target != null) applySyncedModeFromPc(target);
                    }
                };
                IntentFilter f = new IntentFilter(ModeSyncReceiver.ACTION_INTERNAL);
                if (android.os.Build.VERSION.SDK_INT >= 33) registerReceiver(internalModeSyncReceiver, f, Context.RECEIVER_NOT_EXPORTED);
                else registerReceiver(internalModeSyncReceiver, f);
            } catch (Exception ex) {
                internalModeSyncReceiver = null;
            }
        }
        private void unregisterInternalModeSyncReceiver() {
            try {
                if (internalModeSyncReceiver != null) unregisterReceiver(internalModeSyncReceiver);
            } catch (Exception ignored) {
            }
            internalModeSyncReceiver = null;
        }
        private void unregisterUsbReceiver() {
        try {
            if (usbStateReceiver != null) unregisterReceiver(usbStateReceiver);
        } catch (Exception ignored) {
        }
        usbStateReceiver = null;
    }
    private void queryResponderLoop(DatagramSocket socket) {
        if (socket == null) return;
        // Larger buffer: signed envelopes add ~170 bytes of kid/ts/nonce/mac metadata.
        byte[] buffer = new byte[2048];
        while (!destroyed && !socket.isClosed()) {
            try {
                DatagramPacket packet = new DatagramPacket(buffer, buffer.length);
                socket.receive(packet);
                String text = new String(packet.getData(), packet.getOffset(), packet.getLength(), StandardCharsets.UTF_8).trim();
                String senderIp = packet.getAddress() == null ? "" : packet.getAddress().getHostAddress();
                if (text.startsWith("SCRCPYPAD_PAIR2_REQ v1")) {
                    handlePhonePair2Request(text, packet, socket);
                    continue;
                }
                if (text.startsWith(SecureEnvelope.PREFIX)) {
                    SecureEnvelope.Parsed parsed = SecureEnvelope.parse(text);
                    if (parsed == null) continue;
                    PairedPcStore.Entry pc = pcStore.findByKid(parsed.kid);
                    if (pc == null) {
                        Log.w(TAG_SEC, "Dropped envelope with unknown/revoked kid from " + senderIp);
                        continue;
                    }
                    byte[] keyBytes = SecureEnvelope.fromHex(pc.keyHex);
                    // Verify HMAC BEFORE consuming nonce so forged floods cannot burn nonces.
                    if (!SecureEnvelope.verifyMac(keyBytes, parsed)) {
                        Log.w(TAG_SEC, "Dropped envelope with bad signature from " + senderIp);
                        continue;
                    }
                    long nowLocal = System.currentTimeMillis();
                    long effectiveNow = nowLocal + pcTimeOffsetMs;
                    if (Math.abs(parsed.ts - effectiveNow) > 15L * 60L * 1000L) {
                        Log.w(TAG_SEC, "Dropped envelope outside clock window from " + senderIp);
                        continue;
                    }
                    if (!nonceCache.tryUse(parsed.kid + ":" + parsed.nonce)) {
                        Log.w(TAG_SEC, "Dropped replay envelope nonce from " + senderIp);
                        continue;
                    }
                    // Only cryptographically verified envelopes can mark the PC linked.
                    pcLinkedAt = nowLocal;
                    pcLinkedIp = senderIp;
                    pcTimeOffsetMs = parsed.ts - nowLocal;
                    pc.host = senderIp;
                    handleVerifiedInner(pc, parsed.inner, packet.getAddress(), packet.getPort());
                    continue;
                }
                if (text.startsWith(FIND_REQ_PREFIX)) {
                    // Read-only LAN discovery reply for PC auto-scan: no secrets, no control actions, rate-limited.
                    if (isPrivateLanIpv4(senderIp)) {
                        long nowMs = System.currentTimeMillis();
                        if (nowMs - lastFindAckAtMs >= 2000L) {
                            lastFindAckAtMs = nowMs;
                            String model = android.os.Build.MODEL == null ? "Android" : android.os.Build.MODEL.replaceAll("[\\s\\r\\n]+", "-");
                            int knownPort = (activePort >= MIN_PORT && activePort <= MAX_PORT) ? activePort : 0;
                            String ack = FIND_ACK_PREFIX + "model=" + model + " port=" + knownPort;
                            try {
                                byte[] b = ack.getBytes(StandardCharsets.UTF_8);
                                socket.send(new DatagramPacket(b, b.length, packet.getAddress(), packet.getPort()));
                            } catch (Exception ignored) {
                            }
                        }
                    }
                    continue;
                }
                if (text.startsWith("SCRCPYPAD_DISCOVER v2")) {
                    // Discovery beacon is ONLY a pairing hint; it never sets pcLinkedAt or mirror state.
                    if (senderIp.length() > 0) {
                        discoveredPcIp = senderIp;
                        discoveredPcAt = System.currentTimeMillis();
                        if (!isPcLinkedFresh()) {
                            uiHandler.post(new Runnable() {
                                @Override
                                public void run() {
                                    if (!destroyed) applyLiveUi();
                                }
                            });
                        }
                    }
                    continue;
                }
                // Legacy unsigned control/status packets are never accepted by this client.
                if (text.startsWith("SCRCPYPAD_")) {
                    Log.w(TAG_SEC, "Rejected unsigned legacy control packet from " + senderIp);
                }
            } catch (Exception ex) {
                if (destroyed || socket.isClosed()) break;
            }
        }
    }
    private void handleVerifiedInner(PairedPcStore.Entry pc, String inner, InetAddress replyAddr, int replyPort) {
        try {
            if ("SCRCPYPAD_PC_REVOKE v1".equals(inner)) {
                // Inner message arrived inside a verified SCRCPYPAD2 envelope (kid matched, HMAC verified,
                // clock window and nonce replay checks passed). Authenticated PC-originated unbind notice.
                pcStore.removeByKid(pc.kid);
try { onTrustedPcRemovedAsync(); } catch (Exception ignored) {}
pcMirrorOpen = false;
                pcFullscreen = false;
                pcLinkedAt = 0L;
                pcLinkedIp = "";
                lastRevokedAtMs = System.currentTimeMillis();
                                Log.i(TAG_SEC, "Applied signed PC revoke notice for kid=" + pc.kid);
                                final boolean noMorePaired = (pcStore == null || !pcStore.hasAny());
                                if (noMorePaired && rootGranted) {
                                    // Match manual "断开并解除配对" behavior: close Root TCP ADB (5555) and restart adbd so
                                    // any still-open adb socket to the removed PC is physically dropped as well.
                                    Toast.makeText(this, L10n.t("电脑端已移除本设备并解除配对，正在关闭网络 ADB…"), Toast.LENGTH_SHORT).show();
                                    new Thread(new Runnable() {
                                        @Override
                                        public void run() {
                                            final EnsureResult disc = disconnectConnection();
                                            uiHandler.post(new Runnable() {
                                                @Override
                                                public void run() {
                                                    if (destroyed) return;
                                                    if (disc != null && disc.mode == MODE_DISCONNECTED) {
                                                        lastResult = disc;
                                                    }
                                                    applyLiveUi();
                                                    Toast.makeText(MainActivity.this, L10n.t("电脑端已移除本设备并解除配对，已关闭网络 ADB"), Toast.LENGTH_LONG).show();
                                                }
                                            });
                                        }
                                    }, "lm-revoke-close-adb").start();
                                } else {
                                    uiHandler.post(new Runnable() {
                                        @Override
                                        public void run() {
                                            if (!destroyed) {
                                                applyLiveUi();
                                                Toast.makeText(MainActivity.this, L10n.t("电脑端已移除本设备并解除配对，可重新输入配对码连接"), Toast.LENGTH_LONG).show();
                                            }
                                        }
                                    });
                                }
                                return;
                            }
                            if ("SCRCPYPAD_OPEN_ADB v1".equals(inner)) {
    final String requesterIp = replyAddr != null ? replyAddr.getHostAddress() : "";
    final PairedPcStore.Entry reqPc = pc;
    final InetAddress reqReplyAddr = replyAddr;
    final int reqReplyPort = replyPort;
    // Handle asynchronously on executor so UDP queryResponderLoop NEVER blocks on Root shell execution.
    try {
        executor.execute(new Runnable() {
            @Override
            public void run() {
                handleOpenAdbRequest(requesterIp);
                if (destroyed) return;
                int curPort = activePort;
                boolean listeningNow = curPort >= MIN_PORT && curPort <= MAX_PORT && isLocalPortOpen(curPort);
                String reply = STATE_PREFIX + "port=" + (listeningNow ? curPort : 0)
                        + " epoch=" + (listeningNow ? connectionEpoch : 0L)
                        + " active=" + (listeningNow ? 1 : 0)
                        + " usb=" + ((usbCableConnected || usbAdbActive) ? "1" : "0")
                        + " preferUsb=" + (usbPreferWired ? "1" : "0") + " cmode=" + currentConnectionModeToken();
                sendSignedInner(reqPc, reply, reqReplyAddr, reqReplyPort);
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        if (!destroyed) applyLiveUi();
                    }
                });
            }
        });
    } catch (Exception ex) {
        Log.w(TAG_SEC, "OPEN_ADB dispatch failed: " + ex.getClass().getSimpleName());
    }
    return;
}
            if (PC_STATE_PREFIX.equals(inner) || inner.startsWith(PC_STATE_PREFIX)) {
                String mirrorValue = tokenValue(inner, "mirror");
                String fullscreenValue = tokenValue(inner, "fullscreen");
                String viaUsbValue = tokenValue(inner, "viaUsb");
                                String preferUsbToken = tokenValue(inner, "preferUsb");
                                String cmodeToken = tokenValue(inner, "cmode");
                                String pcAudioToken = tokenValue(inner, "audio");
                                if (pcAudioToken != null && ("computer".equals(pcAudioToken) || "tablet".equals(pcAudioToken) || "both".equals(pcAudioToken))) {
                                    audioModeUi = pcAudioToken;
                                    if (!pendingPcRequestAction.startsWith("audio_")) audioModePending = "";
                                }
                                if (mirrorValue != null) pcMirrorOpen = "1".equals(mirrorValue);
                if (fullscreenValue != null) pcFullscreen = "1".equals(fullscreenValue);
                if (viaUsbValue != null) pcViaUsb = "1".equals(viaUsbValue);
                if ("1".equals(preferUsbToken) || "0".equals(preferUsbToken)) {
                boolean wantUsbPref = "1".equals(preferUsbToken);
                if (usbPreferWired != wantUsbPref) {
                usbPreferWired = wantUsbPref;
                prefs.edit().putBoolean("usb_prefer_wired", usbPreferWired).apply();
                }
                }
                String syncTarget = null;
                if ("usb".equals(cmodeToken)) syncTarget = CHOICE_USB;
                else if ("wifi".equals(cmodeToken)) syncTarget = prefs != null ? prefs.getString("last_wifi_mode", CHOICE_ROOT) : CHOICE_ROOT;
                else if ("wifi_root".equals(cmodeToken)) syncTarget = CHOICE_ROOT;
                else if ("wifi_adb".equals(cmodeToken)) syncTarget = CHOICE_ADB;
                else if ("1".equals(preferUsbToken)) syncTarget = CHOICE_USB;
                else if ("0".equals(preferUsbToken)) syncTarget = prefs != null ? prefs.getString("last_wifi_mode", CHOICE_ROOT) : CHOICE_ROOT;
                if (syncTarget != null && !syncTarget.equals(connectionMode)) {
                final String modeToApply = syncTarget;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        applySyncedModeFromPc(modeToApply);
                    }
                });
                }
                if (!pcMirrorOpen) pcFullscreen = false;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        if (!destroyed) { applyLiveUi(); applyPcMirrorUi(); }
                    }
                });
                return;
            }
            if (inner.startsWith(ACK_PREFIX)) {
                handlePcAck(inner);
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        if (!destroyed) applyLiveUi();
                    }
                });
                return;
            }
            if ("SCRCPYPAD_PC_LINKED v1".equals(inner)) {
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        if (!destroyed) applyLiveUi();
                    }
                });
                return;
            }
            if (!QUERY_PREFIX.equals(inner)) return;
            long requestSeq;
            String requestAction;
            String requestIp;
            synchronized (pcRequestLock) {
                requestSeq = pendingPcRequestSeq;
                requestAction = pendingPcRequestAction;
                requestIp = pendingPcRequestIp;
            }
            if (requestSeq > 0L && requestAction.length() > 0
                    && (requestIp.length() == 0 || requestIp.equals(pcLinkedIp))) {
                String request = REQUEST_PREFIX + "seq=" + requestSeq + " action=" + requestAction;
                sendSignedInner(pc, request, replyAddr, replyPort);
            }
            int current = activePort;
            boolean active = current >= MIN_PORT && current <= MAX_PORT;
            String reply = STATE_PREFIX + "port=" + (active ? current : 0)
                    + " epoch=" + (active ? connectionEpoch : 0L)
                    + " active=" + (active ? 1 : 0)
                    + " usb=" + ((usbCableConnected || usbAdbActive) ? "1" : "0")
                    + " preferUsb=" + (usbPreferWired ? "1" : "0") + " cmode=" + currentConnectionModeToken();
            sendSignedInner(pc, reply, replyAddr, replyPort);
            uiHandler.post(new Runnable() {
                @Override
                public void run() {
                    if (!destroyed) applyLiveUi();
                }
            });
        } catch (Exception ex) {
            Log.w(TAG_SEC, "handleVerifiedInner error: " + ex.getClass().getSimpleName());
        }
    }
    private void notifyPcsUnpairAsync(List<PairedPcStore.Entry> pcs) {
            if (pcs == null || pcs.isEmpty()) return;
            final List<String> hosts = new ArrayList<String>();
            final List<List<String>> allTokens = new ArrayList<List<String>>();
            for (PairedPcStore.Entry e : pcs) {
                if (e == null || !isValidIpv4Strict(e.host) || e.kid == null || e.keyHex == null) continue;
                List<String> list = new ArrayList<String>();
                byte[] keyBytes = SecureEnvelope.fromHex(e.keyHex);
                if (keyBytes == null || keyBytes.length == 0) continue;
                for (int i = 0; i < 10; i++) {
                    try {
                        String wire = SecureEnvelope.wrap("SCRCPYPAD_PHONE_UNPAIR v1 kid=" + e.kid, e.kid, keyBytes, System.currentTimeMillis() + pcTimeOffsetMs, SecureEnvelope.newNonce());
                        if (wire != null && wire.length() > 0) list.add(wire);
                    } catch (Exception ignored) {}
                }
                if (!list.isEmpty()) {
                    hosts.add(e.host.trim());
                    allTokens.add(list);
                }
            }
            if (hosts.isEmpty()) return;
            Thread t = new Thread(new Runnable() {
                @Override
                public void run() {
                    int[] delays = new int[] { 0, 300, 800, 1500, 2500, 4000, 6000, 9000, 13000, 18000 };
                    DatagramSocket s = null;
                    try {
                        s = new DatagramSocket();
                        for (int round = 0; round < delays.length; round++) {
                            if (round > 0) { try { Thread.sleep(delays[round] - delays[round - 1]); } catch (Exception ignored) {} }
                            for (int h = 0; h < hosts.size(); h++) {
                                List<String> list = allTokens.get(h);
                                if (round >= list.size()) continue;
                                try {
                                    byte[] data = list.get(round).getBytes(StandardCharsets.UTF_8);
                                    s.send(new DatagramPacket(data, data.length, InetAddress.getByName(hosts.get(h)), 47823));
                                } catch (Exception ignored) {}
                            }
                        }
                        Log.i(TAG_SEC, "PHONE_UNPAIR notifications dispatched to " + hosts.size() + " PC(s)");
                    } catch (Exception ex) {
                        Log.w(TAG_SEC, "notifyPcsUnpairAsync failed: " + ex.getClass().getSimpleName());
                    } finally {
                        if (s != null) { try { s.close(); } catch (Exception ignored) {} }
                    }
                }
            }, "lm-unpair-notify");
            t.setDaemon(true);
            t.start();
        }
        private void sendSignedInner(PairedPcStore.Entry pc, String inner, InetAddress address, int port) {
        try {
            DatagramSocket socket = querySocket;
            if (socket == null || socket.isClosed()) return;
            long ts = System.currentTimeMillis() + pcTimeOffsetMs;
            String wire = SecureEnvelope.wrap(inner, pc.kid, SecureEnvelope.fromHex(pc.keyHex), ts, SecureEnvelope.newNonce());
            byte[] data = wire.getBytes(StandardCharsets.UTF_8);
            socket.send(new DatagramPacket(data, data.length, address, port));
        } catch (Exception ex) {
            Log.w(TAG_SEC, "sendSignedInner failed: " + ex.getClass().getSimpleName());
        }
    }
    private void showPairDialog() {
        if (destroyed) return;
        dismissTransientDialogs(false);
        final AlertDialog dialog = new AlertDialog.Builder(this).create();
        final ScrollView scrollView = new ScrollView(this);
        scrollView.setFillViewport(true);
        FrameLayout outer = new FrameLayout(this);
        outer.setPadding(dp(14), dp(14), dp(14), dp(14));
        scrollView.addView(outer, new ScrollView.LayoutParams(ScrollView.LayoutParams.MATCH_PARENT, ScrollView.LayoutParams.WRAP_CONTENT));
        LinearLayout card = new LinearLayout(this);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(22), dp(20), dp(22), dp(18));
        card.setBackground(rounded(COLOR_CARD, 26, 1, COLOR_BORDER));
        outer.addView(card, new FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.WRAP_CONTENT));
        card.addView(makeText("局域网安全配对", 20, COLOR_TEXT, true));

        // Three-step onboarding guide card (matches PC pair-first Add Device flow).
        LinearLayout guideBox = new LinearLayout(this);
        guideBox.setOrientation(LinearLayout.VERTICAL);
        guideBox.setPadding(dp(14), dp(10), dp(14), dp(10));
        guideBox.setBackground(rounded(COLOR_BLUE_SOFT, 16, 0, COLOR_BLUE_SOFT));
        guideBox.addView(makeText("1. 记下本机 6 位配对码", 13, COLOR_TEXT, true));
        guideBox.addView(makeText("2. 电脑「添加设备」里输入它", 12, COLOR_MUTED, false), matchWrap(4));
        guideBox.addView(makeText("3. 配对一次即可，此码用后即失效", 13, COLOR_TEXT, true), matchWrap(4));
        card.addView(guideBox, matchWrap(12));

        final EditText codeInput = makeGuideInput("输入 6 位配对码", "", true);
        codeInput.setContentDescription("配对码输入");
        codeInput.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(6)});
        codeInput.setImeOptions(android.view.inputmethod.EditorInfo.IME_ACTION_GO);
        LinearLayout codeRow = new LinearLayout(this);
        codeRow.setOrientation(LinearLayout.HORIZONTAL);
        codeRow.setGravity(Gravity.CENTER_VERTICAL);
        codeRow.addView(makeText("配对码", 13, COLOR_MUTED, false), new LinearLayout.LayoutParams(dp(62), LinearLayout.LayoutParams.WRAP_CONTENT));
        codeRow.addView(codeInput, new LinearLayout.LayoutParams(0, dp(44), 1f));
        codeRow.setVisibility(View.GONE);
        card.addView(codeRow, matchWrap(8));
        pairCodeBigDialog = makeText("------", 36, COLOR_ACCENT, true);
        pairCodeBigDialog.setGravity(Gravity.CENTER);
        pairCodeBigDialog.setTypeface(Typeface.create("monospace", Typeface.BOLD));
        pairCodeBigDialog.setBackground(rounded(COLOR_CARD_SOFT, 16, 1, COLOR_BORDER));
        pairCodeBigDialog.setContentDescription("phone-pair-code-dialog");
        pairCodeBigDialog.setLetterSpacing(0.12f);
        card.addView(pairCodeBigDialog, matchHeight(68, 10));

        String defaultIp = isPcLinkedFresh() ? pcLinkedIp : (discoveredPcIp != null && discoveredPcIp.length() > 0 ? discoveredPcIp : "");
        final EditText ipInput = makeGuideInput("电脑局域网 IP（留空则自动广播）", defaultIp, false);
        ipInput.setContentDescription("配对目标IP输入");
        ipInput.setInputType(InputType.TYPE_CLASS_NUMBER | InputType.TYPE_NUMBER_FLAG_DECIMAL);
        final LinearLayout ipEditRow = new LinearLayout(this);
        ipEditRow.setOrientation(LinearLayout.HORIZONTAL);
        ipEditRow.setGravity(Gravity.CENTER_VERTICAL);
        ipEditRow.setVisibility(View.GONE);
        ipEditRow.addView(makeText("电脑 IP", 13, COLOR_MUTED, false), new LinearLayout.LayoutParams(dp(86), LinearLayout.LayoutParams.WRAP_CONTENT));
        ipEditRow.addView(ipInput, new LinearLayout.LayoutParams(0, dp(44), 1f));
        card.addView(ipEditRow, matchWrap(6));
        final TextView ipToggleLabel = makeText(defaultIp.length() > 0
                ? ("电脑 IP：" + defaultIp + "（点此修改）")
                : "电脑 IP：自动搜索（点此填写）", 12, COLOR_ACCENT, false);
        ipToggleLabel.setPadding(dp(4), dp(4), dp(4), dp(2));
        ipToggleLabel.setContentDescription("手动展开电脑IP开关");
        ipToggleLabel.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                boolean expand = ipEditRow.getVisibility() != View.VISIBLE;
                ipEditRow.setVisibility(expand ? View.VISIBLE : View.GONE);
                if (expand) {
                    ipInput.requestFocus();
                    ipInput.setSelection(ipInput.getText().length());
                } else {
                    codeInput.requestFocus();
                }
            }
        });
        ipToggleLabel.setVisibility(View.GONE);
        card.addView(ipToggleLabel, matchWrap(2));

        final TextView dlgStatus = makeText("配对码准备中…", 12, COLOR_MUTED, false);
        dlgStatus.setContentDescription("配对弹窗状态");
        pairCodeStateDialog = dlgStatus;
        card.addView(dlgStatus, matchWrap(10));

        LinearLayout buttons = new LinearLayout(this);
        buttons.setGravity(Gravity.CENTER_VERTICAL);
        Button cancelBtn = makeButton("取消", false);
        cancelBtn.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                dismissKeyboard();
                dialog.dismiss();
            }
        });
        buttons.addView(cancelBtn, new LinearLayout.LayoutParams(0, dp(44), 1f));
        final Button pairBtn = makeButton("换一个新的配对码", true);
        pairBtn.setContentDescription("换配对码按钮");
        LinearLayout.LayoutParams pairLp = new LinearLayout.LayoutParams(0, dp(44), 2.3f);
        pairLp.leftMargin = dp(12);
        buttons.addView(pairBtn, pairLp);
        card.addView(buttons, matchWrap(4));
        pairBtn.setOnClickListener(new View.OnClickListener() {
        @Override
        public void onClick(View v) {
        startPhonePairSession();
        }
        });

        // Paired PC list moved below the action buttons so onboarding inputs stay front and center.
        List<PairedPcStore.Entry> existing = pcStore.list();
        if (existing.size() > 0) {
            View divider = new View(this);
            divider.setBackgroundColor(COLOR_BORDER);
            card.addView(divider, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(1)));
            card.addView(makeText("已配对的电脑（" + existing.size() + "）· 本机也可主动解除", 12, COLOR_MUTED, true), matchWrap(10));
            for (final PairedPcStore.Entry e : existing) {
                LinearLayout row = new LinearLayout(this);
                row.setGravity(Gravity.CENTER_VERTICAL);
                TextView label = makeText("IP " + e.host + " · 密钥 " + e.kid.substring(0, 6), 12, COLOR_TEXT, false);
                row.addView(label, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
                Button removeBtn = makeSoftBlueButton("解除");
                removeBtn.setTextSize(TypedValue.COMPLEX_UNIT_SP, 12);
                removeBtn.setContentDescription("解除配对-" + e.kid.substring(0, 4));
                removeBtn.setOnClickListener(new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        showModernConfirm("解除与这台电脑的配对？", "解除后本机立即拒绝该电脑发来的开门与控制请求，需要重新用手机配对码绑定。",
                                "解除配对", true, new Runnable() {
                                    @Override
                                    public void run() {
                                        List<PairedPcStore.Entry> oneUnpair = new ArrayList<PairedPcStore.Entry>();
                                        oneUnpair.add(e);
                                        pcStore.removeByKid(e.kid);
                                        notifyPcsUnpairAsync(oneUnpair);
                                        try { onTrustedPcRemovedAsync(); } catch (Exception ignored) {}
                                        pcMirrorOpen = false;
                                        pcFullscreen = false;
                                        pcLinkedAt = 0L;
                                        applyLiveUi();
                                        Toast.makeText(MainActivity.this, L10n.t("已解除配对"),  Toast.LENGTH_SHORT).show();
                                    }
                                });
                    }
                });
                LinearLayout.LayoutParams rmLp = new LinearLayout.LayoutParams(dp(72), dp(36));
                rmLp.leftMargin = dp(8);
                row.addView(removeBtn, rmLp);
                card.addView(row, matchWrap(6));
            }
        }

        dialog.setView(scrollView);
        dialog.setCanceledOnTouchOutside(true);
        dialog.show();
                L10n.track(dialog);
        Window window = dialog.getWindow();
        if (window != null) {
            window.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
            int maxWidth = Math.min(getResources().getDisplayMetrics().widthPixels - dp(28), dp(440));
            window.setLayout(maxWidth, WindowManager.LayoutParams.WRAP_CONTENT);
            window.setGravity(Gravity.CENTER);
            window.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        }
        transientDialog = dialog;
        pairCodeDialogRef = dialog;

        // Auto-focus code field and open numeric keyboard once dialog window settles.
        uiHandler.postDelayed(new Runnable() {
            @Override
            public void run() {
                if (!dialog.isShowing() || destroyed) return;
                int screenH = getResources().getDisplayMetrics().heightPixels;
                int maxH = (int) (screenH * 0.86f);
                if (scrollView.getHeight() > maxH) {
                android.view.ViewGroup.LayoutParams lp = scrollView.getLayoutParams();
                lp.height = maxH;
                scrollView.setLayoutParams(lp);
                }
                ensurePhonePairSessionActive();
                refreshPhonePairCodeUi();
                }
                }, 120);
    }
    private void triggerPairFromDialog(final EditText ipInput, final EditText codeInput, final TextView statusView, final AlertDialog dialog, final Button pairBtn) {
        if (pairBtn == null || !pairBtn.isEnabled()) return;
        dismissKeyboard();
        pairBtn.setEnabled(false);
        startPairingAttempt(ipInput.getText().toString().trim(), codeInput.getText().toString().trim(), statusView, dialog, pairBtn);
    }
    private void copyToClipboard(String label, String text, String toastText) {
        try {
            ClipboardManager clipboard = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
            if (clipboard == null) throw new IllegalStateException("clipboard unavailable");
            clipboard.setPrimaryClip(ClipData.newPlainText(label, text));
            Toast.makeText(this, toastText, Toast.LENGTH_SHORT).show();
        } catch (Exception ex) {
            Toast.makeText(this, L10n.t("复制失败，请手动记录"),  Toast.LENGTH_SHORT).show();
        }
    }
    private void dismissKeyboard() {
        try {
            android.view.View focused = getCurrentFocus();
            if (focused != null) {
                android.view.inputmethod.InputMethodManager imm = (android.view.inputmethod.InputMethodManager) getSystemService(Context.INPUT_METHOD_SERVICE);
                if (imm != null) imm.hideSoftInputFromWindow(focused.getWindowToken(), 0);
            }
        } catch (Exception ignored) {
        }
    }
    private boolean isPrivateLanIpv4(String ip) {
        if (ip == null) return false;
        if (ip.startsWith("192.168.") || ip.startsWith("10.")) return true;
        if (ip.startsWith("172.")) {
            try {
                int dot = ip.indexOf('.', 4);
                if (dot <= 4) return false;
                int second = Integer.parseInt(ip.substring(4, dot));
                return second >= 16 && second <= 31;
            } catch (Exception ignored) {
            }
        }
        return false;
    }

    private void startPhonePairSession() {
            synchronized (pairCodeLock) {
                phonePairCode = SecureEnvelope.newPairCode();
                phonePairSaltHex = SecureEnvelope.randomHex(16);
                phonePairExpireAtMs = System.currentTimeMillis() + PHONE_PAIR_TTL_MS;
                phonePairFails = 0;
                phonePairActive = true;
                phonePairNotice = "";
            }
            refreshPhonePairCodeUi();
        }
        private void ensurePhonePairSessionActive() {
            boolean needNew = false;
            synchronized (pairCodeLock) {
                if (!phonePairActive || phonePairCode.length() != 6 || System.currentTimeMillis() > phonePairExpireAtMs) needNew = true;
            }
            if (needNew) startPhonePairSession();
        }
        private void refreshPhonePairCodeUi() {
            if (Looper.myLooper() != Looper.getMainLooper()) {
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        refreshPhonePairCodeUi();
                    }
                });
                return;
            }
            String big = "------";
            String state;
            int color = COLOR_MUTED;
            synchronized (pairCodeLock) {
                long now = System.currentTimeMillis();
                boolean valid = phonePairActive && phonePairCode.length() == 6 && now <= phonePairExpireAtMs;
                if (phonePairActive && (!valid || phonePairCode.length() != 6)) {
                    phonePairActive = false;
                    phonePairCode = "";
                    if (phonePairNotice.length() == 0) phonePairNotice = "配对码已过期，请点击「换一个新的配对码」";
                }
                if (valid) {
                    big = phonePairCode;
                    int sec = (int) Math.max(1L, (phonePairExpireAtMs - now) / 1000L);
                    state = "配对码有效 · 请在电脑上输入 · 剩余 " + (sec / 60) + "分" + String.format(java.util.Locale.US, "%02d", sec % 60) + "秒 · 用一次即失效";
                    color = COLOR_ACCENT;
                    if (phonePairNotice.length() > 0) {
                        state = phonePairNotice + "\n" + state;
                        color = COLOR_AMBER_TEXT;
                    }
                } else {
                    state = phonePairNotice.length() > 0 ? phonePairNotice : "点击「换一个新的配对码」后，在电脑窗口②输入手机上的 6 位数字";
                    color = phonePairNotice.startsWith("✓") ? (darkMode ? Color.parseColor("#34D399") : Color.parseColor("#059669")) : (phonePairNotice.length() > 0 ? COLOR_RED_TEXT : COLOR_MUTED);
                }
            }
            if (pairCodeBigInline != null) pairCodeBigInline.setText(big);
            if (pairCodeBigDialog != null) pairCodeBigDialog.setText(big);
            if (guideLmStatus != null && guideInlinePairPanel != null && guideInlinePairPanel.getVisibility() == View.VISIBLE) {
                guideLmStatus.setText(state);
                guideLmStatus.setTextColor(color);
            }
            if (pairCodeStateDialog != null) {
                pairCodeStateDialog.setText(state);
                pairCodeStateDialog.setTextColor(color);
            }
        }
        private String tokenValueSafe(String text, String key) {
            String v = SecureEnvelope.getToken(text, key);
            return v == null ? "" : v;
        }
        private void sendPair2Text(DatagramSocket socket, String msg, DatagramPacket reqPacket) {
            try {
                if (socket == null || reqPacket == null || reqPacket.getAddress() == null) return;
                byte[] b = msg.getBytes(StandardCharsets.UTF_8);
                socket.send(new DatagramPacket(b, b.length, reqPacket.getAddress(), reqPacket.getPort()));
            } catch (Exception ignored) {
            }
        }
        private void handlePhonePair2Request(String text, DatagramPacket packet, DatagramSocket socket) {
            final String senderIp = packet.getAddress() != null ? packet.getAddress().getHostAddress() : "";
            String code = tokenValueSafe(text, "code").trim();
            String reqNonce = tokenValueSafe(text, "nonce").trim().toLowerCase(java.util.Locale.US);
            if ((!isPrivateLanIpv4(senderIp) && !"127.0.0.1".equals(senderIp))
                    || !code.matches("\\d{6}") || !SecureEnvelope.isHexRange(reqNonce, 16, 64)) {
                sendPair2Text(socket, "SCRCPYPAD_PAIR2_ERR v1 reason=bad_request", packet);
                return;
            }
            byte[] keyBytes = null;
            String saltHex = null;
            String errReason = null;
            String errExtra = null;
            synchronized (pairCodeLock) {
                long now = System.currentTimeMillis();
                if (!phonePairActive || phonePairCode.length() != 6 || now > phonePairExpireAtMs) {
                    errReason = "expired";
                } else if (phonePairFails >= PHONE_PAIR_MAX_FAILS) {
                    phonePairActive = false;
                    phonePairCode = "";
                    phonePairNotice = "错误次数过多，配对码已作废，请点下方按钮刷新";
                    errReason = "locked";
                } else if (!SecureEnvelope.fixedTimeEquals(code, phonePairCode)) {
                    phonePairFails++;
                    if (phonePairFails >= PHONE_PAIR_MAX_FAILS) {
                        phonePairActive = false;
                        phonePairCode = "";
                        phonePairNotice = "连续输错 5 次，配对码已作废，请点击按钮刷新新码";
                        errReason = "locked";
                    } else {
                        int left = PHONE_PAIR_MAX_FAILS - phonePairFails;
                        phonePairNotice = "有电脑输错了配对码（已拦截 " + phonePairFails + "/5 次）";
                        errReason = "bad_code";
                        errExtra = String.valueOf(left);
                    }
                } else {
                    saltHex = phonePairSaltHex;
                    byte[] saltBytes = SecureEnvelope.fromHex(saltHex);
                    keyBytes = SecureEnvelope.deriveKey(phonePairCode, saltBytes);
                    phonePairActive = false;
                    phonePairCode = "";
                    phonePairNotice = "✓ 已与电脑安全配对成功！";
                }
            }
            if (errReason != null) {
                String r = "SCRCPYPAD_PAIR2_ERR v1 reason=" + errReason + (errExtra != null ? " remaining=" + errExtra : "");
                sendPair2Text(socket, r, packet);
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        refreshPhonePairCodeUi();
                    }
                });
                return;
            }
            String kid;
            while (true) {
                kid = SecureEnvelope.randomHex(8);
                if (pcStore.findByKid(kid) == null) break;
            }
            String replyNonce = SecureEnvelope.newNonce();
            long ts = System.currentTimeMillis();
            String proof = SecureEnvelope.computePairProof(keyBytes, saltHex, kid, reqNonce, replyNonce, ts);
            String appId = pcStore.getOrCreateAppId();
    
            PairedPcStore.Entry entry = new PairedPcStore.Entry();
            entry.appId = appId;
            entry.kid = kid;
            entry.keyHex = SecureEnvelope.toHex(keyBytes);
            entry.host = senderIp;
            pcStore.upsert(entry);
            lastRevokedAtMs = 0L;
            pcTimeOffsetMs = ts - System.currentTimeMillis();
            nonceCache.clear();
            pcLinkedAt = System.currentTimeMillis();
            pcLinkedIp = senderIp;
            Log.i(TAG_SEC, "Pair2 accepted (phone-issued code) from " + senderIp + " kid=" + kid);
    
            String ok = "SCRCPYPAD_PAIR2_OK v1 appId=" + appId + " salt=" + saltHex + " kid=" + kid
                    + " ts=" + ts + " nonce=" + replyNonce + " proof=" + proof;
            sendPair2Text(socket, ok, packet);
try {
ensureRootAndApplyGuard(normalizePort(port), senderIp);
} catch (Exception ignored) {}
            uiHandler.post(new Runnable() {
                @Override
                public void run() {
                    if (destroyed) return;
                    applyLiveUi();
                    refreshPhonePairCodeUi();
                    Toast.makeText(MainActivity.this, L10n.t("安全配对成功！本机防火墙已放行此电脑，可直接投屏"),  Toast.LENGTH_SHORT).show();
                                        final AlertDialog dlgToClose = pairCodeDialogRef;
                                        if (dlgToClose != null && dlgToClose.isShowing()) {
                                            uiHandler.postDelayed(new Runnable() {
                                                @Override
                                                public void run() {
                                                    try { if (dlgToClose.isShowing()) dlgToClose.dismiss(); } catch (Exception ignored) {}
                                                }
                                            }, 1000);
                                        }
                }
            });
        }
    
        // ===== On-demand wireless ADB with Root iptables whitelist (LM_GUARD) =====
        private boolean isValidIpv4Strict(String ip) {
            if (ip == null || ip.length() < 7 || ip.length() > 15) return false;
            String[] parts = ip.split("\\.");
            if (parts.length != 4) return false;
            for (String p : parts) {
                if (p.length() == 0 || p.length() > 3) return false;
                for (int i = 0; i < p.length(); i++) if (p.charAt(i) < '0' || p.charAt(i) > '9') return false;
                try {
                    int v = Integer.parseInt(p);
                    if (v < 0 || v > 255) return false;
                } catch (Exception ex) {
                    return false;
                }
            }
            return true;
        }
        private String buildLmGuardCleanupScript() {
            return "while iptables -D INPUT -j " + LM_GUARD_CHAIN + " 2>/dev/null; do :; done; iptables -F " + LM_GUARD_CHAIN
                    + " 2>/dev/null; iptables -X " + LM_GUARD_CHAIN + " 2>/dev/null; ";
        }
        private java.util.LinkedHashSet<String> collectGuardWhitelistIps(String requesterIp, int portInt) {
            java.util.LinkedHashSet<String> ips = new java.util.LinkedHashSet<String>();
if (isValidIpv4Strict(requesterIp) && !requesterIp.startsWith("127.")) ips.add(requesterIp);
try {
for (PairedPcStore.Entry e : pcStore.list()) {
if (isValidIpv4Strict(e.host) && !e.host.startsWith("127.")) ips.add(e.host);
}
} catch (Exception ignored) {}
            try {
                String out = runSu("ss -Htn 2>/dev/null || netstat -tn 2>/dev/null", 4).output;
                for (String raw : out.split("\\n")) {
                    String line = raw.trim();
                    if (line.length() == 0 || line.indexOf("LISTEN") >= 0) continue;
                    String[] tok = line.split("\\s+");
                    for (int i = 0; i < tok.length - 1; i++) {
                        String local = tok[i];
                        int colon = local.lastIndexOf(':');
                        if (colon > 0 && local.substring(colon + 1).equals(String.valueOf(portInt))) {
                            String peer = tok[tok.length - 1];
                            int pc2 = peer.lastIndexOf(':');
                            String pip = pc2 > 0 ? peer.substring(0, pc2) : peer;
                            pip = pip.replace("[", "").replace("]", "").trim();
                            if (isValidIpv4Strict(pip) && !pip.startsWith("127.")) ips.add(pip);
                        }
                    }
                }
            } catch (Exception ignored) {
            }
            return ips;
        }
        private boolean applyLmGuardFirewall(int portInt, java.util.Set<String> ips) {
        if (portInt < 1024 || portInt > 65535) return false;
        StringBuilder sb = new StringBuilder();
        sb.append("iptables -N ").append(LM_GUARD_CHAIN).append(" 2>/dev/null; ");
        sb.append(buildLmGuardCleanupScript());
        sb.append("iptables -N ").append(LM_GUARD_CHAIN).append(" 2>/dev/null; ");
        sb.append("iptables -I INPUT 1 -j ").append(LM_GUARD_CHAIN).append("; ");
        if (ips != null) {
        for (String ip : ips) {
        if (!isValidIpv4Strict(ip)) continue;
        sb.append("iptables -A ").append(LM_GUARD_CHAIN).append(" -i wlan0 -p tcp --dport ").append(portInt)
        .append(" -s ").append(ip).append(" -j RETURN; ");
        }
        }
        sb.append("iptables -A ").append(LM_GUARD_CHAIN).append(" -i wlan0 -p tcp --dport ").append(portInt).append(" -j DROP; ");
            RootExec r = runSu(sb.toString(), 20);
            Log.i(TAG_SEC, "LM_GUARD firewall applied for port " + portInt + " ips=" + ips + " ok=" + r.ok);
            return r.ok;
        }
    private void ensureRootAndApplyGuard(int targetPort, String extraIp) {
        if (!rootGranted) {
            RootExec id = runSu("id", 10);
            if (id.ok && id.output.contains("uid=0")) rootGranted = true;
        }
        if (rootGranted) applyGuardForKnownPcs(targetPort, extraIp);
    }
    private void refreshGuardWhitelistIfRootReady() {
    if (!rootGranted) return;
    applyGuardForKnownPcs(normalizePort(port), null);
    }
    private void onTrustedPcRemovedAsync() {
        new Thread(new Runnable() {
            @Override
            public void run() {
                try { refreshGuardWhitelistIfRootReady(); } catch (Exception ignored) {}
            }
        }, "lm-guard-unpair-refresh").start();
    }
    private void applyGuardForKnownPcs(int targetPort, String extraIp) {
    if (targetPort < MIN_PORT || targetPort > MAX_PORT || !rootGranted) return;
    java.util.LinkedHashSet<String> ips = new java.util.LinkedHashSet<String>();
    for (PairedPcStore.Entry e : pcStore.list()) {
    if (isValidIpv4Strict(e.host) && !e.host.startsWith("127.")) ips.add(e.host);
    }
    if (applyLmGuardFirewall(targetPort, ips)) {
    adbGuardActive = true;
    adbGuardLastActiveAtMs = System.currentTimeMillis();
    if (ips.isEmpty()) {
    // Unpaired / disconnected: whitelist has ZERO allowed IPs (all TCP 5555 DROPped).
    // Restart adbd to immediately sever any pre-existing ADB TCP sessions as well.
    runSu("setprop service.adb.tcp.port " + targetPort + "; stop adbd; sleep 1; start adbd", 25);
    }
    }
    }
    private void handleOpenAdbRequest(String requesterIp) {
            if (!isValidIpv4Strict(requesterIp) || requesterIp.startsWith("127.")) return;
            synchronized (adbGuardLock) {
                if (adbGuardActionRunning) return;
                adbGuardActionRunning = true;
            }
            try {
                int targetPort = (activePort >= MIN_PORT && activePort <= MAX_PORT) ? activePort : normalizePort(port);
                if (targetPort < MIN_PORT || targetPort > MAX_PORT) targetPort = DEFAULT_PORT;
                boolean wasListening = isLocalPortOpen(targetPort);
                boolean hasRoot = rootGranted;
                if (!hasRoot) {
                    RootExec id = runSu("id", 15);
                    if (id.ok && id.output.contains("uid=0")) { hasRoot = true; rootGranted = true; }
                }
                if (!hasRoot) {
                    Log.w(TAG_SEC, "OPEN_ADB received but root not granted; cannot apply iptables whitelist");
                    return;
                }
                java.util.LinkedHashSet<String> allowed = collectGuardWhitelistIps(requesterIp, targetPort);
                // 1) Apply iptables whitelist FIRST so no unapproved IP can touch the port when it opens.
                applyLmGuardFirewall(targetPort, allowed);
                // 2) Start wireless ADB only if it is not already listening (never bounce a live session).
                if (!wasListening) {
                    String adbEnabled = runSu("settings get global adb_enabled", 10).output.trim();
                    if (!"1".equals(adbEnabled)) runSu("settings put global adb_enabled 1", 10);
                    runSu("setprop service.adb.tcp.port " + targetPort + "; stop adbd; sleep 1; start adbd", 30);
                    for (int i = 0; i < 15; i++) {
                        if (isLocalPortOpen(targetPort)) break;
                        try { Thread.sleep(350L); } catch (Exception ignored) {}
                    }
                }
                if (isLocalPortOpen(targetPort)) {
                    activePort = targetPort;
                    connectionEpoch = Math.max(System.currentTimeMillis(), connectionEpoch + 1L);
                    if (lastResult == null) lastResult = new EnsureResult();
                    lastResult.mode = MODE_ROOT_OK;
                    lastResult.requestedPort = targetPort;
                    lastResult.port = String.valueOf(targetPort);
                    lastResult.adbdState = "running";
                    adbGuardActive = true;
                    adbGuardLastActiveAtMs = System.currentTimeMillis();
                    Log.i(TAG_SEC, "On-demand ADB open succeeded for " + requesterIp + " on port " + targetPort);
                } else {
                    Log.w(TAG_SEC, "On-demand ADB open failed to listen on port " + targetPort);
                }
            } catch (Exception ex) {
                Log.w(TAG_SEC, "handleOpenAdbRequest error: " + ex.getClass().getSimpleName());
            } finally {
                synchronized (adbGuardLock) { adbGuardActionRunning = false; }
            }
        }
        private void closeAdbGuardPort(String reason) {
            synchronized (adbGuardLock) {
                if (adbGuardActionRunning) return;
                adbGuardActionRunning = true;
            }
            try {
                adbGuardActive = false;
                runSu("setprop service.adb.tcp.port \"\"; stop adbd; sleep 1; start adbd; " + buildLmGuardCleanupScript(), 30);
                activePort = 0;
                if (lastResult != null && lastResult.mode == MODE_ROOT_OK) lastResult.mode = MODE_DISCONNECTED;
                Log.i(TAG_SEC, "ADB guard closed port: " + reason);
            } catch (Exception ignored) {
            } finally {
                synchronized (adbGuardLock) { adbGuardActionRunning = false; }
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        if (!destroyed) applyLiveUi();
                    }
                });
            }
        }
        private void checkAdbGuardTick(LiveSnapshot s) {
            if (!adbGuardActive || destroyed) return;
            long now = System.currentTimeMillis();
            if (s != null && s.valid && s.pcConnected) {
                adbGuardLastActiveAtMs = now;
                return;
            }
            if (s != null && s.valid && !s.listening) {
                adbGuardActive = false;
                runSu(buildLmGuardCleanupScript(), 10);
                return;
            }
            if (now - lastGuardRefreshAtMs > 60000L && s != null && s.valid) {
lastGuardRefreshAtMs = now;
try { refreshGuardWhitelistIfRootReady(); } catch (Exception ignored) {}
}
        }
    private void startPairingAttempt(final String targetIp, final String code, final TextView statusView, final AlertDialog dialog, final Button pairBtn) {
        startPairingAttempt(targetIp, code, statusView, dialog, pairBtn, null);
    }
    private void startPairingAttempt(final String targetIp, final String code, final TextView statusView, final AlertDialog dialog, final Button pairBtn, final Runnable onPairSuccess) {
        final String cleanTargetIp = (targetIp == null ? "" : targetIp).replace('\u3002', '.').replace('\uff0c', '.').replace(" ", "").trim();
        if (!code.matches("\\d{6}")) {
            statusView.setText("配对码应为电脑端显示的 6 位数字。");
            statusView.setTextColor(COLOR_RED_TEXT);
            pairBtn.setEnabled(true);
            return;
        }
        Thread thread = new Thread(new Runnable() {
            @Override
            public void run() {
                DatagramSocket socket = null;
                try {
                    socket = new DatagramSocket(new InetSocketAddress("0.0.0.0", 0));
                    socket.setSoTimeout(400);
                    socket.setBroadcast(true);
                    String appId = pcStore.getOrCreateAppId();
                    String appNonce = SecureEnvelope.newNonce();
                    final String req = "SCRCPYPAD_PAIR_REQ v1 appId=" + appId + " nonce=" + appNonce + " code=" + code;
                    final List<InetSocketAddress> destinations = new ArrayList<InetSocketAddress>();
                    if (cleanTargetIp.length() > 0) {
                        try {
                            destinations.add(new InetSocketAddress(InetAddress.getByName(cleanTargetIp), UDP_PAIR_PORT));
                        } catch (Exception ignored) {
                        }
                    }
                    destinations.add(new InetSocketAddress(InetAddress.getByName("255.255.255.255"), UDP_PAIR_PORT));
                    long deadline = System.currentTimeMillis() + 7000L;
                    long lastSend = 0L;
                    String lastError = null;
                    while (System.currentTimeMillis() < deadline && !destroyed) {
                        long now = System.currentTimeMillis();
                        if (now - lastSend >= 700L) {
                            byte[] payload = req.getBytes(StandardCharsets.UTF_8);
                            for (InetSocketAddress dest : destinations) {
                                try {
                                    socket.send(new DatagramPacket(payload, payload.length, dest));
                                } catch (Exception ignored) {
                                }
                            }
                            lastSend = now;
                        }
                        try {
                            byte[] buf = new byte[2048];
                            DatagramPacket resp = new DatagramPacket(buf, buf.length);
                            socket.receive(resp);
                            String reply = new String(resp.getData(), resp.getOffset(), resp.getLength(), StandardCharsets.UTF_8).trim();
                            if (reply.startsWith("SCRCPYPAD_PAIR_ERR")) {
                                String reason = tokenValue(reply, "reason");
                                if ("bad_code".equals(reason)) lastError = "配对码错误，请核对电脑端显示的最新 6 位数字";
                                else if ("expired".equals(reason)) lastError = "配对码已失效，请在电脑「添加设备」窗口②点「重新生成」获取新码";
                                else lastError = "配对请求被拒绝：" + reason;
                                // Definitive rejection: stop retrying immediately so user can act fast.
                                postPairStatus(statusView, lastError, COLOR_RED_TEXT);
                                break;
                            }
                            if (reply.startsWith("SCRCPYPAD_PAIR_OK")) {
                                String saltHex = tokenValue(reply, "salt");
                                String kid = tokenValue(reply, "kid");
                                String replyNonce = tokenValue(reply, "nonce");
                                String tsStr = tokenValue(reply, "ts");
                                String proof = tokenValue(reply, "proof");
                                byte[] saltBytes = SecureEnvelope.fromHex(saltHex);
                                if (saltBytes.length != 16 || !SecureEnvelope.isHex(kid, 16)) continue;
                                long tsLong = parseLongValue(tsStr);
                                byte[] key = SecureEnvelope.deriveKey(code, saltBytes);
                                String expect = SecureEnvelope.computePairProof(key, saltHex, kid, appNonce, replyNonce, tsLong);
                                if (!SecureEnvelope.fixedTimeEquals(proof, expect)) {
                                    lastError = "配对证明校验失败，请重试";
                                    postPairStatus(statusView, lastError, COLOR_RED_TEXT);
                                    continue;
                                }
                                PairedPcStore.Entry entry = new PairedPcStore.Entry();
                                entry.appId = appId;
                                entry.kid = kid;
                                entry.keyHex = SecureEnvelope.toHex(key);
                                entry.host = resp.getAddress() != null ? resp.getAddress().getHostAddress() : targetIp;
                                pcStore.upsert(entry);
                                lastRevokedAtMs = 0L;
                                pcTimeOffsetMs = tsLong - System.currentTimeMillis();
                                nonceCache.clear();
                                postPairStatus(statusView, "配对成功！正在连接电脑端…", COLOR_GREEN_TEXT);
                                uiHandler.postDelayed(new Runnable() {
                                    @Override
                                    public void run() {
                                        try { if (dialog != null) dialog.dismiss(); } catch (Exception ignored) {}
                                        if (onPairSuccess != null) {
                                            try { onPairSuccess.run(); } catch (Exception ignored) {}
                                        }
                                        applyLiveUi();
                                        Toast.makeText(MainActivity.this, L10n.t("安全配对完成，已启用局域网加密控制"),  Toast.LENGTH_SHORT).show();
                                    }
                                }, 550);
                                socket.close();
                                return;
                            }
                        } catch (java.net.SocketTimeoutException timeout) {
                            // Expected between retries.
                        }
                    }
                    if (lastError == null) {
                        lastError = "未收到电脑端响应：请确认电脑「添加设备」窗口已显示配对码、防火墙放行 UDP " + UDP_PAIR_PORT + "，或展开电脑 IP 手动填写";
                    }
                    postPairStatus(statusView, lastError, COLOR_RED_TEXT);
                } catch (Exception ex) {
                    postPairStatus(statusView, "配对异常：" + ex.getClass().getSimpleName(), COLOR_RED_TEXT);
                } finally {
                    if (socket != null) {
                        try { socket.close(); } catch (Exception ignored) {}
                    }
                    uiHandler.post(new Runnable() {
                        @Override
                        public void run() {
                            if (pairBtn != null) pairBtn.setEnabled(true);
                        }
                    });
                }
            }
        }, "scrcpypad-pair");
        thread.setDaemon(true);
        thread.start();
    }
    private void postPairStatus(final TextView view, final String message, final int color) {
        uiHandler.post(new Runnable() {
            @Override
            public void run() {
                if (!destroyed && view != null) {
                    view.setText(message);
                    view.setTextColor(color);
                }
            }
        });
    }
    private void confirmSleepPc() {
        showModernConfirm("让电脑进入睡眠？", "电脑会立即进入睡眠（与桌面睡眠按钮相同），正在运行的任务会暂停。",
                "睡眠", false, new Runnable() {
                    @Override
                    public void run() {
                        requestPcAction("sleep");
                    }
                });
    }
    private void confirmShutdownPc() {
        showModernConfirm("关闭电脑？", "电脑会立即关机，未保存的工作可能丢失。",
                "关机", true, new Runnable() {
                    @Override
                    public void run() {
                        requestPcAction("shutdown");
                    }
                });
    }
    private AlertDialog showModernConfirm(String title, String message, String positiveText, boolean danger, final Runnable onPositive) {
        final AlertDialog dialog = new AlertDialog.Builder(this).create();
        FrameLayout outer = new FrameLayout(this);
        outer.setPadding(dp(14), dp(14), dp(14), dp(14));
        LinearLayout card = new LinearLayout(this);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(22), dp(21), dp(22), dp(18));
        card.setBackground(rounded(COLOR_CARD, 26, 1, COLOR_BORDER));
        outer.addView(card, new FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.WRAP_CONTENT));
        card.addView(makeText(title, 19, COLOR_TEXT, true));
        TextView msgView = makeText(message, 14, COLOR_MUTED, false);
        msgView.setLineSpacing(dp(4), 1.08f);
        card.addView(msgView, matchWrap(10));
        LinearLayout buttons = new LinearLayout(this);
        buttons.setOrientation(LinearLayout.HORIZONTAL);
        buttons.setGravity(Gravity.END | Gravity.CENTER_VERTICAL);
        Button cancelBtn = makeButton("取消", false);
        cancelBtn.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                dialog.dismiss();
            }
        });
        cancelBtn.setSingleLine(true);
        buttons.addView(cancelBtn, new LinearLayout.LayoutParams(dp(76), dp(44)));
        Button okBtn = makeButton(positiveText, true);
        if (danger) {
            styleButton(okBtn, Color.parseColor("#E5484D"), Color.parseColor("#C7363B"), 14, 0, Color.parseColor("#E5484D"), Color.WHITE, 14.5f);
        }
        okBtn.setSingleLine(true);
        okBtn.setPadding(dp(14), 0, dp(14), 0);
        okBtn.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                dialog.dismiss();
                if (onPositive != null) onPositive.run();
            }
        });
        LinearLayout.LayoutParams okLp = new LinearLayout.LayoutParams(dp(150), dp(44));
        okLp.leftMargin = dp(10);
        buttons.addView(okBtn, okLp);
        card.addView(buttons, matchWrap(20));
        dialog.setView(outer);
        dialog.setCanceledOnTouchOutside(true);
        dialog.show();
                L10n.track(dialog);
        Window window = dialog.getWindow();
        if (window != null) {
            window.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
            int maxWidth = Math.min(getResources().getDisplayMetrics().widthPixels - dp(28), dp(420));
            window.setLayout(maxWidth, WindowManager.LayoutParams.WRAP_CONTENT);
            window.setGravity(Gravity.CENTER);
        }
        transientDialog = dialog;
        pairCodeDialogRef = dialog;
        return dialog;
    }
    private void dismissModeDialogOnly() {
        try {
            if (modeDialog != null && modeDialog.isShowing()) modeDialog.dismiss();
        } catch (Exception ignored) {
        }
        modeDialog = null;
    }
    private void showModeDialog() {
        if (destroyed) return;
        dismissModeDialogOnly();
        final AlertDialog dialog = new AlertDialog.Builder(this).create();
        FrameLayout outer = new FrameLayout(this);
        outer.setPadding(dp(14), dp(14), dp(14), dp(14));
        LinearLayout card = new LinearLayout(this);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(22), dp(21), dp(22), dp(18));
        card.setBackground(rounded(COLOR_CARD, 26, 1, COLOR_BORDER));
        outer.addView(card, new FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.WRAP_CONTENT));
        card.addView(makeText("选择连接方式", 20, COLOR_TEXT, true));
        card.addView(makeText("按手边设备选择，选择后会记住并随时可切换。", 12, COLOR_MUTED, false), matchWrap(6));
        card.addView(makeModeOptionCard("USB 数据线连接", "最简单",
                "开启「USB 调试」插上电脑即可投屏，不用 Wi-Fi 和配对码（App 遥控可选配）。", true,
                new Runnable() {
                    @Override
                    public void run() {
                        dialog.dismiss();
                        if (modeDialog == dialog) modeDialog = null;
                        chooseUsbMode();
                    }
                }), matchWrap(12));
        card.addView(makeModeOptionCard("Wi-Fi 无线 · Root 自动", "Root 推荐",
                "自动申请 Root（SukiSU）开启网络 ADB，最后输一次电脑配对码。", false,
                new Runnable() {
                    @Override
                    public void run() {
                        dialog.dismiss();
                        if (modeDialog == dialog) modeDialog = null;
                        chooseRootMode();
                    }
                }), matchWrap(10));
        card.addView(makeModeOptionCard("Wi-Fi 无线 · ADB 手动", "免 Root",
                "开系统无线调试，电脑「添加设备」自动扫描连接，最后输一次配对码。", false,
                new Runnable() {
                    @Override
                    public void run() {
                        dialog.dismiss();
                        if (modeDialog == dialog) modeDialog = null;
                        chooseAdbMode();
                    }
                }), matchWrap(10));
        Button cancelBtn = makeButton("取消", false);
        cancelBtn.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                dialog.dismiss();
            }
        });
        LinearLayout.LayoutParams cancelLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(44));
        cancelLp.topMargin = dp(12);
        card.addView(cancelBtn, cancelLp);
        dialog.setView(outer);
        dialog.setCanceledOnTouchOutside(true);
        dialog.show();
                L10n.track(dialog);
        Window window = dialog.getWindow();
        if (window != null) {
            window.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
            int maxWidth = Math.min(getResources().getDisplayMetrics().widthPixels - dp(28), dp(440));
            window.setLayout(maxWidth, WindowManager.LayoutParams.WRAP_CONTENT);
            window.setGravity(Gravity.CENTER);
        }
        modeDialog = dialog;
    }
    private View makeModeOptionCard(String title, String tagText, String desc, boolean recommended, final Runnable action) {
        LinearLayout box = new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);
        box.setPadding(dp(16), dp(14), dp(16), dp(14));
        box.setBackground(stateBackground(recommended ? COLOR_BLUE_SOFT : COLOR_CARD_SOFT,
                darkMode ? Color.parseColor("#233B66") : Color.parseColor("#DCE9FF"), 18, 1,
                recommended ? (darkMode ? COLOR_ACCENT : Color.parseColor("#B8D0FF")) : COLOR_BORDER));
        box.setClickable(true);
        box.setFocusable(true);
        box.setContentDescription("mode-option-" + title);
        LinearLayout top = new LinearLayout(this);
        top.setOrientation(LinearLayout.HORIZONTAL);
        top.setGravity(Gravity.CENTER_VERTICAL);
        top.addView(makeText(title, 16, recommended ? COLOR_ACCENT : COLOR_TEXT, true),
                new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
        TextView tag = makeText(tagText, 11, recommended ? Color.WHITE : COLOR_ACCENT, true);
        tag.setPadding(dp(8), dp(3), dp(8), dp(3));
        tag.setBackground(rounded(recommended ? COLOR_ACCENT : COLOR_BLUE_SOFT, 10, 0, 0));
        top.addView(tag);
        box.addView(top);
        box.addView(makeText(desc, 13, COLOR_MUTED, false), matchWrap(6));
        box.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                if (action != null) action.run();
            }
        });
        return box;
    }
        private void applyAudioModeUi() {
            if (audioModeButtons == null || audioStatusText == null) return;
            String[] modes = new String[]{"computer", "tablet", "both"};
            String[] labels = new String[]{"仅电脑", "仅设备", "两边同时"};
            String shown = audioModePending.length() > 0 ? audioModePending : audioModeUi;
            String pendingAction;
            synchronized (pcRequestLock) { pendingAction = pendingPcRequestAction; }
            boolean linked = isPcLinkedFresh();
            boolean canRequest = linked && pendingAction.length() == 0 && !busy.get();
            for (int i = 0; i < audioModeButtons.length && i < modes.length; i++) {
                Button b = audioModeButtons[i];
                boolean selected = modes[i].equals(shown);
                if (selected) {
                    b.setBackground(rounded(COLOR_ACCENT, 12, 0, COLOR_ACCENT));
                    b.setTextColor(Color.WHITE);
                } else {
                    b.setBackground(stateBackground(COLOR_CARD, COLOR_BLUE_SOFT, 12, 1, COLOR_BORDER));
                    b.setTextColor(COLOR_TEXT);
                }
                b.setEnabled(canRequest || selected);
            }
            if (pendingAction.startsWith("audio_")) {
                audioStatusText.setText(L10n.t("正在切换投屏音频，将自动重开投屏窗口…"));
            } else if (audioModeUi.length() > 0) {
                String label = "";
                for (int i = 0; i < modes.length; i++) if (modes[i].equals(audioModeUi)) label = labels[i];
                audioStatusText.setText(L10n.t("当前音频：" + label + "（切换后自动重开投屏窗口）"));
            } else {
                audioStatusText.setText(L10n.t("选择电脑端投屏声音输出（切换后自动重开投屏窗口）"));
            }
        }
        private void requestPcAction(String action) {
        if (!isPcLinkedFresh()) {
            Toast.makeText(this, L10n.t((pcStore != null && pcStore.hasAny())
                    ? "已配对电脑暂未响应，请确认电脑端 LinkMirror 正在运行"
                    : "请先与电脑完成配对：点上方「配对码」出示本机配对码给电脑输入"),  Toast.LENGTH_SHORT).show();
            applyLiveUi();
            return;
        }
        synchronized (pcRequestLock) {
            if (pendingPcRequestAction.length() > 0) return;
            pcRequestSeq++;
            pendingPcRequestSeq = pcRequestSeq;
            pendingPcRequestAction = action;
            pendingPcRequestAt = System.currentTimeMillis();
            pendingPcRequestIp = pcLinkedIp == null ? "" : pcLinkedIp;
            pcActionError = "";
            pcActionErrorAt = 0L;
            pcActionErrorAction = "";
            lastPowerAction = "";
            lastPowerAcceptedAt = 0L;
        }
        applyLiveUi();
    }
    private void handlePcAck(String text) {
        long seq = parseLongValue(tokenValue(text, "seq"));
        String action = tokenValue(text, "action");
        if (action == null) action = "";
        String okValue = tokenValue(text, "ok");
        boolean ok = "1".equals(okValue);
        boolean matched = false;
        synchronized (pcRequestLock) {
            if (pendingPcRequestAction.length() > 0 && pendingPcRequestSeq == seq && pendingPcRequestAction.equals(action)) {
                matched = true;
                pendingPcRequestAction = "";
                pendingPcRequestSeq = 0L;
                pendingPcRequestAt = 0L;
                pendingPcRequestIp = "";
            }
        }
                String mirrorValue = tokenValue(text, "mirror");
                String fullscreenValue = tokenValue(text, "fullscreen");
                String viaUsbValue = tokenValue(text, "viaUsb");
                String audioValue = tokenValue(text, "audio");
                if (mirrorValue != null) pcMirrorOpen = "1".equals(mirrorValue);
                if (fullscreenValue != null) pcFullscreen = "1".equals(fullscreenValue);
                if (viaUsbValue != null) pcViaUsb = "1".equals(viaUsbValue);
                if (audioValue != null && ("computer".equals(audioValue) || "tablet".equals(audioValue) || "both".equals(audioValue))) {
                    audioModeUi = audioValue;
                }
                if (!pcMirrorOpen) pcFullscreen = false;
                if (!matched) return;
                if (ok) {
                    pcActionError = "";
                    pcActionErrorAt = 0L;
                    pcActionErrorAction = "";
                    if (action.startsWith("audio_")) {
                        audioModeUi = action.substring("audio_".length());
                        audioModePending = "";
                    }
                    if ("sleep".equals(action) || "shutdown".equals(action)) {
                        lastPowerAction = action;
                        lastPowerAcceptedAt = System.currentTimeMillis();
                    }
                    return;
                }
                String reason = tokenValue(text, "reason");
                if (action.startsWith("audio_")) audioModePending = "";
                if ("no_mirror".equals(reason)) pcActionError = "电脑端还没有整机投屏窗口，请先点「整机投屏」";
                else if ("open_failed".equals(reason)) pcActionError = "电脑端未能打开整机投屏，请检查电脑端连接状态";
                else if ("fullscreen_failed".equals(reason)) pcActionError = "电脑端未切换全屏，请稍后重试";
                else if ("close_failed".equals(reason)) pcActionError = "电脑端未能关闭整机投屏，请稍后重试";
                else if ("no_usb".equals(reason)) pcActionError = "电脑端未检测到数据线连接，请插好 USB 线并允许调试";
                else if ("power_failed".equals(reason)) pcActionError = "电脑端不支持该电源操作，请确认电脑端 LinkMirror 已更新";
                else if ("audio_failed".equals(reason)) pcActionError = "电脑端未能切换音频，请稍后重试";
                else pcActionError = "电脑端未执行该操作，请稍后重试";
        pcActionErrorAt = System.currentTimeMillis();
        pcActionErrorAction = action;
    }
    private void applyPcMirrorUi() {
        if (mirrorButton == null || mirrorStatusText == null || fullscreenButton == null) return;
        long now = System.currentTimeMillis();
        String pendingAction;
        long pendingAt;
        synchronized (pcRequestLock) {
            pendingAction = pendingPcRequestAction;
            pendingAt = pendingPcRequestAt;
            if (pendingAction.length() > 0 && pendingAt > 0L && now - pendingAt > 10000L) {
                String timedOutAction = pendingAction;
                pcRequestSeq++;
                pendingPcRequestSeq = 0L;
                pendingPcRequestAction = "";
                pendingPcRequestAt = 0L;
                pendingPcRequestIp = "";
                pendingAction = "";
                                pcActionError = "电脑端未响应，请确认电脑端 LinkMirror 正在运行";
                                pcActionErrorAt = now;
                                pcActionErrorAction = timedOutAction;
                                if (timedOutAction.startsWith("audio_")) audioModePending = "";
                            }
                        }
                        boolean linked = isPcLinkedFresh();
        boolean canRequest = linked && pendingAction.length() == 0 && !busy.get();
        mirrorButton.setText(pcMirrorOpen ? "关闭整机投屏" : "整机投屏");
        Object styledTag = mirrorButton.getTag();
        boolean styledOpen = styledTag instanceof Boolean && ((Boolean) styledTag).booleanValue();
        if (styledTag == null || styledOpen != pcMirrorOpen) {
            if (pcMirrorOpen) {
                styleButton(mirrorButton, COLOR_BLUE_SOFT, darkMode ? Color.parseColor("#264575") : Color.parseColor("#D9E7FF"),
                        14, 1, darkMode ? COLOR_ACCENT : Color.parseColor("#B8D0FF"), COLOR_ACCENT, 14.5f);
            } else {
                styleButton(mirrorButton, COLOR_ACCENT, COLOR_ACCENT_DARK, 14, 0, COLOR_ACCENT, Color.WHITE, 14.5f);
            }
            mirrorButton.setTag(Boolean.valueOf(pcMirrorOpen));
        }
        mirrorButton.setEnabled(canRequest);
        mirrorButton.setAlpha(canRequest ? 1f : 0.55f);
        boolean canFullscreen = canRequest && pcMirrorOpen;
        fullscreenButton.setEnabled(canFullscreen);
        fullscreenButton.setAlpha(canFullscreen ? 1f : 0.55f);
        fullscreenButton.setText(pcFullscreen ? "退出全屏" : "全屏");
        String status;
        int color = COLOR_MUTED;
        boolean mirrorPending = "open".equals(pendingAction) || "fullscreen_toggle".equals(pendingAction) || "close".equals(pendingAction);
        boolean errorFresh = pcActionError.length() > 0 && pcActionErrorAt > 0L && now - pcActionErrorAt <= 8000L;
        if (mirrorPending) {
            if ("open".equals(pendingAction)) status = "已发送整机投屏请求，等待电脑端响应…";
            else if ("close".equals(pendingAction)) status = "已发送关闭整机投屏请求，等待电脑端响应…";
            else status = "已发送全屏切换请求，等待电脑端响应…";
            color = COLOR_ACCENT;
        } else if (errorFresh && !isPowerAction(pcActionErrorAction)) {
            status = pcActionError;
            color = COLOR_AMBER_TEXT;
        } else if (!isAdbMode() && (activePort < MIN_PORT || activePort > MAX_PORT)) {
            status = "请先开启投屏连接";
        } else if (!linked) {
            status = (pcStore != null && pcStore.hasAny())
                    ? "已配对电脑未响应；请确认电脑端 LinkMirror 已启动"
                    : "未配对加密连接；请到「连接」页点上方「配对码」配对";
        } else if (!pcMirrorOpen) {
            status = "电脑端已连接，点下方按钮打开窗口";
            color = COLOR_GREEN_TEXT;
        } else if (pcFullscreen) {
            status = pcViaUsb ? "电脑端整机投屏已打开 · USB 有线 · 全屏中" : "电脑端整机投屏已打开 · 当前全屏中";
            color = COLOR_GREEN_TEXT;
        } else {
            status = pcViaUsb ? "电脑端整机投屏已打开（USB 有线）" : "电脑端整机投屏已打开；可切换全屏或关闭窗口";
            color = COLOR_GREEN_TEXT;
        }
        mirrorStatusText.setText(status);
        mirrorStatusText.setTextColor(color);
        applyPcPowerUi(now, pendingAction, linked, canRequest);
    }
    private static boolean isPowerAction(String action) {
        return "sleep".equals(action) || "shutdown".equals(action);
    }
    private void applyPcPowerUi(long now, String pendingAction, boolean linked, boolean canRequest) {
        if (sleepPcButton == null || shutdownPcButton == null || powerStatusText == null) return;
        sleepPcButton.setEnabled(canRequest);
        sleepPcButton.setAlpha(canRequest ? 1f : 0.55f);
        shutdownPcButton.setEnabled(canRequest);
        shutdownPcButton.setAlpha(canRequest ? 1f : 0.55f);
        String status;
        int color = COLOR_MUTED;
        boolean pendingPower = isPowerAction(pendingAction);
        boolean errorFresh = pcActionError.length() > 0 && pcActionErrorAt > 0L && now - pcActionErrorAt <= 8000L;
        if (pendingPower) {
            status = "sleep".equals(pendingAction) ? "已发送电脑睡眠请求，等待电脑端响应…" : "已发送电脑关机请求，等待电脑端响应…";
            color = COLOR_ACCENT;
        } else if (errorFresh && isPowerAction(pcActionErrorAction)) {
            status = pcActionError;
            color = COLOR_AMBER_TEXT;
        } else if (lastPowerAction.length() > 0 && lastPowerAcceptedAt > 0L && now - lastPowerAcceptedAt <= 30000L) {
            boolean sleep = "sleep".equals(lastPowerAction);
            if (linked) {
                status = sleep ? "已发送睡眠指令；电脑即将进入睡眠…" : "已发送关机指令；电脑即将关机…";
            } else {
                status = sleep ? "电脑端已接收睡眠指令；连接已断开，电脑可能正在睡眠" : "电脑端已接收关机指令；连接已断开，电脑可能正在关机";
            }
            color = COLOR_GREEN_TEXT;
        } else if (linked) {
            status = "电脑端已连接；可让电脑立即睡眠或关机";
            color = COLOR_GREEN_TEXT;
        } else {
            status = "等待电脑端 LinkMirror 连接";
        }
        powerStatusText.setText(status);
        powerStatusText.setTextColor(color);
    }
    private static String tokenValue(String text, String key) {
        if (text == null || key == null) return null;
        String prefix = key + "=";
        for (String part : text.split(" ")) {
            if (part.startsWith(prefix)) return part.substring(prefix.length());
        }
        return null;
    }
    private static long parseLongValue(String value) {
        try {
            return value == null ? 0L : Long.parseLong(value.trim());
        } catch (Exception ex) {
            return 0L;
        }
    }
    private void scheduleStatusPoll(long delayMs) {
        if (destroyed) return;
        uiHandler.removeCallbacks(statusPollRunnable);
        if (activityActive) uiHandler.postDelayed(statusPollRunnable, Math.max(50, delayMs));
    }
    private void pollStatusNow() {
        if (destroyed || !activityActive || chooserVisible) return;
        if (busy.get() || pollInFlight) {
            scheduleStatusPoll(400);
            return;
        }
        pollInFlight = true;
        executor.execute(new Runnable() {
            @Override
            public void run() {
                final LiveSnapshot snapshot = readLiveStatus();
                checkAdbGuardTick(snapshot);
                if (destroyed) return;
                uiHandler.post(new Runnable() {
                    @Override
                    public void run() {
                        pollInFlight = false;
                        lastLive = snapshot;
                        refreshPhonePairCodeUi();
                        checkNetworkEnvironmentChanged();
                        updateIpText();
                        applyLiveUi();
                        scheduleStatusPoll(1000);
                    }
                });
            }
        });
    }
    private int getGlobalInt(String key, int defaultValue) {
        try {
            return Settings.Global.getInt(getContentResolver(), key, defaultValue);
        } catch (Exception ex) {
            return defaultValue;
        }
    }
    private LiveSnapshot readLiveStatus() {
        LiveSnapshot snap = new LiveSnapshot();
        try {
            if (rootGranted) {
                RootExec result = runSu("echo KSU_ADBD=$(getprop init.svc.adbd); echo KSU_PORT=$(getprop service.adb.tcp.port); echo KSU_ADBEN=$(settings get global adb_enabled); echo KSU_WIFIEN=$(settings get global adb_wifi_enabled); echo KSU_USBSTATE=$(getprop sys.usb.state); echo KSU_UDC_BEGIN; for d in /sys/class/udc/*; do if [ -f \"$d/state\" ]; then cat \"$d/state\"; fi; done; echo KSU_UDC_END; echo KSU_USBDUMP_BEGIN; dumpsys usb 2>/dev/null | grep -E \"connected=|kernel_state=\" | head -n 4; echo KSU_USBDUMP_END; echo KSU_TCP; cat /proc/net/tcp /proc/net/tcp6 2>/dev/null", 10);
                if (result.ok) {
                    snap.valid = true;
                    snap.fromRoot = true;
                    String adbRaw = "";
                    String wifiRaw = "";
                    List<String> tcpLines = new ArrayList<String>();
                    List<String> udcStates = new ArrayList<String>();
                    StringBuilder usbDumpSb = new StringBuilder();
                    String usbSysState = "";
                    boolean inTcp = false;
                    boolean inUdc = false;
                    boolean inUsbDump = false;
                    for (String raw : result.output.split("\n")) {
                        String line = raw.trim();
                        if (line.startsWith("KSU_ADBD=")) snap.adbd = line.substring("KSU_ADBD=".length()).trim();
                        else if (line.startsWith("KSU_PORT=")) snap.port = line.substring("KSU_PORT=".length()).trim();
                        else if (line.startsWith("KSU_ADBEN=")) adbRaw = line.substring("KSU_ADBEN=".length()).trim();
                        else if (line.startsWith("KSU_WIFIEN=")) wifiRaw = line.substring("KSU_WIFIEN=".length()).trim();
                        else if (line.startsWith("KSU_USBSTATE=")) usbSysState = line.substring("KSU_USBSTATE=".length()).trim();
                        else if (line.startsWith("KSU_UDC_BEGIN")) inUdc = true;
                        else if (line.startsWith("KSU_UDC_END")) inUdc = false;
                        else if (inUdc) { if (line.length() > 0) udcStates.add(line); }
                        else if (line.startsWith("KSU_USBDUMP_BEGIN")) inUsbDump = true;
                        else if (line.startsWith("KSU_USBDUMP_END")) inUsbDump = false;
                        else if (inUsbDump) usbDumpSb.append(line).append(' ');
                        else if (line.startsWith("KSU_TCP")) inTcp = true;
                        else if (inTcp) tcpLines.add(line);
                    }
                    applyRootUsbState(usbSysState, udcStates, usbDumpSb.toString());
                    snap.adbEnabled = "1".equals(adbRaw);
                    snap.wireless = "1".equals(wifiRaw);
                    int p = parsePort(snap.port);
                    snap.listening = p > 0 && isLocalPortOpen(p);
                    snap.pcUnknown = false;
                    if (snap.listening) {
                        String peer = findPcPeer(tcpLines, p, getWifiIp(), getActivePrefixLength());
                        snap.pcConnected = peer != null;
                        snap.pcAddr = peer == null ? "" : peer;
                    }
                }
                return snap;
            }
            applyNonRootUsbState(runPlain(new String[]{"getprop", "sys.usb.state"}, 1500).trim());
            snap.adbd = runPlain(new String[]{"getprop", "init.svc.adbd"}, 2500).trim();
            snap.port = runPlain(new String[]{"getprop", "service.adb.tcp.port"}, 2500).trim();
            snap.adbEnabled = getGlobalInt("adb_enabled", 0) == 1;
            snap.wireless = getGlobalInt("adb_wifi_enabled", 0) == 1;
            int p = parsePort(snap.port);
            snap.listening = p > 0 && isLocalPortOpen(p);
            snap.pcUnknown = true;
            snap.valid = true;
            return snap;
        } catch (Exception ex) {
            return snap;
        }
    }
    private String findPcPeer(List<String> tcpLines, int targetPort, String currentLocalIp, int prefixLen) {
        return UsbNetworkTruth.findVerifiedPcPeer(tcpLines, targetPort, currentLocalIp, prefixLen);
    }
    private int getActivePrefixLength() {
        try {
            ConnectivityManager cm = (ConnectivityManager) getSystemService(CONNECTIVITY_SERVICE);
            if (cm != null) {
                Network active = cm.getActiveNetwork();
                LinkProperties props = active != null ? cm.getLinkProperties(active) : null;
                if (props != null) {
                    String curIp = getWifiIp();
                    for (LinkAddress la : props.getLinkAddresses()) {
                        if (la.getAddress() instanceof Inet4Address && curIp.equals(la.getAddress().getHostAddress())) {
                            int pl = la.getPrefixLength();
                            return (pl > 0 && pl <= 32) ? pl : 24;
                        }
                    }
                    for (LinkAddress la : props.getLinkAddresses()) {
                        if (la.getAddress() instanceof Inet4Address && !la.getAddress().isLoopbackAddress()) {
                            int pl = la.getPrefixLength();
                            return (pl > 0 && pl <= 32) ? pl : 24;
                        }
                    }
                }
            }
        } catch (Exception ignored) {
        }
        return 24;
    }
    private void checkNetworkEnvironmentChanged() {
        String curIp = getWifiIp();
        if (lastObservedLocalIp == null) lastObservedLocalIp = "";
        if (lastObservedLocalIp.length() > 0 && curIp.length() > 0 && !lastObservedLocalIp.equals(curIp)) {
            // Local IP changed (Wi-Fi off / switched to another network): clear stale link & mirror caches.
            pcLinkedAt = 0L;
            pcMirrorOpen = false;
            pcFullscreen = false;
            pcViaUsb = false;
            pcLinkedIp = "";
            synchronized (pcRequestLock) {
                pendingPcRequestAction = "";
                pendingPcRequestSeq = 0L;
                pendingPcRequestAt = 0L;
                pendingPcRequestIp = "";
            }
            networkSwitchedRecentlyAt = System.currentTimeMillis();
        }
        lastObservedLocalIp = curIp;
    }
    private String decodeProcIp(String hex) {
        if (hex == null) return null;
        try {
            if (hex.length() == 8) {
                long value = Long.parseLong(hex, 16);
                return ((value & 0xFF)) + "." + ((value >> 8) & 0xFF) + "." + ((value >> 16) & 0xFF) + "." + ((value >> 24) & 0xFF);
            }
            if (hex.length() == 32) {
                return decodeProcIp(hex.substring(24));
            }
        } catch (Exception ignored) {
        }
        return null;
    }
    private void setRow(TextView view, String text, int color) {
        if (view == null) return;
        view.setText(text);
        view.setTextColor(color);
        applyAudioModeUi();
    }
    private void applyLiveUi() {
        if (liveRootValue == null) return;
        applyPcMirrorUi();
        if (liveUsbValue != null) {
            if (usbAdbActive) setRow(liveUsbValue, "已连接 · USB ADB", COLOR_GREEN_TEXT);
            else if (usbCableConnected) setRow(liveUsbValue, "数据线已插入", COLOR_ACCENT);
            else if (usbCableUnknown) setRow(liveUsbValue, "USB 调试已开 · 未插线", COLOR_MUTED);
            else setRow(liveUsbValue, "未连接数据线", COLOR_MUTED);
        }
        if (liveSecValue != null) {
            if (pcStore != null && pcStore.hasAny()) {
                setRow(liveSecValue, isPcLinkedFresh() ? "加密已连接" : "已配对 · 待连接", isPcLinkedFresh() ? COLOR_GREEN_TEXT : COLOR_MUTED);
        } else {
            boolean recentlyRevoked = lastRevokedAtMs > 0L && (System.currentTimeMillis() - lastRevokedAtMs) < 30000L;
            setRow(liveSecValue, recentlyRevoked ? "已被电脑移除 · 点我重配" : "未配对 · 点我配对", COLOR_AMBER_TEXT);
        }
        }
        boolean manualNonRoot = isAdbMode() || isUsbMode();
        if (liveModeRow != null) liveModeRow.setVisibility(manualNonRoot ? View.VISIBLE : View.GONE);
        if (liveRootRow != null) liveRootRow.setVisibility(manualNonRoot ? View.GONE : View.VISIBLE);
        if (liveDebugRow != null) liveDebugRow.setVisibility(manualNonRoot ? View.GONE : View.VISIBLE);
        if (liveWirelessRow != null) liveWirelessRow.setVisibility(manualNonRoot ? View.GONE : View.VISIBLE);
        syncLivePairs();
        LiveSnapshot s = lastLive;
        refreshHeroLiveText(s);
        refreshUsbHeroLiveText();
        if (disconnectButton != null && lastResult != null && lastResult.mode == MODE_NO_ROOT) {
            boolean showDiscForUnpair = pcStore != null && pcStore.hasAny();
            disconnectButton.setVisibility(showDiscForUnpair ? View.VISIBLE : View.GONE);
            disconnectButton.setEnabled(true);
        }
        boolean known = s != null && s.valid;
        if (manualNonRoot) {
            if (isUsbMode()) {
                boolean wifiLinkNow = isPcLinkedFresh() || (s != null && s.valid && s.pcConnected);
                setRow(liveModeValue, (!usbCableConnected && wifiLinkNow) ? "Wi-Fi 连接中（USB 模式）" : "USB 有线 · 免 Root", COLOR_ACCENT);
            } else {
                setRow(liveModeValue, "ADB 手动 · 不申请 root", COLOR_ACCENT);
            }
            if (!known) {
                setRow(liveAdbdValue, "检测中…", COLOR_MUTED);
                setRow(livePortValue, "检测中…", COLOR_MUTED);
                setRow(livePcValue, "检测中…", COLOR_MUTED);
                if (!chooserVisible) setGuideVisible(true);
                return;
            }
            if ("running".equals(s.adbd)) setRow(liveAdbdValue, "运行中", COLOR_GREEN_TEXT);
            else if (s.adbd.length() == 0 || "stopped".equals(s.adbd)) setRow(liveAdbdValue, "未运行", COLOR_AMBER_TEXT);
            else setRow(liveAdbdValue, s.adbd, COLOR_AMBER_TEXT);
            if (isUsbMode() && s.port.length() == 0) {
                setRow(livePortValue, usbAdbActive ? "USB 串口在线" : "未开网络 ADB", usbAdbActive ? COLOR_GREEN_TEXT : COLOR_MUTED);
            } else if (s.port.length() == 0) {
                setRow(livePortValue, "由系统分配 · 看无线调试页", COLOR_MUTED);
            } else if (s.listening) {
                setRow(livePortValue, s.port + " · 正在监听", COLOR_GREEN_TEXT);
            } else {
                setRow(livePortValue, s.port + " · 未监听", COLOR_AMBER_TEXT);
            }
            if (isPcLinkedFresh()) {
                setRow(livePcValue, "已连接（加密）", COLOR_GREEN_TEXT);
            } else {
                setRow(livePcValue, "未连接电脑", COLOR_MUTED);
            }
            if (!chooserVisible) setGuideVisible(true);
            return;
        }
        if (rootGranted) {
            setRow(liveRootValue, "已授权 · SukiSU", COLOR_GREEN_TEXT);
        } else if (lastResult != null && lastResult.mode == MODE_NO_ROOT) {
            setRow(liveRootValue, "未授权", COLOR_AMBER_TEXT);
        } else if (lastResult != null && lastResult.mode == MODE_ROOT_FAILED) {
            setRow(liveRootValue, "未授权或授权失败", COLOR_AMBER_TEXT);
        } else {
            setRow(liveRootValue, "检测中…", COLOR_MUTED);
        }
        if (!known) {
            setRow(liveDebugValue, "检测中…", COLOR_MUTED);
            setRow(liveAdbdValue, "检测中…", COLOR_MUTED);
            setRow(livePortValue, "检测中…", COLOR_MUTED);
            setRow(livePcValue, "检测中…", COLOR_MUTED);
                        setRow(liveWirelessValue, "检测中…", COLOR_MUTED);
                        if (!chooserVisible) setGuideVisible(true);
                        applyLanguageOverlay();
                        return;
        }
        if (s.fromRoot) {
            setRow(liveDebugValue, s.adbEnabled ? "已开启" : "已关闭", s.adbEnabled ? COLOR_GREEN_TEXT : COLOR_AMBER_TEXT);
        } else {
            setRow(liveDebugValue, "需 root 读取", COLOR_MUTED);
        }
        if ("running".equals(s.adbd)) setRow(liveAdbdValue, "运行中", COLOR_GREEN_TEXT);
        else if (s.adbd.length() == 0 || "stopped".equals(s.adbd)) setRow(liveAdbdValue, "未运行", COLOR_AMBER_TEXT);
        else setRow(liveAdbdValue, s.adbd, COLOR_AMBER_TEXT);
        if (s.port.length() == 0) {
            setRow(livePortValue, "未开启", COLOR_AMBER_TEXT);
        } else {
            setRow(livePortValue, s.port + (s.listening ? " · 正在监听" : " · 未监听"), s.listening ? COLOR_GREEN_TEXT : COLOR_AMBER_TEXT);
        }
        if (isPcLinkedFresh()) {
            setRow(livePcValue, "已连接（加密）", COLOR_GREEN_TEXT);
        } else if (s.pcConnected) {
            setRow(livePcValue, "ADB 已连接", COLOR_ACCENT);
        } else if (s.listening) {
            setRow(livePcValue, "未连接电脑", COLOR_MUTED);
        } else {
            setRow(livePcValue, "未连接", COLOR_MUTED);
        }
        String wifiText = s.fromRoot ? (s.wireless ? "已开启" : "未开启") : "需 root 读取";
        int wifiColor = s.fromRoot && s.wireless ? COLOR_GREEN_TEXT : COLOR_MUTED;
                setRow(liveWirelessValue, wifiText, wifiColor);
                if (!chooserVisible) setGuideVisible(true);
                applyLanguageOverlay();
            }

            private void applyLanguageOverlay() {
                L10n.applyAll(this);
            }
    private void refreshUsbHeroLiveText() {
        if (!isUsbMode() || statusText == null || chooserVisible || busy.get()) return;
        styleHeroBadge(HERO_PILL_BG, HERO_STROKE, HERO_TEXT);
        connectButton.setText("重新检测状态");
        LiveSnapshot s = lastLive;
        boolean wifiLinkActive = isPcLinkedFresh() || (s != null && s.valid && s.pcConnected);
        if (usbCableConnected && usbAdbActive) {
            if (usbPreferWired || pcViaUsb) {
                badgeText.setText(isPcLinkedFresh() ? "USB 有线 · 手机遥控已开启" : "USB 数据线（有线）");
                if (isPcLinkedFresh()) {
                    setStatusDotColor(Color.parseColor("#4ADE80"));
                    statusText.setText("USB 有线 · 已加密连接");
                    detailText.setText("USB 直连已就绪。");
                } else {
                    setStatusDotColor(Color.parseColor("#4ADE80"));
                    statusText.setText("USB 有线已连接");
                    detailText.setText("电脑可直接投屏（免配对）。");
                }
            } else {
                badgeText.setText("数据线已连接 · 当前走 Wi-Fi");
                setStatusDotColor(Color.parseColor("#4ADE80"));
                statusText.setText(isPcLinkedFresh() ? "Wi-Fi 已加密连接电脑" : "Wi-Fi 待安全配对");
                detailText.setText("当前走 Wi-Fi 连接。");
            }
        } else if (usbCableConnected) {
            badgeText.setText("USB 数据线（有线）");
            setStatusDotColor(Color.parseColor("#FBBF24"));
            statusText.setText("数据线已插入");
            detailText.setText("请点「允许 USB 调试」。");
        } else if (wifiLinkActive) {
            badgeText.setText("Wi-Fi 无线 · USB 已断开");
            setStatusDotColor(Color.parseColor("#4ADE80"));
            statusText.setText(isPcLinkedFresh() ? "Wi-Fi 已加密连接电脑" : "Wi-Fi 已通 · 待完成配对");
            detailText.setText(isPcLinkedFresh() ? "数据线未连，走 Wi-Fi。" : "数据线未连，Wi-Fi 需配对后投屏。");
        } else {
            badgeText.setText("USB 数据线（有线）");
            setStatusDotColor(Color.parseColor("#93C5FD"));
            statusText.setText("USB 数据线未连接");
            detailText.setText("开启 USB 调试并插线即可投屏。");
        }
    }
    private void refreshHeroLiveText(LiveSnapshot s) {
        if (statusText == null || detailText == null || chooserVisible || busy.get()) return;
        if (lastResult == null || lastResult.mode != MODE_ROOT_OK) return;
        int portShown = (s != null && s.valid && parsePort(s.port) > 0) ? parsePort(s.port) : lastResult.requestedPort;
        if (portShown <= 0) portShown = port;
        boolean listening = (s != null && s.valid) ? s.listening : true;
        StringBuilder detail = new StringBuilder();
        if (!listening) {
            statusText.setText("网络 ADB 未在监听");
            setStatusDotColor(Color.parseColor("#FBBF24"));
            detail.append("端口 ").append(portShown).append(" 未监听，可点「重新开启连接」。");
        } else if (isPcLinkedFresh()) {
            statusText.setText("电脑已加密连接");
            setStatusDotColor(Color.parseColor("#4ADE80"));
            detail.append(pcLinkedIp != null && pcLinkedIp.length() > 0 ? pcLinkedIp : "电脑");
            detail.append(" 已加密连接。");
        } else if (s != null && s.pcConnected) {
            String pcIp = s.pcAddr.length() > 0 ? s.pcAddr : "电脑";
            if (pcStore == null || !pcStore.hasAny()) {
                statusText.setText("待安全配对");
                setStatusDotColor(Color.parseColor("#F59E0B"));
                detail.append("电脑 ").append(pcIp).append(" 已连 ADB，需配对后投屏。");
            } else {
                statusText.setText("正在连接电脑");
                setStatusDotColor(Color.parseColor("#4ADE80"));
                detail.append("正在连接电脑 ").append(pcIp).append("…");
            }
        } else {
            statusText.setText("本机网络 ADB 监听中");
            setStatusDotColor(Color.parseColor("#60A5FA"));
            detail.append("端口 ").append(portShown).append(" 监听中，等待电脑连接（需配对）。");
            List<String> pairedHosts = new ArrayList<String>();
            if (pcStore != null) {
                for (PairedPcStore.Entry e : pcStore.list()) {
                    if (e.host != null && e.host.length() > 0) pairedHosts.add(e.host);
                }
            }
            if (pairedHosts.size() > 0 && !UsbNetworkTruth.isUsingOriginalPcLan(getWifiIp(), pairedHosts, getActivePrefixLength())) {
                detail.append("\n不在同一局域网，不用时可断开连接。");
            } else if (networkSwitchedRecentlyAt > 0L && System.currentTimeMillis() - networkSwitchedRecentlyAt < 30000L) {
                detail.append("\n检测到网络切换，旧的连接状态已重置。");
            }
        }
        detailText.setText(detail.toString());
    }
    private boolean isLocalPortOpen(int targetPort) {
        Socket socket = null;
        try {
            socket = new Socket();
            socket.connect(new InetSocketAddress("127.0.0.1", targetPort), 350);
            return true;
        } catch (Exception ex) {
            return false;
        } finally {
            if (socket != null) {
                try {
                    socket.close();
                } catch (Exception ignored) {
                }
            }
        }
    }
    private static String clip(String text, int max) {
        if (text == null) return "";
        String clean = text.replace('\r', ' ').replace('\n', ' ').trim();
        if (clean.length() <= max) return clean;
        return clean.substring(0, max) + "…";
    }
    private RootExec runSu(String command, int timeoutSeconds) {
        // File-based output capture: avoids pipe buffer-full deadlock during waitFor AND avoids
        // blocking on read() EOF forever when background daemons (like adbd) inherit stdout fds.
        java.io.File dir = getFilesDir();
        try {
            long cutoff = System.currentTimeMillis() - 10L * 60L * 1000L;
            java.io.File[] stale = dir.listFiles(new java.io.FilenameFilter() {
                @Override
                public boolean accept(java.io.File d, String name) {
                    return name != null && name.startsWith("sucmd_") && (name.endsWith(".sh") || name.endsWith(".out") || name.endsWith(".nul"));
                }
            });
            if (stale != null) for (java.io.File sf : stale) { if (sf.lastModified() < cutoff) sf.delete(); }
        } catch (Exception ignored) {}
        String tag = "sucmd_" + System.currentTimeMillis() + "_" + new java.util.Random().nextInt(100000);
        java.io.File outFile = new java.io.File(dir, tag + ".out");
        java.io.File scriptFile = new java.io.File(dir, tag + ".sh");
        Process process = null;
        try {
            byte[] shBytes = ("exec > '" + outFile.getAbsolutePath() + "' 2>&1\n" + command + "\n").getBytes(StandardCharsets.UTF_8);
            java.io.FileOutputStream fos = new java.io.FileOutputStream(scriptFile);
            try { fos.write(shBytes); } finally { fos.close(); }
            ProcessBuilder builder = new ProcessBuilder("su", "-c", "sh '" + scriptFile.getAbsolutePath() + "'");
            builder.redirectErrorStream(true);
            builder.redirectOutput(ProcessBuilder.Redirect.to(new java.io.File(dir, tag + ".nul")));
            process = builder.start();
            boolean finished = process.waitFor(Math.max(1, timeoutSeconds), TimeUnit.SECONDS);
            if (!finished) {
                try { process.destroy(); } catch (Exception ignored) {}
                try { scriptFile.delete(); } catch (Exception ignored) {}
                try { outFile.delete(); } catch (Exception ignored) {}
                try { new java.io.File(dir, tag + ".nul").delete(); } catch (Exception ignored) {}
                return new RootExec(false, 124, "su 命令超时");
            }
            int code = process.exitValue();
            String out = readTextFileSafely(outFile);
            try { scriptFile.delete(); } catch (Exception ignored) {}
            try { outFile.delete(); } catch (Exception ignored) {}
            try { new java.io.File(dir, tag + ".nul").delete(); } catch (Exception ignored) {}
            return new RootExec(code == 0, code, out);
        } catch (Exception ex) {
            if (process != null) {
                try { process.destroy(); } catch (Exception ignored) {}
            }
            try { scriptFile.delete(); } catch (Exception ignored) {}
            try { outFile.delete(); } catch (Exception ignored) {}
            return new RootExec(false, -1, ex.getClass().getSimpleName() + (ex.getMessage() == null ? "" : ": " + ex.getMessage()));
        }
    }
    private String readTextFileSafely(java.io.File f) {
        try {
            if (f == null || !f.exists()) return "";
            byte[] data = java.nio.file.Files.readAllBytes(f.toPath());
            return new String(data, StandardCharsets.UTF_8).trim();
        } catch (Exception ex) {
            return "";
        }
    }
private String runPlain(String[] command, int timeoutMs) {
        Process process = null;
        try {
            ProcessBuilder builder = new ProcessBuilder(command);
            // Merge stderr into stdout and drain on a dedicated reader thread so pipe buffer never blocks child.
            builder.redirectErrorStream(true);
            process = builder.start();
            final Process proc = process;
            final java.util.concurrent.atomic.AtomicReference<String> bufRef = new java.util.concurrent.atomic.AtomicReference<String>("");
            Thread readerThread = new Thread(new Runnable() {
                @Override
                public void run() {
                    StringBuilder sb = new StringBuilder();
                    try {
                        BufferedReader r = new BufferedReader(new InputStreamReader(proc.getInputStream(), StandardCharsets.UTF_8));
                        char[] cb = new char[2048];
                        int n;
                        while ((n = r.read(cb)) != -1) {
                            sb.append(cb, 0, n);
                            if (sb.length() > 65536) sb.setLength(65536);
                        }
                        r.close();
                    } catch (Exception ignored) {}
                    bufRef.set(sb.toString());
                }
            }, "runplain-reader");
            readerThread.setDaemon(true);
            readerThread.start();
            boolean finished = process.waitFor(timeoutMs, TimeUnit.MILLISECONDS);
            if (!finished) {
                try { process.destroy(); } catch (Exception ignored) {}
                return "";
            }
            readerThread.join(1500L);
            String s = bufRef.get();
            return s != null ? s.trim() : "";
        } catch (Exception ex) {
            return "";
        } finally {
            if (process != null) {
                try { process.destroy(); } catch (Exception ignored) {}
            }
        }
    }
    private static class RootExec {
        final boolean ok;
        final int code;
        final String output;
        RootExec(boolean ok, int code, String output) {
            this.ok = ok;
            this.code = code;
            this.output = output == null ? "" : output;
        }
    }
    private static class EnsureResult {
        int mode = MODE_UNKNOWN;
        boolean rootAvailable;
        boolean adbEnabled;
        boolean enabledByApp;
        int requestedPort = DEFAULT_PORT;
        long epoch = 0L;
        String failureTitle = "";
        String reason = "";
        String port = "";
        String adbdState = "";
        String commandOutput = "";
    }
    private static class LiveSnapshot {
        boolean valid;
        boolean adbEnabled;
        boolean listening;
        boolean wireless;
        boolean pcConnected;
        boolean pcUnknown;
        boolean fromRoot;
        String adbd = "";
        String port = "";
        String pcAddr = "";
    }
}
