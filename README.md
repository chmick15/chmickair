# Ch'Mickair — Hike & Fly

Simulateur de parapente « Hike & Fly » : marche jusqu'au décollage, étale ta voile, gonfle, décolle, enroule les thermiques et progresse de l'école au brevet. Une vallée alpine fictive, quatre gammes de voiles, des missions, des compétitions et une boutique.

*A free paragliding "Hike & Fly" simulator: hike to the take-off, inflate, fly the thermals and progress from school to licence. French, English and Spanish.*

![Écran titre](screenshots/01_titre.png)

## Ce qu'on y fait
- **Marcher, rouler, voler** : sentiers, vélo (code secret), navette, téléphérique, puis vol libre dans une vallée de plusieurs dizaines de km².
- **Apprendre** : l'école de Julien (leçons du gonflage au thermique), brevets, défis et compétitions contre des pilotes IA.
- **S'équiper** : 24 voiles (Niko, Piej, Nanard, Ch'Mick) expliquées par classe et niveau, sellettes, secours, tenue, accessoires.
- **Gagner des pièces** : sur les sentiers (elles reviennent), pièces spéciales, trajets à pied ou à vélo sans transport.
- **Accessibilité** : clavier, manette, souris ; taille du texte 100 à 150 % ; FR / EN / ES.

![En vol](screenshots/02_vol.png)
![Vélo](screenshots/03_velo.png)
![Pièces](screenshots/04_pieces.png)

## Télécharger
Versions Mac et Windows sur itch.io : https://chmick.itch.io/chmickair — premier lancement (avertissement Mac/Windows) : voir [INSTALLATION.txt](INSTALLATION.txt).

## Commandes (clavier)
| À pied | En vol |
|---|---|
| WASD / flèches : marcher, Maj : courir | A / D : freins, S : les deux, W : accélérateur |
| E : étaler la voile et décoller | Q / E : sellette, B : oreilles |
| K : vélo, M : carte, Échap : menu | V : vue, N : GPS, M : carte, H : interface |

## Développement
- Unity 6000.5.8f1 (URP), projet `unity/ChMickair/`.
- Simulation pure en C# (`unity/ChMickair/Assets/Scripts/Sim/`, sans UnityEngine), testée hors Unity : `dotnet test sim-tests` (et `sim-tests-world`, `-flight`, `-weather`, `-missions`).
- Documentation : `docs/` (cahier des charges, décisions techniques, physique de référence, guides FR/ES, `CHANGELOG.md`).
- Assets : procéduraux ou gratuits, licences dans `docs/CREDITS.md`.

## Limites connues
Physique de vol encore perfectible (spirale trop engagée en taille S sur deux voiles, virage à 50 % un peu lent) ; certaines captures et vérifications de la v25 restent à refaire (voir `docs/CHANGELOG.md`).

## Licence
Code sous GPL-3.0 (voir `LICENSE`). Assets : voir `docs/CREDITS.md`.
