<#
.SYNOPSIS
Prüflauf: baut das Spiel, startet Main.tscn mit den angegebenen Schaltern, misst die Bildrate und speichert ein Bild.

.DESCRIPTION
Schreibt <Ausgabe>\<Name>.png, <Name>.log und hängt die Messwerte an <Ausgabe>\messung.csv an.
Alle Startschalter: docs\bildpruefung.md. Rückgabewerte: 0 in Ordnung, 1 Fehler, 2 Bildrate unter -MinFps.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File tools\bildpruefung\pruefen.ps1 -Name nachher-nah -Schalter "--nah --uhr=12 --ohne-hud"
#>
param(
    [Parameter(Mandatory)] [string] $Name,
    # Startschalter in einer Zeichenkette, durch Leerzeichen getrennt
    [string] $Schalter = "--nah --uhr=12",
    # Godot 4.4 .NET, die Konsolen-Exe; sonst Umgebungsvariable KRINGELHEIM_GODOT
    [string] $Godot = $env:KRINGELHEIM_GODOT,
    # Zielordner; ohne Angabe "screenshots\pruefung" neben dem Repo
    [string] $Ausgabe,
    [double] $Sekunden = 5,
    [double] $MinFps = 60,
    [string] $Aufloesung = "1280x720",
    # neue oder geänderte Assets vorher importieren
    [switch] $Importieren,
    [switch] $OhneBauen,
    [int] $TimeoutSekunden = 900
)
$ErrorActionPreference = "Stop"
$inv = [Globalization.CultureInfo]::InvariantCulture
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
if (-not $Ausgabe) { $Ausgabe = Join-Path (Split-Path $repo -Parent) "screenshots\pruefung" }
if (-not $Godot -or -not (Test-Path $Godot)) {
    Write-Host "FEHLER: Godot nicht gefunden ('$Godot'). Pfad zur Konsolen-Exe mit -Godot oder in KRINGELHEIM_GODOT angeben."
    exit 1
}
New-Item -ItemType Directory -Force $Ausgabe | Out-Null
$Ausgabe = (Resolve-Path $Ausgabe).Path
$bild = Join-Path $Ausgabe "$Name.png"
$log = Join-Path $Ausgabe "$Name.log"

# Startet Godot, wartet höchstens TimeoutSekunden und gibt den Rückgabewert zurück
function Invoke-Godot([string] $Argumente, [string] $LogDatei) {
    $p = Start-Process -FilePath $Godot -ArgumentList $Argumente -WorkingDirectory (Join-Path $repo "game") -NoNewWindow -PassThru `
        -RedirectStandardOutput $LogDatei -RedirectStandardError "$LogDatei.err"
    $null = $p.Handle # sonst kennt PowerShell 5.1 den Rückgabewert nicht
    $fertig = $p.WaitForExit($TimeoutSekunden * 1000)
    if (-not $fertig) { & taskkill.exe /T /F /PID $p.Id | Out-Null } else { $p.WaitForExit() }
    Add-Content -Path $LogDatei -Encoding UTF8 -Value (Get-Content "$LogDatei.err" -Encoding UTF8)
    Remove-Item "$LogDatei.err"
    if ($fertig) { return $p.ExitCode } else { return "Zeitüberschreitung" }
}

if (-not $OhneBauen) {
    $bau = & dotnet build (Join-Path $repo "Kringelheim.sln") -v q
    if ($LASTEXITCODE -ne 0) { $bau | Write-Host; Write-Host "FEHLER: Build fehlgeschlagen"; exit 1 }
}
if ($Importieren) { $null = Invoke-Godot "--headless --path . --import" (Join-Path $Ausgabe "import.log") }

# ein altes Bild darf nicht als neues durchgehen
if (Test-Path $bild) { Remove-Item $bild }
$sek = $Sekunden.ToString($inv)
$code = Invoke-Godot "--path . --resolution $Aufloesung res://scenes/Main.tscn -- --log=aus --messen=$sek `"--messbild=$bild`" $Schalter" $log

$zeilen = Get-Content $log -Encoding UTF8
$zeilen | Where-Object { $_ -like "SCHALTER-WARNUNG*" } | ForEach-Object { Write-Host "WARNUNG: $($_.Substring(17))" }
$messung = $zeilen | Where-Object { $_ -like "MESSUNG bilder=*" } | Select-Object -First 1
if ($code -ne 0 -or -not $messung -or -not (Test-Path $bild)) {
    $zeilen | Where-Object { $_ -match "ERROR|Exception" } | Select-Object -First 5 | Write-Host
    Write-Host "FEHLER: Lauf '$Name' ohne Ergebnis (Rückgabewert $code), siehe $log"
    exit 1
}
$w = @{}
foreach ($teil in $messung.Split(" ") | Where-Object { $_ -match "=" }) { $k, $v = $teil.Split("=", 2); $w[$k] = $v }
$commit = (& git -C $repo rev-parse --short HEAD) + $(if (& git -C $repo status --porcelain --untracked-files=no) { "+" })
[pscustomobject]@{
    Zeit = Get-Date -Format "yyyy-MM-dd HH:mm"; Commit = $commit; Name = $Name; FPS = $w["fps"]; FPS_1Prozent = $w["fps_1%"]
    GPU_ms = $w["gpu_ms"]; DrawCalls = $w["drawcalls"]; Dreiecke = $w["dreiecke"]; Schalter = $Schalter
} | Export-Csv (Join-Path $Ausgabe "messung.csv") -Append -NoTypeInformation -Encoding UTF8

Write-Host "$Name ($commit): $($w['fps']) FPS, langsamstes 1 %: $($w['fps_1%']) FPS, GPU $($w['gpu_ms']) ms, $($w['dreiecke']) Dreiecke"
Write-Host "Bild: $bild"
if ([double]::Parse($w["fps"], $inv) -lt $MinFps) {
    Write-Host "WARNUNG: Bildrate unter $MinFps FPS"
    exit 2
}
exit 0
