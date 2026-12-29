"""Bakes the window landscape and its frosted copies, and checks text contrast: python eng/look/frost.py <landscape.png>."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageEnhance, ImageFilter

ASSETS = Path(__file__).parents[2] / "src/Blocker.UI.Controls/Assets"
SIZE, PAD = (640, 416), 60
LIGHT_TEXT, DARK_TEXT = ("#F3F6F7", "#D3DCE0", "#C5CFD4"), ("#10181C", "#303E46", "#35434B")


def rgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], float)


def luminance(pixels):
    c = pixels / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) @ np.array([.2126, .7152, .0722])


def worst_contrast(text, pixels):
    a, b = luminance(rgb(text)), luminance(pixels)
    return float(((np.maximum(a, b) + .05) / (np.minimum(a, b) + .05)).min())


def milky(blurred, amount):
    return blurred * (1 - amount) + 255 * amount


def smoked(blurred):
    grey = blurred @ np.array([.3, .59, .11])
    low, high = np.percentile(grey, (2, 98))
    share = np.clip((grey - low) / (high - low), 0, 1)[..., None]
    return rgb("#14232C") * (1 - share) + rgb("#37525F") * share


def main():
    picture = ImageEnhance.Color(Image.open(sys.argv[1]).convert("RGB")).enhance(1.45)
    picture.save(ASSETS / "landscape.jpg", quality=86, optimize=True, progressive=True)
    small = np.pad(np.asarray(picture.resize(SIZE, Image.LANCZOS)), ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge")
    blurred = Image.fromarray(small).filter(ImageFilter.GaussianBlur(15)).crop((PAD, PAD, PAD + SIZE[0], PAD + SIZE[1]))
    blurred = np.asarray(ImageEnhance.Color(blurred).enhance(1.5)).astype(float)
    failed = False
    for name, frost, texts in (("paper", milky(blurred, .56), DARK_TEXT), ("mist", milky(blurred, .5), DARK_TEXT), ("ink", smoked(blurred), LIGHT_TEXT)):
        grain = np.random.default_rng(2).normal(0, .7, frost.shape[:2] + (1,))
        frost = np.clip(frost + grain, 0, 255)
        Image.fromarray(frost.astype("uint8")).save(ASSETS / f"frost-{name}.jpg", quality=93, subsampling=0)
        ratios = [round(worst_contrast(text, frost), 2) for text in texts]
        failed |= min(ratios) < 4.5
        print(name, dict(zip(texts, ratios)))
    return failed


if __name__ == "__main__":
    sys.exit(main())
