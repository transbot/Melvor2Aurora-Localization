param([Parameter(Mandatory)][string]$ManagedDir)
$ErrorActionPreference = 'Stop'
$ManagedDir = (Resolve-Path -LiteralPath $ManagedDir).ProviderPath
if (![IO.File]::Exists((Join-Path $ManagedDir 'GamesByMalcs.Melvor2.dll'))) { throw 'Missing managed game files' }
[xml]$props = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Directory.Build.props'))
$version = $props.Project.PropertyGroup.Version.Trim()
$checks = Join-Path $PSScriptRoot 'tests'
python -B -X utf8 "$checks\check.py"
if ($LASTEXITCODE) { throw 'Source verification failed' }
python -B -X utf8 "$checks\release.py"
if ($LASTEXITCODE) { throw 'Release checks failed' }
. "$PSScriptRoot\installer\package.ps1"
$spec = @{
    Root = $PSScriptRoot
    Module = 'AuroraLanguages'
    Project = 'AuroraLanguages.Core'
    Properties = @("-p:Melvor2ManagedDir=$ManagedDir")
    ArchiveName = "Melvor2Aurora-Localization-$version-win64.zip"
    Cover = $true
    TestPackage = {
        param($folder,$zip)
        python -B -X utf8 "$checks\check.py" $folder $zip
        if ($LASTEXITCODE) { throw 'Archive verification failed' }
    }
}
New-AuroraPackage @spec
