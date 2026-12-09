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

## 3. Non recommandé

Refonte du cursus des 18 leçons (il est cohérent et testé), voix du moniteur, tutoriel contextuel
global hors école (l'offre du moniteur + les briefs suffisent), sous-titres synchronisés.

## 4. Ordre conseillé

**L3** (juste après M1/M2 du chantier 1, ils changent la physique enseignée) → **L2** → **L1** →
**L4** → **L5** (après M3, écran d'achat) → **L6** (après le chantier multijoueur, qui pose les
circuits des disciplines). Effort total ≈ 3,25 j.

## 5. Vérifications (faites à l'écriture de ce document)

- Leçons, offres, conseils et blocages vérifiés dans `Lessons.cs` (585 lignes) et `School.cs`
  (182 lignes) ; clés `LS_*`/`SCH_*` comptées dans `strings.csv` (95 `LS_*`).
- Base de régression existante : V21 (4 tests), V22 (14), V25SchoolText (5) — aucune modification
  du code de leçons faite à ce stade.
- Le comportement des voiles cité (plafond de frein, oreilles parakites) est documenté dans
  `cahier-branchage-voiles.md` § 3 (mesures au banc du 2026-12-09).
