#!/usr/bin/env bash
# Spiel als eine einzelne Windows-Datei zum Weitergeben (Linux-Cloud).
# Aufruf: tools/export-windows.sh <zielordner>
# Lädt Godot 4.4 .NET und die Exportvorlagen beim ersten Mal. Braucht dotnet-sdk-8.0, curl und unzip.
# Alles steckt in der .exe, auch .NET (export_presets.cfg: embed_pck, embed_build_outputs).
set -euo pipefail
ziel="$(realpath -m "${1:?Zielordner fehlt}")"
root="$(cd "$(dirname "$0")/.." && pwd)"
dir=/tmp/godot
basis=https://github.com/godotengine/godot/releases/download/4.4-stable
godot="$dir/Godot_v4.4-stable_mono_linux_x86_64/Godot_v4.4-stable_mono_linux.x86_64"
vorlagen="$HOME/.local/share/godot/export_templates/4.4.stable.mono"
mkdir -p "$dir" "$ziel"
if [ ! -x "$godot" ]; then
  curl -fsSL -o "$dir/godot.zip" "$basis/Godot_v4.4-stable_mono_linux_x86_64.zip"
  unzip -q -o "$dir/godot.zip" -d "$dir"
fi
if [ ! -f "$vorlagen/windows_release_x86_64.exe" ]; then
  mkdir -p "$vorlagen"
  curl -fsSL -o "$dir/vorlagen.tpz" "$basis/Godot_v4.4-stable_mono_export_templates.tpz"
  unzip -q -o -j "$dir/vorlagen.tpz" 'templates/windows_*x86_64*' templates/version.txt -d "$vorlagen"
  rm "$dir/vorlagen.tpz"
fi
# Godot sucht die Lösung unter dem Assembly-Namen; ohne sie fehlt in der Datei der ganze C#-Teil
sln="$root/Kringelheim.Game.sln"
welt="$root/game/startwelt.bin"
weg=("$welt")
trap 'rm -f "${weg[@]}"' EXIT
if [ ! -f "$sln" ]; then cp "$root/Kringelheim.sln" "$sln"; weg+=("$sln"); fi
# Zwei Jahre Vorlauf einmal hier rechnen statt bei jedem Start beim Spieler (einige Minuten)
dotnet run -c Release --project "$root/tools/Kringelheim.Runner" -- startwelt --datei "$welt"
log="$ziel/export.log"
"$godot" --headless --path "$root/game" --import >/dev/null 2>&1 || true
"$godot" --headless --path "$root/game" --export-release "Windows Desktop" "$ziel/Kringelheim.exe" >"$log" 2>&1 || true
if grep -E "Export .NET Project|InvalidOperationException|error CS|Failed to" "$log"; then echo "Export fehlgeschlagen, siehe $log" >&2; exit 1; fi
ls -la "$ziel/Kringelheim.exe"
