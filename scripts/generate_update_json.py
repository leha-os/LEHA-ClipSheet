#!/usr/bin/env python3
# Copyright (c) 2026 LEHA. Licensed under the MIT License.
# Generates update.json with verified SHA-256 checksums for ClipSheet.apk and ClipSheet-Setup.exe.

import argparse
import hashlib
import json
from pathlib import Path


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest().lower()


def main() -> None:
    parser = argparse.ArgumentParser(description="Generate LEHA ClipSheet update.json with SHA-256 checksums.")
    parser.add_argument("--version-code", type=int, required=True)
    parser.add_argument("--version-name", required=True)
    parser.add_argument("--release-date", required=True)
    parser.add_argument("--apk-url", required=True)
    parser.add_argument("--exe-url", required=True)
    parser.add_argument("--apk-file", type=Path, default=None)
    parser.add_argument("--exe-file", type=Path, default=None)
    parser.add_argument("--highlights", nargs="*", default=[
        "Reliability and performance improvements across Windows and Android",
        "Verified SHA-256 release packaging"
    ])
    parser.add_argument("--force-update", action="store_true")
    parser.add_argument("--output", type=Path, default=Path("update.json"))
    args = parser.parse_args()

    apk_sha = sha256_file(args.apk_file) if args.apk_file and args.apk_file.exists() else ""
    exe_sha = sha256_file(args.exe_file) if args.exe_file and args.exe_file.exists() else ""

    manifest = {
        "versionCode": args.version_code,
        "versionName": args.version_name,
        "releaseDate": args.release_date,
        "highlights": args.highlights,
        "apkUrl": args.apk_url,
        "exeUrl": args.exe_url,
        "sha256": apk_sha or exe_sha,
        "apkSha256": apk_sha,
        "exeSha256": exe_sha,
        "forceUpdate": bool(args.force_update),
    }

    args.output.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"Generated {args.output} (apkSha256={apk_sha[:12]}..., exeSha256={exe_sha[:12]}...)")


if __name__ == "__main__":
    main()
