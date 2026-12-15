# Leçons de l'école — analyse et recommandations (non branché)

> Document rattaché au cahier général `docs/fr/cahier-de-branchage.md` (chantier 1b). Comme
> `meteo-thermiques-ameliorations.md` et `cahier-branchage-voiles.md` : état réel vérifié dans le
> code, manques, propositions chiffrées L1–L6 — Claude n'a plus qu'à vérifier et brancher.

> **Statut (2026-12-14) — semaine 1 branchée, à valider à l'écran :** L1, L2, L3, prévisualisation des objectifs, MS1, MS2, MS3
> (détail et adaptations au § 6 ci-dessous). **Fin de l'école (2026-12-14) : L4, L5 branchés, L6 branchée pour ce qui ne dépend pas du réseau (détail § 7).** **Missions (2026-12-14) : MS4, MS5 et défi du jour branchés (détail § 8).** Restent reportés : le circuit partagé de L6 (multijoueur) et le défi hebdomadaire. **Attention : le jeu compte
> maintenant 50 leçons** (cursus de 35 + 15 des parcours acro, speedfly et compléments), pas les 18 de ce document ; les § 1 à 2 sexies
> décrivent les 18 premières, le § 6 donne l'état réel des 50.

## 1. État réel (vérifié dans le code)

| Élément | Où | Constat |
|---|---|---|
| 18 leçons enchaînées | `Lessons.cs:180–201` (`LessonCatalog.All()`) | prévol → gonflage → décollage → virages → sellette → oreilles → thermique → premier vol → approche → brevet pilote → SIV asym → SIV frontale → pente → soaring → acro → speedfly → longue distance → triangle ; chaque leçon exige la précédente (`School.BlockOf`, plus `Requires` et `MinFlights`) |
| Recommandation du moniteur | `School.cs` (`FirstOffer`, `AfterPass`, `AfterFail`, `ComesToSuggest`) | il propose la première leçon à la première rencontre, puis la suivante après une réussite ; sur échec, il repropose la même avec un conseil |
| Conseils d'échec | `School.AdviceOf` (`School.cs:139–150`) + clés `LS_FAIL_*` / `SCH_ADV_*` (`strings.csv:818–915`) | **5 causes seulement** : crash, arbre, posé prématuré, posé trop loin, trop bas (acro) — plus un conseil générique. Aucun conseil préventif, aucun conseil lié à la voile |
| Diplômes | `School.Diplomas` | une licence par leçon au plus (`decollage`, `cross`, `siv`…) |
| Voile des leçons | `LessonCatalog.StartWingOf` (`Lessons.cs:384`) | **aucune leçon n'impose ni ne recommande de voile** : le pilote vole avec sa voile équipée ; `StartWingOf` ne gère que l'état de départ (rangée / étalée / en vol). La boutique mappe `wing_ecole` → Niko École 2 M (`ShopCatalog.cs:167`) mais l'école ne s'en sert pas |
| Briefs | clés `LS_*_BRIEF` (`strings.csv:785–856`), touches `{k:…}`/`{c:…}` | courts et corrects ; le prévol enseigne déjà « freins à fond {k:s} + Maj » pour affaler |
| Leçon oreilles (index 5) | `LS_OREILLES_BRIEF` | présente oreilles + accélérateur comme la méthode standard de descente/accélération — **à réviser après M2** (oreilles fatales sur parakites) |
| Leçon virages (index 3) | `LS_VIRAGES_BRIEF` | « sans décrocher » — à enrichir après M1 (plafond de frein par voile, frein par impulsions) |
| Leçon speedfly (index 15) | `LS_SPEEDFLY_BRIEF` | couloir de 2 balises, accélérateur enfoncé, sans freiner — à aligner avec les règles des disciplines en ligne (`regles-disciplines-en-ligne.md`) |
| Tests existants | `sim-tests/V21Tests.cs` (4), `V22Tests.cs` (14), `V25SchoolTextTests.cs` (5) | construction des tâches, blocages, textes — la base de régression est là |

## 1.2 Ce que le pilote ne reçoit pas aujourd'hui (manques)

- **M-a** : aucune recommandation de voile ni de taille à l'école, aucun renvoi boutique — alors
  que 20 voiles existent et que le choix de taille/PTV change le comportement (cf.
  `cahier-branchage-voiles.md` § 5).
- **M-b** : les causes d'échec nouvelles ne sont pas couvertes (décrochage, fermeture, spirale,
  balise manquée) — le moniteur répond « relis la consigne » (`SCH_ADV_GENERIC`).
- **M-c** : la recommandation de la leçon suivante est **fixe** (index + 1) : elle ignore la voile
  possédée, le PTV, les licences et les leçons ratées plusieurs fois.
- **M-d** : les briefs ne reflètent pas les nouveaux comportements attendus des voiles (M1/M2) ni
  la visualisation des thermiques (P7 de `meteo-thermiques-ameliorations.md`).

## 2. Propositions (chiffrées, à brancher dans l'ordre)

### L1 — Recommandation de voile par leçon (~0,5 j) — ✅ branché 2026-12-14 (§ 6)
Champ `WingKey` (clé de gamme/voile conseillée) sur `LessonDef` pour les 18 leçons (école →
`niko_ecole`, thermique/cross → `piej_cross` ou l'Épure, SIV/acro → voile tolérante, speedfly →
`nanard_sprint`/`volta`, longue/triangle → `piej_boree`/`javelot`) ; affichage dans le brief et le
dialogue du moniteur : « leçon X — voile conseillée : Y (taille selon ton PTV) » + renvoi
boutique si non possédée (réutilise l'écran d'achat M3).
Fichiers : `Lessons.cs`, `HikeFlySchool.cs`, `MissionHud.cs`, `strings.csv` (~20 clés).
Tests : chaque `WingKey` existe dans le catalogue ; le conseil s'affiche ; i18n 3 langues.

### L2 — Conseils d'échec enrichis (~0,5 j) — ✅ branché 2026-12-14 (§ 6)
Nouvelles causes et conseils : décrochage (`LS_FAIL_STALL` → « lâche les freins, laisse la voile
reprendre de la vitesse, reprends ~30 % à la ressurge »), fermeture (`LS_FAIL_COLLAPSE` →
« contre-tire doucement du côté ouvert, cap vers le terrain »), balise manquée / hors délai
(`LS_FAIL_GATE`), posé dur hors zone. Étendre `School.AdviceOf` (mapping exhaustif
cause → conseil) et les tasks qui posent les `FailKey`.
Fichiers : `Lessons.cs` (tasks), `School.cs`, `strings.csv` (~10 clés × 3 langues).
Tests : mapping exhaustif (toute `FailKey` émise a un conseil) ; V21/V22 restent verts.

### L3 — Briefs mis à jour après M1/M2 (~0,25 j) — ✅ branché 2026-12-14 (§ 6)
Virages : enseigner le frein par impulsions et le plafond de frein (« une touche seule = virage
stabilisé ; Maj = décrochage volontaire ») ; oreilles : avertissement parakites (« sur une
mini-voile, préfère l'accélérateur ») et descente attendue par famille ; cohérence avec le guide
(`guide-des-voiles.md` § 6, chantier 1 M4).
Fichiers : `strings.csv` uniquement (`LS_VIRAGES_BRIEF`, `LS_OREILLES_BRIEF` et leurs conseils).
Tests : `V25SchoolTextTests` + `LocalizationTests` (3 langues, format `%d`/`%.1f`).

### L4 — Recommandation contextuelle du moniteur (~1 j) — ✅ branché 2026-12-14 (§ 7)
`AfterPass` choisit la leçon suivante selon le profil : voile possédée (possède une parakite →
propose speedfly ; voile hors PTV → conseil boutique avant la suite), licences obtenues, leçon
ratée ≥ 2 fois → conseil ciblé L2 avant de passer la suite. La chaîne par défaut (index + 1)
reste le cas général — on ne redessine pas le cursus.
Fichiers : `School.cs` (`AfterPass`), `MissionProgress.cs`, `HikeFlySchool.cs`.
Tests : 3 profils (débutant sans voile / parakite / PTV hors plage) → offres attendues ;
V22 restent verts.

### L5 — Leçon « choisir sa voile » + thermique assisté (~0,5 j) — ✅ leçon branchée 2026-12-14 (§ 7) ; aide P7 en option, non reliée
Nouvelle leçon courte (index après le premier vol) : choisir taille/voile selon son PTV à la
boutique (dépend de M3, écran d'achat) avec validation par le moniteur ; en option, la leçon
thermique gagne l'aide de visualisation P7 si elle est branchée.
Fichiers : `Lessons.cs`, `HikeFlySchool.cs`, `strings.csv` (~8 clés).
Tests : la leçon se débloque après `premier_vol` ; comptage des leçons mis à jour dans les tests.

### L6 — Speedfly aligné sur les disciplines en ligne (~0,5 j) — 🟡 briefs branchés 2026-12-14 ; circuit partagé en attente du multijoueur (§ 7)
Le même couloir/balises sert à la leçon et au slalom en ligne (mêmes POI que
`regles-disciplines-en-ligne.md` § 1) ; le brief enseigne la consigne de discipline (portes,
accélérateur, pas de frein maintenu) ; la leçon précise que la discipline en ligne (chantier 3)
réutilise ce circuit.
Fichiers : `Lessons.cs` (Points/Radius), `strings.csv`.
Tests : les POI référencés existent dans la région ; V21/V22 verts.

## 2 bis. Recommandation complète des 18 leçons (voile, niveau, déblocages)

Niveaux actuels : **3 licences** délivrées par les leçons — `decollage` (premier vol, index 7),
`cross` (brevet pilote, index 9), `siv` (SIV frontale, index 11) — chacune avec un bonus de
pièces (`LicenceBonus`). Ces licences conditionnent les **missions** (`MissionDef.Licence`) et
les **compétitions** (`CompetitionDef.Licence`). Les autres leçons donnent des pièces
(`RewardCoins` 2–5). Taille de voile : toujours « selon ton PTV » (plages dans `voiles-data.js`).

| # | Leçon | Niveau débloqué | Voile recommandée | Ce que ça débloque ensuite |
|---|---|---|---|---|
| 0 | Pré-vol | 2 pièces | Niko École 2 | (apprentissage) |
| 1 | Gonflage | 2 pièces | Niko École 2 | (apprentissage) |
| 2 | Décollage | 2 pièces | Niko École 2 | (apprentissage) |
| 3 | Virages | 2 pièces | Niko École 2 | (apprentissage — brief L3 : frein par impulsions) |
| 4 | Sellette | 2 pièces | Niko École 2 | (apprentissage) |
| 5 | Oreilles | 2 pièces | Niko École 2 | (apprentissage — brief L3 : oreilles déconseillées sur parakites) |
| 6 | Thermique | 3 pièces | Piej Cross 5 | (apprentissage — aide P7 si branchée) |
| 7 | Premier vol | **licence `decollage`** + 3 + 10 pièces | Niko Bio (tolérante) | **missions 1–3** (dist_alpages_3, précisions Saint-Aile et Port) + compétitions licence `decollage` |
| 8 | Approche | 3 pièces | Niko Bio | (apprentissage du posé visé) |
| 9 | Brevet pilote | **licence `cross`** + 30 pièces (+ posé < 25 m) | Piej Cross 5 | **missions 4–8** (dist_cumulus_6, balises ×2, gains ×2) + compétitions licence `cross` |
| 10 | SIV asym | 3 pièces | Niko Bio (stable pour incidents) | préparation SIV |
| 11 | SIV frontale | **licence `siv`** + 3 + 30 pièces | Niko Bio | **missions 9–10** (dist_venturi_8, balises brise) + compétitions licence `siv` |
| 12 | Pente | 3 pièces | Ch'Mick Épure 2 (hike) | (apprentissage du vol de pente) |
| 13 | Soaring | 3 pièces | Piej Cross 5 / Épure 2 | (apprentissage du dynamic) |
| 14 | Acrobatie | 4 pièces | Ch'Mick Acro (dédiée) | (figures au-dessus du lac, 40 m mini) |
| 15 | Speedfly | 4 pièces | Nanard Sprint 11 ou Volta 13 | prépare la discipline speedfly en ligne (L6, chantier 3) |
| 16 | Longue distance | 5 pièces | Piej Borée 2 (EN-D) | (cross 5 km) |
| 17 | Triangle | 5 pièces | Ch'Mick Javelot 2 (finesse 10,4) | (cross en triangle) |

Règles de recommandation à brancher (reprend L1) : le champ recommande une **gamme** ; la taille
se calcule du PTV (§ 5 de `cahier-branchage-voiles.md`) ; si la voile n'est pas possédée →
renvoi boutique (l'école ne l'impose jamais : le joueur vole toujours avec sa voile équipée).

## 2 sexies. Actions du joueur — leçon par leçon (extrait du code, vérifié)

**Règle commune à respecter pour tout branchage (leçons, missions, défis)** : chaque élément est
une suite d'actions **explicites** du joueur — consigne affichée (clé i18n, touches réelles via
`{k:x}`), condition vérifiée sur la simulation, retour visible (coche, son, repère) à chaque
validation. **Aucune validation passive silencieuse.** Les 18 leçons respectent déjà cette règle
(`LessonStep.Done` vérifié sur la sim, cases `Manual` cochées par le joueur Entrée/A, repères
`Aim` suivis par le guidage) : le tableau ci-dessous est l'état réel, à conserver tel quel en cas
de doute. Les missions ne l'ont pas encore (voir MS5, § 2 quater) ; le défi du jour le réutilisera
(§ 2 quinquies).

| # | Leçon | Actions du joueur (étapes réelles, dans l'ordre) | Réussite quand… |
|---|---|---|---|
| 0 | Pré-vol | Étaler la voile ; cocher la check-list une à une (Entrée/A) : sellette, casque, suspentes, secours en place, poignée de secours (9 cases, v21) ; vérifier les freins libres (mesuré 1 s, freins < 5 %) ; lire le bulletin ; rester face au vent 2 s (± 30°) | les 9 cases sont cochées |
| 1 | Gonflage | Gonfler la voile (course de frein progressive) ; la tenir stable au-dessus de la tête 4 s ; la « tuer » freins à fond 1 s (voile affaissée ≥ 50 %) | voile tuée proprement au sol |
| 2 | Décollage | Gonfler et lancer ; rester stable en vol 10 s ; freiner à mi-course (40 %) pendant 2 s sans décrocher | freinage tenu 2 s |
| 3 | Virages | Lancer ; virage gauche 90° ; virage droite 90° | les 2 virages sont enchaînés |
| 4 | Sellette | Lancer ; virage gauche 40° assis en sellette ; virage droite 40° | les 2 virages en sellette |
| 5 | Oreilles | Lancer ; faire les oreilles 3 s (traction > 80 %) ; mettre l'accélérateur 3 s (> 70 %) | oreilles + accélérés tenus |
| 6 | Thermique | Lancer (Alpages) ; trouver l'ascendance (vario > +0,5 m/s pendant 3 s) ; gagner 30 m dans la colonne | +30 m en thermique |
| 7 | Premier vol | Lancer (pente-école) ; voler 20 s vers le posé (repère, rester à < 400 m du posé, sans fermeture ni décrochage) ; se poser dans le cercle de 30 m | posé dans le cercle → licence `decollage` |
| 8 | Approche | (départ en vol au-dessus de l'atterro) planer jusqu'à < 15 m du sol ; se poser debout dans la zone | posé debout |
| 9 | Brevet pilote | Lancer de la Crête du Soaring ; gagner 150 m en thermique (repère) ; se poser dans le cercle de 25 m | posé < 25 m → licence `cross` |
| 10 | SIV asym | Lancer (Alpages) ; voler stable 10 s ; laisser le moniteur provoquer la fermeture asymétrique ; la rouvrir et reprendre un vol normal | fermeture récupérée |
| 11 | SIV frontale | Lancer ; stable 10 s ; fermeture frontale provoquée par le moniteur ; récupérer | frontale récupérée → licence `siv` |
| 12 | Pente | Lancer de la Crête ; suivre la ligne de pente sur 300 m sous 60 m du relief, sans décrocher | 300 m de vol de pente |
| 13 | Soaring | Lancer de la Crête ; trouver la portance dynamique (vario > +0,3 pendant 3 s) ; gagner 20 m en dominant | +20 m en dynamic |
| 14 | Acrobatie | (départ en vol au-dessus du lac, 120 m) wing-over gauche 180° ; wing-over droite 180° ; 360 engagé | 3 figures enchaînées (échec sous 40 m) |
| 15 | Speedfly | Lancer (déco Cumulus) ; franchir la balise Saint-Aile (cylindre 250 m) ; franchir l'atterro Saint-Aile | parcours 2 balises |
| 16 | Longue distance | Lancer (déco Cumulus, journée thermique) ; s'éloigner de 5 km du décollage (repère) | 5 km franchis |
| 17 | Triangle | Lancer ; franchir 3 balises dans l'ordre (400 m) : Saint-Aile, atterro Saint-Aile, atterro Soaring | triangle bouclé |

Chaque étape = clé `LS_*` affichée + condition vérifiée ; l'échec garde ses causes `LS_FAIL_*`
(crash, arbre, posé prématuré, trop loin, trop bas). Le branchage ne doit **pas réduire** ce
détail : toute nouvelle leçon (L5 « choisir sa voile ») suit le même format, au moins 3 actions.

### Prévisualisation et progression des objectifs (décision client) — ✅ branché 2026-12-14 (§ 6)

Décision du client : **tous les objectifs d'une leçon sont visibles AVANT de la commencer**, puis
la liste se coche au fur et à mesure, avec la mesure en direct sur les objectifs chiffrés. C'est
une exigence d'affichage, pas une refonte des étapes (elles existent déjà, § ci-dessus) :

- **Avant la leçon (brief/écran de départ)** : la vue `Lessons` de `HikeFlySchool` liste
  **toutes** les étapes de la leçon choisie (clés `LS_*` existantes, cochables en lecture), avec
  les actions clavier de chacune. Le joueur sait exactement ce qu'on lui demandera avant de
  s'élancer.
- **Pendant la leçon (HUD)** : la check-list reste visible — objectifs validés cochés ✓,
  objectif courant en surbrillance, objectifs suivants grisés. Aucun texte nouveau à inventer :
  ce sont les mêmes clés que le brief.
- **Progression en direct des objectifs chiffrés** : chaque étape expose une progression
  lisible (0..1) — ajout d'un `LessonStep.Progress(pg)` facultatif (défaut 0/1) : holds
  « X/4 s », gain « 18/30 m », distance « 3,2/5,0 km », virage « 120/180° », posé « 42/25 m »
  (rayon restant). Exemple client : « si je dois prendre de la hauteur, je vois combien il me
  reste ». Les étapes binaires (case cochée, fermeture provoquée) restent ✓/○.
- **Effort** : ~0,5–0,75 j (brief complet + HUD check-list + `Progress` sur ~8 types d'étapes) +
  ~10 clés i18n FR/EN/ES ; tests : liste complète affichée avant le départ, progression
  monotone 0→1, aucune régression V21/V22/V25.

## 2 ter. Vérification UI/UX (faisabilité — faite)

- **École** : `HikeFlySchool` a déjà 4 vues (`Menu`, `Lessons`, `Diplomas`, `Result`) — ajouter la
  « voile conseillée » dans le dialogue du moniteur et dans la liste des leçons, et le niveau
  (badge licence) dans `Diplomas`, ne demande **aucun nouvel écran** : faisable sans risque.
  Contraintes : charte du chantier 2 (jamais deux textes au même endroit, troncature interdite),
  i18n FR/EN/ES, format `%d`/`%.1f`.
- **Missions** : `MissionsMenu`/`MissionHud` affichent déjà liste, brief, meilleur score et
  essais (`_done`, `_best`, `_tries`) — ajouter la voile recommandée et le niveau requis (badge
  licence) est faisable ; verrouillage actuel par licence déjà géré.
- **Défis (nouveau)** : un panneau de plus dans le menu missions suffit ; aucune dépendance
  réseau (défi déterministe par date) — faisable, voir § 2 quinquies.

## 2 quater. Missions — état et actualisations

État vérifié : **10 missions** (`MissionCatalog.cs:42–51`, jalon 6) — 3 Distance, 2 Précision,
3 Balises (score = temps), 2 Gain d'altitude ; gated par licence (`decollage` ×3, `cross` ×5,
`siv` ×2) ; récompenses 5–25 pièces ; meilleur score et essais sauvegardés.

Actualisations à brancher (avec les leçons) :

- **MS1 ✅ 2026-12-14 — Voile recommandée par mission** : même mécanique que L1 (`WingKey` sur `MissionDef`,
  badge dans le menu) — ~0,25 j.
- **MS2 ✅ 2026-12-14 — Briefs mis à jour après M1/M2** : les missions SIV et les posés de précision
  enseignent le frein par impulsions et la récupération E5 — ~0,25 j.
- **MS3 ✅ 2026-12-14 — Cohérence récompenses** : aligner les pièces des missions sur la nouvelle économie
  (leçon L5 ajoutée, bonus de licence inchangés) — revue simple, ~0,25 j.
- **MS4 ✅ 2026-12-14 (§ 8) — Gain d'altitude = nouveau kind `Altitude`** : les 2 missions Lift passent sur le kind
  prévu par les disciplines en ligne (même score = gain maximal sur durée) — ~0,5 j, à faire
  **avec le chantier 3** (le kind est défini dans `regles-disciplines-en-ligne.md` § 1).
- **MS5 ✅ 2026-12-14 (§ 8) — Étapes guidées de mission (NOUVEAU — actions du joueur)** : aujourd'hui une mission
  n'affiche qu'un objectif brut (`MS_OBJ_*`) et une barre de progression — le joueur n'a
  **aucune action intermédiaire** à faire pour valider, contrairement aux leçons (§ 2 sexies).
  Ajouter `MissionDef.Steps` (jalons facultatifs, calqués sur `LessonStep` mais **jamais fatals** :
  une mission reste réussissable même si un jalon est ignoré) : consigne affichée (`MS_STEP_*`),
  condition vérifiée sur la sim, repère optionnel, progression dans `MissionHud` (jalon courant +
  barre existante). ~0,5 j + ~20 clés i18n FR/EN/ES. Actions attendues par mission :

| Mission | Actions du joueur (jalons proposés, dans l'ordre) | Validation officielle (inchangée) |
|---|---|---|
| dist_alpages_3 | décoller proprement (sans fermeture) ; prendre ≥ 100 m au-dessus du déco avant de filer ; passer la moitié (1,5 km, repère) | 3 km du déco (+5 pièces) |
| precision_saint_aile | rejoindre le posé avec ≥ 150 m d'altitude ; survoler la cible (approche en 8) ; finale face au vent | posé dans la cible, score 0–100 (+8) |
| precision_port | idem, repère Port | posé dans la cible (+8) |
| dist_cumulus_6 | décoller ; exploiter une ascendance en route (vario > +0,5, 3 s) ; passer la moitié (3 km) | 6 km du déco (+12) |
| gates_cumulus | ouvrir la carte et repérer l'ordre ; franchir la balise Saint-Aile (400 m) ; franchir l'atterro Saint-Aile | 2 balises, chrono au décollage (+15) |
| gates_alpages | repérer l'itinéraire ; balise Saint-Aile ; balise atterro Saint-Aile (post-frontal) | 2 balises (+15) |
| lift_cumulus_200 | trouver l'ascendance (vario > +0,5, 3 s) ; se caler dans le cœur (360 serrés) | +200 m de gain (+12) |
| lift_brise_150 | trouver la bulle ; se caler dans le cœur | +150 m de gain (+10) |
| dist_venturi_8 | décoller ; traverser le Venturi avec ≥ 80 m de marge au sol ; passer la moitié (4 km) | 8 km du déco (+20) |
| gates_brise | repérer l'itinéraire ; balise atterro Port ; balise port_thermique | 2 balises (+25) |

## 2 quinquies. Défis — faisabilité (vérifiée) — ✅ défi du jour branché 2026-12-14 (§ 8), hebdomadaire reporté

Il n'existe **aucun système de défis** aujourd'hui. Faisabilité d'un « Défi du jour » léger :

- **Principe** : 1 défi par jour, déterministe (graine = date UTC), réutilise `MissionKind`
  (Distance/Précision/Balises/Gain) et les préréglages météo existants ; récompense en pièces
  une seule fois par jour (`_daily` dans `MissionProgress`, migration de sauvegarde simple) ;
  en multijoueur, récompense gelée comme le reste (chantier 3).
- **Faisable sans serveur** : tout est calculé localement, vérifiable par tests (même graine =
  même défi) — ~1–1,5 j (catalogue de gabarits + sélection par date + UI panneau + tests).
- **Actions du joueur (règle commune § 2 sexies)** : le défi réutilise les étapes guidées MS5 du
  kind du jour. Déroulé : ouvrir le panneau Défi (consigne du jour, gabarit, récompense) →
  bouton « Voler le défi » → réaliser les actions intermédiaires (jalon courant affiché au HUD,
  comme en mission) → écran de fin « Défi validé ✓ » avec récompense (une seule fois par jour,
  badge `DailyDone`) ; un nouvel essai reste possible sans récompense. Le panneau affiche la date
  (« Défi du JJ/MM ») pour rendre visible le caractère quotidien.
- **✅ décision client (actée) — récompense** : **pièces ET cosmétique**. Montant conseillé :
  10 pièces (entre une leçon et une mission) + un cosmétique spécial du défi (badge « Défi du
  jour » visible sur le profil/la fiche pilote, distinct par jour ou par série de jours
  consécutifs — streak à 3/7/30 jours). La valeur exacte des pièces reste ajustable à la revue
  d'économie (MS3).
- **✅ décision client (2026-12-10)** : défi hebdomadaire **reporté** (même mécanique, graine
  semaine ISO) — non branché en semaine 1, à reprendre plus tard.

## 3. Non recommandé

Refonte du cursus des 18 leçons (il est cohérent et testé), voix du moniteur, tutoriel contextuel
global hors école (l'offre du moniteur + les briefs suffisent), sous-titres synchronisés.

## 4. Ordre conseillé

**L3** (juste après M1/M2 du chantier 1, ils changent la physique enseignée) → **L2** → **L1** →
**L4** → **L5** (après M3, écran d'achat) → **L6** (après le chantier multijoueur, qui pose les
circuits des disciplines). **Prévisualisation des objectifs de leçon** (§ 2 sexies, décision
client) avec **L1** (même écran `Lessons`). En parallèle des leçons : **MS1–MS3** (missions, même
mécanique que L1–L3), **MS5** (étapes guidées — actions du joueur par mission, après MS1),
**MS4** avec le chantier 3, et le **défi du jour** (§ 2 quinquies, réutilise MS5, récompense
✅ pièces + cosmétique) après MS1–MS3. Effort total leçons ≈ 4 j, missions ≈ 1,75 j,
défis ≈ 1–1,5 j.

## 5. Vérifications (faites à l'écriture de ce document)

- Leçons, offres, conseils et blocages vérifiés dans `Lessons.cs` (585 lignes) et `School.cs`
  (182 lignes) ; clés `LS_*`/`SCH_*` comptées dans `strings.csv` (95 `LS_*`).
- Niveaux et déblocages vérifiés : licences `decollage`/`cross`/`siv` (`Lessons.cs:187,191,194`),
  gating des missions (`MissionDef.Licence`) et des compétitions (`CompetitionDef.Licence`).
- Missions : 10 définitions lues (`MissionCatalog.cs:42–51`), kinds et récompenses relevés ;
  sauvegarde meilleur score/essais vérifiée (`MissionProgress`).
- Défis : absence de système existant confirmée (aucune classe `Challenge`/`Defi` dans le code) ;
  faisabilité du défi déterministe par date validée sur le papier (réutilisation `MissionKind`,
  préréglages et progression).
- UI/UX : vues de l'école (`HikeFlySchool`), menu et HUD missions (`MissionsMenu`, `MissionHud`)
  vérifiés — aucun nouvel écran nécessaire, faisabilité confirmée sous la charte du chantier 2.
- Base de régression existante : V21 (4 tests), V22 (14), V25SchoolText (5) — aucune modification
  du code de leçons faite à ce stade.
- Actions de validation des leçons extraites du code réel : switch `Build` de `Lessons.cs`
  (étapes `LessonStep` par leçon : check-list 9 cases du pré-vol, holds 3–4 s, pas de virage,
  cylindres de balises 250/400 m, repères `Aim`) ; causes d'échec `LS_FAIL_*` vérifiées dans
  `LessonTask.Update`.
- Missions : objectif unique sans étapes confirmé — `GatesTask`/`DistanceTask`/`GainTask`/
  `PrecisionTask` (`Tasks.cs`) n'exposent qu'un `ObjectiveKey` (`MS_OBJ_*`) et un `Progress`
  ; d'où la proposition MS5 (jalons non fatals).
- Prévisualisation des objectifs : liste des étapes déjà disponible en mémoire
  (`LessonTask.Steps`, `LessonStep.TextKey`) — l'écran de brief peut tout lister sans nouveau
  calcul ; la progression chiffrée demande le `LessonStep.Progress(pg)` proposé (défaut 0/1).
- Récompense du défi : décision client du 2026-12-09 — pièces **et** cosmétique (badge « Défi
  du jour », streak 3/7/30 jours conseillé) ; seule la valeur en pièces reste ajustable à MS3.
- Le comportement des voiles cité (plafond de frein, oreilles parakites) est documenté dans
  `cahier-branchage-voiles.md` § 3 (mesures au banc du 2026-12-09).

## 6. Branchage semaine 1 (2026-12-14) — état réel pour les 50 leçons

Chantier 1b, partie semaine 1 : L1, L2, L3, prévisualisation des objectifs, MS1, MS2, MS3. **Ne réduit aucune étape existante** (156
étapes sur 50 leçons, vérifiées par `V33Chantier1bTests`). Code : voir l'entrée du `CHANGELOG.md` du 2026-12-14.

### 6.1 Adaptations à la spécification

- **50 leçons, pas 18** : cursus d'origine de 35 leçons (index 0 à 34) puis parcours « Compléments » (2), « Acro au-dessus du lac » (6) et
  « Speedfly » (7). La voile conseillée se lit dans une table par identifiant de leçon (`LessonAdvice`), pas dans un champ de `LessonDef`
  (trois fichiers de leçons, un seul endroit à relire) ; un test interdit une leçon sans voile.
- **Voile prêtée** : les sept leçons du speedfly prêtent la Cometa 1 (`LessonCatalog.LentWingModel`) ; la fiche l'affiche comme voile
  conseillée sans renvoi boutique. Les autres : taille du modèle calculée du poids équipé du pilote (`WingFit.Advise`) et « tu l'as » ou
  « à la boutique ». L'école n'impose jamais la voile (achat hors PTV jamais bloqué).
- **Brevet exigé déduit, jamais écrit à la main** : `LessonAdvice.RequiredLicence` remonte la chaîne des leçons à réussir (précédente du
  cursus ou du parcours, leçons exigées). Toutes les leçons après la formation SIV exigent le brevet `siv` (le cursus est une chaîne) ;
  les parcours speedfly exigent le brevet de pilote, l'acro le SIV, les compléments le brevet initial.
- **Brevets et pièces** (inchangés) : `decollage` à `premier_vol` (+10), `cross` à `brevet_pilote` (+20), `siv` à `siv_frontale` (+30) ;
  les 47 autres leçons donnent 2 à 5 pièces et aucun brevet. Le brevet ouvre 8 missions + 5 compétitions (`decollage`), 8 + 4 (`cross`),
  2 + 2 (`siv`) : listées par nom dans la fiche de la leçon qui le délivre.
- **Physique enseignée** (L3) = celle d'aujourd'hui, pas celle des briefs d'avant M1/M2 : sans Maj, un frein plafonne à 0,9 × le frein de
  décrochage de la voile (une touche seule : stabilisé) ; Maj = course complète = décrochage volontaire ; oreilles jamais fatales (≈ 2,6 m/s
  sur voile standard, 2,2 à 3,5 sur parakite) mais peu utiles sur une mini-voile ; relâcher les oreilles avant de freiner.
- **L2 déjà en partie fait** (lot V33-RETRY-POSE : conseil par cause × exercice, décrochage, spirale, course, posé dur sur les parcours
  ajoutés). Ajouté ici : décrochage, fermeture et balise manquée **dans toutes les leçons**, plus `LS_FAIL_SPIRAL` qui avait encore le
  conseil générique. Pas de « hors délai » : aucune leçon n'a de limite de temps.
- **HUD** : la règle « une ligne en vol » du guide d'interface (§ 4) cède à la décision client : en vol, le panneau montre la consigne et
  sa mesure, les deux objectifs suivants et le compte des validés (la liste complète reste à pied, avant le départ).

### 6.2 Recommandation de voile par leçon (L1)

| # | Leçon | Voile conseillée | Brevet exigé | Obtenu / pièces | Étapes (chiffrées) |
|---|---|---|---|---|---|
| 1 | `prevol` | Niko École 2 | — | 2 | 9 (2) |
| 2 | `gonflage` | Niko École 2 | — | 2 | 3 (2) |
| 3 | `decollage` | Niko École 2 | — | 2 | 3 (2) |
| 4 | `virages` | Niko École 2 | — | 2 | 3 (2) |
| 5 | `sellette` | Niko École 2 | — | 2 | 3 (2) |
| 6 | `oreilles` | Niko École 2 | — | 2 | 3 (2) |
| 7 | `thermique` | Piej Cross 5 | — | 3 | 3 (2) |
| 8 | `premier_vol` | Niko Bio | — | **décollage** 3+10 | 3 (2) |
| 9 | `approche` | Niko Bio | décollage | 3 | 2 (1) |
| 10 | `brevet_pilote` | Piej Cross 5 | décollage | **cross** 3+20 | 3 (2) |
| 11 | `siv_asym` | Niko Bio | cross | 3 | 5 (2) |
| 12 | `siv_frontale` | Niko Bio | cross | **siv** 3+30 | 5 (3) |
| 13 | `pente` | Ch'Mick Épure 2 | siv | 3 | 2 (1) |
| 14 | `soaring` | Piej Cross 5 | siv | 3 | 4 (3) |
| 15 | `acro` | Ch'Mick Acro | siv | 4 | 3 (3) |
| 16 | `speedfly` | Nanard Sprint 11 | siv | 4 | 3 (2) |
| 17 | `longue` | Piej Borée 2 | siv | 5 | 3 (2) |
| 18 | `triangle` | Ch'Mick Javelot 2 | siv | 5 | 4 (3) |
| 19 | `descente` | Niko Bio | siv | 4 | 4 (4) |
| 20 | `centrage` | Piej Cross 5 | siv | 4 | 4 (3) |
| 21 | `manche` | Niko Bio | siv | 5 | 2 (2) |
| 22 | `vent` | Piej Cross 5 | siv | 4 | 2 (2) |
| 23 | `plouf` | Piej Cross 5 | siv | 4 | 3 (2) |
| 24 à 27 | `pil_droit`, `pil_virages`, `pil_freins`, `pil_approche_u` | Niko École 2 | siv | 3 | 2 à 3 |
| 28 | `pil_huit` | Niko Bio | siv | 4 | 4 (2) |
| 29 | `pil_tangage` | Niko École 2 | siv | 4 | 2 (2) |
| 30 | `pil_accel` | Piej Cross 5 | siv | 4 | 3 (2) |
| 31 | `pil_approche_s` | Niko Bio | siv | 4 | 3 (3) |
| 32, 33 | `av_engage`, `av_wingover` | Ch'Mick Épure 2 | siv | 5 | 2 et 4 (tout chiffré) |
| 34 | `av_fermeture` | Niko Bio | siv | 5 | 5 (2) |
| 35 | `av_courte` | Piej Cross 5 | siv | 5 | 2 (1) |
| 36, 37 | `pf_arrondi`, `pf_plier` | Niko École 2 | décollage | 3 | 3 |
| 38 à 43 | `acro_*` (6) | Ch'Mick Acro | siv | 4 à 5 | 2 à 3 (tout chiffré) |
| 44 à 50 | `spf_*` (7) | Ch'Mick Cometa 1, prêtée | cross | 3 à 5 | 2 à 5 |

Règles vérifiées par les tests : chaque voile est dans la gamme de 24 ; niveau du vendeur ≤ brevet exigé + 2 ; un parakite n'est conseillé
qu'après le SIV ou prêté ; ni oreilles ni descente rapide sur parakite ; fermetures provoquées sur voile de la famille douce ; voltige sur
voile de la famille acro.

### 6.3 Prévisualisation et progression (décision client)

- **Avant la leçon** : la fiche (menu Missions / École) liste « Objectifs (n) : » puis une ligne par étape réelle (`LessonPreview`, cochée
  si la leçon est réussie) ; les balises d'un même parcours sont numérotées « (1/3) ».
- **Pendant la leçon** : à pied, la liste complète (`[x]` validé, `>` en cours, `[ ]` à venir) ; en vol, la consigne, la mesure en direct
  (`LessonStep.Measure`, `LessonProgress`) et les deux objectifs suivants. Unités : secondes tenues, mètres (gain, parcours, distance),
  degrés (virage), compte (balancements), distance à ramener sous le rayon pour un posé ou une balise (« 42/25 m »).
- **Couverture** : 102 objectifs chiffrés sur 156, dans 48 leçons ; les étapes binaires (case, fermeture provoquée, pliage) restent
  cochées ou non.

### 6.4 Missions (MS1 à MS3)

- **MS1** : voile conseillée par mission (table `LessonAdvice`), ligne dans la fiche : Niko Prado 2 (distances et durée du brevet initial),
  Niko Bio (précision), Piej Randa 2 (hike & fly), Piej Cross 5 / Ruta 3 (cross), Ch'Mick Épure 2 (gain en thermique), Piej Vieja 4
  (course de balises du SIV). Jamais un parakite ni une voile de voltige.
- **MS2** : briefs de précision (freiner par petites impulsions, arrondir à Maj près du sol) et de turbulence (Venturi, Brise,
  Alpages post-frontal : fermeture puis décrochage, récupération E5 ~30 pour cent).
- **MS3, revue** : barème par brevet inchangé et testé (décollage 5-12, cross 10-15, siv 20-25 ; leçons 2-5 ; brevets +10/+20/+30). Une
  mission paie au moins le bilan de vol libre du même effort. **Pas de double paiement** : le bilan et le bonus de posé précis ne paient
  pas pendant une leçon, une mission, un défi de personnage ou une compétition (`FlightRewardValues.FreeFlightPays`), qui paient chacun
  une seule fois (`firstPay`). **Incohérence trouvée et corrigée** : le volet « idées de pièces » (`MS_TIPS`) et `LOAD_TIP_12` annonçaient
  encore l'ancienne paie (1 pièce par 5 km et par 150 m, plafond 20) : ils décrivent maintenant les paliers du bilan (2, 5, 10 ; plafond 30).
  Le montant du défi du jour (10 pièces) reste ajustable ici.

### 6.5 Reste à voir à l'écran

Fiche d'une leçon à 100, 125 et 150 % (13 lignes, liste d'objectifs de 9 lignes pour le pré-vol) ; panneau de leçon à pied et en vol
(liste, mesure colorée, barre, infobulle sous le panneau) ; offre du moniteur avec la ligne de voile ; fiche d'une mission (voile,
mention « le vol libre ne paie rien »).

## 7. Branchage de la fin de l'école — L4, L5, L6 (2026-12-14)

Le jeu compte maintenant **56 leçons** (55 + « Choisir sa voile »). Aucune étape existante n'est réduite.

### 7.1 L4 — moniteur contextuel (`Sim/Missions/SchoolCoach.cs`, `Sim/Items/SchoolProfiles.cs`)

La chaîne par défaut (leçon suivante, index + 1) reste le cas général. À la fin d'une leçon réussie, le moniteur lit un **profil** (voile équipée
dans ou hors de sa plage de PTV avec le poids du pilote, matériel porté compris ; parakite possédé) et ajuste son offre, dans cet ordre :

1. **Voile équipée hors plage de PTV** : si « Choisir sa voile » est ouverte et à faire, c'est la première offre (conseil « fais d'abord Choisir
   sa voile ») ; si elle est faite (ou pas encore ouverte), la suite reste celle de la chaîne, avec le conseil « passe à la boutique ». L'achat hors
   PTV n'est jamais bloqué.
2. **Parakite possédé et brevet de pilote obtenu** : le parcours Speedfly (Cometa 1 prêtée) est proposé tant qu'il n'est pas commencé.
   Choix mineur assumé : le moniteur le reproposera après chaque leçon du cursus tant qu'il n'est pas fait (« Plus tard » garde l'offre).
3. **Leçon ratée deux fois d'affilée ou plus** : le conseil d'échec (L2) reste, et un rappel « Tu as raté cette leçon n fois d'affilée : (thème de la
   leçon, `RetryAdvice`) » s'ajoute dans le menu du moniteur et la fenêtre de résultat. Le compte (`LessonFailLog`, clé `lesson_fails` des flags de
   l'inventaire, donc dans la sauvegarde) repart à zéro à la réussite.

Après « Choisir sa voile » (parcours d'une seule leçon), le moniteur reprend le cursus à la première leçon encore à faire. Le conseil des offres
« suivante » s'affiche au menu du moniteur et à sa fenêtre de résultat (clés `V34L4_*`). Fichiers : `School.cs` (`ResultOf` reçoit le profil),
`MissionController.cs` (profil, compte des échecs), `HikeFlySchool.cs`, `LessonInfo.cs`. `MissionProgress.cs` n'est pas touché (compte à part).

### 7.2 L5 — leçon « Choisir sa voile » (index 55, parcours « Ta voile »)

Ouverte après `premier_vol` (`Requires`), voile conseillée Niko Bio, 3 pièces, pas de brevet. **À pied, à la boutique** (`LessonDef.AtShop` : pas de
remise en place, pas de météo, pas de vol, pas d'échec possible ; le GPS mène au vendeur). Quatre gestes du joueur, chacun lu sur un événement posé
par la boutique (`ShopWindow.LessonEvent` → `MissionController.LessonEvent` → `LessonTask.Flags`) :

| # | Consigne | Événement |
|---|---|---|
| 1 | Aller voir Théo et ouvrir sa boutique (touche d'interaction E) | boutique ouverte |
| 2 | Onglet Voiles : cliquer sur une taille « dans la plage » pour son poids | clic sur une taille dans la plage (pas à l'ouverture) |
| 3 | « Essayer » | essai lancé sur une voile |
| 4 | Acheter, ou équiper une voile possédée, dans la plage | achat ou équipement d'une voile dans la plage |

Aucune validation passive : un pilote qui ne fait rien ne passe jamais l'étape 1 (test). Les étapes sont `OnFoot` (`LessonTask.UpdateOnFoot`, appelé par
`OnFootStep`) ; aller à la boutique par la navette ou « Aller à… » n'abandonne pas la leçon (`OnTeleport`, `OnPacked`). La voile doit être rangée pour
être équipée (message `V34L5_PACK_FIRST` sinon). Le moniteur valide par sa fenêtre de résultat habituelle. L'aide de visualisation des thermiques (P7)
n'est pas reliée à la leçon de thermique (option du cahier).

### 7.3 L6 — speedfly et disciplines en ligne

**Fait** : le brief de la leçon 16 et celui des balises du couloir (leçon 48) enseignent la règle de la discipline (balises dans l'ordre, accélérateur
enfoncé, jamais de frein maintenu, balise manquée à repasser). Test : les POI `deco_couloir_speedfly` et `deco_speedfly` existent, le couloir des leçons
est calculé en un seul endroit (balises et posé depuis le départ).

**En attente du multijoueur (chantier 3, non branché)** : faire de ce couloir le circuit de la discipline en ligne (mêmes POI que le § 1.1 de
`regles-disciplines-en-ligne.md`), et le dire dans la leçon (« la discipline en ligne reprend ce circuit »), une phrase qui serait fausse aujourd'hui.
Quand la discipline existera : réutiliser `LessonCatalog.PointsOf` du couloir (`spf_balises`) pour les portes de la descente-vitesse et du slalom.

### 7.4 Tests et à voir à l'écran

`sim-tests-missions/V34Lecons456Tests.cs` (14), `sim-tests/V34SchoolProfileTests.cs` (2), registre de validation (`lesson:choix_voile`), pilote passif.
À voir en jeu : offre du moniteur avec la ligne de conseil (voile hors plage, parakite) ; leçon 56 de bout en bout (GPS chez Théo, quatre gestes, fenêtre
du moniteur ensuite, aucun texte tronqué à 100/125/150 %) ; fiche de la leçon 56 (lieu « Boutique de Théo », « À pied : pas de vol, pas de météo »).

## 8. Branchage MS4, MS5 et défi du jour (2026-12-14)

### 8.1 MS4 — kind `Altitude` (`Sim/Missions/AltitudeTask.cs`, `MissionCatalog.cs`)

`MissionKind.Lift` devient `MissionKind.Altitude` (les trois missions `lift_cumulus_200`, `lift_brise_150`, `lift_venturi_180`). Nouvelle tâche
`AltitudeTask` : **score = gain MAXIMAL au-dessus de l'altitude du premier pas en vol** (m, arrondi à 0,1), comme la discipline « Gain d'altitude »
en ligne (`regles-disciplines-en-ligne.md` § 1.2) ; redescendre ne retire rien ; réussie dès que le gain atteint la cible ; posé ou chute avant la
cible = échec. `GainTask` (cumul des montées en ascendance) reste pour ses tests mais n'est plus utilisée par les missions. Barème, faisabilité
(`MissionFeasibility`, ascendance mesurée) et conseil de reprise inchangés ; le HUD affiche « Gain : x / y m · Cible : z m ».
Le kind côté compétition (`CompetitionKind.Altitude`) appartient au chantier 3 (multijoueur), non branché ici.

### 8.2 MS5 — jalons guidés (`Sim/Missions/MissionSteps.cs`)

Chaque mission reçoit une liste de **jalons non fatals** bâtie sur les mêmes composants que les leçons : `LessonStep` (consigne `MS_STEP_*`, condition
lue sur la simulation, mesure en direct `LessonProgress`, repère `LessonAim`), affichée avec `LessonPreview.ObjectiveText`. `MissionStepper` les
évalue **indépendamment** (un jalon validé le reste ; un jalon ignoré ne bloque ni les autres ni la mission) ; la tâche officielle
(`MissionCatalog.Build`) ne change pas et reste la seule validation. Le contrôleur fait avancer la tâche, puis les jalons (`OnFlightStep`, `OnFootStep`).

| Genre | Jalons (dans l'ordre d'affichage) |
|---|---|
| Distance | vol propre 8 s (sans fermeture ni décrochage) ; quart du parcours ; moitié du parcours |
| Balises | vol propre 8 s ; une balise par jalon, avec le rang « (1/2) » ; guidage vers la balise par `GatesTask` |
| Hike & fly | monter à pied au décollage (repère, validé à pied) ; vol propre 8 s ; balise du but |
| Posé de précision | zone (moins de 400 m de la cible, repère) ; approche (moins de 200 m, entre 15 et 150 m de hauteur) ; finale (cap sur la cible à 50°, sous 40 m, moins de 120 m) |
| Altitude | trouver l'ascendance (vario > +0,5 m/s pendant 3 s) ; la moitié du gain ; les trois quarts |
| Durée | vol propre 8 s ; la moitié du temps ; les trois quarts |

Écarts avec le tableau d'origine (§ 2 quater), choisis et assumés : **« ouvrir la carte et repérer l'ordre »** (balises) retiré (aucun événement de carte dans
la simulation : il aurait été une validation passive) ; **« ≥ 100 m au-dessus du décollage » et « ascendance en route »** retirés des distances (non
réalisables de bout en bout par le pilote scripté : le vol droit suffit) et gardés sur les gains d'altitude ; **Venturi « ≥ 80 m de marge »** non repris ;
**« se caler dans le cœur (360 serrés) »** remplacé par des paliers de gain mesurables.

Affichage (`MissionHud`) : à pied, la liste complète sous la barre (« [x] validé · > courant avec sa mesure · [ ] à venir », en-tête « Jalons guidés
(facultatifs) ») ; en vol, une ligne « Jalon 2 sur 3 : … 18/50 m » sous le titre, puis « Tous les jalons sont validés » ; la fiche du menu liste les jalons
avant le départ (« Jalons guidés (3, facultatifs) : »). Le repère du jalon courant guide la flèche (posé, marche) quand la mission n'est pas une course de balises.
Clés : `MS_STEP_*` (14), `MS_HUD_STEP`, `MS_HUD_STEPS_DONE`, `MS_HUD_STEPS_HEAD`, `MS_FACT_MSTEPS` (fr, en, es).

### 8.3 Défi du jour (`Sim/Missions/DailyChallenge.cs`)

- **Un défi par jour, le même pour tous** : graine = **date locale** (aaaa-mm-jj, `DailyChallenges.For`). Le temps est découpé en cycles de n jours (n = nombre
  de modèles, 6) ; chaque cycle est une permutation tirée de la graine du cycle : chaque modèle revient une fois par cycle, jamais le même deux jours de suite.
- **Six modèles**, tous des parcours de balises : `balises_cumulus`, `balises_brise`, `aller_retour` (missions existantes), `balises_cumulus_inverse`,
  `balises_port`, `balises_alpages` (parcours propres, mêmes POI). Aucun brevet exigé (météo et départ imposés). **Chaque modèle est réussi de bout en bout par un
  pilote scripté** (décollage à pied, vol, toutes les balises, **tous les jalons**) et **un pilote passif ne le valide jamais** (`V33DailyChallengeTests`).
  Écartés après essai : les distances (planer droit suffit) et le gain d'altitude (en soaring de crête, le pilote passif gagne la hauteur ; en thermique,
  aucun pilote scripté ne le réussit) : le kind `Altitude` reste dans les missions.
- **Récompense = 10 pièces + badge « Défi du jour »**, une seule fois par jour (`DailyProgress.Complete`) ; un second essai le même jour ne paie rien (le message
  le dit). **Série** de jours consécutifs : 3, 7 et 30 jours relèvent le rang du badge (rang 1 au premier défi réussi, 2, 3, 4 ensuite) ; un jour manqué remet la
  série à 1, le badge acquis et la meilleure série restent. Sauvegarde : `MissionProgress.Daily` (clé `daily` de la progression, migration nulle).
  **Pas de double paiement** : pendant le défi, `FreeFlightPays` suspend le bilan de vol libre, et le défi ne passe jamais par `MissionProgress.Record`.
- **Menu Défis › Missions** : groupe « Défi du jour » en tête de l'onglet (jamais replié, état À faire / Réussie, date et série sur la carte), fiche avec la date,
  le parcours, les jalons, la récompense, la série, le badge ; bouton Commencer (écran de chargement, comme une mission). **Badge visible** dans « Mes diplômes »
  (fiche du pilote, menu Défis) et sur la fiche du défi. Distinction visuelle : titre « Défi du jour : … », groupe à part, HUD au ton « épreuve » (anneau et barre cyan,
  `UiTheme.ToneObjective`) au lieu de l'or des missions ; bandeau « Défi du jour validé » avec récompense et série.
- Choix mineurs : valeur de 10 pièces ajustable (`DailyChallenges.Coins`) ; badge rangé dans la progression et non dans les objets du sac (le test d'inventaire
  fige 14 souvenirs). Défi hebdomadaire : **reporté**, non branché.
- Clés : `DAILY_*` (fr, en, es), dont les trois parcours propres (`DAILY_CUMULUS_REVERSE_*`, `DAILY_PORT_*`, `DAILY_ALPAGES_*`).

### 8.4 Tests

`sim-tests-missions/V33DailyTests.cs` (16) : kind Altitude (score maximal, échec sans gain), jalons non fatals / indépendants / verrouillés, même date même défi,
rotation sans répétition, modèles valides et faisables, série 3/7/30, remise à zéro après un jour manqué, mois / année / 29 février, une récompense par jour,
pas de double paiement, textes en trois langues. `sim-tests-world/V33DailyChallengeTests.cs` (25) : pilote scripté par modèle avec tous les jalons, pilote passif
refusé, jalons des missions (six missions réussies par le pilote, posé de précision, durée, hike & fly). `V33ValidationCoverageTests` : un modèle de défi = une
ligne `daily:<id>` pointant sur ce test.

### 8.5 À voir à l'écran

Onglet Défis › Missions (groupe « Défi du jour » en tête, à 100, 125, 150 %, en trois langues) ; HUD à pied (liste des jalons) et en vol (ligne du jalon courant) ;
bandeau de fin de défi ; « Mes diplômes » avec la ligne du badge ; lancement du défi par l'écran de chargement.

