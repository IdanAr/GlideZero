"""Puts the real street riders on their shared skeleton, in a folder of their own."""
import json
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

from test_clean import TOOLS, finish, probe, start

sys.path.insert(0, str(TOOLS))
import recolour  # noqa: E402

REPO = TOOLS.parents[1]
RIDERS = "game/Assets/GlideZero/Art/Riders"
IDS = [item["id"] for item in json.loads((REPO / "art/manifest.json").read_text())["assets"]
       if item.get("rig") == "street_rig" and item["kind"] == "outfit"]
ITEMS = {item["id"]: item for item in json.loads((REPO / "art/manifest.json").read_text())["assets"]}
PIECES = ("Head", "Top", "Legs", "Shoes")
BODY = {"Hips", "Spine", "Spine2", "Neck", "Head", "LeftArm", "RightHand", "LeftUpLeg", "RightFoot"}


class StreetTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        root = Path(folder.name)
        (root / "art").symlink_to(REPO / "art")
        for process in [start(TOOLS / "run.sh", "fit-outfit", i, root=root) for i in IDS]:
            finish(process)
        cls.pictures = {i: [np.asarray(Image.open(root / RIDERS / f"{i}{n}.png").convert("RGB")).astype(float) / 255
                            for n in ("", "-2")] for i in IDS}
        measured = {i: root / f"{i}.json" for i in IDS}
        for process in [probe("skins", root / RIDERS / f"{i}.fbx", m) for i, m in measured.items()]:
            finish(process)
        cls.models = {i: json.loads(m.read_text()) for i, m in measured.items()}
        fits = root / "fits.json"
        finish(probe("clothes", fits, *[root / RIDERS / f"{i}.fbx" for i in IDS]))
        cls.pairs = json.loads(fits.read_text())

    def test_there_are_four(self):
        self.assertEqual([f"outfit-street-{c}" for c in ("orange", "blue", "green", "white")], IDS)

    def test_they_share_one_skeleton(self):
        first = self.models[IDS[0]]["bones"]
        for name, model in self.models.items():
            self.assertEqual(first, model["bones"], name)
        self.assertEqual({"street_rig"}, {m["rig"] for m in self.models.values()})
        self.assertLessEqual({f"mixamorig:{b}" for b in BODY} | {"Board"}, set(first))
        self.assertEqual(9, len([b for b in first if b.startswith("Loose_")]))

    def test_each_has_four_pieces_on_the_rig(self):
        for name, model in self.models.items():
            self.assertEqual(set(PIECES), set(model["meshes"]), name)
            self.assertEqual({"street_rig"}, {m["rig"] for m in model["meshes"].values()}, name)
            self.assertLessEqual(sum(m["triangles"] for m in model["meshes"].values()), 30000, name)

    def test_skin_is_a_material_of_its_own_on_heads_and_tops(self):
        for name, model in self.models.items():
            for piece, mesh in model["meshes"].items():
                wanted = {"cloth", "skin"} if piece in ("Head", "Top") else {"cloth"}
                self.assertEqual(wanted, set(mesh["materials"]), f"{name} {piece}")
                self.assertEqual(0, mesh["first"], f"{name} {piece}: Unity numbers materials as they come")

    def test_every_vertex_is_weighted(self):
        for name, model in self.models.items():
            for piece, mesh in model["meshes"].items():
                self.assertLessEqual(mesh["most"], 4, f"{name} {piece}")
                self.assertAlmostEqual(1, mesh["least_sum"], places=3, msg=f"{name} {piece}")
                self.assertAlmostEqual(1, mesh["most_sum"], places=3, msg=f"{name} {piece}")

    def test_hair_hem_and_trousers_all_swing(self):
        for name, model in self.models.items():
            loose = {b for m in model["meshes"].values() for b in m["bones"] if b.startswith("Loose_")}
            self.assertEqual({b for b in model["bones"] if b.startswith("Loose_")}, loose, name)

    def test_no_small_islands(self):
        for name, model in self.models.items():
            for piece, mesh in model["meshes"].items():
                self.assertGreaterEqual(mesh["islands"][0], 60, f"{name} {piece}: {mesh['islands'][:8]}")

    def test_shoes_have_no_trouser_colour(self):
        for name in IDS:
            places = np.array(self.models[name]["meshes"]["Shoes"]["places"]["cloth"]).reshape(-1, 2)
            picture = self.pictures[name][0]
            paint = picture[::-1][recolour.cover(places, picture.shape[:2])]
            shade = rgb(ITEMS[name]["colours"]["trousers"][0])
            self.assertLess((np.linalg.norm(paint - shade, axis=1) < 0.06).mean(), 0.05, name)

    def test_no_gap_between_any_two_pieces(self):
        self.assertEqual(16, len(self.pairs))
        for pair, fit in self.pairs.items():
            for place in ("neck", "waist"):
                self.assertGreaterEqual(fit[place], 0.02, f"{pair}: {place}")
            self.assertGreaterEqual(min(fit["ankles"]), 0.02, f"{pair}: ankles")

    def test_everybody_stands_on_the_same_ankles(self):
        for pair, fit in self.pairs.items():
            self.assertLessEqual(max(fit["feet"]), 0.02, pair)

    def test_trousers_stay_inside_every_top(self):
        for pair, fit in self.pairs.items():
            self.assertLessEqual(fit["poking"], 0.01, pair)
            self.assertGreater(fit["spare"], 0.004, pair)

    def test_they_stand_on_the_ground_at_their_height(self):
        for name, model in self.models.items():
            self.assertAlmostEqual(0, model["meshes"]["Shoes"]["low"][2], delta=0.015, msg=name)
            self.assertAlmostEqual(1.8, model["meshes"]["Head"]["high"][2], delta=0.03, msg=name)

    def test_they_are_about_seven_heads_tall(self):
        for name, model in self.models.items():
            heads = 1.8 / (model["crown"] - model["chin"])
            self.assertTrue(6.5 <= heads <= 7.5, f"{name}: {heads:.2f} heads")

    def test_black_hair_has_no_skin_colour_on_its_tips(self):
        for name in ("outfit-street-orange", "outfit-street-white"):
            hair = np.array(self.models[name]["meshes"]["Head"]["hair"]).reshape(-1, 2)
            for picture in self.pictures[name]:
                paint = picture[::-1][recolour.cover(hair, picture.shape[:2])]
                self.assertGreater(len(paint), 50000, name)
                # Not none: along its edges a triangle shares pixels with the collar and the face.
                self.assertLess((paint.max(axis=1) > 0.4).mean(), 0.002, name)

    def test_colourway_leaves_skin_hair_and_ink_alone(self):
        for name, (first, second) in self.pictures.items():
            moved = np.abs(second - first).max(axis=2)
            ink = first.max(axis=2) < 0.2
            self.assertLessEqual(moved[ink].max(), 2 / 255, f"{name}: ink")
            for material in ("skin", "hair"):
                for shade in ITEMS[name]["colours"][material]:
                    near = np.linalg.norm(first - rgb(shade), axis=2) < 0.06
                    self.assertGreater(near.sum(), 500, f"{name}: {material} {shade}")
                    self.assertLessEqual(moved[near].max(), 2 / 255, f"{name}: {material} {shade}")
            jacket = np.linalg.norm(first - rgb(ITEMS[name]["colours"]["jacket"][0]), axis=2) < 0.12
            goal = rgb(ITEMS[name]["colourways"][0]["mainColor"])
            now = np.median(second[jacket], axis=0)
            self.assertGreater(jacket.sum(), 20000, name)
            np.testing.assert_allclose(now / now.max(), goal / goal.max(), atol=0.08, err_msg=name)

    def test_colourway_leaves_none_of_the_first_colour(self):
        for name, pictures in self.pictures.items():
            # Also between the pieces: from far off the paint there shows along their edges.
            old = rgb(ITEMS[name]["colours"]["jacket"][0])
            before, after = (int((np.linalg.norm(p - old, axis=2) < 0.12).sum()) for p in pictures)
            self.assertLess(after, 0.01 * before, name)


def rgb(colour):
    return np.array([int(colour[i:i + 2], 16) / 255 for i in (1, 3, 5)])


if __name__ == "__main__":
    unittest.main()
