$ErrorActionPreference = 'Stop'
$sledRoot = Split-Path $PSScriptRoot -Parent
$sledStage = Join-Path $sledRoot '.utmp/rocket-launch-validation'
$sledOutput = Join-Path $sledRoot 'Artifacts/Validation/SledRiding'
if (Test-Path (Join-Path $sledStage 'Temp/UnityLockfile')) {
    throw 'The isolated validation project is already in use.'
}
& py (Join-Path $PSScriptRoot 'stage_rocket_launch_validation.py')
if ($LASTEXITCODE -ne 0) { throw 'Sled riding validation staging failed.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/ValidateSledRiding.cs') -Destination (Join-Path $sledStage 'Assets/Editor/ValidateSledRiding.cs') -Force
New-Item -ItemType Directory -Path $sledOutput -Force | Out-Null
$sledArgs = @('-batchmode', '-nographics', '-projectPath', ('"' + $sledStage + '"'),
    '-executeMethod', 'ValidateSledRiding.Run', '-logFile', ('"' + $sledOutput + '/Unity.log"'))
$sledProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $sledArgs -WindowStyle Hidden -PassThru
Write-Output "Sled riding validation batch PID $($sledProcess.Id)"
$sledProcess.WaitForExit()
$sledReport = Join-Path $sledStage 'Logs/SledRiding.txt'
if (Test-Path $sledReport) {
    Copy-Item -LiteralPath $sledReport -Destination (Join-Path $sledOutput 'Results.txt') -Force
    Get-Content -LiteralPath $sledReport
}
if ($sledProcess.ExitCode -ne 0) { throw "Sled riding validation failed: $sledOutput/Unity.log" }
