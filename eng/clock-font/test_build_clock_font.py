import pathlib
import tempfile
import unittest

from fontTools.ttLib import TTFont

import build_clock_font

DIGITS = "0123456789"


class BuildClockFontTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.directory = tempfile.TemporaryDirectory()
        cls.addClassCleanup(cls.directory.cleanup)
        output = pathlib.Path(cls.directory.name) / "DetoxClock.ttf"
        build_clock_font.build(build_clock_font.obtain_base(pathlib.Path(cls.directory.name)), output)
        cls.font = TTFont(output)

    def test_contains_digits_colon_and_space(self):
        cmap = self.font.getBestCmap()
        for character in DIGITS + ": ":
            self.assertIn(ord(character), cmap, character)

    def test_digits_are_tabular(self):
        cmap = self.font.getBestCmap()
        advances = {self.font["hmtx"][cmap[ord(d)]][0] for d in DIGITS}
        self.assertEqual({build_clock_font.DIGIT_ADVANCE}, advances)

    def test_every_digit_has_an_outline_inside_its_cell(self):
        cmap = self.font.getBestCmap()
        for digit in DIGITS:
            glyph = self.font["glyf"][cmap[ord(digit)]]
            self.assertGreater(glyph.numberOfContours, 0, digit)
            self.assertGreaterEqual(glyph.xMin, 0, digit)
            self.assertLessEqual(glyph.xMax, build_clock_font.DIGIT_ADVANCE, digit)

    def test_family_name_differs_from_the_base(self):
        names = {record.nameID: record.toUnicode() for record in self.font["name"].names if record.platformID == 3}
        self.assertEqual("Detox Clock", names[1])
        self.assertEqual("Detox Clock", names[4])
        self.assertNotIn("Bodoni", names[1])


if __name__ == "__main__":
    unittest.main()
