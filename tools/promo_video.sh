#!/bin/bash
# Vidéo promo verticale Instagram (1080×1920, ~16 s) à partir des captures. Sortie : build/promo/chmickair_promo.mp4
set -e
cd "$(dirname "$0")/.."
S=github/screenshots; O=build/promo; mkdir -p $O
F="/System/Library/Fonts/Supplemental/Arial Bold.ttf"
slide() { # image, texte haut, texte bas, durée, sortie
  ffmpeg -y -loglevel error -loop 1 -t "$4" -i "$1" -filter_complex "\
[0]scale=1080:1920:force_original_aspect_ratio=increase,crop=1080:1920,boxblur=30:5,eq=brightness=-0.15[bg];\
[0]scale=1040:-2,zoompan=z='min(zoom+0.0012,1.12)':d=1:s=1040x585:fps=30[fg];\
[bg][fg]overlay=(W-w)/2:(H-h)/2,\
drawtext=fontfile='$F':text='$2':fontsize=74:fontcolor=white:borderw=6:bordercolor=black:x=(w-tw)/2:y=330,\
drawtext=fontfile='$F':text='$3':fontsize=52:fontcolor=0xFFD54A:borderw=5:bordercolor=black:x=(w-tw)/2:y=1450" -pix_fmt yuv420p \
  -t "$4" -r 30 "$5"
}
slide $S/02_vol.png "¿Volar gratis?" "Free · Gratuit · Gratis" 2.5 $O/s1.mp4
slide $S/01_titre.png "Ch’Mickair" "Hike & Fly paragliding" 2.5 $O/s2.mp4
slide $S/03_velo.png "Marche · Walk · Camina" "puis vole · then fly · y vuela" 2.5 $O/s3.mp4
slide $S/05_hud.png "Thermiques réalistes" "Real thermals · Térmicas reales" 2.5 $O/s4.mp4
slide $S/04_pieces.png "12 voiles · 12 wings" "École · School · Escuela" 2.5 $O/s5.mp4
slide $S/00_icone.png "Mac + Windows" "chmick.itch.io/chmickair" 3.5 $O/s6.mp4
printf "file 's%d.mp4'\n" 1 2 3 4 5 6 > $O/list.txt
ffmpeg -y -loglevel error -f concat -safe 0 -i $O/list.txt -c copy $O/chmickair_promo.mp4
rm -f $O/s?.mp4 $O/list.txt
echo "$O/chmickair_promo.mp4"
