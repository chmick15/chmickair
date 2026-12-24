# Bande-annonce (français et espagnol)

63,5 s, 1920 × 1080, 60 images par seconde. Un temps de musique = 28 images : toutes les coupes tombent sur un temps.

1. **Filmer** (≈ 25 min, le jeu et Unity fermés). Liste des plans : `SHOTS` dans `montage.py` ; `@` = `fr` et `es`.
   `tools/unity_playtest.sh /tmp/ba.log -executeMethod ChMickair.EditorTools.PromoCaptures.Run -captureDir D -promoFps 60 -promoShots t_sommet,t_gonfle,…`
   Pour régler un cadrage : `-promoStep 12` (une image sur 12). Plans et caméras : `Assets/Editor/Captures/PromoTrailer.cs`.
2. **Musique** : `dotnet run -c Release --project tools/bande_annonce -- D/musique.wav` (composition originale, entièrement synthétisée).
3. **Monter** : `python3 tools/bande_annonce/montage.py D D/musique.wav fr build/promo/chmickair-bande-annonce-fr.mp4` (et `es`).
   `--brouillon` : rendu rapide.

Textes des deux langues : `T` dans `montage.py`. Le plan de boutique et les plans avec interface sont filmés dans chaque langue.
