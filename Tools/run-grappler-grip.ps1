param([ValidateSet('Repair','Check')][string]$Mode='Check')
$ErrorActionPreference='Stop'
$gripRoot=Split-Path $PSScriptRoot -Parent
$gripStage=Join-Path $gripRoot '.utmp/grapple-thief-model-unity'
$gripReport=Join-Path $gripRoot 'Artifacts/GrappleThief/GripRepair'
New-Item -ItemType Directory -Force $gripReport | Out-Null
foreach($gripPath in @('Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab','Assets/_Project/Prefabs/Enemies/GrappleThiefVisual.prefab','Assets/_Project/Prefabs/Weapons/GrappleGun.prefab')) {
    Copy-Item -LiteralPath (Join-Path $gripRoot $gripPath) -Destination (Join-Path $gripStage $gripPath) -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/RepairGrapplerGrip.cs') -Destination (Join-Path $gripStage 'Assets/Editor/RepairGrapplerGrip.cs') -Force
$gripMethod=if($Mode -eq 'Repair') {'RepairGrapplerGrip.Run'} else {'RepairGrapplerGrip.Check'}
$gripArgs=@('-batchmode','-nographics','-projectPath',('"'+$gripStage+'"'),'-executeMethod',$gripMethod,'-logFile',('"'+(Join-Path $gripReport ($Mode+'.log'))+'"'))
$gripProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $gripArgs -WindowStyle Hidden -PassThru
if(-not $gripProcess.WaitForExit(180000)) {
    $gripProcess.Kill()
    throw "Headless Unity timed out. See $gripReport"
}
if($gripProcess.ExitCode -ne 0) { throw "Grip validation failed: $($gripProcess.ExitCode). See $gripReport" }
if($Mode -eq 'Repair') {
    foreach($gripPath in @('Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab','Assets/_Project/Prefabs/Enemies/GrappleThiefVisual.prefab')) {
        Copy-Item -LiteralPath (Join-Path $gripStage $gripPath) -Destination (Join-Path $gripRoot $gripPath) -Force
    }
}
Get-Content -LiteralPath (Join-Path $gripReport ($Mode+'.log')) | Select-String 'GRAPPLER_GRIP_PASS'
