package com.scrcpypad.connector;

import android.app.Activity;
import android.app.Dialog;
import android.content.SharedPreferences;
import android.view.View;
import android.view.ViewGroup;
import android.widget.EditText;
import android.widget.TextView;

import java.lang.ref.WeakReference;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.Iterator;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Runtime UI localizer for companion app: maps display strings only, keeps logic strings in Chinese. */
public final class L10n {
    private L10n() {}

    private static final String KEY_LANG = "ui_language";
    private static final int TAG_ORIG_TEXT = 0x5A6E0001;
    private static final int TAG_LAST_TEXT = 0x5A6E0002;
    private static final int TAG_ORIG_HINT = 0x5A6E0003;
    private static final int TAG_LAST_HINT  = 0x5A6E0004;

    private static boolean en = false;
    private static boolean inited = false;
    private static SharedPreferences prefs;
    private static final Map<String, String> MAP = new HashMap<>();
    private static final List<String[]> TMPLS = new ArrayList<>();
    private static final List<WeakReference<Dialog>> DIALOGS = new ArrayList<>();

    private static void addTmpl(String pattern, String replacement) {
        TMPLS.add(new String[]{ pattern, replacement });
    }

    static {
        MAP.put("投屏音频", "Audio Output");
        MAP.put("仅电脑", "PC only");
        MAP.put("仅设备", "Device only");
        MAP.put("两边同时", "Both");
        MAP.put("选择电脑端投屏声音输出（切换后自动重开投屏窗口）", "Choose where mirrored audio plays (reopens active windows)");
        MAP.put("正在切换投屏音频，将自动重开投屏窗口…", "Switching audio — reopening active windows…");
        MAP.put("当前音频：仅电脑（切换后自动重开投屏窗口）", "Audio: PC only (reopens active windows)");
        MAP.put("当前音频：仅设备（切换后自动重开投屏窗口）", "Audio: Device only (reopens active windows)");
        MAP.put("当前音频：两边同时（切换后自动重开投屏窗口）", "Audio: Both (reopens active windows)");
        MAP.put("电脑端未能切换音频，请稍后重试", "PC failed to switch audio — retry later");
        MAP.put("电脑端已移除本设备并解除配对，已关闭网络 ADB", "Removed and unpaired by PC — network ADB closed");
        MAP.put("电脑端已移除本设备并解除配对，正在关闭网络 ADB…", "Removed and unpaired by PC — closing network ADB…");
        MAP.put("未配对加密连接；请到「连接」页点上方「配对码」配对", "Not paired — tap Pair Code above on Connect tab to pair");
        MAP.put("请先与电脑完成配对：点上方「配对码」出示本机配对码给电脑输入", "Pair with PC first — tap Pair Code above to show your code");
        MAP.put("点上方「配对码」出示配对码给电脑。", "Tap Pair Code above to show pair code to PC.");
        MAP.put("已收起引导，需要配对时可点上方「配对码」", "Guide hidden — tap Pair Code above anytime to pair");
        MAP.put("USB 投屏免配对；手机遥控可点上方「配对码」选配。", "USB mirror needs no code; tap Pair Code above for remote control.");
        MAP.put("USB 投屏免配对；手机遥控可在「配对码」选配。", "USB mirror needs no code; remote control is optional.");
        MAP.put("• 手机选哪种连接方式，初次投屏就走哪种。\n• 点上方「配对码」出示配对码给电脑配对。\n• USB 插线直连免配对；断开连接会解除配对。\n• 整机窗口、全屏与电脑电源在「遥控」页操作。\n• 同一局域网使用更稳定，夜间模式在右上角。", "• Initial connection follows the mode chosen here.\n• Tap Pair Code above to show your code to the PC.\n• USB mirror needs no pairing; disconnect also unpairs.\n• Window, fullscreen & PC power controls are in Remote tab.\n• Same Wi-Fi is best; Night mode is at top right.");
        MAP.put("\n\n有 Root 权限时会一并关闭网络 ADB 端口并清空防火墙白名单；再次使用需重新配对或手动开启。", "\n\nWhen rooted, network ADB and firewall whitelist are also cleared. Re-pair or enable manually to use again.");
        MAP.put("\n不在同一局域网，不用时可断开连接。", "\nNot on the same LAN — disconnect when not in use.");
        MAP.put("\n可点击「重试自动连接」或切换为 ADB 手动模式。", "\nTap Retry or switch to Manual ADB mode.");
        MAP.put("\n命令输出：", "\nOutput: ");
        MAP.put("\n检测到网络切换，旧的连接状态已重置。", "\nNetwork changed — old link state reset.");
        MAP.put(" USB 调试已开。", " USB debug on.");
        MAP.put(" · 密钥 ", " · key ");
        MAP.put(" · 未监听", " · not listening");
        MAP.put(" · 正在监听", " · listening");
        MAP.put(" 已加密连接。", " connected (encrypted).");
        MAP.put(" 已开启监听。", " listening.");
        MAP.put(" 已连 ADB，需配对后投屏。", " connected via ADB — pair first to mirror.");
        MAP.put(" 未监听，可点「重新开启连接」。", " not listening — tap Restart.");
        MAP.put(" 条配对记录，将一并清除。", " pairing record(s) will be cleared.");
        MAP.put(" 步", "");
        MAP.put(" 步 / 共 ", " / ");
        MAP.put(" 监听中，等待电脑连接（需配对）。", " listening, waiting for PC (pairing needed).");
        MAP.put("/5 次）", "/5 attempts)");
        MAP.put("1. 下方大号数字是本机配对码，请在电脑上输入（不用在本机打字）\n2. 在电脑左下角点「添加设备」，在窗口②输入这 6 位\n3. 配对后防火墙只放行这台电脑连接，日常投屏不用重复输码", "1. Note the 6-digit code below (enter it on your PC)\n2. Click 'Add Device' on PC and type these 6 digits\n3. Firewall allows only this PC; daily use needs no code");
        MAP.put("1. 记下本机 6 位配对码", "1. Note this device's 6-digit code");
        MAP.put("2. 电脑「添加设备」里输入它", "2. Enter it on PC in 'Add Device'");
        MAP.put("3. 配对一次即可，此码用后即失效", "3. One-time code; expires after use");
        MAP.put("ADB 已连接", "ADB connected");
        MAP.put("ADB 手动 · 不申请 root", "Manual ADB · No root");
        MAP.put("ADB 手动 · 无 root 演示", "Manual ADB · No root");
        MAP.put("ADB 端口", "ADB port");
        MAP.put("ADB 端口设置", "ADB port settings");
        MAP.put("LIVE · 实时刷新", "LIVE · Auto refresh");
        MAP.put("LinkMirror · 连接安卓设备与电脑", "Android to PC");
        MAP.put("Root 授权或执行失败", "Root failed");
        MAP.put("Root 推荐", "Root recommended");
        MAP.put("Root 权限", "Root access");
        MAP.put("SukiSU · Root 已授权", "SukiSU · Root granted");
        MAP.put("USB 串口在线", "USB online");
        MAP.put("USB 投屏免配对；手机遥控可在「链路安全」选配。", "USB mirror needs no code; remote control is optional.");
        MAP.put("USB 数据线未连接", "USB cable unplugged");
        MAP.put("USB 数据线模式", "USB cable mode");
        MAP.put("USB 数据线连接", "USB connection");
        MAP.put("USB 数据线连接（有线最简单）", "USB wired (simplest)");
        MAP.put("USB 数据线（有线）", "USB cable");
        MAP.put("USB 有线", "USB");
        MAP.put("USB 有线 · 免 Root", "USB · Root-free");
        MAP.put("USB 有线 · 已加密连接", "USB · Encrypted");
        MAP.put("USB 有线 · 手机遥控已开启", "USB · Remote on");
        MAP.put("USB 有线 · 连接引导", "USB wired · Setup guide");
        MAP.put("USB 有线已连接", "USB connected");
        MAP.put("USB 直连已就绪。", "USB ready.");
        MAP.put("USB 调试已开 · 未插线", "USB debug on · No cable");
        MAP.put("USB 调试已开启 · 等待插入数据线连接电脑", "USB debug on · Connect cable to PC");
        MAP.put("Wi-Fi ADB 手动模式", "Wi-Fi manual ADB mode");
        MAP.put("Wi-Fi 已加密连接电脑", "Wi-Fi encrypted link");
        MAP.put("Wi-Fi 已通 · 待完成配对", "Wi-Fi up · Pair needed");
        MAP.put("Wi-Fi 待安全配对", "Wi-Fi · Pair needed");
        MAP.put("Wi-Fi 无线 · ADB 手动", "Wi-Fi · Manual ADB");
        MAP.put("Wi-Fi 无线 · ADB 手动（免 Root）", "Wi-Fi · Manual ADB (No Root)");
        MAP.put("Wi-Fi 无线 · Root 自动", "Wi-Fi · Root Auto");
        MAP.put("Wi-Fi 无线 · USB 已断开", "Wi-Fi · USB unplugged");
        MAP.put("Wi-Fi 无线 · 连接引导", "Wi-Fi wireless · Setup guide");
        MAP.put("Wi-Fi 无线连接", "Wi-Fi connection");
        MAP.put("Wi-Fi 连接中（USB 模式）", "Wi-Fi active (USB mode)");
        MAP.put("adbd 服务", "adbd service");
        MAP.put("adbd 状态：", "adbd status: ");
        MAP.put("root 已授权，但网络 ADB 未就绪。", "Root granted, but network ADB is not ready.");
        MAP.put("su 命令超时", "su command timed out");
        MAP.put("• 手机选哪种连接方式，初次投屏就走哪种。\n• 点「链路安全」出示配对码给电脑配对。\n• USB 插线直连免配对；断开连接会解除配对。\n• 整机窗口、全屏与电脑电源在「遥控」页操作。\n• 同一局域网使用更稳定，夜间模式在右上角。", "• Initial connection follows the mode chosen here.\n• Tap Pair code to show a pair code for the PC.\n• USB mirror needs no pairing; disconnect also unpairs.\n• Window, fullscreen & PC power controls are in Remote tab.\n• Same Wi-Fi is best; Night mode is at top right.");
        MAP.put("‹ 上一步", "‹ Back");
        MAP.put("✓ ADB 服务运行中（无线调试已开启）", "✓ ADB running (Wireless debugging on)");
        MAP.put("✓ USB 状态：数据线已连接 · USB ADB 已就绪（电脑可直接投屏）", "✓ USB connected & ADB ready (PC can mirror now)");
        MAP.put("✓ 已与电脑安全配对成功！", "✓ Securely paired with PC!");
        MAP.put("上一步", "Back");
        MAP.put("下一步", "Next");
        MAP.put("使用提示", "Tips");
        MAP.put("免 Root", "No root");
        MAP.put("全屏", "Fullscreen");
        MAP.put("关机", "Shut down");
        MAP.put("关闭整机投屏", "Close mirror");
        MAP.put("关闭电脑？", "Shut down PC?");
        MAP.put("分", "m ");
        MAP.put("切换连接方式", "Switch Mode");
        MAP.put("切换连接方式（当前：USB 数据线）", "Mode: USB cable");
        MAP.put("切换连接方式（当前：Wi-Fi · ADB 手动）", "Mode: Wi-Fi (Manual ADB)");
        MAP.put("切换连接方式（当前：Wi-Fi · Root 自动）", "Mode: Wi-Fi (Root auto)");
        MAP.put("加密已连接", "Encrypted");
        MAP.put("取消", "Cancel");
        MAP.put("在电脑「添加设备」②输入下方 6 位配对码。", "Enter the code below in PC's Add Device ②.");
        MAP.put("在电脑「添加设备」中输入下方 6 位配对码。", "Enter the code below in PC's Add Device.");
        MAP.put("在电脑输入配对码，配对成功自动收起。", "Enter code on PC; auto-hides on success.");
        MAP.put("复制失败，请手动记录", "Copy failed — note it manually");
        MAP.put("夜间模式", "Night mode");
        MAP.put("安全配对 · 最后一步", "Secure pairing · Final step");
        MAP.put("安全配对完成，已启用局域网加密控制", "Pairing complete — encrypted control enabled");
        MAP.put("安全配对成功！本机防火墙已放行此电脑，可直接投屏", "Paired! Firewall allows this PC now.");
        MAP.put("实时状态", "Live Status");
        MAP.put("密码", "Password");
        MAP.put("将断开与电脑的连接，清除本机配对密钥。", "Disconnect from PC and clear pairing keys.");
        MAP.put("尚未检测到「USB 调试」开启，请在开发者选项中打开", "USB debugging not enabled — turn it on in Developer options");
        MAP.put("局域网安全配对", "LAN Secure Pairing");
        MAP.put("展开 ▾", "Expand ▾");
        MAP.put("已关闭", "Off");
        MAP.put("已关闭网络 ADB。", "Network ADB closed.");
        MAP.put("已发送全屏切换请求，等待电脑端响应…", "Fullscreen request sent — waiting for PC…");
        MAP.put("已发送关机指令；电脑即将关机…", "Shutdown sent — PC is shutting down…");
        MAP.put("已发送关闭整机投屏请求，等待电脑端响应…", "Close-mirror request sent — waiting for PC…");
        MAP.put("已发送整机投屏请求，等待电脑端响应…", "Mirror request sent — waiting for PC…");
        MAP.put("已发送电脑关机请求，等待电脑端响应…", "Shutdown request sent — waiting for PC…");
        MAP.put("已发送电脑睡眠请求，等待电脑端响应…", "Sleep request sent — waiting for PC…");
        MAP.put("已发送睡眠指令；电脑即将进入睡眠…", "Sleep sent — PC is going to sleep…");
        MAP.put("已复制 IP：", "Copied IP: ");
        MAP.put("已开启", "On");
        MAP.put("已开启投屏连接", "Connection ready");
        MAP.put("已开启端口 ", "Port open ");
        MAP.put("已执行断开命令，但网络 ADB 端口仍未关闭。当前端口：", "Disconnect command sent, but port is still open. Current port: ");
        MAP.put("已授权 · SukiSU", "Granted · SukiSU");
        MAP.put("已收起引导，需要配对时可点「链路安全」", "Guide hidden — tap Pair code anytime to pair");
        MAP.put("已断开投屏连接", "Disconnected");
        MAP.put("已断开网络 ADB 与电脑投屏", "Disconnected network ADB and mirror");
        MAP.put("已断开连接并解除本机配对（未获 Root，系统调试开关未改动）", "Disconnected and unpaired (no Root — system debug switch unchanged)");
        MAP.put("已自动关闭 Root 遗留的网络 ADB 端口（5555），避免与手动模式并存", "Closed leftover Root ADB port (5555) to avoid conflict");
        MAP.put("已被电脑移除 · 点我重配", "Removed by PC · Tap to pair");
        MAP.put("已解除配对", "Unpaired");
        MAP.put("已进入无 root 演示模式", "Entered Root-free mode");
        MAP.put("已连接 · USB ADB", "Connected · USB ADB");
        MAP.put("已连接（加密）", "Encrypted");
        MAP.put("已选择 Root 自动模式，正在申请 root 权限…", "Root auto mode selected, requesting Root…");
        MAP.put("已选择 USB 数据线连接（有线）", "Switched to USB wired mode");
        MAP.put("已选择 Wi-Fi 无线 · ADB 手动", "Switched to Wi-Fi manual ADB");
        MAP.put("已配对 · 待连接", "Paired · Idle");
        MAP.put("已配对电脑暂未响应，请确认电脑端 LinkMirror 正在运行", "Paired PC not responding — make sure LinkMirror is running on PC");
        MAP.put("已配对电脑未响应；请确认电脑端 LinkMirror 已启动", "Paired PC not responding — check LinkMirror on PC");
        MAP.put("已配对的电脑（", "Paired PCs (");
        MAP.put("应用并重连", "Apply & reconnect");
        MAP.put("底部导航-", "Bottom nav -");
        MAP.put("开启 USB 调试并插线即可投屏。", "Enable USB debugging and plug in to mirror.");
        MAP.put("开启「USB 调试」插上电脑即可投屏，不用 Wi-Fi 和配对码（App 遥控可选配）。", "Turn on USB debugging and plug in to mirror — no Wi-Fi or code needed.");
        MAP.put("开启「无线调试」，与电脑连接同一 Wi-Fi。", "Enable Wireless debugging and join the same Wi-Fi as your PC.");
        MAP.put("开启成功，还差一步安全配对", "Started — one last pairing step");
        MAP.put("开启手机遥控（可选安全配对）▾", "Enable phone remote control (optional) ▾");
        MAP.put("开启连接", "Connect");
        MAP.put("开系统无线调试，电脑「添加设备」自动扫描连接，最后输一次配对码。", "Turn on system Wireless debugging and pair via PC 'Add Device'.");
        MAP.put("当前本机保存了 ", "This device has ");
        MAP.put("当前没有已保存的配对记录。", "No saved pairing records.");
        MAP.put("当前端口为 ", "Current port: ");
        MAP.put("当前走 Wi-Fi 连接。", "Using Wi-Fi connection.");
        MAP.put("待安全配对", "Pairing required");
        MAP.put("待配对", "Pair needed");
        MAP.put("手动展开电脑IP开关", "Toggle PC IP input");
        MAP.put("打开「USB 调试」开关（无需开启无线调试）。", "Turn on USB debugging (Wireless debugging not needed).");
        MAP.put("打开安全配对", "Open secure pairing");
        MAP.put("打开开发者选项", "Developer options");
        MAP.put("打开无线调试设置", "Wireless debug settings");
        MAP.put("打开无线调试（查看系统配对码）", "Wireless debug (system code)");
        MAP.put("执行异常：", "Execution error: ");
        MAP.put("把本机显示的 6 位配对码输入到电脑", "Enter this device's 6-digit code on PC");
        MAP.put("按手边设备选择，选择后会记住并随时可切换。", "Choose based on what you have; remembered and switchable anytime.");
        MAP.put("换一个新的配对码", "Get a new pair code");
        MAP.put("换配对码按钮", "New pair code button");
        MAP.put("提示：电脑①点「连接并添加」成功后，点下方「电脑已连接，下一步 →」出示本机配对码给电脑输入。", "Tip: After PC clicks Connect & Add, tap 'PC connected, Next →' below.");
        MAP.put("操作失败", "Operation failed");
        MAP.put("收起 ▴", "Collapse ▴");
        MAP.put("收起安全配对（纯投屏不用输）▴", "Hide remote pairing (not needed for mirror) ▴");
        MAP.put("数据线已插入", "Cable plugged in");
        MAP.put("数据线已插入，请在手机弹窗点「允许 USB 调试」或检查 USB 调试开关", "Cable plugged in — tap 'Allow USB debugging' or check the USB debug switch");
        MAP.put("数据线已连接 · 当前走 Wi-Fi", "Cable plugged · Using Wi-Fi");
        MAP.put("数据线未连，Wi-Fi 需配对", "Cable unplugged; Wi-Fi needs pairing");
        MAP.put("数据线未连，Wi-Fi 需配对后投屏。", "Cable unplugged — pair Wi-Fi first to mirror.");
        MAP.put("数据线未连，走 Wi-Fi。", "Cable unplugged — using Wi-Fi.");
        MAP.put("数据线连接电脑并点「允许调试」，电脑即可免配对投屏。", "Connect USB and tap Allow debugging to mirror without a code.");
        MAP.put("整机投屏", "Full Screen");
        MAP.put("断开失败", "Disconnect failed");
        MAP.put("断开并解除配对", "Disconnect & Unpair");
        MAP.put("断开连接", "Disconnect");
        MAP.put("断开连接并解除配对？", "Disconnect and unpair?");
        MAP.put("无法打开系统设置，请手动进入 设置 → 开发者选项", "Cannot open system settings — open Settings → Developer options manually");
        MAP.put("无线调试", "Wireless debug");
        MAP.put("最简单", "Easiest");
        MAP.put("有数据线选 USB 有线最省事（免配对投屏）；没数据线可选 Wi-Fi 无线连接。", "USB is easiest (no code needed); otherwise choose Wi-Fi.");
        MAP.put("有电脑输错了配对码（已拦截 ", "A PC entered a wrong code (blocked ");
        MAP.put("未开启", "Off");
        MAP.put("未开网络 ADB", "Network ADB off");
        MAP.put("未授权", "Unauthorized");
        MAP.put("未授权或授权失败", "Unauthorized or denied");
        MAP.put("未收到电脑端响应：请确认电脑「添加设备」窗口已显示配对码、防火墙放行 UDP ", "No response from PC — check Add Device dialog and allow UDP ");
        MAP.put("未检测到 Root", "Root not found");
        MAP.put("未知", "Unknown");
        MAP.put("未获 Root 权限", "Root not granted");
        MAP.put("未获取到 Wi-Fi 地址", "Wi-Fi IP unavailable");
        MAP.put("未获得 root 权限（su 不可用或请求被拒绝）", "Root unavailable (su missing or denied)");
        MAP.put("未获得可用 Root 权限；可点「切换连接方式」改用 USB 数据线或 Wi-Fi ADB 手动模式。", "Root unavailable — use Switch Mode to pick USB or Manual Wi-Fi ADB.");
        MAP.put("未运行", "Stopped");
        MAP.put("未连接", "Not connected");
        MAP.put("未连接数据线", "Cable not connected");
        MAP.put("未连接电脑", "No PC connected");
        MAP.put("未配对 · 点我配对", "Unpaired · Tap to pair");
        MAP.put("未配对加密连接；请到「连接」页点「链路安全」配对", "Not paired — tap Pair code on Connect tab to pair");
        MAP.put("本机 Wi-Fi 地址", "Wi-Fi IP");
        MAP.put("本机网络 ADB 监听中", "Network ADB listening");
        MAP.put("检测中…", "Checking…");
        MAP.put("模式选择 · 配对 · 遥控", "Modes · Pairing · Remote");
        MAP.put("正在关闭本机网络 ADB 并重启 adbd，电脑端投屏会断开…", "Closing network ADB and restarting adbd…");
        MAP.put("正在关闭本机网络 ADB，电脑端投屏会断开；本机配对已解除…", "Closing network ADB and unpairing…");
        MAP.put("正在写入 service.adb.tcp.port，重启 adbd 并通知电脑端…", "Writing tcp port, restarting adbd and notifying PC…");
        MAP.put("正在准备…", "Preparing…");
        MAP.put("正在处理…", "Working…");
        MAP.put("正在应用端口 ", "Applying port ");
        MAP.put("正在开启…", "Starting…");
        MAP.put("正在断开…", "Disconnecting…");
        MAP.put("正在检查…", "Checking…");
        MAP.put("正在检查现有连接；若未开启则通过 SukiSU 检查并申请 root 权限开启…", "Checking link — will request Root via SukiSU if not open…");
        MAP.put("正在检测 Root…", "Checking Root…");
        MAP.put("正在连接…", "Connecting…");
        MAP.put("正在连接电脑", "Connecting to PC");
        MAP.put("正在连接电脑 ", "Connecting to PC ");
        MAP.put("正在通过 SukiSU 检查并申请 root 权限…", "Requesting Root via SukiSU…");
        MAP.put("正在通过 SukiSU 检查并申请 root 权限；首次使用时请在设备上点「允许」。", "Requesting Root via SukiSU — tap Allow on device if prompted.");
        MAP.put("步骤 1 / 4", "Step 1 of 4");
        MAP.put("点「链路安全」出示配对码给电脑。", "Tap Pair code to show pair code to PC.");
        MAP.put("点击「换一个新的配对码」后，在电脑窗口②输入手机上的 6 位数字", "Tap Get a new pair code, then enter the 6 digits on PC");
        MAP.put("状态提示：若已打开无线调试，点「重新检测状态」可刷新", "If Wireless debug is on, tap Refresh Status to update");
        MAP.put("由系统分配 · 看无线调试页", "System assigned · See Wireless debug page");
        MAP.put("电脑", "PC");
        MAP.put("电脑 ", "PC ");
        MAP.put("电脑 IP", "PC IP");
        MAP.put("电脑 IP：", "PC IP: ");
        MAP.put("电脑 IP：自动搜索（点此填写）", "PC IP: Auto (tap to enter)");
        MAP.put("电脑 IP：自动识别（点此修改）", "PC IP: Auto (tap to edit)");
        MAP.put("电脑会立即关机，未保存的工作可能丢失。", "PC shuts down immediately. Unsaved work may be lost.");
        MAP.put("电脑会立即进入睡眠（与桌面睡眠按钮相同），正在运行的任务会暂停。", "PC goes to sleep immediately. Running tasks will pause.");
        MAP.put("电脑关机", "Shut down PC");
        MAP.put("电脑可直接投屏（免配对）。", "PC can mirror directly (no pairing needed).");
        MAP.put("电脑局域网 IP（留空则自动广播）", "PC LAN IP (blank = broadcast)");
        MAP.put("电脑局域网 IP（留空自动广播）", "PC LAN IP (blank = broadcast)");
        MAP.put("电脑已加密连接", "Connected (encrypted)");
        MAP.put("电脑已连接，下一步 →", "PC connected, Next →");
        MAP.put("电脑点「添加设备」→ 手动配对，填入系统弹窗的 IP 端口和配对码。", "On PC click Add Device → Manual pair, enter system IP:port and code.");
        MAP.put("电脑电源", "PC Power");
        MAP.put("电脑睡眠", "Sleep PC");
        MAP.put("电脑睡眠？", "Put PC to sleep?");
        MAP.put("电脑端 LinkMirror 未响应，请确认电脑端软件已启动", "PC LinkMirror not responding — make sure it is running");
        MAP.put("电脑端不支持该电源操作，请确认电脑端 LinkMirror 已更新", "PC does not support this power action — update PC LinkMirror");
        MAP.put("电脑端尚未完成配对授权。", "Pairing not completed on PC.");
        MAP.put("电脑端已接收关机指令；连接已断开，电脑可能正在关机", "PC received shutdown — link closed, PC is powering off");
        MAP.put("电脑端已接收睡眠指令；连接已断开，电脑可能正在睡眠", "PC received sleep — link closed, PC is sleeping");
        MAP.put("电脑端已移除本设备并解除配对，可重新输入配对码连接", "PC removed and unpaired this device — enter a new code to re-pair");
        MAP.put("电脑端已连接，点下方按钮打开窗口", "PC connected — tap below to open window");
        MAP.put("电脑端已连接；可让电脑立即睡眠或关机", "PC connected — you can sleep or shut down PC");
        MAP.put("电脑端整机投屏", "PC Full Screen");
        MAP.put("电脑端整机投屏已打开 · USB 有线 · 全屏中", "PC mirror open · USB · Fullscreen");
        MAP.put("电脑端整机投屏已打开 · 当前全屏中", "PC mirror open · Fullscreen");
        MAP.put("电脑端整机投屏已打开（USB 有线）", "PC mirror open (USB)");
        MAP.put("电脑端整机投屏已打开；可切换全屏或关闭窗口", "PC mirror open — toggle fullscreen or close");
        MAP.put("电脑端未切换全屏，请稍后重试", "PC did not switch fullscreen — retry later");
        MAP.put("电脑端未响应", "PC not responding");
        MAP.put("电脑端未响应，请确认电脑端 LinkMirror 正在运行", "PC not responding — make sure LinkMirror is running on PC");
        MAP.put("电脑端未执行该操作，请稍后重试", "PC did not run the action — retry later");
        MAP.put("电脑端未检测到数据线连接", "No USB cable detected on PC");
        MAP.put("电脑端未检测到数据线连接，请插好 USB 线并允许调试", "No USB cable on PC — plug in USB and allow debugging");
        MAP.put("电脑端未能关闭整机投屏，请稍后重试", "PC failed to close mirror — retry later");
        MAP.put("电脑端未能打开整机投屏，请检查电脑端连接状态", "PC failed to open mirror — check PC connection");
        MAP.put("电脑端还没有整机投屏窗口，请先点「整机投屏」", "No PC mirror window open yet — tap Full Screen first");
        MAP.put("电脑连接", "PC link");
        MAP.put("睡眠", "Sleep");
        MAP.put("确认", "Confirm");
        MAP.put("确认断开连接？", "Disconnect now?");
        MAP.put("秒 · 用一次即失效", "s left · single-use");
        MAP.put("稍后配对（收起引导）", "Pair later (hide guide)");
        MAP.put("空", "Empty");
        MAP.put("端口", "Port");
        MAP.put("端口 ", "Port ");
        MAP.put("端口范围是 1024–65535", "Port must be between 1024 and 65535");
        MAP.put("第 ", "Step ");
        MAP.put("第 1 步：", "Step 1: ");
        MAP.put("第 1 步：开启开发者选项", "Step 1: Developer options");
        MAP.put("第 2 步：打开「USB 调试」", "Step 2: Enable USB debugging");
        MAP.put("第 2 步：打开「无线调试」", "Step 2: Wireless debugging");
        MAP.put("第 3 步用系统配对码，第 4 步用本 App 配对码。", "Step 3 uses system code; Step 4 uses app code.");
        MAP.put("第 3 步：用数据线连接电脑", "Step 3: Connect with USB cable");
        MAP.put("第 3 步：电脑连接手机（ADB）", "Step 3: Connect PC via ADB");
        MAP.put("第 4 步：把下方配对码输入到电脑", "Step 4: Enter code on PC");
        MAP.put("等待", "Waiting");
        MAP.put("等待电脑端 LinkMirror 连接", "Waiting for PC LinkMirror");
        MAP.put("等待电脑连接", "Waiting for PC");
        MAP.put("系统 USB 调试", "System USB debug");
        MAP.put("系统调试开关 adb_enabled 仍为关闭。", "System adb_enabled is still off.");
        MAP.put("纯投屏·收起引导", "Mirror only · Hide guide");
        MAP.put("网络 ADB", "Network ADB");
        MAP.put("网络 ADB 未在监听", "Network ADB not listening");
        MAP.put("网络 ADB 正在端口", "Network ADB on port ");
        MAP.put("网络 ADB 监听中", "Network ADB listening");
        MAP.put("自动开启失败", "Auto-start failed");
        MAP.put("自动申请 Root（SukiSU）开启网络 ADB，最后输一次电脑配对码。", "Auto-root (SukiSU) network ADB; pair once with phone code.");
        MAP.put("范围 1024–65535，默认 5555", "Range 1024–65535, default 5555");
        MAP.put("获取中…", "Loading…");
        MAP.put("解除", "Unpair");
        MAP.put("解除与这台电脑的配对？", "Unpair from this PC?");
        MAP.put("解除后本机立即拒绝该电脑发来的开门与控制请求，需要重新用手机配对码绑定。", "This PC's requests will be rejected immediately; pair with a new code to reconnect.");
        MAP.put("解除配对", "Unpair");
        MAP.put("解除配对-", "Unpair -");
        MAP.put("让电脑进入睡眠？", "Put PC to sleep?");
        MAP.put("让这台设备连接到电脑", "Connect this device to PC");
        MAP.put("设置", "Settings");
        MAP.put("设置 → 关于手机 → 连点「版本号」7 次开启开发者模式，然后点「下一步」。", "Settings → About → tap Build number 7 times, then tap Next.");
        MAP.put("详情", "Details");
        MAP.put("请先与电脑完成安全配对：点「链路安全」出示本机配对码给电脑输入", "Pair with PC first — tap Pair code to show code");
        MAP.put("请先在电脑上完成配对", "Complete pairing on PC first");
        MAP.put("请先开启投屏连接", "Start connection first");
        MAP.put("请在手机弹窗点「允许 USB 调试」。", "Tap Allow USB debugging on the prompt.");
        MAP.put("请点「允许 USB 调试」。", "Tap Allow USB debugging.");
        MAP.put("请确认已连接同一 Wi-Fi", "Make sure you are on the same Wi-Fi");
        MAP.put("请输入 1024–65535 的端口号", "Enter a port between 1024 and 65535");
        MAP.put("请选择连接方式（选择后会记住，之后可随时切换）", "Choose connection mode (remembered; switchable anytime)");
        MAP.put("输入 6 位配对码", "Enter 6-digit code");
        MAP.put("输入 6 位配对码后点开始配对（也可按键盘回车）。", "Enter 6-digit code and tap Pair (or press Enter).");
        MAP.put("输入电脑显示的 6 位配对码", "Enter 6-digit code from PC");
        MAP.put("运行中", "Running");
        MAP.put("连接", "Connect");
        MAP.put("连接处理中…", "Connecting…");
        MAP.put("连接引导", "Setup guide");
        MAP.put("连接模式", "Connection mode");
        MAP.put("连续输错 5 次，配对码已作废，请点击按钮刷新新码", "5 wrong attempts — code revoked, tap button for a new code");
        MAP.put("连镜助手", "LinkMirror");
        MAP.put("连镜助手 v1.0 · LinkMirror\n局域网遥控采用配对加密认证；经典 ADB 端口为明文协议，仅在可信网络开启。", "LinkMirror v1.0\nRemote control uses signed pairing; classic ADB TCP is plaintext — use on trusted networks only.");
        MAP.put("退出全屏", "Exit fullscreen");
        MAP.put("选择连接方式", "Choose connection mode");
        MAP.put("遥控", "Remote");
        MAP.put("配对异常：", "Pairing error: ");
        MAP.put("配对弹窗状态", "Pair dialog status");
        MAP.put("配对成功自动收起。", "Auto-hides after pairing.");
        MAP.put("配对成功！正在连接电脑端…", "Paired! Connecting to PC…");
        MAP.put("配对目标IP输入", "Target PC IP");
        MAP.put("配对码", "Pair Code");
        MAP.put("配对码准备中…", "Preparing pair code…");
        MAP.put("配对码已失效，请在电脑「添加设备」窗口②点「重新生成」获取新码", "Code expired — get a new code on PC or phone");
        MAP.put("配对码已过期，请点击「换一个新的配对码」", "Code expired — tap 'Get a new pair code'");
        MAP.put("配对码应为电脑端显示的 6 位数字。", "Code should be the 6 digits shown.");
        MAP.put("配对码有效 · 请在电脑上输入 · 剩余 ", "Code valid · Enter on PC · ");
        MAP.put("配对码输入", "Pair code input");
        MAP.put("配对码错误，请核对电脑端显示的最新 6 位数字", "Wrong pair code — check the 6 digits");
        MAP.put("配对证明校验失败，请重试", "Pair proof verification failed — retry");
        MAP.put("配对请求被拒绝：", "Pair request rejected: ");
        MAP.put("重启", "Restart");
        MAP.put("重新开启", "Restart");
        MAP.put("重新开启连接", "Restart");
        MAP.put("重新检测状态", "Refresh Status");
        MAP.put("重试", "Retry");
        MAP.put("重试自动连接", "Retry");
        MAP.put("链路安全", "Pair code");
        MAP.put("错误次数过多，配对码已作废，请点下方按钮刷新", "Too many wrong attempts — code revoked, tap button below");
        MAP.put("需 root 读取", "Needs root");
        MAP.put("需要 root 才能设置网络 ADB 端口", "Root required to change network ADB port");
        MAP.put("需要手动开启调试", "Manual ADB needed");
        MAP.put("需要输入配对码", "Pair code required");
        MAP.put("（点此修改）", " (tap to edit)");
        MAP.put("）· 本机也可主动解除", ") · Can unpair locally");
        MAP.put("）·本机也可主动解除", ") · Can unpair locally");
        MAP.put("，或展开电脑 IP 手动填写", " or enter PC IP manually");
        MAP.put("，等待电脑端自动连接", " — waiting for PC to connect");
        addTmpl("^端口 (\\d+) 已开启监听。(?: USB 调试已开。)?$", "Port $1 is listening.");
        addTmpl("^(\\d{1,3}(?:\\.\\d{1,3}){3}) 已连 ADB，需配对后投屏。$", "$1 connected via ADB — pair first.");
        addTmpl("^电脑 (\\d{1,3}(?:\\.\\d{1,3}){3}) 已连 ADB，需配对后投屏。$", "PC $1 connected via ADB — pair first.");
        addTmpl("^正在连接电脑 (\\d{1,3}(?:\\.\\d{1,3}){3})…$", "Connecting to PC $1…");
        addTmpl("^端口 (\\d+) 未监听，可点「重新开启连接」。$", "Port $1 not listening — tap Restart.");
        addTmpl("^端口 (\\d+) 监听中，等待电脑连接（需配对）。$", "Port $1 listening, waiting for PC (pair needed).");
        addTmpl("^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)分(\\d+)秒 · 用一次即失效$", "Code valid · Enter on PC · $1m $2s left · one-time");
        addTmpl("^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)分(\\d+)秒$", "Code valid · Enter on PC · $1m $2s left");
        addTmpl("^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)秒 · 用一次即失效$", "Code valid · Enter on PC · $1s left · one-time");
        addTmpl("^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)秒$", "Code valid · Enter on PC · $1s left");
        addTmpl("^剩余 (\\d+)分(\\d+)秒$", "$1m $2s left");
        addTmpl("^剩余 (\\d+)秒$", "$1s left");
        addTmpl("^已配对的电脑（(\\d+)）.*$", "Paired PCs ($1)");
        addTmpl("^IP (\\S+) · 密钥 (\\S+)$", "IP $1 · key $2");
        addTmpl("^已开启端口 (\\d+)，等待电脑端自动连接$", "Port $1 opened — waiting for PC");
        addTmpl("^正在打开(.+)窗口…$", "Opening $1 window…");
        addTmpl("^状态刷新完成：(\\d+) 台在线 / 共 (\\d+) 台。$", "Status refreshed: $1 online of $2.");
        addTmpl("^已添加设备：(.+)，正在连接…$", "Added device: $1 — connecting…");
        addTmpl("^有电脑输错了配对码（已拦截 (\\d+)/5 次）$", "Wrong code from a PC (blocked $1/5)");
        addTmpl("^第 (\\d+) 步 / 共 (\\d+) 步$", "Step $1 of $2");
        addTmpl("^步骤 (\\d+) / (\\d+)$", "Step $1 of $2");
        addTmpl("^正在向手机发送配对请求（(\\d+)）.*$", "Sending pair request to phone ($1s)");
        addTmpl("^未收到电脑端响应：请确认电脑「添加设备」窗口已显示配对码、防火墙放行 UDP (\\d+)$", "No PC response — check Add Device dialog and allow UDP $1");
        addTmpl("^一次性 · 5 分钟内有效\\n剩余 (\\d+) 秒$", "One-time · Valid 5 min\n$1s left");
        addTmpl("^一次性 · 5 分钟内有效\\n剩余 (\\d+)秒$", "One-time · Valid 5 min\n$1s left");
        addTmpl("^低延迟镜像，键鼠直控 · 当前帧率上限 (.+)$", "Low-latency mirror · Max FPS: $1");
        addTmpl("^(\\d{1,3}(?:\\.\\d{1,3}){3}) 已加密连接。$", "$1 encrypted.");
        addTmpl("^电脑 (\\d{1,3}(?:\\.\\d{1,3}){3}) 已加密连接。$", "PC $1 encrypted.");
        addTmpl("^在线 · (.+)$", "Online · $1");
        addTmpl("^(\\d+) 个应用$", "$1 apps");
        addTmpl("^应用列表已更新：(\\d+) 个应用。$", "Loaded $1 apps");
        addTmpl("^已推送到 (\\d+) 台$", "Pushed to $1");
    }

    public static void init(Activity activity, SharedPreferences p) {
        prefs = p;
        String saved = p != null ? p.getString(KEY_LANG, null) : null;
        if (saved != null) {
            en = "en".equals(saved);
        } else {
            Locale def = Locale.getDefault();
            en = !("zh".equalsIgnoreCase(def.getLanguage()));
        }
        inited = true;
    }

    public static boolean isEn() { return en; }

    public static void toggle() {
        en = !en;
        if (prefs != null) {
            try { prefs.edit().putString(KEY_LANG, en ? "en" : "zh").commit(); } catch (Exception ignored) {}
        }
    }

    public static String t(String s) {
        if (!en || s == null || s.length() == 0) return s;
        String v = MAP.get(s);
        if (v != null) return v;
        if (!hasChinese(s)) return s;
        for (int i = 0; i < TMPLS.size(); i++) {
            String[] pair = TMPLS.get(i);
            try {
                Matcher m = Pattern.compile(pair[0]).matcher(s);
                if (m.matches()) {
                    return m.replaceAll(pair[1]);
                }
            } catch (Exception ignored) {}
        }
        return s;
    }

    private static boolean hasChinese(String s) {
        for (int i = 0; i < s.length(); i++) {
            char c = s.charAt(i);
            if (c >= '\u4e00' && c <= '\u9fff') return true;
        }
        return false;
    }

    public static void track(Dialog d) {
        if (d == null) return;
        synchronized (DIALOGS) {
            Iterator<WeakReference<Dialog>> it = DIALOGS.iterator();
            while (it.hasNext()) {
                WeakReference<Dialog> r = it.next();
                Dialog ref = r != null ? r.get() : null;
                if (ref == null || ref == d) it.remove();
            }
            DIALOGS.add(new WeakReference<>(d));
        }
    }

    public static void applyAll(Activity activity) {
        if (activity == null) return;
        try {
            if (activity.getWindow() != null && activity.getWindow().getDecorView() != null) {
                applyTree(activity.getWindow().getDecorView());
            }
        } catch (Exception ignored) {}
        List<Dialog> snapshot = new ArrayList<>();
        synchronized (DIALOGS) {
            Iterator<WeakReference<Dialog>> it = DIALOGS.iterator();
            while (it.hasNext()) {
                WeakReference<Dialog> r = it.next();
                Dialog d = r != null ? r.get() : null;
                if (d == null) { it.remove(); continue; }
                try { if (d.isShowing()) snapshot.add(d); } catch (Exception ignored) {}
            }
        }
        for (Dialog d : snapshot) {
            try {
                if (d.getWindow() != null) applyTree(d.getWindow().getDecorView());
            } catch (Exception ignored) {}
        }
    }

    public static void applyTree(View v) {
        if (v == null) return;
        if (v instanceof EditText) {
            applyHint((EditText) v);
        } else if (v instanceof TextView) {
            applyText((TextView) v);
        }
        try {
            CharSequence desc = v.getContentDescription();
            if (desc != null && hasChinese(desc.toString())) {
                String cur = desc.toString();
                Object lastTag = v.getTag(0x5A6E0005);
                Object origTag = v.getTag(0x5A6E0006);
                String orig = (origTag == null || (lastTag == null || !cur.equals(lastTag.toString())))
                    ? cur : origTag.toString();
                String target = en ? t(orig) : orig;
                v.setTag(0x5A6E0006, orig);
                v.setTag(0x5A6E0005, target);
                if (!cur.equals(target)) v.setContentDescription(target);
            }
        } catch (Exception ignored) {}
        if (v instanceof ViewGroup) {
            ViewGroup g = (ViewGroup) v;
            int n = g.getChildCount();
            for (int i = 0; i < n; i++) {
                applyTree(g.getChildAt(i));
            }
        }
    }

    private static void applyText(TextView tv) {
        CharSequence curCs = tv.getText();
        String cur = curCs != null ? curCs.toString() : "";
        Object lastTag = tv.getTag(TAG_LAST_TEXT);
        Object origTag = tv.getTag(TAG_ORIG_TEXT);
        String orig;
        if (origTag == null || lastTag == null || !cur.equals(lastTag.toString())) {
            orig = cur;
        } else {
            orig = origTag.toString();
        }
        String target = en ? t(orig) : orig;
        tv.setTag(TAG_ORIG_TEXT, orig);
        tv.setTag(TAG_LAST_TEXT, target);
        if (!cur.equals(target)) tv.setText(target);
    }

    private static void applyHint(EditText et) {
        CharSequence hcs = et.getHint();
        String cur = hcs != null ? hcs.toString() : "";
        Object lastTag = et.getTag(TAG_LAST_HINT);
        Object origTag = et.getTag(TAG_ORIG_HINT);
        String orig;
        if (origTag == null || lastTag == null || !cur.equals(lastTag.toString())) {
            orig = cur;
        } else {
            orig = origTag.toString();
        }
        String target = en ? t(orig) : orig;
        et.setTag(TAG_ORIG_HINT, orig);
        et.setTag(TAG_LAST_HINT, target);
        if (!cur.equals(target)) et.setHint(target);
    }
}
