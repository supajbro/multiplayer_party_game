param([string]$Mode='Run',[int]$Pass=1)
$ErrorActionPreference='Stop'
$giveRoot=(Get-Location).Path
$giveStage=Join-Path $giveRoot '.utmp/death-text-capture/Unity'
$giveMethod='GiveUpHudCapture.'+$Mode
if($Mode -eq 'Validate'){$giveStage=Join-Path $giveRoot '.utmp/shared-player-validation';$giveMethod='GiveUpGameplayValidation.Run'}
$giveArgs=@('-batchmode',('--giveup-pass='+$Pass),'-projectPath',('"'+$giveStage+'"'),'-executeMethod',$giveMethod,'-logFile',('"'+$giveRoot+'/.utmp/death-text-capture/giveup-'+$Mode+'-'+$Pass+'.log"'))
$giveUnity=Get-CimInstance Win32_Process -Filter "name = 'Unity.exe'" | Where-Object {$_.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)'} | Select-Object -First 1
if($null -ne $giveUnity -and $giveUnity.CommandLine -match '-licensingIpc\s+(LicenseClient-[a-zA-Z0-9-]+)'){$giveArgs+=@('-licensingIpc',$Matches[1])}
$giveProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $giveArgs -WindowStyle Hidden -PassThru
$giveProcess.WaitForExit()
exit $giveProcess.ExitCode
