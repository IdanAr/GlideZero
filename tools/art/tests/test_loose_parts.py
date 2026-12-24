"""Which points of a street rider swing, and by how much. Plain numbers, without Blender."""
import sys
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import loose_parts  # noqa: E402

# A rider of 1.8 m facing -Y, the left hand towards +X, as in Blender.
JOINTS = {name: np.array(at, dtype=float) for name, at in {
    "Head": (0, 0.04, 1.51), "HeadTop_End": (0, 0.0, 1.77), "Spine2": (0, 0.04, 1.36), "Hips": (0, 0.03, 1.03),
    "LeftLeg": (0.17, -0.03, 0.58), "LeftFoot": (0.24, 0.05, 0.18),
    "RightLeg": (-0.17, -0.03, 0.58), "RightFoot": (-0.24, 0.05, 0.18)}.items()}
SKIN, HAIR, JACKET, SHIRT, TROUSERS, SHOES = "skin", "hair", "jacket", "shirt", "trousers", "shoes"
HEM = 1.08

# (where, what it is, the bones it follows)
POINTS = {
    "nose": ((0, -0.10, 1.62), SKIN, {"Head": 1}),
    "chin": ((0, -0.07, 1.53), SKIN, {"Head": 1}),
    "scalp": ((0, 0.01, 1.765), HAIR, {"Head": 1}),
    "fringe tip": ((0.05, -0.14, 1.70), HAIR, {"Head": 1}),
    "ponytail tip": ((0, 0.16, 1.54), HAIR, {"Head": 0.8, "Neck": 0.2}),
    "crown tip": ((0.02, 0.0, 1.81), HAIR, {"Head": 1}),
    "side tip": ((0.165, 0.0, 1.63), HAIR, {"Head": 1}),
    "hem back": ((0, 0.16, HEM), JACKET, {"Spine": 0.6, "Hips": 0.4}),
    "hem left": ((0.16, -0.06, HEM), JACKET, {"Spine": 0.5, "Spine1": 0.3, "Hips": 0.2}),
    "jacket chest": ((0.14, -0.08, 1.36), JACKET, {"Spine2": 0.7, "LeftArm": 0.3}),
    "sleeve": ((0.42, 0.04, 1.10), JACKET, {"LeftForeArm": 1}),
    "shirt": ((0, -0.10, HEM), SHIRT, {"Spine": 1}),
    "knee": ((0.17, -0.10, 0.60), TROUSERS, {"LeftLeg": 0.5, "LeftUpLeg": 0.5}),
    "calf": ((0.21, 0.12, 0.38), TROUSERS, {"LeftLeg": 1}),
    "right calf": ((-0.21, 0.12, 0.38), TROUSERS, {"RightLeg": 1}),
    "strap on the leg": ((-0.23, -0.05, 0.36), JACKET, {"RightLeg": 1}),
    "ankle": ((0.24, 0.10, 0.36), SKIN, {"LeftLeg": 1}),
    "pocket": ((0.2, 0.0, 0.85), JACKET, {"Hips": 0.5, "LeftUpLeg": 0.5}),
    "cuff": ((0.24, 0.08, 0.19), TROUSERS, {"LeftLeg": 0.6, "LeftFoot": 0.4}),
    "shoe": ((0.24, -0.05, 0.05), SHOES, {"LeftFoot": 1}),
    "crowded": ((0.05, 0.16, HEM), JACKET, {"Spine": 0.3, "Hips": 0.3, "LeftUpLeg": 0.2, "Spine1": 0.2}),
}
SWINGS = {"fringe tip", "ponytail tip", "crown tip", "side tip", "hem back", "hem left", "calf", "right calf", "strap on the leg",
          "crowded"}


def loosened():
    names = list(POINTS)
    result = loose_parts.loosen(np.array([POINTS[n][0] for n in names], dtype=float), [POINTS[n][1] for n in names],
                                [POINTS[n][2] for n in names], JOINTS, HEM)
    return dict(zip(names, result))


def loose_share(weights):
    return sum(w for bone, w in weights.items() if bone.startswith("Loose_"))


class LoosePartsTests(unittest.TestCase):
    def test_weights_add_to_one_on_four_bones_at_most(self):
        for name, weights in loosened().items():
            self.assertAlmostEqual(1, sum(weights.values()), places=6, msg=name)
            self.assertLessEqual(len(weights), 4, name)
            self.assertTrue(all(w > 0 for w in weights.values()), name)

    def test_only_hair_hem_and_trouser_legs_swing(self):
        for name, weights in loosened().items():
            if name in SWINGS:
                self.assertGreater(loose_share(weights), 0.25, name)
            else:
                self.assertLess(loose_share(weights), 0.02, name)

    def test_a_point_that_is_not_loose_keeps_its_weights(self):
        for name in ("nose", "sleeve", "shirt", "shoe", "pocket"):
            self.assertEqual(POINTS[name][2], loosened()[name], name)

    def test_the_jacket_hangs_from_the_body_and_not_from_the_legs(self):
        self.assertNotIn("LeftUpLeg", loosened()["crowded"])

    def test_a_stiff_jacket_swings_less_and_keeps_to_the_legs(self):
        # Where jacket, shirt and trousers are one skin, pulling only the jacket off the legs tears it.
        at, own = np.array([(0, 0.16, HEM)]), [{"Hips": 0.5, "LeftUpLeg": 0.5}]
        soft, stiff = (loose_parts.loosen(at, [JACKET], own, JOINTS, HEM, swing=s)[0] for s in (1, 0.2))
        self.assertAlmostEqual(0.2 * loose_share(soft), loose_share(stiff), delta=0.05)
        self.assertGreater(stiff["LeftUpLeg"], 0.1)
        self.assertAlmostEqual(1, sum(stiff.values()), places=6)
        self.assertLessEqual(len(stiff), 4)

    def test_a_long_coat_goes_with_the_legs_under_it(self):
        rng = np.random.default_rng(1)
        legs, bones = [], []
        for side, way in (("Left", 1), ("Right", -1)):
            for z in rng.uniform(0.5, 1.0, 200):
                legs.append((way * 0.14 + rng.uniform(-0.07, 0.07), rng.uniform(-0.09, 0.09), z))
                bend = 0.5 if z < 0.62 else 0
                bones.append({f"{side}UpLeg": 1 - bend, f"{side}Leg": bend} if bend else {f"{side}UpLeg": 1})
        # The cloth and its lining, a centimetre apart, with weights that disagree. Then the chest and a glove.
        coat = [((0.16, -0.12, 0.6), {"Hips": 1}), ((0.16, -0.11, 0.6), {"LeftLeg": 1}),
                ((0, 0.13, 0.6), {"LeftUpLeg": 1}), ((0.12, -0.1, 1.36), {"Spine2": 1}), ((0.3, 0, 0.8), {"LeftHand": 1})]
        made = [TROUSERS] * len(legs) + [JACKET, SHIRT, JACKET, JACKET, SHIRT]
        cloth, lining, tail, chest, glove = loose_parts.loosen(
            np.array(legs + [at for at, _ in coat]), made, bones + [own for _, own in coat], JOINTS, HEM,
            coat=(JACKET, SHIRT))[len(legs):]
        for weights in (cloth, lining):
            self.assertGreater(weights["LeftUpLeg"], 0.7)
            self.assertNotIn("LeftLeg", weights)
        self.assertLess(max(abs(cloth.get(b, 0) - lining.get(b, 0)) for b in {*cloth, *lining}), 0.05)
        self.assertAlmostEqual(tail["LeftUpLeg"], tail["RightUpLeg"], delta=0.15)
        self.assertTrue(0.05 < loose_share(tail) < 0.35)
        self.assertEqual({"Spine2": 1}, chest)
        self.assertEqual({"LeftHand": 1}, glove)

    def test_each_part_follows_its_own_bone(self):
        weights = loosened()
        def most(name):
            return max((w, b) for b, w in weights[name].items() if b.startswith("Loose_"))[1]
        self.assertEqual("Loose_HairBack", most("ponytail tip"))
        self.assertEqual("Loose_HairTop", most("crown tip"))
        self.assertEqual("Loose_HairLeft", most("side tip"))
        self.assertEqual("Loose_HemBack", most("hem back"))
        self.assertEqual("Loose_HemLeft", most("hem left"))
        self.assertEqual("Loose_TrouserLeft", most("calf"))
        self.assertEqual("Loose_TrouserRight", most("right calf"))

    def test_bones_hang_where_the_cloth_is_held(self):
        bones = loose_parts.bones(JOINTS, HEM)
        self.assertEqual({"Loose_HairTop", "Loose_HairBack", "Loose_HairLeft", "Loose_HairRight", "Loose_HemBack",
                          "Loose_HemLeft", "Loose_HemRight", "Loose_TrouserLeft", "Loose_TrouserRight"}, set(bones))
        for name, (parent, head, tail) in bones.items():
            self.assertGreater(np.linalg.norm(tail - head), 0.08, name)
        for name in ("Loose_HemBack", "Loose_HemLeft", "Loose_TrouserLeft"):
            _, head, tail = bones[name]
            self.assertLess(tail[2], head[2], f"{name} hangs down")
        self.assertEqual("Head", bones["Loose_HairBack"][0])
        self.assertEqual("Spine2", bones["Loose_HemBack"][0])
        self.assertEqual("RightLeg", bones["Loose_TrouserRight"][0])

    def test_materials_are_told_apart_by_colour(self):
        palette = {"skin": ["#FFD9C4"], "hair": ["#0A0A0A"], "jacket": ["#FF6A00", "#141414"]}
        colours = np.array([[1, 0.84, 0.76], [0.05, 0.04, 0.04], [0.95, 0.45, 0.05]])
        self.assertEqual(["skin", "hair", "jacket"],
                         [n for n in loose_parts.materials(colours, [{"Head": 1}, {"Head": 1}, {"Spine": 1}], palette)])

    def test_black_on_the_body_is_not_hair(self):
        palette = {"skin": ["#FFD9C4"], "hair": ["#0A0A0A"], "shirt": ["#0A0A0A"]}
        self.assertEqual(["shirt", "hair"], loose_parts.materials(
            np.zeros((2, 3)), [{"Spine": 1}, {"Head": 0.7, "Neck": 0.3}], palette))


if __name__ == "__main__":
    unittest.main()
