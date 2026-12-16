$ErrorActionPreference='Stop'
$tankRoot=Split-Path $PSScriptRoot -Parent
& 'C:/Users/Jaden/AppData/Local/Programs/Python/Python313/python.exe' (Join-Path $PSScriptRoot 'stage_rocket_tank.py')
if($LASTEXITCODE -ne 0){throw 'Tank staging failed'}
$tankStage=Join-Path $tankRoot 'Artifacts/RocketThiefTank/BatchProject'
$tankArgs=@('-batchmode','-force-d3d11','-projectPath',('"'+$tankStage+'"'),'-executeMethod','IntegrateRocketThiefTank.Run','-logFile',('"'+$tankStage+'/Logs/Author.log"'))
$tankProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $tankArgs -WindowStyle Hidden -PassThru
Write-Output "Tank batch PID $($tankProcess.Id)"
$tankProcess.WaitForExit()
if($tankProcess.ExitCode -ne 0){throw "Tank integration failed: $tankStage/Logs/Author.log"}
Get-Content "$tankStage/Logs/RocketTankIntegration.txt"
