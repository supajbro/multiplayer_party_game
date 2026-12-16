$ErrorActionPreference='Stop'
$projectRoot=(Get-Location).Path
$validation=Join-Path $projectRoot 'Temp/RocketThiefTankValidation'
$materialDir='Assets/_Project/Materials/Vehicles/RocketThiefTank'
New-Item -ItemType Directory -Force $materialDir | Out-Null
$template=Get-Content 'Assets/_Project/Prefabs/Weapons/RocketLauncher/Materials/RL_Blue.mat' -Raw
$definitions=@{
 RTT_Cobalt=@('0.008, g: 0.09, b: 0.62','0, g: 0, b: 0');
 RTT_Red=@('0.75, g: 0.018, b: 0.025','0, g: 0, b: 0');
 RTT_RacingWhite=@('0.91, g: 0.95, b: 1','0, g: 0, b: 0');
 RTT_HoverCyan=@('0.001, g: 0.55, b: 0.75','0.002, g: 1.1, b: 1.5');
 RTT_Headlight=@('1, g: 0.77, b: 0.28','3, g: 2.31, b: 0.84')
}
foreach($name in $definitions.Keys){
 $text=$template.Replace('m_Name: RL_Blue',"m_Name: $name")
 $text=$text -replace '_BaseColor: \{[^}]+\}',("_BaseColor: {r: "+$definitions[$name][0]+", a: 1}")
 $text=$text -replace '_EmissionColor: \{[^}]+\}',("_EmissionColor: {r: "+$definitions[$name][1]+", a: 1}")
 Set-Content "$materialDir/$name.mat" $text
 if(!(Test-Path "$materialDir/$name.mat.meta")){Set-Content "$materialDir/$name.mat.meta" ("fileFormatVersion: 2`nguid: "+[guid]::NewGuid().ToString('N')+"`nNativeFormatImporter:`n  externalObjects: {}`n  mainObjectFileID: 2100000`n  userData: `n  assetBundleName: `n  assetBundleVariant: ")}
}
New-Item -ItemType Directory -Force "$validation/Assets/Editor","$validation/Packages","$validation/ProjectSettings","$validation/$materialDir","$validation/Assets/_Project/Models/Vehicles/RocketThiefTank" | Out-Null
Set-Content "$validation/Packages/manifest.json" '{"dependencies":{}}'
Copy-Item ProjectSettings/ProjectVersion.txt "$validation/ProjectSettings/ProjectVersion.txt"
Copy-Item ArtSource/Vehicles/RocketThiefTank/AuthorUnity.cs "$validation/Assets/Editor/AuthorUnity.cs"
Copy-Item "$materialDir/*" "$validation/$materialDir"
Copy-Item Assets/_Project/Models/Vehicles/RocketThiefTank/RocketThiefTank.fbx "$validation/Assets/_Project/Models/Vehicles/RocketThiefTank/"
$shared='Assets/_Project/Prefabs/Weapons/RocketLauncher/Materials'
foreach($pair in @(@('RL_Navy','RL_DarkNavy'),@('RL_Bore','RL_BoreDark'),@('RL_Amber','RL_SightAmber'),@('RL_Yellow','RL_Yellow'))){
 Copy-Item "$shared/$($pair[0]).mat" "$validation/$materialDir/$($pair[1]).mat"
 Copy-Item "$shared/$($pair[0]).mat.meta" "$validation/$materialDir/$($pair[1]).mat.meta"
 $text=(Get-Content "$validation/$materialDir/$($pair[1]).mat" -Raw).Replace("m_Name: $($pair[0])","m_Name: $($pair[1])")
 Set-Content "$validation/$materialDir/$($pair[1]).mat" $text
}
$unityProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList @('-batchmode','-nographics','-projectPath',('"'+$validation+'"'),'-executeMethod','RocketTankAuthor.Build','-quit','-logFile',('"'+$projectRoot+'/ArtSource/Vehicles/RocketThiefTank/unity_validation.log"')) -WindowStyle Hidden -PassThru -Wait
if($unityProcess.ExitCode -ne 0){throw "Unity authoring failed: $LASTEXITCODE"}
Copy-Item "$validation/Assets/_Project/Models/Vehicles/RocketThiefTank/RocketThiefTank.fbx.meta" 'Assets/_Project/Models/Vehicles/RocketThiefTank/'
New-Item -ItemType Directory -Force Assets/_Project/Prefabs/Enemies | Out-Null
Copy-Item "$validation/Assets/_Project/Prefabs/Enemies/RocketThiefTank.prefab*" 'Assets/_Project/Prefabs/Enemies/'
Copy-Item "$validation/validation.txt" 'ArtSource/Vehicles/RocketThiefTank/'

