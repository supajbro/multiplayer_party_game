$ErrorActionPreference='Stop'
$rocketRoot=Split-Path $PSScriptRoot -Parent
& py (Join-Path $PSScriptRoot 'stage_rocket_launch_validation.py')
if($LASTEXITCODE -ne 0){throw 'Rocket launch validation staging failed'}
$rocketStage=Join-Path $rocketRoot '.utmp/rocket-launch-validation'
$rocketLog=Join-Path $rocketStage 'Logs/RocketLaunch.log'
$rocketArgs=@('-batchmode','-nographics','-projectPath',('"'+$rocketStage+'"'),'-executeMethod','ValidateRocketLaunch.Run','-logFile',('"'+$rocketLog+'"'))
$rocketProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $rocketArgs -WindowStyle Hidden -PassThru
Write-Output "Rocket launch batch PID $($rocketProcess.Id), log $rocketLog"
$rocketProcess.WaitForExit()
Get-Content (Join-Path $rocketStage 'Logs/RocketLaunch.txt') -ErrorAction SilentlyContinue
if($rocketProcess.ExitCode -ne 0){throw "Rocket validation failed: $rocketLog"}
