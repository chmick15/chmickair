#!/usr/bin/env bash
# Trouve l'exécutable Godot 4.7.2 et lui passe tous les arguments.
# Surcharge possible : GODOT=/chemin/vers/Godot tools/godot.sh ...
set -euo pipefail
if [[ -z "${GODOT:-}" ]]; then
  for c in "$HOME/Desktop/Godot.app/Contents/MacOS/Godot" \
           "/Applications/Godot.app/Contents/MacOS/Godot" \
           "$(command -v godot 2>/dev/null || true)"; do
    if [[ -n "$c" && -x "$c" ]]; then GODOT="$c"; break; fi
  done
fi
if [[ -z "${GODOT:-}" ]]; then
  echo "Godot introuvable. Définis la variable GODOT (voir docs/fr/00-installation.md)." >&2
  exit 1
fi
exec "$GODOT" "$@"
