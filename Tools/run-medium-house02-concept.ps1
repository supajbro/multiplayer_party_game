param([ValidateSet('Author','Prefab','Runtime','Validate')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorMediumHouse02Concept.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorMediumHouse02Concept.cs') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorDepot02Lighting.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorDepot02Lighting.cs') -Force
if($Mode -eq 'Prefab') {
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/MediumHouse02Concept/MediumHouse02Concept_Concept.fbx') -Destination (Join-Path $stage 'Assets/_Project/Models/Houses/MediumHouses/MediumHouse02Concept/MediumHouse02Concept_Concept.fbx') -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/MediumHouse02Concept/MH2C_Atlas.png') -Destination (Join-Path $stage 'Assets/_Project/Art/Houses/MediumHouse02Concept/MH2C_Atlas.png') -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/MediumHouse02Concept/MH2C_Emission.png') -Destination (Join-Path $stage 'Assets/_Project/Art/Houses/MediumHouse02Concept/MH2C_Emission.png') -Force
}
$method=switch($Mode){'Author'{'AuthorMediumHouse02Concept.Run'}'Prefab'{'AuthorMediumHouse02Concept.CapturePrefab'}'Runtime'{'AuthorDepot02Lighting.MediumHouse02ConceptRuntime'}'Validate'{'AuthorMediumHouse02Concept.Validate'}}
$batchArgs=@('-batchmode','-projectPath',('"'+$stage+'"'),'-executeMethod',$method,'-logFile',('"'+(Join-Path $stage "Logs/MediumHouse02Concept$Mode.log")+'"'))
$batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $batchArgs -WindowStyle Hidden -PassThru
$batch.WaitForExit();Write-Output "Unity medium medium_house_02 $Mode exit code: $($batch.ExitCode)";exit $batch.ExitCode
