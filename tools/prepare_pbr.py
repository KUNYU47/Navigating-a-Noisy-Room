"""Prepare the room textures and character sprites for Unity (sources and licences: docs/ASSET_LICENSES.md).

    python tools/prepare_pbr.py                    # writes game/Assets/Art/Textures + Characters
    python tools/prepare_pbr.py --preview out.png  # also saves a contact sheet

Textures: the ambientCG 2K PBR sets in art_source/Textures (<name>.jpg colour, <name>_normal.jpg
NormalGL, <name>_rough.jpg roughness, <name>_ao.jpg ambient occlusion where the set has one) are
kept in their real-world colours, only scaled in brightness so a dim 2 AM club reads right (the
warmth comes from the warm lights). For Unity's Standard shader each surface gets
  <name>.png     albedo RGB + smoothness in alpha (1 - roughness, scaled to a per-material mean)
  <name>_n.jpg   normal map (ambientCG "GL" = Unity's convention)
  <name>_ao.jpg  occlusion map (only for sets that have one; AO is NOT multiplied into the albedo)
Big surfaces (floor, walls, bar, dance room) stay at 2048 px, furniture at 1024 px.

Characters: the original Kenney colours from art_source/Characters are copied unchanged.
filler.png is a hollow gray silhouette of a Kenney man for the "empty" crowd figures.

The cassette-futurism look now comes only from the CRT post-process on the camera
(game/Assets/Scripts/CrtEffect.cs) and the amber terminal UI (RetroStyle.cs).
"""
from __future__ import annotations

import argparse
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "game" / "Assets" / "Art"
SRC = ROOT / "art_source"

# texture -> (output size px, albedo brightness, mean smoothness)
TEXTURES = {
    "floor_wood":  (2048, 0.80, 0.30),
    "bar_wood":    (2048, 0.70, 0.35),
    "table_wood":  (1024, 0.85, 0.30),
    "upholstery":  (1024, 0.80, 0.03),
    "leather":     (1024, 0.90, 0.30),
    "brick":       (2048, 0.80, 0.08),
    "plaster":     (2048, 0.75, 0.05),
    "concrete":    (2048, 0.60, 0.10),
    "dance_tiles": (2048, 0.80, 0.50),
    "carpet":      (1024, 0.85, 0.02),
}


def load(path: Path, mode: str, size: int) -> Image.Image:
    im = Image.open(path).convert(mode)
    return im if im.width == size else im.resize((size, size), Image.LANCZOS)


def texture(name: str, size: int, bright: float, smooth: float) -> Image.Image:
    t = SRC / "Textures"
    rgb = np.asarray(load(t / f"{name}.jpg", "RGB", size)).astype(np.float32) / 255.0
    rgb = np.clip(rgb * bright, 0, 1)
    rough = np.asarray(load(t / f"{name}_rough.jpg", "L", size)).astype(np.float32) / 255.0
    s = 1.0 - rough
    s = np.clip(s * (smooth / max(float(s.mean()), 1e-3)), 0, 1)
    albedo = Image.fromarray((np.dstack([rgb, s]) * 255 + 0.5).astype(np.uint8), "RGBA")
    out = ART / "Textures"
    albedo.save(out / f"{name}.png", optimize=True)
    load(t / f"{name}_normal.jpg", "RGB", size).save(out / f"{name}_n.jpg", quality=95)
    if (t / f"{name}_ao.jpg").exists():
        load(t / f"{name}_ao.jpg", "L", size).save(out / f"{name}_ao.jpg", quality=95)
    return albedo


def filler(src: Image.Image) -> Image.Image:
    """Hollow gray silhouette: flat 0.55 gray at 55 % alpha with a lighter 2 px outline."""
    a = np.asarray(src.convert("RGBA"))[..., 3] > 200
    m = Image.fromarray((a * 255).astype(np.uint8))
    inner = np.asarray(m.filter(ImageFilter.MinFilter(5))) > 127    # 2 px erosion
    edge = a & ~inner
    out = np.zeros(a.shape + (4,), dtype=np.uint8)
    out[a] = (140, 140, 140, 140)        # 0.55 gray, 55 % alpha
    out[edge] = (184, 184, 184, 200)     # lighter outline
    return Image.fromarray(out, "RGBA")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", type=Path, help="save a contact sheet of the results")
    args = ap.parse_args()
    tiles = []
    for name, (size, bright, smooth) in TEXTURES.items():
        alb = texture(name, size, bright, smooth)
        tiles.append(alb.convert("RGB").resize((320, 320), Image.LANCZOS))
    for src in sorted((SRC / "Characters").glob("*.png")):
        shutil.copyfile(src, ART / "Characters" / src.name)       # original Kenney colours
    fill = filler(Image.open(SRC / "Characters" / "wes.png"))
    fill.save(ART / "Characters" / "filler.png")
    (ART.parent / "Resources").mkdir(exist_ok=True)
    fill.save(ART.parent / "Resources" / "filler.png")
    if args.preview:
        cols = 5
        sheet = Image.new("RGB", (cols * 320, -(-len(tiles) // cols) * 320), (20, 20, 20))
        for k, t in enumerate(tiles):
            sheet.paste(t, ((k % cols) * 320, (k // cols) * 320))
        sheet.save(args.preview)
        print("preview", args.preview)
    print("wrote", len(TEXTURES), "PBR texture sets and the characters in", ART)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
