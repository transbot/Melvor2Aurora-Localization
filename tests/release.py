from pathlib import Path
root=Path(__file__).resolve().parents[1]
for action in ("install","uninstall"):
    cmd=(root/"installer"/(action+".cmd")).read_text()
    assert "goto" in cmd.lower() and 'set "EXIT_CODE=%ERRORLEVEL%"' in cmd, "interactive exit code expanded before PowerShell returns"
script=(root/"installer/manage.ps1").read_text(encoding="utf-8-sig")
assert "else { 'Q' }" in script, "empty input must not change all installations"
assert "请选择目录" in script and "Select target" in script
import xml.etree.ElementTree as ET
version = ET.parse(root/"Directory.Build.props").findtext("./PropertyGroup/Version")
project = "https://github.com/transbot/Melvor2Aurora-Localization"
for name in ["README.md","README.zh-CN.md"]:
    text=(root/name).read_text()
    assert f"v{version}" in text.split("## ",1)[0], "Show the current version in both guides"
    assert f"]({project}/releases/latest)" in text and f"]({project})" in text, "Link the installer and source"
    assert "多语言" in text and "Localization" in text and "100%" not in text
import re
legacy = re.compile(r"mml|Melvor\s*Mod\s*Loader", re.I)
for path in [root/"build.ps1", *root.glob("README*.md"), *root.glob("installer/*"), *root.glob("src/**/*.*")]:
    if {"obj", "bin"}.intersection(path.relative_to(root).parts) or path.suffix not in {".cmd", ".cs", ".csproj", ".md", ".ps1"}:
        continue
    assert not legacy.search(path.name + path.read_text(encoding="utf-8-sig")), path
for path in root.glob("README*.md"):
    doc=path.read_text(encoding="utf-8")
    assert "install.cmd" in doc and "uninstall.cmd" in doc and "win64.zip" in doc
    assert "无需" in doc and "No separate" in doc
bootstrap = (root / "src/Aurora.Bootstrapper/BootstrapperMain.cs").read_text(encoding="utf-8")
startup = bootstrap.split("internal static class BootLog",1)[0]
assert "Dispatcher.SynchronizationContext" in startup and "dispatcher.Post" in startup and "Engine.GetMainLoop" not in startup, "wait for the engine main loop before entering modules"
entry = (root / "src/AuroraLanguages.Core/Entry.cs").read_text(encoding="utf-8")
assert "ConfigureAwait(false)" not in entry, "never poll Godot objects on a worker thread"
print("PASS bilingual release documentation and interactive CMD checks")
