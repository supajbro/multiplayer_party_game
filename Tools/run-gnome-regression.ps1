$ErrorActionPreference='Stop'
$gnomeRoot=Split-Path $PSScriptRoot -Parent
$gnomeStage=Join-Path $gnomeRoot 'Artifacts/GnomeGameplay/BatchProject'
$gnomeUnity='C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe'
foreach($gnomeMethod in @('ValidateGardenGnomeGameplay.Run','ValidateAngryGnomeSwarm.Run')) {
    $gnomeLog=Join-Path $gnomeStage ('Logs/'+$gnomeMethod+'.log')
    $gnomeArguments=@('-batchmode','-nographics','-projectPath',('"'+$gnomeStage+'"'),'-executeMethod',$gnomeMethod,'-logFile',('"'+$gnomeLog+'"'))
    $gnomeProcess=Start-Process -FilePath $gnomeUnity -ArgumentList $gnomeArguments -WindowStyle Hidden -PassThru
    $gnomeProcess.WaitForExit()
    Write-Output "$gnomeMethod exit code: $($gnomeProcess.ExitCode)"
    if($gnomeProcess.ExitCode -ne 0){exit $gnomeProcess.ExitCode}
}
