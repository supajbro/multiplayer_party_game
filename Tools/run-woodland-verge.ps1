param([ValidateSet('Author','Capture')][string]$Mode='Capture')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$captureStage = Join-Path $env:TEMP 'CouchGuysCatapultGameplay'
$method = if ($Mode -eq 'Author') { 'AuthorWoodlandVerge.Run' } else { 'CaptureSuburbTrees.Run' }
$captureArgs = @('-batchmode', '-projectPath', ('"' + $captureStage + '"'), '-executeMethod', $method, '-logFile', ('"' + $captureStage + '/Logs/WoodlandVerge' + $Mode + '.log"'))
$captureProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $captureArgs -WindowStyle Hidden -PassThru
$captureProcess.WaitForExit()
Write-Output "Woodland $Mode exit code: $($captureProcess.ExitCode)"
if ($captureProcess.ExitCode -ne 0) { exit $captureProcess.ExitCode }
if ($Mode -eq 'Author') {
    foreach ($relative in @('Assets/_Project/Prefabs/Environment/WoodlandVerge','Assets/_Project/Art/Environment/WoodlandVerge','Assets/_Project/Models/Environment/WoodlandVerge')) {
        $target = Join-Path $projectRoot $relative
        if (!(Test-Path -LiteralPath $target)) { New-Item -ItemType Directory -Path $target -Force | Out-Null }
        Get-ChildItem -LiteralPath (Join-Path $captureStage $relative) -File | Copy-Item -Destination $target -Force
        $meta = (Join-Path $captureStage $relative) + '.meta'
        if (Test-Path -LiteralPath $meta) { Copy-Item -LiteralPath $meta -Destination ($target + '.meta') -Force }
    }
    Copy-Item -LiteralPath (Join-Path $captureStage 'Assets/_Project/Settings/Environment/WoodlandVergeSettings.asset') -Destination (Join-Path $projectRoot 'Assets/_Project/Settings/Environment/WoodlandVergeSettings.asset') -Force
} else {
    foreach ($name in @('Suburbs_Woodland_Verge.png','Suburbs_Woodland_Verge_Close.png','SuburbsTreeValidation.txt')) {
        Copy-Item -LiteralPath (Join-Path $captureStage ('Logs/' + $name)) -Destination (Join-Path $projectRoot ('Logs/' + $name)) -Force
    }
}
