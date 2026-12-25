#!/usr/bin/env python3
"""Rebuild resources/AppCatalog.dex from helper/AppCatalog.java source.

LinkMirror runs this small helper on Android via `app_process` (never installs an APK for
listing apps). It only needs android.jar (SDK platform) and d8 (build-tools) plus a JDK.

Usage:
  python scripts/build_helper_dex.py --sdk D:/path/to/android-sdk
"""
from __future__ import annotations

import argparse
import os
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def find_java() -> Path:
    home = os.environ.get("JAVA_HOME")
    if home and (Path(home) / "bin" / "javac.exe").is_file():
        return Path(home)
    raise SystemExit("JAVA_HOME is not set to a JDK 17 directory (javac.exe not found).")


def main() -> int:
    parser = argparse.ArgumentParser(description="Rebuild AppCatalog.dex from Java source")
    parser.add_argument("--sdk", default=os.environ.get("ANDROID_SDK_ROOT") or os.environ.get("ANDROID_HOME"), help="Android SDK root")
    parser.add_argument("--out", default=str(ROOT / "resources" / "AppCatalog.dex"), help="Output .dex path")
    args = parser.parse_args()
    if not args.sdk:
        raise SystemExit("Pass --sdk or set ANDROID_SDK_ROOT / ANDROID_HOME.")

    sdk = Path(args.sdk)
    platforms = sorted((sdk / "platforms").glob("android-*/android.jar"), reverse=True)
    d8s = sorted((sdk / "build-tools").glob("*/d8.bat"), reverse=True)
    if not platforms or not d8s:
        raise SystemExit("SDK must contain at least one platform (android.jar) and build-tools (d8.bat).")
    android_jar = platforms[0]
    d8_bat = d8s[0]
    java_home = find_java()

    work = ROOT / "build" / "helper-dex"
    if work.exists():
        shutil.rmtree(work)
    classes = work / "classes"
    dex_dir = work / "dex"
    classes.mkdir(parents=True)
    dex_dir.mkdir(parents=True)

    src = ROOT / "helper" / "AppCatalog.java"
    subprocess.run([str(java_home / "bin" / "javac.exe"), "-encoding", "UTF-8", "-source", "8", "-target", "8",
                    "-classpath", str(android_jar), "-d", str(classes), str(src)], check=True)
    jar_file = work / "classes.jar"
    subprocess.run([str(java_home / "bin" / "jar.exe"), "cf", str(jar_file), "-C", str(classes), "."], check=True)

    cmd = f'call "{d8_bat}" --lib "{android_jar}" --min-api 26 --output "{dex_dir}" "{jar_file}"'
    subprocess.run(cmd, shell=True, check=True)

    dex = dex_dir / "classes.dex"
    if not dex.is_file():
        raise SystemExit("d8 did not produce classes.dex")
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(dex, out)
    print(f"Wrote {out} ({out.stat().st_size} bytes, entry class com.scrcpymanager.catalog.AppCatalog)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
