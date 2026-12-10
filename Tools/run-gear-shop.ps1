param([ValidateSet('AuthorCapture','Capture','DeliveryRegression')][string]$Mode='Capture',[int]$Pass=1)
$ErrorActionPreference='Stop'
$gearRoot=Split-Path $PSScriptRoot -Parent
$gearStage=Join-Path $gearRoot '.utmp/delivery-purchase-unity'
$gearPython='C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
& $gearPython (Join-Path $PSScriptRoot 'stage_delivery_purchase.py') --gear
if($LASTEXITCODE -ne 0){throw 'Gear shop staging failed'}
$gearOutput=Join-Path $gearRoot ('Artifacts/UIReview/GearShop/Pass'+$Pass.ToString('00'))
if($Mode -eq 'DeliveryRegression'){$gearOutput=Join-Path $gearRoot 'Artifacts/UIReview/GearShop/DeliveryRegression'}
New-Item -ItemType Directory -Path $gearOutput -Force | Out-Null
$gearMethod=switch($Mode){'AuthorCapture'{'AuthorGearShop.Review'}'DeliveryRegression'{'ReviewDeliveryPurchase.Run'}default{'ReviewGearShop.Run'}}
$gearArgs=@('-batchmode','-projectPath',('"'+$gearStage+'"'),'-executeMethod',$gearMethod,'--wheelie-validation','--gear-pass',$Pass,'--review-output',('"'+$gearOutput+'"'),'-logFile',('"'+$gearOutput+'/'+$Mode+'.log"'))
if($Mode -eq 'DeliveryRegression'){$gearArgs+=@('--delivery-pass','3')}
$gearProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $gearArgs -WindowStyle Hidden -PassThru
$gearProcess.WaitForExit()
if($gearProcess.ExitCode -ne 0){throw "Gear shop $Mode failed: $($gearProcess.ExitCode); see $gearOutput"}
if($Mode -eq 'AuthorCapture'){
    $gearDestination=Join-Path $gearRoot 'Assets/_Project/Prefabs/UI/GearShop'
    New-Item -ItemType Directory -Path $gearDestination -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $gearStage 'Assets/_Project/Prefabs/UI/GearShop') -File | ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $gearDestination -Force}
    Copy-Item -LiteralPath (Join-Path $gearStage 'Assets/_Project/Prefabs/UI/GearShop.meta') -Destination (Join-Path $gearRoot 'Assets/_Project/Prefabs/UI/GearShop.meta') -Force
    Copy-Item -LiteralPath (Join-Path $gearStage 'Assets/_Project/Prefabs/UI/WeaponShopTerminal.prefab') -Destination (Join-Path $gearRoot 'Assets/_Project/Prefabs/UI/WeaponShopTerminal.prefab') -Force
}
& $gearPython (Join-Path $PSScriptRoot 'stage_delivery_purchase.py') --verify-art
if($LASTEXITCODE -ne 0){throw 'Icon preservation check failed'}
Write-Output "Gear shop $Mode completed: $gearOutput"
