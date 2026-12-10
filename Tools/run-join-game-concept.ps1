param([ValidateSet('Author','Capture','Validate','Iterate')][string]$Mode='Capture',[string]$ReviewPass='Pass01')
$ErrorActionPreference='Stop'
$joinRoot=Split-Path $PSScriptRoot -Parent
$joinStage=Join-Path $joinRoot '.utmp/depot-menu-unity'
& 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_main_menu_pass5.py')
if($LASTEXITCODE -ne 0){throw 'Menu staging failed'}
foreach($joinTool in @('AuthorJoinGameConcept','ReviewJoinGameConcept')){
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('Unity/'+$joinTool+'.cs')) -Destination (Join-Path $joinStage ('Assets/Editor/'+$joinTool+'.cs')) -Force
}
$joinOutput=Join-Path $joinRoot ('Artifacts/UIReview/JoinGameImplementation/'+$ReviewPass)
New-Item -ItemType Directory -Path $joinOutput -Force | Out-Null
$joinMethod=if($Mode -in @('Author','Iterate')){'AuthorJoinGameConcept.Author'}else{'ReviewJoinGameConcept.Run'}
$joinLog=Join-Path $joinOutput ($Mode+'-'+[guid]::NewGuid().ToString('N')+'.log')
$joinArgs=@('-batchmode','-projectPath',('"'+$joinStage+'"'),'-executeMethod',$joinMethod,'--wheelie-validation','--review-output',('"'+$joinOutput+'"'),'-logFile',('"'+$joinLog+'"'))
if($Mode -eq 'Iterate'){$joinArgs+='--join-capture-after-author'}
if($Mode -in @('Validate','Iterate')){$joinArgs+='--join-full-validation'}
$joinProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $joinArgs -WindowStyle Hidden -PassThru
Write-Output "Join batch PID $($joinProcess.Id), log $joinLog"
$joinProcess.WaitForExit()
if($joinProcess.ExitCode -ne 0){throw "Join $Mode failed; inspect $joinLog"}
if($Mode -in @('Author','Iterate')){
    foreach($joinAsset in @('JoinScreen.prefab','DepotLobbyRow.prefab','DepotMenuUI.prefab')){
        $joinRelative='Assets/_Project/Prefabs/UI/DepotMenu/'+$joinAsset
        Copy-Item -LiteralPath (Join-Path $joinStage $joinRelative) -Destination (Join-Path $joinRoot $joinRelative) -Force
    }
}
Write-Output "Join $Mode passed: $joinOutput"
