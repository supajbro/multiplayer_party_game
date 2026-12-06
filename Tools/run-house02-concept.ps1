param([ValidateSet('Author','Repair','Prefab','Runtime','Validate')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorHouse02Concept.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorHouse02Concept.cs') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorDepot02Lighting.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorDepot02Lighting.cs') -Force
if($Mode -eq 'Prefab') {
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/House02Concept/House02_Concept.fbx') -Destination (Join-Path $stage 'Assets/_Project/Models/Houses/SmallHouses/House02Concept/House02_Concept.fbx') -Force
    foreach($name in @('H02C_Siding','H02C_RoofTiles','H02C_WindowReflection')) {
        Copy-Item -LiteralPath (Join-Path $projectRoot "ArtSource/Houses/House02Concept/$name.png") -Destination (Join-Path $stage "Assets/_Project/Art/Houses/House02Concept/$name.png") -Force
    }
}
$method=switch($Mode){'Author'{'AuthorHouse02Concept.Run'}'Repair'{'AuthorHouse02Concept.RepairImportTransform'}'Prefab'{'AuthorHouse02Concept.CapturePrefab'}'Runtime'{'AuthorDepot02Lighting.House02Runtime'}'Validate'{'AuthorHouse02Concept.Validate'}}
$args=@('-batchmode','-projectPath',('"'+$stage+'"'),'-executeMethod',$method,'-logFile',('"'+(Join-Path $stage "Logs/House02Concept$Mode.log")+'"'))
$batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $args -WindowStyle Hidden -PassThru
$batch.WaitForExit();Write-Output "Unity House02 $Mode exit code: $($batch.ExitCode)";exit $batch.ExitCode
