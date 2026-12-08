$ErrorActionPreference='Stop'
$rewardRoot=Split-Path $PSScriptRoot -Parent
$rewardStage=Join-Path $rewardRoot 'Temp/RailgunGameplay'
$rewardArgs=@('-batchmode','-nographics','-projectPath',('"'+$rewardStage+'"'),'-executeMethod','ValidateGnomeRewards.Run','-logFile',('"'+(Join-Path $rewardStage 'Logs/GnomeRewards.log')+'"'))
$rewardProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $rewardArgs -WindowStyle Hidden -PassThru
$rewardProcess.WaitForExit();Write-Output "Gnome reward checks exit: $($rewardProcess.ExitCode)";exit $rewardProcess.ExitCode
