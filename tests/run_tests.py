#!/usr/bin/env python3
"""Cross-language unit & security tests for LinkMirror (standard library only).

What it verifies:
1. Python (hashlib/hmac) generates reference vectors -> both the C# and Java implementations
   must produce byte-identical KDF keys, pair proofs and wire envelopes.
2. C# ConnectorSecurity real UDP pairing, rate/lifecycle rules, DPAPI encrypted-at-rest store,
   envelope replay rejection, tamper rejection, reload and immediate revocation.
3. C# device tool input validation (path traversal, shell injection), flags, and diagnostic zip redaction.

All temporary files live under build/test-runs/ inside the repository and are cleaned automatically
on success (kept on failure for debugging).

Usage:
  python tests/run_tests.py
"""
from __future__ import annotations

import hashlib
import hmac
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "src"
WORK = ROOT / "build" / "test-runs" / ("run-" + str(os.getpid()))


def make_expected_tsv(path: Path) -> None:
    salt = bytes.fromhex("00112233445566778899aabbccddeeff")
    rows = []
    for code in ("123456", "999999", "100000"):
        buf = ("ScrcpyPad-PSK-v1:" + code).encode("utf-8") + salt
        h = hashlib.sha256(buf).digest()
        for _ in range(9999):
            h = hashlib.sha256(h + buf).digest()
        hm = lambda msg: hmac.new(h, msg.encode("utf-8"), hashlib.sha256).hexdigest()
        rows.append(f"KEY\t{code}\t{h.hex()}")
        ts = 1735100000123
        proof = hm(f"PAIR_OK\n{salt.hex()}\n0123456789abcdef\naabbccddeeff001122334455\nffeeddccbbaa998877665544\n{ts}")
        rows.append(f"PROOF\t{code}\t{proof}")
        inner = "SCRCPYPAD_REQUEST v1 seq=42 action=open_usb"
        nonce = "00112233445566778899aabb"
        mac = hm(f"v2\n0123456789abcdef\n{ts}\n{nonce}\n{inner}")
        rows.append(f"WRAP\t{code}\tSCRCPYPAD2 {inner} | kid=0123456789abcdef | ts={ts} | nonce={nonce} | mac={mac}")
    path.write_text("\n".join(rows) + "\n", encoding="utf-8")


def run_checked(cmd: list[str], env: dict[str, str], cwd: Path) -> None:
    print("+ " + " ".join(cmd))
    subprocess.run(cmd, env=env, cwd=str(cwd), check=True)


def find_csc() -> Path:
    windir = Path(os.environ.get("SystemRoot", r"C:\Windows"))
    csc = windir / "Microsoft.NET" / "Framework64" / "v4.0.30319" / "csc.exe"
    if not csc.is_file():
        raise SystemExit(f"csc.exe not found at {csc} (requires Windows .NET Framework 4.8).")
    return csc


def run_csharp(temp_root: Path, tsv: Path) -> None:
    csc = find_csc()
    out_exe = temp_root / "SecurityAndToolsTests.exe"
    refs = [
        "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll",
        "System.Web.Extensions.dll", "System.Security.dll",
        "System.IO.Compression.dll", "System.IO.Compression.FileSystem.dll",
    ]
    sources = [
        "Models.cs", "UsbDeviceService.cs", "AdbService.cs", "RuntimeSupport.cs", "DataPaths.cs",
        "SecureEnvelope.cs", "ConnectorSecurity.cs", "DeviceToolsService.cs", "DiagnosticsService.cs",
        "AppCatalogService.cs",
    ]
    cmd = [str(csc), "/nologo", "/target:exe", "/platform:x64", "/optimize+", "/codepage:65001",
           "/warn:4", f"/out:{out_exe}"] + [f"/reference:{r}" for r in refs] + [str(SRC / s) for s in sources] + [str(ROOT / "tests" / "csharp" / "SecurityAndToolsTests.cs")]
    run_checked(cmd, os.environ.copy(), ROOT)

    env = os.environ.copy()
    env["SCRCPYPAD_DATA_DIR"] = str(temp_root / "data")
    run_checked([str(out_exe), str(temp_root), str(tsv)], env, ROOT)


def run_java(temp_root: Path, tsv: Path) -> bool:
    java_home = os.environ.get("JAVA_HOME")
    javac = Path(java_home) / "bin" / "javac.exe" if java_home else Path(shutil.which("javac") or "")
    java = Path(java_home) / "bin" / "java.exe" if java_home else Path(shutil.which("java") or "")
    if not javac.is_file() or not java.is_file():
        print("[skip] JDK not found; Java JVM vector check skipped (C# and Python checks still ran).")
        return False
    classes = temp_root / "java-classes"
    classes.mkdir(parents=True, exist_ok=True)
    pkg = ROOT / "android-connector" / "java" / "com" / "scrcpypad" / "connector"
    sources = [str(pkg / "SecureEnvelope.java"), str(pkg / "UsbNetworkTruth.java"),
               str(ROOT / "tests" / "java" / "SecureEnvelopeJvmTest.java"),
               str(ROOT / "tests" / "java" / "UsbNetworkTruthJvmTest.java")]
    run_checked([str(javac), "-encoding", "UTF-8", "-d", str(classes)] + sources, os.environ.copy(), ROOT)
    run_checked([str(java), "-cp", str(classes), "SecureEnvelopeJvmTest", str(tsv)], os.environ.copy(), ROOT)
    run_checked([str(java), "-cp", str(classes), "UsbNetworkTruthJvmTest"], os.environ.copy(), ROOT)
    return True


def main() -> int:
    if WORK.exists():
        shutil.rmtree(WORK)
    WORK.mkdir(parents=True, exist_ok=True)
    tsv = WORK / "expected.tsv"
    make_expected_tsv(tsv)
    print(f"Test workspace: {WORK}")
    try:
        run_csharp(WORK, tsv)
        java_ran = run_java(WORK, tsv)
        print("\n== SUMMARY ==")
        print("C# crypto / DPAPI security / tools / diagnostics tests: PASSED")
        print("Java envelope cross-language vectors: " + ("PASSED" if java_ran else "SKIPPED (no JDK)"))
        print("All executed test suites passed.")
        shutil.rmtree(WORK, ignore_errors=True)
        return 0
    except subprocess.CalledProcessError as ex:
        print(f"\nTEST FAILED (exit code {ex.returncode}). Debug artifacts kept in: {WORK}", file=sys.stderr)
        return ex.returncode or 1


if __name__ == "__main__":
    raise SystemExit(main())
