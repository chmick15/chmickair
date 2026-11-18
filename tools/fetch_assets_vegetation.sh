#!/usr/bin/env bash
# Récupère les modèles 3D CC0 de Poly Haven pour la végétation et les rochers
# du projet Unity Ch'Mickair (rochers, blocs, buissons, fougères, herbes, fleurs)
# et les TEXTURES des arbres Poly Haven (rameaux d'aiguilles, écorces, feuilles).
# Idempotent : un fichier déjà présent (taille non nulle) n'est pas retéléchargé.
# Dépendances : bash, curl, python3 (lecture du JSON de l'API).
# Destination : unity/ChMickair/Assets/ThirdParty/PolyHaven/Models/<id>/ (ignoré par git).
# Crédits et licences : docs/CREDITS.md, section « Unity — assets tiers ».
#
# Pourquoi pas les arbres complets en FBX ? fir_tree_01 pèse 250 Mo (7,8 M de
# triangles), pine_tree_01 650 Mo (17 M) : inutilisables pour 17 639 arbres et
# hors budget (~500 Mo). On prend leurs textures (cartes de rameaux avec alpha,
# écorces) et les arbres sont construits par code (Assets/Editor/VegetationBuilder.cs).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEST="$ROOT/unity/ChMickair/Assets/ThirdParty/PolyHaven/Models"
UA="chmickair-fetch-assets/1.0"
PH_API="https://api.polyhaven.com"
RES=2k

# Modèles complets (FBX + cartes 2K JPG) — id : usage
MODELS=(
  boulder_01             # gros bloc lichéneux (éboulis)
  rock_07                # rocher anguleux (éboulis)
  rock_09                # rocher érodé (éboulis)
  rock_face_01           # pan de roche (barres rocheuses)
  rock_face_02           # pan de roche (barres rocheuses)
  rock_moss_set_01       # lot de pierres moussues (sous-bois)
  rock_moss_set_02       # lot de pierres moussues (sous-bois)
  stone_01               # pierre isolée (alpages)
  namaqualand_boulder_03 # bloc arrondi (moraines)
  shrub_02               # jeune pousse / arbrisseau (lisières)
  shrub_04               # buisson feuillu (lisières)
  fern_02                # fougère (sous-bois)
  grass_medium_01        # touffe d'herbe (prairie)
  grass_medium_02        # touffe d'herbe de pré (alpage)
  dandelion_01           # pissenlit (prairie fleurie)
  celandine_01           # ficaire, fleurs jaunes (prairie fleurie)
  nettle_plant           # ortie (abords des villages)
)
# Cartes prises pour les modèles complets (clés de l'API ; absentes = ignorées).
MODEL_MAPS=(Diffuse nor_gl arm Alpha)

# Arbres : textures seules (clé de l'API).
TREE_TEX=(
  "fir_tree_01:twig_diff twig_alpha twig_nor_gl bark_diff bark_nor_gl"       # sapin / épicéa
  "pine_tree_01:twig_diff twig_alpha twig_nor_gl bark_diff bark_nor_gl"      # pin
  "tree_small_02:leaves_diff leaves_alpha leaves_nor_gl branch_diff branch_nor_gl"  # feuillu
)

log() { printf '[fetch_vegetation] %s\n' "$*"; }

download() {
  local url="$1" out="$2"
  if [[ -s "$out" ]]; then log "déjà présent : ${out#"$DEST"/}"; return 0; fi
  mkdir -p "$(dirname "$out")"
  log "téléchargement : ${out#"$DEST"/}"
  curl -fsSL --retry 3 --retry-delay 2 -A "$UA" -o "$out.part" "$url"
  mv "$out.part" "$out"
}

# Lit un JSON sur stdin et affiche l'expression Python sur `d` (vide si absente).
json_get() { python3 -I -c "import json,sys
d=json.load(sys.stdin)
try: print($1)
except (KeyError, TypeError): pass"; }

LIST="$(curl -fsL -A "$UA" "$PH_API/assets?t=models")"
check_id() {
  printf '%s' "$LIST" | json_get "'$1' in d" | grep -q True \
    || { log "ERREUR : modèle Poly Haven inconnu : $1"; exit 1; }
}

# map_url FILES_JSON CLÉ : URL de la carte 2K (JPG de préférence, PNG sinon).
map_url() {
  printf '%s' "$1" | json_get "d['$2']['$RES'].get('jpg', d['$2']['$RES'].get('png'))['url']"
}

fetch_models() {
  local id files url map
  for id in "${MODELS[@]}"; do
    check_id "$id"
    files="$(curl -fsL -A "$UA" "$PH_API/files/$id")"
    # Le FBX seul (les textures incluses sont parfois en EXR : on prend les JPG à part).
    url="$(printf '%s' "$files" | json_get "d['fbx']['$RES']['fbx']['url']")"
    download "$url" "$DEST/$id/$id.fbx"
    for map in "${MODEL_MAPS[@]}"; do
      url="$(map_url "$files" "$map")"
      [[ -n "$url" ]] && download "$url" "$DEST/$id/$(basename "$url")"
    done
  done
}

fetch_tree_textures() {
  local entry id maps files url map
  for entry in "${TREE_TEX[@]}"; do
    id="${entry%%:*}"; maps="${entry#*:}"
    check_id "$id"
    files="$(curl -fsL -A "$UA" "$PH_API/files/$id")"
    for map in $maps; do
      url="$(map_url "$files" "$map")"
      [[ -n "$url" ]] || { log "ERREUR : carte $map absente pour $id"; exit 1; }
      download "$url" "$DEST/$id/$(basename "$url")"
    done
  done
}

mkdir -p "$DEST"
fetch_models
fetch_tree_textures
log "terminé. Taille : $(du -sh "$DEST" | cut -f1)"
