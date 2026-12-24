"""The blurred pictures behind the menus that backdrops.py makes."""
import sys
import unittest

import numpy as np
from PIL import Image

from test_clean import TOOLS

sys.path.insert(0, str(TOOLS))
import backdrops  # noqa: E402


class BackdropTests(unittest.TestCase):
    def test_every_track_picture_has_one(self):
        self.assertIn("alleys", backdrops.tracks())
        for track in backdrops.tracks():
            self.assertTrue((backdrops.FOLDER / f"blur-{track}.png").exists(), track)

    def test_the_files_are_what_the_script_makes(self):
        for track in backdrops.tracks():
            made = np.asarray(backdrops.blurred(track))
            np.testing.assert_array_equal(made, np.asarray(Image.open(backdrops.FOLDER / f"blur-{track}.png")), track)

    def test_dark_enough_for_white_words_and_never_black(self):
        for track in backdrops.tracks():
            made = np.asarray(backdrops.blurred(track)).astype(float) / 255
            light = made @ np.array([0.2126, 0.7152, 0.0722])
            self.assertLess(light.max(), 0.42, track)
            self.assertGreater(light.mean(), 0.05, track)

    def test_nothing_sharp_is_left(self):
        for track in backdrops.tracks():
            made = np.asarray(backdrops.blurred(track)).astype(float)
            for axis in (0, 1):
                self.assertLess(np.abs(np.diff(made, axis=axis)).max(), 12, track)


if __name__ == "__main__":
    unittest.main()
