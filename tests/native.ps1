# Run with PowerShell 7 against a self-contained, save-redirected offline build.
# 使用 PowerShell 7 和已隔离存档的自包含离线构建。不能传入正式游戏目录。
param(
    [Parameter(Mandatory)][string]$OfflineManaged,
    [Parameter(Mandatory)][string]$LocaleDir,
    [Parameter(Mandatory)][string]$Template
)
$ErrorActionPreference = 'Stop'
$base = Split-Path $PSScriptRoot
$gameDll = Join-Path $OfflineManaged 'GamesByMalcs.Melvor2.dll'
if (!(Test-Path -LiteralPath "$OfflineManaged\hostfxr.dll") -or
    ![Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $gameDll).Path)).Contains('AURORA_SAVE_QA') -or
    (Split-Path $Template -Leaf) -ne 'windows_release_x86_64.exe') { throw 'Offline fixture and Windows Godot .NET export template required.' }
$archives = @(Get-ChildItem -LiteralPath "$base\artifacts\release" -Filter '*.zip' -File)
if ($archives.Count -ne 1 -or $archives[0].Name -notlike '*-win64.zip') { throw 'Build one installer first.' }
$run = Join-Path "$base\artifacts" "native-$([guid]::NewGuid().ToString('N'))"
$dir = "$run\game"
$managed = "$dir\data_GamesByMalcs.Melvor2_windows_x86_64"
New-Item -ItemType Directory $managed,"$dir\Locale","$dir\.godot","$run\userdata","$run\saves" | Out-Null
Expand-Archive -LiteralPath $archives[0].FullName -DestinationPath "$run\package"
Copy-Item -LiteralPath $Template -Destination "$dir\Melvor2.exe"
Get-ChildItem -LiteralPath $OfflineManaged -File | Where-Object {
    $_.Name -notmatch 'Bootstrapper|steam_api|Steamworks' -and $_.Extension -in '.dll','.json'
} | Copy-Item -Destination $managed
foreach ($locale in 'en_GB','zh_CN','zh_TW') { Copy-Item -LiteralPath "$LocaleDir\$locale.po" -Destination "$dir\Locale" }
Set-Content "$dir\.godot\global_script_class_cache.cfg" 'list=[]'
@'
config_version=5
_custom_features="dotnet"
[application]
config/name="AuroraNativeSandbox011"
config/version="0.11.9"
config/subversion="alpha.7"
run/main_scene="res://check.tscn"
config/features=PackedStringArray("4.8","C#","GL Compatibility")
[dotnet]
project/assembly_name="GamesByMalcs.Melvor2"
[internationalization]
locale/translations=PackedStringArray("res://Locale/en_GB.po","res://Locale/zh_CN.po","res://Locale/zh_TW.po")
[rendering]
renderer/rendering_method="gl_compatibility"
'@ | Set-Content -LiteralPath "$dir\project.godot" -Encoding utf8NoBOM
@'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://check.gd" id="1"]
[node name="NativeCheck" type="Node"]
script = ExtResource("1")
'@ | Set-Content -LiteralPath "$dir\check.tscn" -Encoding utf8NoBOM
@'
extends Node
func _ready():
    var count = int(OS.get_environment("AURORA_EXPECTED"))
    for i in range(200):
        await get_tree().process_frame
        if i > 12 and TranslationServer.get_loaded_locales().size() == count:
            print("PASS native ", count, " ", TranslationServer.get_loaded_locales())
            get_tree().quit(0)
            return
    print("FAIL native ", TranslationServer.get_loaded_locales())
    get_tree().quit(1)
'@ | Set-Content -LiteralPath "$dir\check.gd" -Encoding utf8NoBOM
function Test-AuroraStartup([string]$Label, [int]$Count) {
    $info = [Diagnostics.ProcessStartInfo]::new("$dir\Melvor2.exe", '--headless --audio-driver Dummy --quit-after 600')
    $info.WorkingDirectory = $dir
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.Environment['APPDATA'] = "$run\userdata"
    $info.Environment['AURORA_SAVE_QA'] = "$run\saves"
    $info.Environment['AURORA_QA_RUN'] = $run
    $info.Environment['AURORA_EXPECTED'] = "$Count"
    $proc = [Diagnostics.Process]::Start($info)
    try {
        $out = $proc.StandardOutput.ReadToEndAsync()
        $err = $proc.StandardError.ReadToEndAsync()
        if (!$proc.WaitForExit(45000)) { $proc.Kill(); throw "Timeout: $Label" }
        $log = $out.Result + $err.Result
        Set-Content -LiteralPath "$run\$Label.log" -Value $log
        if ($proc.ExitCode -or !$log.Contains("PASS native $Count ") -or
            $log -match 'Fatal error|ERROR:|Skipping module|startup failed' -or
            ($Count -eq 13 -and ([regex]::Matches($log, 'Locale \w+ matched 11916/11916').Count -ne 10 -or
            !$log.Contains('[Aurora] Started AuroraLanguages')))) { throw "Failed: $run\$Label.log" }
        Write-Host "PASS $Label ($Count locales)"
    } finally { $proc.Dispose() }
}

Test-AuroraStartup 'stock' 3
& "$run\package\install.cmd" $dir
if ($LASTEXITCODE) { throw 'Install failed' }
Test-AuroraStartup 'installed' 13
& "$run\package\uninstall.cmd" $dir
if ($LASTEXITCODE) { throw 'Uninstall failed' }
Test-AuroraStartup 'restored' 3
Write-Host "Logs: $run"
