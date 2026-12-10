param([ValidateSet('AuthorCapture','Capture','GearRegression','DeliveryRegression')][string]$Mode='Capture',[int]$Pass=1)
$ErrorActionPreference='Stop'
$vehicleRoot=Split-Path $PSScriptRoot -Parent
$vehicleStage=Join-Path $vehicleRoot '.utmp/delivery-purchase-unity'
$vehiclePython='C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
& $vehiclePython (Join-Path $PSScriptRoot 'stage_delivery_purchase.py') --vehicle
if($LASTEXITCODE -ne 0){throw 'Vehicle shop staging failed'}
$vehicleOutput=Join-Path $vehicleRoot ('Artifacts/UIReview/VehicleShop/Pass'+$Pass.ToString('00'))
if($Pass -ge 4){$vehicleOutput=Join-Path $vehicleRoot ('Artifacts/UIReview/VehicleShop/Compact/Pass'+($Pass-3).ToString('00'))}
if($Mode -like '*Regression'){$vehicleOutput=Join-Path $vehicleRoot ('Artifacts/UIReview/VehicleShop/'+$Mode)}
New-Item -ItemType Directory -Path $vehicleOutput -Force | Out-Null
$vehicleMethod=switch($Mode){'AuthorCapture'{'AuthorVehicleShop.Review'}'GearRegression'{'ReviewGearShop.Run'}'DeliveryRegression'{'ReviewDeliveryPurchase.Run'}default{'ReviewVehicleShop.Run'}}
$vehicleArgs=@('-batchmode','-projectPath',('"'+$vehicleStage+'"'),'-executeMethod',$vehicleMethod,'--wheelie-validation','--vehicle-pass',$Pass,'--review-output',('"'+$vehicleOutput+'"'),'-logFile',('"'+$vehicleOutput+'/'+$Mode+'.log"'))
if($Mode -eq 'DeliveryRegression'){$vehicleArgs+=@('--delivery-pass','3')}
$vehicleProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $vehicleArgs -WindowStyle Hidden -PassThru
$vehicleProcess.WaitForExit()
if($vehicleProcess.ExitCode -ne 0){throw "Vehicle shop $Mode failed: $($vehicleProcess.ExitCode); see $vehicleOutput"}
if($Mode -eq 'AuthorCapture'){
    $vehicleSource=Join-Path $vehicleStage 'Assets/_Project/Prefabs/UI/VehicleShop'
    $vehicleDestination=Join-Path $vehicleRoot 'Assets/_Project/Prefabs/UI/VehicleShop'
    New-Item -ItemType Directory -Path $vehicleDestination -Force | Out-Null
    Copy-Item -Path ($vehicleSource+'/*') -Destination $vehicleDestination -Recurse -Force
    Copy-Item -LiteralPath ($vehicleSource+'.meta') -Destination ($vehicleDestination+'.meta') -Force
    Copy-Item -LiteralPath (Join-Path $vehicleStage 'Assets/_Project/Prefabs/UI/VehicleShopTerminal.prefab') -Destination (Join-Path $vehicleRoot 'Assets/_Project/Prefabs/UI/VehicleShopTerminal.prefab') -Force
}
& $vehiclePython (Join-Path $PSScriptRoot 'stage_delivery_purchase.py') --verify-art
if($LASTEXITCODE -ne 0){throw 'Original icon preservation check failed'}
Write-Output "Vehicle shop $Mode completed: $vehicleOutput"
