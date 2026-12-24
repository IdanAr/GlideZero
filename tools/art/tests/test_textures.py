"""The road, plank, ground and wall pictures that textures.py draws."""
import sys
import unittest

import numpy as np
from PIL import Image

from test_clean import TOOLS

sys.path.insert(0, str(TOOLS))
import textures  # noqa: E402

FOLDER = TOOLS.parents[1] / "game/Assets/GlideZero/Art/Textures"


def brightness(picture):
    return picture.astype(float).mean() / 255


class TextureTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.pictures = {name: textures.draw(name) for name in textures.NAMES}

    def test_every_surface_has_a_picture_for_day_and_night(self):
        for surface in ("road", "planks", "grass", "paving", "barrier", "ramp"):
            for time in ("day", "night"):
                self.assertIn(f"{surface}-{time}", textures.NAMES)

    def test_the_alley_has_its_own_surfaces(self):
        for name in ("road-alley", "barrier-alley", "ramp-alley", "yard-alley", "gravel-alley", "puddle", "ice",
                     "sheet-metal", "graffiti-a", "graffiti-b"):
            self.assertIn(name, textures.NAMES)

    def test_the_city_has_its_own_surfaces(self):
        for name in ("road-city", "barrier-city", "ramp-city", "yard-city", "facade-city-a", "facade-city-b", "strip-city-left",
                     "strip-city-right"):
            self.assertIn(name, textures.NAMES)

    def test_the_city_road_is_calmer_and_darker_than_the_alleys(self):
        def busy(name):
            # Between the painted edges.
            return self.pictures[name].astype(float).mean(axis=2)[:, 90:-90].std()
        self.assertLess(busy("road-city"), busy("road-alley"))
        self.assertLess(brightness(self.pictures["road-city"]), 0.5 * brightness(self.pictures["road-alley"]))

    def test_the_city_road_is_darker_than_every_city_prop(self):
        road = brightness(self.pictures["road-city"])
        props = sorted((FOLDER.parent / "Props").glob("prop-city-*.png"))
        self.assertEqual(8, len(props))
        for prop in props:
            self.assertLess(road, brightness(np.asarray(Image.open(prop).convert("RGB"))), prop.name)

    def test_the_gates_red_is_nowhere_else_in_the_city(self):
        for name in textures.NAMES:
            if "-city" in name:
                red, green, blue = np.moveaxis(self.pictures[name].astype(int), 2, 0)
                self.assertFalse(((red > 180) & (green < 90) & (blue < 90)).any(), name)

    def test_slippery_ground_stands_out_from_the_alley_road(self):
        road = self.pictures["road-alley"].astype(float).mean(axis=(0, 1))
        for name in ("puddle", "ice"):
            middle = self.pictures[name].astype(float)[64:-64, 64:-64].mean(axis=(0, 1))
            self.assertGreater(np.abs(middle - road).max(), 60, name)
        self.assertGreater(brightness(self.pictures["ice"]), 1.2 * brightness(self.pictures["puddle"]))

    def test_the_same_on_every_run(self):
        for name, picture in self.pictures.items():
            np.testing.assert_array_equal(picture, textures.draw(name), name)

    def test_the_files_are_what_the_script_draws(self):
        for name, picture in self.pictures.items():
            np.testing.assert_array_equal(picture, np.asarray(Image.open(FOLDER / f"{name}.png")), name)

    def test_repeats_without_a_seam_along_the_road(self):
        for name, picture in self.pictures.items():
            if name.startswith("graffiti"):
                continue  # As high as its wall, so it never repeats upwards.
            rows = picture.astype(float)
            steps = np.abs(np.diff(rows, axis=0)).mean(axis=(1, 2))
            seam = np.abs(rows[0] - rows[-1]).mean()
            self.assertLessEqual(seam, steps.max() + 1, name)

    def test_grass_and_paving_repeat_sideways_too(self):
        for name in textures.NAMES:
            if name.startswith(("grass", "paving", "yard", "gravel", "facade")):
                columns = self.pictures[name].astype(float)
                steps = np.abs(np.diff(columns, axis=1)).mean(axis=(0, 2))
                self.assertLessEqual(np.abs(columns[:, 0] - columns[:, -1]).mean(), steps.max() + 1, name)

    def test_the_road_is_the_calmest_surface(self):
        for time in ("day", "night"):
            # Between the painted edges, where riders are seen against it.
            def busy(surface):
                picture = self.pictures[f"{surface}-{time}"].astype(float).mean(axis=2)
                rim = picture.shape[1] // 12
                return picture[:, rim:-rim].std()
            for other in ("planks", "paving", "ramp"):
                self.assertLess(busy("road"), busy(other), f"{other}-{time}")

    def test_the_alley_road_is_calmer_than_what_lies_beside_and_on_it(self):
        def busy(name):
            return self.pictures[name].astype(float).mean(axis=2)[:, 90:-90].std()
        for other in ("ramp-alley", "puddle", "ice", "graffiti-a", "graffiti-b"):
            self.assertLess(busy("road-alley"), busy(other), other)

    def test_night_is_dark(self):
        self.assertLess(brightness(self.pictures["road-night"]), 0.3)
        for surface in ("road", "planks", "grass", "paving", "barrier"):
            self.assertLess(brightness(self.pictures[f"{surface}-night"]),
                            0.6 * brightness(self.pictures[f"{surface}-day"]), surface)


if __name__ == "__main__":
    unittest.main()
