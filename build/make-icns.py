#!/usr/bin/env python3
"""Regenerates the icon of the macOS app (build/macos/LogLens.icns) from build/logo.png.

Works on every system and needs Pillow (pip install pillow). To change the logo, replace build/logo.png
and run this and make-icon.ps1 again. The picture is scaled to 824 of 1024 pixels: macOS icons keep that
margin, and without it LogLens would look larger than its neighbours in the Dock.
"""
import io
import struct
from pathlib import Path

from PIL import Image

# The type of each entry and its size in pixels. The small ones are the retina twins only: macOS ignores a plain PNG of 16 or 32 pixels in an app.
ENTRIES = {"ic11": 32, "ic12": 64, "ic07": 128, "ic13": 256, "ic08": 256, "ic14": 512, "ic09": 512, "ic10": 1024}

build = Path(__file__).resolve().parent
canvas = Image.new("RGBA", (1024, 1024))
canvas.paste(Image.open(build / "logo.png").convert("RGBA").resize((824, 824), Image.LANCZOS), (100, 100))


def png(size):
    data = io.BytesIO()
    canvas.resize((size, size), Image.LANCZOS).save(data, "PNG", optimize=True)
    return data.getvalue()


entries = b"".join(kind.encode() + struct.pack(">I", len(data) + 8) + data for kind, data in ((k, png(s)) for k, s in ENTRIES.items()))
target = build / "macos" / "LogLens.icns"
target.parent.mkdir(exist_ok=True)
target.write_bytes(b"icns" + struct.pack(">I", len(entries) + 8) + entries)
print(f"Wrote {target} ({len(ENTRIES)} sizes)")
