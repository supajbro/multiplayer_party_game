$ErrorActionPreference='Stop'
$captureRoot=Split-Path $PSScriptRoot -Parent
$captureStage=Join-Path $captureRoot 'Temp/RailgunGameplay'
$captureArgs=@('-batchmode','-projectPath',('"'+$captureStage+'"'),'-executeMethod','CaptureTruckUI.Run','-screen-width','1920','-screen-height','1080','-logFile',('"'+$captureRoot+'/Artifacts/TruckUICurrent/Unity.log"'))
$captureProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $captureArgs -WindowStyle Hidden -PassThru
$captureProcess.WaitForExit()
exit $captureProcess.ExitCode
