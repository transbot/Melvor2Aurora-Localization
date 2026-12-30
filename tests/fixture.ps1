function Write-ProbeManifest([string]$Folder) {
    $boot = "$Folder\Aurora.Bootstrapper.dll"
    $payload = [ordered]@{
        module = 'AuroraProbe'
        version = [Reflection.AssemblyName]::GetAssemblyName($boot).Version.ToString()
        runtime = (Get-FileHash -LiteralPath $boot).Hash
        core = (Get-FileHash -LiteralPath "$Folder\AuroraProbe.Core.dll").Hash
    }
    [IO.File]::WriteAllText("$Folder\payload.json", ($payload | ConvertTo-Json -Compress) + [char]10, [Text.UTF8Encoding]::new($false))
}
