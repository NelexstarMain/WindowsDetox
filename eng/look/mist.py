"""Bakes the drifting mist of the session card, three tiles below each other (left bank, right bank, wisps): python eng/look/mist.py."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

TARGET = Path(__file__).parents[2] / "src/Blocker.UI/Assets/mist.png"
WIDTH, HEIGHT = 512, 320
COLOUR = (0xED, 0xF2, 0xF3)
X, Y = np.meshgrid(np.linspace(0, 1, WIDTH), np.linspace(0, 1, HEIGHT))


def smooth(low, high, value):
    share = np.clip((value - low) / (high - low), 0, 1)
    return share * share * (3 - 2 * share)


def sample(grid, x, y):
    x, y = np.clip(x, 0, 1) * (grid.shape[1] - 1.001), np.clip(y, 0, 1) * (grid.shape[0] - 1.001)
    left, top = x.astype(int), y.astype(int)
    u, v = smooth(0, 1, x - left), smooth(0, 1, y - top)
    upper = grid[top, left] * (1 - u) + grid[top, left + 1] * u
    lower = grid[top + 1, left] * (1 - u) + grid[top + 1, left + 1] * u
    return upper * (1 - v) + lower * v


def noise(random, x, y, across, down, octaves):
    total, weight = np.zeros_like(x), 0
    for octave in range(octaves):
        grid = random.random((down * 2 ** octave + 2, across * 2 ** octave + 2))
        total += sample(grid, x, y) * .55 ** octave
        weight += .55 ** octave
    return total / weight


def billows(seed, across, down, octaves, warp):
    random = np.random.default_rng(seed)
    bend_x, bend_y = (noise(random, X, Y, 3, 3, 3) - .5 for _ in range(2))
    field = noise(random, X + bend_x * warp, Y + bend_y * warp * .6, across, down, octaves)
    return (field - field.min()) / (field.max() - field.min())


def frame(x, y):
    return smooth(0, .1, x) * smooth(0, .1, 1 - x) * smooth(0, .08, y) * smooth(0, .08, 1 - y)


def bank(seed):
    field = billows(seed, 4, 5, 4, .22)
    body = 1.15 - .95 * smooth(.45, 1, X) - .75 * smooth(.45, 0, Y)
    return smooth(.12, .95, body * .75 + (field - .5) * .95) * (.72 + .28 * field) * frame(X, Y)


def wisps(seed):
    field = billows(seed, 3, 7, 4, .2)
    body = np.exp(-((X - .5) / .36) ** 2 - ((Y - .5) / .3) ** 2)
    return smooth(.3, .95, field * .75 + body * .45 - .1) * body ** .5 * frame(X, Y)


def main():
    tiles = (bank(7), bank(23)[:, ::-1], wisps(5))
    alpha = np.vstack([np.asarray(Image.fromarray((tile * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(2.2))) for tile in tiles])
    pixels = np.empty(alpha.shape + (4,), "uint8")
    pixels[..., :3] = COLOUR
    pixels[..., 3] = alpha
    TARGET.parent.mkdir(exist_ok=True)
    Image.fromarray(pixels).save(TARGET, optimize=True)


if __name__ == "__main__":
    main()
