param([ValidateSet('Author','Prefab','Runtime','Validate')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorMediumHouse01Concept.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorMediumHouse01Concept.cs') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorDepot02Lighting.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorDepot02Lighting.cs') -Force
if($Mode -eq 'Prefab') {
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/MediumHouse01Concept/MediumHouse01Concept_Concept.fbx') -Destination (Join-Path $stage 'Assets/_Project/Models/Houses/MediumHouses/MediumHouse01Concept/MediumHouse01Concept_Concept.fbx') -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/MediumHouse01Concept/MH1C_Atlas.png') -Destination (Join-Path $stage 'Assets/_Project/Art/Houses/MediumHouse01Concept/MH1C_Atlas.png') -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/MediumHouse01Concept/MH1C_Emission.png') -Destination (Join-Path $stage 'Assets/_Project/Art/Houses/MediumHouse01Concept/MH1C_Emission.png') -Force
}
$method=switch($Mode){'Author'{'AuthorMediumHouse01Concept.Run'}'Prefab'{'AuthorMediumHouse01Concept.CapturePrefab'}'Runtime'{'AuthorDepot02Lighting.MediumHouse01ConceptRuntime'}'Validate'{'AuthorMediumHouse01Concept.Validate'}}
$batchArgs=@('-batchmode','-projectPath',('"'+$stage+'"'),'-executeMethod',$method,'-logFile',('"'+(Join-Path $stage "Logs/MediumHouse01Concept$Mode.log")+'"'))
$batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $batchArgs -WindowStyle Hidden -PassThru
$batch.WaitForExit();Write-Output "Unity medium House_01 $Mode exit code: $($batch.ExitCode)";exit $batch.ExitCode
