"""V5 F02: structured native QA evidence, never release authorization.

Schema 2 supersedes schema 1 for final acceptance. No device or APK is
certified merely by this checker. Keep source, logs and captures private.
"""
import argparse
import datetime as dt
import json
import re
import struct
import zipfile
import zlib
from pathlib import Path

from verify_qa import CASES, HISTORICAL, require, sha

HEX = re.compile(r"[0-9a-f]{64}")
SHA = re.compile(r"[0-9a-f]{40}")
ID = re.compile(r"[A-Za-z0-9_.-]{1,80}")
VISUAL = {k for k in CASES if k.startswith("VIS_")}
SECONDARY = VISUAL | {"ANDROID", "HUD", "QUICK_PLAY", "INFINITY",
                      "ROYALE", "BOSS_HUNT", "GHETTO"}
MAX_PNG = 64 * 1024 * 1024
MAX_JSON = 16 * 1024 * 1024

def unique_object(pairs):
    result = {}
    for k, v in pairs:
        require(k not in result, "duplicate JSON key")
        result[k] = v
    return result

def read_json(path):
    require(path.stat().st_size <= MAX_JSON, "JSON evidence exceeds limit")
    return json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique_object)

def nonblank(value):
    return isinstance(value, str) and bool(value.strip())

def int_range(value, low, high):
    return type(value) is int and low <= value <= high

def utc_time(value):
    require(isinstance(value, str) and re.fullmatch(
        r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,6})?Z", value), "UTC timestamp required")
    return dt.datetime.fromisoformat(value.replace("Z", "+00:00"))

def evidence(root, item):
    require(isinstance(item, dict) and set(item) == {"path", "sha256"}, "invalid evidence record")
    name, digest = item["path"], item["sha256"]
    require(nonblank(name) and "\\" not in name and ":" not in name, "unsafe path")
    require(isinstance(digest, str) and HEX.fullmatch(digest), "invalid SHA-256")
    parts = name.split("/")
    require(all(x not in ("", ".", "..") for x in parts), "unsafe path")
    path = root
    for part in parts:
        path = path / part
        require(not path.is_symlink() and not getattr(path, "is_junction", lambda: False)(), "linked evidence")
    path = path.resolve(strict=True)
    require(path.is_relative_to(root) and path.is_file() and path.stat().st_size > 0, "invalid evidence file")
    require(sha(path) == digest, "evidence hash mismatch")
    return path, digest

def check_apk(path, abi):
    # Structural Unity candidate check only; existing Android verifier and
    # actual installation/signature/manifest review remain mandatory.
    require(path.suffix.lower() == ".apk", "candidate must be APK")
    with zipfile.ZipFile(path) as z:
        members = z.namelist()
        names = set(members)
        require(len(names) == len(members), "duplicate APK member")
        require({"AndroidManifest.xml", "classes.dex",
                 "lib/"+abi+"/libunity.so", "lib/"+abi+"/libil2cpp.so"} <= names,
                "missing expected Unity APK members")
        for name in names:
            require(not name.startswith("/") and "\\" not in name and ":" not in name
                    and ".." not in name.split("/"), "unsafe APK member")
        for name in ("AndroidManifest.xml", "classes.dex", "lib/"+abi+"/libunity.so",
                     "lib/"+abi+"/libil2cpp.so"):
            require(z.getinfo(name).file_size > 0, "empty APK member")

def png_size(path):
    """Validate a restricted, fully decompressible adb-style PNG raster.

    Supports noninterlaced 8-bit RGB/RGBA PNG only; other encodings are
    explicitly rejected, never guessed. CRC, ordering, zlib stream length
    and scanline filter bytes are checked. Does not interpret UI content.
    """
    require(path.suffix.lower() == ".png" and path.stat().st_size <= MAX_PNG, "bounded PNG required")
    raw = path.read_bytes()
    require(raw.startswith(b"\x89PNG\r\n\x1a\n"), "invalid PNG signature")
    pos = 8
    dims = None
    compressed = []
    ended = False
    idat_closed = False
    while pos < len(raw):
        require(pos + 12 <= len(raw), "truncated PNG chunk")
        size = struct.unpack_from(">I", raw, pos)[0]
        kind = raw[pos+4:pos+8]
        require(re.fullmatch(rb"[A-Za-z]{4}", kind) and 65 <= kind[2] <= 90, "invalid PNG chunk type")
        end = pos + 12 + size
        require(end <= len(raw), "truncated PNG payload")
        payload = raw[pos+8:pos+8+size]
        crc = struct.unpack_from(">I", raw, pos+8+size)[0]
        require(zlib.crc32(kind+payload) & 0xffffffff == crc, "PNG CRC mismatch")
        if dims is None:
            require(kind == b"IHDR" and size == 13, "PNG IHDR required")
            w, h, depth, color, compression, filtering, interlace = struct.unpack(">IIBBBBB", payload)
            require(1 <= w <= 4096 and 1 <= h <= 4096 and depth == 8 and color in (2, 6)
                    and (compression, filtering, interlace) == (0, 0, 0), "unsupported PNG format")
            dims = (w, h, 3 if color == 2 else 4)
        elif kind == b"IDAT":
            require(not idat_closed, "nonconsecutive PNG IDAT")
            compressed.append(payload)
        elif kind == b"IEND":
            require(size == 0 and compressed and end == len(raw), "invalid PNG end")
            ended = True
            break
        else:
            require(kind != b"IHDR" and kind[0] & 32 and kind not in (b"acTL", b"fcTL", b"fdAT"),
                    "unsupported critical or animated PNG chunk")
            if compressed:
                idat_closed = True
        pos = end
    require(ended and dims is not None, "missing PNG end")
    w, h, channels = dims
    stride = 1 + w * channels
    expected = stride * h
    require(expected <= MAX_PNG, "PNG raster exceeds limit")
    stream = zlib.decompressobj()
    pixels = stream.decompress(b"".join(compressed), expected+1)
    require(stream.eof and not stream.unconsumed_tail and not stream.unused_data
            and len(pixels) == expected, "invalid PNG raster length/stream")
    require(all(pixels[i] <= 4 for i in range(0, expected, stride)), "invalid PNG scanline filter")
    return w, h

def device_profile(d):
    require(isinstance(d, dict) and isinstance(d.get("id"), str) and ID.fullmatch(d["id"]), "invalid device ID")
    require(nonblank(d.get("model")) and nonblank(d.get("os")), "device model/OS required")
    require(int_range(d.get("api"), 26, 100) and d.get("abi") in ("arm64-v8a", "armeabi-v7a"), "unsupported device API/ABI")
    require(d.get("kind") in ("physical", "emulator"), "device kind required")
    w, h = d.get("width"), d.get("height")
    require(int_range(w, 1, 4096) and int_range(h, 1, 4096) and w > h, "landscape dimensions required")
    ratio = w/h
    if abs(ratio - 16/9) <= 0.06:
        return "16:9"
    if abs(ratio - 20/9) <= 0.06:
        return "20:9"
    raise ValueError("device aspect outside required 16:9/20:9 profiles")

def verify(root, data, commit, source):
    root = root.resolve(strict=True)
    require(isinstance(commit, str) and SHA.fullmatch(commit) and isinstance(source, str)
            and HEX.fullmatch(source), "invalid expected candidate identity")
    require(type(data.get("schema")) is int and data["schema"] == 2 and data.get("kind") == "NATIVE_QA",
            "schema 2 native QA required")
    require(data.get("commit") == commit and data.get("source_sha256") == source, "candidate source mismatch")
    require(data.get("variant") == "UNITY_NATIVE_QA", "native QA variant required")
    require(nonblank(data.get("package")) and nonblank(data.get("version"))
            and int_range(data.get("version_code"), 1, 2100000000), "candidate package/version required")
    created = utc_time(data.get("recorded_at"))
    manifest, manifest_sha = evidence(root, data["source_manifest"])
    require(manifest_sha == source, "source manifest identity mismatch")
    apk, digest = evidence(root, data["qa_apk"])
    require(apk != manifest and digest != HISTORICAL and data.get("qa_apk_sha256") == digest, "invalid candidate APK identity")

    devices = {}
    aspects = {}
    require(isinstance(data.get("devices"), list) and len(data["devices"]) == 2, "two device profiles required")
    for d in data["devices"]:
        aspect = device_profile(d)
        require(d["id"] not in devices and aspect not in aspects, "duplicate device/aspect")
        devices[d["id"]] = d
        aspects[aspect] = d["id"]
        check_apk(apk, d["abi"])
    require(set(aspects) == {"16:9", "20:9"}, "both landscape profiles required")
    primary = data.get("primary_device")
    require(primary in devices and devices[primary]["abi"] == "arm64-v8a", "ARM64 primary required")
    secondary = next(k for k in devices if k != primary)
    required = {(k, primary) for k in CASES} | {(k, secondary) for k in SECONDARY}
    seen = set()
    used_paths = {apk, manifest}
    used_logs = set()
    unpassed = []
    for row in data["cases"]:
        key = (row["id"], row["device_id"])
        require(key in required and key not in seen, "unexpected or duplicate case/device")
        seen.add(key)
        require(row.get("contract") == CASES[key[0]], "case contract mismatch")
        require(row.get("apk_sha256") == digest and row.get("commit") == commit
                and row.get("source_sha256") == source and row.get("variant") == data["variant"],
                "case identity mismatch")
        status = row.get("status")
        require(status in ("PASS", "FAIL", "BLOCKED"), "invalid case status")
        recorded = utc_time(row.get("recorded_at"))
        require(recorded <= created, "case recorded after manifest")
        require(nonblank(row.get("expected")) and nonblank(row.get("observed")), "expected/observed required")
        if status != "PASS":
            require(nonblank(row.get("reason")), "failure/blocker reason required")
            unpassed.append({"case": key[0], "device": key[1], "status": status})
        if status == "BLOCKED":
            continue
        started = utc_time(row.get("started_at"))
        require(started <= recorded, "invalid execution time order")
        log, log_sha = evidence(root, row["interaction_log"])
        require(log not in used_paths and log_sha not in used_logs and log.suffix.lower() == ".json",
                "case-specific JSON log required")
        used_paths.add(log)
        used_logs.add(log_sha)
        log_data = read_json(log)
        identity = {"case_id":key[0], "device_id":key[1], "apk_sha256":digest, "commit":commit,
                    "source_sha256":source, "variant":data["variant"], "started_at":row["started_at"],
                    "recorded_at":row["recorded_at"], "status":status, "expected":row["expected"],
                    "observed":row["observed"]}
        require(all(log_data.get(k) == v for k,v in identity.items()), "interaction log identity/result mismatch")
        require(nonblank(log_data.get("observations")), "interaction observations required")
        checks = log_data.get("checks")
        require(isinstance(checks, list) and len(checks) > 0, "structured checks required")
        check_ids = set()
        for check in checks:
            k = check.get("id")
            require(isinstance(k, str) and ID.fullmatch(k) and k not in check_ids
                    and nonblank(check.get("expected")) and nonblank(check.get("observed"))
                    and check.get("status") in ("PASS", "FAIL"), "invalid structured check")
            check_ids.add(k)
        require((status == "PASS") == all(c["status"] == "PASS" for c in checks), "contradictory case result")
        if key[0] in VISUAL:
            shot, _ = evidence(root, row["screenshot"])
            require(shot not in used_paths, "reused screenshot path")
            used_paths.add(shot)
            d = devices[key[1]]
            require(png_size(shot) == (d["width"], d["height"]), "capture/device dimensions mismatch")
    require(seen == required, "missing required case/device coverage")
    return {"schema":2, "status":"BLOCKED" if unpassed else "EVIDENCE_INTEGRITY_PASS_REVIEW_REQUIRED",
            "release_gate":"BLOCKED", "cases":len(seen), "unpassed":unpassed,
            "primary_device":primary, "aspect_profiles":aspects, "commit":commit,
            "source_sha256":source, "qa_apk_sha256":digest}

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--root", type=Path, required=True)
    p.add_argument("--report", type=Path, required=True)
    p.add_argument("--commit", required=True)
    p.add_argument("--source-sha256", required=True)
    a = p.parse_args()
    try:
        result = verify(a.root, read_json(a.report), a.commit, a.source_sha256)
    except (ValueError, TypeError, KeyError, AttributeError, OSError, OverflowError,
            zipfile.BadZipFile, zlib.error, struct.error) as e:
        p.exit(2, f"BLOCKED: {e}\n")
    print(json.dumps(result, indent=2))
    return 1 if result["unpassed"] else 0

if __name__ == "__main__":
    raise SystemExit(main())
