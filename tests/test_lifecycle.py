from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
CORE=ROOT/"src/AuroraLanguages.Core"


class LifecycleTests(unittest.TestCase):
    def test_owner_is_explicit(self):
        entry=(CORE/"Entry.cs").read_text(encoding="utf8")
        self.assertNotIn("GetManifestResourceNames",entry)
        self.assertNotIn("AssemblyLoad +=",entry)
        for needle in ["LocalizationOwner.Claim","GameTextPatches.Release","CategoryButtonCleanup.Release",
                       "tree.Root.TreeExiting -= Release","tree.ProcessFrame -= Refresh", "tree.NodeAdded -= Observe"]:
            self.assertIn(needle,entry)
    def test_tree_subscriptions_are_symmetric(self):
        for file,event in [("UI/CategoryButtonCleanup.cs","NodeRemoved"),("Localization/GameTextPatches.cs","NodeAdded")]:
            with self.subTest(file=file):
                text=(CORE/file).read_text(encoding="utf8")
                self.assertIn(event+" +=",text)
                self.assertIn(event+" -=",text)
                self.assertIn("RemoveMeta",text)
    def test_translations_and_names_are_released(self):
        text=(CORE/"Localization/GameLanguages.cs").read_text(encoding="utf8")
        for keyword in ["_addedNames.Clear()", "_provided.Clear()", "Names.Bind(null)", "RemoveTranslation",
                        "ReferenceEquals", "OptionalApi.Invoke", "LanguageChanged -= LanguageChanged"]:
            self.assertIn(keyword,text)
    def test_fixture_independence(self):
        self.assertFalse((ROOT/"tests/native.ps1").exists())
        for doc in ("README.md","README.zh-CN.md"):
            text=(ROOT/doc).read_text(encoding="utf8")
            self.assertIn("tests/runtime.ps1",text)
            self.assertNotIn("tests/native.ps1",text)
            self.assertIn("rights",text.lower())
            self.assertIn("权利",text)

if __name__=="__main__":
    unittest.main()
