#!/usr/bin/env bash
# Récupère les assets tiers gratuits (CC0 / MIT) du projet Unity Ch'Mickair.
# Idempotent : un fichier déjà présent (taille non nulle) n'est pas retéléchargé.
# Dépendances : bash, curl, unzip, git, python3 (lecture du JSON des API).
# Destination : unity/ChMickair/Assets/ThirdParty/ (ignoré par git).
# Crédits et licences : docs/CREDITS.md, section « Unity — assets tiers ».
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEST="$ROOT/unity/ChMickair/Assets/ThirdParty"
UA="chmickair-fetch-assets/1.0"
PH_API="https://api.polyhaven.com"
ACG_API="https://ambientcg.com/api/v2/full_json"

# Poly Haven — matériaux de sol 2K (id : usage)
PH_TEXTURES=(
  aerial_grass_rock      # herbe alpine rase mêlée de roche (alpages)
  forrest_ground_01      # sol forestier (feuillus, brindilles)
  forrest_ground_03      # sol de forêt de conifères (aiguilles)
  rocky_trail            # terre de sentier caillouteux
  marble_cliff_02        # paroi calcaire / sédimentaire
  cliff_side             # paroi granitique, barres rocheuses
  rocky_terrain_02       # éboulis, pierrier
  gravel_stones          # gravier gris
  snow_02                # neige, névés
  dry_river_pebbles      # galets de rive de lac / torrent
)
# Poly Haven — cartes à prendre (clé API : suffixe)
PH_MAPS=(Diffuse nor_gl Rough AO Displacement)

# Poly Haven — HDRI 4K (.hdr)
PH_HDRIS=(
  kloofendal_48d_partly_cloudy_puresky  # jour, partiellement nuageux
  qwantani_puresky                      # ciel clair
  qwantani_late_afternoon_puresky       # fin d'après-midi
  alps_field                            # alpage avec montagnes (Alpes)
)

# ambientCG — matériaux complémentaires 2K-JPG
ACG_MATERIALS=(Grass004 Ground037 Rock030 Gravel022 Snow006)

# GitHub — dépôts MIT (clonés en profondeur 1, sans .git, dossier ignoré par Unity)
GH_REPOS=(
  "https://github.com/CristianQiu/Unity-URP-Volumetric-Light"
  "https://github.com/jiaozi158/UnityVolumetricCloudsURP"
)

log() { printf '[fetch_assets] %s\n' "$*"; }

# download URL FICHIER : télécharge si absent ou vide (via fichier .part).
download() {
  local url="$1" out="$2"
  if [[ -s "$out" ]]; then log "déjà présent : ${out#"$DEST"/}"; return 0; fi
  mkdir -p "$(dirname "$out")"
  log "téléchargement : ${out#"$DEST"/}"
  curl -fsSL --retry 3 --retry-delay 2 -A "$UA" -o "$out.part" "$url"
  mv "$out.part" "$out"
}

# Extrait une valeur d'un JSON lu sur stdin (expression Python sur `d`).
json_get() { python3 -I -c "import json,sys; d=json.load(sys.stdin); print($1)"; }

fetch_polyhaven_textures() {
  local list id map url
  list="$(curl -fsL -A "$UA" "$PH_API/assets?t=textures")"
  for id in "${PH_TEXTURES[@]}"; do
    if ! printf '%s' "$list" | json_get "'$id' in d" | grep -q True; then
      log "ERREUR : texture Poly Haven inconnue : $id"; exit 1
    fi
    local files; files="$(curl -fsL -A "$UA" "$PH_API/files/$id")"
    for map in "${PH_MAPS[@]}"; do
      url="$(printf '%s' "$files" | json_get "d['$map']['2k']['jpg']['url']")"
      download "$url" "$DEST/PolyHaven/Textures/$id/$(basename "$url")"
    done
  done
}

fetch_polyhaven_hdris() {
  local list id url
  list="$(curl -fsL -A "$UA" "$PH_API/assets?t=hdris")"
  for id in "${PH_HDRIS[@]}"; do
    if ! printf '%s' "$list" | json_get "'$id' in d" | grep -q True; then
      log "ERREUR : HDRI Poly Haven inconnu : $id"; exit 1
    fi
    url="$(curl -fsL -A "$UA" "$PH_API/files/$id" | json_get "d['hdri']['4k']['hdr']['url']")"
    download "$url" "$DEST/PolyHaven/HDRI/$(basename "$url")"
  done
}

fetch_ambientcg() {
  local id dir zip
  for id in "${ACG_MATERIALS[@]}"; do
    dir="$DEST/ambientCG/$id"
    if [[ -s "$dir/${id}_2K-JPG_Color.jpg" ]]; then log "déjà présent : ambientCG/$id"; continue; fi
    # Vérifie l'existence de l'asset via l'API avant téléchargement.
    curl -fsL -A "$UA" "$ACG_API?id=$id" | json_get "len(d['foundAssets'])" | grep -qx 1 \
      || { log "ERREUR : asset ambientCG inconnu : $id"; exit 1; }
    zip="$DEST/ambientCG/.cache/${id}_2K-JPG.zip"
    download "https://ambientcg.com/get?file=${id}_2K-JPG.zip" "$zip"
    mkdir -p "$dir"
    unzip -oq "$zip" -d "$dir"
    # On garde la normale OpenGL (convention Unity), on retire la DirectX, le .blend (Blender absent : Unity échouerait à l'importer) et les formats inutiles.
    rm -f "$dir"/*.blend "$dir"/*_NormalDX.jpg "$dir"/*.usda "$dir"/*.usdc "$dir"/*.mtlx "$dir"/*.tres
    rm -f "$zip"
  done
  rm -rf "$DEST/ambientCG/.cache"
}

fetch_github() {
  local url name dir
  for url in "${GH_REPOS[@]}"; do
    name="$(basename "$url")"
    dir="$DEST/GitHub~/$name"
    if [[ -d "$dir" && -n "$(ls -A "$dir" 2>/dev/null)" ]]; then log "déjà présent : GitHub~/$name"; continue; fi
    mkdir -p "$DEST/GitHub~"
    log "clonage : $name"
    git clone --depth 1 --quiet "$url.git" "$dir"
    rm -rf "$dir/.git"
    # Licence attendue : MIT. On refuse de garder le dépôt sinon.
    if ! grep -qi "MIT License" "$dir"/LICENSE* 2>/dev/null; then
      log "ERREUR : licence MIT introuvable pour $name, dossier supprimé"; rm -rf "$dir"; exit 1
    fi
  done
}

mkdir -p "$DEST"
fetch_polyhaven_textures
fetch_polyhaven_hdris
fetch_ambientcg
fetch_github
log "terminé. Taille totale : $(du -sh "$DEST" | cut -f1)"
