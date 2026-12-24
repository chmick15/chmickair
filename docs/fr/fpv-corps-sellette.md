# FPV retravaillé — nouveau corps du pilote adapté à la sellette (chantier 10)

> **Consigne du client (2026-12-10)** : « Il faut retravailler le FPV avec nouveau corps pour
> que cela soit cohérent et bien adapté à la sellette. »

## 1. État réel vérifié (ce qui existe)

- `FirstPersonView.cs` (`Game/Paraglider/`) : caméra aux yeux, `EyeOffset` ≈ recul 26 cm
  (élévateurs visibles en V, mains et cockpit dans le bas du cadre), inclinaison de cadrage
  +8° (`ViewTiltDownDeg`), FOV réglable 75–120° (`GameSettings.FirstPersonFov`), regard libre
  souris/stick, tête du pilote masquée (ombre seule), FOV marche rétabli en quittant la vue.
- Le corps visible en FPV aujourd'hui se limite aux **poings/mains** (« FP mains », banc
  `BodyCaptures`) posés dans le cadre — **pas de corps complet**, pas de postures.
- La sellette existe et est cadrée en 3ᵉ personne depuis la v23 (`GearPreview.GearShot.Harness`,
  airbag de dos + cocon) ; le pilote porte l'identité **JIMENA JULEZ** (chantier 7, tenue
  style Kim Possible) et la machine à états du pilote (chantier 7 § 4) définit
  couché → se relève → debout → prêt.

## 2. Problème (cohérence demandée par le client)

En FPV, le corps ne correspond pas à un pilote **assis dans sa sellette** : les mains
flottent, les jambes n'existent pas dans la position assise, la posture ne change pas selon
l'état du pilote (marche / suspendu / dorsal), et le cadrage ne suit pas l'appui réel dans
la sellette (dossier, cocon, airbag). Résultat : sensation d'incohérence entre ce qu'on voit
en 3ᵉ personne (pilote assis dans la sellette) et la 1ʳᵉ personne.

## 3. Nouveau corps FPV — spécification

**F1 — Postures du corps (socle)** : un corps de pilote complet visible en 1ʳᵉ personne avec
trois postures pilotées par la machine à états du chantier 7 :
- **Debout** (marche, préparation) : jambes libres, bras au repos ;
- **Assis dans la sellette** (en vol) : jambes pliées dans le cocon, bassin calé dans
  l'assise, cuisses visibles en bas du cadre, dorsale derrière (on « sent » la sellette) ;
- **Dorsal** (figures acro F4–F6 du chantier 9) : le cadre bascule avec la vraie assiette.
Transitions animées entre postures (assis ↔ debout au décollage/atterrissage), alignées sur
les événements `PilotDown/Recover/Ready` du chantier 7.

**F2 — Bras et commandes** : les mains saisissent les élévateurs/freins au décollage et en
vol ; les **poings bougent avec l'entrée de frein** (retour visuel direct : tirer = mains
montent, relâcher = mains descendent, symétrique/asymétrique par côté) ; accélérateur visible
au pied en marche de vitesse. C'est le retour d'information le plus important du FPV : on
VOIT ce qu'on pilote.

**F3 — Sellette dans le champ** : bas du cadre = cocon/cuisses, côtés = élévateurs en V,
avant-bas = petit cockpit/poches cohérent avec la sellette équipée (boutique, `GearPreview`).
Le vêtement visible (manches, gants noirs JIMENA JULEZ, pantalon cargo kaki) correspond à
l'équipement réellement porté (couleurs `GearPreview.Outfit`).

**F4 — Cadrage cohérent avec la sellette** : position des yeux recalée sur la posture assise
réelle de la sellette (tête au dossier, pas flottante) ; `EyeOffset` et `ViewTiltDownDeg`
revus à partir du nouveau corps (banc : « FP mains » encore dans le cadre, horizon visible,
élévateurs lisibles) ; vérifier le FOV 75–120° aux deux extrêmes.

**F5 — Perf et preuves** : le corps FPV = low-poly couleurs de tenue (budget 0 €, style
procédural existant), pas de squelette lourd — animator simple à 3 postures + blend bras.
Preuves : captures FPV debout/assis/dorsal, mains au neutre / frein tiré, dans
`docs/fr/preuves/` ; banc `BodyCaptures` réactualisé.

## 4. Effort et ordre

~1,5–2 j (F1 0,75 j, F2 0,5 j, F3–F4 0,5 j, F5 inclus). Dépend du **chantier 7** (états du
pilote, identité JIMENA JULEZ) et se coordonne avec le **chantier 9** (posture dorsale des
figures) ; la passe UI/UX du chantier 2 vérifie ensuite la lisibilité (rien ne masque le HUD).

## 5. Vérifications (faites à l'écriture)

- `FirstPersonView.cs` : `EyeOffset = (0, 0.05, −0.26)`, `ViewTiltDownDeg = 8°`, FOV via
  `GameSettings.FirstPersonFov` (75–120°, slider `MainMenu.cs:1779`), tête masquée en FPV
  (`SetHeadVisible(false)`), FOV marche 68°.
- Sellette cadrée v23 : `GearPreview.cs` (`GearShot.Harness`, airbag + cocon, yaw 140°,
  pitch 8°) ; tenue = couleurs `GearPreview.Outfit` (Jacket, Glove, Helmet, Pants…).
- Aucun corps FPV complet n'existe (seuls les poings) : tout est à créer, spécifié ci-dessus.

## 6. Statut (chantier 10 — fait 2026-12-14)

**Constat à la reprise** : le § 1 était en retard sur le code. `PilotRig` (v14 à v33) dessine déjà un corps complet : bras (épaule, coude, poignet) et poings liés
à la course réelle des mains (`HandLeftCm / BrakeHandTravelCm`, 0 → 80 cm ; Maj = course complète côté clavier ; une main seule en frein de côté), cocon/jambes
(`BuildLegFairing`), élévateurs en V, tenue de Jimena Julez (haut noir à col montant, gants sans doigts noirs, cargo kaki/beige, baskets, cheveux auburn, yeux verts :
`GearLook.Apply`). Le travail du chantier a donc porté sur **le choix de posture, le cadrage et les preuves**.

| | Statut | Détail |
|---|---|---|
| **F1** postures | fait | `Sim/Pilot/PilotPosture.cs` (pur) : `Standing` (Ready, Recovering), `Lying` (Down), `Seated` (vol, secours, arbre), `Approach` (redressé jambes sorties, `ApproachPosture`, seule posture « debout » en l'air), `Supine` (figure acro : `pg.Acro.Active` ou `pg.AcroDetect.TumbleActive` et dos vers le haut, ou tête en bas franche). Lecture seule de `Sim/Flight`. Le dessin du corps (assis / debout / couché / relevé) suivait déjà `GliderPose` (ps.Standing, Lying, LyingFraction) ; la posture pilote le **cadrage** FPV (`FirstPersonView.Posture`). |
| **F2** bras et poings | fait (existant, vérifié) | poings = fraction de frein (test `HandsFollowBrakeFraction`, `SimulatedHandsTrackBrakeInput`) ; une main seule en frein de côté (capture `fpv_assis_frein30_gauche`). Écart : à 100 % de frein les poings sont à la hanche, au bord bas du cadre (réaliste) ; ce sont les suspentes de frein et les poulies qui se voient. Compensé par un regard qui suit les mains (`BrakeLookDeg`, jusqu'à +12 ° à 100 %). |
| **F3** sellette dans le champ | fait (existant, vérifié) + écart | élévateurs en V, poulies de frein, cockpit/radio, dessus du buste visibles ; Jimena vérifiée (`jimena/`). Écart : les **cuisses** ne rentrent pas dans le cadre en vol avec un horizon lisible (le buste les masque depuis l'œil) : non forcé, pour ne pas baisser l'horizon. Cheveux et baskets de Jimena : déjà faits (v32), invisibles en FPV (tête masquée). |
| **F4** yeux | fait | `ViewTiltDownDeg` 8 ° → **16 °** (poings, avant-bras, élévateurs et dessus du buste dans le bas du cadre, horizon à ~65 % de la hauteur) ; `EyeOffset` (0 ; 0,05 ; −0,26) → (0 ; 0,14 ; −0,26). Œil à 24–28 cm du corps le plus proche (jamais dans la sellette ; banc : seuil 12 cm). FOV 75° et 120° vérifiés. |
| **F5** preuves | fait | `Editor/Captures/FpvCaptures.cs` (menu « Captures FPV corps (chantier 10) », `-jimena 1` pour Jimena). Le banc `BodyCaptures` (`fp_*`) utilise la valeur par défaut, donc le nouveau cadrage. |

**Dorsal (acro).** Posture `Supine` : cadrage `TiltDownDeg 0` (au lieu de 16) et recul 22 cm, la tête cherche la voile. La caméra suit l'assiette réelle du pilote (donnée par la
simulation, rien d'animé qui la contredise) ; les changements de posture sont **lissés à vitesse bornée** (0,6 m/s, 40 °/s) pour éviter le mal de mer. Écart : le roulis n'est pas amorti.

**À voir en jeu** : voler en FPV, tirer un frein (la main puis les suspentes descendent, l'horizon baisse un peu), faire un looping avec la voile de voltige (cadre relevé,
retour sans saut), atterrir (posture d'approche), chuter puis se relever.

## 7. Pilote amélioré (proposition PR #5) : fusion avec la trajectoire des mains (2026-12-14)

Le portage de la proposition (`docs/fr/pilote-ameliore-integration.md`) **n'a pas touché au cadrage FPV** (`FirstPersonView`, `PilotPosture` inchangés) ni à l'arc des mains
(`BrakeBumpX/Z`, `BrakeHipX/Z`, désormais aussi dans `Sim/Pilot/PilotHandPath.cs`). Ajouts visibles en FPV : micro-corrections des poings ≤ 0,5 cm, poignet qui s'enroule de 10 ° à
100 % de frein, jambes pendantes qui balancent un peu (bas du cadre) et chevilles légèrement croisées au repos. Mesures `FpvCaptures` avant / après : positions des poings dans le cadre
identiques (0 % : 0,31/0,10 ; 30 % : 0,32/0,22 ; 60 % : 0,33/0,22 ; 100 % : 0,36/0,13), distance œil-corps inchangée (33,6 cm) ; `BodyCaptures` : toutes les phases ≥ 2 cm (pire 2,1 cm).
Cocon et sellette de course : jambes inchangées (le fuseau est fixe).

## 8. Vue pilote réaliste, lot 1 (2026-12-24)

> Ce chapitre remplace les valeurs de cadrage des chapitres 5 à 7.

**Explication.** Mesure du défaut : caméra à (0 ; 0,14 ; −0,26 m) des yeux, donc derrière le cou. On voyait l'encolure ouverte, et au neutre les épaules cachaient les poings, alors que le banc
les disait « dans le cadre » (il ne teste pas ce qui les cache). Nouveaux réglages :

| Réglage | Avant | Maintenant |
|---|---|---|
| Recul / hauteur depuis l'œil | −26 cm / +14 cm | −14 cm / 0 |
| Point de référence | œil calculé | œil du modèle FBX |
| Regard libre | arc autour du cou | pivot sur place (`ViewBaseLocal`) |
| Inclinaison | 16° | 18° (figures : 8°), horizon tenu à 70 % jusqu'à 20° de tangage, puis de moins en moins |
| Champ horizontal par défaut | 110° | 100° |
| Buste | FBX | `TorsoFp`, lisse et fermé, en vue pilote seulement |

Référence : captures du client du 24/12/2026. Mousquetons en bas, élévateurs en V jusqu'au-dessus de l'horizon, poings à l'extérieur, manches vers les coins, cuisses et vario au centre. Le buste de la vue
pilote est allongé de 40° de plus qu'en vue extérieure (`FpReclineDeg`) et les épaules reculent derrière les yeux (`FpShoulderBack`).

**Pratique.** Vole en vue pilote (touche V) : regarde en bas, sur les côtés, accélère, freine à fond, pose-toi. Captures : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.FpvCaptures.Run -captureDir <dossier>` (`-sex woman` pour la pilote).

**Exercice.** Mets le champ de vision à 75° puis à 120° dans les Réglages. Lequel fait paraître les montagnes les plus grandes ? (Réponse : 75°.)

## 9. Mains et sensations, lot 2 (2026-12-24)

**Explication.** La tête est une masse au bout d'un ressort (le cou) : 1,9 Hz, amortissement 0,62. `HeadMotion.Step` reçoit seulement des grandeurs de la simulation : changement de vitesse du
pilote, G, vitesse de virage, variation du vent. Bornes : 5,5 cm, menton 4,5°, regard dans le virage 12°, frémissement 0,35°. Mesures en vol : 3,4 cm sous 1,9 G en thermique, 5,4° de regard dans le virage, 3,3 cm au posé.

**Pratique.** Réglages → Affichage → « Vue pilote ». Vole en thermique avec « Mouvements de tête » à 0 %, puis à 100 %.

**Exercice.** À quoi sert de couper l'anticipation du virage quand le joueur tourne la tête à la souris ? (Réponse : sinon le jeu et le joueur bougeraient la vue en même temps.)

## 10. Matières, lot 3 (2026-12-24)

**Explication.** À 30 cm des yeux, une couleur unie paraît en plastique. Le relief vient de textures calculées par le jeu (aucun fichier, aucune licence) : plis, coutures, ripstop pour le buste (1024 px, une tuile = tout le buste),
plis répétés pour les manches et le pantalon, chevrons pour les sangles. Le vario garde une valeur moyenne par seconde et dessine 30 barres : au-dessus de la ligne, ça monte.

**Pratique.** Fais trois tours dans un thermique et lis l'historique du vario : le côté du cercle qui monte le mieux se voit dans les barres.

**Exercice.** Pourquoi réserver une cascade d'ombres aux 12 premiers mètres ? (Réponse : une carte d'ombres a un nombre fixe de pixels ; étalée sur 50 m, l'ombre d'une sangle de 2 cm disparaît.)

## 11. Ambiance, lot 4 (2026-12-24)

**Explication.** Le vent relatif vient de la direction de vol. `PilotEarLaw` compare cette direction au regard : de face, le son est centré ; tête tournée à gauche, l'oreille droite prend le vent (plus fort, plus clair) ; nuque au vent,
c'est plus sourd. Les grincements suivent une réserve d'énergie : chaque variation de G ou d'appui la remplit, le temps la vide ; au-dessus du seuil, un grincement part (0,7 s d'écart au moins).

**Pratique.** Au casque audio, vole droit et tourne lentement la tête à gauche, puis à droite. Fais ensuite quelques wing-overs et écoute la sellette.

**Exercice.** Pourquoi la sellette reste-t-elle muette en virage stable à 2 G ? (Réponse : la charge est forte mais ne change pas.)
