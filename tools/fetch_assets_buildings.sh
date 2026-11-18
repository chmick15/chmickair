#!/usr/bin/env bash
# Récupère les textures CC0 des BÂTIMENTS (chalets, église, gares, pylônes…)
# du projet Unity Ch'Mickair, depuis Poly Haven (sans compte, licence CC0).
# Idempotent : un fichier déjà présent (taille non nulle) n'est pas retéléchargé.
# Dépendances : bash, curl, python3 (lecture du JSON de l'API).
# Destination : unity/ChMickair/Assets/ThirdParty/PolyHaven/Textures/<id>/
# Crédits et licences : docs/CREDITS.md, section « Bâtiments ».
# Le verre n'a pas de texture : matériau procédural (VillageMaterials.cs).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEST="$ROOT/unity/ChMickair/Assets/ThirdParty/PolyHaven/Textures"
UA="chmickair-fetch-assets/1.0"
PH_API="https://api.polyhaven.com"

# id : usage
TEXTURES=(
  weathered_planks        # bardage de planches grisées (chalets, granges)
  planks_brown_10         # planches brunes (chalets, balcons)
  rough_wood              # madriers, poutres, chevrons, poteaux
  white_plaster_02        # crépi / enduit blanc (église, maçonnerie)
  castle_wall_slates      # soubassement en pierres (moellons gris)
  roof_slates_02          # toit en lauzes / ardoises
  box_profile_metal_sheet # toit en tôle (bac acier)
  green_metal_rust        # métal peint (pylônes, roue, mâts ; teinte refaite à la cuisson)
  concrete_wall_008       # béton (gares, socles)
)
# Cartes (clé API) : couleur, normale OpenGL, rugosité, occlusion.
MAPS=(Diffuse nor_gl Rough AO)

log() { printf '[fetch_assets_buildings] %s\n' "$*"; }
json_get() { python3 -I -c "import json,sys; d=json.load(sys.stdin); print($1)"; }

download() {
  local url="$1" out="$2"
  if [[ -s "$out" ]]; then log "déjà présent : ${out#"$DEST"/}"; return 0; fi
  mkdir -p "$(dirname "$out")"
  log "téléchargement : ${out#"$DEST"/}"
  curl -fsSL --retry 3 --retry-delay 2 -A "$UA" -o "$out.part" "$url"
  mv "$out.part" "$out"
}

list="$(curl -fsL -A "$UA" "$PH_API/assets?t=textures")"
for id in "${TEXTURES[@]}"; do
  if ! printf '%s' "$list" | json_get "'$id' in d" | grep -q True; then
    log "ERREUR : texture Poly Haven inconnue : $id"; exit 1
  fi
  files="$(curl -fsL -A "$UA" "$PH_API/files/$id")"
  for map in "${MAPS[@]}"; do
    url="$(printf '%s' "$files" | json_get "d.get('$map',{}).get('2k',{}).get('jpg',{}).get('url','')")"
    if [[ -z "$url" ]]; then log "pas de carte $map pour $id (ignorée)"; continue; fi
    download "$url" "$DEST/$id/$(basename "$url")"
  done
done
log "terminé. Taille des textures de bâtiments : $(cd "$DEST" && du -ch "${TEXTURES[@]}" | tail -1 | cut -f1)"
