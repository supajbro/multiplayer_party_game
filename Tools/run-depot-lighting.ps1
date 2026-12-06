param([ValidateSet('Inspect','Author','Bake','Review','Runtime','ExteriorRuntime','Validate')][string]$Mode='Inspect')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stagePath=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
$editorPath='C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe'
# Only clean up our own abandoned batch instance; leave interactive Editors alone.
foreach($process in Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'") {
    if($process.CommandLine -like '*-batchmode*' -and $process.CommandLine -like '*Depot02SurfaceConversion*') {
        Stop-Process -Id $process.ProcessId -Force
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorDepot02Lighting.cs') -Destination (Join-Path $stagePath 'Assets/Editor/AuthorDepot02Lighting.cs') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'ProjectSettings/GraphicsSettings.asset') -Destination (Join-Path $stagePath 'ProjectSettings/GraphicsSettings.asset') -Force
foreach($name in @('DepotBakedLighting.cs','DepotBakedLighting.cs.meta')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot "Assets/_Project/Scripts/Gameplay/Depot/$name") -Destination (Join-Path $stagePath "Assets/_Project/Scripts/Gameplay/Depot/$name") -Force
}
$arguments=@('-batchmode','-projectPath',('"'+$stagePath+'"'),'-executeMethod',"AuthorDepot02Lighting.$Mode",'-logFile',('"'+(Join-Path $stagePath "Logs/Lighting$Mode.log")+'"'))
$batch=Start-Process -FilePath $editorPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
$batch.WaitForExit()
Write-Output "Unity $Mode exit code: $($batch.ExitCode)"
exit $batch.ExitCode
