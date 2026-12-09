param([ValidateSet('Author','Capture','AuthorCapture')][string]$Mode='Capture',[int]$Pass=1)
$ErrorActionPreference='Stop'
$deliveryRoot=Split-Path $PSScriptRoot -Parent
$deliveryStage=Join-Path $deliveryRoot '.utmp/delivery-purchase-unity'
& 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_delivery_purchase.py')
if($LASTEXITCODE -ne 0){throw 'Delivery staging failed'}
$deliveryOutput=Join-Path $deliveryRoot ('Artifacts/UIReview/DeliveryPurchase/Pass'+$Pass.ToString('00'))
New-Item -ItemType Directory -Path $deliveryOutput -Force | Out-Null
$deliveryMethod=switch($Mode){'Author'{'AuthorDeliveryPurchase.Run'}'AuthorCapture'{'AuthorDeliveryPurchase.Review'}default{'ReviewDeliveryPurchase.Run'}}
$deliveryArgs=@('-batchmode','-projectPath',('"'+$deliveryStage+'"'),'-executeMethod',$deliveryMethod,'--wheelie-validation','--delivery-pass',$Pass,'--review-output',('"'+$deliveryOutput+'"'),'-logFile',('"'+$deliveryOutput+'/'+$Mode+'.log"'))
if($Mode -eq 'Author'){$deliveryArgs+='-quit'}
$deliveryProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $deliveryArgs -WindowStyle Hidden -PassThru
$deliveryProcess.WaitForExit()
if($deliveryProcess.ExitCode -ne 0){throw "Delivery $Mode failed: $($deliveryProcess.ExitCode); see $deliveryOutput"}
if($Mode -in @('Author','AuthorCapture')){
    Copy-Item -LiteralPath (Join-Path $deliveryStage 'Assets/_Project/Prefabs/UI/DispatcherMenuUI.prefab') -Destination (Join-Path $deliveryRoot 'Assets/_Project/Prefabs/UI/DispatcherMenuUI.prefab') -Force
}
Write-Output "Delivery $Mode completed: $deliveryOutput"
