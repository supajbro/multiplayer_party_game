param([int]$Pass=1,[ValidateSet('Build','Capture','Runtime')][string]$Mode='Build')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stagePath=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
[IO.File]::WriteAllText((Join-Path $stagePath 'recycling-pass.txt'),[string]$Pass)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/RecyclingSignCraft.cs') -Destination (Join-Path $stagePath 'Assets/Editor/RecyclingSignCraft.cs') -Force
$arguments=@('-batchmode','-projectPath',('"'+$stagePath+'"'),'-executeMethod',"RecyclingSignCraft.$Mode",'-logFile',('"'+(Join-Path $stagePath "Logs/RecyclingCraftPass$Pass.log")+'"'))
$batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $arguments -WindowStyle Hidden -PassThru
$batch.WaitForExit()
Write-Output "Unity sign pass $Pass exit: $($batch.ExitCode)"
exit $batch.ExitCode
