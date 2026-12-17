param([switch]$ScriptsOnly)
$ErrorActionPreference='Stop'
$sharedRoot=Split-Path $PSScriptRoot -Parent
$sharedPython='C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
$sharedStageArgs=@((Join-Path $PSScriptRoot 'stage_shared_player.py'))
if($ScriptsOnly){$sharedStageArgs+='--scripts-only'}
& $sharedPython @sharedStageArgs
if($LASTEXITCODE -ne 0){throw 'Shared player staging failed'}
$sharedStage=Join-Path $sharedRoot '.utmp/shared-player-validation'
$sharedSuccess=Join-Path $sharedStage 'Logs/SharedPlayerSuccess.txt'
if(Test-Path -LiteralPath $sharedSuccess){Remove-Item -LiteralPath $sharedSuccess}
$sharedLog=Join-Path $sharedStage ('Logs/SharedPlayer-'+[guid]::NewGuid().ToString('N')+'.log')
$sharedArgs=@('-batchmode','-nographics','--wheelie-validation','-projectPath',('"'+$sharedStage+'"'),'-executeMethod','SharedPlayerValidation.Run','-logFile',('"'+$sharedLog+'"'))
# Reuse Unity Hub's licensing channel without reading or printing its authentication token.
$sharedUnity=Get-CimInstance Win32_Process -Filter "name = 'Unity.exe'" | Where-Object {$_.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)'} | Select-Object -First 1
if($null -ne $sharedUnity -and $sharedUnity.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)'){$sharedArgs+=@('-licensingIpc',$Matches[1])}
$sharedProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $sharedArgs -WindowStyle Hidden -PassThru
Write-Output "Headless shared player validation started. Log: $sharedLog"
$sharedProcess.WaitForExit()
Get-Content (Join-Path $sharedStage 'Logs/SharedPlayerAssets.txt') -ErrorAction SilentlyContinue
Get-Content (Join-Path $sharedStage 'Logs/SharedPlayerRuntime.txt') -Tail 3 -ErrorAction SilentlyContinue
if($sharedProcess.ExitCode -ne 0){throw "Shared player validation failed with exit $($sharedProcess.ExitCode). Inspect $sharedLog"}
Set-Content -LiteralPath $sharedSuccess -Value ([DateTime]::UtcNow.ToString('o'))
Write-Output 'Shared player checks passed.'
