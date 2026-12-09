$ErrorActionPreference='Stop'
$beamRoot=Split-Path $PSScriptRoot -Parent
$beamStage=Join-Path $beamRoot 'Temp/RailgunGameplay'
foreach($source in Get-ChildItem -LiteralPath (Join-Path $beamRoot 'Assets/_Project/Scripts') -Recurse -File -Filter '*.cs') {
    if($source.FullName -match '[\\/]Editor[\\/]'){continue}
    $relative=$source.FullName.Substring($beamRoot.Length+1)
    $target=Join-Path $beamStage $relative
    if(Test-Path -LiteralPath $target){Copy-Item -LiteralPath $source.FullName -Destination $target -Force}
}
Copy-Item (Join-Path $beamRoot 'Assets/_Project/Resources/Weapons/GnomeRailgun.asset') (Join-Path $beamStage 'Assets/_Project/Resources/Weapons/GnomeRailgun.asset') -Force
Copy-Item (Join-Path $PSScriptRoot 'Unity/ValidateRailgunBeam.cs') (Join-Path $beamStage 'Assets/Editor/ValidateRailgunBeam.cs') -Force
$beamArgs=@('-batchmode','-nographics','-projectPath',('"'+$beamStage+'"'),'-executeMethod','ValidateRailgunBeam.Run','-logFile',('"'+(Join-Path $beamStage 'Logs/BeamValidation.log')+'"'))
$beamProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $beamArgs -WindowStyle Hidden -PassThru
$beamProcess.WaitForExit()
Get-Content (Join-Path $beamStage 'Logs/RailgunBeamValidation.txt') -ErrorAction SilentlyContinue
exit $beamProcess.ExitCode
