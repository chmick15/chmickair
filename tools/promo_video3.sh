#!/usr/bin/env bash
# Vidéo de promotion (1920 × 1080, 30 i/s, ≈ 39 s) : scènes filmées dans le jeu, coupées sur la musique « Volt » (124 BPM).
#   1. tools/unity_playtest.sh /tmp/promo.log -executeMethod ChMickair.EditorTools.PromoCaptures.Run -captureDir D     (≈ 8 min)
#   2. PROMO_WAV=D/volt.wav dotnet test sim-tests --filter Name=ExportVolt
#   3. tools/promo_video3.sh D            → build/promo/chmickair-promo.mp4
set -euo pipefail
D="${1:?dossier des scènes}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${2:-$ROOT/build/promo/chmickair-promo.mp4}"
FONT="$ROOT/unity/ChMickair/Assets/Fonts/Sora/Sora-Bold.ttf"
FONTR="$ROOT/unity/ChMickair/Assets/Fonts/Sora/Sora-Regular.ttf"
LOGO="$ROOT/branding/logo-sombre-transparent-1200.png"
TMP="$(mktemp -d)"; trap 'rm -r "$TMP"' EXIT
mkdir -p "$(dirname "$OUT")"

# Plans : scène | 1re image | mesures (1 mesure = 1,9355 s) | texte | vitesse
SHOTS=(
  "rando|20|1|Marche.|1"
  "velo|15|1||1"
  "decollage|1|1||1"
  "decollage|62|3|Décolle.|1"
  "thermique|10|2|Monte avec les thermiques.|1"
  "multi|1|2|Vole à plusieurs.|1"
  "wingover|100|2|Lâche-toi.|1"
  "spirale|20|1||1"
  "wingover2|60|1||1"
  "speedfly|10|2|Fonce en speedfly.|1"
  "titre|110|2||1"
  "soir|30|2|LOGO|1"
)
BAR=1.9354839
i=0; t=0; : > "$TMP/list.txt"
for s in "${SHOTS[@]}"; do
  IFS='|' read -r name start bars text _ <<< "$s"
  # Durées comptées en images sur l'horloge globale : les coupes restent calées sur la musique.
  n0=$(python3 -c "print(round($t*$BAR*30))"); t=$((t + bars)); n1=$(python3 -c "print(round($t*$BAR*30))"); n=$((n1 - n0))
  vf="scale=1920:1080:flags=lanczos,eq=contrast=1.06:saturation=1.14:gamma=1.02,vignette=PI/6"
  if [ "$text" = LOGO ]; then
    printf 'Gratuit sur Mac et Windows' > "$TMP/t1.txt"; printf 'chmick.itch.io/chmickair' > "$TMP/t2.txt"
    vf="[0:v]$vf,gblur=sigma=22:enable='gte(n,14)',colorchannelmixer=rr=0.42:gg=0.42:bb=0.5:enable='gte(n,14)'[bg];[1:v]scale=1000:-1,format=rgba,fade=in:14:16:alpha=1[lg];[bg][lg]overlay=(W-w)/2:330[a];[a]drawtext=fontfile=$FONT:textfile=$TMP/t1.txt:fontsize=48:fontcolor=white:x=(w-tw)/2:y=700:alpha='clip((n-34)/12,0,1)',drawtext=fontfile=$FONTR:textfile=$TMP/t2.txt:fontsize=40:fontcolor=0xFFDB73:x=(w-tw)/2:y=785:alpha='clip((n-44)/12,0,1)',fade=out:$((n - 18)):18"
    ffmpeg -v error -y -framerate 30 -start_number "$start" -i "$D/$name/%04d.jpg" -loop 1 -framerate 30 -i "$LOGO" -filter_complex "$vf" -frames:v "$n" -r 30 -pix_fmt yuv420p -c:v libx264 -crf 16 -preset veryfast "$TMP/$i.mp4"
  else
    if [ -n "$text" ]; then
      printf '%s' "$text" > "$TMP/t$i.txt"
      vf="$vf,drawtext=fontfile=$FONT:textfile=$TMP/t$i.txt:fontsize=84:fontcolor=white:shadowcolor=0x05080B@0.7:shadowx=0:shadowy=4:x=110+30*(1-clip(n/10\,0\,1)):y=h-210:alpha='clip(n/10,0,1)*clip(($n-n)/8,0,1)'"
    fi
    ffmpeg -v error -y -framerate 30 -start_number "$start" -i "$D/$name/%04d.jpg" -vf "$vf" -frames:v "$n" -r 30 -pix_fmt yuv420p -c:v libx264 -crf 16 -preset veryfast "$TMP/$i.mp4"
  fi
  got=$(ffprobe -v error -count_packets -show_entries stream=nb_read_packets -of csv=p=0 "$TMP/$i.mp4")
  [ "$got" = "$n" ] || { echo "Scène $name : $got images au lieu de $n (séquence trop courte)"; exit 1; }
  echo "file '$TMP/$i.mp4'" >> "$TMP/list.txt"; i=$((i + 1))
done
LEN=$(python3 -c "print(round($t*$BAR,3))")
ffmpeg -v error -y -f concat -safe 0 -i "$TMP/list.txt" -i "$D/volt.wav" -map 0:v -map 1:a -af "loudnorm=I=-15:TP=-1.5,afade=in:0:d=0.3,afade=out:st=$(python3 -c "print($LEN-1.6)"):d=1.6" \
  -c:v libx264 -crf 19 -preset slow -pix_fmt yuv420p -c:a aac -b:a 192k -ar 48000 -movflags +faststart -t "$LEN" "$OUT"
echo "Vidéo : $OUT ($LEN s)"
