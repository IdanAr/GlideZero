"""Recolours one piece's part of a picture that all the pieces share."""
import sys
import unittest

import numpy as np

from test_clean import TOOLS

sys.path.insert(0, str(TOOLS))
import recolour  # noqa: E402

TEAL, CREAM, ORANGE = "#0C7A72", "#FAE8D2", "#FF7A1A"


def picture(left, right, size=16):
    pixels = np.ones((size, size, 4), dtype=np.float32)
    pixels[:, : size // 2, :3] = recolour.rgb(left)
    pixels[:, size // 2:, :3] = recolour.rgb(right)
    return pixels


WHOLE = [((0, 0), (1, 0), (1, 1)), ((0, 0), (1, 1), (0, 1))]
BOTTOM = [((0, 0), (1, 0), (1, 0.5)), ((0, 0), (1, 0.5), (0, 0.5))]
TOP = [((0, 0.5), (1, 0.5), (1, 1)), ((0, 0.5), (1, 1), (0, 1))]


class RecolourTests(unittest.TestCase):
    def close(self, colour, pixel):
        np.testing.assert_allclose(recolour.rgb(colour), pixel[:3], atol=0.02)

    def test_only_the_colour_named_changes(self):
        pixels = picture(TEAL, CREAM)
        recolour.apply(pixels, {"Head": WHOLE}, {"Head": {TEAL: ORANGE}})
        self.close(ORANGE, pixels[8, 2])
        self.close(CREAM, pixels[8, 13])

    def test_only_the_piece_named_changes(self):
        pixels = picture(TEAL, TEAL)
        recolour.apply(pixels, {"Head": BOTTOM, "Legs": TOP}, {"Head": {TEAL: ORANGE}})
        self.close(ORANGE, pixels[2, 4])
        self.close(TEAL, pixels[13, 4])

    def test_darker_paint_stays_darker(self):
        pixels = picture(TEAL, TEAL)
        pixels[:, 8:, :3] *= 0.8
        recolour.apply(pixels, {"Head": WHOLE}, {"Head": {TEAL: ORANGE}})
        self.assertLess(pixels[8, 13, 0], pixels[8, 2, 0] - 0.1)

    def test_white_changes_with_its_shadows_but_grey_does_not(self):
        pixels = picture("#F9F9F9", "#4C4E53")
        pixels[:8, :8, :3] = recolour.rgb("#DBDBDE")
        recolour.apply(pixels, {"Top": WHOLE}, {"Top": {"#F9F9F9": "#FF5FA2"}})
        self.close("#FF5FA2", pixels[12, 2])
        self.assertLess(pixels[2, 2, 1], 0.45)
        self.close("#4C4E53", pixels[8, 13])

    def test_an_unknown_piece_is_refused(self):
        with self.assertRaises(SystemExit):
            recolour.apply(picture(TEAL, TEAL), {"Head": WHOLE}, {"Hat": {TEAL: ORANGE}})


if __name__ == "__main__":
    unittest.main()
