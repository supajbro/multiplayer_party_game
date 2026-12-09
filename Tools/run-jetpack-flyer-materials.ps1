$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$reviewStage = Join-Path $projectRoot '.utmp/jetpack-flyer-unity'
$reviewArgs = @('-batchmode', '-quit', '-projectPath', ('"' + $reviewStage + '"'), '-executeMethod', 'ReviewJetpackFlyerMaterials.Run', '-logFile', ('"' + $reviewStage + '/Logs/JetpackMaterials.log"'))
$reviewProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $reviewArgs -WindowStyle Hidden -PassThru
$reviewProcess.WaitForExit()
exit $reviewProcess.ExitCode
