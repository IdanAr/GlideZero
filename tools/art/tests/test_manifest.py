import copy
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import manifest  # noqa: E402

GOOD = {
    "id": "snack-stall", "kind": "prop", "size": "medium", "tool": "Meshy", "model": "meshy-7",
    "prompt": "a striped snack stall", "taskId": "abc", "date": "2026-12-23", "credits": 30,
    "licence": "Meshy paid plan", "heightMetres": 3.0, "triangles": 6000, "texturePixels": 1024,
    "files": ["art/source/snack-stall/raw.glb"],
}


class ManifestTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        raw = self.root / GOOD["files"][0]
        raw.parent.mkdir(parents=True)
        raw.write_bytes(b"x")

    def problems(self, *entries):
        return manifest.problems({"assets": list(entries)}, self.root)

    def changed(self, **values):
        entry = copy.deepcopy(GOOD)
        for key, value in values.items():
            if value is None:
                del entry[key]
            else:
                entry[key] = value
        return entry

    def assert_rejected(self, about, *entries):
        found = self.problems(*entries)
        self.assertTrue(any("snack-stall" in p and about in p for p in found), found)

    def test_check_accepts_a_good_entry(self):
        self.assertEqual([], self.problems(GOOD))

    def test_check_rejects_missing_licence(self):
        self.assert_rejected("licence", self.changed(licence=None))

    def test_check_rejects_duplicate_id(self):
        self.assert_rejected("twice", GOOD, GOOD)

    def test_check_rejects_missing_file(self):
        self.assert_rejected("nowhere.glb", self.changed(files=["art/nowhere.glb"]))

    def test_check_rejects_free_plan_licence(self):
        for licence in ("Meshy free plan", "CC BY 4.0"):
            self.assert_rejected("licence", self.changed(licence=licence))

    def test_check_rejects_a_budget_over_the_limit(self):
        self.assert_rejected("triangles", self.changed(triangles=6001))
        self.assert_rejected("texturePixels", self.changed(texturePixels=2048))

    def test_check_rejects_a_prop_without_a_size(self):
        self.assert_rejected("size", self.changed(size=None))

    def test_check_rejects_a_bad_id(self):
        self.assertTrue(any("Snack Stall" in p for p in self.problems(self.changed(id="Snack Stall"))))

    def test_a_board_is_measured_by_length(self):
        board = self.changed(kind="board", size=None, heightMetres=None, lengthMetres=1.8, triangles=3000)
        self.assertEqual([], self.problems(board))
        self.assert_rejected("lengthMetres", self.changed(kind="board", size=None, triangles=3000))

    def test_a_street_rider_may_be_finer_than_the_old_ones(self):
        rider = self.changed(kind="outfit", size=None, heightMetres=1.8, triangles=30000, texturePixels=2048,
                             displayName="Kei", mainColor="#FF7A1A")
        self.assertTrue(any("triangles" in p for p in self.problems(rider)))
        self.assertEqual([], self.problems({**rider, "rig": "street_rig"}))

    def test_check_rejects_an_unknown_rig(self):
        self.assert_rejected("rig", self.changed(kind="outfit", size=None, triangles=9000, displayName="Kei",
                                                 mainColor="#FF7A1A", rig="other_rig"))

    def street_rider(self, **colourway):
        way = {"displayName": "Red", "mainColor": "#E0263C", "changes": {"jacket": {"#F06A10": "#E0263C"}}}
        way.update(colourway)
        return self.changed(kind="outfit", size=None, rig="street_rig", heightMetres=1.8, displayName="Kei",
                            mainColor="#FF7A1A", colourName="Orange", colours={"jacket": ["#F06A10"]},
                            colourways=[{key: value for key, value in way.items() if value is not None}])

    def test_manifest_accepts_a_colourway(self):
        self.assertEqual([], self.problems(self.street_rider()))

    def test_manifest_rejects_a_colourway_without_a_colour(self):
        self.assert_rejected("mainColor", self.street_rider(mainColor=None))
        self.assert_rejected("mainColor", self.street_rider(mainColor="red"))

    def test_manifest_rejects_a_colourway_without_a_name_or_a_change(self):
        self.assert_rejected("displayName", self.street_rider(displayName=None))
        self.assert_rejected("changes", self.street_rider(changes=None))

    def test_manifest_rejects_a_colourway_of_a_material_the_outfit_has_not(self):
        self.assert_rejected("cape", self.street_rider(changes={"cape": {"#F06A10": "#E0263C"}}))

    def test_manifest_rejects_colourways_without_a_name_for_the_first_colours(self):
        rider = self.street_rider()
        del rider["colourName"]
        self.assert_rejected("colourName", rider)


if __name__ == "__main__":
    unittest.main()
