#!/usr/bin/env bash
# Cuit le relief fin (6,25 m, ADR-029) : heights_hi.f32 + bloc "hi" de region.json.
# Source : heights.f32 (25 m). À relancer après toute modification de Sim/World/TerrainRefiner.cs.
# Options passées au programme : tools/bake_terrain.sh --droplets 3000000 --no-write --png <fichier> --crop i,j,n --px 1000
# Replat des gares seul, sur le relief fin existant (aucune autre maille ne change) : tools/bake_terrain.sh --stations-only
# Chaque cuisson complète applique aussi le replat des gares (Sim/World/StationFlatten.cs).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
REGION="$ROOT/unity/ChMickair/Assets/StreamingAssets/Regions/vallee_mickair"
DOTNET="${DOTNET:-/usr/local/share/dotnet/dotnet}"
"$DOTNET" build -c Release "$ROOT/tools/terrain_bake/TerrainBake.csproj" >/dev/null
"$DOTNET" "$ROOT/tools/terrain_bake/bin/Release/net10.0/TerrainBake.dll" --region "$REGION" "$@"
