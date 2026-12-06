param([ValidateSet('Author','Prefab','Runtime','Validate')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorQueenslanderConcept.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorQueenslanderConcept.cs') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorDepot02Lighting.cs') -Destination (Join-Path $stage 'Assets/Editor/AuthorDepot02Lighting.cs') -Force
if($Mode -eq 'Prefab') {
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/QueenslanderConcept/QueenslanderConcept_Concept.fbx') -Destination (Join-Path $stage 'Assets/_Project/Models/Houses/SmallHouses/QueenslanderConcept/QueenslanderConcept_Concept.fbx') -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ArtSource/Houses/QueenslanderConcept/QLC_Atlas.png') -Destination (Join-Path $stage 'Assets/_Project/Art/Houses/QueenslanderConcept/QLC_Atlas.png') -Force
}
$method=switch($Mode){'Author'{'AuthorQueenslanderConcept.Run'}'Prefab'{'AuthorQueenslanderConcept.CapturePrefab'}'Runtime'{'AuthorDepot02Lighting.QueenslanderRuntime'}'Validate'{'AuthorQueenslanderConcept.Validate'}}
$batchArgs=@('-batchmode','-projectPath',('"'+$stage+'"'),'-executeMethod',$method,'-logFile',('"'+(Join-Path $stage "Logs/QueenslanderConcept$Mode.log")+'"'))
$batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $batchArgs -WindowStyle Hidden -PassThru
$batch.WaitForExit();Write-Output "Unity Queenslander $Mode exit code: $($batch.ExitCode)";exit $batch.ExitCode
