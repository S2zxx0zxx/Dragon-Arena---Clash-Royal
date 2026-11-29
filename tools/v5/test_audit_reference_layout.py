import copy
import json
from pathlib import Path
import tempfile
import unittest

import audit_reference_layout as a


class LayoutTests(unittest.TestCase):
    def setUp(self):
        self.data = json.loads(a.CONTRACT.read_text(encoding="utf-8"))

    def test_contract(self):
        self.assertEqual(len(a.validate_layout(self.data)), 55)

    def test_outside_content(self):
        self.data["anchors"][0]["referencePixels"][3] = 702
        with self.assertRaises(ValueError):
            a.validate_layout(self.data)

    def test_wrong_y_origin(self):
        self.data["anchors"][0]["anchorMin"][1] = 0
        with self.assertRaises(ValueError):
            a.validate_layout(self.data)

    def test_missing_region(self):
        self.data["anchors"].pop()
        with self.assertRaises(ValueError):
            a.validate_layout(self.data)

    def test_no_claimed_binding(self):
        self.data["anchors"][0]["bindingStatus"] = "PASS"
        with self.assertRaises(ValueError):
            a.validate_layout(self.data)

    def test_inventory_is_read_only(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            (root / "Assets").mkdir()
            p = root / "Assets/Test.unity"
            original = b"%YAML 1.1\n--- !u!1 &42\nGameObject:\n  m_Name: Test\n"
            p.write_bytes(original)
            p.with_suffix(".unity.meta").write_text("guid: " + "a"*32 + "\n")
            r = a.inventory(root)
            self.assertEqual(r["asset_files"], 1)
            self.assertEqual(r["assets"][0]["serialized_objects"], [{"class_id":1,"file_id":"42"}])
            self.assertEqual(p.read_bytes(), original)
            self.assertEqual(r["assets"][0]["provenance"], "OWNER_REVIEW_REQUIRED")

    def test_duplicate_guid_detected(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            (root / "Assets").mkdir()
            for name in ("One", "Two"):
                p = root / ("Assets/" + name + ".txt")
                p.write_text(name)
                p.with_suffix(".txt.meta").write_text("guid: " + "b"*32 + "\n")
            self.assertEqual(len(a.inventory(root)["duplicate_guids"]), 1)


if __name__ == "__main__":
    unittest.main()
