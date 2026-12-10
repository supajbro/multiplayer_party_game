param([ValidateSet('Author','Capture','Iterate')][string]$Mode='Capture',[string]$ReviewPass='Pass01',[switch]$RefreshPortraits)
$ErrorActionPreference='Stop'
$characterRoot=Split-Path $PSScriptRoot -Parent
$characterStage=Join-Path $characterRoot '.utmp/depot-menu-unity'
& 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_main_menu_pass5.py')
if($LASTEXITCODE -ne 0){throw 'Menu staging failed'}
foreach($characterTool in @('AuthorCharacterSelection','ReviewCharacterSelection')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('Unity/'+$characterTool+'.cs')) -Destination (Join-Path $characterStage ('Assets/Editor/'+$characterTool+'.cs')) -Force}
$characterOutput=Join-Path $characterRoot ('Artifacts/UIReview/CharacterSelectionImplementation/'+$ReviewPass)
New-Item -ItemType Directory -Path $characterOutput -Force | Out-Null
$characterMethod=if($Mode -eq 'Capture'){'ReviewCharacterSelection.Run'}else{'AuthorCharacterSelection.Author'}
$characterLog=Join-Path $characterOutput ($Mode+'-'+[guid]::NewGuid().ToString('N')+'.log')
$characterArgs=@('-batchmode','-projectPath',('"'+$characterStage+'"'),'-executeMethod',$characterMethod,'--wheelie-validation','--review-output',('"'+$characterOutput+'"'),'-logFile',('"'+$characterLog+'"'))
if($Mode -eq 'Iterate'){$characterArgs+='--character-capture-after-author'}
if($RefreshPortraits){$characterArgs+='--refresh-character-portraits'}
$characterProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $characterArgs -WindowStyle Hidden -PassThru
Write-Output "Character batch PID $($characterProcess.Id), log $characterLog"
$characterProcess.WaitForExit()
if($characterProcess.ExitCode -ne 0){throw "Character $Mode failed; inspect $characterLog"}
if($Mode -ne 'Capture'){
    foreach($characterAsset in @('CustomiseScreen.prefab','DepotMenuUI.prefab')){Copy-Item -LiteralPath (Join-Path $characterStage ('Assets/_Project/Prefabs/UI/DepotMenu/'+$characterAsset)) -Destination (Join-Path $characterRoot ('Assets/_Project/Prefabs/UI/DepotMenu/'+$characterAsset)) -Force}
    $characterArt='Assets/_Project/Art/UI/CharacterSelection'
    Copy-Item -LiteralPath (Join-Path $characterStage ($characterArt+'.meta')) -Destination (Join-Path $characterRoot ($characterArt+'.meta')) -Force
    New-Item -ItemType Directory -Path (Join-Path $characterRoot $characterArt) -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $characterStage $characterArt) -File | ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $characterRoot $characterArt) -Force}
}
Write-Output "Character $Mode passed: $characterOutput"
