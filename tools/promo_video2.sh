#!/bin/bash
# Promo dynamique Instagram (1080×1920, 15 s) : coupes rapides sur captures de jeu + musique électro synthétisée (128 BPM).
# Sortie : build/promo/chmickair_promo_dyn.mp4
set -e
cd "$(dirname "$0")/.."
O=build/promo; mkdir -p $O/t; C=docs/captures/jeu; S=github/screenshots
F="/System/Library/Fonts/Supplemental/Arial Bold.ttf"
shot() { # image, texte, durée, n°, sens du zoom (in/out)
  local Z="min(1+0.004*on,1.25)"; [ "$5" = out ] && Z="max(1.25-0.004*on,1)"
  ffmpeg -y -loglevel error -loop 1 -i "$1" -filter_complex "\
[0]scale=1080:1920:force_original_aspect_ratio=increase,crop=1080:1920,boxblur=25:4,eq=brightness=-0.2:saturation=1.3[bg];\
[0]scale=2160:-2,zoompan=z='$Z':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d=1:s=1080x608:fps=30,eq=saturation=1.25:contrast=1.08[fg];\
[bg][fg]overlay=0:(H-h)/2,\
drawbox=x=0:y=300:w=iw:h=150:color=black@0.45:t=fill,\
drawtext=fontfile='$F':text='$2':fontsize=78:fontcolor=white:borderw=4:bordercolor=0xFF5A1F:x=(w-tw)/2:y=330" \
  -t "$3" -r 30 -pix_fmt yuv420p $O/t/$4.mp4
}
shot $C/v24_sellette_vol_gros_cocoon_fr_100_1600x900.png "¿VOLAR GRATIS?" 1.2 01 in
shot $C/v24_hud_vol_complete_fr_100_1600x900.png "FREE FLIGHT" 0.9 02 out
shot $S/01_titre.png "CH’MICKAIR" 1.2 03 in
shot $C/v25_sol_std_4_course.png "RUN · CORRE · COURS" 0.9 04 out
shot $C/v24_sellette_vol_gros_airbag_fr_100_1600x900.png "TAKE OFF" 0.9 05 in
shot $C/v24_velo_maj_accelere.png "BIKE · VÉLO · BICI" 0.9 06 out
shot $C/v24_velo_montee_20_pour_cent.png "HIKE & FLY" 0.9 07 in
shot $C/v25_pieces_speciale_monde__fr_100_1600x900.png "COINS · PIÈCES" 0.9 08 out
shot $C/v24_sellette_vol_gros_light_fr_100_1600x900.png "THERMALS" 0.9 09 in
shot $C/v24_hud_vol_immersion_fr_100_1600x900.png "12 WINGS · 12 VOILES" 0.9 10 out
shot $C/v24_sellette_vol_gros_std_fr_100_1600x900.png "ES · EN · FR" 1.0 11 in
shot $S/00_icone.png "FREE · GRATIS · GRATUIT" 2.4 12 in
for i in $(seq -f "%02g" 1 12); do echo "file 't/$i.mp4'"; done > $O/list.txt
ffmpeg -y -loglevel error -f concat -safe 0 -i $O/list.txt -c copy $O/video.mp4
D=$(ffprobe -v error -show_entries format=duration -of csv=p=0 $O/video.mp4)
# Musique : 128 BPM (b = 0,46875 s) : grosse caisse, basse en croches, arpège de synthé (la mineur), charleston.
python3 tools/promo_music.py "$D" $O/music.wav
ffmpeg -y -loglevel error -i $O/video.mp4 -i $O/music.wav -c:v copy -c:a aac -b:a 192k -shortest $O/chmickair_promo_dyn.mp4
rm -rf $O/t $O/list.txt $O/video.mp4 $O/music.wav
echo "$O/chmickair_promo_dyn.mp4"
