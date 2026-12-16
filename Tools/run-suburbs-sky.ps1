param([string]$Method='ValidateSuburbsSky.Run')
$ErrorActionPreference='Stop'
$skyRoot=Split-Path $PSScriptRoot -Parent
& 'C:/Users/Jaden/AppData/Local/Programs/Python/Python313/python.exe' (Join-Path $PSScriptRoot 'stage_suburbs_sky.py')
if($LASTEXITCODE -ne 0){throw 'Skybox staging failed'}
$skyStage=Join-Path $skyRoot 'Artifacts/SuburbsSkybox/BatchProject'
$skyArgs=@('-batchmode','-force-d3d11','-licensingIpc','LicenseClient-Jaden-6000.3.11','-projectPath',('"'+$skyStage+'"'),'-executeMethod',$Method,'-logFile',('"'+$skyStage+'/Logs/Skybox.log"'))
$skyProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $skyArgs -WindowStyle Hidden -PassThru
Write-Output "Skybox headless batch PID $($skyProcess.Id)"
$skyProcess.WaitForExit()
if($skyProcess.ExitCode -ne 0){throw "Skybox validation failed: $skyStage/Logs/Skybox.log"}
$skyOutput=Join-Path $skyRoot 'Artifacts/SuburbsSkybox/SoftCumulus'
New-Item -ItemType Directory -Path $skyOutput -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $skyStage 'Logs') -File | Where-Object { $_.Extension -in '.png','.txt','.json' } | Copy-Item -Destination $skyOutput -Force
Write-Output 'Skybox renders and validation copied to Artifacts/SuburbsSkybox/SoftCumulus.'
