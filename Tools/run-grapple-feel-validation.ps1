$ErrorActionPreference = 'Stop'
$grappleRoot = Split-Path $PSScriptRoot -Parent
$grapplePython = Join-Path $env:LOCALAPPDATA 'Programs/Python/Python313/python.exe'
& $grapplePython (Join-Path $PSScriptRoot 'stage_grapple_feel_validation.py')
if ($LASTEXITCODE -ne 0) { throw 'Grapple feel staging failed' }
$grappleStage = Join-Path $grappleRoot '.utmp/grapple-feel-validation'
$grappleArgs = @('-batchmode', '-force-d3d11', '-projectPath', ('"' + $grappleStage + '"'),
    '-executeMethod', 'ValidateGrappleFeel.Run', '-logFile', ('"' + (Join-Path $grappleStage 'Logs/GrappleFeel.log') + '"'))
$grappleProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $grappleArgs -WindowStyle Hidden -PassThru
Write-Output "Grapple feel batch PID $($grappleProcess.Id)"
$grappleProcess.WaitForExit()
Get-Content (Join-Path $grappleRoot 'Artifacts/GrappleFeel/Validation.txt') -ErrorAction SilentlyContinue
if ($grappleProcess.ExitCode -ne 0) { throw 'Grapple feel validation failed; see .utmp/grapple-feel-validation/Logs/GrappleFeel.log' }
