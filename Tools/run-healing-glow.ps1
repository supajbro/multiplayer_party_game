param([string]$Method='Author',[string]$Pass='Pass01')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $root 'Temp/MediumCouchesAuthoring'
$env:HEALING_PASS=$Pass
$argsList=@('-batchmode','-projectPath',('"'+$stage+'"'),'-executeMethod',('HealingGlowAuthoring.'+$Method),'-logFile',('"'+(Join-Path $stage ('Logs/HealingGlow-'+$Pass+'.log'))+'"'))
$process=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $argsList -WindowStyle Hidden -PassThru
$process.WaitForExit()
Write-Output "Healing glow $Pass exit: $($process.ExitCode)"
exit $process.ExitCode
