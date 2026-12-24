"""The small pictures of clothes, heads and boards that parts.py cuts out."""
import json
import sys
import unittest

from PIL import Image

from test_clean import TOOLS

sys.path.insert(0, str(TOOLS))
import parts  # noqa: E402


class PartTests(unittest.TestCase):
    def test_cut_is_square_and_in_the_middle(self):
        drawn = Image.new("RGBA", (400, 400))
        drawn.paste((255, 0, 0, 255), (300, 100, 340, 300))
        made = parts.cut(drawn)
        self.assertEqual(made.size, (parts.SIZE, parts.SIZE))
        box = made.getchannel("A").point(lambda a: 255 if a > 128 else 0).getbbox()
        self.assertAlmostEqual(box[0] + box[2], parts.SIZE, delta=2)
        self.assertAlmostEqual(box[1] + box[3], parts.SIZE, delta=2)
        self.assertEqual(made.getpixel((parts.SIZE // 2, parts.SIZE // 2)), (255, 0, 0, 255))

    def test_nothing_drawn_is_refused(self):
        with self.assertRaises(ValueError):
            parts.cut(Image.new("RGBA", (40, 40)))

    def test_same_only_if_nobody_sees_a_difference(self):
        first = Image.new("RGBA", (100, 100), (200, 200, 200, 255))
        dot, strap = first.copy(), first.copy()
        dot.paste((0, 0, 255, 255), (0, 0, 10, 10))
        strap.paste((0, 0, 255, 255), (0, 0, 100, 8))
        self.assertTrue(parts.same(first, dot))
        self.assertFalse(parts.same(first, strap))

    def test_every_picture_is_recorded_and_every_second_colour_differs(self):
        files = {path.stem for path in parts.FOLDER.glob("part-*.png")}
        recorded = {asset["id"] for asset in json.loads(parts.MANIFEST.read_text())["assets"] if asset["id"].startswith("part-")}
        self.assertEqual(files, recorded)
        for name in files:
            if name.endswith("-1"):
                first, second = (Image.open(parts.FOLDER / f"{name[:-1]}{i}.png").convert("RGBA") for i in "01")
                self.assertFalse(parts.same(first, second), name)


if __name__ == "__main__":
    unittest.main()
