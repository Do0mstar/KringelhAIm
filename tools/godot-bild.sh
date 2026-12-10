#!/usr/bin/env bash
# Probebild aus Godot in der Linux-Cloud (ohne Bildschirm, ohne Grafikkarte).
# Aufruf: tools/godot-bild.sh <zielordner> [Szenen-Argumente nach --, z. B. --nah --uhr=11]
# Lädt Godot 4.4 .NET beim ersten Mal nach /tmp/godot. Braucht dotnet-sdk-8.0 und xvfb.
# Ein Lauf dauert in der Cloud etwa 2 Minuten (Software-Rendering), das Bild ist <zielordner>/f00000019.png.
set -euo pipefail
ziel="${1:?Zielordner fehlt}"; shift
root="$(cd "$(dirname "$0")/.." && pwd)"
dir=/tmp/godot
godot="$dir/Godot_v4.4-stable_mono_linux_x86_64/Godot_v4.4-stable_mono_linux.x86_64"
if [ ! -x "$godot" ]; then
  mkdir -p "$dir"
  curl -sSL -o "$dir/godot.zip" https://github.com/godotengine/godot/releases/download/4.4-stable/Godot_v4.4-stable_mono_linux_x86_64.zip
  unzip -q -o "$dir/godot.zip" -d "$dir"
fi
mkdir -p "$ziel"
cd "$root/game"
# Import und C#-Build; Godot meldet dabei harmlose progress_dialog-Fehler.
timeout 600 "$godot" --headless --path . --build-solutions --import >/dev/null 2>&1 || true
# Forward+ braucht Vulkan; in der Cloud gibt es nur OpenGL (llvmpipe), daher opengl3 (kein SSAO).
timeout 900 xvfb-run -a -s "-screen 0 1280x720x24" "$godot" --rendering-driver opengl3 --path . \
  res://scenes/Main.tscn --write-movie "$ziel/f.png" --quit-after 20 --resolution 1280x720 -- "$@" 2>&1 \
  | grep -E "ERROR|SCRIPT ERROR|Exception" || true
ls "$ziel"/f00000019.png
