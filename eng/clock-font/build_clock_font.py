"""Builds the Detox Clock display font (digits, the signs that go with them, space) from Bodoni Moda (SIL OFL 1.1). Usage: python3 build_clock_font.py OUT.ttf [BASE_VARIABLE.ttf]."""
import math
import sys
import urllib.request
import pathlib

from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.subset import Options, Subsetter
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from pathops import LineCap, LineJoin, Path, PathOp, PathPen, op

BASE_URL = "https://raw.githubusercontent.com/google/fonts/main/ofl/bodonimoda/BodoniModa%5Bopsz%2Cwght%5D.ttf"
FAMILY = "Detox Clock"
POSTSCRIPT_NAME = "DetoxClock-Regular"
DIGIT_NAMES = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"]
DIGIT_ADVANCE = 1340
COLON_ADVANCE = 560
SPACE_ADVANCE = 400
SIGNS = {"slash": "/", "period": ".", "comma": ",", "percent": "%", "hyphen": "-", "plus": "+"}
SIGN_SIDE_BEARING = 80
EMBOLDEN = 16
CAP_HEIGHT = 1500
ASCENT = 1700
DESCENT = 0
KAPPA = 0.5523


def obtain_base(cache_dir: pathlib.Path) -> pathlib.Path:
    target = cache_dir / "BodoniModa-variable.ttf"
    if not target.exists():
        urllib.request.urlretrieve(BASE_URL, target)
    return target


def instance_black(variable_path: pathlib.Path) -> TTFont:
    return instancer.instantiateVariableFont(TTFont(variable_path), {"opsz": 96, "wght": 900})


def glyph_path(font: TTFont, name: str) -> Path:
    path = Path()
    glyph_set = font.getGlyphSet()
    glyph_set[name].draw(PathPen(path, glyphSet=glyph_set))
    return path


def combine(first: Path, second: Path, operation: PathOp) -> Path:
    return op(first, second, operation, fix_winding=True, keep_starting_points=False)


def union(*paths: Path) -> Path:
    result = paths[0]
    for other in paths[1:]:
        result = combine(result, other, PathOp.UNION)
    return result


def embolden(path: Path, amount: int) -> Path:
    outline = Path(path)
    outline.stroke(amount * 2, LineCap.ROUND_CAP, LineJoin.ROUND_JOIN, 4)
    outline.convertConicsToQuads()
    return union(path, outline)


def rectangle(left: float, bottom: float, right: float, top: float) -> Path:
    path = Path()
    path.moveTo(left, bottom)
    path.lineTo(left, top)
    path.lineTo(right, top)
    path.lineTo(right, bottom)
    path.close()
    return path


def ellipse(cx: float, cy: float, rx: float, ry: float) -> Path:
    path = Path()
    kx, ky = rx * KAPPA, ry * KAPPA
    path.moveTo(cx + rx, cy)
    path.cubicTo(cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry)
    path.cubicTo(cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy)
    path.cubicTo(cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry)
    path.cubicTo(cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy)
    path.close()
    return path


def outer_contour(path: Path) -> Path:
    contours = list(path.contours)
    return max(contours, key=lambda c: abs(c.area))


def hourglass_counter(cx: float) -> Path:
    top, middle, bottom = 1455, 750, 45
    half, waist = 150, 44
    path = Path()
    path.moveTo(cx, top)
    path.cubicTo(cx + 55, top, cx + half, 1230, cx + half, 1050)
    path.cubicTo(cx + half, 900, cx + waist, 860, cx + waist, middle)
    path.cubicTo(cx + waist, 640, cx + half, 600, cx + half, 450)
    path.cubicTo(cx + half, 270, cx + 55, bottom, cx, bottom)
    path.cubicTo(cx - 55, bottom, cx - half, 270, cx - half, 450)
    path.cubicTo(cx - half, 600, cx - waist, 640, cx - waist, middle)
    path.cubicTo(cx - waist, 860, cx - half, 900, cx - half, 1050)
    path.cubicTo(cx - half, 1230, cx - 55, top, cx, top)
    path.close()
    return path


def build_zero(font: TTFont) -> Path:
    outer = embolden(outer_contour(glyph_path(font, "zero")), EMBOLDEN)
    return combine(outer, hourglass_counter(700), PathOp.DIFFERENCE)


def build_eight(font: TTFont) -> Path:
    body = embolden(glyph_path(font, "eight"), EMBOLDEN)
    return combine(body, rectangle(0, 724, 1400, 812), PathOp.DIFFERENCE)


def build_one() -> Path:
    stem = Path()
    stem.moveTo(300, 0)
    stem.lineTo(1100, 0)
    stem.cubicTo(1180, 0, 1200, 110, 1140, 150)
    stem.cubicTo(1000, 190, 890, 250, 890, 450)
    stem.lineTo(890, 1330)
    stem.cubicTo(890, 1440, 850, 1500, 760, 1500)
    stem.lineTo(520, 1500)
    stem.lineTo(520, 450)
    stem.cubicTo(520, 250, 410, 190, 270, 150)
    stem.cubicTo(210, 110, 230, 0, 300, 0)
    stem.close()
    flag = Path()
    flag.moveTo(560, 1500)
    flag.cubicTo(420, 1500, 300, 1430, 250, 1300)
    flag.lineTo(360, 1250)
    flag.cubicTo(410, 1330, 470, 1360, 560, 1360)
    flag.close()
    return union(stem, flag, ellipse(300, 1215, 112, 118))


def build_two(font: TTFont) -> Path:
    body = embolden(glyph_path(font, "two"), EMBOLDEN)
    upper = combine(body, rectangle(-100, -100, 1500, 300), PathOp.DIFFERENCE)
    foot = Path()
    foot.moveTo(150, 0)
    foot.lineTo(1150, 0)
    foot.cubicTo(1250, 0, 1300, 100, 1300, 260)
    foot.cubicTo(1300, 420, 1300, 500, 1262, 560)
    foot.cubicTo(1230, 610, 1150, 590, 1120, 500)
    foot.cubicTo(1100, 420, 1010, 380, 900, 380)
    foot.lineTo(420, 380)
    foot.cubicTo(320, 380, 260, 400, 235, 470)
    foot.cubicTo(215, 530, 150, 540, 110, 490)
    foot.cubicTo(70, 440, 60, 330, 60, 250)
    foot.cubicTo(60, 100, 70, 0, 150, 0)
    foot.close()
    return union(upper, foot)


def parse_path(text: str) -> Path:
    path = Path()
    tokens = text.split()
    index = 0
    while index < len(tokens):
        command = tokens[index]
        index += 1
        if command == "Z":
            path.close()
            continue
        count = {"M": 2, "L": 2, "C": 6}[command]
        numbers = [float(t) for t in tokens[index:index + count]]
        index += count
        {"M": path.moveTo, "L": path.lineTo, "C": path.cubicTo}[command](*numbers)
    return path


def rounded_polygon(points: list[tuple[float, float]], radii: list[float]) -> Path:
    path = Path()
    count = len(points)
    for i, (x, y) in enumerate(points):
        px, py = points[i - 1]
        nx, ny = points[(i + 1) % count]
        r = radii[i]
        before = math.hypot(px - x, py - y)
        after = math.hypot(nx - x, ny - y)
        ax, ay = x + (px - x) * min(r, before / 2) / before, y + (py - y) * min(r, before / 2) / before
        bx, by = x + (nx - x) * min(r, after / 2) / after, y + (ny - y) * min(r, after / 2) / after
        if i == 0:
            path.moveTo(ax, ay)
        else:
            path.lineTo(ax, ay)
        path.cubicTo(ax + (x - ax) * 0.55, ay + (y - ay) * 0.55, bx + (x - bx) * 0.55, by + (y - by) * 0.55, bx, by)
    path.close()
    return path


def teardrop(cx: float, cy: float, rx: float, ry: float, tip_x: float, tip_y: float) -> Path:
    tx, ty = (tip_x - cx) / rx, (tip_y - cy) / ry
    distance = math.hypot(tx, ty)
    direction = math.atan2(ty, tx)
    spread = math.acos(1 / distance)
    start, end = direction + spread, direction - spread + 2 * math.pi
    steps = math.ceil((end - start) / (math.pi / 2))
    delta = (end - start) / steps
    handle = 4 / 3 * math.tan(delta / 4)

    def at(u: float, v: float) -> tuple[float, float]:
        return cx + rx * u, cy + ry * v

    path = Path()
    path.moveTo(tip_x, tip_y)
    path.lineTo(*at(math.cos(start), math.sin(start)))
    for step in range(steps):
        a, b = start + step * delta, start + (step + 1) * delta
        path.cubicTo(
            *at(math.cos(a) - handle * math.sin(a), math.sin(a) + handle * math.cos(a)),
            *at(math.cos(b) + handle * math.sin(b), math.sin(b) - handle * math.cos(b)),
            *at(math.cos(b), math.sin(b)),
        )
    path.close()
    return path


def stroke_line(x1: float, y1: float, x2: float, y2: float, width: float) -> Path:
    line = Path()
    line.moveTo(x1, y1)
    line.lineTo(x2, y2)
    line.stroke(width, LineCap.ROUND_CAP, LineJoin.ROUND_JOIN, 4)
    line.convertConicsToQuads()
    return line


def rotate_half_turn(path: Path) -> Path:
    return path.transform(-1, 0, 0, -1, DIGIT_ADVANCE, CAP_HEIGHT)


def build_six() -> Path:
    bowl = ellipse(670, 520, 600, 556)
    arm = parse_path(
        "M 70 520 C 70 1050 300 1536 760 1536 C 900 1536 1010 1490 1080 1420 L 1000 1330 "
        "C 800 1440 560 1250 560 760 L 560 520 Z"
    )
    ball = ellipse(1030, 1300, 132, 135)
    counter = teardrop(760, 300, 170, 250, 650, 880)
    return combine(union(bowl, arm, ball), counter, PathOp.DIFFERENCE)


def open_bowl(body: Path, counter: tuple[float, float, float, float], from_degrees: float, to_degrees: float) -> Path:
    cx, cy, rx, ry = counter
    reach = 4000
    wedge = Path()
    wedge.moveTo(cx, cy)
    steps = 8
    for step in range(steps + 1):
        angle = math.radians(from_degrees + (to_degrees - from_degrees) * step / steps)
        wedge.lineTo(cx + reach * math.cos(angle), cy + reach * math.sin(angle))
    wedge.close()
    return combine(combine(body, ellipse(cx, cy, rx, ry), PathOp.DIFFERENCE), wedge, PathOp.DIFFERENCE)


def terminal_ball(counter: tuple[float, float, float, float], body: tuple[float, float, float, float], degrees: float, radius: float) -> Path:
    angle = math.radians(degrees)
    inner = (counter[0] + counter[2] * math.cos(angle), counter[1] + counter[3] * math.sin(angle))
    outer = (body[0] + body[2] * math.cos(angle), body[1] + body[3] * math.sin(angle))
    return ellipse((inner[0] + outer[0]) / 2, (inner[1] + outer[1]) / 2, radius, radius)


def build_three() -> Path:
    upper_body, upper_counter = (650, 1150, 540, 386), (600, 1165, 290, 250)
    upper = union(
        open_bowl(ellipse(*upper_body), upper_counter, 145, 232),
        terminal_ball(upper_counter, upper_body, 150, 135),
    )
    upper = combine(upper, rectangle(0, 0, 2000, 812), PathOp.DIFFERENCE)
    lower_body, lower_counter = (670, 350, 590, 386), (610, 340, 310, 255)
    lower = union(
        open_bowl(ellipse(*lower_body), lower_counter, 128, 212),
        terminal_ball(lower_counter, lower_body, 207, 140),
    )
    lower = combine(lower, rectangle(0, 724, 2000, 2000), PathOp.DIFFERENCE)
    return union(upper, lower)


def build_five() -> Path:
    body, counter = (680, 500, 600, 500), (610, 500, 310, 320)
    bowl = union(open_bowl(ellipse(*body), counter, 118, 212), terminal_ball(counter, body, 207, 140))
    bowl = combine(bowl, rectangle(200, 700, 600, 860), PathOp.DIFFERENCE)
    stem = rounded_polygon([(240, 1500), (1210, 1500), (1210, 1300), (600, 1300), (600, 860), (240, 860)], [30, 40, 40, 0, 0, 0])
    return union(bowl, stem)


def build_four() -> Path:
    stem = rounded_polygon([(680, 1500), (1100, 1500), (1100, 0), (680, 0)], [30, 30, 0, 0])
    foot = parse_path(
        "M 500 0 L 1280 0 C 1360 0 1380 110 1320 150 C 1210 190 1100 250 1100 450 L 680 450 "
        "C 680 250 570 190 460 150 C 400 110 420 0 500 0 Z"
    )
    wedge = parse_path("M 680 1500 L 60 580 L 680 580 Z")
    crossbar = rounded_polygon([(60, 580), (1290, 580), (1290, 380), (60, 380)], [0, 70, 70, 70])
    counter = rounded_polygon([(680, 1028), (378, 580), (680, 580)], [10, 50, 12])
    return combine(union(stem, foot, wedge, crossbar), counter, PathOp.DIFFERENCE)


def build_seven() -> Path:
    bar = rounded_polygon([(70, 1500), (1270, 1500), (1270, 1360), (70, 1360)], [70, 60, 8, 70])
    ball = ellipse(220, 1290, 135, 140)
    stem = parse_path(
        "M 620 1450 L 1200 1450 C 1250 1450 1270 1420 1270 1360 C 1150 1100 850 850 850 480 C 850 330 840 250 840 200 L 340 200 "
        "C 380 520 590 700 640 1000 C 650 1150 640 1300 620 1450 Z"
    )
    foot = ellipse(590, 175, 270, 210)
    return union(bar, ball, stem, foot)


def slash() -> Path:
    return stroke_line(180, -80, 760, 1560, 300)


def dot(cx: float, cy: float) -> Path:
    return ellipse(cx, cy, 175, 175)


def build_signs() -> dict[str, Path]:
    small_zero = lambda cx, cy: combine(ellipse(cx, cy, 310, 400), teardrop(cx, cy, 55, 150, cx, cy + 270).transform(1, 0, 0, 1, 0, 0), PathOp.DIFFERENCE)
    return {
        "colon": union(dot(280, 430), dot(280, 1070)),
        "period": dot(260, 140),
        "comma": union(dot(260, 140), teardrop(260, 140, 175, 175, 140, -330)),
        "hyphen": stroke_line(130, 750, 690, 750, 190),
        "plus": union(stroke_line(130, 750, 830, 750, 190), stroke_line(480, 400, 480, 1100, 190)),
        "slash": slash(),
        "percent": union(
            small_zero(350, 1136),
            small_zero(1190, 364),
            stroke_line(330, -60, 1210, 1560, 300),
        ),
    }


def exact_bounds(path: Path) -> tuple[float, float, float, float]:
    pen = BoundsPen(None)
    path.draw(pen)
    return pen.bounds


def centre_in(path: Path, advance: int) -> Path:
    left, _, right, _ = exact_bounds(path)
    return path.transform(1, 0, 0, 1, advance / 2 - (left + right) / 2, 0)


def advance_of(name: str, path: Path) -> int:
    if name == "colon":
        return COLON_ADVANCE
    if name in SIGNS:
        left, _, right, _ = exact_bounds(path)
        return int(round(right - left + 2 * SIGN_SIDE_BEARING))
    return DIGIT_ADVANCE


def to_glyph(path: Path):
    pen = TTGlyphPen(None)
    path.draw(Cu2QuPen(pen, max_err=1.0, reverse_direction=True))
    return pen.glyph()


def custom_outlines(font: TTFont) -> dict[str, Path]:
    outlines = {
        "zero": build_zero(font),
        "one": build_one(),
        "two": build_two(font),
        "three": build_three(),
        "four": build_four(),
        "five": build_five(),
        "six": build_six(),
        "seven": build_seven(),
        "eight": build_eight(font),
        "nine": rotate_half_turn(build_six()),
    }
    outlines.update(build_signs())
    return outlines


def keep_needed_glyphs(font: TTFont) -> None:
    options = Options()
    options.layout_features = []
    options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
    options.notdef_outline = True
    options.drop_tables += ["DSIG", "STAT", "GSUB", "GPOS", "GDEF", "kern", "MVAR", "HVAR", "avar", "fvar", "gvar"]
    subsetter = Subsetter(options)
    subsetter.populate(unicodes=[ord(c) for c in "0123456789: " + "".join(SIGNS.values())])
    subsetter.subset(font)


def rename(font: TTFont, copyright_text: str) -> None:
    name = font["name"]
    name.names = [n for n in name.names if n.nameID not in (0, 1, 2, 3, 4, 6, 16, 17, 21, 22, 25)]
    for platform, encoding, language in ((3, 1, 0x409), (1, 0, 0)):
        name.setName(copyright_text, 0, platform, encoding, language)
        name.setName(FAMILY, 1, platform, encoding, language)
        name.setName("Regular", 2, platform, encoding, language)
        name.setName(f"{FAMILY} 1.0", 3, platform, encoding, language)
        name.setName(FAMILY, 4, platform, encoding, language)
        name.setName(POSTSCRIPT_NAME, 6, platform, encoding, language)
    font["OS/2"].usWeightClass = 900
    font["OS/2"].fsSelection = 0x40
    font["head"].macStyle = 0


def set_metrics(font: TTFont) -> None:
    hhea, os2 = font["hhea"], font["OS/2"]
    hhea.ascent, hhea.descent, hhea.lineGap = ASCENT, -DESCENT, 0
    os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap = ASCENT, -DESCENT, 0
    os2.usWinAscent, os2.usWinDescent = ASCENT, DESCENT
    os2.sCapHeight = CAP_HEIGHT
    os2.sxHeight = CAP_HEIGHT
    os2.fsType = 0


def build(base_variable: pathlib.Path, output: pathlib.Path) -> None:
    font = instance_black(base_variable)
    copyright_text = font["name"].getDebugName(0)
    outlines = custom_outlines(font)
    keep_needed_glyphs(font)
    glyf, hmtx, cmap = font["glyf"], font["hmtx"], font.getBestCmap()
    for name, path in outlines.items():
        advance = advance_of(name, path)
        placed = centre_in(path, advance)
        glyf[name] = to_glyph(placed)
        glyf[name].recalcBounds(glyf)
        hmtx[name] = (advance, int(round(exact_bounds(placed)[0])))
    hmtx[cmap[ord(" ")]] = (SPACE_ADVANCE, 0)
    rename(font, f"{copyright_text}. Modified as {FAMILY}: custom 0, 1, 2 and 8, emboldened, tabular digits and their signs only.")
    set_metrics(font)
    font.save(output)


def main(argv: list[str]) -> int:
    output = pathlib.Path(argv[1])
    base = pathlib.Path(argv[2]) if len(argv) > 2 else obtain_base(output.parent)
    build(base, output)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
