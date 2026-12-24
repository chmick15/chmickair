#!/usr/bin/env bash
# Vidéo de promotion « Une journée dans la vallée » (1920 × 1080, 30 i/s, ≈ 1 min 48) : une histoire filmée dans le jeu, coupée sur « Volt » (124 BPM).
#   1. tools/unity_playtest.sh /tmp/promo.log -executeMethod ChMickair.EditorTools.PromoCaptures.Run -captureDir D -promoShots <scènes ci-dessous>
#   2. PROMO_WAV=D/volt.wav PROMO_ORDER=0:4,4:4,8:4,8:4,4:4,0:4,12:4,8:4,12:4,12:4,8:4,12:4,4:4,0:4 dotnet test sim-tests --filter Name=ExportVolt
#   3. tools/promo_histoire.sh D           → build/promo/chmickair-histoire.mp4
set -euo pipefail
D="${1:?dossier des scènes}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${2:-$ROOT/build/promo/chmickair-histoire.mp4}"
FONT="$ROOT/unity/ChMickair/Assets/Fonts/Sora/Sora-Bold.ttf"
FONTR="$ROOT/unity/ChMickair/Assets/Fonts/Sora/Sora-Regular.ttf"
LOGO="$ROOT/branding/logo-sombre-transparent-1200.png"
TMP="$(mktemp -d)"; trap 'rm -r "$TMP"' EXIT
mkdir -p "$(dirname "$OUT")"

# Plans : scène | 1re image | mesures (1 mesure = 1,9355 s) | texte | style (r = récit, en bas ; f = nom de figure, grand)
SHOTS=(
  "h_aube|10|3|Un matin, dans la vallée du Mickair.|r"
  "h_bus|20|2|La navette te dépose à Saint-Aile.|r"
  "h_village|5|2|Personne ne te connaît encore.|r"
  "h_lucie|10|1|Lucie prépare ton sac.|r"
  "h_marcel|10|1|Marcel a perdu une cloche.|r"
  "h_aubin|10|1|Aubin parle par énigmes.|r"
  "h_vendeur|10|1|Théo, lui, vend des ailes.|r"
  "h_boutique|1|2|Tu choisis la tienne.|r"
  "h_ecole|22|3|À l’école, Julien t’apprend à la lever.|r"
  "h_siege|20|1||r"
  "h_cable|10|2|Le téléphérique t’emmène là-haut.|r"
  "h_marche|10|1|Encore quelques pas…|r"
  "h_deco|8|4|Et là, tu cours.|r"
  "thermique|10|2|Tu montes avec les thermiques.|r"
  "h_survol|20|2|Tu survoles le village.|r"
  "multi|55|2|Vous volez à plusieurs.|r"
  "speedfly|10|2|Tu files en speedfly.|r"
  "h_wingover|40|2|Wing-over|f"
  "h_spirale|30|1|Spirale|f"
  "h_heli|15|2|Hélicoptère|f"
  "h_sat|1|3|SAT|f"
  "h_loop|20|2|Looping|f"
  "h_loopfpv|8|2||f"
  "h_infinity|1|4|Infinity|f"
  "h_soir|1|4|Le soir, tout Saint-Aile connaît ton nom.|r"
  "soir|20|4|LOGO|r"
)
BAR=1.9354839
i=0; t=0; : > "$TMP/list.txt"
for s in "${SHOTS[@]}"; do
  IFS='|' read -r name start bars text style <<< "$s"
  n0=$(python3 -c "print(round($t*$BAR*30))"); t=$((t + bars)); n1=$(python3 -c "print(round($t*$BAR*30))"); n=$((n1 - n0))
  vf="scale=1920:1080:flags=lanczos"
  # Boutique : la ligne d'état en bas de l'écran sort du cadre.
  [ "$name" = h_boutique ] && vf="crop=iw*0.955:ih*0.955:iw*0.0225:0,scale=1920:1080:flags=lanczos"
  vf="$vf,eq=contrast=1.07:saturation=1.16:gamma=1.03"
  [ "$name" = h_boutique ] || vf="$vf,vignette=PI/6"
  [ "$i" = 0 ] && vf="$vf,fade=in:0:24"
  if [ "$text" = LOGO ]; then
    printf 'Hike & fly, voltige et multijoueur' > "$TMP/t0.txt"; printf 'Gratuit sur Mac et Windows' > "$TMP/t1.txt"; printf 'chmick.itch.io/chmickair' > "$TMP/t2.txt"
    vf="[0:v]$vf,gblur=sigma=22:enable='gte(n,30)',colorchannelmixer=rr=0.42:gg=0.42:bb=0.5:enable='gte(n,30)'[bg];[1:v]scale=1000:-1,format=rgba,fade=in:30:18:alpha=1[lg];[bg][lg]overlay=(W-w)/2:300[a];[a]drawtext=fontfile=$FONTR:textfile=$TMP/t0.txt:fontsize=42:fontcolor=white:x=(w-tw)/2:y=670:alpha='clip((n-52)/12,0,1)',drawtext=fontfile=$FONT:textfile=$TMP/t1.txt:fontsize=48:fontcolor=white:x=(w-tw)/2:y=745:alpha='clip((n-66)/12,0,1)',drawtext=fontfile=$FONTR:textfile=$TMP/t2.txt:fontsize=40:fontcolor=0xFFDB73:x=(w-tw)/2:y=830:alpha='clip((n-80)/12,0,1)',fade=out:$((n - 24)):24"
    ffmpeg -v error -y -framerate 30 -start_number "$start" -i "$D/$name/%04d.jpg" -loop 1 -framerate 30 -i "$LOGO" -filter_complex "$vf" -frames:v "$n" -r 30 -pix_fmt yuv420p -c:v libx264 -crf 16 -preset veryfast "$TMP/$i.mp4" &
  else
    if [ -n "$text" ]; then
      printf '%s' "$text" > "$TMP/t$i.txt.txt"
      if [ "$style" = f ]; then size=110; x="110+40*(1-clip(n/8\,0\,1))"; y="h-250"; else size=62; x="(w-tw)/2"; y="h-150"; fi
      # Bandeau dégradé sous le récit : lisible sur l'herbe claire comme sur la boutique.
      dark=0.34; [ "$name" = h_boutique ] && dark=0.86
      [ "$style" = r ] && vf="$vf,drawbox=x=0:y=ih-190:w=iw:h=190:color=0x05080B@$dark:t=fill"
      vf="$vf,drawtext=fontfile=$FONT:textfile=$TMP/t$i.txt.txt:fontsize=$size:fontcolor=white:shadowcolor=0x05080B@0.8:shadowx=0:shadowy=4:x=$x:y=$y:alpha='clip(n/10,0,1)*clip(($n-n)/8,0,1)'"
    fi
    ffmpeg -v error -y -framerate 30 -start_number "$start" -i "$D/$name/%04d.jpg" -vf "$vf" -frames:v "$n" -r 30 -pix_fmt yuv420p -c:v libx264 -crf 16 -preset veryfast "$TMP/$i.mp4" &
  fi
  echo "file '$TMP/$i.mp4'" >> "$TMP/list.txt"; echo "$name $n" >> "$TMP/want.txt"; i=$((i + 1))
  [ $((i % 3)) = 0 ] && wait
done
wait
k=0
while read -r name n; do
  got=$(ffprobe -v error -count_packets -show_entries stream=nb_read_packets -of csv=p=0 "$TMP/$k.mp4")
  [ "$got" = "$n" ] || { echo "Scène $name : $got images au lieu de $n (séquence trop courte)"; exit 1; }
  k=$((k + 1))
done < "$TMP/want.txt"
LEN=$(python3 -c "print(round($t*$BAR,3))")
ffmpeg -v error -y -f concat -safe 0 -i "$TMP/list.txt" -i "$D/volt.wav" -map 0:v -map 1:a -af "loudnorm=I=-15:TP=-1.5,afade=in:0:d=0.6,afade=out:st=$(python3 -c "print($LEN-2.4)"):d=2.4" \
  -c:v libx264 -crf 24 -preset medium -pix_fmt yuv420p -c:a aac -b:a 192k -ar 48000 -movflags +faststart -t "$LEN" "$OUT"
echo "Vidéo : $OUT ($LEN s, $t mesures)"
