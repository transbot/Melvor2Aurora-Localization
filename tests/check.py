"""Validate the checked-out catalogue, optional catalogue-only commit and built ZIP."""
import argparse
import hashlib
import json
import os
import tempfile
from pathlib import Path
import re
import subprocess
from zipfile import ZipFile

from catalogue import (FILES, UI, TARGET, MANIFEST, LOCAL_KEYS, validate, manifest,
                       require, table, unique)

root = Path(__file__).resolve().parents[1]
resources = {TARGET+"/"+name for name in [*FILES, UI]}
core = root/"src/AuroraLanguages.Core"


def git(*args):
    return subprocess.check_output(["git", "-C", str(root), *args])


def ordinary(base, name):
    file = base/name
    require(file.resolve() == file.absolute() and file.is_file() and not file.is_symlink(),
            f"expected ordinary file {name}")
    return file


def sources():
    allowed = set((root/"tests/source-files.txt").read_text(encoding="utf8").splitlines())
    require(all(re.fullmatch(r"[\w./-]+", path) and ".." not in path and not path.startswith("/")
                for path in allowed), "invalid source list")
    if (root/".git").exists():
        entries = git("ls-files","--stage","-z").decode().split("\0")[:-1]
        for entry in entries:
            meta, name = entry.split("\t",1)
            require(meta.startswith("100644 ") and meta.endswith(" 0"), f"invalid file mode {name}")
        tracked = set(git("ls-files","--cached","--others","--exclude-standard","-z")
                      .decode().split("\0")[:-1])
        require(tracked == allowed, f"unexpected tracked file or missing source: {tracked ^ allowed}")
    for path in allowed:
        ordinary(root, path)
    # Also inspect ignored inputs to the compiler and resource globs.
    for folder in ("src", "installer", "media", "tests"):
        for file in (root/folder).rglob("*"):
            relative = file.relative_to(root)
            require(file.resolve() == file.absolute() and not file.is_symlink(), f"link {relative}")
            if file.is_file() and not set(relative.parts) & {"bin","obj","__pycache__"}:
                require(relative.as_posix() in allowed, f"unexpected source {relative}")


def check_contents(read, *, refresh=False):
    data = {path:read(path) for path in resources}
    computed = manifest(data)
    require(refresh or read(MANIFEST) == computed, "catalogue hash mismatch")
    texts = {Path(path).name:value.decode("utf8") for path,value in data.items()}
    validate(texts,interface=True)
    return table(texts[UI])[1], computed


def verify_catalogue_commit(base):
    require(re.fullmatch("[0-9a-f]{40}",base), "expected full public base")
    require(git("show","-s","--format=%P","HEAD").decode().strip() == base, "stale or multiple parents")
    diff = git("diff","--no-renames","--raw","-z",base,"HEAD").decode().split("\0")[:-1]
    changed = set()
    for meta, name in zip(diff[::2],diff[1::2]):
        require(meta.startswith(":100644 100644 ") and meta.endswith(" M"), "modifications only")
        changed.add(name)
    require(MANIFEST in changed and len(changed)>1 and changed <= resources | {MANIFEST},
            "only existing catalogues and their manifest may change")
    def committed(path):
        raw = git("show","HEAD:"+path)
        require(raw == (root/path).read_bytes().replace(b"\r\n",b"\n"), "checkout differs from commit")
        return raw
    rows, _ = check_contents(committed)
    previous = table(git("show",base+":"+TARGET+"/"+UI).decode())[1]
    require(all(rows[key] == previous[key] for key in LOCAL_KEYS), "standalone settings changed")


def verify_package(out, archive):
    expected = {"AuroraLanguages.Core.dll","Aurora.Bootstrapper.dll","install.cmd","uninstall.cmd",
                "manage.ps1","payload.json","README.md","README.zh-CN.md","LICENSE","media/cover.png"}
    require(out.is_dir() and out.resolve()==out.absolute(), "invalid output directory")
    files = {p.relative_to(out).as_posix() for p in out.rglob("*") if p.is_file()}
    require(files==expected, f"unexpected dist files: {files ^ expected}")
    for name in files:
        ordinary(out, name)
    raw = (out/"payload.json").read_bytes()
    payload = json.loads(raw, object_pairs_hook=unique)
    require(isinstance(payload,dict) and list(payload)==["module","version","runtime","core"]
            and payload["module"]=="AuroraLanguages" and re.fullmatch(r"1(?:\.\d+){3}",payload["version"])
            and raw==(json.dumps(payload,separators=(",",":"))+"\n").encode(), "invalid package record")
    for key,name in [("runtime","Aurora.Bootstrapper.dll"),("core","AuroraLanguages.Core.dll")]:
        require(payload[key]==hashlib.sha256((out/name).read_bytes()).hexdigest().upper(),"assembly digest mismatch")
    if archive:
        require(list(archive.parent.glob("*.zip"))==[archive], "expected one installer")
        ordinary(archive.parent, archive.name)
        with ZipFile(archive) as z:
            members = z.infolist()
            require(len(members)==len(expected) and set(z.namelist())==expected, "incorrect archive manifest")
            for entry in members:
                require((entry.external_attr >> 16) & 0o170000 in (0,0o100000), "invalid archive member")
                path = out/entry.filename
                require(path.stat().st_size == entry.file_size and z.read(entry)==path.read_bytes(),
                        "archive bytes differ")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output",nargs="?",type=Path)
    parser.add_argument("archive",nargs="?",type=Path)
    parser.add_argument("--catalogue-base", help="Optional parent for a translation-only commit")
    parser.add_argument("--update-manifest", action="store_true", help="Validate local edits and refresh the catalogue hashes")
    args = parser.parse_args()
    sources()
    if args.update_manifest:
        require(not os.environ.get("GITHUB_ACTIONS"), "manifest editing is for local use")
        require(not args.output and not args.catalogue_base, "use --update-manifest as a standalone command")
    if args.catalogue_base:
        verify_catalogue_commit(args.catalogue_base)
    rows, computed = check_contents(lambda path:(root/path).read_bytes().replace(b"\r\n",b"\n"),
                                    refresh=args.update_manifest)
    used = set()
    for file in core.rglob("*.cs"):
        if {"bin","obj"}.intersection(file.relative_to(core).parts):
            continue
        used.update(re.findall(r'"((?:plain|scene|language)\.[a-z_]+)"', file.read_text(encoding="utf8")))
    require(used==rows.keys(), "interface keys differ")
    if args.update_manifest:
        path = root/MANIFEST
        if path.read_bytes() != computed:
            with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as file:
                temporary = Path(file.name)
            try:
                temporary.write_bytes(computed)
                temporary.replace(path)
            finally:
                temporary.unlink(missing_ok=True)
    if args.output:
        verify_package(args.output.absolute(), args.archive.absolute() if args.archive else None)
    print("PASS catalogue contract, exact UI keys and release boundaries")


if __name__ == "__main__":
    main()
