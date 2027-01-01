#!/usr/bin/env python3
"""Re-hash the installed Rewynd engine files and re-sign integrity.json.

Usage: rebuild-integrity.py [INSTALL_DIR]
Defaults to ~/Library/Application Support/Rewynd/Engine/prefix/drive_c/Rewynd
on macOS. The signing key is engine/scripts/integrity-key.pem next to this file.
"""
import base64
import hashlib
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
KEY = HERE / "integrity-key.pem"
DEFAULT_DIR = Path.home() / "Library/Application Support/Rewynd/Engine/prefix/drive_c/Rewynd"


def sha256_upper(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def sign_raw(integrity: Path) -> str:
    with tempfile.TemporaryDirectory() as td:
        der_path = Path(td) / "sig.der"
        subprocess.run(
            ["openssl", "dgst", "-sha256", "-sign", str(KEY), "-out", str(der_path), str(integrity)],
            check=True,
        )
        der = der_path.read_bytes()
    idx = 2 if not (der[1] & 0x80) else 2 + (der[1] & 0x7F)
    i = idx
    length = der[i + 1]
    r = int.from_bytes(der[i + 2 : i + 2 + length], "big")
    i += 2 + length
    length = der[i + 1]
    s = int.from_bytes(der[i + 2 : i + 2 + length], "big")
    return base64.b64encode(r.to_bytes(32, "big") + s.to_bytes(32, "big")).decode()


def main() -> None:
    install = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_DIR
    integrity = install / "integrity.json"
    if not integrity.exists():
        raise SystemExit(f"missing {integrity}")

    # Keep the legacy assembly-name clone in sync with the branded launcher exe.
    src = install / "RewyndEngine.exe"
    clone = install / "ReTilted-Public.exe"
    if src.exists():
        data = src.read_bytes()
        clone.write_bytes(data)

    manifest = json.loads(integrity.read_text())
    # Both public launcher names are verified; the branded clone must never be
    # a silent, unsigned second executable beside the signed compatibility exe.
    if "ReTilted-Public.exe" in manifest:
        manifest["RewyndEngine.exe"] = manifest["ReTilted-Public.exe"]
    missing = []
    for rel in list(manifest):
        target = install / rel
        if not target.exists():
            missing.append(rel)
            continue
        manifest[rel] = sha256_upper(target)
    if missing:
        print("warning: missing entries:", ", ".join(missing[:10]))
    integrity.write_text(json.dumps(manifest, indent=4, sort_keys=True))
    (install / "integrity.json.sig").write_text(sign_raw(integrity))
    print(f"re-signed {len(manifest)} entries in {integrity}")


if __name__ == "__main__":
    main()
