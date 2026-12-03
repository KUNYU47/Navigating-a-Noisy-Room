"""Zip the Unity builds. The macOS zip gets Unix permissions (0755 for the app binary and
native plugin binaries, 0644 elsewhere), which Windows' own zip tools leave out, so the
.app starts on a Mac without chmod.

    python tools/zip_builds.py

The Mac app is only zipped if its signature matches its files (check_macos_signature.py).
"""
from __future__ import annotations

import stat
import zipfile
from pathlib import Path

from check_macos_signature import check

ROOT = Path(__file__).resolve().parent.parent
BUILDS = ROOT / "game" / "Builds"


def is_exec(rel: str) -> bool:
    parts = rel.split("/")
    # Contents/MacOS/<exe>, and Mach-O binaries inside plugin bundles (*.bundle/Contents/MacOS/*)
    return "MacOS" in parts and parts.index("MacOS") < len(parts) - 1 or rel.endswith(".dylib")


MAC_README = """Navigating a Noisy Room (macOS, unsigned test build, macOS 10.15 Catalina or newer)

1. Unzip and move "Navigating a Noisy Room.app" where you want it (e.g. Desktop).
2. First launch only: right-click the app > Open > Open (it is not signed by Apple).
   If macOS still blocks it: System Settings > Privacy & Security > Open Anyway.
3. Use headphones. WASD / arrow keys move, ? lists the controls, Esc pauses.

If the game shows a grey "Steam Audio did not start" box, quit it and run in Terminal
(in the folder that holds the app):
     xattr -dr com.apple.quarantine "Navigating a Noisy Room.app"
Log file: ~/Library/Logs/PSY475/Navigating a Noisy Room/Player.log
"""


def zip_dir(src: Path, dest: Path, base: Path, unix: bool) -> None:
    with zipfile.ZipFile(dest, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        if unix:
            zi = zipfile.ZipInfo("README-macOS.txt")
            zi.create_system = 3
            zi.external_attr = (stat.S_IFREG | 0o644) << 16
            z.writestr(zi, MAC_README)
        for p in sorted(src.rglob("*")):
            rel = p.relative_to(base).as_posix()
            if p.is_dir():
                zi = zipfile.ZipInfo(rel + "/")
                zi.external_attr = (stat.S_IFDIR | 0o755) << 16 | 0x10
                z.writestr(zi, b"")
                continue
            zi = zipfile.ZipInfo.from_file(p, rel)
            zi.compress_type = zipfile.ZIP_DEFLATED
            if unix:
                zi.create_system = 3  # Unix
                mode = 0o755 if is_exec(rel) else 0o644
                zi.external_attr = (stat.S_IFREG | mode) << 16
            with p.open("rb") as f:
                z.writestr(zi, f.read())
    print(f"{dest}  {dest.stat().st_size / 2**20:.1f} MB")


if __name__ == "__main__":
    win = BUILDS / "Windows"
    if win.exists():
        zip_dir(win, BUILDS / "NavigatingANoisyRoom-Windows.zip", win, unix=False)
    app = BUILDS / "macOS" / "Navigating a Noisy Room.app"
    if app.exists():
        problems = check(app)
        if problems:
            raise SystemExit("The Mac app was not zipped, its signature is broken:\n" + "\n".join(problems))
        zip_dir(app, BUILDS / "NavigatingANoisyRoom-macOS.zip", app.parent, unix=True)
