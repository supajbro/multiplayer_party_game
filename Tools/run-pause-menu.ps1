param([ValidateSet('Author','Refine','Review','Tests')][string]$Mode='Review',[string]$Pass='Pass01')
$ErrorActionPreference='Stop'
$pauseRoot=Split-Path $PSScriptRoot -Parent
$pauseStage=Join-Path $pauseRoot '.utmp/depot-menu-unity'
$pauseOutput=Join-Path $pauseRoot "Artifacts/UIReview/PauseMenuImplementation/$Pass"
New-Item -ItemType Directory -Path $pauseOutput -Force | Out-Null
$pauseArgs=@('-batchmode','-projectPath',('"'+$pauseStage+'"'),'-executeMethod',('ImplementPauseMenu.'+$Mode),'--wheelie-validation','--review-output',('"'+$pauseOutput+'"'),'-logFile',('"'+$pauseOutput+'/'+$Mode+'.log"'))
if($Mode -eq 'Tests') {
    $pauseArgs=@('-batchmode','-projectPath',('"'+$pauseStage+'"'),'-runTests','-testPlatform','EditMode','-testFilter','CouchGuys.Tests.Editor.SessionMenuTests','-testResults',('"'+$pauseOutput+'/SessionMenuTests.xml"'),'--wheelie-validation','-logFile',('"'+$pauseOutput+'/Tests.log"'))
}
$pauseProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $pauseArgs -WindowStyle Hidden -PassThru
$pauseProcess.WaitForExit()
Write-Output "Pause $Mode exit: $($pauseProcess.ExitCode)"
exit $pauseProcess.ExitCode
