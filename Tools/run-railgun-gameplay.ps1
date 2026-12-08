param([ValidateSet('Author','Validate','Capture')][string]$Mode='Validate',[int]$Pass=1)
$ErrorActionPreference='Stop'
$railgunRoot=Split-Path $PSScriptRoot -Parent
$railgunStage=Join-Path $railgunRoot 'Temp/RailgunGameplay'
# A previous failed probe may have been interrupted by a package-triggered reload.
# Stop only headless processes for this exact isolated project, never the live project.
foreach($previous in Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'") {
    if($previous.CommandLine -and $previous.CommandLine.Contains('-batchmode') -and $previous.CommandLine.Replace('\','/').Contains($railgunStage.Replace('\','/'))) {
        & taskkill.exe /PID $previous.ProcessId /F | Out-Null
    }
}
foreach($source in Get-ChildItem -LiteralPath (Join-Path $railgunRoot 'Assets/_Project/Scripts') -Recurse -File -Filter '*.cs') {
    if($source.FullName -match '[\\/]Editor[\\/]'){continue}
    $relative=$source.FullName.Substring($railgunRoot.Length+1)
    $target=Join-Path $railgunStage $relative
    if(Test-Path -LiteralPath $target){Copy-Item -LiteralPath $source.FullName -Destination $target -Force}
}
Copy-Item -LiteralPath (Join-Path $railgunRoot 'Assets/_Project/Shaders/RailgunEnergy.shader') -Destination (Join-Path $railgunStage 'Assets/_Project/Shaders/RailgunEnergy.shader') -Force
foreach($name in @('AuthorRailgunGameplay','ValidateRailgunGameplay','CaptureRailgunGameplay')) {
    $source=Join-Path $PSScriptRoot "Unity/$name.cs"
    if(Test-Path -LiteralPath $source){Copy-Item -LiteralPath $source -Destination (Join-Path $railgunStage "Assets/Editor/$name.cs") -Force}
}
$method=switch($Mode){'Author'{'AuthorRailgunGameplay.Run'}'Validate'{'ValidateRailgunGameplay.Run'}'Capture'{'CaptureRailgunGameplay.Run'}}
$railgunArgs=@('-batchmode','-projectPath',('"'+$railgunStage+'"'),'-executeMethod',$method,'-railgunPass',$Pass,'-logFile',('"'+(Join-Path $railgunStage "Logs/$Mode$Pass.log")+'"'))
if($Mode -ne 'Capture'){$railgunArgs+= '-nographics'}
$railgunProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $railgunArgs -WindowStyle Hidden -PassThru
$railgunProcess.WaitForExit();Write-Output "Railgun $Mode pass $Pass exit: $($railgunProcess.ExitCode)";exit $railgunProcess.ExitCode
