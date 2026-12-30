param(
    [Parameter(Mandatory, Position = 0)][ValidateSet('install', 'uninstall')][string]$ActionName,
    [Parameter(Position = 1)][string]$GameDir = ''
)
$ErrorActionPreference = 'Stop'
# Shared installer/uninstaller for Melvor2Aurora-Localization. Compatible with Windows PowerShell 5.1+ and PowerShell 7+.
$AuroraAssembly = 'AuroraLanguages.Bootstrapper'
$AuroraUtf8 = [System.Text.UTF8Encoding]::new($false, $true)

function Get-AuroraRunningGamePaths {
    $running = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    Get-Process -Name "Melvor2*" -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            if ($_.MainModule -and $_.MainModule.FileName) {
                [void]$running.Add([System.IO.Path]::GetFullPath($_.MainModule.FileName))
            }
        } catch {
        }
    }
    return ,$running
}

function Assert-AuroraOrdinaryPath([string]$Path) {
    if (Test-Path -LiteralPath $Path) {
        $item = Get-Item -LiteralPath $Path -Force
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing to change linked path '$Path'."
        }
    }
}

function Test-AuroraJunction([string]$Path, [string]$Managed) {
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue
    if ($null -eq $item) { return $false }
    if ($item.LinkType -ne 'Junction' -or @($item.Target).Count -ne 1 -or
        [IO.Path]::GetFullPath([string]$item.Target).TrimEnd('\') -ine [IO.Path]::GetFullPath($Managed).TrimEnd('\')) {
        throw "Unrecognized bootstrapper directory or link '$Path'. No changes made to it."
    }
    return $true
}

function Get-AuroraOverride([string]$Path) {
    Assert-AuroraOrdinaryPath $Path
    $exists = Test-Path -LiteralPath $Path -PathType Leaf
    $text = ''
    if ($exists) {
        $text = $AuroraUtf8.GetString([IO.File]::ReadAllBytes($Path))
        if ($text.Contains([char]0)) { throw "Expected a UTF-8 file at '$Path'." }
    }
    $section = ''
    $loader = ''
    $settings = @()
    foreach ($line in ($text.TrimStart([char]0xfeff) -split '\r?\n')) {
        if ($line -match '^\s*\[([^\]]+)\]') { $section = $Matches[1].Trim(); continue }
        if (-not $section -and $line -match '^\s*dotnet/project/assembly_name\s*=') {
            throw "Review the root assembly setting in '$Path' before installing or uninstalling."
        }
        if ($section -eq 'dotnet' -and $line -match '^\s*project/assembly_name\s*=') {
            if ($line -notmatch '^\s*project/assembly_name\s*=\s*"?([^"\s;#]+)"?\s*(?:[;#].*)?$') {
                throw "Unexpected assembly setting at '$Path'."
            }
            $loader = $Matches[1]
            $settings += $loader
        }
    }
    if ($settings.Count -gt 1) { throw "Ambiguous assembly overrides at '$Path'." }
    return [PSCustomObject]@{ Path = $Path; Exists = $exists; Text = $text; Loader = $loader }
}

function Set-AuroraFileBytes([string]$Path, [byte[]]$Bytes) {
    Assert-AuroraOrdinaryPath $Path
    $temp = $Path + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllBytes($temp, $Bytes)
        if ([IO.File]::Exists($Path)) {
            [IO.File]::Replace($temp, $Path, $temp + '.previous')
            [IO.File]::Delete($temp + '.previous')
        }
        else { [IO.File]::Move($temp, $Path) }
    } finally {
        if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
    }
}

function Write-AuroraOverride($Config) {
    if ($Config.Loader -eq $AuroraAssembly) { return }
    if ($Config.Loader) { throw "Existing assembly '$($Config.Loader)' at '$($Config.Path)'." }
    $mode = if ($Config.Exists) { 'appended' } else { 'created' }
    $block = @(
        "; Aurora Languages ($mode)"
        '[dotnet]'
        'project/assembly_name="AuroraLanguages.Bootstrapper"'
        '; End Aurora Languages'
        ''
    ) -join [char]10
    $output = $Config.Text + [char]10 + $block
    Set-AuroraFileBytes $Config.Path ($AuroraUtf8.GetBytes($output))
}

function Remove-AuroraOverride($Config) {
    if ($Config.Loader -ne $AuroraAssembly) { return }
    $pattern = '\n; Aurora Languages \((created|appended)\)\r?\n\[dotnet\]\r?\nproject/assembly_name="AuroraLanguages\.Bootstrapper"\r?\n; End Aurora Languages(?:\r?\n|\z)'
    $owned = [regex]::Match($Config.Text, $pattern)
    if ($owned.Success) {
        $before = $Config.Text.Substring(0, $owned.Index)
        $after = $Config.Text.Substring($owned.Index + $owned.Length)
        foreach ($line in ($after -split '\r?\n')) {
            if ($line -match '^\s*(?:[;#]|$)') { continue }
            if ($line -notmatch '^\s*\[') { $after = "[dotnet]" + [char]10 + $after }
            break
        }
        if ($before.Length -and $after.Length -and $before -notmatch '[\r\n]\z' -and $after -notmatch '^[\r\n]') {
            $before += [char]10
        }
        $rest = $before + $after
        if ($owned.Groups[1].Value -eq 'created' -and $rest.Length -eq 0) {
            [IO.File]::Delete($Config.Path)
        } else {
            Set-AuroraFileBytes $Config.Path ($AuroraUtf8.GetBytes($rest))
        }
    } else { throw 'Unrecognized loader marker. No files removed.' }
}

function Get-AuroraStreamDigest([IO.Stream]$Reader) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($Reader)).Replace('-', '') }
    finally { $sha.Dispose() }
}

function Get-AuroraDigest([string]$File) {
    $stream = [IO.File]::OpenRead($File)
    try { return Get-AuroraStreamDigest $stream }
    finally { $stream.Dispose() }
}

function Invoke-AuroraFileChange([string[]]$SnapshotPaths, [scriptblock]$Action) {
    $original = @{}
    foreach ($file in $SnapshotPaths) {
        Assert-AuroraOrdinaryPath $file
        if ([IO.Directory]::Exists($file)) { throw "Expected a file at '$file'." }
        if ([IO.File]::Exists($file)) {
            $original[$file] = [IO.File]::ReadAllBytes($file)
        }
    }
    try {
        & $Action
    } catch {
        $cause = $_
        $failed = @()
        foreach ($file in $SnapshotPaths) {
            try {
                Assert-AuroraOrdinaryPath $file
                if ($original.ContainsKey($file)) {
                    $buffer = [IO.MemoryStream]::new($original[$file])
                    try { $hash = Get-AuroraStreamDigest $buffer } finally { $buffer.Dispose() }
                    if (-not [IO.File]::Exists($file) -or (Get-AuroraDigest $file) -ne $hash) {
                        Set-AuroraFileBytes $file $original[$file]
                    }
                } elseif ([IO.File]::Exists($file)) {
                    [IO.File]::Delete($file)
                }
            } catch { $failed += $file }
        }
        if ($failed.Count) { throw "Update failed ($cause). Could not restore: $($failed -join ', ')" }
        throw $cause
    }
}

function Find-AuroraSteamInstalls {
    $roots = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($regPath in @('HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam')) {
        if (Test-Path $regPath) {
            $prop = Get-ItemProperty -Path $regPath -ErrorAction SilentlyContinue
            foreach ($val in @($prop.SteamPath, $prop.InstallPath)) {
                if ($val -and (Test-Path -LiteralPath $val)) {
                    [void]$roots.Add(([IO.Path]::GetFullPath(($val -replace '/', '\'))))
                }
            }
        }
    }
    foreach ($drive in [IO.DriveInfo]::GetDrives()) {
        if ($drive.DriveType -ne [IO.DriveType]::Fixed) { continue }
        foreach ($rel in @('Program Files (x86)\Steam', 'Steam', 'SteamLibrary', 'Games\SteamLibrary')) {
            $cand = Join-Path $drive.Name $rel
            if (Test-Path -LiteralPath $cand) { [void]$roots.Add([IO.Path]::GetFullPath($cand)) }
        }
    }
    $libs = [System.Collections.Generic.HashSet[string]]::new($roots, [System.StringComparer]::OrdinalIgnoreCase)
    foreach ($steamRoot in @($roots)) {
        $vdf = Join-Path $steamRoot 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($line in [IO.File]::ReadAllLines($vdf)) {
                if ($line -match '"path"\s+"([^"]+)"') {
                    $libPath = ($Matches[1] -replace '\\\\', '\')
                    if (Test-Path -LiteralPath $libPath) { [void]$libs.Add([IO.Path]::GetFullPath($libPath)) }
                }
            }
        }
    }
    $found = @()
    $seenDirs = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($lib in $libs) {
        $common = if (Test-Path -LiteralPath (Join-Path $lib 'steamapps\common')) { Join-Path $lib 'steamapps\common' } else { Join-Path $lib 'common' }
        foreach ($edition in @('Melvor Idle 2', 'Melvor Idle 2 Playtest')) {
            $gamePath = Join-Path $common $edition
            if ((Test-Path -LiteralPath (Join-Path $gamePath 'Melvor2.exe')) -and
                (Test-Path -LiteralPath (Join-Path $gamePath 'data_GamesByMalcs.Melvor2_windows_x86_64')) -and
                $seenDirs.Add([IO.Path]::GetFullPath($gamePath))) {
                $found += [PSCustomObject]@{ Label = $edition; Path = [IO.Path]::GetFullPath($gamePath) }
            }
        }
    }
    return $found
}

function Invoke-AuroraTarget([string]$TargetDir) {
    $dir = (Resolve-Path -LiteralPath $TargetDir).ProviderPath.TrimEnd('\')
    $data = "$dir\data_GamesByMalcs.Melvor2_windows_x86_64"
    $mod = "$dir\mods\AuroraLanguages"
    $core = "$mod\AuroraLanguages.Core.dll"
    $adapter = "$mod\AuroraLanguages.MMLAdapter.dll"
    $boot = "$data\$AuroraAssembly.dll"
    $runtime = "$data\$AuroraAssembly.runtimeconfig.json"
    $deps = "$data\$AuroraAssembly.deps.json"
    $link = "$dir\data_AuroraLanguages.Bootstrapper_windows_x86_64"
    $receipt = "$mod\installed.txt"
    if (![IO.File]::Exists("$dir\Melvor2.exe") -or ![IO.Directory]::Exists($data)) { throw "Invalid game directory / 游戏目录无效: $dir" }
    if ((Get-AuroraRunningGamePaths).Contains("$dir\Melvor2.exe")) { throw "Close the game / 请先退出游戏 '$dir'." }
    foreach ($path in @($dir, $data, "$dir\mods", $mod, $receipt, $core, $adapter)) { Assert-AuroraOrdinaryPath $path }
    $config = Get-AuroraOverride "$dir\override.cfg"
    $own = !$config.Loader -or $config.Loader -eq $AuroraAssembly
    $mml = $config.Loader -eq 'MelvorModLoader'
    $sharedAurora = !$own -and ($config.Loader -match '^Aurora[A-Za-z0-9]+\.Bootstrapper$')
    if (!$own -and !$mml -and !$sharedAurora) { throw "Unsupported loader / 不支持的加载器: $($config.Loader)" }
    $mode = if ($own) { 'standalone' } else { $config.Loader }
    $files = @($core, $receipt)
    if ($mml) { $files += $adapter }
    $hasLink = $false
    if ($own) {
        $files += @($boot, $runtime, $deps, $config.Path)
        $hasLink = Test-AuroraJunction $link $data
    }
    if ([IO.File]::Exists($receipt)) {
        if ([IO.File]::ReadAllText($receipt) -ne $mode) { throw 'Loader changed. Restore the original loader before uninstalling.' }
    } elseif ($ActionName -eq 'uninstall') {
        Write-Host "Melvor2Aurora-Localization not installed / 未安装 '$dir'."
        return
    } elseif ([IO.File]::Exists($core) -or [IO.File]::Exists($adapter) -or
        ($own -and ($hasLink -or $config.Loader -or [IO.File]::Exists($boot) -or [IO.File]::Exists($runtime) -or [IO.File]::Exists($deps)))) {
        throw 'Refusing to replace files without an installation receipt.'
    }

    if ($ActionName -eq 'uninstall') {
        Invoke-AuroraFileChange $files {
            if ($own) { Remove-AuroraOverride $config }
            foreach ($file in $files) { if ($file -ne $config.Path) { [IO.File]::Delete($file) } }
            if ($own -and $hasLink) { [IO.Directory]::Delete($link) }
        }
        if ([IO.Directory]::Exists($mod) -and ![IO.Directory]::GetFileSystemEntries($mod).Length) { [IO.Directory]::Delete($mod) }
        Write-Host "Melvor2Aurora-Localization uninstalled / 卸载完成 '$dir'."
        return
    }

    if ($own) {
        $VanillaRuntimeCfg = "$data\GamesByMalcs.Melvor2.runtimeconfig.json"
        $VanillaDepsPath = "$data\GamesByMalcs.Melvor2.deps.json"
        $null = [IO.File]::ReadAllText($VanillaRuntimeCfg, $AuroraUtf8) | ConvertFrom-Json
        $DepsObj = [IO.File]::ReadAllText($VanillaDepsPath, $AuroraUtf8) | ConvertFrom-Json
        if (-not $DepsObj.runtimeTarget.name) { throw "Invalid runtime target in '$VanillaDepsPath'." }
        $TargetName = $DepsObj.runtimeTarget.name
        $TargetGraph = $DepsObj.targets.$TargetName
        $BootEntry = [PSCustomObject]@{
            dependencies = [PSCustomObject]@{
                "GamesByMalcs.Melvor2" = "1.0.0"
                "GodotSharp" = "4.8.0"
            }
            runtime = [PSCustomObject]@{
                "AuroraLanguages.Bootstrapper.dll" = [PSCustomObject]@{}
            }
        }
        $TargetGraph | Add-Member -NotePropertyName "AuroraLanguages.Bootstrapper/0.1.0" -NotePropertyValue $BootEntry -Force
        if ($DepsObj.PSObject.Properties["libraries"]) {
            $LibEntry = [PSCustomObject]@{
                type = "project"
                serviceable = $false
                sha512 = ""
            }
            $DepsObj.libraries | Add-Member -NotePropertyName "AuroraLanguages.Bootstrapper/0.1.0" -NotePropertyValue $LibEntry -Force
        }
        $depsBytes = $AuroraUtf8.GetBytes(($DepsObj | ConvertTo-Json -Depth 64))
    }
    [IO.Directory]::CreateDirectory($mod) | Out-Null
    Invoke-AuroraFileChange $files {
        Set-AuroraFileBytes $core ([IO.File]::ReadAllBytes("$PSScriptRoot\AuroraLanguages.Core.dll"))
        Set-AuroraFileBytes $receipt ($AuroraUtf8.GetBytes($mode))
        if ($mml) { Set-AuroraFileBytes $adapter ([IO.File]::ReadAllBytes("$PSScriptRoot\AuroraLanguages.MMLAdapter.dll")) }
        if ($own) {
            Set-AuroraFileBytes $boot ([IO.File]::ReadAllBytes("$PSScriptRoot\$AuroraAssembly.dll"))
            Set-AuroraFileBytes $runtime ([IO.File]::ReadAllBytes($VanillaRuntimeCfg))
            Set-AuroraFileBytes $deps $depsBytes
            Write-AuroraOverride $config
            if (!$hasLink) {
                $target = if ($PSVersionTable.PSVersion.Major -eq 5) { [Management.Automation.WildcardPattern]::Escape($data) } else { $data }
                New-Item -ItemType Junction -Path $link -Target $target | Out-Null
            }
        }
    }
    Write-Host "Melvor2Aurora-Localization installed / 安装完成 ($mode) -> $dir"
}

if (![string]::IsNullOrWhiteSpace($GameDir)) {
    Invoke-AuroraTarget $GameDir
    exit 0
}

Write-Host "========================================================"
Write-Host " Melvor2Aurora-Localization / 多语言与简洁提示 ($ActionName)"
Write-Host "========================================================"
$detected = @(Find-AuroraSteamInstalls)
$targets = @()
if ($detected.Count -gt 0) {
    Write-Host "Detected installations / 检测到的游戏目录"
    for ($i = 0; $i -lt $detected.Count; $i++) {
        Write-Host ("  [{0}] {1} - {2}" -f ($i + 1), $detected[$i].Label, $detected[$i].Path)
    }
    if ($detected.Count -gt 1) {
        Write-Host "  [A] All installations / 全部安装目录"
    }
    Write-Host "  [M] Enter folder manually / 手动输入目录"
    Write-Host "  [Q] Cancel / 取消"
    $defaultHint = if ($detected.Count -eq 1) { '1' } else { 'Q' }
    $choice = (Read-Host "Select target / 请选择目录 [$defaultHint]").Trim()
    if ([string]::IsNullOrEmpty($choice)) { $choice = $defaultHint }
    if ($choice -match '^[Qq]$') { Write-Host "Cancelled / 已取消"; exit 0 }
    elseif ($choice -match '^[Aa]$' -and $detected.Count -gt 1) {
        $targets = $detected | ForEach-Object { $_.Path }
    }
    elseif ($choice -match '^[Mm]$') {
        $manual = (Read-Host 'Game folder / 请输入包含 Melvor2.exe 的目录').Trim().Trim('"')
        if ([string]::IsNullOrWhiteSpace($manual)) { throw 'No directory specified.' }
        $targets = @($manual)
    }
    elseif ($choice -match '^\d+$' -and [int]$choice -ge 1 -and [int]$choice -le $detected.Count) {
        $targets = @($detected[[int]$choice - 1].Path)
    }
    else {
        throw "Invalid selection: '$choice'"
    }
} else {
    Write-Host "Steam game not found / 未找到游戏，请手动指定目录"
    $manual = (Read-Host 'Game folder / 请输入包含 Melvor2.exe 的目录').Trim().Trim('"')
    if ([string]::IsNullOrWhiteSpace($manual)) { throw 'No directory specified.' }
    $targets = @($manual)
}

foreach ($t in $targets) {
    Invoke-AuroraTarget $t
}
