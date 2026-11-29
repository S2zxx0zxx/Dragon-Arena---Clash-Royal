"""V5-18 read-only AI/movement preservation gate.

Run against an authorized, recovered R4 baseline and a distinct V5 Unity
project. No source content is output, copied, patched or uploaded. An exact
match is evidence of preservation of these files only, not runtime behavior.
"""
import argparse
import hashlib
import json
import re
import stat
import sys
from pathlib import Path

from verify_r4_baseline import ANCHORS, UNITY_VERSION

CLASS_ROOT = "Assets/SnakeWarzIO/Classes/"
# Exact paths in the P03 manifest and P13 R4 execution record.
PROTECTED = tuple(CLASS_ROOT + name + ".cs" for name in (
    "BotController", "BotSensorController", "BotSpawner", "Snake",
    "BodypartController", "PlayerController", "GameController", "FoodController",
))
AI_ANCHORS = {p: ANCHORS[p] for p in PROTECTED[:3]}
VERSION_PATH = "ProjectSettings/ProjectVersion.txt"


def is_link(path):
    return path.is_symlink() or getattr(path, "is_junction", lambda: False)() or (
        bool(getattr(path.lstat(), "st_file_attributes", 0) &
             getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400))
    )


def file_at(root, relative):
    """Reject links/reparse points along the entire project-relative path."""
    path = root
    for part in Path(relative).parts:
        path = path / part
        if is_link(path):
            raise ValueError("Linked protected path: " + relative)
    if not path.is_file():
        raise ValueError("Missing regular protected file: " + relative)
    return path


def fingerprint(path):
    h = hashlib.sha256()
    size = 0
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
            size += len(block)
    return {"sha256": h.hexdigest(), "bytes": size}


def guid(path):
    matches = re.findall(r"(?m)^guid:[ \t]*([0-9a-fA-F]{32})[ \t]*\r?$",
                         path.read_text(encoding="utf-8-sig"))
    if len(matches) != 1:
        raise ValueError("Expected one valid GUID in protected .meta")
    return matches[0].lower()


def editor_version(root):
    values = re.findall(r"(?m)^m_EditorVersion:[ \t]*(\S+)",
                        file_at(root, VERSION_PATH).read_text(encoding="utf-8-sig"))
    return values[0] if len(values) == 1 else None


def verify(baseline, candidate):
    baseline, candidate = Path(baseline), Path(candidate)
    if not baseline.is_dir() or not candidate.is_dir() or is_link(baseline) or is_link(candidate):
        raise ValueError("Both roots must be real Unity project directories")
    b, c = baseline.resolve(), candidate.resolve()
    if b == c or b in c.parents or c in b.parents:
        raise ValueError("Use independent baseline and candidate project roots")
    versions = [editor_version(baseline), editor_version(candidate)]
    records = []
    old_guids, new_guids = set(), set()
    for rel in PROTECTED:
        old = fingerprint(file_at(baseline, rel))
        new = fingerprint(file_at(candidate, rel))
        old_meta = file_at(baseline, rel + ".meta")
        new_meta = file_at(candidate, rel + ".meta")
        old_guid, new_guid = guid(old_meta), guid(new_meta)
        if old_guid in old_guids or new_guid in new_guids:
            raise ValueError("Duplicate GUID among protected scripts")
        old_guids.add(old_guid)
        new_guids.add(new_guid)
        anchor = AI_ANCHORS.get(rel)
        records.append({
            "path": rel, "baseline": old, "candidate": new,
            "historical_r4_anchor_match": None if anchor is None else old["sha256"] == anchor,
            "source_unchanged": old == new,
            "meta_unchanged": fingerprint(old_meta) == fingerprint(new_meta),
            "guid_unchanged": old_guid == new_guid,
        })
    # Historical anchors authenticate only the three named AI scripts, not the
    # entire baseline. Any other differences need review, never auto approval.
    anchors_ok = all(r["historical_r4_anchor_match"] is not False for r in records)
    versions_ok = versions == [UNITY_VERSION, UNITY_VERSION]
    unchanged = all(r["source_unchanged"] and r["meta_unchanged"] and r["guid_unchanged"]
                    for r in records)
    status = ("BLOCKED_BASELINE_MISMATCH" if not anchors_ok or not versions_ok else
              "PROTECTED_FILES_UNCHANGED" if unchanged else "REVIEW_REQUIRED")
    return {
        "status": status, "editor_versions": versions, "historical_anchors_ok": anchors_ok,
        "protected_scripts": len(records), "records": records,
        "limitations": [
            "Requires authorized independently recovered R4 baseline; only three scripts have historical R4 SHA anchors.",
            "Eight script/meta pairs only; scene, prefabs, other dependencies and global GUID uniqueness require separate checks.",
            "Byte parity is not evidence of native compilation, AI behavior, performance, collision correctness or gameplay acceptance.",
            "Changes may be legitimate V5 regression repairs but require review and affected-path native evidence; no automatic exception."
        ],
    }


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--baseline", type=Path, required=True)
    p.add_argument("--candidate", type=Path, required=True)
    args = p.parse_args()
    try:
        report = verify(args.baseline, args.candidate)
    except (OSError, ValueError) as exc:
        print(json.dumps({"status": "BLOCKED_INPUT", "error": str(exc)}, indent=2))
        return 2
    print(json.dumps(report, indent=2, sort_keys=True))
    return 0 if report["status"] == "PROTECTED_FILES_UNCHANGED" else 1


if __name__ == "__main__":
    sys.exit(main())
