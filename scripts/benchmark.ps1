param([string]$Executable="$PSScriptRoot\..\build\LumaPresence.exe",[int]$Seconds=60,[switch]$Launch)
$ErrorActionPreference='Stop'
if($Launch){if(-not(Test-Path $Executable)){throw "Build first: $Executable not found."};$process=Start-Process $Executable -PassThru;Start-Sleep 5}else{$process=Get-Process LumaPresence -ErrorAction Stop|Select-Object -First 1}
$startCpu=$process.TotalProcessorTime.TotalSeconds;$start=Get-Date;$working=@()
for($i=0;$i-lt $Seconds;$i++){Start-Sleep 1;$process.Refresh();$working+=$process.WorkingSet64}
$elapsed=((Get-Date)-$start).TotalSeconds;$cpuSeconds=$process.TotalProcessorTime.TotalSeconds-$startCpu
$result=[ordered]@{version=$process.MainModule.FileVersionInfo.FileVersion;sample_seconds=[math]::Round($elapsed,1);logical_processors=[Environment]::ProcessorCount;average_cpu_percent=[math]::Round(($cpuSeconds/($elapsed*[Environment]::ProcessorCount))*100,3);average_working_set_mb=[math]::Round((($working|Measure-Object -Average).Average/1MB),2);peak_working_set_mb=[math]::Round((($working|Measure-Object -Maximum).Maximum/1MB),2);measured_at_utc=(Get-Date).ToUniversalTime().ToString('o')}
$result|ConvertTo-Json|Tee-Object -FilePath "$PSScriptRoot\benchmark-result.json"
if($Launch-and-not $process.HasExited){$process.CloseMainWindow()|Out-Null}
