param([Parameter(Mandatory)][string]$ManagedDir)
$ErrorActionPreference = 'Stop'
$ManagedDir = (Resolve-Path -LiteralPath $ManagedDir).Path
if (!(Test-Path "$ManagedDir\GamesByMalcs.Melvor2.dll")) { throw 'Missing managed game files' }

[xml]$props = Get-Content "$PSScriptRoot\Directory.Build.props" -Raw
$version = $props.Project.PropertyGroup.Version.Trim()

$out = "$PSScriptRoot\dist"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -Type Directory $out -Force | Out-Null

foreach ($part in 'Core', 'Bootstrapper', 'MMLAdapter') {
    $name = "AuroraLanguages.$part"
    $source = "$PSScriptRoot\src\$name"
    dotnet build "$source\$name.csproj" -c Release "-p:Melvor2ManagedDir=$ManagedDir" -v:q
    if ($LASTEXITCODE) { throw "Build failed for $part" }
    Copy-Item "$source\bin\Release\net10.0\$name.dll" $out -Force
}

Copy-Item "$PSScriptRoot\LICENSE", "$PSScriptRoot\README.md", "$PSScriptRoot\README.zh-CN.md", "$PSScriptRoot\installer\manage.ps1", "$PSScriptRoot\installer\install.cmd", "$PSScriptRoot\installer\uninstall.cmd" $out -Force

New-Item -ItemType Directory "$out\media" -Force | Out-Null
Copy-Item "$PSScriptRoot\media\cover.png" "$out\media"
python "$PSScriptRoot\tests\release.py"
if ($LASTEXITCODE) { throw 'Release checks failed' }
python "$PSScriptRoot\tests\check.py" $out
if ($LASTEXITCODE) { throw 'Verification check failed' }

$releaseDir = "$PSScriptRoot\artifacts\release"
New-Item -Type Directory $releaseDir -Force | Out-Null

$winZip = "$releaseDir\Melvor2Aurora-Localization-$version-win64.zip"
$mmlZip = "$releaseDir\Melvor2Aurora-Localization-$version-mml.zip"
$mmlStage = "$PSScriptRoot\artifacts\mml-stage"
if (Test-Path $mmlStage) { Remove-Item -Recurse -Force $mmlStage }
New-Item -Type Directory "$mmlStage\mods\AuroraLanguages" -Force | Out-Null
Copy-Item "$out\AuroraLanguages.Core.dll", "$out\AuroraLanguages.MMLAdapter.dll" "$mmlStage\mods\AuroraLanguages" -Force
Copy-Item "$out\LICENSE", "$out\README.md", "$out\README.zh-CN.md" $mmlStage -Force

Copy-Item "$out\media" $mmlStage -Recurse
if (Test-Path $winZip) { Remove-Item -Force $winZip }
if (Test-Path $mmlZip) { Remove-Item -Force $mmlZip }
Compress-Archive -Path "$out\*" -DestinationPath $winZip -CompressionLevel Optimal
Compress-Archive -Path "$mmlStage\*" -DestinationPath $mmlZip -CompressionLevel Optimal
Remove-Item -Recurse -Force $mmlStage

Write-Host "Packaged:"
Write-Host "  $winZip"
Write-Host "  $mmlZip"
