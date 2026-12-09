param([ValidateSet('Author','Validate')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$batRoot=Split-Path $PSScriptRoot -Parent
$batStage=Join-Path $batRoot 'Temp/RailgunGameplay'
$batMethod=if($Mode -eq 'Author'){'AuthorBaseballBatRobotGameplay.Run'}else{'ValidateBaseballBatRobot.Run'}
$batArgs=@('-batchmode','-nographics','-projectPath',('"'+$batStage+'"'),'-executeMethod',$batMethod,'-logFile',('"'+$batStage+'/Logs/BaseballBatRobot-'+$Mode+'.log"'))
$batProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $batArgs -WindowStyle Hidden -PassThru
$batProcess.WaitForExit()
exit $batProcess.ExitCode
