import json
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

from test_clean import PROPS, TOOLS, finish, probe, start

ROOT = TOOLS.parents[1]
BOX = "prop-perk-box"


class PerkBoxTests(unittest.TestCase):
    """The perk box of the street tracks, as the script makes it."""

    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        root = Path(folder.name)
        (root / "art").mkdir()
        cls.manifest = (ROOT / "art/manifest.json").read_text()
        (root / "art/manifest.json").write_text(cls.manifest)
        finish(start(TOOLS / "run.sh", "perk-box", root=root))
        cls.folder = root / PROPS
        finish(probe("parts", cls.folder / f"{BOX}.fbx", root / "parts.json"))
        cls.parts = json.loads((root / "parts.json").read_text())

    def points(self, *names):
        return np.concatenate([np.array(self.parts[name]["points"]) for name in names or self.parts])

    def test_it_is_a_case_its_lights_and_a_ring(self):
        self.assertEqual({BOX, "glow", "ring"}, set(self.parts))

    def test_it_stands_1_3_metres_high_on_the_ground(self):
        heights = self.points()[:, 2]
        self.assertAlmostEqual(0, heights.min(), delta=0.005)
        self.assertAlmostEqual(1.3, heights.max(), delta=0.01)

    def test_budget_and_closed(self):
        count = sum(len(part["triangles"]) for part in self.parts.values())
        self.assertLessEqual(count, 2000)
        self.assertGreater(count, 500, "too plain")
        for name, part in self.parts.items():
            self.assertEqual(0, part["open"], name)

    def test_the_ring_turns_clear_of_the_case(self):
        ring, case = (np.hypot(*self.points(*names)[:, :2].T) for names in (("ring",), (BOX, "glow")))
        self.assertGreater(ring.min(), case.max() + 0.02)
        # Four boxes stand side by side, 4 m apart.
        self.assertLess(ring.max(), 1.2)

    def test_the_ring_has_gaps_so_that_it_is_seen_to_turn(self):
        points = self.points("ring")
        angles = np.sort(np.arctan2(points[:, 1], points[:, 0]))
        gaps = np.diff(np.append(angles, angles[0] + 2 * np.pi))
        self.assertGreaterEqual((gaps > np.radians(15)).sum(), 2)

    def test_it_glows_on_every_side_and_on_top(self):
        points = self.points("glow")
        for x, y in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            self.assertGreater((points[:, 0] * x + points[:, 1] * y).max(), 0.4)
        self.assertGreater(np.array(self.parts["glow"]["up"]).max(), 0.9)

    def test_the_picture_is_dark_and_not_plain(self):
        picture = np.asarray(Image.open(self.folder / f"{BOX}.png").convert("L")).astype(float)
        self.assertEqual((512, 512), picture.shape)
        self.assertLess(np.median(picture), 90)
        self.assertGreater(len(np.unique(picture)), 20)

    def test_it_is_made_here_at_no_cost(self):
        item = next(item for item in json.loads(self.manifest)["assets"] if item["id"] == BOX)
        self.assertEqual((0, "Made for this project"), (item["credits"], item["licence"]))


if __name__ == "__main__":
    unittest.main()
