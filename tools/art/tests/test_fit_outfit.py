"""Fits the real base rider and outfits, in a folder of their own."""
import json
import tempfile
import unittest
from pathlib import Path

from test_clean import TOOLS, finish, probe, start

REPO = TOOLS.parents[1]
RIDERS = "game/Assets/Hoverboard/Art/Riders"
OUTFITS = [item["id"] for item in json.loads((REPO / "art/manifest.json").read_text())["assets"]
           if item["kind"] == "outfit" and "rig" not in item]
PIECES = {"Head", "Top", "Legs", "Shoes"}


def bones_named(bones, *parts):
    return {b for b in bones if any(p in b for p in parts)}


class FitOutfitTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        root = Path(folder.name)
        (root / "art").symlink_to(REPO / "art")
        ids = ["rider-base", *OUTFITS]
        for process in [start(TOOLS / "run.sh", "fit-outfit", i, root=root) for i in ids]:
            finish(process)
        measured = {i: root / f"{i}.json" for i in ids}
        for process in [probe("skins", root / RIDERS / f"{i}.fbx", m) for i, m in measured.items()]:
            finish(process)
        cls.models = {i: json.loads(m.read_text()) for i, m in measured.items()}
        cls.base = cls.models["rider-base"]
        cls.outfits = {i: cls.models[i] for i in OUTFITS}

    def test_base_has_the_shared_skeleton_with_a_board_bone(self):
        self.assertEqual("hb_rig", self.base["rig"])
        self.assertIn("Board", self.base["bones"])
        self.assertEqual(29, len(self.base["bones"]))
        self.assertEqual(1, len(self.base["meshes"]))

    def test_outfits_have_the_base_skeleton(self):
        for name, model in self.outfits.items():
            self.assertEqual(self.base["bones"], model["bones"], name)

    def test_outfits_have_four_pieces_on_the_rig(self):
        for name, model in self.outfits.items():
            self.assertEqual(PIECES, set(model["meshes"]), name)
            for piece, mesh in model["meshes"].items():
                self.assertEqual("hb_rig", mesh["rig"], f"{name} {piece}")

    def test_every_vertex_is_weighted(self):
        for name, model in self.models.items():
            for piece, mesh in model["meshes"].items():
                self.assertLessEqual(mesh["most"], 4, f"{name} {piece}")
                self.assertAlmostEqual(1, mesh["least_sum"], places=3, msg=f"{name} {piece}")
                self.assertAlmostEqual(1, mesh["most_sum"], places=3, msg=f"{name} {piece}")
                self.assertLessEqual(set(mesh["bones"]), set(self.base["bones"]), f"{name} {piece}")

    def test_pieces_only_follow_their_own_part_of_the_body(self):
        for name, model in self.outfits.items():
            meshes = model["meshes"]
            self.assertFalse(bones_named(meshes["Head"]["bones"], "Arm", "Hand", "Leg", "Foot", "Toe"), name)
            self.assertFalse(bones_named(meshes["Top"]["bones"], "Leg", "Foot", "Toe"), name)
            self.assertFalse(bones_named(meshes["Legs"]["bones"], "Arm", "Hand", "Head", "Neck"), name)
            self.assertFalse(bones_named(meshes["Shoes"]["bones"], "Arm", "Hand", "Hips", "Spine"), name)

    def test_pieces_reach_into_the_one_below(self):
        """So that no gap shows when a piece is worn with another outfit's."""
        for name, model in self.outfits.items():
            for other_name, other in self.outfits.items():
                for upper, lower in (("Head", "Top"), ("Legs", "Shoes")):
                    self.assertGreater(other["meshes"][lower]["high"][2], model["meshes"][upper]["low"][2] + 0.03,
                                       f"{name} {upper} on {other_name} {lower}")

    def test_outfits_stand_on_the_ground_at_their_height(self):
        for name, model in self.outfits.items():
            low = min(m["low"][2] for m in model["meshes"].values())
            high = max(m["high"][2] for m in model["meshes"].values())
            self.assertAlmostEqual(0, low, places=2, msg=name)
            self.assertAlmostEqual(1.8, high, delta=0.03, msg=name)


if __name__ == "__main__":
    unittest.main()
