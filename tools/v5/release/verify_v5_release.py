"""Local read-only release evidence orchestrator. Never builds/uploads/approves."""
import argparse
import hashlib
import json
import re
import struct
import subprocess
import sys
import zipfile
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "unity-integration/android"))
sys.path.insert(0, str(ROOT / "tools/play_compliance"))
from verify_android_artifact import check_elf
from audit_release import inspect_bundle

QA_CERT = "d23d1c4ab4f4feae36a428b4c059ebe9a2ad48b1c03c3f19c8ff5b2bf5803902"
CONTROLS = tuple(f"DA-POL-{i:02}" for i in range(1, 41))
ABIS = {"arm64-v8a": (2, 183), "armeabi-v7a": (1, 40), "x86": (1, 3), "x86_64": (2, 62)}
FORBIDDEN = {"READ_EXTERNAL_STORAGE", "WRITE_EXTERNAL_STORAGE", "MANAGE_EXTERNAL_STORAGE", "REQUEST_INSTALL_PACKAGES"}

def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()

def require(ok, message):
    if not ok:
        raise ValueError(message)

def identity(package, code, version, cert, highest):
    require(bool(re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z][A-Za-z0-9_]*)+", package)), "Invalid package")
    require(not package.endswith((".unityqa", ".preview", ".debug", ".test")), "QA/debug package forbidden")
    require(type(code) is int and type(highest) is int and 16 < code <= 2100000000 and 0 <= highest < code, "Version code must exceed confirmed production history and R4")
    require(isinstance(version, str) and bool(version.strip()), "Version required")
    require(bool(re.fullmatch("[0-9a-f]{64}", cert)) and cert != QA_CERT, "Approved non-QA certificate required")

def scan_native(bundle):
    with zipfile.ZipFile(bundle) as z:
        names = z.namelist()
        require(len(names) == len(set(names)), "Duplicate ZIP member")
        for n in names:
            path = PurePosixPath(n)
            require(not path.is_absolute() and ".." not in path.parts and "\\" not in n and ":" not in n, "Unsafe ZIP member")
        require(z.testzip() is None, "Corrupt ZIP")
        modules = {n.split("/")[0] for n in names if re.fullmatch(r"[^/]+/manifest/AndroidManifest\.xml", n)}
        require("base" in modules, "Base manifest missing")
        libs = {}
        for n in names:
            if not n.endswith(".so"):
                continue
            match = re.fullmatch(r"([^/]+)/lib/([^/]+)/([^/]+\.so)", n)
            require(match is not None and match[1] in modules and match[2] in ABIS, "Unexpected native library path/ABI: " + n)
            data = z.read(n)
            cls, machine = ABIS[match[2]]
            require(len(data) >= (64 if cls == 2 else 52) and data[:4] == b"\x7fELF" and data[4] == cls and data[5] == 1 and struct.unpack_from("<H", data, 18)[0] == machine, "ELF ABI mismatch: " + n)
            segments = check_elf(data) if cls == 2 else None
            libs[n] = {"abi": match[2], "load_segments_16k": segments, "sha256": hashlib.sha256(data).hexdigest()}
        for abi in ("arm64-v8a", "armeabi-v7a"):
            for name in ("libunity.so", "libil2cpp.so"):
                require(f"base/lib/{abi}/{name}" in libs, "Missing Unity base library " + abi + "/" + name)
        return libs

def manifest_gate(report, package, code, version):
    require(not report.get("automatic_blockers"), "Existing compliance audit blockers")
    manifests = report["manifests"]
    base = manifests["base"]
    require(base["package"] == package and base["versionCode"] == str(code) and base["versionName"] == version, "Manifest identity mismatch")
    require(base["minSdk"] == "26" and base["targetSdk"] == "36", "Locked SDK identity mismatch")
    for name, m in manifests.items():
        require(m["package"] == package, "Module package mismatch")
        require(m["debuggable"] in (None, "false") and m["usesCleartextTraffic"] in (None, "false"), "Unsafe module manifest")
        require(not any(p.rsplit(".", 1)[-1] in FORBIDDEN for p in m["permissions"]), "Forbidden broad permission")
        for c in m["components"]:
            if c["intent_filters"]:
                require(c["exported"] in ("true", "false"), "Unresolved exported component: " + str(c["name"]))
    return True

def run(*args):
    # Never echo secret environment or unredacted subprocess errors.
    p = subprocess.run([str(x) for x in args], capture_output=True, text=True, timeout=1800)
    require(p.returncode == 0, "Verification subprocess failed: " + Path(str(args[0])).name)
    return p.stdout

def main():
    p = argparse.ArgumentParser(description=__doc__)
    for key in ("bundle", "bundletool", "gradle-report", "aapt", "apksigner", "zipalign", "output"):
        p.add_argument("--" + key, type=Path, required=True)
    p.add_argument("--package", required=True)
    p.add_argument("--version", required=True)
    p.add_argument("--code", type=int, required=True)
    p.add_argument("--highest-console-code", type=int, required=True, help="Owner-confirmed maximum previous Play versionCode, 0 only if none")
    p.add_argument("--upload-cert", required=True)
    a = p.parse_args()
    identity(a.package, a.code, a.version, a.upload_cert, a.highest_console_code)
    for path in (a.bundle, a.bundletool, a.gradle_report, a.aapt, a.apksigner, a.zipalign):
        require(path.is_file(), "Required artifact/tool missing: " + path.name)
    require(a.bundle.suffix.lower() == ".aab", "Actual AAB required")
    # Never overwrite prior evidence. Directory remains private, even on failure.
    a.output.mkdir(mode=0o700)
    digest = sha(a.bundle)
    dependencies = sha(a.gradle_report)
    tool_digest = sha(a.bundletool)
    native = scan_native(a.bundle)
    signatures = run("java", Path(__file__).with_name("VerifyBundleSigners.java"), a.bundle, a.upload_cert)
    require(bool(re.fullmatch(r"VERIFIED_PAYLOAD_ENTRIES=[1-9][0-9]*\s*", signatures)), "Missing per-entry signature evidence")
    audit = inspect_bundle(a.bundle, a.bundletool, a.gradle_report, a.package)
    manifest_gate(audit, a.package, a.code, a.version)
    artifact_report = a.output / "artifact.json"
    derived = a.output / "derived-universal.apk"
    # Existing verifier generates from inspected AAB, not arbitrary APK.
    run(sys.executable, ROOT / "unity-integration/android/verify_android_artifact.py", a.bundle,
        "--track", "release", "--package", a.package, "--code", a.code, "--version", a.version,
        "--cert", a.upload_cert, "--bundletool", a.bundletool, "--aapt", a.aapt,
        "--apksigner", a.apksigner, "--zipalign", a.zipalign, "--report", artifact_report, "--apk-output", derived)
    old = json.loads(artifact_report.read_text(encoding="utf-8"))
    require(old["status"] == "ARTIFACT_CHECKS_PASS" and old["aab_sha256"] == digest and old["apk"]["sha256"] == sha(derived), "Artifact provenance mismatch")
    require(sha(a.bundle) == digest and sha(a.gradle_report) == dependencies and sha(a.bundletool) == tool_digest, "Inputs changed during verification")
    require(audit["bundle_sha256"] == digest and audit["dependency_report_sha256"] == dependencies and audit["bundletool_sha256"] == tool_digest, "Audit provenance mismatch")
    report = {"status": "ARTIFACT_CHECKS_PASS_REVIEW_REQUIRED", "release_gate": "BLOCKED",
        "bundle_sha256": digest, "derived_apk_sha256": sha(derived), "package": a.package, "version": a.version,
        "code": a.code, "upload_certificate": a.upload_cert, "signed_payload_entries": int(signatures.strip().split("=")[1]),
        "native": native, "manifest_audit": audit, "artifact_report_sha256": sha(artifact_report),
        "required_policy_controls": CONTROLS, "device_qa": "NOT_RUN",
        "limitations": ["Derived universal APK is not Play-delivered split/device proof", "Actual SDK/rights/declarations and Console require manual review", "No production authorization or upload"]}
    with (a.output / "V5_RELEASE_EVIDENCE.json").open("x", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    print("Artifact checks passed; release remains blocked pending review and native QA.")

if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError, subprocess.SubprocessError, zipfile.BadZipFile) as e:
        print("BLOCKED:", str(e), file=sys.stderr)
        sys.exit(2)
