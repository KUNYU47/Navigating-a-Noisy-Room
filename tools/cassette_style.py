"""Retired. The room no longer uses palette-mapped textures: the textures are real-world ambientCG
PBR maps (tools/prepare_pbr.py) and the cassette-futurism look comes from the CRT monitor
post-process on the camera (game/Assets/Scripts/CrtEffect.cs) and the amber UI (RetroStyle.cs).

    python tools/prepare_pbr.py --preview out.png
"""
import sys

if __name__ == "__main__":
    print(__doc__)
    sys.exit(1)
