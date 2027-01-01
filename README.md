<div align="center">

<img src="resources/ScrcpyPad.png" width="96" alt="LinkMirror Logo" />

# LinkMirror（连镜）

**把手机与平板的屏幕和应用窗口，变成电脑上的独立窗口。**

一款基于 [scrcpy 5.1](https://github.com/Genymobile/scrcpy) 的 Windows 多设备投屏工作台，配套安卓「连镜助手」App，支持 USB 有线与 Wi-Fi 无线、按应用独立窗口投屏与局域网加密遥控。

[![License](https://img.shields.io/badge/License-Apache%202.0-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/PC-Windows%2010%2F11-0078D6.svg)](README.md#快速开始)
[![Build](https://github.com/DDtrium/LinkMirror/actions/workflows/build.yml/badge.svg)](https://github.com/DDtrium/LinkMirror/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/DDtrium/LinkMirror.svg)](https://github.com/DDtrium/LinkMirror/releases)

<p><strong>简体中文</strong> | <a href="README_EN.md">English</a></p>

</div>

---

## 为什么做 LinkMirror？

scrcpy 本身非常优秀、低延迟，但官方命令行主要面向“一次连一台设备、投一整块屏”。如果你同时有一台平板和一部手机，并且希望：

- **像打开电脑软件一样单独打开安卓设备上的某个 App**（互相不抢占主屏、各开各的窗口，声音还能只来自这个 App）；
- 插上 USB 数据线就走**低延迟有线投屏**，拔掉线也能顺滑切回 Wi-Fi；
- 在手机或平板上点一下就能让电脑打开/关闭投屏窗口、全屏，或者让电脑安全睡眠/关机；
- 不想担心同一个 Wi-Fi 里的其他人伪造指令乱动你的电脑。

LinkMirror 就是为这些场景设计的。电脑端程序本身**完全不需要 Root**；连接助手 App 支持 **Root 自动模式**（如 SukiSU / Magisk）与**免 Root 的 ADB 手动模式**。

## 界面预览

![日间主工作台](docs/images/pc-main-day.png)

> 支持**日夜间双主题**：电脑端与 App 均提供云白日间与深海军蓝夜间配色（点右上角「夜间模式」一键切换并自动记忆），预览仅展示日间界面。

「连镜助手」App 采用底部三栏导航（**连接 / 遥控 / 设置**），手机端常用操作一屏直达，不用来回长滑：

| 连接页（顶部含「配对码」配对入口） | 遥控页（投屏、音频与电源集中一屏） |
| --- | --- |
| ![App 连接页](docs/images/app-connect-day.png) | ![App 遥控页](docs/images/app-remote-day.png) |

App 端「配对码」弹窗（点连接卡上的「配对码」按钮打开，出示本机 6 位配对码给电脑输入，配对成功后 1 秒自动关闭）：

<div align="center">
<img src="docs/images/app-pair-guide-day.png" width="640" alt="App 配对码弹窗" />
</div>

## 核心功能

### 1. 多形态连接：USB 有线 & Wi-Fi 无线
- **USB 有线自动识别**：安卓设备开启 USB 调试并用数据线连上电脑、确认授权后，自动出现在设备列表并标记「USB 有线」，**无需开启 Wi-Fi 或网络 ADB** 即可投屏。
- **连接通道切换与同步**：工作台「连接通道」栏只显示当前真实通道，点右侧按钮即可在 USB 有线与 Wi-Fi 间切换；已连接后手机 App 与电脑按钮可互相切换并双向同步连接方式，初次连接则依据手机 App 当前选择的连接方式。未配对设备切到 Wi-Fi 时会提示需要先配对。
- **Wi-Fi 两种配网方式**：
  - Root 设备装「连镜助手」App，选 Root 模式即可一键开启网络 ADB；
  - 非 Root 设备支持 **Android 11+ 无线调试配对**（在「添加设备」窗口点「手动配对（非 Root）」填入系统配对码，电脑自动执行 `adb pair` 和 `adb connect`，不用敲终端命令）。

### 2. 按应用独立窗口投屏（本项目的特色）
- 点击应用网格里的图标，在电脑上为该 App 单独开一个虚拟显示窗口（`--new-display`），**不打断设备主屏上正在看的内容**。
- 窗口在后台完成首帧解码后才直接显示出来（`--window-x/y` 屏幕外预启动 + `am start --display` 直达目标虚拟屏），第一眼即是已加载画面，避免黑屏等待。
- 自动记忆每个 App 的横屏偏好；关闭窗口后可选自动切回设备主屏原来的应用（`--no-vd-destroy-content` 保留后台页面）。
- 修改版 `scrcpy-server` 支持**按应用隔离音频**（只把该应用的声音传到电脑，不影响设备其他声音；补丁源码见 [`resources/ScrcpyAudioUid/`](resources/ScrcpyAudioUid/)）。

### 3. 参数与画面控制（场景预设）
- 滑杆调节分辨率上限、帧率上限与视频码率，胶囊下拉选择编码（H.264 / H.265）与音频路由，配合现代细滚动条保持界面干净。
- **一键场景预设**：`高清均衡`、`省电阅读`、`高帧游戏`。
- **实用开关**：
  - **3 分钟后关闭屏幕**：设备投屏连接满 3 分钟后自动关闭手机/平板屏幕省电降温，电脑投屏画面照常显示（每轮连接只自动关屏一次，手动点亮后不会反复强关；使用 `KEYCODE_SLEEP` 只熄屏不误点亮）；
  - 保持唤醒（`--stay-awake`）、显示触摸点（`--show-touches`）。
- 窗口置顶、关闭时销毁应用、关闭时恢复主屏应用等开关。设置窗口采用「预览 → 取消回滚 / 保存写盘」会话机制，取消绝不误写配置。

### 4. 投屏窗口内置工具栏与控制（悬浮侧边栏亮点）

**每扇投屏窗口外侧标配一条圆角竖向悬浮工具栏，不用切回手机找实体键，看着投屏就能直接操作：**

<table>
  <tr>
    <td width="76" align="center" valign="middle"><img src="docs/images/mirror-toolbar.png" width="48" alt="投屏悬浮工具栏实拍" /></td>
    <td valign="middle">
      <b>从上到下功能一览（鼠标悬停有中文提示，日间/夜间外观随主题自动切换）：</b><br/>
      🔊 <b>音量 + / 音量 -</b>：直接调手机或平板的媒体音量，不用按机身按键；<br/>
      ⏻ <b>屏幕开关</b>：<b>只熄灭或点亮手机/平板自身的屏幕</b>，电脑投屏画面不受影响——配合熄屏省电降温边充边投超实用；<br/>
      📌 <b>置顶（始终显示在最上层）</b>：一键让当前投屏窗口压在其他电脑窗口上面，对照操作时不怕被挡住；<br/>
      🔄 <b>切换横屏 / 竖屏</b>：一键切换当前窗口横竖屏方向；<br/>
      📷 <b>投屏窗口截图</b>：一键把当前窗口画面保存成图片；<br/>
      ≡ <b>顶部三横把手</b>：按住它可<b>自由拖动整条工具栏</b>到桌面顺手的位置（自动限制在屏幕工作区内）。<br/>
      <sub>细节体验：工具栏是独立圆角小窗，<b>点击按钮不会抢走投屏窗口的键盘焦点</b>，打字打到一半点音量或置顶也不会断输入。</sub>
    </td>
  </tr>
</table>

- **整机窗口底部导航栏**：整机投屏窗口底部另有 **多任务 / 主页 / 返回** 三个触控导航键，点一下就直达对应系统操作，无需去摸手机。
- **安装 APK / 推送文件**：点工具箱按钮选择文件，或**直接把文件拖进主窗口**。包含目标设备预检确认、覆盖确认与防路径穿越保护（仅允许推送至 `/sdcard/` 下安全目录）。
- **批量操作中心**：批量打开/关闭整机、主页、返回、截图、屏幕开关（工具箱 → 批量操作）。遵循「**先预检 → 限流并发（默认上限 2）→ 支持取消 → 逐台真实结果报告**」原则，离线/未授权设备明确标为不可执行，部分失败绝不显示为全部成功。
  - 说明：由于 LinkMirror 调用独立 `scrcpy.exe` 进程渲染与注入输入，**不提供 QtScrcpy 那种“鼠标键盘实时同步到所有手机”的像素级群控**（原因详见 [`docs/ARCHITECTURE-REVIEW.md`](docs/ARCHITECTURE-REVIEW.md)）。

### 5. 局域网安全连接与「先配对后入列表」（默认开启）
> 早期内部测试协议无身份认证，同局域网设备可伪造电源/投屏指令。**请务必使用最新公开 Release（当前 v1.2）的电脑端与配套 App。**

- **手机出码、电脑输码的配对方式**：在手机/平板 App 顶部连接卡上点 **「配对码」** 按钮手动打开「局域网安全配对」弹窗，出示 **6 位一次性配对码**（5 分钟有效、用一次即失效、连续输错 5 次作废）；在电脑左下角点 **「添加设备」**，在候选列表选中这台手机后在窗口 **②「输入配对码」** 填入这 6 位码点「确认配对」，**配对成功才自动加入左侧设备列表**并自动关窗。已配对的设备选中后不再重复显示输码区；「端口待补」的设备会自动展开手动配对框。
- **USB 直连免配对，Wi-Fi 必须先配对**：**USB 数据线直连且已授权的设备可免配对直接投屏**（插上自动显示为「USB 有线」，未配对时也能以 USB 直连身份在列表中使用）；但**未配对的设备不能通过 Wi-Fi 连接**——点「切到 Wi-Fi」会提示需要先完成配对授权，拔掉 USB 且始终未配对的设备会自动移出列表。
- 配对协议（`PAIR2`）下，双方各自用多轮 SHA-256 从 6 位配对码与随机盐派生出同一把 **32 字节共享密钥**（**密钥本身从不在网络上发送**，通过 HMAC-SHA256 proof 双向确认派生一致）。
- 之后所有投屏/电源指令、状态同步与回执全部带 **HMAC-SHA256 签名、时间戳和随机数（Nonce）防重放**；电脑端密钥以 **Windows DPAPI** 加密保存在本机，App 端密钥保存在应用私有沙箱目录。
- **Root 内核防火墙白名单（`iptables LM_GUARD`）**：有 Root 权限的设备配对成功后，会自动把已配对电脑的局域网 IP 写入内核防火墙白名单链 `LM_GUARD`（挂在 `INPUT` 链最前，放行已配对电脑 IP 访问 5555，其余局域网来源一律 `DROP`），把陌生主机的网络层探测也挡在外面；解除配对时同步清空白名单。
- **安全锁强制常开与双端同步解绑**：电脑只接受已配对设备的加密签名遥控指令（未配对明文控制一律拒绝）。左栏提供 **「添加设备」与「删除设备」** 两个按钮：选中设备点「删除设备」（或右键菜单移除）时，电脑先向 App 发送加密解绑通知再删除本机 DPAPI 密钥；反过来在 App 点「断开并解除配对」时，App 清除本机配对密钥与防火墙白名单、Root 下关闭 5555 与系统无线调试端口，并向电脑发送预签名的解绑通知包，电脑验签后**同步删除对应密钥并把设备移出列表**，两端不会出现单边残留。此外，电脑端局域网扫描只做 TCP 端口探测，**不会对未配对设备自动执行 `adb connect`**；在电脑端删除设备时电脑会立即 `adb disconnect` 断开底层 ADB，手机端若已无其它已配对电脑且具备 Root 权限，会自动关闭网络 ADB（5555）并重启 adbd 踢掉残留连接。

### 6. 效率与桌面友好小功能
- **手机 App 遥控页切换投屏音频**：在「连镜助手」遥控页可直接切换「仅电脑 / 仅设备 / 两边同时」三档音频输出，走加密配对链路同步到电脑端、自动写盘并**自动重开已打开的投屏窗口立即生效**（与电脑端「画面与音频设置」共用同一设置），在电脑端「画面与音频设置」改音频也会主动同步到 App 卡片，双向保持一致；失败/超时自动回滚。
- **系统托盘常驻图标与关闭到托盘可选**：软件运行期间右下角系统托盘常驻图标（单击恢复主界面，右键可退出）。「设置 → 高级画面与控制」中的「关闭窗口时最小化到托盘」开关决定点 × 是收进托盘后台继续运行（已开投屏不中断）还是直接退出程序。
- **应用列表亚秒级增量刷新**：常驻本地管道会话按需拉取应用元数据，本地复用未变化图标，列表未变时原地平滑更新，首次冷启动后刷新在亚秒级完成。
- **Boss 键**：按 `Ctrl+Shift+B` 一键隐藏全部投屏窗口并收起主窗口（再次按快捷键或点任务栏托盘图标立即恢复）。
- **脱敏诊断报告导出**：在「查看日志 → 导出诊断报告」一键生成 zip 包，自动打码局域网 IP、Windows 用户名、USB 序列号与配对密钥字段，方便提交 GitHub Issue。
- **日夜间双主题**：主界面、设置页、配对窗口与 App 均支持云白日间 / 深海军蓝夜间配色，并联动 Windows 标题栏。
- **中英文界面一键切换**：电脑端右上角「夜间模式」旁有 **`EN` / `中`** 按钮，手机 App 右上角「夜间模式」旁同样内置切换胶囊。点一下**立即切换简体中文 / English 界面、无需重启**，主界面、配对弹窗、侧边悬浮工具栏提示与常用 Toast/确认弹窗同步切换。首次默认跟随系统语言（中文系统默认中文、英文系统默认英文），手动选择后自动记忆。

## 快速开始

### 环境要求
- **电脑**：Windows 10 / 11（64 位）。系统自带 **.NET Framework 4.8** 即可直接运行，无需安装额外运行库；内置官方 scrcpy 5.1 与 adb（首次启动自动解压到本机数据目录）。
- **安卓设备**：
  - 仅用电脑端投屏（不装连接助手）：设备支持 scrcpy 5.1 所需系统版本（Android 5.0+；音频转发需 Android 10+），开启 USB 调试并完成 RSA 授权即可。
  - 安装「连镜助手」App：需 **Android 8.0（API 26）及以上**。

### 普通用户下载（推荐）
从 [GitHub Releases](https://github.com/DDtrium/LinkMirror/releases) 下载：
- **`LinkMirror-win-x64-v1.2.zip`**（内含 `LinkMirror.exe`、`LinkMirror.exe.sha256` 及空的便携目录 `ScrcpyManager-data/`）：解压后双击 `LinkMirror.exe` 即可使用，配置和运行时缓存在同级的 `ScrcpyManager-data/` 目录（便携运行，不写注册表）。也可通过同级 `SHA256SUMS.txt` 或包内 `.sha256` 校验文件完整性。
- **`LinkMirrorConnector-v1.2.apk`**（可选）：装到需要远程控制电脑或一键开启网络 ADB 的手机/平板上。

> 首次运行 Windows 可能提示 SmartScreen（未购买商业代码签名证书所致），确认文件来自本仓库 Release 并核对 `SHA256SUMS.txt` 哈希后，点击「更多信息 → 仍要运行」。安装第三方 App 时安卓系统可能提示“未知来源应用”，请确认 APK 来自本仓库。

## 第一次上手流程

### 方式 A：USB 有线（最简单，低延迟）
1. 在设备的「设置 → 关于手机」连续点击版本号开启开发者选项，打开「USB 调试」。
2. 用数据线连到电脑，在设备弹出的「允许 USB 调试吗？」窗口点「允许」。
3. LinkMirror 左栏自动出现该设备并标为 `USB 有线`。点「开始整机投屏」或应用网格图标即可投屏。

### 方式 B：Wi-Fi 无线（通过「连镜助手」App）
1. 安卓设备（手机/平板）安装 `LinkMirrorConnector-v1.2.apk` 并打开「连镜助手」，选择：
   - **Root 模式（自动）**：授权 Root 后自动开启网络 ADB（开启时不会自动弹窗打扰；未配对时也不会自动建立 ADB 连接）。
   - **ADB 模式（手动，无需 Root）**：按 App 内引导开启系统的「无线调试」；如果只需系统 ADB 配对，也可在电脑「添加设备」窗口点 **「手动配对（非 Root）」** 按提示填系统配对码配对。
2. 在手机顶部蓝色连接卡上点 **「配对码」** 按钮，打开「局域网安全配对」窗口，查看大号 **6 位配对码**（5 分钟内有效）。
3. 电脑端点左下角 **「添加设备」**，在候选列表里**点击选中这台手机**，下方窗口②会出现 6 位码输入框，**填入手机上的配对码点「确认配对」**。
4. 配对成功后电脑自动关闭添加窗口并把手机加入左侧列表，手机弹窗也会自动关闭。之后在电脑工作台点「开始整机投屏」或应用图标即可通过 Wi-Fi 投屏；手机 App「遥控」页的「整机投屏」「全屏」「电脑睡眠 / 关机」等指令也会走加密配对链路直达电脑。

## 快捷键（scrcpy 投屏窗口获得焦点时生效）

| 功能 | 快捷键 |
| --- | --- |
| 切换全屏 | `MOD` + `f`（默认 `MOD` 为左 `Alt`，按电脑系统习惯） |
| 返回 / 主页 / 最近任务 | `MOD` + `b` / `MOD` + `h` / `MOD` + `s` |
| 熄屏保持投屏 / 亮屏 | `MOD` + `o` / `MOD` + `Shift` + `o` |
| 电源键 | `MOD` + `p` |
| 音量 + / - | `MOD` + `↑` / `MOD` + `↓` |
| 粘贴电脑剪贴板 | `MOD` + `v` |
| 退出投屏窗口 | `MOD` + `q` 或直接关闭窗口 |

| LinkMirror 主程序快捷键（全局有效，无需窗口聚焦） | 作用 |
| --- | --- |
| `Ctrl` + `Shift` + `B` | Boss 键：一键隐藏 / 恢复所有投屏窗口与主窗口 |

## 数据存放位置（升级保留说明）
- **默认便携位置**：如果 `LinkMirror.exe` 同级存在 `ScrcpyManager-data` 文件夹（首发 zip 已附带空目录），配置、配对密钥库（DPAPI 加密）、日志、截图、录屏全部保存在该文件夹内，方便 U 盘/移动硬盘带着走。
- **标准位置**：否则保存在 `%APPDATA%\ScrcpyManager`（配置与 DPAPI 加密的信任密钥）与 `%LOCALAPPDATA%\ScrcpyManager`（运行日志与自解压运行时）。
- **安全边界**：Windows DPAPI 加密与当前 Windows 用户账户绑定——把 `trusted-devices.json` 拷到另一台电脑或另一个 Windows 账户下无法解密，这是正常设计。

## 从源码构建

本项目**刻意不依赖 Visual Studio 大型安装**，直接用 Windows 自带的 .NET 编译器与 Android 命令行工具链即可一键构建。

### 需要的工具
1. **Windows 10/11**（自带 .NET Framework 4.8 的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）。
2. **Python 3.10+**（仅标准库，无需 `pip install`）。
3. **官方 scrcpy 5.1 Windows x64 包**：运行脚本自动下载并强制校验官方 SHA-256：
   ```bash
   python scripts/fetch_scrcpy.py
   ```
   或者手动从 [scrcpy v5.1 Release](https://github.com/Genymobile/scrcpy/releases/tag/v5.1) 下载 `scrcpy-win64-v5.1.zip` 自行解压。
4. **编译连接助手 APK 额外需要**：
   - **JDK 17**（设置 `JAVA_HOME` 环境变量）；
   - **Android SDK**：包含 `platforms;android-36` 与 `build-tools;36.0.0`（可设 `ANDROID_SDK_ROOT` / `ANDROID_HOME`，或用 `--sdk` 参数指定）。SDK 体积较大，**不放进 Git 仓库**。

### 一键构建命令
```bash
# 先跑跨语言安全与工具单元测试（Python + C#，有 JDK 时同时跑 Java 向量校验）
python tests/run_tests.py

# 构建电脑端（输出 dist/LinkMirror.exe，自动设置 Medium 完整性标签以便电源接口可用）
# fetch_scrcpy.py 默认解压目录为 runtime/scrcpy-5.1；手动解压路径请换成你的实际目录
python build.py --scrcpy-dir runtime/scrcpy-5.1

# 仅编译检查不覆盖 dist/：
python build.py --scrcpy-dir <路径> --check

# 构建连接助手 APK（输出 dist/LinkMirrorConnector.apk）
python android-connector/build_app.py --sdk "C:\Android\android-sdk"
```

### APK 签名说明（开源安全重要提示）
- 仓库**不包含任何签名私钥**（`.gitignore` 已排除所有 `.jks` / `.keystore`）。
- 本地首次运行 `build_app.py` 时，如果不存在 `android-connector/signing/debug.jks`，会自动用 `keytool` 生成一把仅供你自己本地测试的 debug 证书（密码 `android`，不会被提交到 Git）。**从源码自己构建的 debug 版与你从 Release 下载的正式版签名不同，覆盖安装前需要先卸载旧包**。
- 如果你要发布自己的正式版 Release，请用 `keytool` 生成自己的私有 keystore 并**妥善备份**（丢失后永远无法以同一签名覆盖升级），构建时传入：
  ```bash
  python android-connector/build_app.py --sdk "C:\Android\android-sdk" \
    --keystore "D:\keys\my-release.jks" --ks-pass "<密码>" --key-alias "<别名>"
  ```

### 应用列表辅助 dex（`AppCatalog.dex`）
`resources/AppCatalog.dex` 是由 [`helper/AppCatalog.java`](helper/AppCatalog.java) 编译而来、通过 `app_process` 在设备上临时运行的只读辅助程序（源码开源，仓库附带预编译产物方便直接构建）。如需从源码重新生成：
```bash
python scripts/build_helper_dex.py --sdk "C:\Android\android-sdk"
```
修改版 `scrcpy-server` 的补丁源码与重编译说明位于 [`resources/ScrcpyAudioUid/README.md`](resources/ScrcpyAudioUid/README.md)。

## 项目目录结构

```text
LinkMirror/
├── build.py                     # 电脑端一键构建脚本（csc 单文件 + 内嵌运行时 zip）
├── src/                         # 电脑端 C# (.NET Framework 4.8 WinForms) 源码
│   ├── MainForm.cs              # 主窗口与核心业务编排
│   ├── ModernControls.cs        # 自绘圆角卡片/按钮/开关/滑杆/下拉/胶囊滚动条控件
│   ├── Models.cs                # 配置模型、VideoSettings 与 JSON 持久化
│   ├── AdbService.cs            # ADB 设备发现与连接探测
│   ├── SecureEnvelope.cs        # 纯密码学信封封装/HMAC/派生/Nonce 缓存（与 Java 端字节一致）
│   ├── ConnectorSecurity.cs     # 配对码、DPAPI 信任密钥库、UDP 配对监听与信封验签
│   ├── AddPairDeviceDialog.cs   # 「添加设备」配对向导（手机出码电脑输码，先配对后用 Wi-Fi）
│   ├── UsbDeviceService.cs      # USB 串口识别与展示辅助
│   ├── DeviceToolsService.cs    # 快捷控制、截图校验、APK 安装/文件推送、adb pair
│   ├── DeviceToolboxDialogs.cs  # 批量任务三态预检/执行/报告对话框
│   ├── DiagnosticsService.cs    # 脱敏诊断 zip 导出
│   ├── AppCatalogService.cs     # 设备应用列表与图标拉取缓存
│   ├── WindowOverlays.cs        # 投屏窗口覆盖层（标题栏图标/旋转/截图/快捷栏）
│   ├── Dialogs.cs               # 添加设备（含无线配对）与日志窗口
│   └── DataPaths.cs             # 便携与标准数据目录解析
├── android-connector/           # 安卓「连镜助手」Java 源码与构建脚本
│   ├── java/com/scrcpypad/connector/
│   │   ├── MainActivity.java    # App 主界面与 Root/ADB、USB、配对、v2 加密通信逻辑
│   │   ├── SecureEnvelope.java  # 与 C# 端字节级一致的信封与密码学实现
│   │   ├── PairedPcStore.java   # App 私有目录的已配对电脑密钥存储
│   │   ├── ModeSyncReceiver.java # USB adb shell 专用连接模式同步桥（受签名级 DUMP 权限保护，不走局域网）
│   │   └── UsbNetworkTruth.java # USB 物理连接与局域网电脑连接真实状态判定（纯逻辑可单测）
│   └── build_app.py             # 无 Gradle 的 aapt2 + javac + d8 + apksigner 构建脚本
├── helper/AppCatalog.java       # 跑在安卓 app_process 中的应用枚举辅助源码
├── resources/                   # 图标、预编译 AppCatalog.dex、scrcpy-server 补丁
├── scripts/                     # fetch_scrcpy.py（下载+SHA256校验）、build_helper_dex.py
├── tests/                       # 跨语言安全与工具单元测试（run_tests.py 一键运行）
├── docs/                        # 架构审查、协议安全文档与界面截图
└── .github/                     # CI 构建工作流、Issue / PR 模板
```

## 架构现状与演进路线
- 当前电脑端采用 **C# WinForms 编排 + 独立 `scrcpy.exe` 子进程** 的务实架构：体积小、依赖少、完全复用上游 scrcpy 的视频解码与低延迟输入能力，不需要自己维护解码器与渲染器。
- 局域网遥控信道采用「一问一答捎带指令 + 推送回执」模型（UDP `47824` / 配对监听 `47823`），信封层与内层业务报文解耦（详见 [`docs/PROTOCOL-SECURITY.md`](docs/PROTOCOL-SECURITY.md)）。
- 我们也清醒地认识到单文件 `MainForm.cs` 与 `MainActivity.java` 偏大、ADB 子进程调用频率偏高等问题，并在 [`docs/ARCHITECTURE-REVIEW.md`](docs/ARCHITECTURE-REVIEW.md) 中给出了诚实的问题分级与分阶段重构路线图（欢迎有架构经验的朋友参与讨论！）。

## 常见问题（FAQ）

- **Q：插上 USB 线后设备列表没出现 `USB 有线`？**
  先确认数据线支持数据传输（有些充电线只能充电），并在手机/平板上开启了「USB 调试」且点了「允许这台电脑调试」。在终端运行 `adb devices -l` 若显示 `unauthorized`，说明手机还在等你点授权弹窗。
- **Q：配对码输入后提示“配对码已失效 / 已锁定”？**
  配对码 5 分钟过期、**配对成功一次即失效**，连续输错 5 次也会作废。给手机换新码时，在 App 顶部连接卡点 **「配对码」** 打开弹窗，点 **「换一个新的配对码」** 就会生成一个新的 6 位配对码；配第二台电脑时同样出示一个新码即可。
- **Q：连上了同一 Wi-Fi，但 App 搜不到电脑 IP / 配对超时？**
  部分路由器开启了「AP 隔离 / 客户端隔离」，会拦截设备之间的广播包。配对时由电脑主动向手机发包。若电脑搜不到手机或配对超时，请确认手机与电脑连在**同一局域网**、路由器未开启「AP 隔离 / 客户端隔离」，并允许 Windows 防火墙放行 LinkMirror 通过专用网络；如果列表只识别到手机 IP 没识别到端口，选中后会自动展开手动配对框供你补填端口。
- **Q：App 点「USB 有线投屏」提示“电脑端未检测到数据线连接”？**
  说明这条指令已经通过加密通道送达电脑，但电脑上的 `adb devices` 没有发现该设备的 USB 串口。请检查数据线、USB 调试授权，以及设备是否只开启了「无线调试」而未开启「USB 调试」。
- **Q：会不会被别人通过公网控制电脑？**
  LinkMirror 不开放任何公网端口转发，仅监听局域网 UDP。请勿将电脑的 47823/47824 或安卓设备的 ADB 端口映射到公网路由器上。

## 参与贡献与社区
- **报告 Bug**：欢迎提交 Issue，最好附上「导出诊断报告」生成的脱敏 zip 文件，能帮我们省去大量来回追问的时间。
- **提交代码**：请先阅读 [`CONTRIBUTING.md`](CONTRIBUTING.md)（尤其是 **C# 5 语法约束** 和电源测试 Dry-run 规范），以及 [`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md)。
- **安全漏洞**：请按照 [`SECURITY.md`](SECURITY.md) 通过 GitHub Security Advisories 私下报告，不要在公开 Issue 贴攻击 PoC。

## 许可证与致谢

本项目采用 **[Apache License 2.0](LICENSE)** 开源许可证（与上游 scrcpy 许可证一致，便于合规分发内嵌运行时与补丁服务端）。完整第三方组件归属见 [`NOTICE`](NOTICE) 与 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)。

- 核心投屏能力来自 **[scrcpy](https://github.com/Genymobile/scrcpy)**（作者 Romain Vimont 与 Genymobile，Apache-2.0）。本项目修改了其 `scrcpy-server` 部分逻辑用于应用虚拟屏音频路由，修改补丁已随源码公开。
- 部分业务交互设计受到 **[QtScrcpy](https://github.com/barry-ran/QtScrcpy)** 与 **[Scrcpy GUI](https://github.com/SimonAKing/scrcpy-gui)** 的启发（代码为独立实现），在此一并致谢。

如果这个工具对你有帮助，欢迎点一个 **Star** ⭐，或者把它分享给你也在用平板/手机当电脑副屏的朋友！
