param([ValidateSet('Author','Capture','Validate','JoinCapture')][string]$Mode='Capture',[string]$ReviewPass='Pass01')
$ErrorActionPreference='Stop'
$crewRoot=Split-Path $PSScriptRoot -Parent
$crewStage=Join-Path $crewRoot '.utmp/depot-menu-unity'
& 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_main_menu_pass5.py')
if($LASTEXITCODE -ne 0){throw 'Menu staging failed'}
foreach($crewTool in @('AuthorCrewLobbyConcept','ReviewCrewLobbyConcept')) {
    $crewSource=Join-Path $PSScriptRoot ('Unity/'+$crewTool+'.cs')
    if(Test-Path -LiteralPath $crewSource){Copy-Item -LiteralPath $crewSource -Destination (Join-Path $crewStage ('Assets/Editor/'+$crewTool+'.cs')) -Force}
}
$crewOutput=Join-Path $crewRoot ('Artifacts/UIReview/CrewLobbyImplementation/'+$ReviewPass)
if($Mode -eq 'JoinCapture'){$crewOutput=Join-Path $crewRoot 'Artifacts/UIReview/JoinGameCurrent'}
New-Item -ItemType Directory -Path $crewOutput -Force | Out-Null
$crewMethod=if($Mode -eq 'Author'){'AuthorCrewLobbyConcept.Author'}else{'ReviewCrewLobbyConcept.Run'}
if($Mode -eq 'JoinCapture'){$crewMethod='ReviewCrewLobbyConcept.RunJoin'}
$crewLog=Join-Path $crewOutput ($Mode+'-'+[guid]::NewGuid().ToString('N')+'.log')
$crewArgs=@('-batchmode','-projectPath',('"'+$crewStage+'"'),'-executeMethod',$crewMethod,'--wheelie-validation','--review-output',('"'+$crewOutput+'"'),'-logFile',('"'+$crewLog+'"'))
if($Mode -eq 'Validate'){$crewArgs+='--crew-full-validation'}
$crewProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $crewArgs -WindowStyle Hidden -PassThru
Write-Output "Crew batch PID $($crewProcess.Id), log $crewLog"
$crewProcess.WaitForExit()
if($crewProcess.ExitCode -ne 0){throw "Crew $Mode failed; inspect $crewLog"}
if($Mode -eq 'Author'){
    foreach($crewAsset in @('CrewLobbyScreen.prefab','DepotMenuUI.prefab','PartyLobbyStage.prefab')){
        $crewRelative='Assets/_Project/Prefabs/UI/DepotMenu/'+$crewAsset
        Copy-Item -LiteralPath (Join-Path $crewStage $crewRelative) -Destination (Join-Path $crewRoot $crewRelative) -Force
    }
}
Write-Output "Crew $Mode passed: $crewOutput"
