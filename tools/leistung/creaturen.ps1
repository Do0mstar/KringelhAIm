# P0d: Lebewesen-Analyse auf der Standardwelt 192x128 (Seed 1337), Limits 1 und 8, gestaffelte Startmenge.
# Jeder Lauf in einem frischen Prozess, nacheinander; vorhandene gültige Läufe werden übersprungen (--Force erzwingt).
# Aufruf: powershell -ExecutionPolicy Bypass -File tools\leistung\creaturen.ps1 [--force] [--out <ordner>]
param(
    [string]$Out = "messungen\p0d",
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$exe = Join-Path $root "tools\Kringelheim.Runner\bin\Release\net8.0\Kringelheim.Runner.exe"
if (-not (Test-Path $exe)) { throw "Runner nicht gefunden: $exe (vorher dotnet build -c Release)" }

$runsDir = Join-Path $Out "runs"
New-Item -ItemType Directory -Force -Path $runsDir | Out-Null
$log = Join-Path $Out "runs.log"
$errors = Join-Path $Out "errors.log"

# Level: Population, Kerne, Diagnose-Modus (probe an/aus)
$levels = @(
    @{ Population = "0.25"; Kerne = "1"; Probe = $true },
    @{ Population = "0.5";  Kerne = "1"; Probe = $true },
    @{ Population = "1";    Kerne = "1"; Probe = $true },
    @{ Population = "2";    Kerne = "1"; Probe = $true },
    @{ Population = "0.25"; Kerne = "8"; Probe = $true },
    @{ Population = "0.5";  Kerne = "8"; Probe = $true },
    @{ Population = "1";    Kerne = "8"; Probe = $true },
    @{ Population = "2";    Kerne = "8"; Probe = $true },
    # Vergleichsläufe ohne Schleifen-Diagnose (Messaufwand gegen den unbeeinflussten Lauf prüfen)
    @{ Population = "1";    Kerne = "1"; Probe = $false },
    @{ Population = "1";    Kerne = "8"; Probe = $false }
)

function Test-RunValid($path) {
    if (-not (Test-Path $path)) { return $false }
    try {
        $j = Get-Content $path -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($j.schema -ne "kringelheim.creaturen/1") { return $false }
        if ($j.config.width -ne 192 -or $j.config.depth -ne 128) { return $false }
        if ($j.config.seed -ne 1337) { return $false }
        if (-not $j.config.population_scale) { return $false }
        if (-not $j.config.thread_limit_effective) { return $false }
        if ($j.measurement.ms_per_tick -le 0) { return $false }
        if (-not $j.world.checksum_end) { return $false }
        return $true
    } catch { return $false }
}

$todo = @()
foreach ($l in $levels) {
    $tag = "p{0}-k{1}{2}" -f $l.Population, $l.Kerne, $(if ($l.Probe) { "" } else { "-ohne-probe" })
    $name = "192x128-$tag"
    if (-not $Force -and (Test-RunValid (Join-Path $runsDir "$name.json"))) { continue }
    $todo += @{ Name = $name; Level = $l }
}
if ($todo.Count -eq 0) { "Nichts zu tun: alle Läufe vorhanden und gültig."; exit 0 }

foreach ($t in $todo) {
    $l = $t.Level
    $json = [IO.Path]::GetFullPath((Join-Path $runsDir "$($t.Name).json"))
    $md = [IO.Path]::GetFullPath((Join-Path $runsDir "$($t.Name).md"))
    $err = [IO.Path]::GetFullPath((Join-Path $runsDir "$($t.Name).err.log"))
    $argList = @("creaturen", "--breite", "192", "--tiefe", "128", "--seed", "1337", "--tage", "4",
                 "--population", $l.Population, "--kerne", $l.Kerne, "--rohdaten", $json)
    if (-not $l.Probe) { $argList += "--ohne-probe" }
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $exe -ArgumentList $argList -PassThru -WindowStyle Hidden -RedirectStandardOutput $md -RedirectStandardError $err
    $null = $p.Handle   # sonst liefert ExitCode unter Windows PowerShell 5.1 leer
    $p.WaitForExit()
    $sw.Stop()
    $exit = $p.ExitCode
    $line = "{0} {1} exit={2} wall_s={3:N1} ok={4}" -f (Get-Date).ToString("o"), $t.Name, $exit, $sw.Elapsed.TotalSeconds, ($exit -eq 0 -and (Test-RunValid $json))
    Add-Content -Path $log -Value $line -Encoding UTF8
    if ($exit -ne 0 -or -not (Test-RunValid $json)) { Add-Content -Path $errors -Value $line -Encoding UTF8 }
    Write-Host $line
}
"Alle Läufe beendet: $($todo.Count) neu, $($levels.Count - $todo.Count) vorhanden."
