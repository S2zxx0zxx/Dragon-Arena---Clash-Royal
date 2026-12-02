"""Synthetic tests; never require or copy private Unity files."""
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import verify_ai_movement_preservation as gate


class PreservationTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.baseline = Path(self.temp.name) / "r4"
        self.candidate = Path(self.temp.name) / "v5"
        for root in (self.baseline, self.candidate):
            for i, rel in enumerate(gate.PROTECTED, 1):
                path = root / rel
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text("synthetic script " + str(i), encoding="utf-8")
                Path(str(path) + ".meta").write_text(
                    "fileFormatVersion: 2\nguid: " + format(i, "032x") + "\n",
                    encoding="utf-8")
            version = root / gate.VERSION_PATH
            version.parent.mkdir(parents=True)
            version.write_text("m_EditorVersion: " + gate.UNITY_VERSION + "\n", encoding="utf-8")
        # Synthetic fixture anchors, never a CLI bypass.
        anchors = {p: gate.fingerprint(self.baseline / p)["sha256"]
                   for p in gate.PROTECTED[:3]}
        self.mock = patch.object(gate, "AI_ANCHORS", anchors)
        self.mock.start()
        self.addCleanup(self.mock.stop)

    def verify(self):
        return gate.verify(self.baseline, self.candidate)

    def test_exact_pairs(self):
        report = self.verify()
        self.assertEqual(report["status"], "PROTECTED_FILES_UNCHANGED")
        self.assertEqual(report["protected_scripts"], 8)
        self.assertEqual(sum(r["historical_r4_anchor_match"] is True for r in report["records"]), 3)
        self.assertEqual(sum(r["historical_r4_anchor_match"] is None for r in report["records"]), 5)

    def test_candidate_ai_change(self):
        (self.candidate / gate.PROTECTED[0]).write_text("changed", encoding="utf-8")
        report = self.verify()
        self.assertEqual(report["status"], "REVIEW_REQUIRED")
        self.assertFalse(report["records"][0]["source_unchanged"])
        self.assertTrue(report["historical_anchors_ok"])

    def test_other_movement_change(self):
        (self.candidate / gate.PROTECTED[3]).write_text("changed", encoding="utf-8")
        self.assertEqual(self.verify()["status"], "REVIEW_REQUIRED")

    def test_matched_but_wrong_r4_anchor(self):
        for root in (self.baseline, self.candidate):
            (root / gate.PROTECTED[1]).write_text("wrong", encoding="utf-8")
        report = self.verify()
        self.assertEqual(report["status"], "BLOCKED_BASELINE_MISMATCH")
        self.assertFalse(report["historical_anchors_ok"])

    def test_meta_change_same_guid(self):
        path = self.candidate / (gate.PROTECTED[0] + ".meta")
        path.write_text(path.read_text() + "extra: 1\n", encoding="utf-8")
        report = self.verify()
        self.assertEqual(report["status"], "REVIEW_REQUIRED")
        self.assertTrue(report["records"][0]["guid_unchanged"])

    def test_guid_change(self):
        path = self.candidate / (gate.PROTECTED[0] + ".meta")
        path.write_text("guid: " + "f" * 32 + "\n", encoding="utf-8")
        report = self.verify()
        self.assertEqual(report["status"], "REVIEW_REQUIRED")
        self.assertFalse(report["records"][0]["guid_unchanged"])

    def test_duplicate_guid(self):
        path = self.candidate / (gate.PROTECTED[1] + ".meta")
        path.write_text("guid: " + format(1, "032x") + "\n", encoding="utf-8")
        with self.assertRaises(ValueError):
            self.verify()

    def test_malformed_meta(self):
        path = self.candidate / (gate.PROTECTED[0] + ".meta")
        path.write_text("guid: invalid\n", encoding="utf-8")
        with self.assertRaises(ValueError):
            self.verify()

    def test_missing_script(self):
        (self.candidate / gate.PROTECTED[0]).unlink()
        with self.assertRaises((OSError, ValueError)):
            self.verify()

    def test_missing_meta(self):
        (self.candidate / (gate.PROTECTED[0] + ".meta")).unlink()
        with self.assertRaises((OSError, ValueError)):
            self.verify()

    def test_version_mismatch(self):
        (self.candidate / gate.VERSION_PATH).write_text("m_EditorVersion: wrong\n", encoding="utf-8")
        self.assertEqual(self.verify()["status"], "BLOCKED_BASELINE_MISMATCH")

    def test_same_root_rejected(self):
        with self.assertRaises(ValueError):
            gate.verify(self.baseline, self.baseline)

    def test_linked_script(self):
        path = self.candidate / gate.PROTECTED[0]
        path.unlink()
        path.symlink_to(self.baseline / gate.PROTECTED[0])
        with self.assertRaises(ValueError):
            self.verify()

    def test_linked_class_directory(self):
        import shutil
        path = (self.candidate / gate.PROTECTED[0]).parent
        shutil.rmtree(path)
        path.symlink_to((self.baseline / gate.PROTECTED[0]).parent, target_is_directory=True)
        with self.assertRaises(ValueError):
            self.verify()


if __name__ == "__main__":
    unittest.main()
