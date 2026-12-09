# Leçons de l'école — analyse et recommandations (non branché)

> Document rattaché au cahier général `docs/fr/cahier-de-branchage.md` (chantier 1b). Comme
> `meteo-thermiques-ameliorations.md` et `cahier-branchage-voiles.md` : état réel vérifié dans le
> code, manques, propositions chiffrées L1–L6 — Claude n'a plus qu'à vérifier et brancher.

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

### L1 — Recommandation de voile par leçon (~0,5 j)
Champ `WingKey` (clé de gamme/voile conseillée) sur `LessonDef` pour les 18 leçons (école →
`niko_ecole`, thermique/cross → `piej_cross` ou l'Épure, SIV/acro → voile tolérante, speedfly →
`nanard_sprint`/`volta`, longue/triangle → `piej_boree`/`javelot`) ; affichage dans le brief et le
dialogue du moniteur : « leçon X — voile conseillée : Y (taille selon ton PTV) » + renvoi
boutique si non possédée (réutilise l'écran d'achat M3).
Fichiers : `Lessons.cs`, `HikeFlySchool.cs`, `MissionHud.cs`, `strings.csv` (~20 clés).
Tests : chaque `WingKey` existe dans le catalogue ; le conseil s'affiche ; i18n 3 langues.

### L2 — Conseils d'échec enrichis (~0,5 j)
Nouvelles causes et conseils : décrochage (`LS_FAIL_STALL` → « lâche les freins, laisse la voile
reprendre de la vitesse, reprends ~30 % à la ressurge »), fermeture (`LS_FAIL_COLLAPSE` →
« contre-tire doucement du côté ouvert, cap vers le terrain »), balise manquée / hors délai
(`LS_FAIL_GATE`), posé dur hors zone. Étendre `School.AdviceOf` (mapping exhaustif
cause → conseil) et les tasks qui posent les `FailKey`.
Fichiers : `Lessons.cs` (tasks), `School.cs`, `strings.csv` (~10 clés × 3 langues).
Tests : mapping exhaustif (toute `FailKey` émise a un conseil) ; V21/V22 restent verts.

### L3 — Briefs mis à jour après M1/M2 (~0,25 j)
Virages : enseigner le frein par impulsions et le plafond de frein (« une touche seule = virage
stabilisé ; Maj = décrochage volontaire ») ; oreilles : avertissement parakites (« sur une
mini-voile, préfère l'accélérateur ») et descente attendue par famille ; cohérence avec le guide
(`guide-des-voiles.md` § 6, chantier 1 M4).
Fichiers : `strings.csv` uniquement (`LS_VIRAGES_BRIEF`, `LS_OREILLES_BRIEF` et leurs conseils).
Tests : `V25SchoolTextTests` + `LocalizationTests` (3 langues, format `%d`/`%.1f`).

### L4 — Recommandation contextuelle du moniteur (~1 j)
`AfterPass` choisit la leçon suivante selon le profil : voile possédée (possède une parakite →
propose speedfly ; voile hors PTV → conseil boutique avant la suite), licences obtenues, leçon
ratée ≥ 2 fois → conseil ciblé L2 avant de passer la suite. La chaîne par défaut (index + 1)
reste le cas général — on ne redessine pas le cursus.
Fichiers : `School.cs` (`AfterPass`), `MissionProgress.cs`, `HikeFlySchool.cs`.
Tests : 3 profils (débutant sans voile / parakite / PTV hors plage) → offres attendues ;
V22 restent verts.

### L5 — Leçon « choisir sa voile » + thermique assisté (~0,5 j)
Nouvelle leçon courte (index après le premier vol) : choisir taille/voile selon son PTV à la
boutique (dépend de M3, écran d'achat) avec validation par le moniteur ; en option, la leçon
thermique gagne l'aide de visualisation P7 si elle est branchée.
Fichiers : `Lessons.cs`, `HikeFlySchool.cs`, `strings.csv` (~8 clés).
Tests : la leçon se débloque après `premier_vol` ; comptage des leçons mis à jour dans les tests.

### L6 — Speedfly aligné sur les disciplines en ligne (~0,5 j)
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

- **MS1 — Voile recommandée par mission** : même mécanique que L1 (`WingKey` sur `MissionDef`,
  badge dans le menu) — ~0,25 j.
- **MS2 — Briefs mis à jour après M1/M2** : les missions SIV et les posés de précision
  enseignent le frein par impulsions et la récupération E5 — ~0,25 j.
- **MS3 — Cohérence récompenses** : aligner les pièces des missions sur la nouvelle économie
  (leçon L5 ajoutée, bonus de licence inchangés) — revue simple, ~0,25 j.
- **MS4 — Gain d'altitude = nouveau kind `Altitude`** : les 2 missions Lift passent sur le kind
  prévu par les disciplines en ligne (même score = gain maximal sur durée) — ~0,5 j, à faire
  **avec le chantier 3** (le kind est défini dans `regles-disciplines-en-ligne.md` § 1).

## 2 quinquies. Défis — faisabilité (vérifiée)

Il n'existe **aucun système de défis** aujourd'hui. Faisabilité d'un « Défi du jour » léger :

- **Principe** : 1 défi par jour, déterministe (graine = date UTC), réutilise `MissionKind`
  (Distance/Précision/Balises/Gain) et les préréglages météo existants ; récompense en pièces
  une seule fois par jour (`_daily` dans `MissionProgress`, migration de sauvegarde simple) ;
  en multijoueur, récompense gelée comme le reste (chantier 3).
- **Faisable sans serveur** : tout est calculé localement, vérifiable par tests (même graine =
  même défi) — ~1–1,5 j (catalogue de gabarits + sélection par date + UI panneau + tests).
- **❓ décision client** : récompense du défi (pièces simples ? objet cosmétique ?) et
  éventuellement un défi hebdomadaire en plus.

## 3. Non recommandé

Refonte du cursus des 18 leçons (il est cohérent et testé), voix du moniteur, tutoriel contextuel
global hors école (l'offre du moniteur + les briefs suffisent), sous-titres synchronisés.

## 4. Ordre conseillé

**L3** (juste après M1/M2 du chantier 1, ils changent la physique enseignée) → **L2** → **L1** →
**L4** → **L5** (après M3, écran d'achat) → **L6** (après le chantier multijoueur, qui pose les
circuits des disciplines). En parallèle des leçons : **MS1–MS3** (missions, même mécanique que
L1–L3), **MS4** avec le chantier 3, et le **défi du jour** (§ 2 quinquies) après MS1–MS3 —
décision ❓ de récompense à trancher avant. Effort total leçons ≈ 3,25 j, missions ≈ 1,25 j,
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
- Le comportement des voiles cité (plafond de frein, oreilles parakites) est documenté dans
  `cahier-branchage-voiles.md` § 3 (mesures au banc du 2026-12-09).
