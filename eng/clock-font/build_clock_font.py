"""Builds the Detox Clock display font (digits, colon, space) from Bodoni Moda (SIL OFL 1.1). Usage: python3 build_clock_font.py OUT.ttf [BASE_VARIABLE.ttf]."""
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
EMBOLDEN = 16
CAP_HEIGHT = 1500
ASCENT = 1600
DESCENT = 100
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


def build_plain(font: TTFont, name: str) -> Path:
    return embolden(glyph_path(font, name), EMBOLDEN)


def exact_bounds(path: Path) -> tuple[float, float, float, float]:
    pen = BoundsPen(None)
    path.draw(pen)
    return pen.bounds


def centre_in(path: Path, advance: int) -> Path:
    left, _, right, _ = exact_bounds(path)
    return path.transform(1, 0, 0, 1, advance / 2 - (left + right) / 2, 0)


def to_glyph(path: Path):
    pen = TTGlyphPen(None)
    path.draw(Cu2QuPen(pen, max_err=1.0, reverse_direction=True))
    return pen.glyph()


def custom_outlines(font: TTFont) -> dict[str, Path]:
    outlines = {name: build_plain(font, name) for name in DIGIT_NAMES}
    outlines["zero"] = build_zero(font)
    outlines["one"] = build_one()
    outlines["two"] = build_two(font)
    outlines["eight"] = build_eight(font)
    outlines["colon"] = embolden(glyph_path(font, "colon"), EMBOLDEN)
    return outlines


def keep_needed_glyphs(font: TTFont) -> None:
    options = Options()
    options.layout_features = []
    options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
    options.notdef_outline = True
    options.drop_tables += ["DSIG", "STAT", "GSUB", "GPOS", "GDEF", "kern", "MVAR", "HVAR", "avar", "fvar", "gvar"]
    subsetter = Subsetter(options)
    subsetter.populate(unicodes=[ord(c) for c in "0123456789: "])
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
        advance = COLON_ADVANCE if name == "colon" else DIGIT_ADVANCE
        placed = centre_in(path, advance)
        glyf[name] = to_glyph(placed)
        glyf[name].recalcBounds(glyf)
        hmtx[name] = (advance, int(round(exact_bounds(placed)[0])))
    hmtx[cmap[ord(" ")]] = (SPACE_ADVANCE, 0)
    rename(font, f"{copyright_text}. Modified as {FAMILY}: custom 0, 1, 2 and 8, emboldened, tabular, digits only.")
    set_metrics(font)
    font.save(output)


def main(argv: list[str]) -> int:
    output = pathlib.Path(argv[1])
    base = pathlib.Path(argv[2]) if len(argv) > 2 else obtain_base(output.parent)
    build(base, output)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
