# get-tailwind.ps1
# Downloads the Tailwind CSS standalone CLI (Windows x64) into this folder as tailwindcss.exe.
# Run from the repo root:
#   powershell -ExecutionPolicy Bypass -File tools\get-tailwind.ps1
# To pin a version instead of taking the latest:
#   powershell -ExecutionPolicy Bypass -File tools\get-tailwind.ps1 -Version v4.1.16
param([string]$Version = "latest")

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"   # the progress bar makes Windows PowerShell 5.1 downloads very slow
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$asset  = "tailwindcss-windows-x64.exe"
$target = Join-Path $PSScriptRoot "tailwindcss.exe"

if ($Version -eq "latest") {
    $url = "https://github.com/tailwindlabs/tailwindcss/releases/latest/download/$asset"
} else {
    $url = "https://github.com/tailwindlabs/tailwindcss/releases/download/$Version/$asset"
}

Write-Host "Downloading $url"
Invoke-WebRequest -Uri $url -OutFile $target -UseBasicParsing
Write-Host "Saved to $target"
& $target --help | Select-Object -First 3
