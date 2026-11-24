#!/usr/bin/env python3
"""Renders the TreeUsage icon (a small treemap) as SVG, PNGs and a Windows .ico.

Run from the repository root:  python3 packaging/icon/make-icons.py
Needs Pillow only for the PNG/ICO output. The generated files are committed, so normal builds
and the packaging scripts do not need Python or Pillow.
"""
from pathlib import Path

from PIL import Image, ImageDraw

SIZE = 256
BACKGROUND = "#1F2428"
RADIUS = 48
# Treemap tiles (x, y, width, height, color) on a 256 x 256 canvas, 8 px gaps.
TILES = [
    (24, 24, 120, 208, "#3DBE8B"),   # emerald, the "largest folder"
    (152, 24, 80, 112, "#4C9AFF"),   # azure
    (152, 144, 80, 48, "#D9894A"),   # copper
    (152, 200, 36, 32, "#8FD9B8"),   # light emerald
    (196, 200, 36, 32, "#9FC4FF"),   # light azure
]
TILE_RADIUS = 10

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "src" / "TreeUsage.App" / "Assets"
LINUX = ROOT / "packaging" / "linux" / "icons"


def svg() -> str:
    rects = "\n".join(
        f'  <rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{TILE_RADIUS}" fill="{c}"/>'
        for x, y, w, h, c in TILES
    )
    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{SIZE}" height="{SIZE}" viewBox="0 0 {SIZE} {SIZE}">\n'
        f'  <rect width="{SIZE}" height="{SIZE}" rx="{RADIUS}" fill="{BACKGROUND}"/>\n'
        f"{rects}\n</svg>\n"
    )


def render(size: int) -> Image.Image:
    scale = 4 * size / SIZE  # draw 4x larger, then downscale for smooth edges
    big = Image.new("RGBA", (round(SIZE * scale),) * 2, (0, 0, 0, 0))
    draw = ImageDraw.Draw(big)

    def box(x, y, w, h):
        return [round(x * scale), round(y * scale), round((x + w) * scale) - 1, round((y + h) * scale) - 1]

    draw.rounded_rectangle(box(0, 0, SIZE, SIZE), radius=round(RADIUS * scale), fill=BACKGROUND)
    for x, y, w, h, color in TILES:
        draw.rounded_rectangle(box(x, y, w, h), radius=round(TILE_RADIUS * scale), fill=color)
    return big.resize((size, size), Image.LANCZOS)


def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    LINUX.mkdir(parents=True, exist_ok=True)
    (LINUX / "treeusage.svg").write_text(svg(), encoding="utf-8")
    for size in (16, 24, 32, 48, 64, 128, 256):
        render(size).save(LINUX / f"treeusage-{size}.png")
    render(256).save(ASSETS / "treeusage.png")
    sizes = [16, 24, 32, 48, 64, 128, 256]
    render(256).save(ASSETS / "treeusage.ico", sizes=[(s, s) for s in sizes])


if __name__ == "__main__":
    main()
