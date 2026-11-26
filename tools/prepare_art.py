"""Prepare the free-licensed art for the Unity project (sources and licences: docs/ASSET_LICENSES.md).

    python tools/prepare_art.py <download dir with tex/ and kenney/>

Textures (ambientCG, CC0): the *_Color.jpg maps, resized to 512 px and graded for a 2 AM club
(darker, warm), dance floor tinted magenta. Characters (Kenney Topdown Shooter, CC0): the
"stand" sprites; Woman Green is recoloured into four distinct women. Everything is written to
game/Assets/Art/ (Textures/, Characters/).
"""
from __future__ import annotations

import colorsys
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageEnhance

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "game" / "Assets" / "Art"

# name in game -> (ambientCG id, brightness, warm tint rgb multiplier)
TEXTURES = {
    "floor_wood":   ("WoodFloor041", 0.75, (1.05, 0.95, 0.85)),
    "bar_wood":     ("Wood049",      0.60, (1.05, 0.90, 0.80)),
    "table_wood":   ("Wood049",      0.80, (1.05, 0.95, 0.85)),
    "upholstery":   ("Fabric026",    0.70, (1.00, 0.90, 0.90)),
    "leather":      ("Leather026",   1.00, (1.00, 1.00, 1.00)),
    "brick":        ("Bricks059",    0.55, (1.00, 0.90, 0.85)),
    "plaster":      ("Plaster001",   0.45, (1.00, 0.92, 0.85)),
    "concrete":     ("Concrete034",  0.35, (0.90, 0.90, 1.00)),
    "dance_tiles":  ("Tiles074",     0.45, (1.10, 0.55, 1.10)),
    "carpet":       ("Carpet012",    0.80, (1.00, 0.90, 1.00)),
}

# character -> (Kenney sprite, hue shift in degrees applied to saturated (clothing) pixels, sat/val mult)
CHARACTERS = {
    "wes":    ("Man Brown/manBrown_stand.png", None),
    "theo":   ("Man Blue/manBlue_stand.png", None),
    "frank":  ("Man Old/manOld_stand.png", None),
    "dre":    ("Hitman 1/hitman1_stand.png", None),
    "player": ("Survivor 1/survivor1_stand.png", None),
    "mia":    ("Woman Green/womanGreen_stand.png", (-130, 1.1, 1.0)),   # green -> red
    "june":   ("Woman Green/womanGreen_stand.png", (140, 0.9, 0.9)),    # green -> purple
    "rosa":   ("Woman Green/womanGreen_stand.png", (0, 0.0, 0.35)),     # -> black (bartender)
    "priya":  ("Woman Green/womanGreen_stand.png", (-80, 1.2, 1.15)),   # green -> yellow/orange
}


def grade(src: Path, dst: Path, bright: float, tint):
    im = Image.open(src).convert("RGB").resize((512, 512), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32) / 255.0
    a = a * bright * np.array(tint, dtype=np.float32)
    Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(dst, quality=90)


def recolour(im: Image.Image, shift):
    if shift is None:
        return im
    hue, sat_mul, val_mul = shift
    a = np.asarray(im.convert("RGBA")).astype(np.float32) / 255.0
    out = a.copy()
    for y in range(a.shape[0]):
        for x in range(a.shape[1]):
            r, g, b, al = a[y, x]
            if al == 0:
                continue
            h, s, v = colorsys.rgb_to_hsv(r, g, b)
            # only the green clothing (skin/hair are orange-brown, low hue)
            if s > 0.35 and 0.2 < h < 0.5:
                h = (h + hue / 360.0) % 1.0
                s = min(1.0, s * sat_mul)
                v = min(1.0, v * val_mul)
                out[y, x, :3] = colorsys.hsv_to_rgb(h, s, v)
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA")


def main(dl: Path):
    (OUT / "Textures").mkdir(parents=True, exist_ok=True)
    (OUT / "Characters").mkdir(parents=True, exist_ok=True)
    for name, (aid, bright, tint) in TEXTURES.items():
        src = next((dl / "tex" / aid).glob("*_Color.jpg"))
        grade(src, OUT / "Textures" / f"{name}.jpg", bright, tint)
    for name, (rel, shift) in CHARACTERS.items():
        im = Image.open(dl / "kenney" / "tds" / "PNG" / rel).convert("RGBA")
        im = recolour(im, shift)
        # upscale 4x (nearest keeps the flat Kenney look crisp) and pad to a square
        im = im.resize((im.width * 4, im.height * 4), Image.NEAREST)
        side = max(im.size)
        sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        sq.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
        sq.save(OUT / "Characters" / f"{name}.png")
    print("wrote", OUT)


if __name__ == "__main__":
    main(Path(sys.argv[1]))
