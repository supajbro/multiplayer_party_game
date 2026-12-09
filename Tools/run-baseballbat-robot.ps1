$ErrorActionPreference = 'Stop'
$robotRoot = Split-Path $PSScriptRoot -Parent
$robotStage = Join-Path $robotRoot '.utmp/baseballbat-robot-unity'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorBaseballBatRobot.cs') -Destination (Join-Path $robotStage 'Assets/Editor/AuthorBaseballBatRobot.cs') -Force
$robotArgs = @('-batchmode', '-quit', '-projectPath', ('"' + $robotStage + '"'), '-executeMethod', 'AuthorBaseballBatRobot.Run', '-logFile', ('"' + $robotStage + '/Logs/Author.log"'))
$robotProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $robotArgs -WindowStyle Hidden -PassThru
$robotProcess.WaitForExit()
exit $robotProcess.ExitCode
