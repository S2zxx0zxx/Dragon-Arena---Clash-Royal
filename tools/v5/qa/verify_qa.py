"""V5-32 private QA evidence integrity, not a release certification."""
import argparse
import hashlib
import json
import re
import tempfile
import unittest
from pathlib import Path

CASES = {
    "BASELINE": "Own snake/branding, source rights/GUIDs, four scenes",
    "SPLASH": "Cold launch, skip, mute, offline",
    "LOADING": "Actual readiness, retry and transition",
    "HOME": "All routes, real counters, safe area",
    "PROFILE": "Rename, XP, best score, restart",
    "SETTINGS": "6 themes/67 graphics, 8 pits, audio/privacy and persistence",
    "HELP": "Five modes, own diagrams",
    "MODE_SELECTOR": "Five cards, 0/0/500/800/1200 locks, drag versus tap",
    "HUD": "Pause, resume, controls, no split/drain",
    "QUICK_PLAY": "120s, 25 bots/600 food, settlement",
    "INFINITY": "Endless lifecycle",
    "ROYALE": "80 bots/500 food, distributed spawn",
    "BOSS_HUNT": "100 starting parts, no food, win/loss",
    "GHETTO": "300 nonreplenishing food",
    "AI": "P13 movement, collision and spawn preservation",
    "RESOURCES": "Licensed assets and durable selection",
    "SKINS": "13 own skins, states, no purchase on drag",
    "BOOSTERS": "Four counters, approved prices, atomic use",
    "WHEEL": "16 slots, 3600s, earned extra spin",
    "RESULT": "Real score/rank/XP, settlement exactly once",
    "MOTION": "Transitions, pause, cleanup",
    "AUDIO": "Licensed cues, mute, resume",
    "ECONOMY": "Atomic debit/grant, migration, interrupted save, retries",
    "ADS": "Test SDK, consent, no-fill, no mid-match ads",
    "REWARDED": "Earned once; cancellation/failure without earned grants nothing",
    "IAP": "Localized prices, pending, verified, restore/refund",
    "CLOUD": "PGS v2, offline, conflicts, isolation and deletion",
    "ANDROID": "New QA APK, install, launch, background, min26/target36",
    "VIS_HOME": "Actual capture and geometry/state review",
    "VIS_MODES": "Actual capture and geometry/state review",
    "VIS_SHOP": "Actual capture and geometry/state review",
    "VIS_BOOSTERS": "Actual capture and geometry/state review",
    "VIS_SKINS": "Actual capture and geometry/state review",
    "SCOPE": "No Fish/Agar/Mosquito cards, offers, tutorials or gameplay",
}
HISTORICAL = "a81a1544f97b59e75b25f455ee91a6eb875bb3fb5bd09aa52361c8f6964e257f"

def require(ok, msg):
    if not ok:
        raise ValueError(msg)

def sha(p):
    with p.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()

def evidence(root, item):
    name = item["path"]
    require(isinstance(name, str) and name and "\\" not in name, "bad path")
    rel = Path(name)
    require(not rel.is_absolute() and ".." not in rel.parts, "unsafe path")
    p = (root / rel).resolve(strict=True)
    require(p.is_relative_to(root) and p.is_file() and p.stat().st_size > 0, "invalid evidence file")
    require(sha(p) == item["sha256"], "evidence hash mismatch")
    return p, item["sha256"]

def verify(root, data, commit, source):
    root = root.resolve(strict=True)
    require(re.fullmatch(r"[0-9a-f]{40}", commit) and re.fullmatch(r"[0-9a-f]{64}", source), "invalid candidate identity")
    require(data["schema"] == 1 and data["kind"] == "NATIVE_QA", "wrong schema/kind")
    require(data["commit"] == commit and data["source_sha256"] == source, "wrong source/commit")
    apk, digest = evidence(root, data["qa_apk"])
    require(apk.suffix.lower() == ".apk" and digest != HISTORICAL, "not a new QA APK")
    seen, blocked = set(), []
    for row in data["cases"]:
        k = row["id"]
        require(k in CASES and k not in seen, "unknown or duplicate case")
        seen.add(k)
        require(row["apk_sha256"] == digest, "wrong case APK")
        status = row["status"]
        require(status in ("PASS", "FAIL", "BLOCKED"), "bad case status")
        if status != "PASS":
            require(isinstance(row["reason"], str) and row["reason"].strip(), "missing reason")
            blocked.append(k)
            continue
        require(isinstance(row["device"], str) and row["device"].strip(), "device missing")
        log, _ = evidence(root, row["interaction_log"])
        require(log != apk, "APK is not a log")
        if k.startswith("VIS_"):
            shot, _ = evidence(root, row["screenshot"])
            require(shot != log and shot.suffix.lower() in (".png", ".jpg", ".jpeg"), "missing visual capture")
    require(seen == set(CASES), "missing case")
    return {"status": "BLOCKED" if blocked else "EVIDENCE_INTEGRITY_PASS_REVIEW_REQUIRED",
            "release_gate": "BLOCKED", "cases": len(seen), "unpassed": sorted(blocked),
            "commit": commit, "qa_apk_sha256": digest}

class FixtureTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        def f(name):
            p = self.root / name
            p.write_text("synthetic fixture " + name)
            return {"path": name, "sha256": sha(p)}
        apk, log, shot = f("qa.apk"), f("interaction.txt"), f("capture.png")
        self.c, self.s = "a"*40, "b"*64
        self.data = {"schema": 1, "kind": "NATIVE_QA", "commit": self.c, "source_sha256": self.s, "qa_apk": apk,
                     "cases": [{"id": k, "status": "PASS", "device": "synthetic", "apk_sha256": apk["sha256"],
                                "interaction_log": log, "screenshot": shot} for k in CASES]}
    def gate(self):
        return verify(self.root, self.data, self.c, self.s)
    def test_complete_review_only(self):
        self.assertEqual(self.gate()["release_gate"], "BLOCKED")
    def test_missing(self):
        self.data["cases"].pop()
        with self.assertRaises(ValueError): self.gate()
    def test_duplicate(self):
        self.data["cases"].append(self.data["cases"][0])
        with self.assertRaises(ValueError): self.gate()
    def test_tamper(self):
        (self.root / "interaction.txt").write_text("tampered")
        with self.assertRaises(ValueError): self.gate()
    def test_wrong_commit(self):
        self.data["commit"] = "c"*40
        with self.assertRaises(ValueError): self.gate()
    def test_unsafe_path(self):
        self.data["qa_apk"]["path"] = "../qa.apk"
        with self.assertRaises(ValueError): self.gate()
    def test_blocked(self):
        self.data["cases"][0].update(status="BLOCKED", reason="native evidence unavailable")
        self.assertEqual(self.gate()["unpassed"], ["BASELINE"])
    def test_wrong_apk(self):
        self.data["cases"][0]["apk_sha256"] = "c"*64
        with self.assertRaises(ValueError): self.gate()
    def test_missing_capture(self):
        next(r for r in self.data["cases"] if r["id"].startswith("VIS_")).pop("screenshot")
        with self.assertRaises(KeyError): self.gate()

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--root", type=Path, required=True)
    p.add_argument("--report", type=Path, required=True)
    p.add_argument("--commit", required=True)
    p.add_argument("--source-sha256", required=True)
    a = p.parse_args()
    try:
        result = verify(a.root, json.loads(a.report.read_text()), a.commit, a.source_sha256)
    except (ValueError, TypeError, KeyError, AttributeError, OSError) as e:
        p.exit(2, f"BLOCKED: {e}\n")
    print(json.dumps(result, indent=2))
    return 1 if result["unpassed"] else 0

if __name__ == "__main__":
    raise SystemExit(main())
