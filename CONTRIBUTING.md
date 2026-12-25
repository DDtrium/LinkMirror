# 参与贡献指南（Contributing Guide）

感谢你愿意为 LinkMirror（连镜）做贡献！无论是第一次提 PR，还是帮忙测试不同品牌手机/平板的兼容性，都非常欢迎。

## 1. 开始之前

- 先搜索一下现有的 [Issues](https://github.com/DDtrium/LinkMirror/issues)，确认没有重复的问题或提议。
- 如果是较大的功能改动或架构调整，**先开一个 Issue 讨论方案**再写代码，避免辛苦写完的 PR 因方向不一致需要大面积返工。
- 请遵守本项目的 [行为准则](CODE_OF_CONDUCT.md)。

## 2. 项目语言与代码风格（重要，先读这一段）

| 部分 | 目录 | 语言与技术栈 | 重要约束 |
| --- | --- | --- | --- |
| Windows 电脑端主程序 | `src/*.cs` | **C#**，.NET Framework 4.8 WinForms | 使用系统自带 `csc.exe` 编译，**语法上限是 C# 5**！不要使用 `$""` 字符串插值、`?.` 空值条件、`nameof` 或 `out var` 内联声明（写法参照现有 `src/` 文件） |
| 平板/手机连接助手 App | `android-connector/java/` | **Java 8**，纯 Android 原生 View（无 Gradle / 无第三方库） | 保持轻量，优先使用平台自带 API；新工具类尽量单独建文件，避免继续无节制膨胀 `MainActivity.java` |
| 投屏运行时与服务端补丁 | `resources/`、`helper/` | 官方 scrcpy 5.1 + Java dex 补丁 | 修改 `scrcpy-server` 时请同步更新 `resources/ScrcpyAudioUid/` 中的 `.patch` 文件与 README |

### 界面风格约定
- 电脑端：延续「云白轻卡片（日间）/ 深海军蓝（夜间）」双主题风格（`Theme.cs`、`ModernControls.cs`），新控件要支持 `NightMode` / `ApplyThemeToControl`。
- 新增按钮请设置明确的 `AccessibleName`（中文功能名），方便自动化测试和无障碍读取。

## 3. 本地构建与测试

详见根目录 `README.md` 的「从源码构建」章节，简版命令：

```bash
# 1. 拉取官方 scrcpy 5.1 并校验 SHA-256（自动下载到 runtime/）
python scripts/fetch_scrcpy.py

# 2. 编译电脑端 LinkMirror.exe
python build.py --scrcpy-dir runtime/scrcpy-5.1

# 3. 编译连接助手 APK（本地无 keystore 时会自动生成本地 debug.jks）
python android-connector/build_app.py
```

### 测试红线：绝不要拿自己的电脑真测试睡眠/关机！
测试局域网指令或 App 电源按钮逻辑时，**务必给测试实例设置环境变量**：

```powershell
# 在隔离数据目录 + 电源空跑（dry-run）模式下启动一个测试实例，不影响正式运行的 LinkMirror
$env:SCRCPYPAD_DATA_DIR = "D:\temp\linkmirror-test-data"
$env:SCRCPYPAD_INSTANCE_SUFFIX = "-test"
$env:SCRCPYPAD_PAIR_PORT = "47923"
$env:SCRCPYPAD_POWER_DRYRUN = "1"
.\build\check\LinkMirror.exe
```

- `SCRCPYPAD_POWER_DRYRUN=1` 会让程序只记录日志，不真正执行睡眠/关机命令。
- `SCRCPYPAD_DATA_DIR` + `SCRCPYPAD_INSTANCE_SUFFIX` + `SCRCPYPAD_PAIR_PORT` 用于在开发机上同时跑一个隔离实例，不污染你正常使用的配置与端口。

### 提交前自检清单
0. `python tests/run_tests.py` 跑通跨语言安全与工具单元测试（纯逻辑测试，不弹窗、不碰真实电源）。CI 也会在每次 PR 自动运行它。
1. `python build.py --scrcpy-dir ...` 编译 0 error（尽量 0 warning）。
2. `python android-connector/build_app.py` 构建成功且 `apksigner verify` 通过。
3. 改动了局域网协议或安全逻辑时，必须同时验证 **PC 与 App 两端**，并确认旧版未签名包被拒绝（如改动协议，需同步更新 `docs/PROTOCOL-SECURITY.md`）。
4. UI 改动需要附上日间/夜间截图（主界面和设置窗口都要检查有没有文字截断、按钮遮挡）。

## 4. 提交信息规范（Conventional Commits）

推荐使用简洁的约定式提交前缀，方便以后自动生成 Release Notes：

- `feat: 增加 USB 有线优先投屏`
- `fix: 修复夜间模式切换后图标间残留竖线`
- `security: 增加局域网配对签名与防重放`
- `docs: 更新无线调试配对说明`
- `refactor: 拆分设备发现服务`
- `test: 补充信封解析边界测试`
- `ci: 调整 Windows 构建工作流`

## 5. Pull Request 流程

1. Fork 仓库到你自己的 GitHub 账号。
2. 新建一个语义清晰的分支，例如 `feat/usb-preferred` 或 `fix/night-seam`（不要直接在 `main` 分支上改）。
3. 小步提交，保持 diff 聚焦，不要把无关格式化混进来。
4. 推送到你的 Fork 后发起 PR，填写 PR 模板中的：改动动机、测试方式与结果、风险点。
5. 等待 GitHub Actions 构建检查通过以及维护者 Code Review。

## 6. 安全红线（违反将无法合并）

- **绝不提交**任何私钥、keystore（`.jks`）、密码、GitHub Token 或真实配对密钥（仓库 `.gitignore` 已拦截常见格式）。
- 不要在日志或诊断报告中打印完整的共享密钥或配对码。
- 不要在没有安全理由的情况下绕过「已配对验证」。确需临时调试时必须在文档中醒目标注风险且默认关闭。
