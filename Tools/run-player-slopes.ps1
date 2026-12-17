param([switch]$SkipStage)
$ErrorActionPreference = 'Stop'
$slopeRoot = Split-Path $PSScriptRoot -Parent
$slopeStage = Join-Path $slopeRoot '.utmp/player-slopes-validation'
if (!$SkipStage) {
    & 'C:/Users/Jaden/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' (Join-Path $PSScriptRoot 'stage_shared_player.py') --stage '.utmp/player-slopes-validation'
    if ($LASTEXITCODE -ne 0) { throw 'Slope validation staging failed' }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/ValidatePlayerSlopes.cs') -Destination (Join-Path $slopeStage 'Assets/Editor/ValidatePlayerSlopes.cs')
$slopeReport = Join-Path $slopeStage 'Logs/PlayerSlopes.txt'
if (Test-Path -LiteralPath $slopeReport) { Remove-Item -LiteralPath $slopeReport }
$slopeLog = Join-Path $slopeStage ('Logs/PlayerSlopes-' + [guid]::NewGuid().ToString('N') + '.log')
$slopeArgs = @('-batchmode', '-nographics', '--wheelie-validation', '-projectPath', ('"' + $slopeStage + '"'), '-executeMethod', 'ValidatePlayerSlopes.Run', '-logFile', ('"' + $slopeLog + '"'))
$slopeUnity = Get-CimInstance Win32_Process -Filter "name = 'Unity.exe'" | Where-Object { $_.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)' } | Select-Object -First 1
if ($null -ne $slopeUnity -and $slopeUnity.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)') { $slopeArgs += @('-licensingIpc', $Matches[1]) }
$slopeProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $slopeArgs -WindowStyle Hidden -PassThru
Write-Output "Headless slope validation started. Log: $slopeLog"
$slopeProcess.WaitForExit()
Get-Content (Join-Path $slopeStage 'Logs/PlayerSlopes.txt') -ErrorAction SilentlyContinue
if ($slopeProcess.ExitCode -ne 0) { throw "Slope validation failed with exit $($slopeProcess.ExitCode). Inspect $slopeLog" }
