"""V5-01 reference layout contract and read-only Unity source inventory.

Run only against the recovered private project. Never writes to Unity Assets.
No automatic name matching or ownership claims: exact bindings need review.
"""
import argparse
import collections
import hashlib
import json
from pathlib import Path
import re
import sys

CONTRACT = Path(__file__).resolve().parents[2] / "unity-integration/v5/REFERENCE_LAYOUT_R2.json"
COUNTS = {"HOME": 17, "MODES": 9, "SHOP": 10, "BOOSTERS": 10, "SKINS": 9}
GUID = re.compile(r"(?m)^guid:\s*([a-f0-9]{32})\s*$")
DOC = re.compile(r"(?m)^--- !u!(\d+) &(-?\d+)(?: stripped)?\s*$")
EPS = 1e-9


def validate_layout(data):
    if data.get("schema") != 1 or data.get("contentSize") != [1536, 597]:
        raise ValueError("Unexpected reference layout contract")
    rows = data["anchors"]
    if len(rows) != 55 or sorted(r["id"] for r in rows) != list(range(55)):
        raise ValueError("Missing or duplicate region IDs")
    if dict(collections.Counter(r["screen"] for r in rows)) != COUNTS:
        raise ValueError("Unexpected screen inventory")
    for row in rows:
        x0, y0, x1, y1 = row["referencePixels"]
        if not (0 <= x0 < x1 <= 1536 and 0 <= y0 < y1 <= 597):
            raise ValueError("Out-of-content region: " + row["element"])
        expected = [x0 / 1536, 1-y1/597, x1/1536, 1-y0/597]
        actual = row["anchorMin"] + row["anchorMax"]
        if len(actual) != 4 or any(abs(a-b) > EPS for a,b in zip(actual,expected)):
            raise ValueError("Incorrect normalized anchor: " + row["element"])
        if row["bindingStatus"] != "UNBOUND_PRIVATE_SOURCE":
            raise ValueError("Unexpected claimed scene binding")
    return rows


def inventory(project):
    root = project / "Assets"
    if not root.is_dir() or root.is_symlink():
        raise ValueError("Missing or linked Assets")
    assets = []
    missing_meta = []
    by_guid = collections.defaultdict(list)
    for path in sorted(root.rglob("*")):
        if path.is_symlink() or getattr(path, "is_junction", lambda: False)():
            raise ValueError("Linked entry is not allowed")
        if not path.is_file() or path.suffix == ".meta":
            continue
        rel = path.relative_to(project).as_posix()
        meta = path.with_name(path.name + ".meta")
        guid = None
        if meta.is_file():
            matches = GUID.findall(meta.read_text(encoding="utf-8-sig"))
            if len(matches) == 1:
                guid = matches[0]
        if guid:
            by_guid[guid].append(rel)
        else:
            missing_meta.append(rel)
        with path.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        row = {"path": rel, "guid": guid, "sha256": digest,
               "provenance": "OWNER_REVIEW_REQUIRED"}
        if path.suffix.lower() in (".unity", ".prefab"):
            raw = path.read_bytes()
            if raw.startswith(b"%YAML"):
                s = raw.decode("utf-8", errors="strict")
                row["serialized_objects"] = [
                    {"class_id": int(m[1]), "file_id": m[2]} for m in DOC.finditer(s)
                ]
                row["serialization"] = "TEXT"
            else:
                row["serialization"] = "BINARY_OR_UNKNOWN"
        assets.append(row)
    return {"asset_files": len(assets), "assets": assets,
            "missing_or_invalid_meta": missing_meta,
            "duplicate_guids": {k:v for k,v in by_guid.items() if len(v)>1}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, help="Private Unity project (optional for reference-only validation)")
    args = parser.parse_args()
    try:
        rows = validate_layout(json.loads(CONTRACT.read_text(encoding="utf-8")))
        report = {"status": "REFERENCE_CONTRACT_PASS_PRIVATE_BINDINGS_PENDING",
                  "reference_region_count": len(rows), "screen_counts": COUNTS,
                  "private_bindings": "NOT_VERIFIED"}
        if args.project:
            report["private_inventory"] = inventory(args.project)
        print(json.dumps(report, indent=2))
        return 0
    except (OSError, ValueError, KeyError, TypeError) as exc:
        print(json.dumps({"status": "BLOCKED", "error": str(exc)}))
        return 1


if __name__ == "__main__":
    sys.exit(main())
