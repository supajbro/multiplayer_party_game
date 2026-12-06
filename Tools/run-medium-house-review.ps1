$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorDepot02Lighting.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorDepot02Lighting.cs') -Force
$batchArgs=@('-batchmode','-projectPath',('"'+$stage+'"'),'-executeMethod','AuthorDepot02Lighting.MediumHouseReviewRuntime','-logFile',('"'+(Join-Path $stage 'Logs/MediumHouse01Review.log')+'"'))
$batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $batchArgs -WindowStyle Hidden -PassThru
$batch.WaitForExit();Write-Output "Medium house runtime review exit code: $($batch.ExitCode)";exit $batch.ExitCode
