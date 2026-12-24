import json
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from test_clean import TOOLS, finish, probe, start

ROOT = TOOLS.parents[1]
SIZES = {"board-allround": (1.80, 0.70), "board-rocket": (2.25, 0.60), "board-carver": (1.60, 0.95)}
# How much shorter a board is drawn at a rider's side, and how high the hand on it is.
BESIDE, HAND = 0.8, 0.95


class BoardTests(unittest.TestCase):
    """The three boards as the script makes them. They point along -Y here, which is forward in the game."""

    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        root = Path(folder.name)
        (root / "art").mkdir()
        cls.manifest = (ROOT / "art/manifest.json").read_text()
        (root / "art/manifest.json").write_text(cls.manifest)
        finish(start(TOOLS / "run.sh", "boards", root=root))
        cls.folder = root / "game/Assets/GlideZero/Art/Boards"
        outs = {name: root / f"{name}.json" for name in SIZES}
        for process in [probe("parts", cls.folder / f"{name}.fbx", out) for name, out in outs.items()]:
            finish(process)
        cls.boards = {name: json.loads(out.read_text()) for name, out in outs.items()}

    def points(self, name, part=None):
        parts = self.boards[name]
        return np.concatenate([np.array(p["points"]) for key, p in parts.items() if part in (None, key)])

    def test_each_is_a_body_and_a_glow(self):
        for name, parts in self.boards.items():
            self.assertEqual({name, "glow"}, set(parts), name)

    def test_sizes(self):
        for name, (length, width) in SIZES.items():
            points = self.points(name)
            low, high = points.min(0), points.max(0)
            self.assertAlmostEqual(length, high[1] - low[1], delta=0.01, msg=name)
            self.assertAlmostEqual(width, high[0] - low[0], delta=0.01, msg=name)
            self.assertAlmostEqual(0, high[1] + low[1], delta=0.005, msg=name)
            self.assertLessEqual(high[2] - low[2], 0.16, name)
            self.assertGreater(high[2] - low[2], 0.10, name)

    def test_the_deck_is_flat_with_its_top_at_zero(self):
        for name, parts in self.boards.items():
            self.assertLessEqual(self.points(name)[:, 2].max(), 0.006, name)
            body = parts[name]
            points = np.array(body["points"])
            deck = [t for t, up in zip(body["triangles"], body["up"]) if up > 0.99 and abs(points[t][:, 2]).max() < 0.001]
            area = 0
            for one, two, three in deck:
                a, b = points[two] - points[one], points[three] - points[one]
                area += abs(a[0] * b[1] - a[1] * b[0]) / 2
            length, width = SIZES[name]
            self.assertGreater(area, 0.5 * length * width, name)

    def test_budget_and_closed(self):
        for name, parts in self.boards.items():
            self.assertLessEqual(sum(len(p["triangles"]) for p in parts.values()), 3000, name)
            self.assertGreater(sum(len(p["triangles"]) for p in parts.values()), 1200, f"{name}: too plain")
            for part in parts.values():
                self.assertEqual(0, part["open"], name)

    def test_the_glow_is_seen_from_above_from_below_and_from_the_side(self):
        for name, parts in self.boards.items():
            ups = np.array(parts["glow"]["up"])
            self.assertTrue((ups > 0.9).any() and (ups < -0.9).any() and (abs(ups) < 0.3).any(), name)

    def silhouette(self, name):
        picture = Image.new("1", (500, 500))
        draw = ImageDraw.Draw(picture)
        for part in self.boards[name].values():
            points = np.array(part["points"])[:, :2] * 200 + 250
            for triangle in part["triangles"]:
                draw.polygon([tuple(points[i]) for i in triangle], fill=1)
        return np.asarray(picture)

    def test_the_outlines_differ(self):
        shapes = {name: self.silhouette(name) for name in SIZES}
        for one in shapes:
            for other in shapes:
                if one < other:
                    apart = (shapes[one] ^ shapes[other]).sum() / min(shapes[one].sum(), shapes[other].sum())
                    self.assertGreater(apart, 0.15, f"{one} and {other}")

    def test_the_rocket_has_a_pointed_nose_and_the_carver_a_square_tail(self):
        def width(name, share):
            points = self.points(name)
            near = points[abs(points[:, 1] - share * SIZES[name][0] / 2) < 0.02]
            return np.ptp(near[:, 0]) / SIZES[name][1] if len(near) else None
        self.assertLess(width("board-rocket", -0.97), 0.4)
        self.assertGreater(width("board-carver", 0.97), 0.6)

    def test_the_manifest_says_where_a_hand_holds_it(self):
        entries = {item["id"]: item for item in json.loads(self.manifest)["assets"]}
        for name, (length, _) in SIZES.items():
            # As the game has it: x to the right, y up, z forward. The hand is on the left edge as
            # seen with the board stood on its tail, deck to the front: +x.
            x, y, z = entries[name]["hold"]
            self.assertAlmostEqual(HAND, (length / 2 + z) * BESIDE, delta=0.06, msg=name)
            rim = self.points(name)
            near = rim[abs(rim[:, 1] + z) < 0.05]
            self.assertAlmostEqual(near[:, 0].max(), x, delta=0.01, msg=name)
            self.assertTrue(-0.06 < y < -0.01, name)

    def test_the_picture_is_dark_and_not_plain(self):
        for name in SIZES:
            picture = np.asarray(Image.open(self.folder / f"{name}.png").convert("L")).astype(float)
            self.assertEqual((1024, 1024), picture.shape)
            self.assertLess(np.median(picture), 90, name)
            self.assertGreater(len(np.unique(picture)), 20, name)

    def test_they_are_made_here_at_no_cost(self):
        for item in json.loads(self.manifest)["assets"]:
            if item["id"] in SIZES:
                self.assertEqual((0, "Made for this project"), (item["credits"], item["licence"]))


if __name__ == "__main__":
    unittest.main()
