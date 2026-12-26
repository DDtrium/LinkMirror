#!/usr/bin/env python3
"""Build LinkMirror.exe (single-file .NET Framework 4.8 WinForms app, embeds scrcpy 5.1 runtime).

Usage:
  python build.py --scrcpy-dir D:/path/to/scrcpy-win64-v5.1
  SCRCPY_DIR=D:/path/to/scrcpy-win64-v5.1 python build.py
"""
from __future__ import annotations

import argparse
import hashlib
import os
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SRC = ROOT / "src"
BUILD = ROOT / "build"
DIST = ROOT / "dist"
OUT = DIST / "LinkMirror.exe"
ICON = ROOT / "resources" / "ScrcpyPad.ico"
PATCHED_SCRCPY_SERVER = ROOT / "resources" / "ScrcpyAudioUid" / "scrcpy-server"
WHOLE_ICON_PNG = ROOT / "resources" / "ScrcpyPadWhole.png"
CSC = Path(os.environ.get("SystemRoot", r"C:\Windows")) / "Microsoft.NET" / "Framework64" / "v4.0.30319" / "csc.exe"

# Only upstream scrcpy 5.1 release files; patched scrcpy-server and custom icons below
# replace the corresponding entries intentionally. Runtime zip internal name stays
# compatible with RuntimeManager's resource key.
RUNTIME_FILES = [
    "adb.exe",
    "AdbWinApi.dll",
    "AdbWinUsbApi.dll",
    "avcodec-63.dll",
    "avformat-63.dll",
    "avutil-61.dll",
    "disconnected.png",
    "libusb-1.0.dll",
    "LICENSE.txt",
    "open_a_terminal_here.bat",
    "scrcpy-noconsole.vbs",
    "scrcpy-server",
    "scrcpy.exe",
    "scrcpy.png",
    "SDL3.dll",
    "swresample-7.dll",
]

SOURCE_FILES = [
    "DataPaths.cs",
    "Theme.cs",
    "ModernControls.cs",
        "Models.cs",
        "L10n.cs",
    "RuntimeSupport.cs",
    "AdbService.cs",
    "SecureEnvelope.cs",
    "ConnectorSecurity.cs",
    "UsbDeviceService.cs",
    "AddPairDeviceDialog.cs",
    "DeviceToolsService.cs",
    "DeviceToolboxDialogs.cs",
    "DiagnosticsService.cs",
    "AppCatalogService.cs",
    "Dialogs.cs",
    "WindowOverlays.cs",
    "MainForm.cs",
    "Program.cs",
]

REFERENCES = [
    "System.dll",
    "System.Core.dll",
    "System.Drawing.dll",
    "System.Windows.Forms.dll",
    "System.Web.Extensions.dll",
    "System.Security.dll",
    "System.IO.Compression.dll",
    "System.IO.Compression.FileSystem.dll",
]


def resolve_scrcpy_dir(explicit: str | None = None) -> Path:
    candidates: list[Path] = []
    if explicit:
        candidates.append(Path(explicit))
    if os.environ.get("SCRCPY_DIR"):
        candidates.append(Path(os.environ["SCRCPY_DIR"]))
    candidates.append(ROOT / "runtime" / "scrcpy-5.1")
    candidates.append(ROOT / "tools" / "scrcpy-5.1")
    for path in candidates:
        if (path / "scrcpy.exe").is_file() and (path / "adb.exe").is_file():
            return path.resolve()
    raise SystemExit(
        "未找到 scrcpy 5.1 运行时目录。请下载官方 scrcpy 5.1 Windows x64 包解压后，\n"
        "使用 python build.py --scrcpy-dir <目录> 或设置环境变量 SCRCPY_DIR 指定。"
    )


def build_runtime_zip(scrcpy_dir: Path) -> Path:
    zip_path = BUILD / "ScrcpyPad.runtime.zip"
    if zip_path.exists():
        zip_path.unlink()
    icon_source = ROOT / "resources" / "ScrcpyPad.png"
    if not WHOLE_ICON_PNG.is_file():
        raise SystemExit(f"missing whole mirror icon: {WHOLE_ICON_PNG}")
    if not icon_source.is_file():
        raise SystemExit(f"missing window icon: {icon_source}")
    disconnected_source = scrcpy_dir / "disconnected.png"
    if not disconnected_source.is_file():
        raise SystemExit(f"missing scrcpy disconnected icon: {disconnected_source}")
    helper_dex = ROOT / "resources" / "AppCatalog.dex"
    if not helper_dex.is_file():
        raise SystemExit(f"missing app catalog helper: {helper_dex}")
    if not PATCHED_SCRCPY_SERVER.is_file():
        raise SystemExit(f"missing patched scrcpy server: {PATCHED_SCRCPY_SERVER}")

    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for name in RUNTIME_FILES:
            # Ship the audio-UID-filter patched 5.1 server; all other runtime files stay
            # the unmodified official 5.1 release.
            source = PATCHED_SCRCPY_SERVER if name == "scrcpy-server" else scrcpy_dir / name
            if not source.is_file():
                raise SystemExit(f"missing scrcpy runtime file: {source}")
            zf.write(source, name)
        zf.write(helper_dex, "AppCatalog.dex")
        zf.write(icon_source, "icons/scrcpy.png")
        zf.write(WHOLE_ICON_PNG, "icons/whole-mirror.png")
        zf.write(disconnected_source, "icons/disconnected.png")

    with zipfile.ZipFile(zip_path) as zf:
        bad = zf.testzip()
        if bad:
            raise SystemExit(f"runtime zip corrupted: {bad}")
        names = zf.namelist()
        missing = [n for n in RUNTIME_FILES if n not in names]
        for extra in ("AppCatalog.dex", "icons/scrcpy.png", "icons/whole-mirror.png", "icons/disconnected.png"):
            if extra not in names:
                missing.append(extra)
        if missing:
            raise SystemExit(f"runtime zip missing entries: {missing}")
        embedded_server_hash = hashlib.sha256(zf.read("scrcpy-server")).hexdigest()
        expected_server_hash = hashlib.sha256(PATCHED_SCRCPY_SERVER.read_bytes()).hexdigest()
        if embedded_server_hash != expected_server_hash:
            raise SystemExit("runtime zip scrcpy-server does not match the patched audio server")
        print(f"patched scrcpy-server: {PATCHED_SCRCPY_SERVER.stat().st_size} bytes, sha256={expected_server_hash}")

    digest = hashlib.sha256(zip_path.read_bytes()).hexdigest()
    print(f"runtime zip: {zip_path.name} ({zip_path.stat().st_size} bytes), sha256={digest}")
    return zip_path


def strip_zone_identifier(path: Path) -> None:
    try:
        os.remove(str(path) + ":Zone.Identifier")
        print(f"cleared Zone.Identifier from {path.name}")
    except OSError:
        pass


def main() -> int:
    parser = argparse.ArgumentParser(description="Build LinkMirror (Windows .NET Framework 4.8)")
    parser.add_argument("--scrcpy-dir", default=None, help="Path to extracted official scrcpy 5.1 Windows x64 directory")
    parser.add_argument("--check", action="store_true", help="Compile to build/check/ without touching dist/")
    args = parser.parse_args()

    scrcpy_dir = resolve_scrcpy_dir(args.scrcpy_dir)
    out_dir = BUILD / "check" if args.check else DIST
    out_exe = out_dir / "LinkMirror.exe"

    if not CSC.is_file():
        raise SystemExit(f"csc.exe not found: {CSC}")
    if not ICON.is_file():
        raise SystemExit(f"missing application icon: {ICON}")
    for name in SOURCE_FILES:
        if not (SRC / name).is_file():
            raise SystemExit(f"missing source file: {SRC / name}")

    BUILD.mkdir(parents=True, exist_ok=True)
    out_dir.mkdir(parents=True, exist_ok=True)
    runtime_zip = build_runtime_zip(scrcpy_dir)
    if out_exe.exists():
        out_exe.unlink()

    args_list = [
        str(CSC),
        "/nologo",
        "/target:winexe",
        "/platform:x64",
        "/optimize+",
        "/codepage:65001",
        "/warn:4",
        f"/out:{out_exe}",
        f"/resource:{runtime_zip},ScrcpyPad.runtime.zip",
        f"/resource:{WHOLE_ICON_PNG},ScrcpyWholeMirror.png",
        f"/win32icon:{ICON}",
    ]
    args_list.extend(f"/reference:{ref}" for ref in REFERENCES)
    args_list.extend(str(SRC / name) for name in SOURCE_FILES)
    print("compiling LinkMirror.exe ...")
    proc = subprocess.run(args_list, cwd=str(ROOT))
    if proc.returncode != 0:
        print(f"csc failed with exit code {proc.returncode}", file=sys.stderr)
        return proc.returncode
    if not out_exe.is_file():
        raise SystemExit("build reported success but exe is missing")

    strip_zone_identifier(out_exe)
    # Run at normal user integrity (Medium). Windows blocks sleep/shutdown power APIs
    # from Low-integrity processes even when SeShutdownPrivilege is enabled. DataPaths
    # keeps an existing ScrcpyManager-data folder portable.
    integrity = subprocess.run(["icacls", str(out_exe), "/setintegritylevel", "Medium"], cwd=str(ROOT))
    if integrity.returncode != 0:
        print(f"icacls failed with exit code {integrity.returncode}", file=sys.stderr)
        return integrity.returncode

    digest = hashlib.sha256(out_exe.read_bytes()).hexdigest()
    print(f"built {out_exe} ({out_exe.stat().st_size} bytes, {out_exe.stat().st_size / 1024 / 1024:.1f} MiB)")
    print(f"sha256 {digest}")
    (out_dir / (out_exe.name + ".sha256")).write_text(f"{digest}  {out_exe.name}\n", encoding="utf-8", newline="\n")
    strip_zone_identifier(out_dir / (out_exe.name + ".sha256"))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
