#!/usr/bin/env bash
# Lance les tests automatiques (sans fenêtre). Code de sortie ≠ 0 en cas d'échec.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --script res://tests/test_runner.gd

# Simulation C# (Unity) : les cinq suites dotnet.
DOTNET="${DOTNET:-/usr/local/share/dotnet/dotnet}"
for d in sim-tests sim-tests-world sim-tests-flight sim-tests-weather sim-tests-missions; do
  echo "== $d"
  (cd "$ROOT/$d" && "$DOTNET" test --nologo -v q)
done
