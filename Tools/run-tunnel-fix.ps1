$ErrorActionPreference='Stop'
$tunnelRoot=Split-Path $PSScriptRoot -Parent
$tunnelStage=Join-Path $tunnelRoot 'Artifacts/TunnelFix/BatchProject'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorTunnelFix.cs') -Destination (Join-Path $tunnelStage 'Assets/Editor/AuthorTunnelFix.cs')
Copy-Item -LiteralPath (Join-Path $tunnelRoot 'Assets/_Project/Scripts/Gameplay/Vehicles/GetawayRoadRouter.cs') -Destination (Join-Path $tunnelStage 'Assets/_Project/Scripts/Gameplay/Vehicles/GetawayRoadRouter.cs')
$tunnelArgs=@('-batchmode','-force-d3d11','-licensingIpc','LicenseClient-Jaden-6000.3.11','-projectPath',('"'+$tunnelStage+'"'),'-executeMethod','AuthorTunnelFix.Run','-logFile',('"'+$tunnelStage+'/Logs/Author.log"'))
$tunnelProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $tunnelArgs -WindowStyle Hidden -PassThru
Write-Output "Tunnel batch PID $($tunnelProcess.Id)"
$tunnelProcess.WaitForExit()
if($tunnelProcess.ExitCode -ne 0){throw "Tunnel batch failed: $tunnelStage/Logs/Author.log"}
Copy-Item -LiteralPath (Join-Path $tunnelStage 'Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_Tunnel.prefab') -Destination (Join-Path $tunnelRoot 'Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_Tunnel.prefab')
$tunnelMaterials='Assets/_Project/Materials/Environment/Tunnel'
Get-ChildItem -LiteralPath (Join-Path $tunnelStage $tunnelMaterials) -File | Where-Object {$_.Name -match '^Tunnel(Darkness|OpaqueDarkness|Mountain)'} | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path (Join-Path $tunnelRoot $tunnelMaterials) $_.Name)
}
$tunnelScreens=Join-Path $tunnelRoot 'Artifacts/TunnelFix/Screenshots'
New-Item -ItemType Directory -Path $tunnelScreens -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $tunnelStage 'Screenshots') -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $tunnelScreens $_.Name) }
Select-String -LiteralPath (Join-Path $tunnelStage 'Logs/Author.log') -Pattern 'PASS:' | Select-Object -Last 5
