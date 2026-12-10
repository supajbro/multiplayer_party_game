param([ValidateSet('Validate','Author')][string]$Mode='Validate')
$ErrorActionPreference='Stop'
$raiderRoot=Split-Path $PSScriptRoot -Parent
$raiderStage=Join-Path $raiderRoot 'Temp/RailgunGameplay'
& (Join-Path $PSScriptRoot 'stage-hoverboard-raiders.ps1')
$raiderMethod=if($Mode -eq 'Author'){'AuthorHoverboardRaiders.Run'}else{'ValidateHoverboardRaiders.Run'}
# Rendering is enabled, but all work remains in a hidden, non-interactive batch process.
# The existing loopback flag suppresses Steam auto-loading; the test owns its own host and client.
$raiderArgs=@('-batchmode','--wheelie-validation','-projectPath',('"'+$raiderStage+'"'),'-executeMethod',$raiderMethod,'-logFile',('"'+$raiderStage+'/Logs/HoverboardRaider-'+$Mode+'.log"'))
$raiderProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $raiderArgs -WindowStyle Hidden -PassThru
$raiderProcess.WaitForExit()
Write-Output "Hoverboard raiders $Mode exit: $($raiderProcess.ExitCode)"
exit $raiderProcess.ExitCode
