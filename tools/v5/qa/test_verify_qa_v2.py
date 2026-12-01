"""Synthetic unit fixtures only: no real native build/device is asserted."""
import copy
import json
import struct
import tempfile
import unittest
import zipfile
import zlib
from pathlib import Path
from verify_qa_v2 import CASES, SECONDARY, VISUAL, sha, verify, read_json, png_size

def png(w, h, filt=0):
    def chunk(kind, payload):
        return struct.pack(">I", len(payload)) + kind + payload + struct.pack(">I", zlib.crc32(kind+payload)&0xffffffff)
    return (b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR", struct.pack(">IIBBBBB",w,h,8,2,0,0,0))
            +chunk(b"IDAT",zlib.compress((bytes([filt])+b"\x00"*(w*3))*h))+chunk(b"IEND",b""))

class Schema2Tests(unittest.TestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name)
        self.commit="a"*40
        self.time="2026-12-01T12:00:00Z"
        self.source_file=self.write("source.txt",b"synthetic source manifest")
        self.source=self.source_file["sha256"]
        apk=self.root/"fixture.apk"
        with zipfile.ZipFile(apk,"w") as z:
            for n in ["AndroidManifest.xml","classes.dex","lib/arm64-v8a/libunity.so","lib/arm64-v8a/libil2cpp.so"]:
                z.writestr(n,b"synthetic, not a valid binary")
        self.data={"schema":2,"kind":"NATIVE_QA","commit":self.commit,"source_sha256":self.source,
                   "source_manifest":self.source_file,"qa_apk":{"path":apk.name,"sha256":sha(apk)},
                   "qa_apk_sha256":sha(apk),"variant":"UNITY_NATIVE_QA","package":"io.synthetic.fixture",
                   "version":"5.fixture","version_code":17,"recorded_at":self.time,"primary_device":"a",
                   "devices":[{"id":k,"model":"fixture "+k,"os":"fixture","api":36,"abi":"arm64-v8a",
                               "kind":"emulator","width":w,"height":90} for k,w in [("a",160),("b",200)]],
                   "cases":[]}
        for dev, ids in [("a",CASES),("b",sorted(SECONDARY))]:
            for k in ids:
                row={"id":k,"device_id":dev,"contract":CASES[k],"commit":self.commit,"source_sha256":self.source,
                     "apk_sha256":sha(apk),"variant":"UNITY_NATIVE_QA","status":"PASS","recorded_at":self.time,
                     "started_at":self.time,"expected":"synthetic expected","observed":"synthetic observed"}
                log={x:row[x] for x in ("device_id","commit","source_sha256","apk_sha256","variant","status",
                     "recorded_at","started_at","expected","observed")}
                log.update(case_id=k,observations="synthetic fixture only",
                           checks=[{"id":"check","expected":"expected","observed":"observed","status":"PASS"}])
                row["interaction_log"]=self.write(f"{dev}-{k}.json",json.dumps(log).encode())
                if k in VISUAL:
                    row["screenshot"]=self.write(f"{dev}-{k}.png",png(160 if dev=="a" else 200,90))
                self.data["cases"].append(row)
    def write(self,name,content):
        p=self.root/name
        p.write_bytes(content)
        return {"path":name,"sha256":sha(p)}
    def gate(self):
        return verify(self.root,self.data,self.commit,self.source)
    def visual(self):
        return next(r for r in self.data["cases"] if r["id"] in VISUAL)
    def test_complete_review_only(self):
        r=self.gate()
        self.assertEqual(r["cases"],len(CASES)+len(SECONDARY))
        self.assertEqual(r["status"],"EVIDENCE_INTEGRITY_PASS_REVIEW_REQUIRED")
        self.assertEqual(r["release_gate"],"BLOCKED")
    def test_v1_rejected(self):
        self.data["schema"]=1
        with self.assertRaises(ValueError): self.gate()
    def test_missing_secondary(self):
        self.data["cases"].pop()
        with self.assertRaises(ValueError): self.gate()
    def test_duplicate_case(self):
        self.data["cases"].append(copy.deepcopy(self.data["cases"][0]))
        with self.assertRaises(ValueError): self.gate()
    def test_aspect(self):
        self.data["devices"][1]["width"]=160
        with self.assertRaises(ValueError): self.gate()
    def test_os_missing(self):
        self.data["devices"][0]["os"]=""
        with self.assertRaises(ValueError): self.gate()
    def test_wrong_commit(self):
        self.data["cases"][0]["commit"]="c"*40
        with self.assertRaises(ValueError): self.gate()
    def test_source_manifest(self):
        self.data["source_manifest"]=self.write("other.txt",b"wrong")
        with self.assertRaises(ValueError): self.gate()
    def test_wrong_variant(self):
        self.data["variant"]="WEB_PREVIEW"
        with self.assertRaises(ValueError): self.gate()
    def test_missing_observed(self):
        self.data["cases"][0]["observed"]=""
        with self.assertRaises(ValueError): self.gate()
    def test_log_reuse(self):
        self.data["cases"][1]["interaction_log"]=self.data["cases"][0]["interaction_log"]
        with self.assertRaises(ValueError): self.gate()
    def test_log_tamper(self):
        row=self.data["cases"][0]
        (self.root/row["interaction_log"]["path"]).write_text("tampered")
        with self.assertRaises(ValueError): self.gate()
    def test_log_identity(self):
        row=self.data["cases"][0]
        p=self.root/row["interaction_log"]["path"]
        data=read_json(p)
        data["case_id"]="WRONG"
        row["interaction_log"]=self.write(p.name,json.dumps(data).encode())
        with self.assertRaises(ValueError): self.gate()
    def test_contradictory_check(self):
        row=self.data["cases"][0]
        p=self.root/row["interaction_log"]["path"]
        data=read_json(p)
        data["checks"][0]["status"]="FAIL"
        row["interaction_log"]=self.write(p.name,json.dumps(data).encode())
        with self.assertRaises(ValueError): self.gate()
    def test_fake_png(self):
        self.visual()["screenshot"]=self.write("fake.png",b"not an image")
        with self.assertRaises(ValueError): self.gate()
    def test_png_crc(self):
        content=bytearray(png(160,90))
        content[-1]^=1
        self.visual()["screenshot"]=self.write("bad.png",content)
        with self.assertRaises(ValueError): self.gate()
    def test_png_filter(self):
        self.visual()["screenshot"]=self.write("bad.png",png(160,90,5))
        with self.assertRaises(ValueError): self.gate()
    def test_dimensions(self):
        self.visual()["screenshot"]=self.write("bad.png",png(20,10))
        with self.assertRaises(ValueError): self.gate()
    def test_time_order(self):
        self.data["cases"][0]["started_at"]="2026-12-01T13:00:00Z"
        with self.assertRaises(ValueError): self.gate()
    def test_blocked_retained(self):
        self.data["cases"][0].update(status="BLOCKED",reason="not executed",observed="no native access")
        self.assertEqual(self.gate()["status"],"BLOCKED")
    def test_duplicate_json(self):
        p=self.root/"duplicate.json"
        p.write_text('{"schema":2,"schema":1}')
        with self.assertRaises(ValueError): read_json(p)
    def test_linked_evidence(self):
        row=self.data["cases"][0]
        p=self.root/row["interaction_log"]["path"]
        link=self.root/"linked.json"
        link.symlink_to(p)
        row["interaction_log"]={"path":link.name,"sha256":sha(p)}
        with self.assertRaises(ValueError): self.gate()
    def test_unsafe_path(self):
        self.data["qa_apk"]["path"]="../fixture.apk"
        with self.assertRaises(ValueError): self.gate()

if __name__=="__main__":
    unittest.main()
