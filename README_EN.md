<div align="center">

<img src="resources/ScrcpyPad.png" width="96" alt="LinkMirror Logo" />

# LinkMirror

**Turn Android phones and tablets — both full screens and individual apps — into standalone windows on your PC.**

A Windows multi-device mirroring workbench built on [scrcpy 5.1](https://github.com/Genymobile/scrcpy), paired with an optional Android companion app ("LinkMirror"), featuring USB & Wi-Fi connections, per-app window mirroring, and encrypted LAN control.

[![License](https://img.shields.io/badge/License-Apache%202.0-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/PC-Windows%2010%2F11-0078D6.svg)](README_EN.md#quick-start)
[![Build](https://github.com/DDtrium/LinkMirror/actions/workflows/build.yml/badge.svg)](https://github.com/DDtrium/LinkMirror/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/DDtrium/LinkMirror.svg)](https://github.com/DDtrium/LinkMirror/releases)

<p><a href="README.md">简体中文</a> | <strong>English</strong></p>

</div>

---

## Why LinkMirror?

scrcpy is fast and lightweight, but its official CLI workflow is mainly designed to mirror one whole screen at a time. LinkMirror is built for users who want to:

- **Open individual Android apps in separate Windows windows** (without disturbing what is on the phone/tablet screen, with per-app audio isolation);
- Plug in a USB cable for **low-latency wired mirroring** and switch between USB and Wi-Fi easily;
- Control mirroring, fullscreen, sleep, or shutdown on the PC directly from the phone/tablet;
- Keep other devices on the same Wi-Fi from spoofing commands to your computer.

The **PC application never requires Root**. The companion app supports **Root auto mode** (e.g. SukiSU / Magisk) and a **Root-free manual ADB mode**.

## Screenshots

![Main workbench in English](docs/images/pc-main-day-en.png)

Both the desktop app and the companion app include a **Simplified Chinese / English UI switcher** (`EN` / `中` button next to the Night mode switch at the top right — switches instantly without restarting and remembers your choice; defaults to the OS language on first launch).

Both apps also include a **Day / Night dual theme** (cloud-white day palette and deep-navy night palette, toggled at the top right and remembered automatically). Night-mode screenshots are omitted here.

| Companion App (Connect Tab) | Pair-Code Dialog |
| --- | --- |
| ![App connect tab (English)](docs/images/app-connect-day-en.png) | <div align="center"><img src="docs/images/app-pair-guide-day-en.png" width="640" alt="Pair code dialog (English)" /></div> |

## Key Features

### 1. Flexible Connections: USB & Wi-Fi
- **Plug-and-play USB**: Enable USB debugging, connect via cable and tap "Allow" on the phone. The device appears with a `USB` badge in the device list and mirrors immediately — no pairing code, no Wi-Fi, and no companion app required.
- **Channel switching with phone-mode sync**: The workbench's `Mode` bar shows only the single channel currently in use. Once connected, switching channels from either the PC button or the phone App's connection-mode button works and syncs the mode on both sides; for a fresh connection, LinkMirror follows the connection mode currently selected in the phone App. Unpaired devices switching to Wi-Fi will be prompted to pair first.
- **Wi-Fi requires pairing first**: Devices that have not completed pairing cannot be used over Wi-Fi. Clicking `Switch to Wi-Fi` on an unpaired device prompts you to pair first, and unpaired devices that lose USB connection are removed from the list.

### 2. Independent App-Window Mirroring
- Click any icon in the app grid to launch that Android app in its own virtual-display window (`--new-display`) **without interrupting the device's main screen**.
- New windows are pre-created off-screen (`--window-x/y`), launched via `am start --display`, and revealed at the correct size only after the first frame is decoded — no black-screen flash or startup race.
- Per-app landscape preference memory and optional restoration of the device's previous foreground app on window close (`--no-vd-destroy-content`).
- Patched `scrcpy-server` supports **per-app audio isolation** (only that app's audio is streamed to the PC; patch source in [`resources/ScrcpyAudioUid/`](resources/ScrcpyAudioUid/)).

### 3. Picture Quality & Power Saver Presets
- Sliders for max resolution, FPS cap, and bitrate; H.264 / H.265 codec and audio-route selectors; one-click presets (`HD Balanced`, `Power Saver`, `High FPS`).
- **Turn screen off after 3 minutes**: Automatically turns off the Android screen after 3 minutes of mirroring to save battery and heat while the PC stream stays live (`KEYCODE_SLEEP` only turns the screen off — never wakes it accidentally).
- Always-on-top, `--stay-awake`, show touches, close-behavior options, with a preview-then-commit settings dialog that never writes unwanted changes.

### 4. Built-in Window Controls (Floating Side Toolbar Highlight)

**Every mirror window comes with a rounded floating vertical toolbar right beside it — control the phone without touching physical buttons or hunting for another window:**

<table>
  <tr>
    <td width="76" align="center" valign="middle"><img src="docs/images/mirror-toolbar.png" width="48" alt="Floating mirror toolbar" /></td>
    <td valign="middle">
      <b>Top-to-bottom buttons (hover tooltips included; appearance follows day/night theme):</b><br/>
      🔊 <b>Volume + / Volume -</b>: Adjust the phone/tablet media volume without pressing hardware buttons.<br/>
      ⏻ <b>Screen Power</b>: <b>Turns the Android device's own screen on/off only</b> — the PC mirror stream stays live! Great for saving battery and heat while mirroring.<br/>
      📌 <b>Always on Top</b>: Keeps this mirror window above other PC windows for side-by-side work.<br/>
      🔄 <b>Rotate Landscape / Portrait</b>: Switch window orientation in one click.<br/>
      📷 <b>Window Screenshot</b>: Save the current mirror window's picture instantly.<br/>
      ≡ <b>Top ≡ Drag Handle</b>: Drag the handle to <b>freely reposition the whole toolbar</b> anywhere on your desktop (bounded to the screen work area).<br/>
      <sub>Thoughtful detail: the toolbar is an <code>WS_EX_NOACTIVATE</code> non-activating window — <b>clicking its buttons never steals keyboard focus from the mirror window</b>.</sub>
    </td>
  </tr>
</table>

- **Bottom navigation bar**: Whole-screen mirror windows also have **Recents / Home / Back** buttons along the bottom for one-click Android navigation without touching the phone.
- **Install APK / push files**: Use the toolbox or **drag and drop files directly into the main window**, with pre-flight device checks, overwrite confirmation, and path-traversal protection (restricted to safe folders under `/sdcard/`).
- **Batch task center**: Batch whole-screen open/close, home, back, screenshot, and screen power actions with pre-flight triage, bounded concurrency (default 2), cancellation, and honest per-device result reporting.
  - Note: Because LinkMirror drives independent `scrcpy.exe` processes, it does **not** provide QtScrcpy-style pixel-level real-time input broadcasting to all phones simultaneously (see [`docs/ARCHITECTURE-REVIEW.md`](docs/ARCHITECTURE-REVIEW.md)).

### 5. LAN Security: Phone-Shows-Code Pairing, Firewall Whitelist & Two-Way Unbind
- **Phone displays the code, PC types it** (`PAIR2` protocol):
  - Tap **`Pair Code`** on the phone's blue connection card to open the **pair-code dialog** (never auto-popped on connection), showing a **6-digit one-time code** (valid for **5 minutes**, **invalidated after one use**, and **revoked after 5 wrong attempts**).
  - On the PC click **`Add Device`** (bottom-left), select the phone in the candidate list, and type the 6 digits into **Section ② (`Enter pair code`)** and click `Pair`. Only after pairing succeeds does the device join the left-hand device list, and both dialogs close automatically.
  - Selecting an already-paired device hides Section ②; selecting a device whose port is not yet detected automatically expands the manual-pairing fields.
  - Non-Root Android 11+ wireless debugging can also be paired via **`Manual pair (non-Root)`** inside the Add Device dialog — LinkMirror runs `adb pair` and `adb connect` for you, auto-discovers the real connect port via mDNS, and never puts the pairing port in the connect-port field by mistake.
- **Keys never travel over the network**: Both sides independently derive a 32-byte shared key from the 6-digit code and a random salt via **10,000 rounds of SHA-256**, verified mutually through an HMAC-SHA256 proof bound to both nonces.
- **Signed envelopes & anti-replay**: All control commands, state syncs, and ACKs use HMAC-SHA256 signatures, timestamps, and Nonce caches. PC keys are protected with **Windows DPAPI** (`CurrentUser` scope); phone keys live in app-private sandbox storage.
- **Root kernel firewall whitelist (`iptables LM_GUARD`)**: On rooted devices, pairing adds the paired PC's LAN IP to a kernel `iptables` chain `LM_GUARD` (hooked at position 1 of `INPUT`), allowing only paired computers to reach TCP 5555 and `DROP`ping all other LAN hosts. The whitelist is cleared upon unpairing.
- **Two-way unpair sync & true disconnect**:
  - Left panel has explicit **`Add Device`** and **`Remove`** buttons (right-click removal also works). Deleting a device on the PC notifies the phone first before removing the local key.
  - Disconnecting and unpairing in the phone app clears phone keys and the firewall chain, **turns off Root TCP ADB (5555) and the system Wireless Debugging switch (`adb_wifi_enabled`) when rooted**, and sends pre-signed encrypted unbind packets to the PC so the PC also deletes the key and removes the device from the list — no one-sided leftover pairings.
- **USB mode connection lockdown**: Switching to USB mode on a rooted phone automatically turns off leftover Wi-Fi ADB listeners so only USB is used. USB broadcast-based mode sync uses a signature-permission-protected receiver (`android:permission.DUMP`) reachable only via local `adb shell`, never over the network.
- **No auto ADB connect for unpaired devices**: LAN discovery only probes TCP ports — only paired (trusted) devices are auto-connected via `adb connect`. Removing a device on the PC also runs `adb disconnect`; when the last paired PC is removed, the phone closes Root network ADB (5555) automatically.
- **ADB vs App pairing keys (honest security boundary)**: Android's native `adb_keys` RSA trust database is separate from LinkMirror's pairing keys. Unpairing clears LinkMirror keys, whitelist rules, and Wi-Fi listeners (when Root is available), but never wipes system `adb_keys` (wiping it would force USB debugging re-authorization too). Also see [`docs/PROTOCOL-SECURITY.md`](docs/PROTOCOL-SECURITY.md).

### 6. Desktop-Friendly Extras
- **System tray residency & optional close-to-tray**: Resident tray icon while running; `Minimize to tray when closing window` toggle decides whether `X` hides to tray (keeps mirroring alive) or exits.
- **Sub-second incremental app list refresh**: Persistent local pipe helper (`app_process` daemon, no network port opened) caches app icons and updates changed items in place.
- **Boss key**: Press `Ctrl+Shift+B` globally to hide all mirror windows and the main window (press again or click the tray icon to restore).
- **Redacted diagnostic bundle export**: Export a zip diagnostic report with LAN IPs, Windows username, USB serials, and key fields automatically masked for bug reports.
- **Audio output control from the phone**: The companion app's Remote tab offers three audio-output modes (`PC only`, `Device only`, `Both`) sent over the signed pairing link; the PC saves the setting and **automatically reopens any active mirror windows** to apply it immediately (shared with desktop Display & Audio settings — changes on either side push to the other automatically, with rollback on failure/timeout).
- **Day / Night theme**: One-click switch between cloud-white day and deep-navy night palettes on both PC and Android App.
- **Bilingual UI (Chinese / English)**: Built-in language toggle (`EN` / `中`) at the top right of both apps; follows OS language by default and remembers manual changes.

## Quick Start

### Requirements
- **PC**: Windows 10 / 11 (64-bit) with built-in **.NET Framework 4.8** (no extra runtime needed). Official scrcpy 5.1 and `adb` are bundled and self-extract on first launch.
- **Android device**:
  - PC-side mirroring only (no companion app): Android version supported by scrcpy 5.1 (Android 5.0+; audio forwarding requires Android 10+) with USB debugging enabled and RSA authorized.
  - Companion App ("LinkMirror"): **Android 8.0 (API 26)+**.

### Download (Recommended)
Get the latest files from [GitHub Releases](https://github.com/DDtrium/LinkMirror/releases):
- **`LinkMirror-win-x64-v1.2.zip`**: Contains `LinkMirror.exe`, `LinkMirror.exe.sha256`, and an empty `ScrcpyManager-data/` folder. Unzip and run `LinkMirror.exe`. Settings, keys, and runtime cache are stored portably inside that sibling `ScrcpyManager-data/` directory (no registry writes). Verify integrity with `SHA256SUMS.txt` or the bundled `.sha256` file.
- **`LinkMirrorConnector-v1.2.apk`** (optional): Install on phones/tablets that need one-tap network ADB or remote PC control.

> **Windows SmartScreen**: The project does not use a paid code-signing certificate, so Windows may show a blue SmartScreen warning on first run. After verifying the file hash matches `SHA256SUMS.txt` from this repo's Release, click **"More info" → "Run anyway"**. On Android, allow installation from unknown sources only for this official APK.

### First Connection

#### Method A — USB Wired (Simplest, No Pairing Needed)
1. Enable **USB debugging** in the device's Developer options (Settings → About phone → tap Build number 7 times → Developer options).
2. Connect via USB cable and tap **Allow** on the RSA debugging prompt.
3. LinkMirror lists the device with a `USB` badge. Click `Mirror Screen` or any app icon in the grid to mirror.

#### Method B — Wi-Fi (Phone Shows Code, PC Types It)
1. Install `LinkMirrorConnector-v1.2.apk` on the phone/tablet and open `LinkMirror`:
   - **Root Auto (`Wi-Fi · Root Auto`)**: Grant Root (e.g. SukiSU) and tap `Connect` — it turns on network ADB (no popup is shown automatically, and unpaired PCs never auto-connect via ADB).
   - **Manual ADB (`Wi-Fi · Manual ADB`, Root-free)**: Follow the in-app guide to enable system **Wireless debugging**. If you only need system ADB pairing first, use **`Manual pair (non-Root)`** inside the PC's Add Device dialog to enter the system's pairing code.
2. On the phone, read the large **6-digit pair code** in the `LAN Secure Pairing` dialog (open via the `Pair Code` button on the connection card; tap `Get a new pair code` for a fresh code).
3. On the PC click **`Add Device`** (bottom-left), select this phone in the candidate list, enter the 6 digits in **Section ②** and click **`Pair`**.
4. Both dialogs close automatically and the device joins the left list. Click `Mirror Screen` or an app icon to start Wi-Fi mirroring, or use the companion app's `Remote` tab to control PC windows and power.

## Keyboard Shortcuts

Active when a scrcpy mirror window is focused (`MOD` is usually `Left Alt`):

| Action | Shortcut |
| --- | --- |
| Toggle fullscreen | `MOD` + `f` |
| Back / Home / Recent apps | `MOD` + `b` / `MOD` + `h` / `MOD` + `s` |
| Screen off (keep mirroring) / Screen on | `MOD` + `o` / `MOD` + `Shift` + `o` |
| Power menu | `MOD` + `p` |
| Volume up / down | `MOD` + `↑` / `MOD` + `↓` |
| Paste PC clipboard | `MOD` + `v` |
| Close mirror window | `MOD` + `q` or close the window |

| Global LinkMirror shortcut | Action |
| --- | --- |
| `Ctrl` + `Shift` + `B` | Boss key: hide / restore all mirror windows and the main window |

## Data Storage & Upgrade Notes
- **Portable mode (default in release zip)**: If `ScrcpyManager-data` exists next to `LinkMirror.exe`, all config, DPAPI-encrypted trust keys, logs, and screenshots stay inside that folder.
- **Standard fallback location**: `%APPDATA%\ScrcpyManager` and `%LOCALAPPDATA%\ScrcpyManager`.
- **Security boundary**: Windows DPAPI keys are tied to the current Windows user account — copying `trusted-devices.json` to another PC or user account cannot be decrypted, by design.

## Building from Source

No heavy Visual Studio installation required — LinkMirror builds directly with the .NET Framework C# compiler and Android command-line tools.

### Prerequisites
1. **Windows 10/11** with `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (.NET Framework 4.8).
2. **Python 3.10+** (standard library only, no `pip install` needed).
3. **Official scrcpy 5.1 Windows x64 package** — download and SHA-256 verified automatically:
   ```bash
   python scripts/fetch_scrcpy.py
   ```
4. **For building the Android APK**:
   - **JDK 17** (`JAVA_HOME` set);
   - **Android SDK** with `platforms;android-36` and `build-tools;36.0.0` (pass via `--sdk`, `ANDROID_HOME`, or `ANDROID_SDK_ROOT`).

### Commands
```bash
# Run cross-language crypto, security and tool unit tests
python tests/run_tests.py

# Build PC executable -> dist/LinkMirror.exe
python build.py --scrcpy-dir runtime/scrcpy-5.1

# Compile check only (does not overwrite dist/)
python build.py --scrcpy-dir <path-to-scrcpy> --check

# Build companion APK -> dist/LinkMirrorConnector.apk
python android-connector/build_app.py --sdk "C:\Android\android-sdk"
```

### APK Signing Note
- **No signing private keys are included in this repository** (`.gitignore` blocks `.jks` / `.keystore`).
- On first local build, `build_app.py` auto-generates a local debug keystore (`android-connector/signing/debug.jks`, password `android`). **A self-built APK is signed with a different certificate than the official Release APK — uninstall the official one before installing a self-built APK** (uninstalling clears the app's saved pairing keys).
- To release your own signed builds, generate a private keystore and pass `--keystore`, `--ks-pass`, and `--key-alias` to `build_app.py`. Keep the keystore backed up — you can never update installed apps with the same signature without it.

## Repository Layout

```text
LinkMirror/
├── build.py                     # Windows build script (csc + embedded runtime zip)
├── src/                         # PC C# (.NET Framework 4.8 WinForms) sources
│   ├── MainForm.cs              # Main window and core orchestration
│   ├── AddPairDeviceDialog.cs   # Add-device pairing wizard (phone shows code)
│   ├── ConnectorSecurity.cs     # PAIR2 pairing, DPAPI trust store, signed envelopes
│   ├── SecureEnvelope.cs        # Byte-exact envelope crypto (matches Java)
│   └── ...
├── android-connector/           # Android companion app ("LinkMirror") sources
│   ├── java/com/scrcpypad/connector/
│   │   ├── MainActivity.java    # App UI, Root/ADB/USB, pairing, firewall whitelist
│   │   ├── ModeSyncReceiver.java # Local-only USB shell mode-sync bridge (DUMP permission)
│   │   └── ...
│   └── build_app.py             # Gradle-free aapt2 + javac + d8 + apksigner build
├── helper/AppCatalog.java       # Read-only app_process catalog helper
├── resources/                   # Icons, prebuilt AppCatalog.dex, patched scrcpy-server patch
├── scripts/                     # scrcpy download + SHA-256 verification scripts
├── tests/                       # Cross-language unit tests (tests/run_tests.py)
└── docs/                        # Architecture review, protocol security spec, screenshots
```

## FAQ

- **USB device doesn't show up?** Use a data-capable cable (not charge-only), enable USB debugging, and check `adb devices` — if it says `unauthorized`, look for the authorization prompt on the phone.
- **Pair code says expired or locked?** Codes expire after 5 minutes, after 1 successful pairing, or after 5 wrong attempts. Tap **`Get a new pair code`** on the phone dialog to generate a fresh one.
- **Cannot find phone on Wi-Fi or pairing times out?** Ensure both devices are on the same LAN with router AP/client isolation disabled, and allow LinkMirror through Windows Firewall on private networks. If a device is found without a connect port, select it to expand the manual pair-port field.
- **Can someone over the internet control my PC?** LinkMirror only uses LAN UDP (`47823` / `47824`) with signed envelopes. Never port-forward UDP 47823/47824 or the phone's ADB ports to the public internet.

## Contributing & Security
- **Bug reports**: Please open an Issue and attach the redacted zip from `View logs` → `Export Diagnostics`.
- **Pull requests**: Read [`CONTRIBUTING.md`](CONTRIBUTING.md) first — **C# 5 syntax only** for `src/` (built with the legacy .NET Framework 4.8 `csc.exe`) and power-action Dry-run rules.
- **Security vulnerabilities**: Report privately via GitHub Security Advisories following [`SECURITY.md`](SECURITY.md), never in public Issues.

## License & Acknowledgements

Licensed under **[Apache License 2.0](LICENSE)** (matching upstream scrcpy for clean redistribution). See [`NOTICE`](NOTICE) and [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) for third-party notices.

- Mirroring core powered by **[scrcpy](https://github.com/Genymobile/scrcpy)** by Romain Vimont and Genymobile (Apache-2.0). Modified `scrcpy-server` patch for virtual-display audio routing is published in this repository.
- Interaction ideas inspired by **[QtScrcpy](https://github.com/barry-ran/QtScrcpy)** and **[Scrcpy GUI](https://github.com/SimonAKing/scrcpy-gui)** (independent implementation).

If LinkMirror is useful to you, a **Star** ⭐ is much appreciated!
