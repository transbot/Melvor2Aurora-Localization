$ErrorActionPreference = 'Stop'
$base = Split-Path $PSScriptRoot
foreach ($mode in 'MelvorModLoader', 'foreign', 'AuroraCompanion.Bootstrapper', 'Aurora.Bootstrapper', 'standalone') {
    $root = "$base\artifacts\install-test-$mode-$([guid]::NewGuid().ToString('N'))"
    $data = "$root\data_GamesByMalcs.Melvor2_windows_x86_64"
    New-Item -Type Directory $data, "$root\mods\SampleMod", "$root\saves" | Out-Null
    foreach ($name in 'Melvor2.exe', 'mods\SampleMod\keep.dll', 'saves\save.sav') {
        Set-Content "$root\$name" 'sentinel'
    }
    Set-Content "$data\GamesByMalcs.Melvor2.runtimeconfig.json" '{}'
    Set-Content "$data\GamesByMalcs.Melvor2.deps.json" '{"runtimeTarget":{"name":"test"},"targets":{"test":{}},"libraries":{}}'
    $cfg = "$root\override.cfg"
    Set-Content $cfg "[display]`nother=12" -Encoding ascii
    if ($mode -ne 'standalone') {
        Add-Content $cfg "[dotnet]`nproject/assembly_name=`"$mode`"" -Encoding ascii
    }
    function Snapshot {
        (Get-ChildItem $root -File -Recurse | Sort-Object FullName | ForEach-Object { "$($_.Name) $((Get-FileHash $_.FullName).Hash)" }) -join ','
    }
    $before = Snapshot
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & "$base\dist\install.cmd" "$root" 2> "$base\artifacts\$mode-stderr.log"
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $prevEap
    if ($mode -ne 'standalone') {
        if (!$exitCode -or (Snapshot) -ne $before) { throw "unexpected changes under $mode" }
        Remove-Item -Recurse -Force $root
        Remove-Item -Force "$base\artifacts\$mode-stderr.log" -ErrorAction SilentlyContinue
        Write-Host "PASS $mode refused with no changes"
        continue
    }
    if ($exitCode -or !(Test-Path "$root\mods\AuroraLanguages\AuroraLanguages.Core.dll")) { throw "install failed ($mode)" }
    if (!(Test-Path "$data\Aurora.Bootstrapper.dll") -or
        !(Test-Path "$root\mods\aurora-v1.txt") -or
        @(Get-ChildItem "$root\mods\AuroraLanguages" -File -Filter '*.dll').Count -ne 1) { throw 'invalid Aurora payload' }
    # A running installation in another directory must not block this one.
    $other = [Threading.Mutex]::new($true, 'Local\Melvor2AuroraInstallerV1')
    try {
        & "$base\dist\install.cmd" "$root"
        if ($LASTEXITCODE) { throw "another game folder blocked this installation" }
    } finally { $other.ReleaseMutex(); $other.Dispose() }
    $key = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($root.ToUpperInvariant())))
    $same = [Threading.Mutex]::new($true, "Local\Melvor2AuroraInstallerV1-$key")
    try {
        & "$base\dist\uninstall.cmd" "$root" 2> "$base\artifacts\$mode-stderr.log"
        if (!$LASTEXITCODE -or !(Test-Path "$root\mods\AuroraLanguages\AuroraLanguages.Core.dll")) { throw 'same-folder lock ignored' }
    } finally { $same.ReleaseMutex(); $same.Dispose() }
    & "$base\dist\uninstall.cmd" "$root"
    if ($LASTEXITCODE -or (Snapshot) -ne $before -or (Test-Path "$root\data_Aurora.Bootstrapper_windows_x86_64")) { throw "restore $mode" }
    Remove-Item -Recurse -Force $root
    Remove-Item -Force "$base\artifacts\$mode-stderr.log" -ErrorAction SilentlyContinue
    Write-Host "PASS $mode"
}
