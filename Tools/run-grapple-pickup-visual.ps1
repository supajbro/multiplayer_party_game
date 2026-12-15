$ErrorActionPreference='Stop'
$pickupRoot=Split-Path $PSScriptRoot -Parent
$pickupStage=Join-Path $pickupRoot '.utmp/grapple-thief-model-unity'
$pickupReport=Join-Path $pickupRoot 'Artifacts/GrappleThief/Pickup'
New-Item -ItemType Directory -Force (Join-Path $pickupReport 'Before') | Out-Null
$pickupAsset='Assets/_Project/Resources/WeaponPickups/GrappleGun.prefab'
if(!(Test-Path -LiteralPath (Join-Path $pickupReport 'Before/GrappleGun.prefab'))) {
    Copy-Item -LiteralPath (Join-Path $pickupRoot $pickupAsset) -Destination (Join-Path $pickupReport 'Before/GrappleGun.prefab')
    Copy-Item -LiteralPath (Join-Path $pickupRoot ($pickupAsset+'.meta')) -Destination (Join-Path $pickupReport 'Before/GrappleGun.prefab.meta')
}
Copy-Item -LiteralPath (Join-Path $pickupRoot $pickupAsset) -Destination (Join-Path $pickupStage $pickupAsset) -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/FixGrapplePickupVisual.cs') -Destination (Join-Path $pickupStage 'Assets/Editor/FixGrapplePickupVisual.cs') -Force
$pickupArgs=@('-batchmode','-force-d3d11','-projectPath',('"'+$pickupStage+'"'),'-executeMethod','FixGrapplePickupVisual.Run','-pickupReport',('"'+$pickupReport+'"'),'-logFile',('"'+(Join-Path $pickupReport 'Unity.log')+'"'))
$pickupProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $pickupArgs -WindowStyle Hidden -PassThru
$pickupProcess.WaitForExit()
Write-Output "Grapple pickup visual exit code: $($pickupProcess.ExitCode)"
exit $pickupProcess.ExitCode
