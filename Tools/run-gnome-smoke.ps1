param([ValidateSet('Author','Validate','Review')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$gnomeSmokeRoot=Split-Path $PSScriptRoot -Parent
$gnomeSmokeStage=Join-Path $gnomeSmokeRoot 'Artifacts/GnomeGameplay/BatchProject'
$gnomeSmokeFiles=@('Assets/_Project/Scripts/Gameplay/Gnomes/GnomeRunSmoke.cs','Assets/_Project/Scripts/Gameplay/Gnomes/AngryGnome.cs')
if($Mode -eq 'Author') {
    $gnomeSmokeFiles+=@('Assets/_Project/Prefabs/Enemies/Gnomes/AngryGnome.prefab','Assets/_Project/Prefabs/VFX/DragDustPuffs.mat','Assets/_Project/Shaders/DragDust.shader')
    # Reuse current Inspector tuning if explicitly authoring again later.
    foreach($gnomeSmokeExisting in @('Assets/_Project/Prefabs/VFX/GnomeRunSmoke.prefab','Assets/_Project/Prefabs/VFX/GnomeRunSmoke.mat')) {
        if(Test-Path -LiteralPath (Join-Path $gnomeSmokeRoot $gnomeSmokeExisting)) {$gnomeSmokeFiles+=$gnomeSmokeExisting}
    }
}
foreach($gnomeSmokeFile in $gnomeSmokeFiles) {
    $gnomeSmokeDestination=Join-Path $gnomeSmokeStage $gnomeSmokeFile
    New-Item -ItemType Directory -Path (Split-Path $gnomeSmokeDestination -Parent) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $gnomeSmokeRoot $gnomeSmokeFile) -Destination $gnomeSmokeDestination
    if(Test-Path -LiteralPath (Join-Path $gnomeSmokeRoot ($gnomeSmokeFile+'.meta'))) {
        Copy-Item -LiteralPath (Join-Path $gnomeSmokeRoot ($gnomeSmokeFile+'.meta')) -Destination ($gnomeSmokeDestination+'.meta')
    }
}
foreach($gnomeSmokeTool in @('AuthorGnomeRunSmoke','ValidateAngryGnomeSwarm','ReviewGnomeRunSmoke')) {
    $gnomeSmokeToolSource=Join-Path $PSScriptRoot ('Unity/'+$gnomeSmokeTool+'.cs')
    if(Test-Path -LiteralPath $gnomeSmokeToolSource) {Copy-Item -LiteralPath $gnomeSmokeToolSource -Destination (Join-Path $gnomeSmokeStage ('Assets/Editor/'+$gnomeSmokeTool+'.cs'))}
}
$gnomeSmokeMethod=switch($Mode){'Author' {'AuthorGnomeRunSmoke.Run'} 'Validate' {'ValidateAngryGnomeSwarm.Run'} 'Review' {'ReviewGnomeRunSmoke.Run'}}
$gnomeSmokeArgs=@('-batchmode','-projectPath',('"'+$gnomeSmokeStage+'"'),'-executeMethod',$gnomeSmokeMethod,'-logFile',('"'+(Join-Path $gnomeSmokeStage ('Logs/GnomeSmoke-'+$Mode+'.log'))+'"'))
if($Mode -ne 'Review'){$gnomeSmokeArgs+='-nographics'}
$gnomeSmokeProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $gnomeSmokeArgs -WindowStyle Hidden -PassThru
$gnomeSmokeProcess.WaitForExit()
Write-Output "$Mode exit code: $($gnomeSmokeProcess.ExitCode)"
if($gnomeSmokeProcess.ExitCode -ne 0){exit $gnomeSmokeProcess.ExitCode}
if($Mode -eq 'Author') {
    foreach($gnomeSmokeAsset in @('Assets/_Project/Prefabs/VFX/GnomeRunSmoke.prefab','Assets/_Project/Prefabs/VFX/GnomeRunSmoke.mat','Assets/_Project/Prefabs/Enemies/Gnomes/AngryGnome.prefab')) {
        Copy-Item -LiteralPath (Join-Path $gnomeSmokeStage $gnomeSmokeAsset) -Destination (Join-Path $gnomeSmokeRoot $gnomeSmokeAsset)
        if(!(Test-Path -LiteralPath (Join-Path $gnomeSmokeRoot ($gnomeSmokeAsset+'.meta')))) {
            Copy-Item -LiteralPath (Join-Path $gnomeSmokeStage ($gnomeSmokeAsset+'.meta')) -Destination (Join-Path $gnomeSmokeRoot ($gnomeSmokeAsset+'.meta'))
        }
    }
}
