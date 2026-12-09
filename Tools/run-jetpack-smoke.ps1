param([ValidateSet('Author','Review')][string]$Mode='Author',[int]$Pass=1)
$ErrorActionPreference='Stop'
$smokeRoot=Split-Path $PSScriptRoot -Parent
$smokeStage=Join-Path $smokeRoot 'Temp/RailgunGameplay'
foreach($previous in Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'") {
    if($previous.CommandLine -and $previous.CommandLine.Contains('-batchmode') -and
        $previous.CommandLine.Replace('\','/').Contains($smokeStage.Replace('\','/')) -and
        $previous.CommandLine.Contains('JetpackSmoke.Run')){Stop-Process -Id $previous.ProcessId -Force}
}
foreach($name in @('JetpackSmoke','JetpackSettings','PlayerWeaponController','PlayerWeaponController.Jetpack','PlayerWeaponController.Throw')){
    Copy-Item (Join-Path $smokeRoot "Assets/_Project/Scripts/Gameplay/Weapons/$name.cs") (Join-Path $smokeStage "Assets/_Project/Scripts/Gameplay/Weapons/$name.cs") -Force
}
foreach($name in @('AuthorJetpackSmoke','ReviewJetpackSmoke')){Copy-Item (Join-Path $PSScriptRoot "Unity/$name.cs") (Join-Path $smokeStage "Assets/Editor/$name.cs") -Force}
$smokeArgs=@('-batchmode','-projectPath',('"'+$smokeStage+'"'),'-executeMethod',($Mode+'JetpackSmoke.Run'),'-smokePass',$Pass,'-logFile',('"'+(Join-Path $smokeStage "Logs/JetpackSmoke-$Mode-$Pass.log")+'"'))
if($Mode -eq 'Author'){$smokeArgs+='-nographics'}
$smokeProcess=Start-Process 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $smokeArgs -WindowStyle Hidden -PassThru
$smokeProcess.WaitForExit()
exit $smokeProcess.ExitCode
