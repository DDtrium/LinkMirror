#!/usr/bin/env python3
"""Download official scrcpy 5.1 Windows x64 runtime and verify its SHA-256.

The official SHA-256 is pinned from Genymobile/scrcpy GitHub Release v5.1 so the download
is verified even when fetched through a mirror URL. No third-party Python packages needed.

Usage:
  python scripts/fetch_scrcpy.py
  python scripts/fetch_scrcpy.py --dest D:/runtimes/scrcpy-5.1
  python scripts/fetch_scrcpy.py --url <mirror-zip-url>   # hash is still enforced!
"""
from __future__ import annotations

import argparse
import hashlib
import shutil
import urllib.request
import zipfile
from pathlib import Path

OFFICIAL_URL = "https://github.com/Genymobile/scrcpy/releases/download/v5.1/scrcpy-win64-v5.1.zip"
OFFICIAL_SHA256 = "c605b06a5875f54dcceecc499dcee0eca0e3102ecfacf738660c12dbcbdc78d4"
ROOT = Path(__file__).resolve().parent.parent


def sha256_of(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def main() -> int:
    parser = argparse.ArgumentParser(description="Fetch and verify official scrcpy 5.1 (win64)")
    parser.add_argument("--dest", default=str(ROOT / "runtime" / "scrcpy-5.1"), help="Target directory for extracted scrcpy files")
    parser.add_argument("--url", default=OFFICIAL_URL, help="Optional mirror URL (SHA-256 check is always enforced)")
    args = parser.parse_args()

    dest = Path(args.dest).resolve()
    work = dest.parent
    work.mkdir(parents=True, exist_ok=True)
    zip_path = work / "scrcpy-win64-v5.1.download.zip"

    print(f"Downloading {args.url} ...")
    req = urllib.request.Request(args.url, headers={"User-Agent": "LinkMirror-fetch-scrcpy/1.0"})
    with urllib.request.urlopen(req, timeout=120) as resp, zip_path.open("wb") as out:
        shutil.copyfileobj(resp, out, length=1024 * 256)

    digest = sha256_of(zip_path)
    print(f"Downloaded sha256={digest}")
    if digest != OFFICIAL_SHA256:
        try:
            zip_path.unlink()
        except OSError:
            pass
        raise SystemExit(f"SHA-256 mismatch! Expected {OFFICIAL_SHA256}, got {digest}. Refusing to use unverified runtime.")

    with zipfile.ZipFile(zip_path) as zf:
        bad = zf.testzip()
        if bad:
            raise SystemExit(f"Zip integrity check failed at {bad}")
        # Reject any unsafe relative paths inside archive (zip-slip protection).
        for name in zf.namelist():
            target = (work / name).resolve()
            if work not in target.parents and target != work:
                raise SystemExit(f"Unsafe archive entry path: {name}")
        if dest.exists():
            shutil.rmtree(dest)
        zf.extractall(work)

    extracted = work / "scrcpy-win64-v5.1"
    if not extracted.is_dir():
        raise SystemExit("Archive did not contain expected scrcpy-win64-v5.1 folder")
    extracted.rename(dest)
    try:
        zip_path.unlink()
    except OSError:
        pass

    for required in ("scrcpy.exe", "adb.exe", "scrcpy-server", "LICENSE.txt"):
        if not (dest / required).is_file():
            raise SystemExit(f"Extracted runtime missing {required}")
    print(f"Verified and extracted to: {dest}")
    print(f"Build with: python build.py --scrcpy-dir \"{dest}\"")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
