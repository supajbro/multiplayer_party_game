$ErrorActionPreference='Stop'
$combatRoot=Split-Path $PSScriptRoot -Parent
$combatStage=Join-Path $combatRoot '.utmp/grapple-thief-model-unity'
$combatReport=Join-Path $combatRoot 'Artifacts/GrappleThief/Combat'
New-Item -ItemType Directory -Force $combatReport | Out-Null
foreach($combatPath in @('Assets/_Project/Scripts/Gameplay/Enemies/GrapplerThief.cs','Assets/_Project/Scripts/Gameplay/Enemies/GrapplerThiefSettings.cs','Assets/_Project/Scripts/Gameplay/Enemies/ThiefHealth.cs','Assets/_Project/Settings/Thieves/GrapplerThiefSettings.asset','Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab','Assets/_Project/Resources/WeaponPickups/GrappleGun.prefab')) {
    Copy-Item -LiteralPath (Join-Path $combatRoot $combatPath) -Destination (Join-Path $combatStage $combatPath) -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/ValidateGrapplerCombat.cs') -Destination (Join-Path $combatStage 'Assets/Editor/ValidateGrapplerCombat.cs') -Force
$combatArgs=@('-batchmode','-nographics','-projectPath',('"'+$combatStage+'"'),'-executeMethod','ValidateGrapplerCombat.Run','-grappleReport',('"'+$combatReport+'"'),'-logFile',('"'+(Join-Path $combatReport 'Unity.log')+'"'))
$combatProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $combatArgs -WindowStyle Hidden -PassThru
$combatProcess.WaitForExit()
Write-Output "Grapple combat regression exit code: $($combatProcess.ExitCode)"
exit $combatProcess.ExitCode
