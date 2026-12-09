param([ValidateSet('AuthorCapture','Capture')][string]$Mode='Capture',[int]$Pass=1)
$ErrorActionPreference='Stop'
$jobsRoot=Split-Path $PSScriptRoot -Parent
$jobsStage=Join-Path $jobsRoot '.utmp/delivery-purchase-unity'
& 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_delivery_purchase.py')
if($LASTEXITCODE -ne 0){throw 'Delivery Jobs staging failed'}
$jobsOutput=Join-Path $jobsRoot ('Artifacts/UIReview/DeliveryJobs/Pass'+$Pass.ToString('00'))
New-Item -ItemType Directory -Path $jobsOutput -Force | Out-Null
$jobsMethod=if($Mode -eq 'AuthorCapture'){'AuthorDeliveryJobs.Review'}else{'ReviewDeliveryPurchase.Run'}
$jobsArgs=@('-batchmode','-projectPath',('"'+$jobsStage+'"'),'-executeMethod',$jobsMethod,'--wheelie-validation','--delivery-pass',$Pass,'--review-output',('"'+$jobsOutput+'"'),'-logFile',('"'+$jobsOutput+'/'+$Mode+'.log"'))
$jobsProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $jobsArgs -WindowStyle Hidden -PassThru
$jobsProcess.WaitForExit()
if($jobsProcess.ExitCode -ne 0){throw "Delivery Jobs $Mode failed: $($jobsProcess.ExitCode); see $jobsOutput"}
if($Mode -eq 'AuthorCapture'){
    Copy-Item -LiteralPath (Join-Path $jobsStage 'Assets/_Project/Prefabs/UI/DispatcherMenuUI.prefab') -Destination (Join-Path $jobsRoot 'Assets/_Project/Prefabs/UI/DispatcherMenuUI.prefab') -Force
}
Write-Output "Delivery Jobs $Mode completed: $jobsOutput"
