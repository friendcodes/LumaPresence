param([Parameter(Mandatory=$true)][string]$Version)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force $dist | Out-Null
$target = Join-Path $dist "LumaPresence-v$Version-portable.zip"
if (Test-Path $target) { Remove-Item $target -Force }
Compress-Archive -Path (Join-Path $root "build\*") -DestinationPath $target -CompressionLevel Optimal
