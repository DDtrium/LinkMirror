# 第一个开源项目完全指南：把 LinkMirror 推上 GitHub 并发布 v1.0

> 写给作者（`@DDtrium`）的专属实战手册。你目前本地 Git 库已经准备好，但**没有任何远程仓库、也没有 push 任何代码**——后面的每一步都可以由你亲手按下来，理解每一步在做什么。
>
> **后续更新说明**：本文是 2026-12-26 v1.0 首次公开发布时的操作指南与历史记录，文中涉及的 v1.0 版本号、tag、Release 标题与下载文件名均为当时状态；项目当前已迭代至 v1.2，最新下载与使用说明请以根目录 README 和 GitHub Releases 页面为准。

---

## 第 0 步：理解已经为你准备好的“安全底线”

在推送前，先了解哪些东西**故意不进 Git 仓库**（已被根目录 `.gitignore` 拦截）：

| 本地路径 | 为什么不上传 Git | 本地文件还在吗？ |
| --- | --- | --- |
| `android-connector/signing/debug.jks` | **签名私钥**！公开后别人能签发冒名顶替你的 App | ✅ 原样保留（所以你现在覆盖安装依然保留 Root 授权） |
| `tools/`（约 384MB Android SDK） | 第三方工具链体积巨大，应让使用者用官方 SDK 或 CI 安装 | ✅ 保留在本地，随时能编译 |
| `build/`、`dist/` | 编译产物与测试临时文件。二进制应走 **GitHub Releases** 分发，不该堆进 Git 历史（否则仓库越 clone 越慢） | 测试期保留，`build/` 收尾清理 |
| `design-preview/` | 早期 UI 方案草稿和设计预览文件 | ✅ 本地保留（按你的习惯，交付预览不删） |
| `docs/archive/development-history.md` | 早期 130KB 内部调试流水账（含内网 IP、试错过程），不适合公开仓库门面 | ✅ 本地完整归档，未删一字 |

**记住一条 Git 铁律**：如果敏感文件已经 commit 进去，事后加进 `.gitignore` 是**没用的**（它只会不再跟踪新改动，历史里那份还在）。所以我们在第一次 commit 前就用 `.gitignore` 拦住它们——这是最安全的状态。

---

## 第 1 步：检查本机 Git 配置与 gh 登录状态（已为你核实）

- 本仓库的本地 Git 署名已设为：
  - `user.name = DDtrium`
  - `user.email = 189199417+DDtrium@users.noreply.github.com`
  - 只写在 `D:\DeepSeek\scrcpy-manager\.git\config`，**你电脑的全局 Git 配置仍然是空的、未被改动**。
- 本机已安装的 **GitHub CLI（`gh`）** 登录令牌属于 **`DDtrium`（ID `189199417`）**。
  - 小知识：你之前把 GitHub 用户名从 `jackdeng-dot` 改成了 `DDtrium`，所以 `gh auth status` 打印出来的缓存旧用户名可能还显示 `jackdeng-dot`，但 API 验证 `gh api user` 返回的就是 `DDtrium`（也可以用 `gh auth refresh -h github.com` 刷新本地缓存显示）。

---

## 第 2 步：在 GitHub 上创建远程空仓库（最关键的一步，别勾错选项！）

### 方式 A：网页创建（推荐给第一次用的人，看得见摸得着）
1. 浏览器打开 `https://github.com/new`（右上角 `+` → `New repository`）。
2. 填写：
   - **Owner**：选 `DDtrium`
   - **Repository name**：填 **`LinkMirror`**
   - **Description**：填 `Android 投屏工作台：USB/Wi-Fi 有线无线双模，按应用独立窗口投屏，支持平板/手机远程协同与局域网加密配对（基于 scrcpy 5.1）`
   - **Public / Private**：第一次开源选 **Public**。
3. **⚠️ 最最重要的避坑点**：下面的 **Add a README**、**Add .gitignore**、**Choose a license** 三个选项**一个都不要勾，保持默认空白（None）**！
   - 为什么？因为你本地已经做好了 README、.gitignore 和 LICENSE。如果 GitHub 网页端也自动生成一份，远程仓库和本地仓库就会有**两条互不相同的提交历史（unrelated histories）**，第一次 `git push` 会直接报错 `non-fast-forward / rejected`！让远程仓库保持**完全空白**，第一次推送最丝滑。
4. 点绿色按钮 **Create repository**。

### 方式 B：命令行创建（你熟悉之后会更喜欢这种）
也可以在本地仓库目录直接运行（二选一即可，别重复做）：
```powershell
gh repo create DDtrium/LinkMirror --public --description "Android 投屏工作台（scrcpy 5.1）：按应用独立窗口 + USB/Wi-Fi + 局域网安全配对"
```
这条命令只创建远程空仓库，不会自动推代码。

---

## 第 3 步：关联远程地址并推送（`push`）

确认你在本地 `D:\DeepSeek\scrcpy-manager` 目录，且本地首发提交与 `v1.0` tag 已就绪（可用 `git log --oneline` 和 `git tag` 确认）。在 PowerShell 里执行：

```powershell
# 1. 关联远程仓库地址（起个别名叫 origin）
git remote add origin https://github.com/DDtrium/LinkMirror.git

# 2. 确认远程地址写对了（应显示 https://github.com/DDtrium/LinkMirror.git）
git remote -v

# 3. 推送 main 分支，并设置上游跟踪（以后直接敲 git push 就行）
git push -u origin main
```

**可能会遇到的 3 个小状况及解决办法**：
1. **弹出 GitHub 登录窗口**：Windows 自带的 Git Credential Manager 会弹窗让你登录，选择用浏览器授权登录 **`DDtrium`** 账号即可。以后 push 会自动记住凭据。
2. **推送 `.github/workflows/build.yml` 时报错 `refusing to allow ... without workflow scope`**：
   - GitHub 的安全规定：修改 GitHub Actions 工作流文件，需要账号授权里有 `workflow` 权限。
   - 解决：在终端运行一次 `gh auth refresh -h github.com -s workflow`，按提示在浏览器里点同意；然后再重新 `git push` 即可。
3. **万一报 `rejected ... non-fast-forward`**：
   - 十有八九是第 2 步在网页上勾了 README 或 LICENSE。因为是**全新空项目还没有协作记录**，最干净的做法是删掉远程仓库重新建一个**完全空白**的仓库再 push（不要去 force push 强推覆盖，养成不滥用 `git push -f` 的好习惯）。

推送成功后刷新浏览器 `https://github.com/DDtrium/LinkMirror`，你会看到自己的第一个公开仓库上线了！🎉

---

## 第 4 步：把仓库门面装饰得像成熟项目（5 分钟完成）

打开仓库网页，做下面几件小事，访客第一印象会非常好：

1. **右上角 About 栏**（点齿轮图标 ⚙️）：
   - **Description**：粘贴一句简短介绍（中英文都可以，英文更容易被国际搜索搜到，例如：`Multi-device Android screen mirroring workbench for Windows — independent app windows, USB/Wi-Fi, secure LAN companion control (scrcpy 5.1)`）。
   - **Topics（标签）**：加这几个：
     `scrcpy` `android` `screen-mirroring` `windows` `winforms` `adb` `usb` `wireless-adb` `tablet` `companion-app`
     （Topics 是别人在 GitHub 搜同类工具时找到你的主要入口！）
   - 勾选 **Releases** 显示。
2. **开启 Discussions（讨论区）**（可选但很推荐）：
   - 进入 `Settings` → `General` → `Features` → 勾选 **Discussions**。
   - 好处：新手不会提 Issue 时经常把“怎么装/怎么用”发到 Bug 区，有了 Discussions 就可以让大家把问答放到讨论区，保持 Issues 干净聚焦在 Bug 和正式需求上。
3. **开启私密漏洞报告功能**（配合我们写好的 `SECURITY.md`）：
   - 进入 `Settings` → `Code security`（或 `Code security and analysis`）→ 找到 **Private vulnerability reporting** → 点 **Enable**。
   - 开启后 `SECURITY.md` 里写的 `https://github.com/DDtrium/LinkMirror/security/advisories/new` 链接就能真正接收别人私下提交的安全报告。
4. **Actions 权限确认**：仓库里我们附带了 `.github/workflows/build.yml`。第一次推送后去仓库的 **Actions** 标签页看一眼，如果 GitHub 提示需要授权运行工作流，点一次允许即可。首次跑成功后 README 顶部的 `Build` 徽章就会变绿（`passing`）。

---

## 第 5 步：发布你的第一个 GitHub Release（让别人能一键下载 exe 和 APK）

**为什么不能直接让大家去仓库里下载 `LinkMirror.exe`？**
1. Git 是源码版本管理工具，把 11MB 的 exe 和 APK 每次改动都提交进 git，会让 `.git` 历史膨胀得巨大；
2. Releases 才是 GitHub 专门用来发“打包好的安装包/绿色软件”的地方，用户下载体验最好，也能自动关联 tag 与 changelog。

### 5.1 准备发布资产（在本地打包好 3 个文件）
> **本次已直接帮你打包好**：项目根目录的 **`release/`** 文件夹（已被 `.gitignore` 忽略，不会进 Git 仓库）里已经放好了下面三个文件和现成的 `Release-Notes.md` 发版文案，第 5 步在网页直接上传即可，无需自己手工打包。

发布三个文件（以本次首发版本 `v1.0` 为例）：

1. **`LinkMirror-win-x64-v1.0.zip`**
   - 在干净目录中只放入纯净的 `LinkMirror.exe`（**切勿把 `dist\` 里你本机的 `ScrcpyManager-data` 配置目录或日志打包进去**）、`LinkMirror.exe.sha256`（`LinkMirror.exe` 自身的哈希），以及一个**空的 `ScrcpyManager-data/` 文件夹**（让新用户解压后默认走同级便携模式）。
   - 把这个文件夹压缩成 zip。**不要直接把整个项目源码塞进去**（用户页面上 GitHub 会自动附带 Source code zip）。
2. **`LinkMirrorConnector-v1.0.apk`**
   - 直接把 `dist\LinkMirrorConnector.apk` 重命名加版本号。注意：当前仓库使用作者本地生成的自签名证书（非商业代码签名证书）签名 APK，之后发新版必须用同一证书签名用户才能覆盖安装。
3. **`SHA256SUMS.txt`**
   - 在 `release\` 目录（与 zip、apk 同级）生成外部哈希清单，内容为 **zip 和 apk** 的 SHA-256（zip 自身的哈希不能放进 zip 里面）。用下面这段生成 **UTF-8 无 BOM、LF 换行** 的标准格式（PowerShell 5 的 `Set-Content -Encoding UTF8` 会带 BOM，部分校验工具会报错）：
     ```powershell
     $lines = Get-FileHash -Algorithm SHA256 .\LinkMirror-win-x64-v1.0.zip, .\LinkMirrorConnector-v1.0.apk | ForEach-Object { "$($_.Hash.ToLower())  $(Split-Path $_.Path -Leaf)" }
     [System.IO.File]::WriteAllText("$PWD\SHA256SUMS.txt", ($lines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding $false))
     ```
   - 把 `SHA256SUMS.txt` 也上传到 Release。重视哈希校验的项目会给用户很强的安全感（就像 scrcpy-gui 做的那样）。

### 5.2 打 Tag 并在网页发布
- 本地打好标签并推送（或直接在 Release 页面创建新 tag）：
  ```powershell
  git tag -a v1.0 -m "LinkMirror v1.0: first open-source release"
  git push origin v1.0
  ```
- 网页操作：仓库首页右侧 **Releases** → **Create a new release**：
  - **Choose a tag**：选刚推上去的 `v1.0`。
  - **Release title**：`LinkMirror v1.0 —— 首次开源发布`。
  - **Describe this release**（`release/` 目录里已为你备好 `Release-Notes.md`，直接全选复制粘贴进去即可，或从 `CHANGELOG.md` 复制 v1.0 部分）：
    - 先写 **3 行一句话亮点**（USB 有线、局域网安全加密配对、按应用独立窗口）；
    - 写 **下载指引**（Windows 下 zip、安卓遥控下 APK；未购买商业代码签名所以 Windows 会有 SmartScreen 蓝窗提示，教用户核对 SHA256 后点“仍要运行”）；
    - 写 **重要使用说明**（USB 调试或无线调试授权、安全加密需配对一次、包名为 `com.scrcpypad.connector`）；
    - 粘贴更新日志要点。
  - 把 3 个文件（zip、apk、SHA256SUMS.txt）拖进 **Attach binaries** 区域。
  - **不要**勾选 `Set as a pre-release`（这是正式首发），可以勾上 `Latest`（默认就是）。
  - 点 **Publish release**！

> **进阶（以后再学）**：你的仓库里已经有 CI 工作流了，以后还可以在 workflow 里加一段：当推送 `v*` 标签时，自动把编译好的 exe zip 和 apk 通过 `softprops/action-gh-release` 挂到对应的 Release 下。第一次手动发一遍流程，理解 Release 是什么之后再自动化，你会更清楚它在帮你干什么。

---

## 第 6 步：开源之后，日常怎么运转？

### 6.1 版本号怎么升（语义化版本 SemVer）
格式是 `主版本.次版本.修订号`（如 `1.0.0` 或简写 `1.0`）：
- **修订号（最后一位 +1）**：只修 Bug、不改功能（如 `1.0` → `1.0.1`）。
- **次版本（中间位 +1，末位归 0）**：新增功能但向下兼容（如 `1.0` → `1.1`）。注意安卓 App 的 `versionCode`（整数）每次发版都要递增（如 12 → 13），否则安卓拒绝覆盖安装。
- **主版本（第一位 +1）**：做出破坏旧数据/旧协议兼容的大改动。
- 每次发版前在 `CHANGELOG.md` 里把改动写进对应版本号下，用户非常喜欢有清晰更新记录的仓库。

### 6.2 别人来提 Issue 或 PR 怎么办？
- **Issue**：GitHub 会自动弹出我们写好的「Bug 报告」表单（里面有提醒用户点「导出诊断报告」上传脱敏 zip）。看到不会的问题可以回复引导，看到重复的可以打 `duplicate` 标签并关联原 Issue。
- **PR（别人给你贡献代码）**：
  - **安全原则**：把别人的代码拉到本地跑之前，先看一眼 `Files changed` 改了什么（尤其留意 `build.py`、`build_app.py` 或脚本有没有下载执行陌生远程脚本、有没有动密钥/认证逻辑）。
  - 作为个人项目，你可以在 `Settings → Branches → Add branch ruleset`（新版分支保护规则）给 `main` 加一条保护：要求 PR 必须通过 CI 检查才能合并——哪怕是你自己开 PR，也能强制习惯走 CI 检查。
- **Star / Fork / Watch 是什么意思**：
  - **Star**：别人觉得项目不错点个收藏/点赞，是你的动力来源，也是别人衡量项目热度的指标。
  - **Fork**：别人复制一份到你账号之外的分支，方便他在自己账号上改代码并向你提 PR。
  - **Watch**：订阅你的仓库更新（你自己默认 Watch 自己的仓库，别人提 Issue/PR 你会收到邮件或 GitHub 通知）。

### 6.3 新手最容易踩的 5 个坑（提前帮你避开）
1. **把密钥、密码、Token 提交进 Git**：公开仓库的提交历史是永久的，删文件再 commit 依然能在历史 commit 里找到。万一真推了，**第一件事是去后台吊销/重置那个密钥**（GitHub 推送保护有时会自动拦截常见 Token，但不能赌它识别所有格式）。
2. **在 README 里写死本地绝对路径**：别人 clone 到 `D:\code` 或 `~/Desktop` 会构建失败。我们已经改成相对目录或 `--sdk`/`--scrcpy-dir` 参数。
3. **太追求“大而全”导致不敢发第一版**：记住“**完成比完美重要**”，先把能用的 v1.0 推上去，小步迭代。
4. **乱用 `git push -f`（强制推送）**：会覆盖远程历史。公共 `main` 分支上永远不要 `-f`（本地改还没 push 的 commit 随便改，推上去的 commit 尽量只往后追加新 commit 修正）。
5. **忘记标注第三方许可证**：我们用了 Apache-2.0 的 scrcpy 并修改了它的服务端，必须保留它的 LICENSE、NOTICE 和修改声明——这些我们已经在 `LICENSE`、`NOTICE`、`THIRD_PARTY_NOTICES.md` 里做好了，以后加其他开源库时也照这个规矩办。

---

## 第 7 步：你可以系统学习的 6 块知识（结合本项目学最快）

开源不只是“把代码放到网上”，它是软件工程能力的综合训练场。下面按推荐顺序给你列一条**边做边学**的路线：

### 1️⃣ Git 核心（1~2 周，边用边查）
- **必会命令**：`git status`、`git diff`、`git add -p`（分块暂存，只把相关改动放进一次 commit，非常好用）、`git commit`、`git log --oneline --graph`（看分支图）、`git branch` / `git switch -c 分支名`、`git merge`、解决冲突标记（`<<<<<<<` / `=======` / `>>>>>>>`）、`git tag`。
- **稍微进阶**：交互式变基 `git rebase -i`（把本地乱糟糟的 5 次“改了一点/又改一点”提交合并整理成一次干净的 commit，**在还没 push 的本地 commit 上用最安全**）、`git cherry-pick`（把另一个分支的某个修复单独摘过来）、`git reflog`（误删 commit 后悔药，30 天内基本都能找回）。
- **本项目练手点**：下个功能迭代试着开分支 `feat/my-first-branch` → 改 README → 提一个给自己项目的 PR → 在网页上看 diff → 合并回 `main`。

### 2️⃣ GitHub 协作生态与开源礼仪
- 学习 **GitHub Flow**（主分支 `main` 永远可用 → 新需求拉分支 → 提 PR → 讨论与 CI 检查 → Squash and Merge 合并）。Squash 合并能把分支上的试错提交压成一条干净的提交进 main。
- 学习写**高质量的 README 和 Issue 回复**：好的 README 能在 30 秒内让别人明白“这是什么、给谁用、怎么跑起来、有什么限制”。学会礼貌地关闭无效 Issue、给提问者贴文档链接。

### 3️⃣ 开源许可证与版权合规（半小时入门，受益终身）
- 核心概念：**“把代码放到 GitHub 公开”不等于“开源”**——如果不写 LICENSE，法律默认是“保留所有权利（All Rights Reserved）”，别人严格来说只能看不能改不能用！这就是为什么开源项目一定要放一个 `LICENSE` 文件。
- 常见许可证对比：
  - **MIT / BSD**：极简宽松，几乎随便用，保留版权声明即可；不适合附带专利授权的复杂场景。
  - **Apache-2.0（我们选的）**：比 MIT 多了明确的**专利授权条款**（对企业和专业项目更友好）和**修改声明义务**（改了别人的 Apache 文件要声明改了什么），所以分发它的文件时要附带 `LICENSE` 和 `NOTICE`。
  - **GPL / AGPL**：强“传染性/同许可证共享”要求（修改后对外分发甚至网络提供服务也要开源），跟闭源商业项目不兼容；我们用的 FFmpeg 若含 GPL 构建要注意，scrcpy 官方包用的是 LGPL 兼容方案。
- **练手点**：读一遍我们 `THIRD_PARTY_NOTICES.md` 和 `NOTICE`，理解为什么改了 `scrcpy-server` 后我们把 `.patch` 补丁文件公开在 `resources/ScrcpyAudioUid/` 里——这就是合规的开源做法！

### 4️⃣ CI/CD（持续集成，GitHub Actions）
- 理解概念：**每次有人 push 或提 PR，GitHub 的云服务器自动帮你把项目编译一遍（甚至跑测试）**。如果新人提交的代码把编译搞坏了，CI 立刻亮红灯拦截，不用等合并后才发现。
- 本项目里的 `.github/workflows/build.yml` 就是一个很好的入门教材：看它是怎么分别编译 Windows C# 程序和安卓 APK 的、怎么强制核对官方 scrcpy 的 SHA-256、怎么上传 artifact。
- 进阶可以学：矩阵构建（matrix 同时测多个 Python/SDK 版本）、缓存加速（`actions/cache`）、Release 自动发布、`permissions` 最小权限原则与供应链安全（Pin Action 版本 SHA）。

### 5️⃣ 编程语言与软件架构进阶
- **C# 方向**（你现在电脑端是 C# 5，先学现代 C# 概念再决定升不升级 .NET）：
  - 面向对象设计原则（**SOLID**：单一职责、开闭原则、依赖倒置）——对照我们报告里说的 `MainForm.cs` God Class 为什么违背单一职责，去理解“拆分服务类”到底在拆什么；
  - **接口（`interface`）与依赖注入（DI）**：为什么 `ConnectorLinkService` 不直接在内部 new `UdpClient`，而是把网络收发抽象成接口，就能写出不联网的单元测试（Mock/Fake）；
  - **异步与并发**：`async/await`、`Task.WhenAll`、`CancellationToken` 取消令牌（我们在批量任务窗口里用了它，对照 `DeviceToolboxDialogs.cs` 读一遍就明白“取消任务”是怎么安全停止多线程工作的）；
  - 单元测试框架（xUnit / NUnit）：学会给 `SecureEnvelope` 这种纯逻辑类写 `[Fact]` 测试。
- **安卓方向**：
  - 四大组件与生命周期（`onCreate` / `onResume` / `onPause` / `onDestroy` 资源注册与反注册——我们 App 的广播接收器注册/注销就在用）；
  - 网络与后台线程（为什么网络 IO 绝不能放主线程，否则系统直接弹 `NetworkOnMainThreadException` 或 ANR 无响应）；
  - Android 安全模型（应用沙箱 UID、`SharedPreferences` 私有存储、`allowBackup` 的意义、`su` 权限风险）；
  - 以后有兴趣再看 **Kotlin + Coroutines（协程）**，这是现在安卓官方主推的方向。

### 6️⃣ 安全基础（你这次亲身经历了最生动的一课）
- **认证（Authentication）≠ 授权（Authorization）≠ 加密（Encryption）**：
  - 这次局域网改造用的 `HMAC-SHA256` 解决的是**认证 + 完整性 + 防篡改**（证明发消息的人手里有共享密钥，且内容没被改）；
  - Nonce + 时间戳解决的是**防重放**；
  - 我们特意在 `PROTOCOL-SECURITY.md` 第 8 节诚实写明：v2 信封目前**没做内容加密**（内层报文明文可看见但改不了）——这正好展示了“保密性（Confidentiality）”和“完整性/真实性”的区别。
- 推荐入门读物/方向：OWASP Top 10（Web 思维通用安全意识）、对称加密 vs 非对称加密、DPAPI 这类操作系统级密钥保护机制（比自己在代码里写死一个加密密码安全得多，因为密钥跟着用户系统账户走）。

---

## 附：推荐的入门参考项目与文档

- **Git 官方简明书**：Pro Git 中文版（`https://git-scm.com/book/zh/v2`，免费公开，前 3 章读完日常够用）
- **GitHub Skills 官方互动教程**：`https://skills.github.com`（免费网页互动课程，前两课 `Introduction to GitHub`、`GitHub Pages` 半小时就能过一遍）
- **GitHub Actions 官方文档**：`https://docs.github.com/zh/actions`
- **scrcpy 本身的仓库**：`https://github.com/Genymobile/scrcpy` —— 它是开源界工程文档、问题讨论、版本发布和跨平台构建的标杆，多翻它的 `doc/` 目录和 Issue 讨论方式，对做工具类开源项目非常有启发。
