# Guide simple — mettre une nouvelle version du jeu sur itch.io

Ce guide explique, pas à pas et sans jargon, comment transformer le projet en jeu téléchargeable et le mettre en ligne.

## Les mots à connaître
- **Projet** : le dossier `Chmickair` qui contient tout le jeu (code, images, sons, textes).
- **Compiler / construire (« build »)** : transformer le projet en application qu'on peut lancer (`ChMickair.app` sur Mac, `ChMickair.exe` sur Windows).
- **Zip** : un fichier compressé qui contient l'application, prêt à être téléchargé.
- **Terminal** : l'application Mac où on tape des commandes (Applications → Utilitaires → Terminal).
- **butler** : le petit programme officiel d'itch.io qui envoie les zips sur ta page.
- **Version** : un numéro (0.25, 0.26…) pour que les joueurs sachent qu'il y a du nouveau.

## Avant de commencer (vérifie)
1. Tu as fait tes modifications et tu les as essayées dans Unity (bouton ▶ Play).
2. **Ferme Unity** (menu Unity → Quit). Sinon la construction ne peut pas démarrer.
3. Ouvre le **Terminal** et va dans le projet en tapant :
   ```bash
   cd ~/Documents/Chmickair
   ```

## Étape 1 — Vérifier que rien n'est cassé (5 à 20 minutes)
Tape :
```bash
for d in sim-tests sim-tests-world sim-tests-flight sim-tests-weather sim-tests-missions; do (cd $d && dotnet test); done
```
Attends la fin. Chaque ligne doit dire **« Réussi! »** avec **« échec : 0 »**.
Si une ligne dit « Échoué », ne publie pas : quelque chose est cassé (lis le nom du test pour savoir quoi).

## Étape 2 — Fabriquer les zips Mac et Windows (environ 15 minutes)
Tape (remplace la date par celle du jour) :
```bash
tools/package_release.sh 2026-12-01
```
À la fin, tu dois voir deux lignes « Succeeded ». Les deux zips sont dans le dossier **`build/release/`** :
- `ChMickair-mac-2026-12-01.zip`
- `ChMickair-windows-2026-12-01.zip`

Le script ajoute tout seul l'icône du jeu et « re-signe » l'application Mac (sans ça, le Mac dirait « endommagé »).

## Étape 3 — Essayer le jeu avant de le publier (1 minute)
```bash
open -n unity/ChMickair/Builds/Mac/ChMickair.app
```
Le jeu doit s'ouvrir sur l'écran titre. Joue quelques secondes puis quitte.
Pendant une leçon, vérifie la nouvelle touche : **L** recommence la leçon à son point de départ (manette : clic du stick gauche).

## Étape 4 — Envoyer sur itch.io (5 à 10 minutes)
Choisis le numéro de version suivant (si la dernière était 0.25.4, prends 0.26). Tape les deux commandes (avec ta date et ta version) :
```bash
tools/butler/butler push build/release/ChMickair-mac-2026-12-01.zip chmick/chmickair:mac --userversion 0.26
tools/butler/butler push build/release/ChMickair-windows-2026-12-01.zip chmick/chmickair:windows --userversion 0.26
```
Chaque commande affiche une barre de progression puis « Build is now processing ». C'est envoyé.
Pour vérifier :
```bash
tools/butler/butler status chmick/chmickair
```
Après quelques minutes, la nouvelle version est sur https://chmick.itch.io/chmickair. Rien d'autre à faire sur le site : les anciens fichiers sont remplacés automatiquement.

## Étape 5 — Garder une trace (2 minutes)
1. Écris en quelques lignes ce que tu as changé en haut de la section la plus récente de `docs/CHANGELOG.md`.
2. Enregistre la version dans l'historique :
   ```bash
   git add -A && git commit -m "v0.26 : ce que j'ai changé"
   ```

## Si quelque chose ne marche pas
| Ce que tu vois | Ce qu'il faut faire |
|---|---|
| « verrou » ou la construction attend sans fin | Unity est encore ouvert : ferme-le, puis relance l'étape 2 |
| « error CS… » pendant l'étape 2 | une erreur dans le code : ouvre Unity, regarde la Console (en rouge), corrige |
| butler : « invalid game » | la page itch n'existe pas ou l'adresse est mal écrite (`chmick/chmickair`) |
| butler : « verify your email » | valide l'e-mail de ton compte itch.io |
| butler : « not logged in » | tape `tools/butler/butler login` et accepte dans le navigateur |
| Mac : « endommagé » | vérifie que l'étape 2 s'est finie sans erreur ; sinon `xattr -dr com.apple.quarantine ChMickair.app` |
| Un texte du jeu affiche un nom en MAJUSCULES_AVEC_TIRETS | il manque cette clé dans `strings.csv` (voir plus bas) |

---

# Ce que contient chaque dossier, en détail

## À la racine du projet
- **`README.md`** : la présentation du jeu (affichée sur GitHub). **`LICENSE`** : la licence libre GPL-3.0 (tout le monde peut modifier le jeu, à condition de partager ses modifications sous la même licence). **`INSTALLATION.txt`** : aide pour les joueurs au premier lancement (Mac et Windows).
- **`CLAUDE.md`** : les règles de travail du projet (méthode, commandes utiles).
- **`guide-developpeur/`** : ce guide (`GUIDE-SIMPLE.md`) et la version technique (`README.md`).
- **`screenshots/`** et **`github/`** : 6 images du jeu et les présentations en français, anglais, espagnol pour GitHub et itch.io.
- **`build/`** : ce qui est fabriqué. `build/release/` = les zips à publier ; `build/promo/` = les vidéos Instagram. Ce dossier peut être supprimé : il se recrée.
- **`export/`** : une copie propre et légère du code pour GitHub (recréable).
- **`game/`** : l'ancienne version du jeu (faite avec Godot). Elle ne sert plus qu'à comparer ; on peut l'ignorer.

## `unity/ChMickair/` — le jeu lui-même (à ouvrir dans Unity)
- **`Assets/Scenes/`** : les « niveaux » du jeu. `Titre` = écran d'accueil, `Chargement` = écran pendant le chargement, `Vallee` = la vallée où on joue.
- **`Assets/StreamingAssets/i18n/strings.csv`** : **tous les textes du jeu**, une ligne par texte : `CLÉ,français,anglais,espagnol`. Pour changer un texte, change-le ici (garde 4 colonnes ; si le texte contient une virgule, mets-le entre guillemets `"…"`).
- **`Assets/Branding/`** : l'icône du jeu (`icon.png`) et sa version Mac (`PlayerIcon.icns`). Pour changer l'icône, remplace `icon.png` (1024×1024) puis refais l'icône Mac (voir le guide technique).
- **`Assets/Scripts/Sim/`** — **le « cerveau » du jeu**, sans graphismes, vérifié par les tests :
  - `Flight/` : comment vole le parapente (vitesse, chute, virages, décrochage, fermetures) et la **liste des voiles** (`WingRange.cs` = les 12 modèles et leurs couleurs, `WingSpec.cs` = leurs caractéristiques de vol).
  - `Weather/` : le vent, les thermiques (colonnes d'air chaud qui font monter), la météo du jour.
  - `World/` : la marche, le **vélo** (`Bicycle.cs`), la navette, le téléphérique, les **pièces** (réapparition, pièces spéciales, récompenses de trajet).
  - `Items/` : le **sac et l'argent du joueur** (`Inventory`), la **sauvegarde** (`SaveFile.cs`), les articles de la boutique, le profil du pilote (nom, homme/femme).
  - `Missions/` : l'**école** de Julien (leçons, objectifs), les défis.
  - `Competition/` : les compétitions et les **pilotes IA** (Chus, Nieves, Patricia…).
  - `Hud/` : les calculs de l'affichage (boussole du vent, placement sans chevauchement).
  - `Audio/` : la **musique lo-fi** générée par le code.
- **`Assets/Scripts/Game/`** — **ce qu'on voit et entend** (la partie Unity) :
  - `World/ValleyBootstrap.cs` : démarre la vallée et relie tout (pilote, caméra, interface).
  - `Play/` : l'**affichage en jeu** (HUD : altitude, vario, freins…), la **mini-carte**, les touches du clavier et de la manette.
  - `Paraglider/` : le dessin de la voile, du pilote et de sa sellette.
  - `UI/` : les **menus** (écran titre, menu Échap, Réglages, carte M, création du pilote) et `UiKit.cs` (boutons, couleurs, focus communs à tous les menus).
  - `Shop/` : la **boutique** de Théo (liste, aperçu du pilote, essayage).
  - `HikeFly/` : l'école, le sac, les personnages (PNJ), le code secret du vélo.
  - `Missions/`, `Competition/` : l'affichage des leçons, des défis et des courses (bandeaux, étapes, résultats).
  - `Sky/` : le ciel et la lumière. `Audio/` : les sons et la musique.
- **`Assets/Editor/`** : des outils pour Unity seulement. `BuildMac`/`BuildWindows` fabriquent les applications ; `Captures/` prend automatiquement des captures d'écran pour vérifier l'affichage.
- **`Builds/`** : les applications fabriquées (Mac et Windows) avant d'être zippées.

## `tools/` — les commandes pratiques
- **`package_release.sh`** : fabrique les deux zips (étape 2).
- **`butler/`** : envoie les zips sur itch.io (étape 4).
- **`unity_batch.sh`** : lance Unity sans l'ouvrir à l'écran (utilisé par les autres scripts).
- **`promo_video.sh`, `promo_video2.sh`, `promo_music.py`** : refont les vidéos Instagram et leur musique (`tools/promo_video2.sh`).
- **`bake_region.sh`, `bake_terrain.sh`, `terrain_bake/`** : recalculent le relief de la vallée (rarement utile).
- **`fetch_assets*.sh`** : retéléchargent les arbres, bâtiments et textures gratuits.
- Le reste (`godot.sh`, `export_web.sh`, `serve_web.py`, `calibrate_flight.sh`, `run_tests.sh`) concerne l'ancienne version Godot.

## Les tests (`sim-tests…`)
Ce sont des vérifications automatiques : elles « jouent » des situations et contrôlent le résultat.
- **`sim-tests/`** : un peu de tout (voiles, boutique, école, pièces, vélo, textes dans les 3 langues, affichage).
- **`sim-tests-flight/`** : le vol (vitesse, finesse, virages, décollage, atterrissage).
- **`sim-tests-world/`** : la vallée (relief, sentiers, navette).
- **`sim-tests-weather/`** : le vent et les thermiques.
- **`sim-tests-missions/`** : les leçons, défis et compétitions.

## `docs/` — la documentation
- **`CHANGELOG.md`** : l'historique de toutes les versions (quoi, quand, pourquoi).
- **`cahier-des-charges.md`** : ce que le jeu doit faire (la référence).
- **`CREDITS.md`** : d'où viennent les images, sons et modèles et leurs licences.
- **`fr/`, `es/`** : guides (dont le **guide des voiles**), décisions techniques, retours des testeurs.
- **`recherche/physique-reference.md`** : les chiffres réels du parapente utilisés pour le vol.
- **`itch-description.md`** : le texte de la page itch.io en 3 langues ; **`itch-page.md`** : les réglages de la page.
- **`captures/`** : des milliers de captures d'écran de vérification (1,2 Go) ; utiles pour comparer, jamais publiées.
