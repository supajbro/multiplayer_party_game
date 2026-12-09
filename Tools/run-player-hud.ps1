param([ValidateSet('Author','Capture','Validate','StaminaAuthor','StaminaValidate','HealthAuthor','HealthValidate')][string]$Mode='Capture')
$ErrorActionPreference='Stop'
$hudRoot=Split-Path $PSScriptRoot -Parent
$hudStage=Join-Path $hudRoot 'Temp/RailgunGameplay'
foreach($hudTool in @('CapturePlayerWeaponHud','AuthorPlayerHudLayout','ValidatePlayerHudLayout','AuthorStaminaHud','ValidateStaminaHud','AuthorHealthHud')) {
    $hudSource=Join-Path $PSScriptRoot "Unity/$hudTool.cs"
    if(Test-Path -LiteralPath $hudSource) {
        Copy-Item -LiteralPath $hudSource -Destination (Join-Path $hudStage "Assets/Editor/$hudTool.cs") -Force
    }
}
$hudMethod=switch($Mode) {'Author'{'AuthorPlayerHudLayout.Run'} 'Validate'{'ValidatePlayerHudLayout.Run'} 'Capture'{'CapturePlayerWeaponHud.Run'} 'StaminaAuthor'{'AuthorStaminaHud.Run'} 'StaminaValidate'{'ValidateStaminaHud.Run'} 'HealthAuthor'{'AuthorHealthHud.Run'} 'HealthValidate'{'AuthorHealthHud.Validate'}}
$hudArgs=@('-batchmode','-quit','-projectPath',('"'+$hudStage+'"'),'-executeMethod',$hudMethod,'-logFile',('"'+$hudStage+'/Logs/Hud'+$Mode+'.log"'))
$hudProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $hudArgs -WindowStyle Hidden -PassThru
$hudProcess.WaitForExit()
Write-Output "HUD $Mode exit: $($hudProcess.ExitCode)"
exit $hudProcess.ExitCode
