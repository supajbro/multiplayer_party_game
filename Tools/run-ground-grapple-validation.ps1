$ErrorActionPreference = 'Stop'
$grappleRoot = Split-Path $PSScriptRoot -Parent
$grappleStage = Join-Path $grappleRoot '.utmp/grapple-thief-model-unity'
$grappleReport = Join-Path $grappleRoot 'Artifacts/GrappleThief/GroundApproach'
New-Item -ItemType Directory -Force $grappleReport | Out-Null
# Keep import-time authoring and unrelated test launchers outside this isolated project's Assets.
$grappleStageFull = [IO.Path]::GetFullPath($grappleStage)
foreach ($grappleExcluded in @('Assets/_Project/Scripts/Editor','Assets/_Project/Tests')) {
    $grappleSource = [IO.Path]::GetFullPath((Join-Path $grappleStage $grappleExcluded))
    if (-not $grappleSource.StartsWith($grappleStageFull + [IO.Path]::DirectorySeparatorChar)) { throw 'Invalid validation path.' }
    if (Test-Path -LiteralPath $grappleSource) {
        $grappleBackup = Join-Path $grappleStage ('ValidationExcluded/' + $grappleExcluded.Replace('/','_') + '-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Force (Split-Path $grappleBackup -Parent) | Out-Null
        Move-Item -LiteralPath $grappleSource -Destination $grappleBackup
    }
}
& robocopy (Join-Path $grappleRoot 'Assets/_Project/Scripts') (Join-Path $grappleStage 'Assets/_Project/Scripts') /E /XD Editor /NFL /NDL /NJH /NJS /NP
if ($LASTEXITCODE -ge 8) { throw 'Could not synchronize validation scripts.' }
foreach ($grapplePath in @('Assets/_Project/Settings/Thieves/GrapplerThiefSettings.asset','Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab')) {
    Copy-Item -LiteralPath (Join-Path $grappleRoot $grapplePath) -Destination (Join-Path $grappleStage $grapplePath) -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/ValidateGrapplerGroundApproach.cs') -Destination (Join-Path $grappleStage 'Assets/Editor/ValidateGrapplerGroundApproach.cs') -Force
$grappleArgs = @('-batchmode','-nographics','-projectPath',('"'+$grappleStage+'"'),'-executeMethod','ValidateGrapplerGroundApproach.Run','-logFile',('"'+(Join-Path $grappleReport 'Unity.log')+'"'))
$grappleProcess = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $grappleArgs -WindowStyle Hidden -PassThru
$grappleProcess.WaitForExit()
Write-Output "Ground grapple regression exit code: $($grappleProcess.ExitCode)"
if ($grappleProcess.ExitCode -eq 0) {
    $grappleResult = Join-Path $grappleReport 'Runtime.txt'
    if (-not (Test-Path -LiteralPath $grappleResult) -or (Get-Content -LiteralPath $grappleResult -Raw) -notmatch 'PASS: normal navigator') {
        throw 'Ground grapple regression did not complete successfully. See Runtime.txt and Unity.log.'
    }
}
exit $grappleProcess.ExitCode
