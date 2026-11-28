# Guide développeur — modifier, compiler et publier Ch'Mickair

> Débutant ? Lis plutôt **[GUIDE-SIMPLE.md](GUIDE-SIMPLE.md)** (pas à pas, vocabulaire simple, contenu détaillé de chaque dossier).

## 1. Prérequis (une fois)
- **Unity Hub** + **Unity 6000.5.8f1** avec les modules **Mac Build Support** et **Windows Build Support (Mono)** ; licence Personal activée.
- **.NET SDK 10** (pour les tests) : `dotnet --version`.
- **butler** (envoi vers itch.io) : déjà installé dans `tools/butler/`. Connexion une fois : `tools/butler/butler login`.

## 2. Modifier le jeu
1. Ouvre le projet `unity/ChMickair/` dans Unity Hub (version 6000.5.8f1).
2. Scène principale : `Assets/Scenes/Vallee.unity` ; écran titre : `Assets/Scenes/Titre.unity`.
3. Textes du jeu (FR/EN/ES) : `unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv` — 4 colonnes `clé,fr,en,es` ; mettre entre guillemets une valeur qui contient une virgule.
4. Note chaque changement dans `docs/CHANGELOG.md`.

## 3. Tester (avant chaque publication)
```bash
for d in sim-tests sim-tests-world sim-tests-flight sim-tests-weather sim-tests-missions; do (cd $d && dotnet test); done
```
Toutes les suites doivent afficher « Réussi » (échec : 0). `sim-tests` dure ~3 à 20 min.

## 4. Construire les versions Mac et Windows
Ferme Unity (l'éditeur ne doit pas avoir le projet ouvert), puis :
```bash
tools/package_release.sh 2026-12-01
```
(la date sert au nom des fichiers). Résultat dans `build/release/` :
- `ChMickair-mac-<date>.zip` (≈ 450 Mo) — l'icône est ajoutée et l'app re-signée automatiquement ;
- `ChMickair-windows-<date>.zip` (≈ 450 Mo).

Vérification rapide sur Mac :
```bash
open -n unity/ChMickair/Builds/Mac/ChMickair.app --args --direct
```
(`--direct` saute l'écran titre). Journal : `~/Library/Logs/Ch'Mickair/Ch'Mickair/Player.log` (doit contenir « Hike & Fly installé dans la vallée : oui » et aucune « Exception »).

## 5. Publier sur itch.io
```bash
tools/butler/butler push build/release/ChMickair-mac-2026-12-01.zip chmick/chmickair:mac --userversion 0.26
tools/butler/butler push build/release/ChMickair-windows-2026-12-01.zip chmick/chmickair:windows --userversion 0.26
tools/butler/butler status chmick/chmickair
```
itch.io traite les fichiers quelques minutes ; les joueurs reçoivent la mise à jour automatiquement (app itch) ou en retéléchargeant.
Page : https://chmick.itch.io/chmickair — description prête dans `docs/itch-description.md`.

## 6. Publier le code sur GitHub
1. Commit dans ce dépôt : `git add -A && git commit -m "v26 : …"`.
2. Mettre à jour la copie légère `~/Documents/chmickair_github` (sans captures) puis, dans GitHub Desktop : **Commit** puis **Push origin**.

## 7. Problèmes fréquents
| Problème | Solution |
|---|---|
| Mac : « Apple ne peut pas vérifier… » | Réglages Système → Confidentialité et sécurité → « Ouvrir quand même » (voir `INSTALLATION.txt`) |
| Mac : « endommagé » | `xattr -dr com.apple.quarantine ChMickair.app` ; vérifier que `package_release.sh` re-signe bien (`codesign --verify --deep --strict`) |
| Build bloqué « verrou » | un autre Unity tourne : attendre ou fermer l'éditeur ; verrou : `/tmp/chmickair_unity.lock` |
| butler « invalid game » | la page itch doit exister et l'adresse e-mail du compte être vérifiée |
| Texte qui affiche une clé (ex. `SHOP_…`) | clé manquante ou ligne mal formée dans `strings.csv` (4 colonnes) |

## 8. À quoi sert chaque fichier et dossier

### Racine
| Élément | Rôle |
|---|---|
| `README.md`, `LICENSE`, `INSTALLATION.txt` | présentation, licence GPL-3.0, guide d'installation joueurs |
| `CLAUDE.md` | règles du projet (méthode, commandes) |
| `screenshots/`, `github/` | images et READMEs FR/EN/ES pour GitHub et itch |
| `guide-developpeur/` | ce guide |
| `build/release/` | zips Mac/Windows produits (non versionnés) ; `build/promo/` : vidéos promo |
| `export/` | copie propre du code pour GitHub (générée) |
| `game/` | ancien projet Godot, gardé comme référence |

### `tools/`
| Fichier | Rôle |
|---|---|
| `package_release.sh` | construit Mac + Windows, ajoute l'icône, re-signe, zippe dans `build/release/` |
| `unity_batch.sh` | lance Unity en ligne de commande (`-executeMethod …`) avec un verrou anti-conflit |
| `run_tests.sh` | lance les tests (historique Godot) |
| `butler/` | outil officiel itch.io d'envoi des builds |
| `promo_video.sh`, `promo_video2.sh`, `promo_music.py` | vidéos promo Instagram (ffmpeg) et musique électro générée |
| `bake_region.sh`, `bake_terrain.sh`, `terrain_bake/` | génération/cuisson du terrain de la vallée |
| `fetch_assets*.sh` | téléchargement des assets gratuits (licences dans `docs/CREDITS.md`) |
| `calibrate_flight.sh`, `godot.sh`, `export_web.sh`, `serve_web.py` | outils de l'ancienne version Godot |

### `unity/ChMickair/Assets/`
| Dossier | Rôle |
|---|---|
| `Scenes/` | scènes `Titre`, `Chargement`, `Vallee` |
| `Scripts/Sim/` | **simulation pure** (sans Unity), testée par dotnet : `Flight/` (physique du parapente, voiles `WingSpec`/`WingRange`), `Weather/` (vent, thermiques), `World/` (marcheur, vélo, navette, pièces), `Items/` (inventaire, sauvegarde, boutique), `Missions/` (école, défis), `Competition/` (courses, pilotes IA), `Hud/` (calculs d'interface), `Audio/` (musique lo-fi), `Radio/`, `Core/` |
| `Scripts/Game/` | **côté Unity** : `World/` (`ValleyBootstrap` démarre la vallée), `Play/` (HUD, mini-carte, entrées), `Paraglider/` (rendu voile et pilote), `UI/` (menus, titre, réglages, carte, `UiKit`), `Shop/` (boutique), `HikeFly/` (école, sac, PNJ), `Missions/`, `Competition/`, `Sky/` (ciel), `Audio/` (sons, musique) |
| `Editor/` | outils éditeur : `BuildMac`/`BuildWindows`, `Captures/` (scripts de captures d'écran automatiques) |
| `StreamingAssets/i18n/strings.csv` | tous les textes FR/EN/ES |
| `Branding/` | icône du jeu (`icon.png`, `PlayerIcon.icns`) |

### Tests
| Dossier | Rôle |
|---|---|
| `sim-tests/` | tests généraux (voiles, boutique, école, pièces, vélo, HUD…) |
| `sim-tests-flight/` | physique de vol (polaires, virages, décollage, posé) |
| `sim-tests-world/` | monde (terrain, sentiers, navette) |
| `sim-tests-weather/` | météo et thermiques |
| `sim-tests-missions/` | missions, école, compétitions |

### `docs/`
| Fichier | Rôle |
|---|---|
| `cahier-des-charges.md` | source de vérité du projet |
| `CHANGELOG.md` | journal de toutes les versions |
| `CREDITS.md` | licences des assets |
| `fr/`, `es/` | documentation et guides (voiles, décisions techniques, tests utilisateurs) |
| `recherche/physique-reference.md` | références de la physique de vol |
| `itch-description.md`, `itch-page.md` | textes de la page itch.io |
| `captures/` | captures d'écran de vérification (lourd, non publié sur GitHub) |
