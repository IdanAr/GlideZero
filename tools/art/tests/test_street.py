"""Puts the real street riders on their shared skeleton, in a folder of their own."""
import json
import tempfile
import unittest
from pathlib import Path

from test_clean import TOOLS, finish, probe, start

REPO = TOOLS.parents[1]
RIDERS = "game/Assets/Hoverboard/Art/Riders"
IDS = [item["id"] for item in json.loads((REPO / "art/manifest.json").read_text())["assets"]
       if item.get("rig") == "street_rig" and item["kind"] == "outfit"]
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
        measured = {i: root / f"{i}.json" for i in IDS}
        for process in [probe("skins", root / RIDERS / f"{i}.fbx", m) for i, m in measured.items()]:
            finish(process)
        cls.models = {i: json.loads(m.read_text()) for i, m in measured.items()}

    def test_there_are_two(self):
        self.assertEqual(["outfit-street-orange", "outfit-street-blue"], IDS)

    def test_they_share_one_skeleton(self):
        first, second = (self.models[i]["bones"] for i in IDS)
        self.assertEqual(first, second)
        self.assertEqual({"street_rig"}, {m["rig"] for m in self.models.values()})
        self.assertLessEqual({f"mixamorig:{b}" for b in BODY} | {"Board"}, set(first))
        self.assertEqual(9, len([b for b in first if b.startswith("Loose_")]))

    def test_each_is_one_mesh_on_the_rig(self):
        for name, model in self.models.items():
            self.assertEqual(["Body"], list(model["meshes"]), name)
            self.assertEqual("street_rig", model["meshes"]["Body"]["rig"], name)

    def test_every_vertex_is_weighted(self):
        for name, model in self.models.items():
            body = model["meshes"]["Body"]
            self.assertLessEqual(body["most"], 4, name)
            self.assertAlmostEqual(1, body["least_sum"], places=3, msg=name)
            self.assertAlmostEqual(1, body["most_sum"], places=3, msg=name)

    def test_hair_hem_and_trousers_all_swing(self):
        for name, model in self.models.items():
            loose = {b for b in model["meshes"]["Body"]["bones"] if b.startswith("Loose_")}
            self.assertEqual({b for b in model["bones"] if b.startswith("Loose_")}, loose, name)

    def test_they_stand_on_the_ground_at_their_height(self):
        for name, model in self.models.items():
            body = model["meshes"]["Body"]
            self.assertAlmostEqual(0, body["low"][2], delta=0.015, msg=name)
            self.assertAlmostEqual(1.8, body["high"][2], delta=0.03, msg=name)

    def test_they_are_about_seven_heads_tall(self):
        for name, model in self.models.items():
            heads = 1.8 / (model["crown"] - model["chin"])
            self.assertTrue(6.5 <= heads <= 7.5, f"{name}: {heads:.2f} heads")


if __name__ == "__main__":
    unittest.main()
