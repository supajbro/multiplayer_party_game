param([ValidateSet('Author','Review','Tests','Network','Final')][string]$Mode='Review',[string]$Pass='Pass01')
$ErrorActionPreference='Stop'
if($Mode -eq 'Final') {
    foreach($cameraCheck in @(@('Review','Pass03'),@('Network','Network'),@('Tests','Tests'))) {
        & $PSCommandPath -Mode $cameraCheck[0] -Pass $cameraCheck[1]
        if($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    exit 0
}
$cameraRoot=Split-Path $PSScriptRoot -Parent
$cameraStage=Join-Path $cameraRoot '.utmp/depot-menu-unity'
$cameraOutput=Join-Path $cameraRoot "Artifacts/CameraEffects/$Pass"
New-Item -ItemType Directory -Path $cameraOutput -Force | Out-Null
# Synchronize current sources without importing or opening the user's live project.
Copy-Item -Path "$cameraRoot/Assets/_Project/Scripts/*" -Destination "$cameraStage/Assets/_Project/Scripts" -Recurse -Force
# Existing editor enemy tooling expects its source models even in an isolated project.
foreach($cameraFolder in @('Models/Thieves','Animations/Thieves')) {
    $cameraDestination=Join-Path $cameraStage "Assets/_Project/$cameraFolder"
    New-Item -ItemType Directory -Path $cameraDestination -Force | Out-Null
    Copy-Item -Path "$cameraRoot/Assets/_Project/$cameraFolder/*" -Destination $cameraDestination -Recurse -Force
}
foreach($cameraEnemy in @('Thief_Pistol','Thief_AssaultRifle','Thief_Shotgun')) {
    foreach($cameraSuffix in @('.prefab','.prefab.meta')) {
        Copy-Item -LiteralPath "$cameraRoot/Assets/_Project/Prefabs/Enemies/$cameraEnemy$cameraSuffix" -Destination "$cameraStage/Assets/_Project/Prefabs/Enemies/$cameraEnemy$cameraSuffix" -Force
    }
}
Copy-Item -LiteralPath "$cameraRoot/Assets/_Project/Resources/Feedback/GameFeel.asset" -Destination "$cameraStage/Assets/_Project/Resources/Feedback/GameFeel.asset" -Force
foreach($cameraRelative in @('Assets/_Project/Prefabs/UI/Settings/SharedSettingsMenu.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Prefabs/Players/WheeliePlayer.prefab','Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/World/depot_02.prefab')) {
    Copy-Item -LiteralPath (Join-Path $cameraRoot $cameraRelative) -Destination (Join-Path $cameraStage $cameraRelative) -Force
}
Copy-Item -LiteralPath "$cameraRoot/Tools/Unity/CameraEffectsValidation.cs" -Destination "$cameraStage/Assets/Editor/CameraEffectsValidation.cs" -Force
Copy-Item -LiteralPath "$cameraRoot/Tools/Unity/CameraEffectsNetworkValidation.cs" -Destination "$cameraStage/Assets/Editor/CameraEffectsNetworkValidation.cs" -Force
Copy-Item -LiteralPath "$cameraRoot/Assets/_Project/Tests/Editor/SharedSettingsTests.cs" -Destination "$cameraStage/Assets/_Project/Tests/Editor/SharedSettingsTests.cs" -Force
$cameraArgs=@('-batchmode','-projectPath',('"'+$cameraStage+'"'),'-executeMethod',('CameraEffectsValidation.'+$Mode),'--camera-output',('"'+$cameraOutput+'"'),'-logFile',('"'+$cameraOutput+'/Unity.log"'))
if($Mode -eq 'Tests') {
    $cameraArgs=@('-batchmode','-projectPath',('"'+$cameraStage+'"'),'-runTests','-testPlatform','EditMode','-testFilter','CouchGuys.Tests.Editor.SharedSettingsTests','-testResults',('"'+$cameraOutput+'/Tests.xml"'),'-logFile',('"'+$cameraOutput+'/Unity.log"'))
}
$cameraProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $cameraArgs -WindowStyle Hidden -PassThru
$cameraProcess.WaitForExit()
Write-Output "Camera effects $Mode exit: $($cameraProcess.ExitCode)"
exit $cameraProcess.ExitCode
