$ErrorActionPreference = 'Stop'
$base = Split-Path $PSScriptRoot
$stage = Join-Path "$base\artifacts" "test modules $([guid]::NewGuid().ToString('N'))"
$package = "$stage\second"
$primary = "$base\dist"
$boot = 'Aurora.Bootstrapper'
New-Item -Type Directory $package | Out-Null
dotnet build "$PSScriptRoot\AuroraProbe.Core.csproj" -c Release -v:q
if ($LASTEXITCODE) { throw 'Could not build test module.' }
$probe = "$PSScriptRoot\bin\Release\net10.0\AuroraProbe.Core.dll"
Copy-Item "$primary\*.cmd", "$primary\manage.ps1", "$primary\*.Bootstrapper.dll", $probe $package
. "$PSScriptRoot\fixture.ps1"
Write-ProbeManifest $package
& dotnet $probe
if ($LASTEXITCODE) { throw 'Owner tests failed' }

function Assert-ModuleRun([string]$Dir, [int]$Expected) {
    $output = & dotnet $probe $Dir 2>&1
    if ($LASTEXITCODE -or @($output | Where-Object { $_ -eq 'PROBE activated' }).Count -ne $Expected -or
            ($output -match 'unexpected entry point|Unregistered|scan error')) {
        throw "Expected $Expected probe activation(s): $output"
    }
}
function Invoke-Package([string]$PackagePath, [string]$Action) {
    & "$PackagePath\$Action.cmd" $game
    if ($LASTEXITCODE) { throw "$Action failed for $PackagePath" }
}
foreach ($reverse in $false,$true) {
    $first,$next = if ($reverse) { $package,$primary } else { $primary,$package }
    $game = "$stage\Melvor 测试 $reverse"
    $data = "$game\data_GamesByMalcs.Melvor2_windows_x86_64"
    New-Item -Type Directory $data,"$game\mods\Unregistered" | Out-Null
    Set-Content "$game\Melvor2.exe" 'fixture'
    Set-Content "$data\GamesByMalcs.Melvor2.runtimeconfig.json" '{}'
    Set-Content "$data\GamesByMalcs.Melvor2.deps.json" '{"runtimeTarget":{"name":"test"},"targets":{"test":{}},"libraries":{}}'
    Copy-Item $probe "$game\mods\Unregistered\AuroraProbe.Core.dll"
    Invoke-Package $first install
    if (!(Test-Path "$data\$boot.dll")) { throw 'Missing shared bootstrapper' }
    $hash = (Get-FileHash "$data\$boot.dll").Hash
    $cfg = (Get-FileHash "$game\override.cfg").Hash
    Invoke-Package $next install
    Invoke-Package $first install
    Invoke-Package $next install
    if (!(Test-Path "$game\mods\AuroraLanguages\AuroraLanguages.Core.dll") -or
        !(Test-Path "$game\mods\AuroraProbe\AuroraProbe.Core.dll")) { throw 'Missing module' }
    Invoke-Package $first uninstall
    if ((Get-FileHash "$data\$boot.dll").Hash -ne $hash -or (Get-FileHash "$game\override.cfg").Hash -ne $cfg -or
        !(Test-Path "$game\data_Aurora.Bootstrapper_windows_x86_64")) { throw 'Removed the shared loader too early' }
    if ($reverse) {
        if (!(Test-Path "$game\mods\AuroraLanguages\AuroraLanguages.Core.dll")) { throw 'Missing localization' }
        if (Test-Path "$game\mods\AuroraProbe\AuroraProbe.Core.dll") { throw 'Probe still present' }
    } else {
        Assert-ModuleRun $data 1
        $installed = "$game\mods\AuroraProbe\AuroraProbe.Core.dll"
        Add-Content $installed 'changed'
        Assert-ModuleRun $data 0
        Copy-Item $probe $installed -Force
    }
    Invoke-Package $next uninstall
    if ((Test-Path "$game\override.cfg") -or (Test-Path "$data\$boot.*") -or
        (Test-Path "$game\data_Aurora.Bootstrapper_windows_x86_64") -or
        (Test-Path "$game\mods\aurora-v1.txt") -or
        (Get-FileHash "$game\mods\Unregistered\AuroraProbe.Core.dll").Hash -ne (Get-FileHash $probe).Hash) {
        throw 'Final uninstall did not restore the game'
    }
    Write-Host "PASS two independent packages, reverse=$reverse"
}
if ((Split-Path $stage) -ne "$base\artifacts" -or (Split-Path $stage -Leaf) -notmatch '^test modules [a-f0-9]{32}$') { throw 'Unsafe stage' }
Remove-Item -LiteralPath $stage -Recurse -Force
