param([Parameter(Mandatory=$true)][string]$Version)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) { throw "Inno Setup 6 was not found." }
& $iscc "/DAppVersion=$Version" (Join-Path $root "installer\LumaPresence.iss")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
