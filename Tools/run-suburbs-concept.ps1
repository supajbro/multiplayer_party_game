param([ValidateSet('Author','Refine','Capture','Validate')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$stagePath=Join-Path $projectRoot 'Temp/Depot02SurfaceConversion'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorSuburbsConcept.cs') -Destination (Join-Path $stagePath 'Assets/Editor/AuthorSuburbsConcept.cs') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/SuburbsCloudBake.shader') -Destination (Join-Path $stagePath 'Assets/Editor/SuburbsCloudBake.shader') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorDepot02Lighting.cs') -Destination (Join-Path $stagePath 'Assets/Editor/AuthorDepot02Lighting.cs') -Force
foreach($name in @('SuburbsMowedLawn.shader','SuburbsAsphalt.shader')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot "Assets/_Project/Shaders/$name") -Destination (Join-Path $stagePath "Assets/_Project/Shaders/$name") -Force
}
$method=switch($Mode){'Author'{'AuthorSuburbsConcept.Run'}'Refine'{'AuthorSuburbsConcept.Refine'}'Validate'{'AuthorSuburbsConcept.Validate'}default{'AuthorDepot02Lighting.ExteriorRuntime'}}
$methods=@($method)
if($Mode -eq 'Capture'){$methods+=@('AuthorSuburbsConcept.Validate')}
foreach($entry in $methods){
    $label=if($entry -eq 'AuthorSuburbsConcept.Validate'){'Validate'}else{$Mode}
    $args=@('-batchmode','-projectPath',('"'+$stagePath+'"'),'-executeMethod',$entry,'-logFile',('"'+(Join-Path $stagePath "Logs/SuburbsConcept$label.log")+'"'))
    $batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $args -WindowStyle Hidden -PassThru
    $batch.WaitForExit();Write-Output "Unity suburbs $label exit code: $($batch.ExitCode)"
    if($batch.ExitCode -ne 0){exit $batch.ExitCode}
}
exit 0
