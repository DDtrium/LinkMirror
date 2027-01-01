# LinkMirror 项目架构与代码体检报告（含安全与对标分析）

> 审查时间：2026-12-24
> 审查范围：Windows 端（`src/` C# WinForms）、安卓连接助手（`android-connector/` Java）、构建与发布链路，以及针对 **QtScrcpy** 与 **scrcpy-gui** 的对标研究。
> 本文旨在诚实回答：「这个项目有哪些可以优化的地方（包括大的架构问题）？局域网安全连接怎么保证？借鉴别人的功能该如何取舍？」
>
> **后续更新说明**：本文是内部 v1.6.0 时期的架构与安全体检快照，用于记录当时的问题分级与整改思路；文中部分版本号、工具入口与按钮名称此后已调整（例如无线调试配对入口已整合进「添加设备」窗口的「手动配对（非 Root）」；App 配对入口已改为顶部连接卡「配对码」按钮），当前使用说明以 README 与 CHANGELOG 为准。

---

## 一、项目当前形态与技术栈事实

很多人第一眼看到仓库里有 Java 和 `.dex` 会以为整个软件是 Java 写的。实际技术分工是：

| 部分 | 语言 / 技术栈 | 运行位置 | 代码规模（体检时） |
| --- | --- | --- | --- |
| 电脑端主程序 `LinkMirror.exe` | **C# 5**（.NET Framework 4.8 WinForms，`csc.exe` 直接编译，无 NuGet） | Windows 10/11 | `src/` 18 个文件，其中 `MainForm.cs` **超过 7,000 行（约 330KB）**，`WindowOverlays.cs` 约 1,300 行，`ModernControls.cs` 约 1,200 行 |
| 连接助手「连镜助手」APK | **Java 8**（纯 Android 原生 View，无 Gradle、无 Kotlin、无第三方库，`javac` + `d8` 直接打包） | 安卓 8.0+ | `MainActivity.java` **约 3,200 行（约 150KB）**，新增独立 `SecureEnvelope.java`、`PairedPcStore.java` |
| 应用枚举辅助工具 | **Java** → `AppCatalog.dex` | 安卓设备 `app_process` 临时进程（不安装 APK） | `helper/AppCatalog.java`（231 行） |
| 投屏核心 `scrcpy-server` 修改版 | **Java**（基于上游 scrcpy 5.1 server） | 安卓设备（由电脑端 `scrcpy.exe` 推送启动） | 补丁见 `resources/ScrcpyAudioUid/scrcpy-5.1-audio-uid.patch` |
| 视频解码/串流/客户端底层 | **C**（官方 scrcpy 5.1 `scrcpy.exe` + FFmpeg + SDL3） | Windows 电脑（独立子进程） | 第三方官方运行时 |

**架构本质**：电脑端采用「**C# 编排器 + 调用独立 `scrcpy.exe` 子进程**」模式。我们不自己解码视频、不自己实现触控协议栈，视频窗口是 scrcpy 进程创建的 SDL 窗口。这个选择让体积保持在约 11MB、稳定性好，也决定了后文讨论“能不能直接借鉴 QtScrcpy 群控/键位映射”时的技术边界。

---

## 二、安全体检：局域网盗用问题（核心关切）

### 2.1 整改前发现了什么（真实代码证据）

1. **P0 高危：局域网任何人可伪造睡眠/关机指令**
   - 电脑端用正则 `SCRCPYPAD_REQUEST v1 seq=(\d+) action=([a-z_]+)` 匹配请求，只检查 `seq` 是否与上次重复，**没有任何身份认证或签名**。
   - 命中 `sleep` 或 `shutdown` 后，电脑会执行 `shutdown.exe /s /t 0 /f`（立即强制关机，无倒计时）或 S3 睡眠。同 Wi-Fi 下的另一台电脑、手机、甚至中毒的 IoT 设备都能伪造回复包触发。
2. **P1 高危：App 端可被伪造状态欺骗**
   - App 的 UDP `47824` 监听循环收到任何来源发来的明文 `SCRCPYPAD_PC_LINKED v1` 就更新 `pcLinkedAt` 显示“已连接”，收到 `PC_STATE`/`ACK` 就更新窗口与执行结果，同样无任何验签。
3. **P1 中高危：重放与伪造响应**
   - 原有 `seq` 只是客户端自增计数，抓包重放或抢先伪造回复（在同一局域网内电脑发 QUERY 到临时端口时，攻击者伪造源 IP 抢答）即可触发动作；设备 ADB 端口状态也可以被假回复改写。
4. **P1 中危：网络 ADB 5555 端口暴露**
   - App Root 模式执行 `setprop service.adb.tcp.port ...; stop adbd; start adbd`，在整个局域网开放 ADB TCP。
   - 安卓原生 ADB 有 RSA 授权弹窗保护（陌生电脑不点“允许”连不上 shell），但风险在于：用户误点「一律允许」、诱导授权、以及长期把 5555 常开暴露给不信任的局域网设备。ADB TCP 本身是明文传输协议。
5. **P1 中危：签名私钥与构建路径卫生**
   - 早期 `debug.jks` 直接放在源码目录，`build.py` 写死开发者本机 `D:\Tools\scrcpy-v5.1`——如果直接开源上传，别人构建失败事小，把个人私钥或路径信息提交进公开历史事大。

### 2.2 本次（v1.6.0）已经落地的整改

- ✅ **配对密钥派生 + 全链路 HMAC-SHA256 签名**：所有 `Q / S / REQUEST / STATE / LINKED / PC_STATE / ACK` 报文一律走 `SCRCPYPAD2` 信封，验证通过才处理。
- ✅ **防重放**：Nonce 缓存（先验 MAC 再写缓存防投毒）+ 时间窗校验 + 内层 `seq` 去重。
- ✅ **密钥不网传**：App 输入一次性 6 位配对码后本地派生 32 字节密钥，通过 `proof` 双向确认持有关系；配对码 5 分钟有效、用一次立即作废、按 IP 限速（每分钟 5 次）与全局失败熔断（12 次作废）。
- ✅ **密钥安全落盘**：电脑端用 Windows DPAPI（CurrentUser）加密后写入 `trusted-devices.json`（单元测试确认磁盘 JSON 中无明文密钥 hex）；App 存私有沙箱目录且 `allowBackup=false`。
- ✅ **失败关闭（Fail-closed）默认**：电脑默认开启「仅允许已配对设备控制」（老配置升级后默认也是 true），App 一旦配对只收已配对电脑签名信封；解除配对立即吊销（单元测试通过）。
- ✅ **防本地端口劫持**：电脑 UDP `47823` 独占绑定。
- ✅ **构建与仓库卫生**：`.gitignore` 排除所有 `.jks`/`.keystore` 和 `tools/`、`dist/`；`build.py` 去除硬编码路径并支持 `--scrcpy-dir`；下载脚本硬编码官方 scrcpy 5.1 SHA-256 校验。
- ✅ **文件与命令注入防护**：新加的 APK 安装/文件推送/`adb pair` 全部使用参数化命令行（不经过 `cmd.exe` 拼 shell），包名正则白名单校验，推送目录限制在 `/sdcard/` 且拒绝 `..` 与引号。

### 2.3 仍然存在的安全边界（没有吹牛逼，开源必须诚实）

| 风险 | 现状与边界说明 | 建议后续措施 |
| --- | --- | --- |
| 报文内容窃听 | 信封做认证不做内容加密，内层 `inner` 在链路上明文可见（改不了） | 可选加 AES-GCM 加密层（密钥派生独立 encKey） |
| 配对窗口内嗅探 | 配对瞬间的 `proof` 可被离线字典暴力比对（但猜出的是已作废的一次性码，且窗口仅 5 分钟） | 未来可升级为 PAKE（如 SPAKE2）彻底消除离线字典；或首次配对引导走 USB 数据线环境 |
| ADB TCP 5555 明文 | 安卓原生 ADB over TCP 的限制，非本项目可控 | Root 模式下可做 **iptables 白名单（仅放行已配对电脑 IP）** 作为可选实验开关；App 端增加“检测到非配对电脑 ADB 连接时提醒/一键关闭网络 ADB” |
| 配对码与电脑绑定体验 | 电脑未开启配对窗口时不生成配对码（保证平时不暴露配对服务面） | 可保持现状（安全默认），UI 上引导清晰即可 |

---

## 三、大的架构问题与代码质量体检（用户关心的“优化空间”）

按优先级从高到低列出，每条给出具体证据和改进思路。**本次遵循“增量模块化、不动稳定投屏内核”原则，只做了低风险抽取，大手术列入路线图。**

### 3.1 P1 性能与卡顿隐患：UI 线程同步起外部进程 + 高频串行轮询
- **证据**：
  - `MainForm.cs` 的 `RefreshStatusesAsync` 在 UI 线程直接调用 `ImportConnectedAdbDevices()`，里面调用 `AdbService.GetDevices()` 起 `adb.exe devices -l`（超时上限 5,000ms），**一旦 ADB 服务端卡住，整个主窗口界面会冻住最多 5 秒**。
  - `PollConnectedAdbDevicesIfDue()` 每 **1.5 秒**触发一次 `ImportConnectedAdbDevices()`（同样在主线程调用，只是有 `_autoWatchBusy` 标志但未覆盖它所在的入口线程同步段）。
  - `AutoWatchTickAsync` 对每台设备串行 `await Task.Run(() => QueryConnectorState(...))`（每台 300ms）再串行 `TcpProbe`（350ms）和 `ProbeEndpoint`（最长 1.6s，内部起多次 `adb connect` / `adb devices` 子进程），多台设备时一轮扫描耗时按设备数线性累加。
  - USB 导入新增的 `ScheduleUsbWlanIpRefresh` 已刻意放到后台 `Task.Run` 并加 20s 缓存与并发锁，避免在 UI 线程起 `adb shell`；这也是后续所有 ADB 调用应遵循的方向。
- **优化方案（建议下一个迭代就做）**：
  1. 把 `RefreshStatusesAsync` 与 `PollConnectedAdbDevicesIfDue` 中的所有 `adb.exe` 调用统一放进 `await Task.Run(...)`，UI 线程只做状态合并与界面刷新。
  2. **ADB 结果快照缓存与合并**：在后台维护单一“设备快照刷新器”（例如每 1.5s 跑一次 `adb devices -l` 并把结果字典分发给各消费方），避免 `ImportConnectedAdbDevices`、`RefreshStatusesAsync` 和 `ProbeSerial` 各跑各的 `adb devices`。
  3. 网络设备的探测**并行化**（`Task.WhenAll` 限制并发 8 路），而不是 `foreach` 串行 await。
  4. 长期可考虑持久 ADB 连接（如 `adb track-devices` 长驻输出监听设备插拔与上下线，替代 1.5s 轮询 `adb devices`），做到**设备秒级上线/下线**（QtScrcpy 和 Android Studio 都用 track-devices 机制）。

### 3.2 P1 巨型 God Class：`MainForm.cs` 与 `MainActivity.java` 职责严重超载
- **证据**：`MainForm.cs` 从早期几千行涨到 7,000+ 行，单个类里同时承担：
  - 自绘 UI 与主题切换、ListView 与图标网格渲染；
  - scrcpy 进程参数拼装、启动、进程退出处理、虚拟屏旋转截图覆盖层联动；
  - ADB 设备发现、自动重连、LAN 扫描；
  - 局域网协议组包/解包与 UDP 发送；
  - 电源动作、全局键盘钩子（Esc 退出全屏、Boss 键）、拖拽文件；
  - 配置文件读写与设置会话回滚。
  `MainActivity.java` 也超过 3,200 行，混杂 Root 命令执行、ADB 引导向导、状态读取 `/proc/net/tcp` 解析、UDP 协议、弹窗绘制、日夜间主题与配对管理。
- **风险**：改一处功能容易碰坏另一处（例如之前删关闭按钮时不小心删掉了相邻的标题 `Controls.Add`），新人想给开源项目提 PR 时**根本不敢动这个文件**。
- **重构方案（低风险切法，分 3 刀切，每刀都能独立编译验证）**：
  1. **第一刀（抽纯逻辑服务，不改 UI 行为）**：把 `MainForm` 中已有的纯辅助逻辑搬到独立文件/静态类（本次已经开了一个好头：`SecureEnvelope.cs`、`UsbDeviceService.cs`、`DeviceToolsService.cs`、`DiagnosticsService.cs`、`ConnectorSecurity.cs` 都是独立类）。下一步继续抽：
     - `Services/AdbClient.cs`（封装带并发限制的 `adb` 调用与参数安全）；
     - `Services/MirrorSessionManager.cs`（`Dictionary<string, ScrcpySession>`、启动/停止/重开/全屏/恢复主屏逻辑，`ScrcpySession` 事件回调通知 UI）；
     - `Services/ConnectorLinkService.cs`（封装 `QueryConnectorState`、请求去重、ACK 重发缓存，与界面彻底解耦，能直接用 NUnit/xUnit 跑单元测试）。
  2. **第二刀（引入接口注入）**：`MainForm` 构造函数接收上述服务实例（或默认构造），UI 只订阅服务事件（如 `event Action<string> StatusChanged`）并 `BeginInvoke` 到 UI 线程更新控件。消灭直接跨类修改 `_config.Devices` 的隐式耦合。
  3. **第三刀（App 模块化）**：把 `MainActivity` 拆成：
     - `RootAdbController`（`enableConnection` / `disconnectConnection` / 状态 `readLiveStatus` 解析）；
     - `PcRemoteClient`（v2 信封收发、请求/ACK 状态机、配对请求，与 UI 无关，可写 Android JUnit 测试）；
     - `ThemePalette` 与自定义 View 帮助类外移，Activity 只保留 View 绑定和生命周期。

### 3.3 P2 状态与并发一致性（配置与共享集合）
- **证据**：`_config` 和 `_config.Devices` 在 UI 线程和多个 `async` 延续/后台回调中被直接读取和修改；`ConfigStore.Save` 虽用了 `.tmp` + `File.Replace` 原子替换（这一点写得很好，赞一下），但 `SaveConfigSafe` 的调用入口很多，两次接近同时的保存可能发生旧值覆盖新值（last-writer-wins）。
- **优化方案**：配置读写收敛到单一 `ConfigStore` 锁内队列（或串行化 `SemaphoreSlim(1,1)`），保存前对内存配置做快照深拷贝；`Devices` 列表的增删改只通过服务层方法执行。

### 3.4 P2 异常吞没与可观测性
- **证据**：代码中存在不少 `catch { }`（例如网络发送失败、截图缓存读写等）。吞掉异常能防止程序崩溃，但出问题时日志里完全看不到线索，对开源项目维护者是噩梦（用户只会说“点了没反应”）。
- **优化方案**：区分“预期内异常”（如 UDP 超时 `SocketError.TimedOut`、窗口已关闭 `ObjectDisposedException`，可静默忽略）与“非预期异常”（`adb` 非零退出、IO 权限错误、协议解析失败），非预期异常统一 `AppLog.Write` 记一行精简上下文（带上操作名和脱敏后的目标标识），严格模式下也绝不把密钥写日志。

### 3.5 P2 测试与可构建性（CI / 可复现）
- **亮点（已具备）**：无第三方 NuGet/Gradle 依赖，`csc` 与 `javac+d8` 脚本轻量；新增的核心安全与工具模块（`SecureEnvelope`、`ConnectorSecurity`、`UsbDeviceService`、`DeviceToolsService`、`DiagnosticsService`）已做成**不依赖 WinForms 的纯类**，本次已经能脱离窗口直接编译成控制台单测跑通（35+ 项断言全绿）。
- **待加强**：
  - 仓库根目录尚无标准单元测试工程目录（如 `tests/` 放 C# 控制台测试脚本或 Python 集成测试脚本）——建议把本次验证用的测试向量、配对/重放/脱敏测试正式整理进 `tests/` 目录并接入 GitHub Actions，让 PR 自动跑测试。
  - `resources/AppCatalog.dex` 与 `resources/ScrcpyAudioUid/scrcpy-server` 是预编译二进制产物——已通过 `helper/AppCatalog.java` + `scripts/build_helper_dex.py` 和 `.patch` 补丁公开源码，后续 CI 可增加“源码重新编译并与预编译对比”检查，提高供应链透明度。

### 3.6 技术栈演进是否值得做（比如换 .NET 8 / 换 Kotlin）？
客观建议：**不必为了追新技术盲目换栈。**
- **电脑端留 .NET Framework 4.8 的理由**：Windows 10/11 原生自带，用户下载 11MB 的 `LinkMirror.exe` 双击即用；若改 `.NET 8` 自包含发布，单文件 exe 会膨胀到 30~80MB，还要改 C# 编译管线（csproj + dotnet SDK）和部署方式。当然它的好处是可以用现代 C# 语法（可空引用类型、异步流）和现代 JSON 库。**建议：等把 `Services/` 层抽干净后，再单独立项评估迁移 `.NET 8`（届时代码已经是模块化的，迁移成本才低）。**
- **App 留 Java 的理由**：包体小（当前 APK 不到 80KB！）、无 Gradle 构建快、作者的 JDK 环境零配置。如果未来要引入 Jetpack 组件或复杂后台协程再考虑 Kotlin + Gradle，目前 Java 8 配合把逻辑拆成独立类完全够用。

---

## 四、对标 QtScrcpy 与 scrcpy-gui：借鉴了什么、为什么没搬什么

我们实际拉取并阅读了 `barry-ran/QtScrcpy`（`dev` 分支）与 `SimonAKing/scrcpy-gui` 的 README、文档与核心服务源码，结论如下：

### 4.1 已借鉴并落地在 v1.6.0 的好设计

| 来源 | 对方的设计亮点 | 我们在 LinkMirror 的落地形式 |
| --- | --- | --- |
| QtScrcpy | USB/Wi-Fi 一键切换（获取 IP → 启动 adbd → 无线连接） | 工具箱「USB 切换为 Wi-Fi 无线」（自动读 Wi-Fi IP、`tcpip`、连接）与「切回 USB 有线」；以及双端自动 USB 识别与优先 |
| QtScrcpy / scrcpy-gui | 设备快捷控制面板（返回/主页/任务/电源/音量/截图） | 投屏窗口内原生集成：底部导航条（整机多任务/主页/返回，应用窗口返回）+ 标题栏图标区（置顶/横竖屏/截图，并补齐音量-、音量+、屏幕开关）；避免主界面堆砌低频按钮 |
| scrcpy-gui | `record-only` / 录制 / `stay-awake` / `turn-screen-off` / `show-touches` 等场景参数 | 设置页第 4 张「高级画面与控制」卡片 4 个原生参数开关 + 3 个一键场景预设 |
| scrcpy-gui | Android 11+ `adb pair` 配对入口，强调配对端口 ≠ 连接端口 | 工具箱「无线调试配对工具」提供 `adb pair` 与连接分步执行（配对端口 ≠ 连接端口提示）；App 手动 ADB 教程同步提示，与 LinkMirror 密钥配对解耦 |
| scrcpy-gui (`batchAutomationService.ts`) | 批量任务**预检冻结计划**、危险项需确认、按类型限制并发（2/3/4/8）、可取消（`AbortController`）、**部分失败不谎报整体成功** | `BatchTaskDialog` 三态窗口（预检勾选设备 → 限流并发 2 + `CancellationToken` 取消 → 逐台成功/失败明细列表），离线/未授权设备明确标为不可执行 |
| scrcpy-gui (`deviceWorkspaceService.ts`) | 远程目录白名单校验、包名校验、文件覆盖策略（`FileConflictPolicy`） | `ValidateRemoteDirectory`（仅 `/sdcard/`、禁 `..` 和引号）、`IsValidPackageName`、推送默认不覆盖同名文件（可选覆盖） |
| scrcpy-gui (`profileTransferService.ts` / `scenes.ts`) | 场景配置预设一键应用、只修改预设管理的字段 | 三个场景预设按钮只更新对应滑杆和开关，不覆盖用户的编码/音频选择 |
| scrcpy-gui (`diagnosticsService.ts`) | 脱敏诊断包（environment/devices/sessions/logs/manifest + 脱敏说明 README） | `DiagnosticsService` 导出同名 zip 结构，脱敏 IPv4、Windows 用户名路径、配对码/proof/mac、USB 序列号，附 README 说明 |
| scrcpy-gui (Boss 键) | `Ctrl+Shift+B` 一键隐藏全部窗口与托盘恢复 | Win32 全局热键 `Ctrl+Shift+B`（`MOD_NOREPEAT`）+ 仅在隐藏期间显示的托盘恢复图标（平时不常驻托盘占位） |

### 4.2 为什么没有照搬它们的招牌功能（技术原因讲透）

1. **QtScrcpy 的“实时鼠标键盘群控”（GroupController）**
   - QtScrcpy 源码 `groupcontroller.cpp` 中，`GroupController` 实现了 `qsc::DeviceObserver`，把 Host 窗口的 `mouseEvent` / `wheelEvent` / `keyEvent` **直接分发给其他已注册的 `IDevice` 对象**（由 QtScrcpy 自己的解码渲染与 control socket 处理）。这要求**软件自身持有每台设备的视频帧尺寸与输入通道**。
   - 我们用的是官方 `scrcpy.exe` 独立进程：触摸事件由 scrcpy 内部的控制通道直接发送给手机，C# 主程序既收不到 scrcpy 窗口内的鼠标坐标，也拿不到它的触控通道。若用 `adb shell input tap` 模拟转发，坐标换算易受画面缩放/黑边影响，延迟在几十到几百毫秒，且**无法支持多点触控（如一边移动方向盘一边压枪）**。
   - **结论**：做“假群控”体验差、误导用户；本次用「批量预检控制」覆盖多设备统一操作需求，并在 README 和报告中明确说明限制。未来若真要做实时群控，需自建 scrcpy 客户端解码与输入转发层（大工程，独立里程碑评估）。

2. **QtScrcpy 的游戏按键映射（`KMT_CLICK` / `KMT_STEER_WHEEL` / 鼠标隐藏视角）**
   - 依赖 QtScrcpy 自己 fork 的 `scrcpy-server` 协议和鼠标锁定/坐标换算。我们内嵌的是官方 scrcpy 5.1 + 音频补丁版，协议栈不兼容；为了键位映射替换 server 会破坏我们核心优势（按应用虚拟屏音频隔离与窗口特性），得不偿失。

3. **scrcpy-gui 的跨平台（Windows/macOS/Linux）与运行环境在线更新**
   - LinkMirror 深度使用了 Windows 原生能力（WinForms、DPAPI 密钥保护、S3 睡眠与 `SeShutdownPrivilege` 权限、Win32 全局热键），定位就是 **Windows 桌面体验最优**。跨平台若要支持，需先抽象 OS 能力接口（密钥存储、电源控制、窗口管理），是长期方向而非本次顺手改。
   - 运行环境自动更新替换 `scrcpy.exe` 风险高（下载中断、文件占用、供应链篡改），本次只提供 CI 云端可复现构建和源码版 `fetch_scrcpy.py` 带官方 SHA-256 校验的安全获取脚本；在线更新留待有签名验证基础设施后做。

---

## 五、后续分阶段优化路线图（建议收藏）

| 阶段 | 目标 | 具体任务 | 预估投入 | 风险 |
| --- | --- | --- | --- | --- |
| **P0（本次已完成）** | 堵住安全漏洞、建库卫生 | 配对加密签名、防重放、DPAPI、私钥不入库、路径去硬编码、审查报告 | 已完成 | 低（增量模块） |
| **P1（下一个 PR 首选）** | 消除卡顿与补齐自动化测试 | 1) 把 `ImportConnectedAdbDevices` 从 UI 线程挪到后台；2) 合并 `adb devices` 快照缓存；3) 把本次验证脚本整理进 `tests/` 并在 CI 里跑纯逻辑单测；4) `catch {}` 分级记录非预期异常 | 2~4 天 | 低 |
| **P2（中期重构）** | 拆解 God Class | 抽 `Services/AdbClient`、`MirrorSessionManager`、`ConnectorLinkService`、`Services/DeviceDiscovery`；配置统一读写锁；App 拆 `PcRemoteClient` 与 `RootAdbController` | 1~2 周（碎片时间） | 中（有 Git 小步提交与真机回归可控） |
| **P3（按需演进）** | 功能进阶 | AES-GCM 报文加密或 PAKE 配对；Root 模式 iptables ADB IP 白名单开关；`adb track-devices` 秒级上线发现；scrcpy 运行时签名验证更新器；评估 .NET 8 迁移 | 视需求而定 | 中~高 |

> 给维护者（也是第一次开源的你）的建议：**不要在刚开源的第一周就做大重写**。先让开源用户用起来、通过 Issue 收集真实场景（不同品牌 USB 驱动、无线调试随机端口、防火墙拦截等），配合 `P1` 的小步快跑修稳定性和测试，比闭门重构几个月更能让项目活下来。
