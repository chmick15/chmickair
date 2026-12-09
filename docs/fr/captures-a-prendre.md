# Captures d'écran à prendre (plan de tournage)

*Le dépôt a 6 captures (`screenshots/`) et l'identité visuelle (`branding/`) est générée par code (`tools/branding/generate_branding.py`). Pour la page itch, il manque quelques vues « qui donnent envie » — voici la liste, avec les outils qui existent déjà.*

## Outil de prise de vue

Les captures du jeu se prennent avec l'outil natif (mêmes réglages que les 6 existantes, 1600 × 900) :

```bash
# vues de vol et météo
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26MondeCaptures.Run -lang fr
# autres objets (PNJ, téléphérique…)
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26MondeCaptures.RunShots4
```

Résolution visée : **1600 × 900** (comme les existantes). Interface visible ou masquée (touche `H`) : garder le HUD sur les vues de vol (il rassure sur le contenu) et le masquer pour les vues « paysage ».

## Liste de vues (7)

| # | Vue | Pourquoi | Après prise : renommer en |
|---|---|---|---|
| 1 | **Gonflage au décollage** : voile qui monte au-dessus du pilote, pente et vallée derrière | l'image qui « raconte » le Hike & Fly | `06_gonflage.png` |
| 2 | **Voile en vol, vue de côté** (la voile entière, bicolore, dans le cadre) | la capture vedette pour la pochette | `07_voile.png` |
| 3 | **Compétition** : départ commun avec les IA, compte à rebours visible | montre le contenu « course » | `08_competition.png` |
| 4 | **Posé de précision** : cible et ombre du pilote au sol | la compétition signature | `09_precision.png` |
| 5 | **Téléphérique/navette** avec paysage | le côté « montagne vivante » | `10_telepherique.png` |
| 6 | **École de vol** : leçon avec consigne à l'écran | la progression, pour les débutants | `11_ecole.png` |
| 7 | **Soaring au crépuscule** (préréglage météo fin de journée, voile face au vent de la dune) | une image d'ambiance | `12_crepuscule.png` |

Une fois prises : les glisser dans `screenshots/`, puis les ajouter à la page itch (ordre conseillé dans `docs/fr/fiche-itch.md` — section « Visuels à uploader »). Si la vue 2 est réussie, relancer `python3 tools/branding/generate_branding.py` en la pointant comme source (variable `SRC` du script) pour rafraîchir pochette et aperçu social avec une voile mieux cadrée.

## Voiles et pilotes : planches du catalogue (déjà générées)

Le rendu des 20 modèles, des coloris et des tailles est documenté par des **planches calculées d'après les mesures du banc** (`tools/branding/wing_gallery.py`, portage du visualiseur `docs/fr/visualiseur-voiles.html`) — couleurs, caissons, tailles PTV et polaires sont ceux du jeu, le dessin est un schéma :

```bash
# après fusion de la branche voiles (le fichier de données vient du banc VisualiseurVoilesDump)
python3 tools/branding/wing_gallery.py
```

Sortie : `docs/fr/voiles-planches/voiles-galerie.png` (les 20 voiles) + une planche par modèle (`voile-niko-bio.png`, `voile-piej-cross.png`, …) avec vue de dessus au coloris d'origine, vue de profil avec pilote, polaire mesurée (taille M), tailles S/M/L avec PTV (la recommandation boutique) et coloris.

## Voiles et pilotes : vraies captures du rendu 3D (routines Unity existantes)

Les planches ci-dessus ne remplacent pas les captures du rendu réel. Routines déjà dans le dépôt (à lancer sur la branche voiles pour couvrir les 20 modèles) :

```bash
# boutique : vue des gammes + fiche de chaque modèle (coloris, tailles, prix)
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25WingCaptures.Run -captureDir <dossier absolu>
# pilote : vues du corps/rig (debout, en vol, équipements)
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BodyCaptures.Run
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V11PilotCaptures.Run
# voile : tissu souple en gros plan (gonflage, fermetures, freins)
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.SoftCanopyCaptures.Run
# parapente complet en vol (plusieurs angles)
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ParagliderCaptures.Run
```

À faire au branchage des voiles : étendre `V25WingCaptures` pour couvrir les 20 modèles × leurs 3 coloris (la liste `FlightWings` du script n'en prend que 5), puis choisir dans ces prises les visuels « voile » de la page itch à la place des schémas.

## Ce qui est déjà généré (rien à faire)

| Fichier | Usage | Taille |
|---|---|---|
| `branding/itch_cover.png` | pochette itch (upload direct) | 630 × 500 |
| `branding/github_social.png` | aperçu social GitHub (Settings → Social preview) | 1280 × 630 |
| `branding/logo-full_640.png` | bandeau de tête des README | 200 px de haut |
| `branding/logo_512.png`, `logo_128.png` | icônes (page itch, favicon) | 512 / 128 |
| `branding/logo.svg` | master vectoriel du mark | — |
| `docs/fr/voiles-planches/` | planches des 20 voiles (galerie + 1 par modèle, générées par `tools/branding/wing_gallery.py`) | — |
