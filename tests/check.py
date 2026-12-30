import hashlib
import json
import re
import subprocess
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[1]
core = root / "src/AuroraLanguages.Core"
packs = core / "Localization/Packs"

supplement_files = sorted(packs.glob("*.game.json"))
assert len(supplement_files) == 10, "expected 10 supplemental language packs"

keys = None
for file in supplement_files:
    pack = json.loads(file.read_text(encoding="utf-8-sig"))
    if keys is None:
        keys = set(pack)
    assert len(pack) == 11916 and keys == set(pack), f"key count/set mismatch in {file}"
    for msg_id, forms in pack.items():
        assert forms and all(isinstance(s, str) and s.strip() for s in forms), (file, msg_id)

interface_rows = (packs / "Interface.tsv").read_text(encoding="utf-8-sig").splitlines()
assert all(len(line.split("\t")) == 14 for line in interface_rows), "Interface.tsv must have 14 columns"
manifest = root / "docs/catalogue-sha256.json"
if manifest.exists():
    resources = supplement_files + [packs / name for name in ("Chinese.tsv", "English.tsv", "Interface.tsv")]
    expected_hashes = {
        f.relative_to(root).as_posix(): hashlib.sha256(f.read_bytes()).hexdigest() for f in resources
    }
    assert json.loads(manifest.read_text(encoding="utf-8")) == expected_hashes, "catalogue hash mismatch"

english_rows = (packs / "English.tsv").read_text(encoding="utf-8-sig").splitlines()
assert len(english_rows) > 1 and all(len(line.split("\t")) == 2 for line in english_rows), "English.tsv column mismatch"

chinese_rows = (packs / "Chinese.tsv").read_text(encoding="utf-8-sig").splitlines()
assert len(chinese_rows) > 1 and all(len(line.split("\t")) == 4 for line in chinese_rows), "Chinese.tsv column mismatch"

used = set()
for file in core.rglob("*.cs"):
    if {"bin", "obj"}.intersection(file.relative_to(core).parts):
        continue
    source = file.read_text(encoding="utf-8")
    used.update(re.findall(r'"((?:plain|scene|language)\.[a-z_]+)"', source))

assert sorted(used) == sorted(row.split("\t")[0] for row in interface_rows[1:]), f"UI key mismatch: {used}"

if len(sys.argv) > 1:
    out = Path(sys.argv[1])
    files = {f.relative_to(out).as_posix() for f in out.rglob("*") if f.is_file()}
    expected = {
        "AuroraLanguages.Core.dll",
        "Aurora.Bootstrapper.dll",
        "install.cmd",
        "uninstall.cmd",
        "manage.ps1",
        "README.md",
        "README.zh-CN.md",
        "LICENSE",
        "media/cover.png",
    }
    assert files == expected, f"unexpected dist files: {files ^ expected}"

    if len(sys.argv) > 2:
        from zipfile import ZipFile
        archive = Path(sys.argv[2])
        assert list(archive.parent.glob("*.zip")) == [archive], "release must contain only the Windows installer"
        with ZipFile(archive) as z:
            members = [i for i in z.infolist() if not i.is_dir()]
            assert len(members) == len(expected)
            assert {i.filename for i in members} == expected, "incorrect archive manifest"
            for entry in members:
                assert z.read(entry) == (out / entry.filename).read_bytes(), entry.filename

if (root / ".git").exists():
    tracked = (
        subprocess.check_output(
            ["git", "-C", str(root), "ls-files", "--cached", "--others", "--exclude-standard", "-z"]
        )
        .decode()
        .split("\0")
    )
    allowed_names = {".gitignore", ".gitattributes", "LICENSE", ".github/workflows/catalogue.yml",
                     "docs/catalogue-sha256.json"}
    allowed_suffixes = {".md", ".cs", ".csproj", ".props", ".targets", ".tsv", ".ps1", ".cmd", ".py"}
    for name in filter(None, tracked):
        file = root / name
        assert not {"artifacts", "dist", "bin", "obj"}.intersection(Path(name).parts), name
        assert (
            name in {"media/cover.png", "media/aurora.svg"}
            or file.suffix in allowed_suffixes
            or (file.parent == packs and file.name.endswith(".game.json"))
            or name in allowed_names
        ), f"unexpected tracked file: {name}"

print("PASS catalogue parity, exact UI keys and package manifest")
