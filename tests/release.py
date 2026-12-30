from pathlib import Path
root=Path(__file__).resolve().parents[1]
for action in ("install","uninstall"):
    cmd=(root/"installer"/(action+".cmd")).read_text()
    assert "goto" in cmd.lower() and 'set "EXIT_CODE=%ERRORLEVEL%"' in cmd, "interactive exit code expanded before PowerShell returns"
script=(root/"installer/manage.ps1").read_text(encoding="utf-8-sig")
assert "else { 'Q' }" in script, "empty input must not change all installations"
assert "请选择目录" in script and "Select target" in script
for name in ["README.md","README.zh-CN.md"]:
    text=(root/name).read_text()
    assert "多语言" in text and "Localization" in text and "100%" not in text
print("PASS bilingual release documentation and interactive CMD checks")
