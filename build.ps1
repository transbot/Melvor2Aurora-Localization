param([Parameter(Mandatory)][string]$ManagedDir)
$ErrorActionPreference = 'Stop'
$ManagedDir = (Resolve-Path -LiteralPath $ManagedDir).Path
if (!(Test-Path "$ManagedDir\GamesByMalcs.Melvor2.dll")) { throw 'Missing managed game files' }

[xml]$props = Get-Content "$PSScriptRoot\Directory.Build.props" -Raw
$version = $props.Project.PropertyGroup.Version.Trim()

$out = "$PSScriptRoot\dist"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -Type Directory $out -Force | Out-Null

foreach ($name in 'AuroraLanguages.Core', 'Aurora.Bootstrapper') {
    $source = "$PSScriptRoot\src\$name"
    dotnet build "$source\$name.csproj" -c Release "-p:Melvor2ManagedDir=$ManagedDir" -v:q
    if ($LASTEXITCODE) { throw "Build failed for $name" }
    Copy-Item "$source\bin\Release\net10.0\$name.dll" $out -Force
}

Copy-Item "$PSScriptRoot\LICENSE", "$PSScriptRoot\README.md", "$PSScriptRoot\README.zh-CN.md", "$PSScriptRoot\installer\manage.ps1", "$PSScriptRoot\installer\install.cmd", "$PSScriptRoot\installer\uninstall.cmd" $out -Force

New-Item -ItemType Directory "$out\media" -Force | Out-Null
Copy-Item "$PSScriptRoot\media\cover.png" "$out\media"
python -X utf8 "$PSScriptRoot\tests\release.py"
if ($LASTEXITCODE) { throw 'Release checks failed' }
python -X utf8 "$PSScriptRoot\tests\check.py" $out
if ($LASTEXITCODE) { throw 'Verification check failed' }

$releaseDir = "$PSScriptRoot\artifacts\release"
New-Item -Type Directory $releaseDir -Force | Out-Null

$winZip = "$releaseDir\Melvor2Aurora-Localization-$version-win64.zip"
if (Test-Path -LiteralPath $winZip) { Remove-Item -LiteralPath $winZip -Force }
Compress-Archive -Path "$out\*" -DestinationPath $winZip -CompressionLevel Optimal
python -X utf8 "$PSScriptRoot\tests\check.py" $out $winZip
if ($LASTEXITCODE) { throw 'Archive verification failed' }
Get-FileHash -LiteralPath $winZip -Algorithm SHA256
