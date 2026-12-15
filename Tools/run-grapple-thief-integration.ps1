param([ValidateSet('Author','Validate','Probe')][string]$Mode='Author')
$ErrorActionPreference='Stop'
$grappleRoot=Split-Path $PSScriptRoot -Parent
$grappleStage=Join-Path $grappleRoot '.utmp/grapple-thief-model-unity'
$grappleReport=Join-Path $grappleRoot 'Artifacts/GrappleThief/Integration'
if($Mode -eq 'Author') {
    Copy-Item -LiteralPath (Join-Path $grappleReport 'Before/GrapplerThief.prefab') -Destination (Join-Path $grappleStage 'Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab') -Force
    $grappleGeneratedAnimations=Join-Path $grappleStage 'Assets/_Project/Animations/Thieves/GrappleThief'
    if(Test-Path -LiteralPath $grappleGeneratedAnimations) {
        foreach($grappleGeneratedFile in Get-ChildItem -LiteralPath $grappleGeneratedAnimations -File) {
            if($grappleGeneratedFile.Name -match '\.(anim|controller)(\.meta)?$') {Remove-Item -LiteralPath $grappleGeneratedFile.FullName}
        }
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Unity/IntegrateGrappleThief.cs') -Destination (Join-Path $grappleStage 'Assets/Editor/IntegrateGrappleThief.cs') -Force
$grappleMethod=switch($Mode){'Author' {'IntegrateGrappleThief.Run'} 'Validate' {'IntegrateGrappleThief.Check'} 'Probe' {'IntegrateGrappleThief.Probe'}}
$grappleArgs=@('-batchmode','-force-d3d11','-projectPath',('"'+$grappleStage+'"'),'-executeMethod',$grappleMethod,'-grappleReport',('"'+$grappleReport+'"'),'-logFile',('"'+(Join-Path $grappleReport ('UnityBatch-'+$Mode+'.log'))+'"'))
$grappleProcess=Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $grappleArgs -WindowStyle Hidden -PassThru
$grappleProcess.WaitForExit()
Write-Output "Grapple thief authoring exit code: $($grappleProcess.ExitCode)"
exit $grappleProcess.ExitCode
