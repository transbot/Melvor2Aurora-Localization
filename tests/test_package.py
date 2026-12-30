"""Exercise the single installer contract without loading an assembly."""
from pathlib import Path
import hashlib
import json
import tempfile
import unittest
import zipfile
from check import verify_package


class Packaging(unittest.TestCase):
    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.out = Path(work.name).resolve()/"dist"
        (self.out/"media").mkdir(parents=True)
        for name in ("README.md","README.zh-CN.md","LICENSE","media/cover.png","install.cmd","uninstall.cmd",
                     "manage.ps1","Aurora.Bootstrapper.dll","AuroraLanguages.Core.dll"):
            (self.out/name).write_bytes(name.encode())
        self.archive = self.out.parent/"Melvor2Aurora-Localization-0.1.1-win64.zip"
        self.manifest = self.out/"payload.json"
        self.values = dict(module="AuroraLanguages",version="1.0.1.0",
                           runtime=hashlib.sha256(b"Aurora.Bootstrapper.dll").hexdigest().upper(),
                           core=hashlib.sha256(b"AuroraLanguages.Core.dll").hexdigest().upper())
        self.manifest.write_text(json.dumps(self.values,separators=(",",":"))+"\n",encoding="utf8",newline="\n")
        self.pack()

    def pack(self):
        with zipfile.ZipFile(self.archive,"w") as z:
            for p in self.out.rglob("*"):
                if p.is_file():
                    z.write(p,p.relative_to(self.out).as_posix())

    def test_one_zip_and_both_module_hashes(self):
        verify_package(self.out,self.archive)
        for key,val in (("module","AuroraOther"),("core","A"*64),("runtime","B"*64),("version","2.0.0.0")):
            with self.subTest(key=key):
                self.manifest.write_text(json.dumps({**self.values,key:val},separators=(",",":"))+"\n",encoding="utf8",newline="\n")
                self.pack()
                with self.assertRaises(ValueError):
                    verify_package(self.out,self.archive)

    def test_missing_manifest(self):
        self.manifest.unlink()
        self.pack()
        with self.assertRaises(ValueError): verify_package(self.out,self.archive)

    def test_changed_zip_or_extra_files(self):
        with zipfile.ZipFile(self.archive,"a") as z:
            z.writestr("../forbidden","extra")
        with self.assertRaises(ValueError): verify_package(self.out,self.archive)
        self.pack()
        (self.out.parent/"extra.zip").touch()
        with self.assertRaises(ValueError): verify_package(self.out,self.archive)
        (self.out.parent/"extra.zip").unlink()
        (self.out/"README.md").write_bytes(b"changed")
        with self.assertRaises(ValueError): verify_package(self.out,self.archive)

    def test_build_checks_before_replacement(self):
        root=Path(__file__).resolve().parents[1]
        build=(root/"build.ps1").read_text(encoding="utf-8-sig")
        self.assertIn("New-AuroraPackage",build)
        self.assertNotIn("Remove-Item",build)
        self.assertIn("tests",build)
        self.assertTrue((root/"installer/package.ps1").is_file())


if __name__=="__main__":
    unittest.main()
