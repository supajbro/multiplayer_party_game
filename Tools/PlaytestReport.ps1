# Rebuild the report from completed runs without launching Unity.
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
$folderPath = (Resolve-Path -LiteralPath $Folder).Path
$rows = @()
$jobs = @()
$findings = @()
foreach ($file in Get-ChildItem -LiteralPath $folderPath -Filter result.json -Recurse -File | Sort-Object FullName) {
    $dir = $file.DirectoryName
    $key = $file.Directory.Name
    $r = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
    $rows += $r | Select-Object seed,actualSeed,profile,mode,outcome,phase,reason,deliveries,failed,chapterCount,chapterComplete,summit,balance,seconds,errors,editorErrors,worstFrameMs,@{n='run';e={$key}}
    $trace = Join-Path $dir 'trace.jsonl'
    if ($r.outcome -ne 'passed') {
        $rank = if ($r.outcome -eq 'error' -or $r.errors) { 1 } else { 2 }
        $reason = $r.reason -replace '\s+', ' '
        $findings += "$rank. [$key]($key/result.json) $($r.outcome) during $($r.phase). $reason"
    }
    if (!(Test-Path -LiteralPath $trace)) { continue }
    $samples = @(Get-Content -LiteralPath $trace | ForEach-Object { $_ | ConvertFrom-Json })
    $events = if (Test-Path "$dir/events.txt") { Get-Content "$dir/events.txt" }
    foreach ($group in ($samples | Where-Object { $_.id -gt 0 } | Group-Object id)) {
        $first = $group.Group[0]
        $last = $group.Group[-1]
        $id = $first.id
        $resolution = if ($events -match "Job $id delivered ") { 'delivered' }
            elseif ($events -match "Job $id failed ") { 'failed' } else { 'incomplete' }
        $carried = @($group.Group | Where-Object { $_.actions -contains 'CarryCouch' })
        $transport = @($group.Group | Where-Object { $_.status -eq 'Transport' })
        $closest = ($transport | Where-Object { $_.distance -ge 0 } | Measure-Object distance -Minimum).Minimum
        $pickup = if ($carried.Count) { [math]::Round($carried[0].seconds - $first.seconds,1) }
        $duration = [math]::Round($last.seconds - $first.seconds,1)
        $jobs += [pscustomobject]@{
            run=$key; job=$id; tier=$first.tier; destination=$first.destination; outcome=$resolution
            observedSeconds=$duration; firstCarrySeconds=$pickup; closestMetres=$closest
            remainingSeconds=$last.remaining; balanceBeforeResolution=$last.balance
        }
        if ($resolution -eq 'failed') { $findings += "2. [$key]($key/events.txt) Job $id failed at $($first.destination)." }
        if ($transport.Count -gt 0) {
            $waiting = $transport[0].seconds
            $longest = 0
            foreach ($sample in $transport) {
                if ($sample.actions -contains 'CarryCouch') { $waiting = $sample.seconds }
                $longest = [math]::Max([double]$longest, [double]($sample.seconds - $waiting))
            }
            if ($longest -ge 15) {
                $findings += "3. [$key]($key/trace.jsonl) Job $id had $([int]$longest)s with no bot in CarryCouch during transport. Check approach paths, combat and dropped cargo."
            }
            if ($resolution -eq 'incomplete') {
                $states = $last.actions -join ', '
                $findings += "2. [$key]($key/trace.jsonl) Job $id ended at $([int]$last.distance) m from $($first.destination) with $([int]$last.remaining) s left. Bot states were $states."
            }
        }
    }
}
if (!$rows.Count) { throw 'No completed runs found' }
$rows | Export-Csv "$folderPath/summary.csv" -Encoding utf8
if ($jobs.Count) { $jobs | Export-Csv "$folderPath/deliveries.csv" -Encoding utf8 }
$passed = @($rows | Where-Object outcome -eq passed).Count
@(
    '# Suburbs playtest'
    ''
    "$passed of $($rows.Count) attempts passed. Retries count separately."
    ''
    'See [run details](summary.csv) and the per-run Unity logs. Timings use wall time in batch mode.'
    ''
    '## Review queue'
    ''
    'Priority 1 covers errors, 2 covers blocked or failed runs, and 3 flags possible gameplay friction. A bot stall alone does not establish a game bug.'
    ''
    if ($findings.Count) { $findings | Sort-Object | ForEach-Object { "- P$_" } } else { 'No flags.' }
    if ($jobs.Count) {
        ''
        '## Delivery balance'
        ''
        '[Delivery details](deliveries.csv) use half-second samples. The closest distance is measured to the drop point.'
        ''
        '| Tier | Delivered | Failed | Incomplete | Mean observed seconds for successes |'
        '| --- | ---: | ---: | ---: | ---: |'
        foreach ($tier in ($jobs | Group-Object tier | Sort-Object Name)) {
            $wins = @($tier.Group | Where-Object outcome -eq delivered)
            $losses = @($tier.Group | Where-Object outcome -eq failed).Count
            $average = if ($wins.Count) { [math]::Round(($wins | Measure-Object observedSeconds -Average).Average,1) } else { '-' }
            "| $($tier.Name) | $($wins.Count) | $losses | $($tier.Count-$wins.Count-$losses) | $average |"
        }
    }
) | Set-Content "$folderPath/report.md" -Encoding utf8

