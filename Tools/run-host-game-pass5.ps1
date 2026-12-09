param([ValidateSet('Author','Capture','Validate')][string]$Mode='Capture',[string]$ReviewPass='Pass01')
$ErrorActionPreference='Stop'
$hostRoot=Split-Path $PSScriptRoot -Parent
$hostStage=Join-Path $hostRoot '.utmp/depot-menu-unity'
& 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_main_menu_pass5.py')
if($LASTEXITCODE -ne 0){throw 'Menu staging failed'}
foreach($hostTool in @('RefineHostGamePass5','ReviewHostGamePass5')) {
    $hostSource=Join-Path $PSScriptRoot ('Unity/'+$hostTool+'.cs')
    if(Test-Path -LiteralPath $hostSource){Copy-Item -LiteralPath $hostSource -Destination (Join-Path $hostStage ('Assets/Editor/'+$hostTool+'.cs')) -Force}
}
$hostOutput=Join-Path $hostRoot ('Artifacts/UIReview/HostGamePass5/'+$ReviewPass)
New-Item -ItemType Directory -Path $hostOutput -Force | Out-Null
$hostMethod=switch($Mode){'Author'{'RefineHostGamePass5.Author'}'Validate'{'ReviewHostGamePass5.Validate'}default{'ReviewHostGamePass5.Run'}}
$hostLog=Join-Path $hostOutput ($Mode+'-'+[guid]::NewGuid().ToString('N')+'.log')
$hostArgs=@('-batchmode','-projectPath',('"'+$hostStage+'"'),'-executeMethod',$hostMethod,'--wheelie-validation','--review-output',('"'+$hostOutput+'"'),'-logFile',('"'+$hostLog+'"'))
$hostProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $hostArgs -WindowStyle Hidden -PassThru
Write-Output "Host batch PID $($hostProcess.Id), log $hostLog"
$hostProcess.WaitForExit()
if(Test-Path -LiteralPath $hostLog){Copy-Item -LiteralPath $hostLog -Destination (Join-Path $hostOutput ($Mode+'.log')) -Force}
if($hostProcess.ExitCode -ne 0){throw "Host $Mode failed; inspect $hostLog"}
if($Mode -eq 'Author'){
    foreach($hostAsset in @('Assets/_Project/Prefabs/UI/DepotMenu/HostScreen.prefab','Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab')){
        Copy-Item -LiteralPath (Join-Path $hostStage $hostAsset) -Destination (Join-Path $hostRoot $hostAsset) -Force
    }
}
Write-Output "Host $Mode passed: $hostOutput"
