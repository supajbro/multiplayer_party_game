$ErrorActionPreference='Stop'
$smokeRoot=Split-Path $PSScriptRoot -Parent
$smokeStage=Join-Path $smokeRoot 'Temp/RailgunGameplay'
$index=@{}
foreach($meta in Get-ChildItem (Join-Path $smokeRoot 'Assets') -Recurse -File -Filter '*.meta') {
    $match=[regex]::Match([IO.File]::ReadAllText($meta.FullName),'(?m)^guid: ([a-f0-9]{32})')
    if($match.Success){$index[$match.Groups[1].Value]=$meta.FullName.Substring(0,$meta.FullName.Length-5)}
}
$pending=[Collections.Generic.Stack[string]]::new()
foreach($relative in @('Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Prefabs/Equipment/Jetpack/JetpackCube.prefab','Assets/_Project/Resources/Equipment/Jetpack.asset','Assets/_Project/Resources/SoloNetworkBootstrap.prefab')){$pending.Push((Join-Path $smokeRoot $relative))}
$seen=[Collections.Generic.HashSet[string]]::new()
while($pending.Count){
    $source=$pending.Pop()
    if(!$seen.Add($source) -or !(Test-Path -LiteralPath $source -PathType Leaf)){continue}
    $dest=Join-Path $smokeStage $source.Substring($smokeRoot.Length+1)
    New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
    Copy-Item -LiteralPath $source -Destination $dest -Force
    $content=''
    if(Test-Path -LiteralPath ($source+'.meta')){Copy-Item -LiteralPath ($source+'.meta') -Destination ($dest+'.meta') -Force; $content=[IO.File]::ReadAllText($source+'.meta')}
    if([IO.Path]::GetExtension($source) -in @('.prefab','.asset','.mat','.controller','.overrideController')){$content += [IO.File]::ReadAllText($source)}
    foreach($m in [regex]::Matches($content,'guid: ([a-f0-9]{32})')){if($index.ContainsKey($m.Groups[1].Value)){$pending.Push($index[$m.Groups[1].Value])}}
}
Copy-Item -LiteralPath (Join-Path $smokeRoot 'Assets/JMO Assets') -Destination (Join-Path $smokeStage 'Assets') -Recurse -Force
foreach($source in Get-ChildItem (Join-Path $smokeRoot 'Assets/_Project/Scripts') -Recurse -File){
    if($source.FullName -match '[\\/]Editor[\\/]'){continue}
    $dest=Join-Path $smokeStage $source.FullName.Substring($smokeRoot.Length+1)
    New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
    Copy-Item -LiteralPath $source.FullName -Destination $dest -Force
}
foreach($name in @('AuthorJetpackSmoke','ReviewJetpackSmoke')){Copy-Item (Join-Path $PSScriptRoot "Unity/$name.cs") (Join-Path $smokeStage "Assets/Editor/$name.cs") -Force}
Write-Output "Staged $($seen.Count) jetpack dependencies"
