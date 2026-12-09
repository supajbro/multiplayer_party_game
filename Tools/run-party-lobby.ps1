param([ValidateSet('Author','Capture','Validate','BackdropAuthor')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$partyRoot=Split-Path $PSScriptRoot -Parent
$partyStage=Join-Path $partyRoot '.utmp/depot-menu-unity'
foreach($partyScript in @('UI/DepotMenuController.cs','UI/PartyLobbyView.cs','UI/PartyLobbyStage.cs','UI/MenuBackdrop.cs','Networking/LobbyCrewMember.cs','Networking/SteamLobbyController.cs','Editor/DepotMenuAuthoring.cs')) {
    $partyRelative='Assets/_Project/Scripts/'+$partyScript
    Copy-Item -LiteralPath (Join-Path $partyRoot $partyRelative) -Destination (Join-Path $partyStage $partyRelative) -Force
    Copy-Item -LiteralPath (Join-Path $partyRoot ($partyRelative+'.meta')) -Destination (Join-Path $partyStage ($partyRelative+'.meta')) -Force
}
foreach($partyShaderFile in @('MenuDeliveryBackdrop.shader','MenuDeliveryBackdrop.shader.meta')) {
    Copy-Item -LiteralPath (Join-Path $partyRoot ('Assets/_Project/Shaders/'+$partyShaderFile)) -Destination (Join-Path $partyStage ('Assets/_Project/Shaders/'+$partyShaderFile)) -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorMenuBackdrop.cs') -Destination (Join-Path $partyStage 'Assets/Editor/AuthorMenuBackdrop.cs') -Force
# This unrelated existing test exits any batch editor when Play mode ends.
# Suppress its automatic registration only in the isolated menu project.
$partyUnrelatedHook=Join-Path $partyStage 'Assets/_Project/Scripts/Editor/MagneticHoverboardValidation.cs'
if(Test-Path -LiteralPath $partyUnrelatedHook) {
    $partyHookText=[IO.File]::ReadAllText($partyUnrelatedHook).Replace('[InitializeOnLoad]','// Unrelated automatic validation registration disabled in the menu-only copy.')
    [IO.File]::WriteAllText($partyUnrelatedHook,$partyHookText)
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorPartyLobby.cs') -Destination (Join-Path $partyStage 'Assets/Editor/AuthorPartyLobby.cs') -Force
if(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'Unity/ValidatePartyLobby.cs')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/ValidatePartyLobby.cs') -Destination (Join-Path $partyStage 'Assets/Editor/ValidatePartyLobby.cs') -Force
}
$partyMethod=switch($Mode) {'Author' {'AuthorPartyLobby.Run'} 'Capture' {'AuthorPartyLobby.Capture'} 'Validate' {'ValidatePartyLobby.Run'} 'BackdropAuthor' {'AuthorMenuBackdrop.Run'}}
$partyArgs=@('-batchmode','-projectPath',('"'+$partyStage+'"'),'-executeMethod',$partyMethod,'--wheelie-validation','-logFile',('"'+$partyStage+'/Logs/PartyLobby'+$Mode+'.log"'))
if($Mode -eq 'Capture') { $partyArgs += '-quit' }
$partyProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $partyArgs -WindowStyle Hidden -PassThru
$partyProcess.WaitForExit()
Write-Output "Party lobby $Mode exit: $($partyProcess.ExitCode)"
exit $partyProcess.ExitCode
