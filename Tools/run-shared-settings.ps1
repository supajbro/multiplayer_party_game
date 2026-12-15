param([ValidateSet('Author','Review','MainMenu','Refine','FinalRefine','Polish','Tests')][string]$Mode='Review',[string]$Pass='Pass01')
$ErrorActionPreference='Stop'
$settingsRoot=Split-Path $PSScriptRoot -Parent
$settingsStage=Join-Path $settingsRoot '.utmp/depot-menu-unity'
$settingsOutput=Join-Path $settingsRoot "Artifacts/UIReview/SharedSettings/$Pass"
New-Item -ItemType Directory -Path $settingsOutput -Force | Out-Null
$settingsMethod=if($Mode -eq 'Author'){'AuthorSharedSettings.Run'}else{'ReviewSharedSettings.'+$Mode}
$settingsArgs=@('-batchmode','-projectPath',('"'+$settingsStage+'"'),'-executeMethod',$settingsMethod,'--wheelie-validation','--review-output',('"'+$settingsOutput+'"'),'-logFile',('"'+$settingsOutput+'/'+$Mode+'.log"'))
if($Mode -eq 'Tests'){$settingsArgs=@('-batchmode','-projectPath',('"'+$settingsStage+'"'),'-runTests','-testPlatform','EditMode','-testFilter','CouchGuys.Tests.Editor.SharedSettingsTests','-testResults',('"'+$settingsOutput+'/SettingsTests.xml"'),'--wheelie-validation','-logFile',('"'+$settingsOutput+'/Tests.log"'))}
$settingsProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $settingsArgs -WindowStyle Hidden -PassThru
$settingsProcess.WaitForExit()
Write-Output "Settings $Mode exit: $($settingsProcess.ExitCode)"
exit $settingsProcess.ExitCode
