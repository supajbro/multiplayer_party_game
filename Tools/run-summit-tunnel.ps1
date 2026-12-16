$ErrorActionPreference='Stop'
$summitRoot=Split-Path $PSScriptRoot -Parent
$summitStage=Join-Path $summitRoot 'Artifacts/TunnelFix/BatchProject'
foreach($summitSource in @('Scripts/ProceduralGeneration/SummitTunnelGeometry.cs','Scripts/ProceduralGeneration/NeighbourhoodBorderGenerator.cs','Scripts/ProceduralGeneration/NeighbourhoodGenerator.PerimeterProgression.cs','Settings/Regions/Region_Suburbs.asset','Resources/Region_Suburbs_Menu.asset')) {
    $summitRelative='Assets/_Project/'+$summitSource
    Copy-Item -LiteralPath (Join-Path $summitRoot $summitRelative) -Destination (Join-Path $summitStage $summitRelative)
    $summitMeta=Join-Path $summitRoot ($summitRelative+'.meta')
    if(Test-Path -LiteralPath $summitMeta){Copy-Item -LiteralPath $summitMeta -Destination (Join-Path $summitStage ($summitRelative+'.meta'))}
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/AuthorSummitTunnel.cs') -Destination (Join-Path $summitStage 'Assets/Editor/AuthorSummitTunnel.cs')
$summitRoadMaterials='Assets/_Project/Materials/Toon/Generated'
New-Item -ItemType Directory -Path (Join-Path $summitStage $summitRoadMaterials) -Force | Out-Null
foreach($summitMaterial in @('Roads_M_Road_Asphalt_f031eda2_1244719857647534795.mat','Roads_M_Road_WhitePaint_f031eda2_643939160564742568.mat')) {
    foreach($summitSuffix in @('','.meta')) {
        $summitRelative=$summitRoadMaterials+'/'+$summitMaterial+$summitSuffix
        Copy-Item -LiteralPath (Join-Path $summitRoot $summitRelative) -Destination (Join-Path $summitStage $summitRelative)
    }
}
$summitArgs=@('-batchmode','-force-d3d11','-licensingIpc','LicenseClient-Jaden-6000.3.11','-projectPath',('"'+$summitStage+'"'),'-executeMethod','AuthorSummitTunnel.Run','-logFile',('"'+$summitStage+'/Logs/Summit.log"'))
$summitProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $summitArgs -WindowStyle Hidden -PassThru
Write-Output "Summit batch PID $($summitProcess.Id)"
$summitProcess.WaitForExit()
if($summitProcess.ExitCode -ne 0){throw "Summit batch failed: $summitStage/Logs/Summit.log"}
foreach($summitRelative in @('Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_SummitTunnel.prefab','Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_SummitTunnel.prefab.meta')) {
    Copy-Item -LiteralPath (Join-Path $summitStage $summitRelative) -Destination (Join-Path $summitRoot $summitRelative)
}
# Apply only the summit reference, preserving source region formatting and other settings.
foreach($summitRelative in @('Assets/_Project/Settings/Regions/Region_Suburbs.asset','Assets/_Project/Resources/Region_Suburbs_Menu.asset')) {
    $summitRegionPath=Join-Path $summitRoot $summitRelative
    $summitRegionText=[IO.File]::ReadAllText($summitRegionPath)
    $summitReference=[regex]::Match([IO.File]::ReadAllText((Join-Path $summitStage $summitRelative)),'(?m)^    SummitGatewayPrefab:.*$').Value
    $summitRegionText=[regex]::Replace($summitRegionText,'(?m)^    SummitGatewayPrefab:.*$',$summitReference)
    [IO.File]::WriteAllText($summitRegionPath,$summitRegionText,[Text.UTF8Encoding]::new($false))
}
Get-ChildItem -LiteralPath (Join-Path $summitStage 'Assets/_Project/Models/Environment/Tunnel') -File | Where-Object {$_.Name -like 'SummitTunnel*'} | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path (Join-Path $summitRoot 'Assets/_Project/Models/Environment/Tunnel') $_.Name)
}
$summitScreens=Join-Path $summitRoot 'Artifacts/SummitTunnel/Screenshots'
New-Item -ItemType Directory -Path $summitScreens -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $summitStage 'SummitScreenshots') -File | ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $summitScreens $_.Name)}
Select-String -LiteralPath (Join-Path $summitStage 'Logs/Summit.log') -Pattern 'PASS:'
