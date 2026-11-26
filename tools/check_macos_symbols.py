"""Check the macOS build's native plugins for symbols that macOS 10.15 Catalina does not have.

    python tools/check_macos_symbols.py                       # checks game/Builds/macOS/*.app
    python tools/check_macos_symbols.py path/to/lib.dylib ... # or specific Mach-O files

Why: Steam Audio 4.7.0+ (incl. 4.8.1) declares macOS 10.13 as its minimum, but its phonon
library imports libc++ fstream/stringstream instantiations that only newer macOS ships.
On Catalina dlopen fails with
    Symbol not found: __ZTTNSt3__114basic_ifstreamIcNS_11char_traitsIcEEEE
and Unity reports DllNotFoundException: phonon. This script parses the x86_64 slice
(no Xcode needed) and flags libc++ imports on a deny-list, plus a minimum-OS above 10.15.
Exit code 1 if anything is flagged.
"""
from __future__ import annotations

import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TARGET = (10, 15)
CPU_X86_64 = 0x01000007

# libc++ symbols that are NOT exported by Catalina's /usr/lib/libc++.1.dylib (or are newer-only).
DENY = [
    r"basic_ifstream", r"basic_ofstream", r"basic_fstream", r"basic_filebuf",     # fstream explicit instantiations
    r"__ZTTNSt3__1\d+basic_(o|i)?stringstream", r"__ZTVNSt3__1\d+basic_(o|i)?stringstream",
    r"__ZTVNSt3__115basic_stringbuf",
    r"__libcpp_verbose_abort", r"to_chars", r"from_chars", r"__shared_mutex", r"__fs10filesystem",
    r"__ZNSt3__13pmr", r"bad_variant_access", r"bad_optional_access", r"bad_any_cast",
    r"__ZNSt3__118shared_timed_mutex", r"__ZNSt3__120__libcpp_atomic_wait", r"__cxx_atomic_notify",
]


def slices(data: bytes):
    magic = struct.unpack(">I", data[:4])[0]
    if magic == 0xCAFEBABE:
        n = struct.unpack(">I", data[4:8])[0]
        for i in range(n):
            cpu, _sub, off, _size, _al = struct.unpack(">5I", data[8 + 20 * i: 28 + 20 * i])
            yield cpu, off
    elif struct.unpack("<I", data[:4])[0] == 0xFEEDFACF:
        yield struct.unpack("<I", data[4:8])[0], 0


def analyse(data: bytes, off: int):
    _m, _cpu, _sub, _ft, ncmds, _sz, _fl, _r = struct.unpack("<8I", data[off: off + 32])
    p = off + 32
    libs, minos, sym, dys = [], None, None, None
    for _ in range(ncmds):
        cmd, size = struct.unpack("<2I", data[p: p + 8])
        if cmd == 0x2:
            sym = struct.unpack("<4I", data[p + 8: p + 24])
        elif cmd == 0xB:
            dys = struct.unpack("<18I", data[p + 8: p + 80])
        elif cmd in (0xC, 0x80000018, 0x8000001F):
            no = struct.unpack("<I", data[p + 8: p + 12])[0]
            libs.append(data[p + no: p + size].split(b"\0")[0].decode())
        elif cmd == 0x24:  # LC_VERSION_MIN_MACOSX
            v = struct.unpack("<I", data[p + 8: p + 12])[0]
            minos = (v >> 16, (v >> 8) & 0xFF)
        elif cmd == 0x32:  # LC_BUILD_VERSION
            v = struct.unpack("<I", data[p + 12: p + 16])[0]
            minos = (v >> 16, (v >> 8) & 0xFF)
        p += size
    imports = []
    if sym and dys:
        symoff, _n, stroff, _ss = sym
        for k in range(dys[4], dys[4] + dys[5]):
            e = off + symoff + 16 * k
            strx, _t, _s, desc, _v = struct.unpack("<IBBHQ", data[e: e + 16])
            lib = (desc >> 8) & 0xFF
            a = off + stroff + strx
            name = data[a: data.index(b"\0", a)].decode(errors="replace")
            imports.append((libs[lib - 1] if 0 < lib <= len(libs) else "?", name))
    return minos, imports


def check(path: Path) -> list[str]:
    data = path.read_bytes()
    problems = []
    for cpu, off in slices(data):
        if cpu != CPU_X86_64:
            continue
        minos, imports = analyse(data, off)
        if minos and minos > TARGET:
            problems.append(f"minimum macOS {minos[0]}.{minos[1]} > 10.15")
        for lib, name in imports:
            if "libc++" in lib and any(re.search(d, name) for d in DENY):
                problems.append(f"libc++ symbol missing on Catalina: {name}")
    return problems


def main(argv: list[str]) -> int:
    files = [Path(a) for a in argv] or [
        p for app in (ROOT / "game" / "Builds" / "macOS").glob("*.app")
        for p in list((app / "Contents" / "PlugIns").glob("*.bundle/Contents/MacOS/*"))
        + list((app / "Contents" / "Frameworks").glob("*.dylib"))
        + list((app / "Contents" / "MacOS").glob("*"))
    ]
    bad = 0
    for f in files:
        probs = check(f)
        print(("FAIL " if probs else "ok   ") + str(f.relative_to(ROOT) if f.is_relative_to(ROOT) else f))
        for pr in probs[:12]:
            print("       " + pr)
        bad += bool(probs)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
