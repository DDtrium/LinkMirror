# LinkMirror（连镜）应用级音频隔离补丁（scrcpy 5.1 服务端）

这个目录是 LinkMirror（连镜）对 scrcpy 5.1 **服务端**的最小改动，客户端 `scrcpy.exe`
保持官方 5.1 原样。目标是只捕获被投屏应用的音频，而不是整机全部播放音频。

## 文件

- `scrcpy-server`：用本目录补丁从 scrcpy v5.1 服务端源码构建的 dex 包
  （102,545 字节，SHA-256 `09713743a421fa66d220dd0aa3873d82b6a0f258f11fb22d69f3cc9bd32ed882`）。
- `scrcpy-5.1-audio-uid.patch`：相对官方 scrcpy v5.1 源码根目录的补丁。

## 改了什么

1. `Options.java`：识别 `vd_name=ScrcpyPadAudio=<package>` 这个内部启动参数，
   用 `PackageManager.getPackageUid()` 查出包 UID 存入 `audioMatchUids`，并把真实
   虚拟显示名保持为默认的 `"scrcpy"`（不改变现有虚拟显示识别）。
2. `Server.java`：把 `audioMatchUids` 传给 `AudioPlaybackCapture`。
3. `AudioPlaybackCapture.java`：`matchUids` 非空时，用 `RULE_MATCH_UID` 替代原来的
   按 usage 匹配规则；仍沿用 scrcpy 原有的 `MIX_ROLE_PLAYERS`、`LOOP_BACK` /
   `LOOP_BACK_RENDER` 路由，所以 `--audio-dup` 和仅电脑两种模式都可用。
4. 没有新增客户端参数，也没有改变官方客户端的任何行为；`--vd-name` 本来就是
   scrcpy 5.1 会从客户端传给服务端的 `--new-display` 参数。

LinkMirror 对应用窗口传（注：`ScrcpyPadAudio` 等内部标记沿用历史命名，不影响对外品牌名称）：

- 所有音频模式：`--vd-name=ScrcpyPadAudio=<package>`；
- 音频设置为「仅电脑播放」：额外传 `--audio-source=playback`（不 `--audio-dup`，仅目标
  应用送到电脑，设备端目标应用静音）；
- 「两边同时播放」：依赖原有 `--audio-dup`（客户端自动切 `playback`，目标应用
  在电脑和设备同时发声）；
- 「仅设备播放」：原有 `--no-audio`，不捕获。

整机窗口不传上述 `vd_name` 标记，保持官方 5.1 的整机音频行为不变。

## 已知边界

- 使用 Android 的 playback capture；应用若自行退出捕获（部分受 DRM 保护或
  明确 opt-out 的应用），其音频不会出现在电脑端录音中。这是 scrcpy
  `--audio-source=playback` 本身的能力边界。
- 只在 OPD2101 / Android 16 上实测；其它设备需回归。
- 应用过滤依赖 `<package>` 是已安装应用的精确包名。

## 复现构建

以官方 scrcpy v5.1 源码为基线，在源码根目录执行：

```bash
git apply -p1 path/to/scrcpy-5.1-audio-uid.patch
```

然后使用上游 `server/build_without_gradle.sh`（本机环境：JDK 17、Android
platform 37.2 的 `android.jar/framework.aidl`、build-tools 37.0.0 的
`aidl/d8/core-lambda-stubs.jar`）生成 `scrcpy-server`。参考构建命令：

```bash
cd server
BUILD_DIR=/abs/path/server-build \
ANDROID_HOME=/abs/path/android-sdk \
ANDROID_PLATFORM=37.2 \
ANDROID_BUILD_TOOLS=37.0.0 \
./build_without_gradle.sh
```

Windows 下本机实际用等价的手工步骤（aidl → javac 1.8 → 打 jar → d8）构建，
产物即本目录的 `scrcpy-server`。

## 验证摘要

在 OPD2101 上用 shell UID 2000 的 440Hz AudioTrack 测试音（`app_process` 零安装）
录 scrcpy 音频，WAV 采样 48 kHz、FFT 结果：

| 服务端/参数 | RMS | 主频 |
|---|---:|---:|
| 官方 5.1 服务端，`playback + dup` | 0.193 | 440.0 Hz |
| 补丁服务端，`vd_name=…com.android.shell`，`playback + dup` | 0.193 | 439.9 Hz |
| 补丁服务端，`vd_name=…mark.via`（不匹配 UID），`playback + dup` | 0.000000 | 无 |
| 补丁服务端，`vd_name=…com.android.shell`，`playback`（不 dup） | 0.194 | 439.9 Hz |

说明：匹配 UID 时目标应用 440Hz 音频被捕获，不匹配 UID 时录音静音，证明
`RULE_MATCH_UID` 过滤生效；dup/非 dup 两种路由都能捕获目标应用音频。
