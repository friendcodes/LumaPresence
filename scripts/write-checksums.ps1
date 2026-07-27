$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Get-ChildItem (Join-Path $root "dist") -File | Where-Object { $_.Extension -ne ".sha256" } | ForEach-Object {
  $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
  "$hash  $($_.Name)" | Set-Content ($_.FullName + ".sha256") -Encoding ascii
}
