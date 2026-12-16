$ErrorActionPreference='Stop'
$rogueRoot=Split-Path $PSScriptRoot -Parent
& 'C:/Users/Jaden/AppData/Local/Programs/Python/Python313/python.exe' (Join-Path $PSScriptRoot 'stage_rogue_world.py')
if($LASTEXITCODE -ne 0){throw 'Rogue staging failed'}
$rogueStage=Join-Path $rogueRoot 'Artifacts/RogueCarWorld/BatchProject'
$rogueArgs=@('-batchmode','-force-d3d11','-projectPath',('"'+$rogueStage+'"'),'-executeMethod','AuthorRogueCarWorld.Run','-logFile',('"'+$rogueStage+'/Logs/Author.log"'))
$rogueProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $rogueArgs -WindowStyle Hidden -PassThru
Write-Output "Rogue headless batch PID $($rogueProcess.Id)"
$rogueProcess.WaitForExit()
if($rogueProcess.ExitCode -ne 0){throw "Rogue validation failed: $rogueStage/Logs/Author.log"}
foreach($roguePath in @('Assets/_Project/Prefabs/Enemies/RogueCar.prefab','Assets/_Project/Prefabs/Vehicles/RogueCarVisual.prefab','Assets/_Project/Materials/Vehicles/RogueCar/RC_WorldSmoke.mat','Assets/_Project/Materials/Vehicles/RogueCar/RC_WorldSmoke.mat.meta','Assets/_Project/Materials/Vehicles/RogueCar/RC_Skid.mat','Assets/_Project/Materials/Vehicles/RogueCar/RC_Skid.mat.meta','Assets/_Project/Materials/Vehicles/RogueCar/RC_SmokeSoft.png','Assets/_Project/Materials/Vehicles/RogueCar/RC_SmokeSoft.png.meta')) {
    Copy-Item -LiteralPath (Join-Path $rogueStage $roguePath) -Destination (Join-Path $rogueRoot $roguePath)
}
Select-String -Path "$rogueStage/Logs/Author.log" -Pattern 'PASS:'
