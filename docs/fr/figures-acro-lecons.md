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

## 7. Statut de la physique (chantier 9, partie physique — fait 2026-12-14)

La physique des six figures est posée et mesurée ; les leçons, fiches et textes sont faits (§ 8). Code :
`Sim/Flight/AcroRegime.cs` (régimes), `Sim/Flight/AcroDetect.cs` (détection, G lissé, énergie), `Paraglider.Acro` / `Paraglider.AcroDetect`,
`WingSpec.AcroSet`. Bancs : `sim-tests/AcroFiguresTests.cs` (catégorie `Acro`, 29 tests, dans `sim-tests-flight`).

**Voiles.** Les trois voiles de voltige (`chmick_acro`, `chmick_pivot`, `chmick_vortex`, `WingSpec.AcroSet = All`) ont les régimes ; les 21 autres
n'ont **aucun** régime (la figure y est refusée : `AcroRegime.Refusal` renvoie `ACRO_WING_REFUSED`, et le modèle de vol seul donne un
décrochage ou une culbute, dangereux et réaliste). La **Niko Bio** (« Bio SIV » de la spec) n'a pas de régime : le tableau du § 2 la conseille
pour SAT / hélicoptère, mais elle est dans les 18 voiles à ne pas changer ; l'activer tient en une ligne (`AcroSet` de sa fiche), à décider.
Les bancs sont mesurés en **taille M** ; en S et L, 14 cas sur 42 échouent aux bornes (sortie ou G) : à régler avant d'ouvrir S et L aux leçons.

**Commandes clavier (celles du jeu : `FlightControls`).** Wing over : frein + sellette du côté du virage, en alternance (2,2 s par côté).
Looping : accélérateur (Z) jusqu'à 14,5 m/s, puis S + Maj (deux freins pleins) ~1,3 s, puis **relâcher**. Spirale : frein de côté (Q ou D) +
sellette du même côté + accélérateur ; relâcher le frein pour sortir. SAT : wing over jusqu'à 40° d'inclinaison de charge lissée (`pg.Acro.LeanSmoothDeg`), puis S + Maj
dans la seconde qui suit le sommet ; **sortie : relâcher puis accélérateur ~3 s**. Hélicoptère : S + Maj tenu 1 s (décrochage), puis un
seul frein (Q + Maj) ; sortie : tout relâcher puis accélérateur. Infinity : SAT, mais les deux freins **restent** tenus (cycle suivant).

**Mesuré au banc** (1 000 m ISA, 85 kg, air calme, taille M ; Acro / Pivot / Vortex 3 ; `G` = accéléromètre du jeu `GLoad`, « pendant » = rotation seule).

| Figure | Rotation mesurée | G pic (spec) | Chute pic | Hauteur perdue (minimum) | Sortie propre |
|---|---|---|---|---|---|
| F1 Wing over | pics ≥ 45° (jusqu'à ~70°) | 1,3 à 1,5 (1,2 à 1,5) | 3,6 à 5,2 m/s | 16 à 32 m (60 m) | oui, sans décrochage |
| F2 Looping | 295 à 299° de culbute (la voile passe à l'envers) | 2,1 à 2,3 au point bas ; 2,9 avec la ressource (2 à 3) | 16 m/s | ≤ 101 m, dont ~28 m de plongée d'accélération (150 m) | oui |
| F3 Spirale | 390 à 470° tenus | 3,1 à 3,7 (1,5 à 3,5) | 14 à 19,6 m/s (12 à 20) | 63 à 111 m pour la figure (300 m) | oui |
| F4 SAT | 480 à 580° (1 culbute) | 2,0 à 2,2 (2 à 3) | 13,5 à 14,2 m/s (10 à 15) | 45 à 93 m (250 m) | oui, accélérateur |
| F5 Hélicoptère | 774 à 790° à plat (≈ 115°/s) | 1,0 en moyenne, 1,1 à 1,2 pic (0,5 à 1) | 14 à 16 m/s (voile décrochée) | 91 à 130 m (250 m) | oui, accélérateur |
| F6 Infinity | 1 020 à 1 100° (2 culbutes ou plus) | 2,9 à 3,7 ; 3,2 à 4,3 mesuré à l'accéléromètre (3 à 4+) | 21 m/s | 107 à 112 m (400 m) | oui, accélérateur |

Écarts connus par rapport à la spec : **SAT** G pic bas (2,0 à 2,2, la spec vise 2 à 3) ; **hélicoptère** chute 14 à 16 m/s (la voile décrochée
plonge avec la rotation ; la spec ne donne pas de chute) ; **infinity** G de la rotation 1,5 en moyenne (les pics viennent des ressources).

**API pour les leçons** (lecture seule, déterministe) : voir `docs/recherche/physique-reference.md` § 15.27 (noms exacts).

## 8. Statut des leçons (chantier 9, partie leçons — fait 2026-12-14)

**Leçons.** Le wing over (F1) reste enseigné par `acro_wingover` et `acro_wingover_serie` (inchangés). Cinq leçons ajoutées au parcours « Acro au-dessus du lac »,
**index 50 à 54** (après le speedfly : les index 35 à 49 ne bougent pas, sauvegardes), dans `Sim/Missions/LessonsAcroFigures.cs`. Elles s'ouvrent l'une après l'autre
(`acro_looping` après `acro_abattee`, puis chaque figure après la précédente). Départ en vol au-dessus de la rive du lac, air calme du matin, secours prêté, **Ch'Mick
Acro taille M prêtée par l'école** (`LentWingModel` / `LentWingSize` : les régimes n'existent que sur Acro, Pivot, Vortex 3 et les bancs sont en taille M ; S et L sortent
des bornes). Niko Bio : pas de régime, non activée (décision client à venir).

| Leçon | Nom | Hauteur min. (1re étape) | Départ | Pièces |
|---|---|---|---|---|
| `acro_looping` | 51. Looping | 150 m | 240 m | 5 |
| `acro_spirale` | 52. Spirale asymétrique | 300 m | 400 m | 5 |
| `acro_sat` | 53. SAT | 250 m | 340 m | 5 |
| `acro_helico` | 54. Hélicoptère | 250 m | 340 m | 5 |
| `acro_infinity` | 55. Infinity tumbling | 400 m | 500 m | 5 |

Le départ laisse la hauteur minimale plus la perte mesurée au banc plus la marge des 40 m. La hauteur minimale n'est posée que sur la première étape (la figure fait
perdre de la hauteur) ; en dessous, « remonte d'abord » et rien n'est validé ; sous 40 m en vol, échec « trop bas ».

**Étapes (toujours une action, validation par l'API en lecture seule).**
- **Looping** : vitesse air ≥ 14,5 m/s tenue 1 s freins relâchés (`FlightEnergy.LoopSpeedShortfallMs`) → S + Maj (`Acro.Mode == Loop`) → 270° de culbute (`Loop.Completed`) → sortie propre (`Loop.CleanExit`).
- **Spirale** : vitesse ≥ 14 m/s à plat (Z) → frein de côté + sellette + Z, spirale détectée (`Spiral.Active`) → un tour tenu, 360° (`Spiral.RotationDeg` ; deux tours coûteraient près de 200 m, le banc tient 390 à 470° en 9 s) → relâcher, `Spiral.CleanExit`. Chute au-delà de 26 m/s : spirale qui pique (échec).
- **SAT** : wing over jusqu'à 40° d'inclinaison lissée → S + Maj au sommet, culbute avec roulis ≥ 60° (`TumbleActive`, `TumbleRollShare`) → 330° (`TumbleRotationDeg`) → relâcher, puis Z, `Sat.CleanExit`.
- **Hélicoptère** : S + Maj 1,5 s (vitesse ≤ 12,5 m/s) → un seul frein (`Acro.Mode == Helicopter`) → 720° à plat (`Helicopter.RotationDeg`, bancs 774 à 790) → relâcher, Z, `Helicopter.CleanExit`.
- **Infinity** : comme le SAT, mais freins tenus : 700° de culbute (`TumbleRotationDeg`, bancs 1 020 à 1 100) → relâcher, Z, `Infinity.CleanExit`.

**Fiche (menu Missions / École, avant la leçon).** Objectifs (4 étapes), brief (explication, hauteur, voile, touches), ligne « Physique mesurée » avec les chiffres honnêtes du banc
(hélico 14 à 16 m/s de chute, SAT environ 2 G, etc.), « Erreurs classiques », voile prêtée (taille M), hauteur requise, secours prêté.

**Mesure en direct (panneau de leçon, `Sim/Missions/LessonAcroLive.cs`, texte dans `LessonInfo.AcroLiveText`).** G lissé et pic (`GSmooth`, `GPeak`), rotation en cours
(culbute, cap de la spirale ou lacet de l'hélicoptère), hauteur et marge avant les 40 m (« remonte au-dessus de 150 m » avant la figure), rappel de la sortie à partir de l'étape
« tenir » (« relâche, puis Z environ 3 s »). Chaque étape a aussi sa mesure chiffrée (m/s, degrés, secondes, G ; `MeasureUnit.MetersPerSecond`, `G`, `Percent`).

**Conseils d'échec par cause** (`RetryAdvice`, `School.AdviceOf`, fr/en/es) : `ACRO_WING_REFUSED` (voile sans régime : refusée dès le départ), `V33N4_FAIL_LOOP_SPEED` (pas assez de
vitesse au looping), `V33N4_FAIL_DORSAL` (freins gardés en dorsal : looping avorté), `V33N4_FAIL_PARACHUTAL` (sortie sans Z : voile décrochée sans rotation ni accélérateur 4 s),
`V33N4_FAIL_EARLY_RELEASE` (infinity relâché avant 700°), plus les causes existantes (trop bas, décrochage, spirale qui pique).

**Tests** : `sim-tests-missions/V33AcroFigureLessonsTests.cs` (19 tests, catégorie `Acro`) : pilote scripté au clavier (`FlightControls`) → leçon validée, pilote passif → rien ne valide, trop bas →
étape non armée, échecs par cause, textes fr/en/es, aperçu des objectifs, lecture en direct. Ajoutées à l'audit (`V33ValidationCoverageTests`) ; le pilote passif de `V33ValidationTests` couvre les 55 leçons.

**Écarts honnêtes (à connaître avant la validation client).**
- **SAT et infinity : le régime ne s'engage pas au clavier** (`Acro.Mode` reste `None`) avec le geste « wing over puis S + Maj » : la vitesse du sommet est relue après la prise de frein
  (le second pic, à 9 m/s, remplace le premier à 12 m/s : seuil de 10 m/s non atteint). La culbute détectée et validée est donc celle du modèle seul (chaotique : 330° atteints ou non
  selon le moment de l'accélérateur). Les leçons valident sur la détection (`TumbleActive`, rotation, `CleanExit`), pas sur le régime, et passent avec le geste des bancs
  (S + Maj 1,5 s puis Z ; 5 s pour l'infinity). À revoir côté physique (`AcroRegime` : mémoire de vitesse du sommet) avant de promettre un SAT « propre ». `FailDorsal` du SAT (second cycle
  freins tenus) n'est pas atteint dans les scénarios joués.
- **Sortie sans Z** : l'hélicoptère sort aussi sans accélérateur dans le banc scripté (le recentrage suffit) ; l'échec « parachutal » ne tombe que si la voile reste décrochée 4 s sans Z (testé sur le SAT).
- Spirale : un tour tenu (360°) au lieu de deux (altitude) ; frein de côté + Z sans sellette diverge en spirale qui pique (échec propre « LS_FAIL_SPIRAL »).
- Tailles S et L des voiles de voltige : non ouvertes aux leçons (taille M imposée). Numérotation : « 51 » à « 55 » (index + 1), après le speedfly (44 à 50).

