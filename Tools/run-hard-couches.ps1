param([ValidateSet('Author','Review','Validate','Tests')][string]$Mode='Validate')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $root 'Temp/MediumCouchesAuthoring'
foreach($name in @('HardCouchReview','HardCouchBatchValidation')) {
  $source=Join-Path $PSScriptRoot "Unity/$name.cs"
  if(Test-Path -LiteralPath $source) {Copy-Item -LiteralPath $source -Destination (Join-Path $stage "Assets/Editor/$name.cs") -Force}
}
if($Mode -eq 'Tests') {
  New-Item -ItemType Directory -Path (Join-Path $stage 'Tools/Blender/Exports/EasyCouches') -Force | Out-Null
  foreach($name in @('EasyCouchAssetTests','MediumCouchAssetTests','HardCouchAssetTests')) {
    Copy-Item -LiteralPath (Join-Path $root "Assets/_Project/Tests/Editor/$name.cs") -Destination (Join-Path $stage "Assets/Editor/$name.cs") -Force
  }
  Copy-Item -LiteralPath (Join-Path $root 'Assets/_Project/Scripts/Editor/EasyCouchAuthoring.cs') -Destination (Join-Path $stage 'Assets/Editor/EasyCouchAuthoring.cs') -Force
  $batchArgs=@('-batchmode','-nographics','-projectPath',('"'+$stage+'"'),'-runTests','-testPlatform','EditMode','-testFilter','"CouchGuys.Tests.Editor.EasyCouchAssetTests;CouchGuys.Tests.Editor.MediumCouchAssetTests;CouchGuys.Tests.Editor.HardCouchAssetTests"','-testResults',('"'+(Join-Path $stage 'Artifacts/HardCouches/EditModeTests.xml')+'"'),'-logFile',('"'+(Join-Path $stage "Logs/HardCouches-$Mode.log")+'"'))
} else {
  $method=switch($Mode) {'Author' {'CouchGuys.Editor.HardCouchAuthoring.BatchAuthor'} 'Review' {'HardCouchReview.Run'} 'Validate' {'HardCouchBatchValidation.Run'}}
  $batchArgs=@('-batchmode','-projectPath',('"'+$stage+'"'),'-executeMethod',$method,'-logFile',('"'+(Join-Path $stage "Logs/HardCouches-$Mode.log")+'"'))
}
$batch=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $batchArgs -WindowStyle Hidden -PassThru
$batch.WaitForExit()
Write-Output "Hard couch $Mode exit code: $($batch.ExitCode)"
exit $batch.ExitCode
