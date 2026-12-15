<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="branding/logo-sombre-1200.png"><img src="branding/logo-clair-1200.png" width="520" alt="Ch'Mickair — SABÍA QUE VOLARÍA"></picture></p>

# Ch'Mickair — Hike & Fly

[English](README.md) · **Français** · [Español](README.es.md)

Simulateur de parapente « Hike & Fly » gratuit : marche jusqu'au décollage, étale ta voile, gonfle, décolle et enroule les thermiques au-dessus d'une vallée alpine fictive. Progresse de l'école aux brevets, missions et compétitions.

![Écran titre](screenshots/01_titre.png)

## Ce qu'on y fait
- **Marcher, rouler, voler** : sentiers, vélo, navette et téléphérique, puis vol libre au-dessus d'une grande vallée.
- **Apprendre** : école de vol (du gonflage au thermique), brevets, défis et compétitions contre des pilotes IA.
- **S'équiper** : 20 voiles en 4 gammes expliquées par classe et niveau ; sellettes, secours, tenue et accessoires à essayer avant d'acheter.
- **Gagner des pièces** : sur les sentiers (elles reviennent), pièces spéciales, récompenses pour les trajets à pied ou à vélo.
- **Musique** : petite musique lo-fi en jeu, à activer dans les Réglages.
- **Accessible** : clavier, manette et souris ; texte de 100 à 150 % ; français, anglais, espagnol.

![En vol](screenshots/02_vol.png)
![Vélo](screenshots/03_velo.png)
![Pièces](screenshots/04_pieces.png)
![Instruments de vol](screenshots/05_hud.png)

## Télécharger
Mac et Windows : **https://chmick.itch.io/chmickair**
Le jeu est gratuit et non signé : le premier lancement affiche un avertissement. Voir [INSTALLATION.txt](INSTALLATION.txt) (Mac : menu Pomme → Réglages Système → Confidentialité et sécurité → *Ouvrir quand même* ; Windows : *Informations complémentaires* → *Exécuter quand même*).

## Commandes (clavier)
| À pied | En vol |
|---|---|
| WASD / flèches : marcher, Maj : courir | A / D : freins, S : les deux, W : accélérateur |
| E : étaler la voile et décoller | Q / E : sellette, B : oreilles |
| K : vélo, M : carte, Échap : menu | V : vue, N : GPS, M : carte, H : interface |

## Développement
- Unity 6000.5.8f1 (URP), projet dans `unity/ChMickair/`.
- Simulation de vol en C# pur (`Assets/Scripts/Sim/`, sans UnityEngine), testée hors Unity avec `dotnet test`.
- Assets procéduraux ou gratuits uniquement (voir `docs/CREDITS.md`).

## Limites connues
Physique de vol encore en amélioration — l'état courant et les mesures de banc qui l'accompagnent sont notés dans `docs/CHANGELOG.md`.

## Presse & identité visuelle
Textes de page et boutique : [`docs/fr/fiche-itch.md`](docs/fr/fiche-itch.md) (FR) et [`docs/en/itch-page.md`](docs/en/itch-page.md) (EN). Logo (SVG maître + 4 variantes + icône compacte), pochette itch (630 × 500), aperçu social (1280 × 640) et écrans de démarrage générés par code dans [`branding/`](branding/) (`tools/branding/generate_branding.py`, police Sora, couleurs de la charte) — la liste de publication figure dans `docs/fr/promotion-plan.md`.

## Licence
Code sous GPL-3.0 ou ultérieure (voir [LICENSE](LICENSE)). Assets : voir `docs/CREDITS.md`.

## Contribuer
Ouvre le projet dans Unity 6000.5.8f1, lis `CLAUDE.md` et `docs/cahier-des-charges.md`, lance les tests (`dotnet test sim-tests`, `sim-tests-world`, `sim-tests-flight`, `sim-tests-weather`, `sim-tests-missions`) et note chaque changement dans `docs/CHANGELOG.md`. Les pull requests sont bienvenues.
