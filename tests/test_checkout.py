"""Run both release checks from a checkout whose parents resemble generated output."""
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class CheckoutPaths(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.base = Path(temp.name)
        self.repo = self.base / "bin" / "obj" / "artifacts" / "dist" / "Aurora test"
        for name in ("src", "installer", "tests", ".github", "docs", "media"):
            shutil.copytree(
                ROOT / name, self.repo / name,
                ignore=shutil.ignore_patterns("bin", "obj", "__pycache__"),
            )
        for name in ("build.ps1", "README.md", "README.zh-CN.md", ".gitignore", ".gitattributes", "LICENSE", "Directory.Build.props"):
            shutil.copyfile(ROOT / name, self.repo / name)
        subprocess.run(["git", "init", "--quiet"], cwd=self.repo, check=True)

    def run_check(self, script):
        return subprocess.run(
            [sys.executable, "-X", "utf8", str(self.repo / "tests" / script)],
            cwd=self.base, capture_output=True, encoding="utf-8",
        )

    def test_checkout_location_does_not_hide_sources_or_reject_tracked_files(self):
        for script in ("check.py", "release.py"):
            with self.subTest(script=script):
                result = self.run_check(script)
                self.assertEqual(result.returncode, 0, result.stderr)

    def test_release_still_checks_source_under_bin_parent(self):
        probe = self.repo / "src" / "Rejected.cs"
        probe.write_text("// Melvor Mod Loader", encoding="utf-8")
        result = self.run_check("release.py")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn(probe.name, result.stderr)

    def test_both_guides_link_each_gallery_image_at_full_size(self):
        gallery = self.repo / "media/screenshots"
        images = {p.relative_to(self.repo).as_posix() for p in gallery.glob("*.png")}
        self.assertTrue(images, "Missing in-game screenshots")
        for guide in ("README.md", "README.zh-CN.md"):
            text = (self.repo / guide).read_text(encoding="utf8")
            links = re.findall(r"\[!\[[^\]\n]+\]\((media/screenshots/[^)]+\.png)\)\]\(\1\)", text)
            self.assertCountEqual(links, images, guide)

    def test_output_tracked_inside_the_project_is_rejected(self):
        probe = self.repo / "dist" / "ShouldNeverShip.cs"
        probe.parent.mkdir(exist_ok=True)
        probe.write_text("// build output", encoding="utf-8")
        subprocess.run(["git", "add", "-f", "dist/ShouldNeverShip.cs"], cwd=self.repo, check=True)
        result = self.run_check("check.py")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn(probe.name, result.stderr)


if __name__ == "__main__":
    unittest.main()
