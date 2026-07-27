$ErrorActionPreference = 'Stop'
$exe = Resolve-Path 'LumaPresence/bin/Release/LumaPresence.exe'
$dll = Resolve-Path 'LumaPresence/bin/Release/DiscordRPC.dll'
if ((Get-Item $exe).Length -lt 20KB) { throw 'LumaPresence.exe is unexpectedly small.' }
if ((Get-Item $dll).Length -lt 20KB) { throw 'DiscordRPC.dll is unexpectedly small.' }
$assembly = [Reflection.AssemblyName]::GetAssemblyName($exe)
if ($assembly.Version.Major -lt 2) { throw "Unexpected assembly version: $($assembly.Version)" }
[xml]$config = Get-Content 'LumaPresence/bin/Release/LumaPresence.exe.config'
if (-not $config.configuration.startup.supportedRuntime) { throw 'Runtime configuration is missing.' }
$updateConfig = 'LumaPresence/bin/Release/update-config.json'
if (-not (Test-Path $updateConfig)) { throw 'Update configuration is missing.' }
Get-Content $updateConfig -Raw | ConvertFrom-Json | Out-Null
Write-Host "Verified $($assembly.Name) $($assembly.Version); executable, dependency and runtime config are present."
