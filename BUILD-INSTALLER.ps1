$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
& .\BUILD.bat
if ($LASTEXITCODE -ne 0) { throw "Application build failed." }
$iscc = @("$env:ProgramFiles(x86)\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Host "Install Inno Setup 6, then rerun this script."; Start-Process "https://jrsoftware.org/isdl.php"; exit 1 }
& $iscc "installer\LumaPresence.iss"
if ($LASTEXITCODE -ne 0) { throw "Installer build failed." }
Write-Host "Installer created in installer-output." -ForegroundColor Green
