"""Check that a Mac app's ad-hoc signature matches its files. A mismatch makes macOS say the
downloaded app is damaged. zip_builds.py runs this before it zips the app.

    python tools/check_macos_signature.py ["path/to/Some.app"]

Checks, for the app and every plug-in bundle: each binary's code pages, Info.plist, the
CodeResources list, every file in that list, the nested binaries it names, and files left out of it.
It cannot replace a test on a real Mac.
"""
from __future__ import annotations

import hashlib
import plistlib
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
APP = ROOT / "game" / "Builds" / "macOS" / "Navigating a Noisy Room.app"


def slices(d: bytes) -> list[bytes]:
    if d[:4] == b"\xca\xfe\xba\xbe":
        n = struct.unpack(">I", d[4:8])[0]
        parts = [struct.unpack(">5I", d[8 + 20 * i: 28 + 20 * i]) for i in range(n)]
        return [d[o: o + s] for _, _, o, s, _ in parts]
    return [d] if d[:4] == b"\xcf\xfa\xed\xfe" else []


def code_directory(b: bytes) -> bytes | None:
    p = 32
    for _ in range(struct.unpack("<I", b[16:20])[0]):
        cmd, size = struct.unpack("<II", b[p: p + 8])
        if cmd == 0x1D:
            off, length = struct.unpack("<II", b[p + 8: p + 16])
            sig = b[off: off + length]
            for i in range(struct.unpack(">I", sig[8:12])[0]):
                kind, at = struct.unpack(">II", sig[12 + 8 * i: 20 + 8 * i])
                if kind == 0:
                    return sig[at: at + struct.unpack(">I", sig[at + 4: at + 8])[0]]
        p += size
    return None


def check_binary(f: Path, contents: Path | None, errors: list[str]) -> list[bytes]:
    """Checks one binary (and, for a bundle, what it says about Info.plist and CodeResources); returns its cdhashes."""
    hashes = []
    for b in slices(f.read_bytes()):
        cd = code_directory(b)
        if cd is None:
            errors.append(f"{f}: not signed")
            continue
        hash_at, _, n_special, n_pages, limit = struct.unpack(">5I", cd[16:36])
        size, kind, page = cd[36], cd[37], 1 << cd[39]
        name = {1: "sha1", 2: "sha256"}[kind]

        def slot(k: int) -> bytes:
            return cd[hash_at + size * k: hash_at + size * (k + 1)]

        if any(hashlib.new(name, b[k * page: min((k + 1) * page, limit)]).digest()[:size] != slot(k) for k in range(n_pages)):
            errors.append(f"{f}: code does not match its signature")
        if contents is not None:
            for k, part in ((1, "Info.plist"), (3, "_CodeSignature/CodeResources")):
                if n_special < k or hashlib.new(name, (contents / part).read_bytes()).digest()[:size] != slot(-k):
                    errors.append(f"{contents / part}: does not match the signature (line endings changed?)")
        hashes.append(hashlib.new(name, cd).digest()[:20])
    if not hashes:
        errors.append(f"{f}: no signed code found")
    return hashes


def check_bundle(bundle: Path, errors: list[str]) -> list[bytes]:
    c = bundle / "Contents"
    info = plistlib.loads((c / "Info.plist").read_bytes())
    hashes = check_binary(c / "MacOS" / info["CFBundleExecutable"], c, errors)
    listed = plistlib.loads((c / "_CodeSignature" / "CodeResources").read_bytes())
    nested = []
    for group in ("files", "files2"):
        for name, v in listed.get(group, {}).items():
            f = c / name
            if isinstance(v, dict) and "cdhash" in v:
                nested.append(name)
                inner = check_bundle(f, errors) if f.is_dir() else check_binary(f, None, errors)
                if v["cdhash"] not in inner:
                    errors.append(f"{f}: is not the signed version")
                continue
            if not f.is_file():
                errors.append(f"{f}: missing")
                continue
            d = f.read_bytes()
            want = {"hash": v} if isinstance(v, bytes) else v
            if ("hash" in want and hashlib.sha1(d).digest() != want["hash"]) or \
               ("hash2" in want and hashlib.sha256(d).digest() != want["hash2"]):
                errors.append(f"{f}: changed after signing")
    for f in c.rglob("*"):
        rel = f.relative_to(c).as_posix()
        own = rel == "Info.plist" or rel.startswith("_CodeSignature/") or rel == "MacOS/" + info["CFBundleExecutable"]
        if f.is_file() and not own and rel not in listed.get("files2", {}) and not any(rel.startswith(n + "/") for n in nested):
            errors.append(f"{f}: not covered by the signature")
    return hashes


def check(app: Path) -> list[str]:
    errors: list[str] = []
    check_bundle(app, errors)
    return errors


if __name__ == "__main__":
    target = Path(sys.argv[1]) if len(sys.argv) > 1 else APP
    problems = check(target)
    print("\n".join(problems) if problems else f"ok   {target.name}: the signature matches every file")
    raise SystemExit(1 if problems else 0)
