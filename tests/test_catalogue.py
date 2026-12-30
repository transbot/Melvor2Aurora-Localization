"""Exercise public checks against disposable copies and real Git trees."""
from pathlib import Path
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
PACKS = Path("src/AuroraLanguages.Core/Localization/Packs")
MANIFEST = Path("docs/catalogue-sha256.json")


class PublicChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        cls.repo = Path(temp.name) / "checkout"
        shutil.copytree(ROOT, cls.repo, ignore=shutil.ignore_patterns(
            ".git", "bin", "obj", "dist", "artifacts", "__pycache__"))
        cls.git("init", "-q", "-b", "main")
        cls.git("add", "-A")
        cls.commit("base")
        cls.base = cls.git("rev-parse", "HEAD").strip()

    @classmethod
    def git(cls, *args):
        return subprocess.check_output(["git", *args], cwd=cls.repo, text=True)

    @classmethod
    def commit(cls, msg):
        cls.git("add", "-A")
        cls.git("-c", "user.name=Test", "-c", "user.email=example@example.invalid",
                "commit", "-qm", msg)

    def setUp(self):
        self.git("switch", "-q", "--detach", self.base)
        self.git("restore", "--source", self.base, "--staged", "--worktree", ".")
        self.addCleanup(self.clean)

    def clean(self):
        self.git("restore", "--source", "HEAD", "--staged", "--worktree", ".")
        for name in self.git("ls-files", "--others", "--exclude-standard").splitlines():
            (self.repo/name).unlink()

    def run_check(self, *args, ok=False, reason=None):
        run = subprocess.run([sys.executable, "-B", "-X", "utf8", "tests/check.py", *args],
                             cwd=self.repo, capture_output=True, text=True)
        self.assertEqual(run.returncode == 0, ok, run.stderr[-500:])
        if reason:
            self.assertIn(reason, run.stderr)

    def manifest(self):
        manifest = self.repo / MANIFEST
        manifest.parent.mkdir(exist_ok=True)
        files = sorted((self.repo / PACKS).iterdir())
        manifest.write_text(json.dumps({f.relative_to(self.repo).as_posix():
            hashlib.sha256(f.read_bytes().replace(b"\r\n", b"\n")).hexdigest() for f in files}, indent=2, sort_keys=True)+"\n", encoding="utf8",newline="\n")

    def test_manifest_cannot_be_skipped(self):
        (self.repo / MANIFEST).unlink(missing_ok=True)
        self.run_check()

    def test_extra_source_even_with_normal_suffix(self):
        for file in ["notes.md", "src/Extra.cs", "tests/Extra.ps1", "docs/hidden.py"]:
            with self.subTest(file=file):
                extra = self.repo/file
                extra.write_text("extra\n", encoding="utf8",newline="\n")
                self.run_check()
                extra.unlink()

    def test_recalculated_hashes_do_not_make_invalid_text_valid(self):
        path = self.repo / PACKS / "English.tsv"
        original = path.read_text(encoding="utf8").splitlines()
        for invalid in (" ", "{0}", "[b]unclosed"):
            with self.subTest(value=invalid):
                row = original[1].split("\t")[0] + "\t" + invalid
                path.write_text("\n".join([original[0],row,*original[2:]])+"\n", encoding="utf8",newline="\n")
                self.manifest()
                self.run_check(reason="empty translation" if invalid==" " else "structure changed")

    def test_symlink_mode_in_index(self):
        oid = self.git("rev-parse", "HEAD:README.md").strip()
        self.git("update-index", "--cacheinfo", f"120000,{oid},README.md")
        self.run_check()

    def test_candidate_cannot_change_code_or_history(self):
        self.manifest()
        p = self.repo/"README.md"
        p.write_bytes(p.read_bytes()+b"\n")
        self.commit("unrelated change")
        self.run_check("--sync-base",self.base,reason="only existing")
        p.write_bytes(p.read_bytes()[:-1])
        self.commit("reverted change")
        self.run_check("--sync-base", self.base)

    def test_resource_only_commit(self):
        p = self.repo/PACKS/"English.tsv"
        data = p.read_text(encoding="utf8")
        replacement = data.replace("to last longer","to survive longer",1)
        self.assertNotEqual(data,replacement)
        p.write_text(replacement,encoding="utf8",newline="\n")
        self.manifest()
        self.commit("catalogue")
        self.run_check("--sync-base",self.base,ok=True)

    def test_plugin_only_settings_preserved(self):
        path = self.repo/PACKS/"Interface.tsv"
        rows = path.read_text(encoding="utf8").splitlines()
        idx = next(i for i,r in enumerate(rows) if r.startswith("plain.help\t"))
        rows[idx] += " revised"
        path.write_text("\n".join(rows)+"\n",encoding="utf8",newline="\n")
        self.manifest()
        self.commit("unexpected setting update")
        self.run_check("--sync-base",self.base,reason="standalone settings changed")


if __name__ == "__main__":
    unittest.main()
