# Publishes the Blazor app with AOT compilation (much faster simulation than `dotnet run`) and serves it.
# Needs the wasm-tools workload: either installed system-wide or in a local SDK at %LOCALAPPDATA%\sw-dotnet\sdk
# (set up with: dotnet-install.ps1 -Version 9.0.320 -InstallDir <that folder>; dotnet workload install wasm-tools).
param(
    [int]$Port = 5000,
    [switch]$Rebuild,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$localSdk = Join-Path $env:LOCALAPPDATA 'sw-dotnet\sdk'
$output = Join-Path $env:LOCALAPPDATA 'sw-dotnet\publish-latest'

if (Test-Path (Join-Path $localSdk 'dotnet.exe')) {
    $env:DOTNET_ROOT = $localSdk
    $env:PATH = "$localSdk;$env:PATH"
}

$url = "http://localhost:$Port"

# Already running: just open it.
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    Write-Host "Already running at $url"
    Start-Process $url
    return
}

# Publish on the first run or when asked; later runs reuse the previous build.
if (-not $SkipPublish -and ($Rebuild -or -not (Test-Path (Join-Path $output 'wwwroot\index.html')))) {
    dotnet publish (Join-Path $root 'src\SantaWorkshop.Web') -c Release -o $output
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
}

Write-Host "Serving $url  (Ctrl+C to stop)"
Start-Job { Start-Sleep 2; Start-Process $using:url } | Out-Null
python -m http.server $Port --bind 127.0.0.1 --directory (Join-Path $output 'wwwroot')
