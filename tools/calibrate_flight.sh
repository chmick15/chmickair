#!/usr/bin/env bash
# Affiche la polaire et les virages simulés de la Windastur Bio (étalonnage).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --script res://tools/flight_calibrate.gd
