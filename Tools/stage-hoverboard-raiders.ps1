$ErrorActionPreference='Stop'
$raiderRoot=Split-Path $PSScriptRoot -Parent
$raiderStage=Join-Path $raiderRoot 'Temp/RailgunGameplay'
foreach($name in @('HoverboardRaider.cs','HoverboardRaiderSpawnSettings.cs','EnemySpawnManager.HoverboardRaiders.cs')) {
 $meta=Join-Path $raiderRoot "Assets/_Project/Scripts/Gameplay/Enemies/$name.meta"
 if(!(Test-Path -LiteralPath $meta)){[IO.File]::WriteAllText($meta,"fileFormatVersion: 2`nguid: $([guid]::NewGuid().ToString('N'))`n")}
}
foreach($source in Get-ChildItem -LiteralPath (Join-Path $raiderRoot 'Assets/_Project/Scripts') -Recurse -File) {
 if($source.FullName -match '[\\/]Editor[\\/]' -or $source.Extension -notin @('.cs','.meta')){continue}
 $relative=$source.FullName.Substring($raiderRoot.Length+1)
 $target=Join-Path $raiderStage $relative
 [IO.Directory]::CreateDirectory((Split-Path $target -Parent))|Out-Null
 Copy-Item -LiteralPath $source.FullName -Destination $target -Force
}
# Current gameplay recording types reference the optional CaptureAndPromote runtime assembly.
foreach($source in Get-ChildItem -LiteralPath (Join-Path $raiderRoot 'Assets/CaptureAndPromote/Runtime') -File) {
 $target=Join-Path $raiderStage $source.FullName.Substring($raiderRoot.Length+1)
 [IO.Directory]::CreateDirectory((Split-Path $target -Parent))|Out-Null
 Copy-Item -LiteralPath $source.FullName -Destination $target -Force
}
$raiderMap=@{}
foreach($metaPath in (& rg --files Assets -g '*.meta')) {
 $full=Join-Path $raiderRoot $metaPath
 $value=[IO.File]::ReadAllText($full)
 if($value -match '(?m)^guid: ([a-f0-9]{32})'){$raiderMap[$Matches[1]]=$full.Substring(0,$full.Length-5)}
}
$raiderQueue=[Collections.Generic.Queue[string]]::new()
foreach($seed in @('Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab','Assets/_Project/Prefabs/Enemies/Thief_Pistol.prefab','Assets/_Project/Prefabs/Enemies/Thief_AssaultRifle.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Resources/SoloNetworkBootstrap.prefab','Assets/_Project/Resources/SteamMultiplayerBootstrap.prefab','Assets/_Project/Resources/PersistentAudio.asset','Assets/_Project/Resources/WeaponAudio/WeaponAudioSettings.asset','Assets/_Project/Resources/UI/UIButtonAudioSettings.asset','Assets/_Project/Settings/Delivery/EasyDelivery.asset','Assets/_Project/Settings/Delivery/MediumDelivery.asset','Assets/_Project/Settings/Delivery/HardDelivery.asset')){$raiderQueue.Enqueue((Join-Path $raiderRoot $seed))}
$raiderSeen=[Collections.Generic.HashSet[string]]::new()
while($raiderQueue.Count -gt 0) {
 $source=$raiderQueue.Dequeue()
 if(!$raiderSeen.Add($source) -or !(Test-Path -LiteralPath $source -PathType Leaf)){continue}
 foreach($file in @($source,($source+'.meta'))) {
  if(!(Test-Path -LiteralPath $file)){continue}
  $target=Join-Path $raiderStage $file.Substring($raiderRoot.Length+1)
  [IO.Directory]::CreateDirectory((Split-Path $target -Parent))|Out-Null
  Copy-Item -LiteralPath $file -Destination $target -Force
  if([IO.Path]::GetExtension($file) -in @('.meta','.prefab','.asset','.mat','.controller','.anim','.overrideController','.shader','.shadergraph')) {
   foreach($match in [regex]::Matches([IO.File]::ReadAllText($file),'guid: ([a-f0-9]{32})')) {
    $guid=$match.Groups[1].Value
    if($raiderMap.ContainsKey($guid)){$raiderQueue.Enqueue($raiderMap[$guid])}
   }
  }
 }
}
foreach($name in @('AuthorHoverboardRaiders','ValidateHoverboardRaiders')) {
 $source=Join-Path $PSScriptRoot "Unity/$name.cs"
 if(Test-Path -LiteralPath $source){Copy-Item -LiteralPath $source -Destination (Join-Path $raiderStage "Assets/Editor/$name.cs") -Force}
}
Write-Output "Staged runtime scripts and $($raiderSeen.Count) dependency assets."
