#!/usr/bin/env bash
# Cuit les données de la région (relief, sites, sentiers, carte) dans game/data/regions/.
# À relancer après toute modification de game/src/world/gen/region_generator.gd.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --script res://tools/bake_region.gd
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
