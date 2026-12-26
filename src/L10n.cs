using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ScrcpyManager
{
    // Runtime UI localizer: display-layer mapping only (never mutates logic keys or user input).
    public static class L10n
    {
        public static bool IsEnglish = false;

        private sealed class OrigBox
        {
            public string Orig;
            public string Last;
        }

        private static readonly Dictionary<Control, OrigBox> OrigText = new Dictionary<Control, OrigBox>();
        private static Timer _watchTimer;

        private static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "\n\n已自动打码内网 IP、Windows 用户名、USB 序列号与配对密钥字段。\n上传到 GitHub Issue 前你可以先解压看一眼内容。", "\n\nLAN IPs, Windows username, USB serials and key fields are masked.\nYou can unzip and review before posting to a GitHub Issue." },
            { " MB)\n系统会自动拦截签名冲突或降级安装（防止破坏数据）。", " MB). System automatically blocks signature mismatches and downgrades to protect data." },
            { " · 已加载 ", " · loaded " },
            { " · 整机投屏", " · Full screen" },
            { " · 文件 ", " · file " },
            { " · 窗口已打开", " · window open" },
            { " 个字符；完整内容在 ", " chars; full text in " },
            { " 个文件", " files" },
            { " 台在线", " online" },
            { " 台设备，点选一台继续：", " device(s), click one to continue:" },
            { " 字符", " chars" },
            { " 字节", " bytes" },
            { " 开启 Wi-Fi 无线 ADB…", " to enable Wi-Fi wireless ADB…" },
            { " 次）", " attempts)" },
            { " 等 ", " and " },
            { "0 个应用", "0 apps" },
            { "1024 像素（长边）", "1024 px (long edge)" },
            { "1280 像素（长边）", "1280 px (long edge)" },
            { "1600 像素（长边）", "1600 px (long edge)" },
            { "1920 像素（长边）", "1920 px (long edge)" },
            { "2 台在线", "2 online" },
            { "2560 像素（长边）", "2560 px (long edge)" },
            { "3 分钟后关闭屏幕", "Screen off after 3 min" },
            { "3分钟后关闭屏幕", "Screen off after 3 min" },
            { "5 分钟内有效\n过期可换新码", "Valid 5 min\nRefresh if expired" },
            { "5 分钟有效 · 用一次即失效", "Valid 5 min · One-time use" },
            { "6 位数字", "6 digits" },
            { "6位配对码", "6-digit code" },
            { "ADD DEVICE · 统一连接与安全配对", "ADD DEVICE · Unified connection & pairing" },
            { "APK 安装失败：", "APK install failed: " },
            { "APK 安装成功", "APK installed" },
            { "APK 文件不存在或不是 .apk 文件", "APK file does not exist or is not an .apk file" },
            { "APK覆盖安装选项", "Overwrite existing app option" },
            { "Android 安装包 (*.apk)|*.apk", "Android package (*.apk)|*.apk" },
            { "App 遥控请先通过「添加设备」完成配对；右键左侧设备列表项即可移除并解绑。", "Pair via 'Add Device' first to use remote control. Right-click a device to remove and unpair." },
            { "Boss 键隐藏/恢复全部窗口 (Ctrl+Shift+B)", "Boss key: hide/restore all windows (Ctrl+Shift+B)" },
            { "H.264 (默认)", "H.264 (default)" },
            { "H.264 延迟更低，H.265 压缩率更高", "H.264 lower latency; H.265 higher compression" },
            { "H.264（默认，延迟低）", "H.264 (default, low latency)" },
            { "H.265 (高画质)", "H.265 (high quality)" },
            { "H.265（同码率画质更好）", "H.265 (better quality at same bitrate)" },
            { "LinkMirror 已最小化到托盘", "LinkMirror minimized to tray" },
            { "LinkMirror 运行日志", "LinkMirror Logs" },
            { "USB 切换无线", "Switch USB to Wi-Fi" },
            { "USB 切换无线失败", "Switch to Wi-Fi failed" },
            { "USB 插线自动识别；无线点左下角「添加设备」", "Plug in USB to detect; for Wi-Fi click Add Device below left" },
            { "USB 数据线已断开，Wi-Fi 暂未连上（请确认手机在同一 Wi-Fi 且无线 ADB 已开启，或重新插回数据线）", "USB cable disconnected and Wi-Fi not connected (check same Wi-Fi and Wireless ADB, or reconnect USB)." },
            { "USB 数据线已断开，已自动切换到 Wi-Fi 无线：", "USB disconnected — switched to Wi-Fi: " },
            { "USB 数据线已重新连接，保持 USB 有线通道：", "USB cable reconnected — keeping USB: " },
            { "USB 数据线连接的设备插上后会自动出现；无线连接可选择手动 IP 或安卓 11+ 配对码配对。", "USB devices appear automatically when plugged in; for Wi-Fi use manual IP or Android 11+ pair code." },
            { "USB 有线", "USB" },
            { "USB 有线 · Wi-Fi 备", "USB · Wi-Fi standby" },
            { "USB 有线设备已连接：", "USB device connected: " },
            { "Wi-Fi / USB 均在线", "Wi-Fi / USB both online" },
            { "Wi-Fi · USB 在线", "Wi-Fi · USB online" },
            { "Wi-Fi 无线", "Wi-Fi" },
            { "Wi-Fi 无线连接需要先完成配对授权。请先用配对码完成配对后再切换到 Wi-Fi（USB 数据线直连无需配对）。", "Wi-Fi requires pairing. Pair with a pair code first before switching to Wi-Fi (USB direct needs no pairing)." },
            { "Wi-Fi 无线连接需要先完成配对授权（USB 数据线直连无需配对）。\n\n点「是」现在打开「添加设备」完成配对；点「否」保持当前 USB 连接。", "Wi-Fi requires pairing (USB direct does not need pairing).\n\nClick Yes to open Add Device now; click No to stay on USB." },
            { "Wi-Fi 离线", "Wi-Fi offline" },
            { "Zip 压缩包 (*.zip)|*.zip", "Zip archive (*.zip)|*.zip" },
            { "adb connect 失败：", "adb connect failed: " },
            { "adb pair 失败：", "adb pair failed: " },
            { "{0}\n{1}\n已投屏 {2} 次{3}", "{0}\n{1}\nMirrored {2} times{3}" },
            { "{0} 个应用", "{0} apps" },
            { "{0}窗口启动失败：\n{1}\n\n完整日志：{2}", "Failed to start {0} window:\n{1}\n\nFull log: {2}" },
            { "{0}窗口已结束{1}", "{0} window closed{1}" },
            { "— 选中手机后，在下方输入手机屏幕上显示的配对码 —", "— Select a device above, then enter the code shown on its screen —" },
            { "…（日志较长，仅显示最后 ", "… (log truncated, showing last " },
            { "① 选择要添加的手机", "① Select device" },
            { "② 输入配对码", "② Enter pair code" },
            { "● 整机投屏未开启", "● Mirror window closed" },
            { "● 整机投屏窗口已开启", "● Mirror window open" },
            { "✓ 安全配对成功！已加入左侧列表，窗口即将自动关闭", "✓ Paired successfully! Added to list — closing window…" },
            { "✓ 已配对，回主界面选中即可投屏", "✓ Paired — select it on main screen to mirror" },
            { "✓ 找到以下设备，点选一台继续：", "✓ Devices found — click one to continue:" },
            { "「{0}」还有投屏窗口在打开。\n\n移除会先关闭它的全部投屏窗口，并{1}\n不会影响设备本身，继续吗？", "\"{0}\" has open mirror windows.\n\nRemoving will close its windows and {1}\nThe device itself is unaffected. Continue?" },
            { "」从 USB 有线切换为 Wi-Fi 无线吗？\n\n切换完成后电脑将通过 Wi-Fi 连接手机（需与电脑同一局域网且无线 ADB 可用），之后即可拔掉数据线。\n（若整机投屏当前走数据线，会自动改用 Wi-Fi 重开。）", "\" from USB to Wi-Fi?\n\nAfter switching, the PC connects over Wi-Fi (same LAN with Wireless ADB enabled), then you can unplug USB.\n(If whole-screen mirror uses USB, it restarts over Wi-Fi.)" },
            { "」切换到 USB 有线模式（数据线直连、低延迟）吗？\n（若整机投屏当前开在无线，会自动改用 USB 重开。）", "\" to USB cable mode (direct, low latency)?\n(If whole-screen mirror uses Wi-Fi, it restarts over USB.)" },
            { "」推送到勾选的 {count} 台设备。确认继续？", "\" to {count} selected devices. Continue?" },
            { "一次性 · 5 分钟内有效\n剩余 299 秒", "One-time · Valid 5 min\n299s left" },
            { "上线时自动打开投屏", "Auto-open mirror on online" },
            { "下一步：在下方输入手机的 6 位配对码", "Next: enter the phone's 6-digit code below" },
            { "不保留应用页面与后台进程", "Do not keep app pages or processes" },
            { "不限", "Auto" },
            { "不限帧", "Unlimited" },
            { "不限（跟随画面）", "Auto (match stream)" },
            { "两边同时播放", "Both PC and device" },
            { "主屏实时镜像", "Live mirror" },
            { "主机地址格式不正确", "Invalid host address format" },
            { "主界面已收进系统托盘，单击托盘图标即可恢复主界面，右键菜单可彻底退出。", "Main window hidden to tray. Click the tray icon to restore, or right-click to exit." },
            { "主页", "Home" },
            { "仅电脑播放", "PC only" },
            { "仅电脑播放（默认）", "PC only (default)" },
            { "仅设备播放", "Device only" },
            { "仅设备播放（电脑静音）", "Device only (PC muted)" },
            { "从列表移除「{0}」吗？\n\n这会{1}下次使用 App 遥控需重新通过「添加设备」配对。不会影响设备本身。", "Remove \"{0}\" from list?\n\nThis will {1}Future remote control needs re-pairing via Add Device. The device itself is unaffected." },
            { "从管理器移除「{0}」吗？\n\n这会{1}不会影响设备本身。", "Remove \"{0}\" from manager?\n\nThis will {1}The device itself is unaffected." },
            { "低延迟镜像，键鼠直控 · 当前帧率上限 ", "Low-latency mirror · Max FPS: " },
            { "低延迟镜像，键鼠直控 · 当前帧率上限 不限帧", "Low-latency mirror · Max FPS: Auto" },
            { "例如 192.168.1.188 或 192.168.1.188:5555（端口默认 5555）", "e.g. 192.168.1.188 or 192.168.1.188:5555 (default port 5555)" },
            { "保存设置", "Save" },
            { "保存配置失败：", "Failed to save config: " },
            { "允许覆盖设备上已安装的同名应用（使用 adb install -r）", "Allow overwriting installed app (adb install -r)" },
            { "先点「执行配对」完成配对，再点「连接并添加」。", "Click Pair first, then Connect & Add." },
            { "先点选上方手机，再在下方输入 6 位配对码。", "Select a device above, then enter its 6-digit pair code below." },
            { "全屏", "Fullscreen" },
            { "全选可执行", "Select all eligible" },
            { "全部应用图标列表（单击打开）", "All app icons (click to open)" },
            { "关闭", "Close" },
            { "关闭所有应用投屏", "Close All" },
            { "关闭批量对话框", "Close batch dialog" },
            { "关闭整机投屏", "Close mirror" },
            { "关闭日志窗口", "Close log window" },
            { "关闭时切回主屏原有应用", "Restore main-screen app on close" },
            { "关闭时销毁应用", "Close app on window close" },
            { "关闭添加设备窗口", "Close Add Device window" },
            { "关闭窗口时最小化到托盘", "Minimize to tray when closing window" },
            { "关闭超时", "Close timed out" },
            { "写入 [DETAIL] 诊断信息", "Log [DETAIL] info" },
            { "分辨率 px", "Resolution" },
            { "分辨率上限", "Max resolution" },
            { "分辨率上限（长边）", "Max resolution (long edge)" },
            { "切到 USB 有线", "Switch to USB" },
            { "切到 Wi-Fi 无线", "Switch to Wi-Fi" },
            { "切回 USB 有线", "Switch back to USB" },
            { "切换全屏未成功，请确认整机投屏窗口已经打开。", "Fullscreen toggle failed — make sure the mirror window is open." },
            { "切换到 Wi-Fi 无线", "Switch to Wi-Fi" },
            { "切换到手动IP添加", "Manual IP" },
            { "切换到无线调试配对", "Wireless pair" },
            { "切换无线失败：", "Switch to Wi-Fi failed: " },
            { "切换横屏/竖屏", "Switch landscape / portrait" },
            { "切换横屏竖屏", "Switch orientation" },
            { "切换设备屏幕亮灭（仅控制设备屏幕）", "Toggle device screen on/off (mirror stays on)" },
            { "切换连接通道", "Switch channel" },
            { "初始化出错：", "Initialization error: " },
            { "删除管理器里保存的这台设备的地址和设置。", "Deletes this device's saved address and settings in LinkMirror." },
            { "删除管理器里保存的这台设备，并同时解除它的配对授权（本机配对密钥一并删除）。", "Removes this device and revokes its pairing (local key deleted)." },
            { "删除设备", "Remove" },
            { "刷新", "Refresh" },
            { "刷新应用", "Refresh" },
            { "刷新日志", "Refresh log" },
            { "勾选后点 × 收进托盘后台运行；不勾选点 × 直接退出程序", "If checked, X minimizes to tray; otherwise X exits LinkMirror" },
            { "包名格式不正确：", "Invalid package name: " },
            { "原本未打开整机窗口", "Mirror window was not open" },
            { "原生", "Native" },
            { "原生（不限制）", "Native (unlimited)" },
            { "取消", "Cancel" },
            { "取消任务", "Cancel task" },
            { "取消批量任务", "Cancel batch" },
            { "取消无线配对添加", "Cancel pairing" },
            { "取消添加", "Cancel" },
            { "可留空；留空时显示从设备读到的型号。", "Optional — model name from device is used if left blank." },
            { "同时播放", "Both" },
            { "启动失败：", "Start failed: " },
            { "启动应用失败：", "Failed to launch app: " },
            { "在线", "Online" },
            { "在线 · PHK110", "Online · PHK110" },
            { "在设备的「开发者选项 → 无线调试」里点「使用配对码配对设备」，依次填入：", "On device open Developer options → Wireless debugging → Pair device with QR code / pairing code, and fill in:" },
            { "地址", "Address" },
            { "地址格式不正确；请填写 IPv4 地址或主机名（可选 :端口）。", "Invalid address — enter an IPv4 address or hostname (optional :port)." },
            { "场景预设-", "Scene preset -" },
            { "填无线调试首页 IP:端口", "IP:port from Wireless debugging page" },
            { "填系统弹窗的 IP:端口", "IP:port from pairing dialog" },
            { "复制失败：", "Copy failed: " },
            { "复制显示内容", "Copy displayed text" },
            { "复制显示的日志内容", "Copy displayed log text" },
            { "复制配对码", "Copy code" },
            { "复制配对码按钮", "Copy pair code button" },
            { "多任务", "Recents" },
            { "夜间模式", "Night" },
            { "失败：", "Failed: " },
            { "始终显示在其他窗口上方", "Keep mirror windows above others" },
            { "始终显示在最上层", "Always on top" },
            { "安卓系统配对码输入", "System pair code input" },
            { "安装 APK 到设备…", "Install APK to devices…" },
            { "安装 APK（预检确认）", "Install APK (Confirm)" },
            { "安装被系统拒绝：版本低于已安装版本（防降级保护）", "Install rejected: version is lower than installed (downgrade protection)" },
            { "实时状态", "Live Status" },
            { "导出完成", "Export complete" },
            { "导出脱敏诊断报告", "Export redacted diagnostics" },
            { "导出脱敏诊断报告 (zip)…", "Export redacted diagnostics (zip)…" },
            { "导出诊断报告", "Export Diagnostics" },
            { "导出诊断报告失败：\n", "Export diagnostics failed:\n" },
            { "导航栏", "Navigation bar" },
            { "将对勾选的 {count} 台设备执行所选批量动作，确认开始？", "Run selected batch action on {count} selected devices?" },
            { "将把「", "Will send \"" },
            { "尚未生成配对码", "No code yet" },
            { "尚未获取到手机 IP，请先完成上方「① 连接手机」。", "Phone IP not found yet — complete step ① above first." },
            { "尚未识别到该应用的虚拟显示屏，请稍后重试。", "Virtual display for this app not detected yet — try again shortly." },
            { "就绪", "Ready" },
            { "局域网设备", "LAN device" },
            { "屏幕开关", "Screen toggle" },
            { "工作台切换连接通道", "Switch workbench channel" },
            { "工具箱", "Toolbox" },
            { "已保存截图：", "Screenshot saved: " },
            { "已关闭当前设备的全部应用投屏（{0} 个）。", "Closed all app windows for this device ({0})." },
            { "已关闭整机窗口", "Mirror window closed" },
            { "已关闭：", "Closed: " },
            { "已切换为夜间模式。", "Switched to Night mode." },
            { "已切换为日间模式。", "Switched to Day mode." },
            { "已切换优先使用 USB 有线：", "Prefer USB enabled: " },
            { "已取消", "Cancelled" },
            { "已取消（未执行）", "Cancelled (not run)" },
            { "已启动应用 ", "Launched app " },
            { "已在电脑上发起连接，但手机调试授权未确认。请在手机弹窗点「允许」后重试。", "Connection started on PC, but debugging authorization is not confirmed. Tap Allow on the phone prompt and retry." },
            { "已复制 6 位配对码到电脑剪贴板：", "Copied 6-digit code to clipboard: " },
            { "已复制当前显示的日志内容（", "Copied displayed log text (" },
            { "已开启 Wi-Fi 无线连接：", "Wi-Fi connection enabled: " },
            { "已开窗口", "Windows" },
            { "已执行", "Executed" },
            { "已推送到 ", "Pushed to " },
            { "已旋转屏幕", "Screen rotated" },
            { "已显示应用窗口：", "App window shown: " },
            { "已显示整机投屏窗口。", "Mirror window brought to front." },
            { "已检测到 USB 数据线连接（USB 设备：", "USB connection detected (USB device: " },
            { "已添加设备：", "Added device: " },
            { "已生成配对码（预填目标：", "Pair code generated (prefilled target: " },
            { "已移除设备并解除配对：", "Removed device and unpaired: " },
            { "已移除设备：", "Removed device: " },
            { "已自动同步系统配对弹窗的最新端口！请填入 6 位配对码。", "Auto-synced the latest port from pairing dialog! Enter the 6-digit code." },
            { "已自动唤醒手机无线调试并配置防火墙白名单，正在打开投屏…", "Woke phone wireless ADB and applied firewall whitelist — opening mirror…" },
            { "已自动恢复画面：", "Video auto-recovered: " },
            { "已返回桌面，已关闭应用投屏：", "Returned to launcher and closed app windows: " },
            { "已连接", "Connected" },
            { "已连接 ", "Connected to " },
            { "已连接 · 在线", "Connected · Online" },
            { "已配对", "Paired" },
            { "已配对并加入设备：", "Paired and added device: " },
            { "已配对，回主界面选中即可投屏。", "Paired — select it on main screen to mirror." },
            { "带到电脑上", "on your PC" },
            { "帧率 fps", "FPS" },
            { "帧率上限", "Max FPS" },
            { "应用", "Apply" },
            { "应用列表已更新：{0} 个应用。", "App list updated: {0} apps." },
            { "应用投屏", "App Windows" },
            { "应用返回栏", "App back bar" },
            { "开启网络 ADB 失败：", "Failed to enable network ADB: " },
            { "开始执行", "Start" },
            { "开始批量任务", "Run Batch" },
            { "开始整机投屏", "Mirror Screen" },
            { "异常：", "Error: " },
            { "弹窗里的「IP 地址和端口」（配对端口，如 192.168.1.20:37123）", "IP address and port from pairing dialog (e.g. 192.168.1.20:37123)" },
            { "当前仅支持 IPv4 地址。", "Only IPv4 addresses are supported." },
            { "当前选中的不是 USB 有线设备", "Selected device is not connected via USB" },
            { "当前选中设备没有在线的 USB 数据线连接。\n\n请先用支持数据传输的 USB 线连接电脑并在设备上允许 USB 调试。", "No active USB connection for the selected device.\n\nConnect with a data USB cable and allow USB debugging on the device." },
            { "当前预设：省电阅读（可继续微调）", "Preset: Power Saver (adjustable)" },
            { "当前预设：高帧游戏（可继续微调）", "Preset: High FPS (adjustable)" },
            { "当前预设：高清均衡（可继续微调）", "Preset: HD Balanced (adjustable)" },
            { "当前：USB 数据线", "USB Cable" },
            { "当前：Wi-Fi 无线", "Wi-Fi" },
            { "当前：未连接", "Not connected" },
            { "待①完成", "Select device first" },
            { "待输入配对码", "Awaiting code" },
            { "待连接", "Ready" },
            { "待配对", "Pair needed" },
            { "恢复默认", "Reset" },
            { "成功 ", "Succeeded " },
            { "成功推送 ", "Pushed " },
            { "成功：", "Success: " },
            { "我的设备", "Devices" },
            { "截图", "Screenshot" },
            { "截图失败：", "Screenshot failed: " },
            { "截图已保存到设备 · ", "Screenshot saved on device · " },
            { "截图已保存到设备：", "Screenshot saved on device: " },
            { "截图提示", "Screenshot" },
            { "截图超时（15 秒无响应）", "Screenshot timed out (no response in 15s)" },
            { "截图：保存当前投屏窗口画面", "Screenshot: save current mirror window" },
            { "所有文件 (*.*)|*.*", "All files (*.*)|*.*" },
            { "手动填写连接端口（通常不用填，点此展开）", "Enter connect port manually (optional)" },
            { "手动输入 IP", "Enter IP manually" },
            { "手动配对模式", "Manual pairing" },
            { "手动配对（非 Root）", "Manual pair (non-Root)" },
            { "手机", "Phone" },
            { "手机 App 当前选择的连接方式是「USB 数据线模式」，初次连接需使用 USB 数据线。\n\n请连接数据线，或在手机 App 上切换为 Wi-Fi 模式后再投屏。", "The phone app is set to USB mode. First connection must use USB cable.\n\nConnect a USB cable, or switch to Wi-Fi in the phone app first." },
            { "手机上的配对码已被作废（连续输错次数过多或已使用），请在手机上点「换一个新的配对码」后再输入。", "The code on the phone was revoked (too many wrong attempts or used). Tap 'Get a new pair code' on the phone and enter again." },
            { "手机上的配对码已过期或已被使用，请在手机上点「换一个新的配对码」获取新码后重试。", "The code expired or was already used. Tap 'Get a new pair code' on the phone and try again." },
            { "手机当前为 USB 数据线模式，未连接数据线", "Phone is in USB mode, but USB cable is not connected" },
            { "手机无线 ADB 未开启，正在通过加密配对密钥自动敲门开启并配置防火墙白名单…", "Wireless ADB is off — waking it with signed key and configuring firewall whitelist…" },
            { "手机未响应自动开门（若手机 App 未在后台运行，请手动在手机上点「开启连接」），正在尝试原连接…", "Phone did not respond to auto-wake (if app isn't running, tap Connect on phone). Trying existing connection…" },
            { "手机端已断开并解除配对，已同步移除列表：", "Phone unpaired and disconnected — removed from list: " },
            { "手机配对码输入框", "Phone pair code input" },
            { "打开工具箱", "Open toolbox" },
            { "打开应用 ", "Open app " },
            { "打开应用失败：", "Failed to open app: " },
            { "打开投屏窗口失败：", "Failed to open mirror window: " },
            { "打开日志失败：", "Failed to open log: " },
            { "打开添加设备窗口失败：", "Failed to open Add Device window: " },
            { "打开画面与音频设置", "Open display & audio settings" },
            { "打开窗口自动扫描局域网设备…", "Automatically scanning LAN devices…" },
            { "执行中…", "Running…" },
            { "执行无线配对", "Pair" },
            { "执行结束：共 {0} 台，成功 {1} 台，失败/未执行 {2} 台{3}。", "Finished: {0} total, {1} succeeded, {2} failed/skipped{3}." },
            { "执行进度：{0} / {1}（成功 {2}，失败 {3}）", "Progress: {0} / {1} ({2} ok, {3} failed)" },
            { "执行配对", "Pair" },
            { "扫描中…", "Scanning…" },
            { "扫描出现异常：", "Scan error: " },
            { "扫描失败：", "Scan failed: " },
            { "扫描局域网失败：", "LAN scan failed: " },
            { "批量任务结果列表", "Batch results" },
            { "批量关闭", "Batch Close" },
            { "批量关闭整机投屏", "Close mirrors" },
            { "批量动作选择", "Batch action" },
            { "批量动作：", "Action:" },
            { "批量屏幕开关 (息屏/亮屏)", "Toggle screens (on/off)" },
            { "批量截图", "Batch screenshot" },
            { "批量截图保存", "Batch screenshot save" },
            { "批量打开", "Batch Open" },
            { "批量打开整机投屏", "Open mirrors" },
            { "批量操作（预检 + 逐台报告）…", "Batch tasks (pre-check + per-device report)…" },
            { "批量设备操作", "Batch device tasks" },
            { "批量返回", "Batch back" },
            { "批量返回 (Back)", "Batch Back" },
            { "批量返回桌面", "Batch Home" },
            { "批量返回桌面 (Home)", "Batch Home (Launcher)" },
            { "批量预检设备列表", "Batch pre-check device list" },
            { "找不到对应设备", "Matching device not found" },
            { "找到 ", "Found " },
            { "把设备屏幕", "Device screen" },
            { "把设备屏幕\n带到电脑上", "Device screen\non your PC" },
            { "投屏中", "Mirroring" },
            { "投屏工作台", "Mirroring Workbench" },
            { "投屏快捷工具栏", "Mirror Toolbar" },
            { "投屏时保持设备唤醒", "Stay awake while mirroring" },
            { "投屏画面显示手指触点（演示/教学）", "Show touch points on mirror" },
            { "投屏窗口已经关闭。", "Mirror window is closed." },
            { "投屏窗口截图", "Window screenshot" },
            { "投屏窗口置顶", "Always on top" },
            { "投屏音频", "Mirror audio" },
            { "按使用频率排序 · 绿色名称表示窗口正在投屏", "Sorted by usage · Green names are currently mirrored" },
            { "按手机连接方式连接", "Follow Phone Mode" },
            { "按键发送失败：", "Key injection failed: " },
            { "按预检结果勾选目标设备（离线/未授权设备已自动标为不可执行）。系统限制并发数为 2，避免多设备同时操作把 ADB 挤垮；执行中可随时点取消。", "Select target devices below (offline/unauthorized devices are disabled). Concurrency is capped at 2 to avoid overloading ADB; you can cancel anytime." },
            { "推送文件到设备…", "Push files to devices…" },
            { "推送文件到设备（预检确认）", "Push Files (Confirm)" },
            { "推送目标目录", "Target folder" },
            { "推送覆盖同名开关", "Overwrite existing files" },
            { "提示：设备需已开启 ADB TCP 或已完成无线调试授权。", "Tip: Device needs ADB TCP or Wireless debugging authorization." },
            { "提高设备音量", "Volume up (device)" },
            { "插线直连投屏；无线先配对。", "Plug in USB for instant mirroring; pair first for Wi-Fi." },
            { "搜索应用", "Search apps" },
            { "操作失败：", "Operation failed: " },
            { "支持一台或多台设备并发安装（并发上限 2）。安装前请核对勾选的目标设备，装错应用可卸载。", "Supports installing on multiple devices concurrently (max 2). Check target devices before installing." },
            { "收起高级ADB配对按钮", "Collapse advanced ADB pairing button" },
            { "数据线连接中", "USB connected" },
            { "整机导航栏", "Mirror navigation bar" },
            { "整机投屏", "Full Screen" },
            { "整机投屏当前开在无线连接上，是否立即关闭并用 USB 有线重新打开？\n（应用投屏窗口不受影响）", "Whole-screen mirror is on Wi-Fi. Close and reopen over USB?\n(App windows are unaffected.)" },
            { "整机投屏操作失败：", "Mirror operation failed: " },
            { "整机投屏进行中\n窗口已在电脑打开", "Mirror is live\non your PC" },
            { "整机窗口", "Full screen window" },
            { "整机窗口启动失败", "Failed to open mirror window" },
            { "整机窗口已打开", "Mirror window open" },
            { "文件不存在：", "File not found: " },
            { "文件仅允许推送到 /sdcard/ 下的目录（自动拦截 .. 路径穿越）。默认不覆盖远端同名文件，保证安全。", "Files can only be pushed to folders under /sdcard/ (.. blocked). Existing remote files are not overwritten by default." },
            { "文件推送失败：", "Push failed: " },
            { "文件：", "File: " },
            { "旋转设置失败", "Rotation failed" },
            { "无法访问设备截图目录：", "Cannot access screenshot folder: " },
            { "无线调试主页的「IP 地址和端口」（注意：端口通常与配对端口不同！）", "IP address and port on the Wireless debugging main page (usually different from pair port!)" },
            { "无线调试配对（安卓 11+）", "Wireless debugging pair (Android 11+)" },
            { "无线连接中", "Wi-Fi connected" },
            { "无线连接地址", "Wi-Fi address" },
            { "日志内容", "Log content" },
            { "日志文件尚未生成。", "Log file not generated yet." },
            { "日志文件路径", "Log file path" },
            { "日志读取状态", "Log read status" },
            { "显示 {0} / {1}", "Showing {0} / {1}" },
            { "显示主界面", "Show main window" },
            { "显示名称", "Display name" },
            { "显示触摸点", "Show touches" },
            { "更多设置", "More settings" },
            { "更新于 ", "Updated at " },
            { "未命名", "Unnamed" },
            { "未扫到广播设备（可手动填下方三框，或确认手机已开无线调试）。", "No broadcast devices found (fill the three fields manually or enable Wireless debugging on phone)." },
            { "未授权", "Unauthorized" },
            { "未授权设备", "Unauthorized device" },
            { "未收到手机配对回应：请确认手机 App 正显示配对码、与电脑在同一 Wi-Fi，且电脑防火墙允许本软件通信。", "No pairing response from phone — make sure the phone pair dialog is open on the same Wi-Fi and firewall allows LinkMirror." },
            { "未检测到「", "Not detected \"" },
            { "未检测到这台设备在线的 USB 数据线连接。\n\n请先用 USB 线把设备连到电脑并允许 USB 调试。", "No active USB connection for this device.\n\nConnect it with a USB cable and allow USB debugging." },
            { "未检测到连接", "No connection" },
            { "未知", "Unknown" },
            { "未知的控制动作", "Unknown control action" },
            { "未读到设备的 Wi-Fi IP，请先确认设备已连接 Wi-Fi", "Wi-Fi IP not found — make sure the device is connected to Wi-Fi" },
            { "未连接", "Not connected" },
            { "未选择设备", "No device selected" },
            { "本地文件不存在：", "Local file does not exist: " },
            { "查看日志", "View logs" },
            { "核对中…", "Verifying…" },
            { "检查中", "Checking" },
            { "检查完成：已更新列表内设备状态（新网络设备请通过「添加设备」配对后加入）。", "Check complete — statuses updated (add new Wi-Fi devices via Add Device to pair)." },
            { "检查设备状态失败：", "Status check failed: " },
            { "检测 USB 中…", "Detecting USB…" },
            { "检测到 USB，确认切换？", "USB detected — switch now?" },
            { "检测到 {0} 台已连接的 ADB 设备，正在检查…", "Found {0} connected ADB devices — checking…" },
            { "横竖屏", "Orientation" },
            { "正在 adb connect ", "Running adb connect " },
            { "正在为 ", "Preparing for " },
            { "正在准备…", "Preparing…" },
            { "正在加载应用列表", "Loading apps" },
            { "正在向手机发送配对请求（", "Sending pair request to phone (" },
            { "正在打开", "Opening " },
            { "正在执行：0 / {0}（并发上限 {1}）", "Running: 0 / {0} (concurrency cap {1})" },
            { "正在扫描局域网中的 ADB 端口…", "Scanning LAN for ADB ports…" },
            { "正在检查设备状态…", "Checking device status…" },
            { "正在自动扫描局域网（无线调试广播 + 设备发现询问 + ADB 端口探测）…", "Scanning LAN (mDNS, discovery and ADB probe)…" },
            { "正在读取应用列表…", "Reading app list…" },
            { "正在读取日志…", "Reading logs…" },
            { "正在读取设备上的全部应用与图标…", "Loading apps and icons from device…" },
            { "正在通过 adb pair 配对…", "Pairing via adb pair…" },
            { "正在通过电脑软件执行 adb pair 配对（不用命令行）…", "Running adb pair via LinkMirror (no command line)…" },
            { "正在配对…", "Pairing…" },
            { "没有匹配的应用", "No matching apps" },
            { "添加并连接", "Add & Connect" },
            { "添加窗口候选设备列表", "Candidate devices" },
            { "添加设备", "Add Device" },
            { "添加设备 - LinkMirror", "Add Device - LinkMirror" },
            { "点下方场景预设快速填充参数", "Use presets below to fill settings" },
            { "点击图标，直接在电脑上打开应用窗口", "Click an icon to open an app window on PC" },
            { "点选上方手机后，在下方输入配对码即可", "Select a device above, then enter its code below" },
            { "状态", "Status" },
            { "状态刷新完成：{0} 台在线 / 共 {1} 台。", "Status refreshed: {0} online of {1}." },
            { "状态栏", "Status bar" },
            { "电脑播放", "PC" },
            { "画面与音频设置", "Display & Audio" },
            { "画面与音频设置已保存（重新打开对应投屏窗口后生效）。", "Settings saved (reopen affected mirror windows to apply)." },
            { "目标无效", "Invalid target" },
            { "目标目录不能为空。", "Target folder cannot be empty." },
            { "目标目录包含不允许的字符（禁止路径穿越和引号）。", "Target folder contains invalid characters (no .. or quotes)." },
            { "目标目录必须以 /sdcard/ 开头（只允许推送到外部共享存储）。", "Target folder must start with /sdcard/." },
            { "目标目录：", "Target folder: " },
            { "省电阅读", "Power Saver" },
            { "码率 Mbps", "Bitrate" },
            { "确定将「", "Switch \"" },
            { "确认在勾选的 {count} 台设备上安装该 APK 吗？\n文件：", "Install this APK on {count} selected devices?\nFile: " },
            { "确认配对", "Pair" },
            { "确认配对按钮", "Confirm pair button" },
            { "离线", "Offline" },
            { "移除设备", "Remove Device" },
            { "窗口…", " window…" },
            { "窗口已打开。", "Window opened." },
            { "端口不正确，应为 1–65535。", "Invalid port (must be 1–65535)." },
            { "端口范围应为 1-65535", "Port must be between 1 and 65535" },
            { "签名与已安装应用不一致，无法覆盖安装", "Signature mismatch with installed app — cannot update" },
            { "系统配对码（非 App 码）", "System pair code (not App code)" },
            { "结束投屏后恢复主屏界面", "Restore main-screen app on close" },
            { "编码", "Codec" },
            { "编码异常，正在自动恢复画面…", "Encoder error — recovering video…" },
            { "网络设备需配对成功后才能加入列表，请在打开的窗口中完成配对。", "Network devices must pair before joining the list — complete pairing in the opened window." },
            { "置顶", "Pin" },
            { "自动恢复失败，请手动重新打开。", "Auto-recovery failed — please reopen manually." },
            { "自动恢复画面失败：", "Auto-recovery failed: " },
            { "自动打开整机投屏失败：", "Auto-open mirror failed: " },
            { "自动连接", "Auto-connect" },
            { "若配对地址自动填入后又打开新的配对弹窗，软件会自动同步最新配对端口。", "If you open a new pairing dialog on phone, pair port is auto-synced." },
            { "覆盖远端同名文件（默认不勾选则跳过）", "Overwrite existing files (unchecked = skip)" },
            { "视频码率", "Video bitrate" },
            { "视频编码", "Video codec" },
            { "设备", "Device" },
            { "设备 ", "Device " },
            { "设备上线时自动打开整机投屏", "Auto-open mirror when device comes online" },
            { "设备上线自动开整机窗口", "Open on device online" },
            { "设备上线：", "Device online: " },
            { "设备列表", "Device list" },
            { "设备地址", "Device address" },
            { "设备已上线，正在自动打开整机投屏：", "Device online — opening mirror: " },
            { "设备序列号为空", "Device serial is empty" },
            { "设备当前「{0}」，无法打开投屏窗口。\n\n请确认设备已开机、与电脑在同一局域网，并在『刷新』后重试。", "Device is currently {0} and cannot open mirror window.\n\nMake sure it is powered on, on the same LAN, then retry after Refresh." },
            { "设备当前「{0}」，无法读取应用列表。\n\n请确认电脑已连接该设备并已授权。", "Device is currently {0} and app list cannot be read.\n\nMake sure PC is connected and authorized." },
            { "设备当前不在线，无法刷新应用列表。", "Device is offline — cannot refresh app list." },
            { "设备截图保存失败：\n", "Failed to save device screenshot:\n" },
            { "设备截图失败：", "Device screenshot failed: " },
            { "设备截图文件没有生成或为空。", "Screenshot file missing or empty." },
            { "设备播放", "Device audio" },
            { "设备未返回有效 PNG 图像", "Device did not return a valid PNG image" },
            { "设备未配对，需配对后才能通过 Wi-Fi 连接", "Device is unpaired — pair first to connect over Wi-Fi" },
            { "设备请求打开整机投屏：", "Device requested mirror open: " },
            { "设备请求显示整机投屏：", "Device requested mirror focus: " },
            { "设置", "Settings" },
            { "诊断报告已导出：", "Diagnostics exported: " },
            { "诊断报告已导出：\n", "Diagnostics exported:\n" },
            { "该设备尚未完成配对授权，且未连接 USB 数据线。\n\nWi-Fi 无线投屏需要先完成配对。请插数据线使用 USB 直连，或先点左下角「添加设备」完成配对。", "This device is unpaired and no USB cable is connected.\n\nWi-Fi requires pairing. Use USB cable, or pair first via Add Device." },
            { "详细日志模式", "Verbose logging" },
            { "详细日志模式已关闭。", "Verbose logging turned off." },
            { "详细日志模式已开启：诊断信息写入管理器日志。", "Verbose logging enabled — diagnostics written to logs." },
            { "请先添加设备", "Add a device first" },
            { "请先连接 USB 数据线并开启 USB 调试", "Connect USB cable and enable USB debugging first" },
            { "请先选手机", "Select a phone first" },
            { "请先选择一台设备。", "Select a device first." },
            { "请先选择一台设备，再切换连接通道。", "Select a device before switching channel." },
            { "请在「配对码」框填入手机配对弹窗上的 6 位数字。", "Enter the 6 digits from the phone pair dialog." },
            { "请填写 IP:端口（例如 192.168.1.20:37201）", "Enter IP:port (e.g. 192.168.1.20:37201)" },
            { "请填写设备地址。", "Enter device address." },
            { "请至少勾选一台当前可执行的目标设备。", "Select at least one eligible target device." },
            { "请补上配对端口和配对码。", "Please fill in pair port and pair code." },
            { "请输入手机上显示的 6 位数字配对码（6 位数字）。", "Enter the 6-digit pair code shown on the phone." },
            { "请选择或添加设备", "Select or add a device" },
            { "读取中…", "Loading…" },
            { "读取失败", "Load failed" },
            { "读取失败，点击『刷新应用』重试", "Load failed — click Refresh to retry" },
            { "读取应用列表失败：", "Failed to read app list: " },
            { "读取应用列表失败：\n\n", "Failed to read app list:\n\n" },
            { "读取日志失败：", "Failed to read log: " },
            { "贴边把手", "Edge handle" },
            { "贴边隐藏的投屏窗口把手，鼠标移到这里可唤出", "Edge handle — hover here to reveal hidden mirror window" },
            { "输入手机上显示的 6 位配对码：", "Enter the 6-digit code shown on the phone:" },
            { "返回", "Back" },
            { "返回简单配对", "Back to simple" },
            { "还有 {0} 个投屏窗口正在运行。\n退出 ScrcpyPad 会一并关闭它们，继续吗？", "{0} mirror window(s) are still open.\nExiting will close them too. Continue?" },
            { "还没有应用列表，点『刷新应用』读取", "No app list yet — click Refresh to load" },
            { "还没有设备：点「添加设备」扫描并配对；USB 数据线授权后自动显示。", "No devices yet — click Add Device to pair, or plug in USB." },
            { "进程已退出。", "Process exited." },
            { "远端已存在同名文件，已跳过（未覆盖）：", "Remote file exists — skipped: " },
            { "连接地址", "Connect address" },
            { "连接地址格式不正确：", "Invalid connect address: " },
            { "连接地址输入", "Connect address input" },
            { "连接并添加", "Connect & Add" },
            { "连接并添加按钮", "Connect and add button" },
            { "连接异常：", "Connection error: " },
            { "连接设备满 3 分钟后关闭屏幕，电脑照常显示", "Turn off device screen after 3 min while PC stream stays on" },
            { "连接通道", "Mode" },
            { "连接通道 · 未选择设备", "Connection · No device selected" },
            { "退出 LinkMirror", "Exit LinkMirror" },
            { "退出 ScrcpyPad", "Exit LinkMirror" },
            { "退出全屏", "Exit fullscreen" },
            { "选择要安装的 APK 安装包", "Select APK to install" },
            { "选择要推送的文件（可多选）", "Select files to push (multi-select)" },
            { "逐台执行明细（部分失败不会显示为整体成功）", "Per-device results (partial failures not shown as full success)" },
            { "配对一次即可，成功后自动加入列表。", "Pair once — auto-added on success." },
            { "配对地址", "Pair address" },
            { "配对地址与配对码照填「配对弹窗」，连接地址填「无线调试」首页端口。", "Pair address & code from pairing dialog; connect address from Wireless debugging page." },
            { "配对地址已填好，填入配对码后点「连接并添加」。", "Pair address filled — enter code and click Connect & Add." },
            { "配对地址格式不正确或缺少端口（如 192.168.5.100:40791）。请先开启手机配对弹窗或补端口。", "Invalid pair address or missing port (e.g. 192.168.5.100:40791). Open pairing dialog on phone first." },
            { "配对地址格式不正确：", "Invalid pair address: " },
            { "配对地址输入", "Pair address input" },
            { "配对失败（", "Pairing failed (" },
            { "配对失败：", "Pairing failed: " },
            { "配对已成功！但未自动识别到连接端口，请把「无线调试」首页的端口填入下方「连接地址」再点「连接并添加」（会自动跳过重复配对）。", "Paired, but connect port not detected. Enter port from Wireless debugging page below and click Connect & Add again (pairing is skipped)." },
            { "配对已成功！请填写无线调试主页的「IP 地址和端口」（连接端口）。", "Paired! Enter the IP and port (connect port) from Wireless debugging page." },
            { "配对已成功，但连接失败：", "Paired, but connect failed: " },
            { "配对并添加设备", "Pair and add device" },
            { "配对成功", "Paired" },
            { "配对成功自动加入列表。", "Auto-added to list on success." },
            { "配对成功！已加入左侧设备列表，本窗口即将自动关闭。", "Paired! Added to device list — closing window…" },
            { "配对成功！正在加入左侧设备列表…", "Paired! Adding to device list…" },
            { "配对成功：", "Paired: " },
            { "配对状态", "Pair status" },
            { "配对码", "Pair code" },
            { "配对码不正确：请核对手机屏幕上当前显示的 6 位数字", "Wrong pair code — check the 6 digits on the phone" },
            { "配对码大数字", "Pair code display" },
            { "配对码应为 6 位数字", "Pair code must be 6 digits" },
            { "重新扫描", "Rescan" },
            { "重新扫描局域网设备", "Rescan LAN devices" },
            { "重新生成", "New Code" },
            { "重新生成配对码按钮", "Regenerate pair code" },
            { "键盘鼠标可直接操作；点击按钮可关闭整机窗口。", "Keyboard & mouse ready; click to close mirror window." },
            { "防止设备休眠导致连接中断", "Prevent sleep from interrupting mirror" },
            { "降低设备音量", "Volume down (device)" },
            { "需要先配对", "Pairing required" },
            { "需要先配对才能使用 Wi-Fi", "Pairing required for Wi-Fi" },
            { "音量+", "Vol +" },
            { "音量-", "Vol -" },
            { "音频", "Audio" },
            { "预检：勾选要执行的在线设备（灰字项当前不可执行）。", "Pre-check: select online devices (grayed items are unavailable)." },
            { "高帧游戏", "High FPS" },
            { "高清均衡", "HD Balanced" },
            { "高级ADB配对按钮", "Advanced ADB pair button" },
            { "高级画面与控制", "Advanced display & control" },
            { "默认仅由电脑播放投屏音频", "Play mirror audio on PC by default" },
            { "（Wi-Fi 通道已就绪，现在可以拔掉数据线；重开投屏窗口后走无线）", " (Wi-Fi ready — you can unplug USB now; reopen mirror window to use Wi-Fi)" },
            { "（不可执行：", " (unavailable: " },
            { "（仅末尾）", " (tail only)" },
            { "（可直接在下方手填三框）", " (or fill the fields below directly)" },
            { "（已手动取消）", " (cancelled)" },
            { "（手机端剩余可尝试 ", " (phone remaining attempts: " },
            { "（端口待补）", " (port needed)" },
            { "（网络 ADB 与 App 遥控保持可用）", " (network ADB & app remote stay available)" },
            { "（请检查连接端口是否填成了配对端口）", " (check if connect port was set to pair port)" },
            { "）——任意一台手机输入正确的当前配对码即可完成绑定并自动加入列表。", ") — enter the current 6-digit code on any listed phone to pair and auto-add." },
            { "）。\n\n确定将「", ")?\n\nSwitch \"" },
            { "），请在手机上换一个新的配对码后重试。", "). Get a new code on the phone and retry." },
            { "），请稍候…", "), please wait…" },
            { "，正在连接…", " — connecting…" },
        };

        private static readonly string[][] Templates = new string[][]
        {
            new string[] { "^端口 (\\d+) 已开启监听。(?: USB 调试已开。)?$", "Port $1 is listening." },
            new string[] { "^(\\d{1,3}(?:\\.\\d{1,3}){3}) 已连 ADB，需配对后投屏。$", "$1 connected via ADB — pair first." },
            new string[] { "^电脑 (\\d{1,3}(?:\\.\\d{1,3}){3}) 已连 ADB，需配对后投屏。$", "PC $1 connected via ADB — pair first." },
            new string[] { "^正在连接电脑 (\\d{1,3}(?:\\.\\d{1,3}){3})…$", "Connecting to PC $1…" },
            new string[] { "^端口 (\\d+) 未监听，可点「重新开启连接」。$", "Port $1 not listening — tap Restart." },
            new string[] { "^端口 (\\d+) 监听中，等待电脑连接（需配对）。$", "Port $1 listening, waiting for PC (pair needed)." },
            new string[] { "^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)分(\\d+)秒 · 用一次即失效$", "Code valid · Enter on PC · $1m $2s left · one-time" },
            new string[] { "^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)分(\\d+)秒$", "Code valid · Enter on PC · $1m $2s left" },
            new string[] { "^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)秒 · 用一次即失效$", "Code valid · Enter on PC · $1s left · one-time" },
            new string[] { "^配对码有效 · 请在电脑上输入 · 剩余 (\\d+)秒$", "Code valid · Enter on PC · $1s left" },
            new string[] { "^剩余 (\\d+)分(\\d+)秒$", "$1m $2s left" },
            new string[] { "^剩余 (\\d+)秒$", "$1s left" },
            new string[] { "^已配对的电脑（(\\d+)）.*$", "Paired PCs ($1)" },
            new string[] { "^IP (\\S+) · 密钥 (\\S+)$", "IP $1 · key $2" },
            new string[] { "^已开启端口 (\\d+)，等待电脑端自动连接$", "Port $1 opened — waiting for PC" },
            new string[] { "^正在打开(.+)窗口…$", "Opening $1 window…" },
            new string[] { "^状态刷新完成：(\\d+) 台在线 / 共 (\\d+) 台。$", "Status refreshed: $1 online of $2." },
            new string[] { "^已添加设备：(.+)，正在连接…$", "Added device: $1 — connecting…" },
            new string[] { "^有电脑输错了配对码（已拦截 (\\d+)/5 次）$", "Wrong code from a PC (blocked $1/5)" },
            new string[] { "^第 (\\d+) 步 / 共 (\\d+) 步$", "Step $1 of $2" },
            new string[] { "^步骤 (\\d+) / (\\d+)$", "Step $1 of $2" },
            new string[] { "^正在向手机发送配对请求（(\\d+)）.*$", "Sending pair request to phone ($1s)" },
            new string[] { "^未收到电脑端响应：请确认电脑「添加设备」窗口已显示配对码、防火墙放行 UDP (\\d+)$", "No PC response — check Add Device dialog and allow UDP $1" },
            new string[] { "^一次性 · 5 分钟内有效\\n剩余 (\\d+) 秒$", "One-time · Valid 5 min\n$1s left" },
            new string[] { "^一次性 · 5 分钟内有效\\n剩余 (\\d+)秒$", "One-time · Valid 5 min\n$1s left" },
            new string[] { "^低延迟镜像，键鼠直控 · 当前帧率上限 (.+)$", "Low-latency mirror · Max FPS: $1" },
            new string[] { "^(\\d{1,3}(?:\\.\\d{1,3}){3}) 已加密连接。$", "$1 encrypted." },
            new string[] { "^电脑 (\\d{1,3}(?:\\.\\d{1,3}){3}) 已加密连接。$", "PC $1 encrypted." },
            new string[] { "^在线 · (.+)$", "Online · $1" },
            new string[] { "^(\\d+) 个应用$", "$1 apps" },
            new string[] { "^应用列表已更新：(\\d+) 个应用。$", "Loaded $1 apps" },
            new string[] { "^已推送到 (\\d+) 台$", "Pushed to $1" },
        };

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowText(IntPtr hWnd, string lpString);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);

        public static void Init(string savedPref)
        {
            if (!string.IsNullOrEmpty(savedPref))
            {
                IsEnglish = savedPref.ToLowerInvariant() == "en";
                return;
            }
            try
            {
                string lang = CultureInfo.CurrentCulture.Name ?? "";
                IsEnglish = !lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
            catch { IsEnglish = false; }
        }

        public static string T(string s)
        {
            if (!IsEnglish || string.IsNullOrEmpty(s)) return s;
            string direct;
            if (Map.TryGetValue(s, out direct)) return direct;
            for (int i = 0; i < Templates.Length; i++)
            {
                try
                {
                    if (Regex.IsMatch(s, Templates[i][0]))
                        return Regex.Replace(s, Templates[i][0], Templates[i][1]);
                }
                catch { }
            }
            return s;
        }

        public static void StartAutoWatch()
        {
            if (_watchTimer != null) return;
            _watchTimer = new Timer();
            _watchTimer.Interval = 500;
            _watchTimer.Tick += delegate
            {
                try { ApplyAllOpenForms(); } catch { }
            };
            _watchTimer.Start();
        }

        public static void ApplyAllOpenForms()
        {
            FormCollection forms = Application.OpenForms;
            List<Form> snapshot = new List<Form>();
            for (int i = 0; i < forms.Count; i++) if (forms[i] != null) snapshot.Add(forms[i]);
            foreach (Form f in snapshot)
            {
                try { ApplyToTree(f); } catch { }
            }
            ApplyNativeMessageBoxes();
        }

        public static void ApplyToTree(Control root)
        {
            if (root == null) return;
            try { ApplyTextOf(root); } catch { }
            foreach (Control child in root.Controls)
            {
                try { ApplyToTree(child); } catch { }
            }
        }

        private static void ApplyTextOf(Control c)
        {
            // Never touch user input boxes, dropdowns, or item lists.
            if (c is TextBoxBase || c is ComboBox || c is ListBox || c is ListView || c is TreeView || c is DataGridView)
                return;

            string cur = c.Text;
            OrigBox box;
            if (!OrigText.TryGetValue(c, out box))
            {
                box = new OrigBox { Orig = cur ?? "", Last = cur ?? "" };
                OrigText[c] = box;
            }
            else
            {
                if (!string.Equals(cur ?? "", box.Last ?? "", StringComparison.Ordinal))
                    box.Orig = cur ?? "";
            }
            string target = IsEnglish ? T(box.Orig) : box.Orig;
            if (!string.Equals(cur ?? "", target ?? "", StringComparison.Ordinal))
            {
                c.Text = target;
                try { c.Invalidate(); } catch { }
            }
            box.Last = target ?? "";
        }

        private static void ApplyNativeMessageBoxes()
        {
            try
            {
                uint myPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    uint pid;
                    GetWindowThreadProcessId(hWnd, out pid);
                    if (pid != myPid || !IsWindowVisible(hWnd)) return true;
                    StringBuilder cls = new StringBuilder(64);
                    GetClassName(hWnd, cls, 64);
                    if (cls.ToString() == "#32770")
                    {
                        EnumChildWindows(hWnd, delegate(IntPtr ch, IntPtr lp)
                        {
                            StringBuilder ccls = new StringBuilder(64);
                            GetClassName(ch, ccls, 64);
                            string cn = ccls.ToString();
                            if (cn == "Button" || cn == "Static")
                            {
                                StringBuilder sb = new StringBuilder(2048);
                                GetWindowText(ch, sb, 2048);
                                string txt = sb.ToString();
                                string tr = IsEnglish ? T(txt) : txt;
                                if (!string.IsNullOrEmpty(tr) && !tr.Equals(txt, StringComparison.Ordinal))
                                    SetWindowText(ch, tr);
                            }
                            return true;
                        }, IntPtr.Zero);
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
        }
    }
}
