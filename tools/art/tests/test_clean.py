import json
import os
import struct
import subprocess
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

TOOLS = Path(__file__).resolve().parents[1]
PROBE = Path(__file__).with_name("blender_probe.py")
PROPS = "game/Assets/GlideZero/Art/Props"
ENTRY = {
    "id": "test-ball", "kind": "prop", "size": "small", "tool": "script", "model": "", "prompt": "",
    "taskId": "", "date": "2026-12-23", "credits": 0, "licence": "Made for this project",
    "heightMetres": 1.5, "triangles": 2000, "texturePixels": 512,
    "files": ["art/source/test-ball/raw.glb"],
}


def start(*command, root=None):
    environment = dict(os.environ, **({"ART_ROOT": str(root)} if root else {}))
    return subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, env=environment)


def finish(process):
    output = process.communicate(timeout=300)[0]
    if process.returncode != 0:
        raise AssertionError(output)
    return output


def probe(*arguments):
    return start(TOOLS / "blender.sh", "-P", PROBE, "--", *map(str, arguments))


class CleanTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        base = Path(folder.name)
        finish(probe("make", base / "raw.glb"))

        # The same model cleaned twice, at the same time.
        cls.roots = [base / "one", base / "two"]
        for root in cls.roots:
            raw = root / ENTRY["files"][0]
            raw.parent.mkdir(parents=True)
            raw.write_bytes((base / "raw.glb").read_bytes())
            (root / "art/manifest.json").write_text(json.dumps({"assets": [ENTRY]}))
        cls.outputs = [finish(p) for p in [start(TOOLS / "run.sh", "clean", "test-ball", root=r) for r in cls.roots]]

        measured = [root / "measured.json" for root in cls.roots]
        for process in [probe("measure", r / PROPS / "test-ball.fbx", m) for r, m in zip(cls.roots, measured)]:
            finish(process)
        cls.models = [json.loads(m.read_text()) for m in measured]

    def test_clean_meets_budget(self):
        model = self.models[0]
        low, high = model["low"], model["high"]
        self.assertLessEqual(model["triangles"], 2000)
        self.assertGreater(model["triangles"], 1000, "far under budget: too much was thrown away")
        self.assertAlmostEqual(1.5, high[2] - low[2], delta=0.015)
        self.assertAlmostEqual(0, low[2], places=3)
        self.assertAlmostEqual(0, low[0] + high[0], places=3)
        self.assertAlmostEqual(0, low[1] + high[1], places=3)
        self.assertEqual(1, model["objects"])
        self.assertEqual(1, model["materials"])
        self.assertEqual(0, model["loose"])

    def test_clean_shrinks_the_texture(self):
        png = (self.roots[0] / PROPS / "test-ball.png").read_bytes()
        self.assertEqual((512, 512), struct.unpack(">II", png[16:24]))

    def test_clean_is_repeatable(self):
        one, two = self.models
        self.assertEqual(one["triangles"], two["triangles"])
        for a, b in zip(one["low"] + one["high"], two["low"] + two["high"]):
            self.assertAlmostEqual(a, b, places=4)

    def test_clean_prints_before_and_after(self):
        self.assertRegex(self.outputs[0], r"test-ball: 40012 -> \d+ triangles")


class LiftTests(unittest.TestCase):
    def test_a_dark_picture_can_be_lifted(self):
        with tempfile.TemporaryDirectory() as folder:
            base = Path(folder)
            finish(probe("make", base / "raw.glb"))
            pictures = []
            for name, entry in (("plain", ENTRY), ("lifted", dict(ENTRY, lift=0.5))):
                root = base / name
                raw = root / ENTRY["files"][0]
                raw.parent.mkdir(parents=True)
                raw.write_bytes((base / "raw.glb").read_bytes())
                (root / "art/manifest.json").write_text(json.dumps({"assets": [entry]}))
            for process in [start(TOOLS / "run.sh", "clean", "test-ball", root=base / n) for n in ("plain", "lifted")]:
                finish(process)
            for name in ("plain", "lifted"):
                picture = Image.open(base / name / PROPS / "test-ball.png").convert("RGB")
                pictures.append(np.asarray(picture).astype(float) / 255)
        np.testing.assert_allclose(pictures[0] ** 0.5, pictures[1], atol=0.02)


class CleanBoardTests(unittest.TestCase):
    def test_a_board_points_forward_with_its_pivot_on_the_deck(self):
        entry = dict(ENTRY, id="test-board", kind="board", lengthMetres=1.8, triangles=3000,
                     files=["art/source/test-board/raw.glb"])
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            raw = root / entry["files"][0]
            raw.parent.mkdir(parents=True)
            (root / "art/manifest.json").write_text(json.dumps({"assets": [entry]}))
            finish(probe("make_board", raw))
            finish(start(TOOLS / "run.sh", "clean", "test-board", root=root))
            finish(probe("measure", root / "game/Assets/GlideZero/Art/Boards/test-board.fbx", root / "out.json"))
            model = json.loads((root / "out.json").read_text())

        # 3 long becomes 1.8, so everything is 0.6 times its size.
        low, high = model["low"], model["high"]
        self.assertAlmostEqual(1.8, high[1] - low[1], places=3)
        self.assertAlmostEqual(0.6, high[0] - low[0], places=3)
        self.assertAlmostEqual(-0.12, low[2], places=3)
        self.assertAlmostEqual(0.30, high[2], places=3)

    def test_a_board_can_be_given_its_width_and_thickness(self):
        entry = dict(ENTRY, id="test-board", kind="board", lengthMetres=1.8, widthMetres=0.7, thicknessMetres=0.26,
                     triangles=3000, files=["art/source/test-board/raw.glb"])
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            raw = root / entry["files"][0]
            raw.parent.mkdir(parents=True)
            (root / "art/manifest.json").write_text(json.dumps({"assets": [entry]}))
            finish(probe("make_board", raw))
            finish(start(TOOLS / "run.sh", "clean", "test-board", root=root))
            finish(probe("measure", root / "game/Assets/GlideZero/Art/Boards/test-board.fbx", root / "out.json"))
            model = json.loads((root / "out.json").read_text())
        for expected, low, high in zip((0.7, 1.8, 0.26), model["low"], model["high"]):
            self.assertAlmostEqual(expected, high - low, places=3)


if __name__ == "__main__":
    unittest.main()
