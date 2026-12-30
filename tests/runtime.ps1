# PowerShell 7. Exercise real, isolated installer processes and the managed loader.
param([Parameter(Mandatory)][string]$ManagedDir)
$ErrorActionPreference = 'Stop'
$base = Split-Path $PSScriptRoot
$work = Join-Path "$base\artifacts" "runtime-$([guid]::NewGuid().ToString('N'))"
$boot = 'Aurora.Bootstrapper.dll'
$primary = "$base\dist"
$package = "$work\package"
$game = "$work\game"
$data = "$game\data_GamesByMalcs.Melvor2_windows_x86_64"
$registry = "$game\mods\aurora-v1.txt"
New-Item -ItemType Directory -Path $package,$data | Out-Null
Set-Content "$game\Melvor2.exe" 'fixture'
Set-Content "$data\GamesByMalcs.Melvor2.runtimeconfig.json" '{}'
Set-Content "$data\GamesByMalcs.Melvor2.deps.json" '{"runtimeTarget":{"name":"test"},"targets":{"test":{}},"libraries":{}}'
dotnet build "$PSScriptRoot\AuroraProbe.Core.csproj" -c Release -v:q
if ($LASTEXITCODE) { throw 'Probe build failed' }
$probe = "$PSScriptRoot\bin\Release\net10.0\AuroraProbe.Core.dll"
Copy-Item "$primary\*.cmd", "$primary\manage.ps1", "$primary\$boot", $probe $package
. "$PSScriptRoot\fixture.ps1"
Write-ProbeManifest $package
dotnet $probe $primary $ManagedDir
if ($LASTEXITCODE) { throw 'Incorrect game entry signature' }
$failures = [Collections.Generic.List[string]]::new()
function Confirm-Test([bool]$Result,[string]$Name) {
    if (!$Result) { $failures.Add($Name); Write-Host "FAIL $Name" } else { Write-Host "PASS $Name" }
}
function Invoke-Install([string]$Action='install') {
    $output = & "$package\$Action.cmd" "$game" 2>&1
    if ($LASTEXITCODE) { throw "$Action failed: $output" }
}
function Get-Snapshot {
    (Get-ChildItem $game -File -Recurse | Sort-Object FullName | ForEach-Object {
        "$($_.FullName) $((Get-FileHash -LiteralPath $_.FullName).Hash)"
    }) -join ','
}
function Confirm-Refusal([string]$Name) {
    $prior = Get-Snapshot
    $output = & "$package\install.cmd" "$game" 2>&1
    $result = $LASTEXITCODE
    Confirm-Test ($result -ne 0 -and (Get-Snapshot) -eq $prior) $Name
}
function Get-Activations {
    $output = & dotnet $probe $data 2>&1
    if ($LASTEXITCODE) { throw "Loader failed: $output" }
    return @($output | Where-Object { $_ -eq 'PROBE activated' }).Count
}
$override = "$game\override.cfg"
Set-Content $override '[display]' -NoNewline -Encoding utf8
$before = Get-Snapshot
$hold = [IO.File]::Open($override,'Open','Read','Read')
try { Confirm-Refusal 'late failure restores file contents' } finally { $hold.Dispose() }
Confirm-Test (!(Test-Path "$game\mods") -and !(Test-Path "$game\data_Aurora.Bootstrapper_windows_x86_64")) 'rollback leaves no created folders'
Invoke-Install
Confirm-Test ((Get-Activations) -eq 1) 'valid probe exactly once'
$link = "$game\data_Aurora.Bootstrapper_windows_x86_64"
[IO.File]::Delete("$data\$boot")
[IO.File]::Delete("$data\Aurora.Bootstrapper.deps.json")
[IO.Directory]::Delete($link)
Invoke-Install
Confirm-Test ((Get-Activations) -eq 1 -and (Test-Path "$data\Aurora.Bootstrapper.deps.json") -and
              (Test-Path $link)) 'repair registered files after game update'
[IO.Directory]::Delete($link)
[IO.File]::Delete("$data\$boot")
Invoke-Install uninstall
Confirm-Test ((Get-Snapshot) -eq $before) 'clean uninstall without startup files'
Invoke-Install
$records = [IO.File]::ReadAllText($registry)
$entry = @($records -split '\n' | Where-Object { $_ -match '^AuroraProbe=' })[0]
$bad = [ordered]@{
    duplicate = $records + $entry + [char]10
    unknown = $records + 'invalid'
    absent = $entry
    digest = ($records -replace 'Aurora\.Bootstrapper=[A-F0-9]{64}', ('Aurora.Bootstrapper=' + '0'*64))
    collision = $records + $entry.Replace('Probe','probe')
}
foreach ($test in $bad.Keys) {
    [IO.File]::WriteAllText($registry,$bad[$test])
    Confirm-Test ((Get-Activations) -eq 0) "reject $test before starting any module"
}
[IO.File]::WriteAllText($registry,$records)
Add-Content "$package\$boot" 'different content'
Confirm-Refusal 'tampered runtime package'
Write-ProbeManifest $package
Confirm-Refusal 'refuse different bytes at same runtime version'
Copy-Item "$primary\$boot" "$package\$boot" -Force
Write-ProbeManifest $package
Add-Content "$package\AuroraProbe.Core.dll" 'changed'
Confirm-Refusal 'tampered module package'
Copy-Item $probe "$package\AuroraProbe.Core.dll" -Force
Set-Content "$package\payload.json" '{}'
Confirm-Refusal 'incomplete payload record'
Write-ProbeManifest $package
$valid = [IO.File]::ReadAllText($override)
[IO.File]::WriteAllText($override,$valid.Replace('; Aurora Modules (appended)','; changed'))
Confirm-Refusal 'unknown override ownership'
[IO.File]::WriteAllText($override,$valid)
$project = "$base\src\Aurora.Bootstrapper\Aurora.Bootstrapper.csproj"
foreach ($version in '1.8.0','1.1.0','2.0.0') {
    $output = "$work\v$version"
    dotnet build $project -c Release -v:q "-p:Melvor2ManagedDir=$ManagedDir" "-p:Version=$version" -o $output
    if ($LASTEXITCODE) { throw "Build failed $version" }
    Copy-Item "$output\$boot" "$package\$boot" -Force
    Write-ProbeManifest $package
    if ($version -eq '2.0.0') { Confirm-Refusal 'unsupported runtime major version'; continue }
    Invoke-Install
    Confirm-Test ((Get-FileHash "$data\$boot").Hash -eq (Get-FileHash "$work\v1.8.0\$boot").Hash -and
                  (Get-Activations) -eq 1) "newest supported runtime retained after $version"
}
Invoke-Install uninstall
Confirm-Test ((Get-Snapshot) -eq $before) 'last uninstall restores initial files'
if ($failures.Count) { throw "Failed: $($failures -join ', ')" }
if ((Split-Path $work) -ne "$base\artifacts" -or (Split-Path $work -Leaf) -notmatch '^runtime-[a-f0-9]{32}$') { throw 'Unsafe stage' }
Remove-Item -LiteralPath $work -Recurse -Force
