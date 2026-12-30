$ErrorActionPreference = 'Stop'
$base = Split-Path $PSScriptRoot
foreach ($mode in 'standalone', 'AuroraCompanion.Bootstrapper', 'MelvorModLoader', 'foreign') {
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
    if ($mode -eq 'foreign') {
        if (!$exitCode -or (Snapshot) -ne $before) { throw 'foreign loader overwritten' }
        Remove-Item -Recurse -Force $root
        Remove-Item -Force "$base\artifacts\$mode-stderr.log" -ErrorAction SilentlyContinue
        Write-Host 'PASS foreign loader refused'
        continue
    }
    if ($exitCode -or !(Test-Path "$root\mods\AuroraLanguages\AuroraLanguages.Core.dll")) { throw "install failed ($mode)" }
    if ((Test-Path "$root\mods\AuroraLanguages\AuroraLanguages.MMLAdapter.dll") -ne ($mode -eq 'MelvorModLoader')) { throw "adapter mode ($mode)" }
    & "$base\dist\install.cmd" "$root"
    if ($LASTEXITCODE) { throw "repeat install ($mode)" }
    & "$base\dist\uninstall.cmd" "$root"
    if ($LASTEXITCODE -or (Snapshot) -ne $before -or (Test-Path "$root\data_AuroraLanguages.Bootstrapper_windows_x86_64")) { throw "restore $mode" }
    Remove-Item -Recurse -Force $root
    Remove-Item -Force "$base\artifacts\$mode-stderr.log" -ErrorAction SilentlyContinue
    Write-Host "PASS $mode"
}
