[CmdletBinding()]
param(
    [int]$Seed = 12345,
    [ValidateRange(1,10000)][int]$Runs = 1,
    [ValidateSet('delivery','chapter','region')][string]$Mode = 'region',
    [ValidateSet('balanced','cautious','ambitious','afk','distraction','rotate')][string]$Profile = 'balanced',
    [ValidateRange(10,86400)][int]$Timeout = 3600,
    [ValidateRange(5,3600)][int]$Stall = 90,
    [ValidateRange(0,5)][int]$Retries = 0,
    [switch]$Capture,
    [string]$Unity
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ((Get-Content "$root/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity = "C:/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe" }
if (!(Test-Path -LiteralPath $Unity)) { throw "Unity $version missing. Supply -Unity with its executable path." }
$project = Join-Path $root 'Temp/PlaytesterProject'
$report = Join-Path $root ("Logs/Playtester/" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Force -Path $report,$project | Out-Null
Write-Host "Results in $report"
$lock = [IO.File]::Open("$project/runner.lock",'OpenOrCreate','ReadWrite','None')
try {
    if (Test-Path "$project/Temp/UnityLockfile") { throw "Test copy is already running or was interrupted. Check $project." }
    foreach ($dir in 'Assets','ProjectSettings','Packages') {
        robocopy "$root/$dir" "$project/$dir" /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 /MT:8 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Staging failed for $dir" }
    }
    # Prefer locally installed packages for offline batch runs.
    $manifest = Get-Content "$root/Packages/manifest.json" -Raw | ConvertFrom-Json
    Get-ChildItem "$root/Library/PackageCache" -Directory -ErrorAction SilentlyContinue | ForEach-Object {
        $name = $_.Name.Split('@')[0]
        if (!(Test-Path "$root/Packages/$name") -and (Test-Path "$($_.FullName)/package.json")) {
            $manifest.dependencies | Add-Member -Force -NotePropertyName $name -NotePropertyValue ("file:" + $_.FullName.Replace('\','/'))
        }
    }
    $manifest | ConvertTo-Json -Depth 8 | Set-Content "$project/Packages/manifest.json" -Encoding utf8
    $profiles = 'balanced','cautious','ambitious','afk','distraction'
    $failed = $false
    for ($i = 0; $i -lt $Runs; $i++) {
        $style = if ($Profile -eq 'rotate') { $profiles[$i % $profiles.Count] } else { $Profile.ToLowerInvariant() }
        for ($attempt = 0; $attempt -le $Retries; $attempt++) {
            $folder = Join-Path $report "$($Seed+$i)-$attempt"
            New-Item -ItemType Directory -Path $folder | Out-Null
            $config = @{seed=($Seed+$i);mode=$Mode.ToLowerInvariant();profile=$style;timeout=$Timeout;stall=$Stall;capture=$Capture.IsPresent}
            $config | ConvertTo-Json | Set-Content "$folder/config.json" -Encoding utf8
            $graphics = if ($Capture) { '-force-d3d11' } else { '-nographics' }
            $arguments = "-batchmode $graphics -projectPath `"$project`" -executeMethod CouchGuys.Testing.SuburbsPlaytest.Run -playtestConfig `"$folder/config.json`" -logFile `"$folder/unity.log`""
            Write-Host "Seed $($config.seed) $style $Mode attempt $attempt"
            $process = Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $arguments -PassThru
            $startup = if ($i -eq 0 -and $attempt -eq 0) { 900 } else { 180 }
            if (!$process.WaitForExit(($Timeout + $startup) * 1000)) {
                $process.Kill()
                $process.WaitForExit()
            }
            if (!(Test-Path "$folder/result.json")) {
                @{outcome='error';reason="Unity ended without results (exit $($process.ExitCode)). See unity.log";phase='runner';seed=$config.seed;profile=$style;mode=$config.mode} |
                    ConvertTo-Json | Set-Content "$folder/result.json" -Encoding utf8
            }
            $result = Get-Content "$folder/result.json" -Raw | ConvertFrom-Json
            Write-Host "$($result.outcome) $($result.reason)"
            if ($result.phase -eq 'runner') {
                & "$PSScriptRoot/PlaytestReport.ps1" -Folder $report
                throw "Unity startup or process failure. Check $folder/unity.log"
            }
            if ($result.outcome -eq 'passed') { break }
            $failed = $true
        }
    }
    & "$PSScriptRoot/PlaytestReport.ps1" -Folder $report
    if ($failed) { exit 2 }
    exit 0
} finally { $lock.Dispose() }

