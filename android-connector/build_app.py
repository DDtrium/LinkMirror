#!/usr/bin/env python3
"""Build ScrcpyPad Connector APK using Android SDK build-tools (no Gradle).

Requirements:
  - JDK 17 (javac/keytool)
  - Android SDK Platform 36 and Build-Tools 36.0.0
    (--sdk, ANDROID_SDK_ROOT/ANDROID_HOME, or the persistent tools/android-sdk in this repo;
     legacy build/android-app/sdk is still accepted)

Usage:
  python android-connector/build_app.py [--sdk D:\\path\\to\\sdk]
"""

from __future__ import annotations

import argparse
import hashlib
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
PLATFORM = "android-36"
BUILD_TOOLS = "36.0.0"
KEY_ALIAS = "scrcpypad"
KEY_PASS = "android"
APK_NAME = "LinkMirrorConnector.apk"


def find_sdk(explicit: str | None) -> Path:
    candidates = []
    if explicit:
        candidates.append(Path(explicit))
    for name in ("ANDROID_SDK_ROOT", "ANDROID_HOME"):
        if os.environ.get(name):
            candidates.append(Path(os.environ[name]))
    # Kept in the project so repeated builds do not download the SDK again.
    candidates.append(ROOT / "tools" / "android-sdk")
    candidates.append(ROOT / "build" / "android-app" / "sdk")
    for path in candidates:
        if (path / "platforms" / PLATFORM / "android.jar").is_file() and (path / "build-tools" / BUILD_TOOLS / "aapt2.exe").is_file():
            return path.resolve()
    raise SystemExit("Android SDK (platform %s + build-tools %s) not found; pass --sdk or set ANDROID_SDK_ROOT." % (PLATFORM, BUILD_TOOLS))


def find_java_home() -> Path:
    env_home = os.environ.get("JAVA_HOME")
    if env_home and (Path(env_home) / "bin" / "javac.exe").is_file():
        return Path(env_home)
    try:
        output = subprocess.check_output(["java", "-XshowSettings:properties", "-version"], stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
    except Exception as exc:
        raise SystemExit("JDK not found; install JDK 17 and set JAVA_HOME: %s" % exc)
    match = re.search(r"java\.home\s*=\s*(.+)", output)
    if not match:
        raise SystemExit("Could not determine java.home")
    java_home = Path(match.group(1).strip())
    if not (java_home / "bin" / "javac.exe").is_file():
        raise SystemExit("A JDK (not just JRE) is required: %s" % java_home)
    return java_home


def run(command: list[str], env: dict[str, str], cwd: Path | None = None) -> None:
    print("+ " + " ".join(str(x) for x in command))
    result = subprocess.run(command, cwd=str(cwd) if cwd else None, env=env)
    if result.returncode != 0:
        raise SystemExit("Command failed with exit code %d" % result.returncode)


def run_bat(bat: Path, args: list[str], env: dict[str, str]) -> None:
    line = 'call "%s" %s' % (bat, " ".join('"%s"' % a for a in args))
    print("+ " + line)
    result = subprocess.run(line, env=env, shell=True)
    if result.returncode != 0:
        raise SystemExit("Command failed with exit code %d" % result.returncode)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def main() -> int:
    parser = argparse.ArgumentParser(description="Build ScrcpyPad Connector APK")
    parser.add_argument("--sdk", default=None, help="Android SDK root")
    parser.add_argument("--keystore", default=None, help="Optional release keystore (.jks/.keystore); omitted uses local gitignored signing/debug.jks")
    parser.add_argument("--ks-pass", default=None, help="Keystore password (or LINKMIRROR_KS_PASS env)")
    parser.add_argument("--key-pass", default=None, help="Key password (defaults to keystore password)")
    parser.add_argument("--key-alias", default=None, help="Key alias (defaults to scrcpypad)")
    args = parser.parse_args()

    sdk = find_sdk(args.sdk)
    java_home = find_java_home()
    env = os.environ.copy()
    env["JAVA_HOME"] = str(java_home)
    env["PATH"] = str(java_home / "bin") + os.pathsep + env.get("PATH", "")

    platform_jar = sdk / "platforms" / PLATFORM / "android.jar"
    tools = sdk / "build-tools" / BUILD_TOOLS
    work = ROOT / "build" / "android-app" / "work"
    if work.exists():
        shutil.rmtree(work)
    classes = work / "classes"
    gen = work / "gen"
    dex = work / "dex"
    for folder in (classes, gen, dex):
        folder.mkdir(parents=True, exist_ok=True)

    compiled_res = work / "compiled_res.zip"
    resources_apk = work / "resources.apk"
    unsigned_apk = work / "unsigned.apk"
    aligned_apk = work / "aligned.apk"

    run([str(tools / "aapt2.exe"), "compile", "--dir", str(HERE / "res"), "-o", str(compiled_res)], env)
    run([str(tools / "aapt2.exe"), "link", "-o", str(resources_apk), "-I", str(platform_jar), "--manifest", str(HERE / "AndroidManifest.xml"), "-R", str(compiled_res), "--java", str(gen), "--auto-add-overlay"], env)

    java_sources = sorted(str(p) for p in (HERE / "java").rglob("*.java")) + sorted(str(p) for p in gen.rglob("*.java"))
    run([str(java_home / "bin" / "javac.exe"), "-encoding", "UTF-8", "-source", "8", "-target", "8", "-Xlint:-options", "-classpath", str(platform_jar), "-d", str(classes)] + java_sources, env)

    class_files = sorted(str(p) for p in classes.rglob("*.class"))
    if not class_files:
        raise SystemExit("javac produced no .class files")
    # Package compiled classes into a single jar before invoking d8 so the command line
    # never exceeds Windows cmd.exe's 8191-character limit on deep project paths.
    classes_jar = work / "classes-input.jar"
    if classes_jar.exists():
        classes_jar.unlink()
    run([str(java_home / "bin" / "jar.exe"), "cf", str(classes_jar), "-C", str(classes), "."], env)
    run_bat(tools / "d8.bat", ["--lib", str(platform_jar), "--min-api", "26", "--output", str(dex), str(classes_jar)], env)
    dex_file = dex / "classes.dex"
    if not dex_file.is_file():
        raise SystemExit("d8 did not produce classes.dex")

    shutil.copyfile(resources_apk, unsigned_apk)
    with zipfile.ZipFile(unsigned_apk, "a", zipfile.ZIP_DEFLATED) as archive:
        archive.write(dex_file, "classes.dex")
    run([str(tools / "zipalign.exe"), "-f", "4", str(unsigned_apk), str(aligned_apk)], env)

    signing_dir = HERE / "signing"
    signing_dir.mkdir(exist_ok=True)
    keystore = Path(args.keystore) if args.keystore else signing_dir / "debug.jks"
    key_pass = args.ks_pass or os.environ.get("LINKMIRROR_KS_PASS") or KEY_PASS
    key_alias = args.key_alias or KEY_ALIAS
    key_keypass = args.key_pass or key_pass
    if not keystore.is_file():
        if args.keystore:
            raise SystemExit("Specified keystore does not exist: %s" % keystore)
        run([str(java_home / "bin" / "keytool.exe"), "-genkeypair", "-keystore", str(keystore), "-storetype", "PKCS12", "-storepass", key_pass, "-keypass", key_keypass, "-alias", key_alias, "-keyalg", "RSA", "-keysize", "2048", "-validity", "10000", "-dname", "CN=LinkMirror Local Debug,O=LinkMirror,C=CN"], env)

    dist = ROOT / "dist"
    dist.mkdir(exist_ok=True)
    output = dist / APK_NAME
    run_bat(tools / "apksigner.bat", ["sign", "--v4-signing-enabled", "false", "--ks", str(keystore), "--ks-key-alias", key_alias, "--ks-pass", "pass:" + key_pass, "--key-pass", "pass:" + key_keypass, "--out", str(output), str(aligned_apk)], env)
    run_bat(tools / "apksigner.bat", ["verify", "--verbose", "--print-certs", str(output)], env)
    (dist / (APK_NAME + ".sha256")).write_text("%s  %s\n" % (sha256(output), APK_NAME), encoding="utf-8")
    print("Built %s (%d bytes), sha256=%s" % (output, output.stat().st_size, sha256(output)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
