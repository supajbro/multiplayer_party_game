param([ValidateSet('Author','Capture','Validate')][string]$Mode='Capture',[string]$ReviewPass='Pass01')
$ErrorActionPreference='Stop'
$menuRoot=Split-Path $PSScriptRoot -Parent
$menuStage=Join-Path $menuRoot '.utmp/depot-menu-unity'
& 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_main_menu_pass5.py')
if($LASTEXITCODE -ne 0) { throw 'Menu staging failed' }
$menuOutput=Join-Path $menuRoot ('Artifacts/UIReview/MainMenuPass5/'+$ReviewPass)
New-Item -ItemType Directory -Path $menuOutput -Force | Out-Null
$menuMethod=switch($Mode){'Author'{'RefineMainMenuPass5.Author'}'Validate'{'ReviewMainMenuPass5.Validate'}default{'ReviewMainMenuPass5.Run'}}
$menuArgs=@('-batchmode','-projectPath',('"'+$menuStage+'"'),'-executeMethod',$menuMethod,'--wheelie-validation','--review-output',('"'+$menuOutput+'"'),'-logFile',('"'+$menuOutput+'/'+$Mode+'.log"'))
$menuProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $menuArgs -WindowStyle Hidden -PassThru
$menuProcess.WaitForExit()
if($menuProcess.ExitCode -ne 0) { throw "Menu $Mode failed with exit $($menuProcess.ExitCode); inspect $menuOutput" }
if($Mode -eq 'Author') {
    foreach($menuAsset in @('Assets/_Project/Prefabs/UI/DepotMenu/HomeScreen.prefab','Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab','Assets/_Project/Prefabs/UI/DepotMenu/PartyLobbyStage.prefab','Assets/_Project/Art/UI/PartyLobby/HomePlayerRing.mat','Assets/_Project/Art/UI/PartyLobby/HomePlayerRing.mat.meta')) {
        Copy-Item -LiteralPath (Join-Path $menuStage $menuAsset) -Destination (Join-Path $menuRoot $menuAsset) -Force
    }
}
Write-Output "Menu $Mode passed: $menuOutput"
