# 第三方软件声明（Third-Party Notices）

LinkMirror 的 Windows 桌面程序（`LinkMirror.exe`）内嵌了官方 **scrcpy 5.1** Windows 运行时（仅 `scrcpy-server` 为本地补丁修改版）以及 `adb` 工具，方便普通用户下载后免配置直接使用。这些第三方组件仍遵循各自原有的许可证，不受 LinkMirror 主许可证影响。

## 1. scrcpy

- 项目地址：https://github.com/Genymobile/scrcpy
- 版权：Copyright (C) Genymobile；Copyright (C) Romain Vimont
- 许可证：**Apache License 2.0**（完整文本见本仓库根目录 `LICENSE` 及内嵌运行时中的 `LICENSE.txt`）
- 本项目内嵌与修改内容：
  - 内嵌官方 `scrcpy` 5.1 的 `scrcpy.exe`、FFmpeg / SDL / libusb 动态库等文件。
  - 对 `scrcpy-server` 做了**本地修改**：增加针对应用独立虚拟屏的音频 UID 隔离规则（`--vd-name=ScrcpyPadAudio=...` 内部标记与 `RULE_MATCH_UID` 音频源过滤）。**修改补丁全文**保存在 [`resources/ScrcpyAudioUid/scrcpy-5.1-audio-uid.patch`](resources/ScrcpyAudioUid/scrcpy-5.1-audio-uid.patch)，构建说明见同目录 `README.md`。
  - 根据 Apache-2.0 第 4 条，修改过的 `scrcpy-server` 已附带修改声明与补丁文本；`NOTICE` 文件中也保留了相关归属说明。

## 2. scrcpy 内嵌的原生依赖（随官方 scrcpy Windows 包分发）

| 组件 | 常见许可证 | 说明 |
| --- | --- | --- |
| SDL 3（`SDL3.dll`） | zlib License | scrcpy 官方 Windows 包内置，窗口与输入基础设施 |
| FFmpeg（`avcodec-63.dll`、`avformat-63.dll`、`avutil-61.dll`、`swresample-7.dll`） | LGPL-2.1-or-later（具体构建配置以官方 scrcpy 发布说明为准） | 视频解码等；以官方动态库原样分发，未静态修改 |
| libusb（`libusb-1.0.dll`） | LGPL-2.1-or-later | OTG / USB 模式支持库 |
| Android SDK Platform-Tools（`adb.exe`、`AdbWinApi.dll`、`AdbWinUsbApi.dll`） | Apache License 2.0 | scrcpy 官方 Windows 包内置的 ADB 可执行程序 |

> 提示：通过 GitHub Releases 分发的 `LinkMirror.exe` 是打包了上述运行时资源的单文件可执行程序。运行时首次启动会自解压到本机用户数据目录运行，不会向被投屏设备安装常驻第三方客户端（除用户主动选择安装的「连接助手」App 外）。

## 3. 设计与业务逻辑参考致谢

本项目在迭代中参考了以下优秀开源项目的产品设计思路（**仅借鉴业务逻辑与工程理念，代码为独立实现，未复制其源代码**）：

- **scrcpy**（Apache-2.0）：核心投屏协议与服务端基础。
- **QtScrcpy**（Apache-2.0，https://github.com/barry-ran/QtScrcpy）：USB/Wi-Fi 连接流程启发（USB 与无线互转、设备 IP 自动获取）。
- **Scrcpy GUI / scrcpy-gui**（MIT，https://github.com/SimonAKing/scrcpy-gui）：Android 11+ 无线调试配对交互、批量任务「先预检、限流并发、逐台真实结果报告」的业务模型、脱敏诊断报告打包理念。
