#!/usr/bin/env bash
# Exporte le jeu pour le navigateur dans build/web/ (preset « Web »).
#   tools/export_web.sh          → version release (rapide, compacte)
#   tools/export_web.sh debug    → version debug (messages d'erreur détaillés)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
MODE="${1:-release}"
mkdir -p "$ROOT/build/web"
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" "--export-$MODE" "Web" "$ROOT/build/web/index.html"
echo "Export $MODE terminé → build/web/ ($(du -sh "$ROOT/build/web" | cut -f1))"
