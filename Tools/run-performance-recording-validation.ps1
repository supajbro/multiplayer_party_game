param(
    [string]$Python = 'py',
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
$performanceRoot = Split-Path $PSScriptRoot -Parent
$performanceStage = Join-Path $env:TEMP 'CouchGuysAITeammatesDebugValidation'
if (Test-Path (Join-Path $performanceStage 'Temp/UnityLockfile')) {
    throw 'The isolated validation project is already in use.'
}
# Reuse the saved-bootstrap dependency staging helper; this never authors source assets.
& $Python (Join-Path $PSScriptRoot 'stage_ai_debug_validation.py')
if ($LASTEXITCODE -ne 0) { throw 'Performance recording validation staging failed.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/ValidatePerformanceRecording.cs') -Destination (Join-Path $performanceStage 'Assets/Editor/ValidatePerformanceRecording.cs') -Force
Copy-Item -LiteralPath (Join-Path $performanceRoot 'Assets/_Project/Scripts/Editor/PerformanceBuildStamp.cs') -Destination (Join-Path $performanceStage 'Assets/Editor/PerformanceBuildStamp.cs') -Force
$performanceArgs = @('-batchmode', '-projectPath', ('"' + $performanceStage + '"'), '-executeMethod', 'ValidatePerformanceRecording.Run', '-logFile', ('"' + $performanceStage + '/Logs/performance-recording-batch.log"'))
$performanceProcess = Start-Process -FilePath $Unity -ArgumentList $performanceArgs -WindowStyle Hidden -PassThru
$performanceProcess.WaitForExit()
$performanceEvidence = Join-Path $performanceRoot 'Artifacts/UIReview/PerformanceRecording'
New-Item -ItemType Directory -Path $performanceEvidence -Force | Out-Null
foreach ($performanceName in @('performance-recording-batch.log', 'performance-recording-validation.txt', 'Performance-Recording.png')) {
    $performanceFile = Join-Path $performanceStage ('Logs/' + $performanceName)
    if (Test-Path -LiteralPath $performanceFile) { Copy-Item -LiteralPath $performanceFile -Destination $performanceEvidence -Force }
}
if ($performanceProcess.ExitCode -ne 0) { throw "Performance recording validation failed with exit $($performanceProcess.ExitCode); see $performanceEvidence" }
Get-Content -LiteralPath (Join-Path $performanceEvidence 'performance-recording-validation.txt')
