import struct
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path
from verify_v5_release import identity, scan_native, manifest_gate, QA_CERT

def elf(abi, align=16384):
    is64=abi in ("arm64-v8a","x86_64")
    b=bytearray(256)
    b[:6]=b"\x7fELF"+bytes([2 if is64 else 1,1])
    struct.pack_into("<H",b,18,{"arm64-v8a":183,"armeabi-v7a":40,"x86":3,"x86_64":62}[abi])
    if is64:
        struct.pack_into("<Q",b,32,64)
        struct.pack_into("<HH",b,54,56,1)
        struct.pack_into("<IIQQQQQQ",b,64,1,5,0,0,0,100,100,align)
    return bytes(b)

class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        self.bundle=self.root/"fixture.aab"

    def bundle_with(self, extra=None, omit=None):
        with zipfile.ZipFile(self.bundle,"w") as z:
            z.writestr("base/manifest/AndroidManifest.xml",b"fixture")
            for abi in ("arm64-v8a","armeabi-v7a"):
                for lib in ("libunity.so","libil2cpp.so"):
                    n=f"base/lib/{abi}/{lib}"
                    if n!=omit:z.writestr(n,elf(abi))
            for n,data in (extra or {}).items():z.writestr(n,data)
        return self.bundle

    def test_identity(self):
        identity("io.fixture.game",17,"5.0.0","a"*64,16)
        for package,code,cert,highest in [
            ("io.dragonarena.unityqa",17,"a"*64,16),
            ("io.dragonarena.preview",17,"a"*64,16),
            ("invalid",17,"a"*64,16),
            ("io.fixture.game",16,"a"*64,0),
            ("io.fixture.game",17,"a"*64,17),
            ("io.fixture.game",17,QA_CERT,16),
            ("io.fixture.game",17,"bad",16)]:
            with self.subTest(package=package,code=code),self.assertRaises(ValueError):
                identity(package,code,"5.0.0",cert,highest)

    def test_all_module_native(self):
        p=self.bundle_with({"feature/manifest/AndroidManifest.xml":b"fixture",
                            "feature/lib/arm64-v8a/libextra.so":elf("arm64-v8a")})
        result=scan_native(p)
        self.assertEqual(len(result),5)
        self.assertEqual(result["feature/lib/arm64-v8a/libextra.so"]["load_segments_16k"],1)

    def test_feature_4k_rejected(self):
        p=self.bundle_with({"feature/manifest/AndroidManifest.xml":b"fixture",
                            "feature/lib/arm64-v8a/libextra.so":elf("arm64-v8a",4096)})
        with self.assertRaises(ValueError):scan_native(p)

    def test_wrong_abi_rejected(self):
        p=self.bundle_with({"base/lib/arm64-v8a/libbad.so":elf("x86_64")})
        with self.assertRaises(ValueError):scan_native(p)

    def test_nonstandard_native_path_rejected(self):
        p=self.bundle_with({"base/assets/hidden.so":elf("arm64-v8a")})
        with self.assertRaises(ValueError):scan_native(p)

    def test_missing_base_library(self):
        p=self.bundle_with(omit="base/lib/arm64-v8a/libunity.so")
        with self.assertRaises(ValueError):scan_native(p)

    def test_path_traversal(self):
        p=self.bundle_with({"../secret":b"fixture"})
        with self.assertRaises(ValueError):scan_native(p)

    def test_duplicate(self):
        p=self.bundle_with()
        with zipfile.ZipFile(p,"a") as z:z.writestr("base/manifest/AndroidManifest.xml",b"other")
        with self.assertRaises(ValueError):scan_native(p)

    def manifest(self):
        return {"automatic_blockers":[],"manifests":{"base":{"package":"io.fixture.game","versionCode":"17","versionName":"5.0.0","minSdk":"26","targetSdk":"36","debuggable":"false","usesCleartextTraffic":"false","permissions":[],"components":[]}}}

    def test_manifest(self):
        self.assertTrue(manifest_gate(self.manifest(),"io.fixture.game",17,"5.0.0"))

    def test_manifest_identity_and_safety(self):
        for k,v in [("package","io.bad.game"),("versionCode","16"),("targetSdk","35"),("minSdk","24"),
                    ("debuggable","true"),("usesCleartextTraffic","true"),
                    ("permissions",["android.permission.REQUEST_INSTALL_PACKAGES"]),
                    ("components",[{"name":"fixture","intent_filters":1,"exported":None}])]:
            with self.subTest(key=k),self.assertRaises(ValueError):
                report=self.manifest()
                report["manifests"]["base"][k]=v
                manifest_gate(report,"io.fixture.game",17,"5.0.0")

    def test_feature_permissions(self):
        report=self.manifest()
        report["manifests"]["feature"]=dict(report["manifests"]["base"],permissions=["android.permission.MANAGE_EXTERNAL_STORAGE"])
        with self.assertRaises(ValueError):manifest_gate(report,"io.fixture.game",17,"5.0.0")

    def test_prior_compliance_blocker(self):
        report=self.manifest()
        report["automatic_blockers"]=["fixture blocker"]
        with self.assertRaises(ValueError):manifest_gate(report,"io.fixture.game",17,"5.0.0")

    def test_signed_payload_and_unsigned_append(self):
        # Ephemeral fixture key only; never production credentials.
        p=self.bundle_with()
        key=self.root/"fixture.p12"
        password="fixture-password"
        subprocess.run(["keytool","-genkeypair","-alias","fixture","-keyalg","RSA","-keysize","2048",
                        "-dname","CN=Fixture","-validity","2","-storetype","PKCS12","-keystore",str(key),
                        "-storepass",password,"-keypass",password],check=True,capture_output=True)
        subprocess.run(["jarsigner","-keystore",str(key),"-storepass",password,str(p),"fixture"],check=True,capture_output=True)
        import hashlib
        cert=subprocess.run(["keytool","-exportcert","-alias","fixture","-keystore",str(key),"-storepass",password],check=True,capture_output=True).stdout
        digest=hashlib.sha256(cert).hexdigest()
        java=["java",str(Path(__file__).with_name("VerifyBundleSigners.java")),str(p)]
        good=subprocess.run(java+[digest],capture_output=True,text=True)
        self.assertEqual(good.returncode,0,good.stderr)
        self.assertIn("VERIFIED_PAYLOAD_ENTRIES=5",good.stdout)
        self.assertNotEqual(subprocess.run(java+["a"*64],capture_output=True).returncode,0)
        with zipfile.ZipFile(p,"a") as z:z.writestr("base/assets/unsigned.bin",b"fixture")
        self.assertNotEqual(subprocess.run(java+[digest],capture_output=True).returncode,0)

if __name__=="__main__":unittest.main()
