"""Shared format contract for localization review and release checks (Python 3.10+)."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
import re
import unicodedata

LANGUAGES = "zh_CN zh_TW en_GB fr_FR it_IT de_DE es_ES ja_JP ko_KR pt_PT pt_BR ru_RU tr_TR".split()
FILES = ["Chinese.tsv", "English.tsv"] + [x+".game.json" for x in LANGUAGES[3:]]
UI = "Interface.tsv"
TARGET = "src/AuroraLanguages.Core/Localization/Packs"
MANIFEST = "docs/catalogue-sha256.json"
LOCAL_KEYS = {"plain.help", "plain.toggle"}
SHARED = """plain.miss plain.none plain.remove plain.hold_animal plain.remove_animal
plain.obstacle plain.removed plain.removed_count plain.magic plain.remove_goal
plain.remove_specific plain.animal_warning scene.crop scene.water scene.upgrade
scene.feed language.self""".split()
HEADER = "\t".join(["key", *LANGUAGES])
# Structural changes are deliberately separate from translation-only updates.
CONTRACT = Path(__file__).with_name("catalogue-contract.json")
UNSAFE = re.compile(
    r"gh[pousr]_[a-z0-9]{20}|github_pat_|(?:access[_-]?token|api[_-]?key|password)\s*[:=]|"
    r"private key-----|ssh-(?:ed25519|rsa)\s+\w+|(?:^|\W)sk-[a-z0-9_-]{24,}|"
    r"[\w.+-]+@[\w.-]+\.[a-z]{2,}|"
    r"(?<![a-z])[a-z]:[\\/]|\\\\[^\s\\]+\\|file://|(?:^|[\s'\"(])/(?:home|users|root|tmp|var|opt|mnt|etc)/|"
    r"(?:\.\.[\\/])|"
    r"\busing\s+System[.;]|\bnamespace\s+\w+[.;{]|\b(?:public|private|internal|protected)\s+"
    r"(?:(?:static|sealed|abstract|readonly|partial|async)\s+)*(?:class|record|enum|struct|void|interface|int|string|Task)\b|"
    r"\b(?:Console\.WriteLine|System\.(?:IO|Reflection)|Process\.Start|GetEnvironmentVariable)\b|"
    r"<\s*/?\s*(?:script|iframe|Project|Target|PropertyGroup)\b|"
    r"[\x00-\x09\x0b-\x1f\x7f-\x9f\u034f\u061c\u200b-\u200f\u2028-\u202e\u2060-\u206f\ufeff]", re.I)
TOKEN = re.compile(
    r"\{[^{}]*\}|[{}]|\[/?[^\]\n]+\]|(?:res|https?)://[^\s\]]+|\\n|\n")

def require(condition, reason="catalogue or path rejected"):
    if not condition:
        raise ValueError(reason)

def unique(pairs):
    data = dict(pairs)
    require(len(data) == len(pairs), "duplicate key")
    return data

def digest(data):
    return hashlib.sha256(data).hexdigest()

def safe_text(value):
    require(isinstance(value, str) and value.strip(), "empty translation")
    require(not UNSAFE.search(unicodedata.normalize("NFKC", value)), "unexpected data in translation")

def tokens(value):
    safe_text(value)
    return sorted(TOKEN.findall(value))

def table(data):
    lines = data.splitlines()
    require(lines and all(len(x.split("\t")) == 14 for x in lines), "interface columns")
    return lines[0], unique([(x.split("\t")[0], x) for x in lines[1:]])

def layout(name, text):
    """Lock source keys, form counts, control tags and per-form placeholders, never the translated prose."""
    require(text.endswith("\n") and not re.search(r"[\r\v\f\x1c-\x1e\x85\u2028\u2029]", text),
            "noncanonical line ending")
    if name.endswith(".json"):
        pack = json.loads(text, object_pairs_hook=unique)
        require(isinstance(pack, dict) and len(pack) == 11916, "game message count")
        rows = []
        for key, forms in pack.items():
            require(re.fullmatch("[A-F0-9]{32}", key) and isinstance(forms, list) and forms,
                    "invalid game form")
            rows.append([key, [tokens(form) for form in forms]])
        # Reject hidden extra bytes, including alternate encodings in strings.
        canonical = "{\n" + ",\n".join(
            '  "' + key + '": ' + json.dumps(forms, ensure_ascii=False)
            for key, forms in pack.items()) + "\n}\n"
        require(text == canonical, "noncanonical game JSON")
    elif name == UI:
        header, values = table(text)
        require(header == HEADER and set(values) == set(SHARED) | LOCAL_KEYS, "interface keys")
        rows = [[key, [tokens(cell) for cell in row.split("\t")[1:]]] for key, row in values.items()]
        require(len(set(values["language.self"].split("\t")[1:])) == len(LANGUAGES), "duplicate name")
    else:
        headers = {"English.tsv":"msgid\ten_GB", "Chinese.tsv":"context\tmsgid\tzh_CN\tzh_TW"}
        header = headers[name]
        key_count = 1 if name == "English.tsv" else 2
        lines = text.splitlines()
        require(len(lines)>1 and lines[0] == header, "native columns")
        seen, rows = set(), []
        for line in lines[1:]:
            cells = line.split("\t")
            key = tuple(cells[:key_count])
            require(len(cells) == len(header.split("\t")) and key not in seen, "invalid native row")
            seen.add(key)
            for cell in cells:
                safe_text(cell)
                require(not re.search(r"\\(?:[^\\n]|$)", cell), "unknown escape")
            rows.append([key,[tokens(cell) for cell in cells[key_count:]]])
    return digest(json.dumps(rows, ensure_ascii=False, separators=(",",":")).encode())

def validate(files, *, interface=False):
    allowed = set(FILES) | ({UI} if interface else set())
    require(set(files) == allowed, "unexpected catalogue files")
    contract = json.loads(CONTRACT.read_text(encoding="utf-8"), object_pairs_hook=unique)
    require(set(contract) == set(FILES) | {UI}, "missing format contract")
    for name, contents in files.items():
        require(layout(name, contents) == contract[name], f"{name} structure changed")

def manifest(resources):
    require(set(resources) == {f"{TARGET}/{n}" for n in [*FILES,UI]}, "resource paths")
    hashes = {k: digest(v) for k, v in sorted(resources.items())}
    return (json.dumps(hashes, indent=2) + "\n").encode()
