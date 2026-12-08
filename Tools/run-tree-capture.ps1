$ErrorActionPreference = 'Stop'
$captureStage = Join-Path $env:TEMP 'CouchGuysCatapultGameplay'
$captureArgs = @('-batchmode', '-projectPath', ('"' + $captureStage + '"'), '-executeMethod', 'CaptureSuburbTrees.Run', '-logFile', ('"' + $captureStage + '/Logs/TreeCapture.log"'))
$captureProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $captureArgs -WindowStyle Hidden -PassThru
$captureProcess.WaitForExit()
Write-Output "Capture exit code: $($captureProcess.ExitCode)"
if ($captureProcess.ExitCode -ne 0) { exit $captureProcess.ExitCode }
$destination = Join-Path $PSScriptRoot '../Logs/Suburbs_Woodland_Verge.png'
Copy-Item -LiteralPath (Join-Path $captureStage 'Logs/Suburbs_Woodland_Verge.png') -Destination $destination -Force
Copy-Item -LiteralPath (Join-Path $captureStage 'Logs/Suburbs_Woodland_Verge_Close.png') -Destination (Join-Path $PSScriptRoot '../Logs/Suburbs_Woodland_Verge_Close.png') -Force
Copy-Item -LiteralPath (Join-Path $captureStage 'Logs/SuburbsTreeValidation.txt') -Destination (Join-Path $PSScriptRoot '../Logs/SuburbsTreeValidation.txt') -Force
