# Verify v0.1.1 / 核验 v0.1.1

[Published source / 发布源码](https://github.com/transbot/Melvor2Aurora-Localization/tree/v0.1.1) · [GitHub release / 发布记录](https://github.com/transbot/Melvor2Aurora-Localization/releases/tag/v0.1.1) · [Nexus Mods #147](https://www.nexusmods.com/melvoridle2/mods/147)

## English

The Windows ZIP contains two managed DLLs, two CMD entry points, one PowerShell script, two guides, a cover and a license. Use this optional check to rebuild and compare all nine files without running the installer. The ZIP container can differ between builds because it records file times.

The published code is at **4ce80e8**. The DLLs were compiled before that commit, so their informational versions include the previous commit **e4ab718**. The working copy used Windows line endings, including in embedded translations. A normal checkout uses LF for those files. The commands below keep the source at the published tag and restore only those build inputs in a new temporary clone. The parent commit supplies a version string only.

Use Windows x64, Git, PowerShell 7.2 or later, Python 3 and the original .NET SDK 11.0.100 targeting net10.0. Use your own Melvor Idle 2 0.11.9-alpha.7 assemblies. Start with a temporary directory outside folders named `bin`, `obj`, `dist` or `artifacts` because the checks in this historical tag also inspect parent folders. This restriction is fixed on the main branch. Delete the temporary review directory after inspection if you wish.

## 简体中文

Windows 安装包内有两个托管 DLL、两个 CMD 入口、一个 PowerShell 脚本、两份指南、封面和许可证。下面的可选步骤从源码重建并逐一比对这九个文件，不会运行安装程序。ZIP 会记录文件时间，所以重新打包后，外层压缩包的摘要可能变化。

发布源码对应 **4ce80e8**。两个 DLL 在提交前编译，版本信息里记录了前一次提交 **e4ab718**。构建时使用 Windows 换行，嵌入 DLL 的翻译资源也是如此。常规检出时这些文件使用 LF。下面的命令在新的临时目录检出发布标签，仅还原换行和版本信息。前一次提交只用于提供版本字符串。

精确复现需要 Windows x64、Git、PowerShell 7.2 或更新版本、Python 3、原构建使用的 .NET SDK 11.0.100（目标框架 net10.0），以及本机《梅尔沃放置 2》0.11.9-alpha.7 的程序集。旧标签的校验脚本会检查上级目录名，因此临时目录的路径中请避开 `bin`、`obj`、`dist` 和 `artifacts`。主分支已修复这一问题。核验完毕后可自行删除临时副本。

## PowerShell

```powershell
# Run in a fresh PowerShell 7 session. Edit the first two paths.
# 在新开的 PowerShell 7 窗口中运行。请先修改前两行路径。
$managed = 'C:\Games\Melvor Idle 2\data_GamesByMalcs.Melvor2_windows_x86_64'
$zip = 'C:\Downloads\Melvor2Aurora-Localization-0.1.1-win64.zip'
$ErrorActionPreference = 'Stop'
$expected = 'B8EFCF3B5F2734D0C0AE34BED8AEC474D4BF66C417DC57ACF66AEC5C9C14E1DE'
$zip = (Resolve-Path -LiteralPath $zip).Path
$managed = (Resolve-Path -LiteralPath $managed).Path
if ((Get-FileHash -LiteralPath $zip).Hash -ne $expected) { throw 'Unexpected ZIP' }
$work = Join-Path ([IO.Path]::GetTempPath()) ('aurora-review-' + [guid]::NewGuid())
git clone --depth 2 --branch v0.1.1 --single-branch https://github.com/transbot/Melvor2Aurora-Localization.git $work
if ($LASTEXITCODE) { throw 'Clone failed' }
$oldRevision = $env:SourceRevisionId
Push-Location -LiteralPath $work
try {
    if ((git rev-parse HEAD) -ne '4ce80e8251475fb2efc98ff6c1295bc470438510') {
        throw 'Unexpected tag'
    }
    $parent = git rev-parse 'HEAD^'
    if ($parent -ne 'e4ab718bf23f7562f7f26ae98c143be6433ad3fc') {
        throw 'Unexpected parent'
    }
    foreach ($rel in (git ls-files -- 'README*.md' 'installer/manage.ps1' 'src')) {
        $path = Join-Path $work $rel
        $text = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($path))
        [IO.File]::WriteAllBytes($path, [Text.Encoding]::UTF8.GetBytes($text.ReplaceLineEndings([Environment]::NewLine)))
    }
    $env:SourceRevisionId = $parent
    pwsh -NoProfile -File .\build.ps1 -ManagedDir $managed
    if ($LASTEXITCODE) { throw 'Build failed' }

    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $files = @($archive.Entries | Where-Object Name)
        $built = @(Get-ChildItem -LiteralPath .\dist -File -Recurse)
        if ($files.Count -ne 9 -or $built.Count -ne 9) { throw 'Unexpected file count' }
        foreach ($file in $built) {
            $rel = [IO.Path]::GetRelativePath("$work\dist", $file.FullName).Replace('\', '/')
            $entry = $archive.GetEntry($rel)
            if (!$entry) { throw "Missing $rel" }
            $stream = $entry.Open()
            try { $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
            finally { $stream.Dispose() }
            if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne $hash) { throw "Mismatch $rel" }
            "PASS $rel $hash"
        }
    } finally { $archive.Dispose() }
} finally {
    $env:SourceRevisionId = $oldRevision
    Pop-Location
    "Review directory / 核验目录 $work"
}
```
