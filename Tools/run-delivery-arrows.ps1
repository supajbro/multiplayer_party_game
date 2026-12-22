param([string]$Pass='01', [switch]$SkipStage)
$ErrorActionPreference='Stop'
$arrowRoot=Split-Path $PSScriptRoot -Parent
$arrowStage=Join-Path $arrowRoot '.utmp/delivery-arrow-validation'
# Recover only this tool's isolated batch instance if a failed capture left it running.
Get-CimInstance Win32_Process -Filter "name = 'Unity.exe'" | Where-Object {
    $_.CommandLine -match '-batchmode' -and $_.CommandLine -like ('*'+$arrowStage+'*')
} | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
if(-not $SkipStage){
    & 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_delivery_arrows.py')
    if($LASTEXITCODE -ne 0){throw 'Arrow staging failed'}
}
$arrowLog=Join-Path $arrowStage ('Logs/Arrows-'+$Pass+'.log')
$arrowArgs=@('-batchmode','--wheelie-validation',('-'+'-arrow-pass='+$Pass),'-projectPath',('"'+$arrowStage+'"'),'-executeMethod','DeliveryArrowValidation.Run','-logFile',('"'+$arrowLog+'"'))
# Reuse the installed licensing channel without reading or printing authentication tokens.
$arrowUnity=Get-CimInstance Win32_Process -Filter "name = 'Unity.exe'" | Where-Object {$_.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)'} | Select-Object -First 1
if($null -ne $arrowUnity -and $arrowUnity.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)'){$arrowArgs+=@('-licensingIpc',$Matches[1])}
$arrowProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $arrowArgs -WindowStyle Hidden -PassThru
Write-Output "Batch arrow validation started. Log: $arrowLog"
$arrowProcess.WaitForExit()
if($arrowProcess.ExitCode -ne 0){throw "Arrow checks failed with exit $($arrowProcess.ExitCode). Inspect $arrowLog"}
Get-Content (Join-Path $arrowRoot ('Artifacts/UIReview/DeliveryBeacons/Pass'+$Pass+'/checks.txt'))
