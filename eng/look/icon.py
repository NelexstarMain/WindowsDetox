"""Draws the application icon (white crescent on an ink tile): python eng/look/icon.py. Needs pillow."""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).parents[2] / "src"
TARGETS = ("Blocker.UI/Assets/app.ico", "Blocker.Stub/Assets/app.ico")
SIZES = (16, 32, 48, 64, 256)
N = 1024
TOP, BOTTOM, MARK = (0x3A, 0x4F, 0x5A), (0x0C, 0x13, 0x17), (0xF3, 0xF6, 0xF7, 255)


def tile(size):
    pad = 40 if size >= 48 else 16
    box = (pad, pad, N - pad, N - pad)
    mask = Image.new("L", (N, N), 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius=230, fill=255)
    ramp = Image.linear_gradient("L").resize((N, N))
    icon = Image.merge("RGBA", (*(ramp.point(lambda v, a=a, b=b: int(a + (b - a) * v / 255)) for a, b in zip(TOP, BOTTOM)), mask))

    rim = Image.new("L", (N, N), 0)
    ImageDraw.Draw(rim).rounded_rectangle(box, radius=230, outline=150, width=10)
    fade = ramp.point(lambda v: max(0, 200 - v))
    icon.paste(Image.new("RGBA", (N, N), "white"), (0, 0), Image.composite(rim, Image.new("L", (N, N), 0), fade))

    scale = (620 if size >= 32 else 720) / 960
    offset = N / 2 - 500 * scale
    crescent = Image.new("L", (N, N), 0)
    draw = ImageDraw.Draw(crescent)
    for x, y, radius, fill in ((500, 500, 480, 255), (632, 414, 322, 0)):
        draw.ellipse([offset + v * scale for v in (x - radius, y - radius, x + radius, y + radius)], fill=fill)
    icon.paste(Image.new("RGBA", (N, N), MARK), (0, 0), crescent)
    return icon.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    icons = [tile(size) for size in SIZES]
    for target in TARGETS:
        icons[-1].save(ROOT / target, format="ICO", sizes=[(s, s) for s in SIZES], append_images=icons[:-1])
