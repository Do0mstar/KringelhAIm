# Serienlauf der Leistungsmatrix (P0c): Karten x Threadlimits x Wiederholungen.
# Jeder Messlauf ist ein frischer Prozess; Laeufe laufen nacheinander, die Reihenfolge der Limits
# rotiert zwischen den Wiederholungen. Gueltige Ergebnisse werden uebersprungen, fehlende oder
# ungueltige ergaenzt (nach Unterbrechung einfach erneut starten).
#
#   powershell -ExecutionPolicy Bypass -File tools/leistung/benchmark.ps1
#   ... -Maps 192x128 -Limits "1,4" -Repeats 1 -SkipDiagnostic
param(
    [string]$Exe = "",
    [string]$OutDir = "",
    [string]$Maps = "64x64,128x128,192x128,256x256,512x512",
    [string]$Limits = "1,2,4,8,16",
    [int]$Repeats = 5,
    [int]$Days = 4,
    [int]$Seed = 1337,
    [int]$Tempo = 100,
    [switch]$SkipDiagnostic,
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
if (-not $Exe) { $Exe = Join-Path $root "tools\Kringelheim.Runner\bin\Release\net8.0\Kringelheim.Runner.exe" }
if (-not (Test-Path $Exe)) { throw "Runner nicht gefunden: $Exe (erst dotnet build -c Release)" }
if (-not $OutDir) { $OutDir = Join-Path $root "messungen\p0c" }
$runsDir = Join-Path $OutDir "runs"
$logsDir = Join-Path $OutDir "logs"
New-Item -ItemType Directory -Force -Path $runsDir, $logsDir | Out-Null

$limitList = @()
foreach ($token in ($Limits -split "[,; ]+")) {
    $t = $token.Trim()
    if ($t) { $limitList += [int]$t }
}
$limitList = @($limitList | Sort-Object -Unique)
$processorCount = [Environment]::ProcessorCount
$effectiveLimits = @($limitList | Where-Object { $_ -le $processorCount } | Sort-Object -Unique)
if (($limitList | Measure-Object -Maximum).Maximum -gt $processorCount -and $effectiveLimits -notcontains $processorCount) {
    $effectiveLimits = @($effectiveLimits + $processorCount | Sort-Object -Unique)
}
$skipped = @($limitList | Where-Object { $_ -gt $processorCount })
"Runner: $Exe" | Out-File (Join-Path $OutDir "lauf.txt") -Encoding utf8
"Datum: $(Get-Date -Format o)" | Out-File (Join-Path $OutDir "lauf.txt") -Append -Encoding utf8
"Prozessoren: $processorCount; wirksame Limits: $($effectiveLimits -join ', '); ausgelassen (ueber Prozessorenzahl): $(if ($skipped) { $skipped -join ', ' } else { 'keine' })" |
    Out-File (Join-Path $OutDir "lauf.txt") -Append -Encoding utf8

$mapList = @()
foreach ($token in ($Maps -split ",")) {
    $t = $token.Trim()
    if (-not $t) { continue }
    if ($t -notmatch "^(\d+)x(\d+)$") { throw "Karte ungueltig: $t (erwartet BxH)" }
    $mapList += [pscustomobject]@{ Name = $t; Width = [int]$Matches[1]; Depth = [int]$Matches[2] }
}

function Test-RunValid {
    param([string]$Json, $Map, [int]$Limit, [bool]$Diagnostic)
    if (-not (Test-Path $Json)) { return $false }
    try {
        $j = Get-Content $Json -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($j.schema -ne "kringelheim.leistung/1") { return $false }
        if ([int]$j.config.width -ne $Map.Width -or [int]$j.config.depth -ne $Map.Depth) { return $false }
        if ([int]$j.config.seed -ne $Seed -or [int]$j.config.days -ne $Days) { return $false }
        if ([int]$j.config.thread_limit_effective -ne $Limit) { return $false }
        if ([bool]$j.config.diagnostic -ne $Diagnostic) { return $false }
        if ([double]$j.measurement.ms_per_tick -le 0) { return $false }
        if (-not $j.world.checksum_end) { return $false }
        if ($Diagnostic -and $null -eq $j.measurement.tick_ms) { return $false }
        if ($Diagnostic -and $null -eq $j.participation) { return $false }
        return $true
    } catch { return $false }
}

function Invoke-Run {
    param($Map, [int]$Limit, [string]$Tag, [bool]$Diagnostic)
    $stem = "$($Map.Name)-k$Limit-$Tag"
    $json = Join-Path $runsDir "$stem.json"
    $md = Join-Path $runsDir "$stem.md"
    if (-not $Force -and (Test-RunValid -Json $json -Map $Map -Limit $Limit -Diagnostic $Diagnostic)) {
        return "skip"
    }
    if (Test-Path $json) { Remove-Item $json -Force }
    if (Test-Path $md) { Remove-Item $md -Force }
    $out = Join-Path $logsDir "$stem.out.log"
    $err = Join-Path $logsDir "$stem.err.log"
    $argList = @(
        "leistung", "--breite", "$($Map.Width)", "--tiefe", "$($Map.Depth)", "--seed", "$Seed",
        "--tage", "$Days", "--tempo", "$Tempo", "--kerne", "$Limit",
        "--ausgabe", $md, "--rohdaten", $json
    )
    if ($Diagnostic) { $argList += "--diagnose" }
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $Exe -ArgumentList $argList -PassThru -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err
    $null = $p.Handle   # sonst liefert ExitCode unter Windows PowerShell 5.1 leer
    $p.WaitForExit()
    $sw.Stop()
    $code = $p.ExitCode
    $secs = [math]::Round($sw.Elapsed.TotalSeconds, 1)
    $ok = ($code -eq 0) -and (Test-RunValid -Json $json -Map $Map -Limit $Limit -Diagnostic $Diagnostic)
    "$(Get-Date -Format o) $stem exit=$code wall_s=$secs ok=$ok" | Out-File (Join-Path $OutDir "runs.log") -Append -Encoding utf8
    if (-not $ok) {
        "$(Get-Date -Format o) $stem exit=$code wall_s=$secs FEHLER (siehe logs/$stem.err.log)" | Out-File (Join-Path $OutDir "errors.log") -Append -Encoding utf8
        return "fail"
    }
    return "ok"
}

$total = 0; $done = 0; $skippedValid = 0; $failed = 0
$plan = New-Object System.Collections.ArrayList
foreach ($map in $mapList) {
    for ($rep = 1; $rep -le $Repeats; $rep++) {
        $n = $effectiveLimits.Count
        for ($k = 0; $k -lt $n; $k++) {
            $limit = $effectiveLimits[($k + ($rep - 1)) % $n]
            [void]$plan.Add([pscustomobject]@{ Map = $map; Limit = $limit; Tag = "r$rep"; Diagnostic = $false })
        }
    }
}
if (-not $SkipDiagnostic) {
    foreach ($map in $mapList) {
        foreach ($limit in $effectiveLimits) {
            [void]$plan.Add([pscustomobject]@{ Map = $map; Limit = $limit; Tag = "diag"; Diagnostic = $true })
        }
    }
}

foreach ($task in $plan) {
    $total++
    $r = Invoke-Run -Map $task.Map -Limit $task.Limit -Tag $task.Tag -Diagnostic $task.Diagnostic
    if ($r -eq "skip") { $skippedValid++ }
    elseif ($r -eq "ok") { $done++; Write-Output "[$total/$($plan.Count)] ok: $($task.Map.Name) k$($task.Limit) $($task.Tag)" }
    else { $failed++; Write-Output "[$total/$($plan.Count)] FEHLER: $($task.Map.Name) k$($task.Limit) $($task.Tag)" }
}
$summary = "Geplant: $total; neu gerechnet: $done; vorhanden und gueltig uebersprungen: $skippedValid; fehlgeschlagen: $failed"
$summary | Out-File (Join-Path $OutDir "lauf.txt") -Append -Encoding utf8
Write-Output $summary
if ($failed -gt 0) { exit 1 }
