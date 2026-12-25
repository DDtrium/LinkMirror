#!/usr/bin/env python3
"""Generate the ScrcpyPad icon (Apple-inspired, flat, minimalist).

Concept: an azure -> cyan squircle, two overlapping white rounded windows (tablet +
app window) separated by a clean negative-space gap, and one coral play triangle
as the single warm accent.

Outputs next to this script:
  ScrcpyPad.png  - 1024 x 1024 master for preview/documentation
  ScrcpyPad.ico  - multi-resolution Windows icon (16..256 px)

Requires Pillow and numpy (both are available in DSH's bundled Python).
The generated .ico is checked in, so normal app builds do not need Python.
"""

from __future__ import annotations

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parent
MASTER = 1024
SS = 2
W = MASTER * SS
BG_STOPS = [(82, 108, 255), (45, 125, 255), (22, 184, 246)]
GAP = [(255, 255, 255), (229, 242, 255)]
CORAL = [(255, 178, 91), (255, 103, 110)]


def sc(value: float) -> int:
    return int(round(value * SS))


def box(values: tuple[float, float, float, float]) -> tuple[int, int, int, int]:
    return tuple(sc(v) for v in values)  # type: ignore[return-value]


def diagonal(stops: list[tuple[int, int, int]], direction: tuple[float, float]) -> np.ndarray:
    yy, xx = np.mgrid[0:W, 0:W].astype(np.float32)
    t = (xx / (W - 1)) * direction[0] + (yy / (W - 1)) * direction[1]
    t = np.clip(t / (direction[0] + direction[1]), 0.0, 1.0)
    palette = np.array(stops, dtype=np.float32)
    position = t * (len(palette) - 1)
    index = np.minimum(position.astype(np.int32), len(palette) - 2)
    fraction = (position - index)[..., None]
    return palette[index] * (1.0 - fraction) + palette[index + 1] * fraction


def rounded_mask(values: tuple[float, float, float, float], radius: float) -> Image.Image:
    mask = Image.new("L", (W, W), 0)
    ImageDraw.Draw(mask).rounded_rectangle(box(values), radius=sc(radius), fill=255)
    return mask


def paint_gradient(base: Image.Image, mask: Image.Image, stops: list[tuple[int, int, int]],
                   direction: tuple[float, float] = (0.30, 0.70)) -> None:
    rgb = diagonal(stops, direction)
    layer = Image.fromarray(np.dstack([rgb, np.full((W, W), 255.0)]).astype(np.uint8), "RGBA")
    layer.putalpha(mask)
    base.alpha_composite(layer)


def background() -> Image.Image:
    pixels = diagonal(BG_STOPS, (0.62, 0.38))
    yy, xx = np.mgrid[0:W, 0:W].astype(np.float32)
    # Barely-there soft light from the upper-left; no border, no vignette, no shadow.
    distance = np.sqrt((xx / W - 0.18) ** 2 + (yy / W - 0.12) ** 2)
    glow = np.clip(1.0 - distance / 0.8, 0.0, 1.0) ** 2 * 22.0
    pixels = np.clip(pixels + glow[..., None], 0, 255)
    layer = Image.fromarray(np.dstack([pixels, np.full((W, W), 255.0)]).astype(np.uint8), "RGBA")
    layer.putalpha(rounded_mask((48, 48, 976, 976), 224))
    return layer


def render_master() -> Image.Image:
    icon = background()

    tablet = rounded_mask((236, 192, 664, 820), 116)
    front = rounded_mask((430, 464, 840, 772), 90)
    gap = rounded_mask((406, 440, 864, 796), 114)

    # Remove a clean negative-space outline around the front window from the tablet.
    tablet_array = np.array(tablet).astype(np.int32)
    gap_array = np.array(gap).astype(np.int32)
    tablet = Image.fromarray(np.clip(tablet_array - gap_array, 0, 255).astype(np.uint8), "L")

    paint_gradient(icon, tablet, GAP)
    paint_gradient(icon, front, [(255, 255, 255), (233, 244, 255)])

    # Single coral accent: a play triangle inside the front app window.
    cx, cy = 635.0, 622.0
    triangle = [(cx - 34, cy - 60), (cx - 34, cy + 60), (cx + 62, cy)]
    tri_mask = Image.new("L", (W, W), 0)
    ImageDraw.Draw(tri_mask).polygon([(sc(x), sc(y)) for x, y in triangle], fill=255)
    paint_gradient(icon, tri_mask, CORAL, (0.25, 0.75))

    return icon.resize((MASTER, MASTER), Image.Resampling.LANCZOS)


def main() -> None:
    master = render_master()
    png_path = ROOT / "ScrcpyPad.png"
    ico_path = ROOT / "ScrcpyPad.ico"
    master.save(png_path, optimize=True)

    # Pillow writes every requested size as its own frame in the ICO.
    sizes = [(256, 256), (128, 128), (96, 96), (64, 64), (48, 48), (40, 40), (32, 32), (24, 24), (20, 20), (16, 16)]
    master.save(ico_path, format="ICO", sizes=sizes)

    print(f"master: {png_path} ({png_path.stat().st_size} bytes)")
    print(f"icon:   {ico_path} ({ico_path.stat().st_size} bytes), sizes={sizes}")


if __name__ == "__main__":
    main()
