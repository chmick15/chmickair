# Cours acro — figures de parapente : Wing Over, SAT, Hélicoptère, Infinity Tumbling, Spirale Asymétrique, Looping (chantier 9)

> **Consigne du client (2026-12-10)** : « Cours leçon pour apprendre avec voiles adaptés des
> Figures en parapente : Wing Over, SAT, Hélicoptère, Infinity Tumbling, Asymmetric spiral,
> Looping avec explications, étapes pour réussir, physiques top. »

Aujourd'hui la leçon `acro` (leçon 15, index 14, `Lessons.cs:198`) n'enseigne que le **wing
over gauche/droite** et un **360 engagé** (`Lessons.cs:331–335`), avec une seule garde
d'altitude (`AcroMinAglM = 40 m`, départ `AcroStartAglM = 120 m` au-dessus du lac). Ce
chantier en fait un **cours d'acrobatie complet** : 6 figures enseignées, expliquées,
progressées, avec une physique crédible (facteur de charge, énergie, rotations) et des voiles
adaptées.

## 1. Principe commun (règle de jouabilité C1–C4 du chantier 8)

- **Toujours quelque chose à faire et à apprendre** : chaque figure = explication affichée
  (brief + fiche), **décomposition en étapes** (entrées `LessonStep` avec `Aim` et mesures en
  direct), garde d'altitude **par figure** (pattern `AcroMinAglM`), sortie de figure exigée
  avant de valider.
- **Physique top** : chaque figure s'appuie sur des grandeurs mesurables et affichées —
  facteur de charge **G** (nouveau : calculé et lisible au HUD de leçon), taux de chute, rate
  de rotation (°/s), vitesse, assiette. Le joueur voit « il me reste X » à chaque étape.
- **Sécurité simulée** : sous la hauteur minimale de la figure, échec « trop bas » (comme
  aujourd'hui) ; sortie incontrôlée = conseil d'échec dédié (extension `School.AdviceOf`).
- **Voiles adaptées** : conseiller la voile en fonction de la figure (voir tableau) — la
  leçon affiche la voile conseillée et son renvoi boutique (L1 de `lecons-ecole-ameliorations.md`).

## 2. Les 6 figures — explication, étapes, physique, hauteur

| # | Figure | Principe physique | Hauteur mini proposée | Voile conseillée | Pré-requis |
|---|--------|-------------------|-----------------------|------------------|------------|
| F1 | **Wing Over** | Balancement pendulaire : chaque passage bas ajoute de l'inclinaison, la voile surjauge dans le virage (G ≈ 1,2–1,5) — pas de décrochage si les freins restent progressifs | 60 m | Ch'Mick Pivot / Acro | leçon `acro` actuelle validée, licence `cross` |
| F2 | **Looping** | Énergie cinétique convertie en altitude : piquer pour gagner vitesse, tirer au point bas (G ≈ 2–3), la trajectoire fait le tour — il faut de l'énergie d'avance, pas de frein pendant la face dorsale | 150 m | Ch'Mick Acro | F1 |
| F3 | **Spirale Asymétrique** | Virage permanent engagé : charge croissante (G ≈ 1,5–3,5), chute 12–20 m/s, tangage stabilisé — la sortie se prépare (réduction progressive du frein intérieur + dérive extérieure) sous peine de spirale qui serre | 300 m | Ch'Mick Acro / Vortex | F1 + leçon `siv_asym` |
| F4 | **SAT** | Insertion en vol dorsal : rotation négative (roulis arrière + tangage), G ≈ 2–3, chute 10–15 m/s, la voile pilote « à l'envers » (crossed controls) | 250 m | Bio SIV | F2 + licence `siv` (leçon `siv_frontale`) |
| F5 | **Hélicoptère** | Rotation plate sur l'axe de lac en vol dorsal : G faible (≈ 0,5–1), entrée délicate (impulsion de lac + assiette), difficulté = garder le taux constant et sortir proprement | 250 m | Bio SIV | F4 |
| F6 | **Infinity Tumbling** | Enchaînement infini SAT + looping (le corps tourne autour de la voile comme un cerf-volant) : G extrêmes (3–4+), gestion d'énergie continue — la figure « reine », réservée aux voiles acro dédiées | 400 m | Ch'Mick Acro / Vortex | F2 + F4 |

Chaque fiche de figure (vue `Lessons` de l'école) contient : **qu'est-ce que c'est** (2–3
phrases, vocabulaire réel du vol), **pourquoi ça marche** (l'explication physique ci-dessus,
vulgarisée), **les étapes pour réussir** (voir § 3), **la hauteur minimale et la voile
conseillée**, **les erreurs classiques** (renvois `LS_FIG*_FAIL_*`).

## 3. Étapes du joueur (extraites en actions — toujours quelque chose à faire)

Chaque figure suit le même déroulé en 4 phases (pattern des étapes de leçon existantes,
`LessonStep{TextKey, Done, Enter, Fatal, Manual, Aim}`) :

1. **Préparer** : altitude visée atteinte (Aim « 300/300 m »), voile et vitesse confirmées
   (coches visibles) ;
2. **Entrer** : l'action d'entrée faite pendant la durée demandée (hold : ex. « garde le
   frein intérieur 3 s / 3 s », Aim « 120°/180° de rotation ») ;
3. **Tenir** : la figure maintenue dans sa fenêtre (mesure en direct : rotation « 240°/360° »,
   G moyen, taux de chute) ;
4. **Sortir** : sortie contrôlée exigée pour valider (vitesse reprise, assiette, altitude
   restante) — sortir en turbulence ou trop bas = échec avec conseil dédié.

Décomposition par figure (résumé ; détail dans le tableau du § 2) : wing over = 2 balancés
amplifiés + sortie ; looping = prise de vitesse + tangage au point bas + tour complet +
reprise ; spirale = engagement + 2 tours tenus + sortie progressive ; SAT = insertion + 1
tour dorsal + sortie symétrique ; hélico = entrée en lac + rotation tenue + sortie
symétrique ; infinity = enchaînement SAT/looping + 2 cycles + sortie d'énergie.

## 4. Physique à brancher (dans `Sim/` — mesurable et testable)

- **Facteur de charge G** : calculer `n = L/W` (portance/poids, déjà approché par les
  coefficients des panneaux) et l'exposer (`Paraglider.LoadFactor`) — affiché au HUD de
  leçon, utilisé par les critères des figures (ex. looping validé si G max atteint 2–3 au
  point bas) ; écran « étourdissement » interdit (pas de simulation du corps humain au-delà
  de la lecture G, règle de discrétion du jeu).
- **Rotations** : wing over = amplification pendulaire via la dynamique suspentes existante
  (XPBD) ; spirale = virage permanent avec charge (le modèle le fait déjà — vérifier la
  dérive de rayon) ; SAT/hélico/tumble = **nouveaux modes de rotation** (roulis-tangage
  arrière + lac) à ajouter comme états pilotables de `Paraglider` avec leur inertie —
  garder le modèle déterministe (testable au banc, pas de hasard).
- **Énergie** : lecteur simple (Ec = ½·m·v²) pour les briefs et le HUD (« il te manque de la
  vitesse pour boucler ») — pédagogique et cohérent avec la « physique top » demandée.
- **Sorties propres** : chaque mode de figure a une condition de sortie sûre ; entrer trop
  bas = fatal « trop bas » (gardes existantes), ne jamais tuer le joueur hors défi volontaire.
- **Tests** : banc par figure (entrées scriptées → rotations, G, altitudes atteintes) dans
  `sim-tests-flight` ; aucune régression sur les suites existantes (9 échecs préexistants).

## 5. Effort et ordre

~2,5–3 j : F1–F2 (0,5 j, surtout étapes/HUD/G), F3–F4 (1 j, modes de rotation), F5 (0,5 j),
F6 (0,5 j), fiche i18n + tests inclus. Ordre : G + LoadFactor → wing over/looping →
spirale/SAT → hélico → infinity. Faire **avec** le chantier 1 (M1–M2 : plafonds de frein
réalistes changent les entrées de figures) et **avant** le chantier 8 (il validera C1–C4
sur ces nouvelles leçons).

## 6. Vérifications (faites à l'écriture)

- Leçon `acro` actuelle : `Lessons.cs:198` (index 14, départ air à 120 m au-dessus du lac,
  préréglage `blue_morning`, 4 pièces) ; étapes actuelles wing over G/D + 360
  (`Lessons.cs:331–335`) ; garde unique `AcroMinAglM = 40 m` (`Lessons.cs:172`), conseil
  `LS_FAIL_LOW` via `AcroLow` (`Lessons.cs:412–413`).
- Licences : `siv` débloquée par la leçon `siv_frontale` (index 11) — les figures F4–F6
  l'exigent naturellement ; voiles acro existantes : `chmick_acro`, `chmick_pivot`,
  `chmick_vortex` (`V25WingsTests.cs:48`), Bio SIV au catalogue (`guide-des-voiles.md`).
- Rien de la physique des figures n'existe encore (aucun `LoadFactor`, aucun mode dorsal
  pilotable) : tout est à créer, spécifié ci-dessus.
