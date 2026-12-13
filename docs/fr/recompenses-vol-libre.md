# Récompenses de vol libre — bilan de vol payé en pièces (chantier 11)

> **Consigne du client (2026-12-10)** : « Il faut prévoir des récompenses pour vol libre :
> avoir monté tant de mètres, avoir volé tant de temps, avoir été proche du relief tant de
> temps, etc. — récompense après vol. »

## 1. État réel vérifié (ce qui existe)

- L'économie de pièces tourne : `MissionProgress` (pièces, vols, `_done/_best/_tries`,
  sauvegarde `progress.json` via `PlayerInventory.Saved` + flash `SaveFlash.cs`) ; récompenses
  de missions 5–25 pièces, leçons 10/30/30, licences ; volet « idées de pièces » (8 lignes,
  `MissionsMenu.cs`, v20) qui conseille déjà où gagner des pièces.
- `MissionController.cs:266` appelle `Progress.AddFlight()` — le compteur de **vols** existe
  déjà. **Aucune récompense de vol libre n'existe** : un vol hors mission/défi/compétition
  ne rapporte rien.

## 2. Le bilan de vol (nouvel écran de fin de vol libre)

À la sortie d'un vol libre (posé, amerrissage, ou « terminer le vol » dans le menu), un
**bilan de vol** s'affiche (même style que les résultats de mission, i18n FR/EN/ES) :

| Mesure (collectée pendant le vol) | Affichage | Récompense |
|---|---|---|
| **Altitude totale gagnée** (somme des gains, vario positif intégré) | « +1 240 m gagnés » | paliers 250 / 750 / 1 500 m |
| **Durée du vol** | « 22 min » | paliers 5 / 15 / 30 min |
| **Temps proche du relief** (vol rasant : sous ~15 m du sol ou du relief, hors décollage/atterrissage) | « 4 min 30 s au ras du relief » | paliers 30 s / 2 min / 5 min |
| **Distance parcourue** | « 8,4 km » | paliers 2 / 5 / 10 km |
| **Nombre de thermiques exploités** (C1 avec P1 météo, sinon mesurable au vario) | « 3 ascendances » | bonus +5 pièces si ≥ 3 |

Règles d'attribution :
- **Paliers progressifs, payés une fois par palier et par vol** : le bilan indique ce qui
  vient d'être débloqué (badge vert « Nouveau : 15 min de vol ! +5 pièces ») — un vol
  exceptionnel cumule plusieurs paliers.
- **Récompense totale d'un vol plafonnée** (30 pièces — acté 2026-12-10, ajustable en un
  constante) pour éviter
  le farm en boucle ; la récompense dégressive si le vol est posé en crash (paliers d'altitude
  et de relief seulement, pas de distance/durée).
- **Prolongations futures ❓ (facultatif)** : série de jours consécutifs (streak), record
  personnel battu (badge).

## 3. Branchage

- **Collecte** : intégrer les accumulateurs au pas de sim (durée, distance = intégrale
  vitesse sol, gains = intégrale max(vario, 0), rase-mottes = temps sous seuil avec garde
  hors décollage/atterrissage) — mêmes définitions que les missions existantes
  (`DistanceTask`, `GainTask`) pour rester cohérent ; déterministe, testable au banc.
- **Écran bilan** : lecteur du `FlightSummary` à la fin du vol libre (pas en mission/défi/
  compétition : leurs écrans existent déjà) ; les paliers débloqués crédités via
  `MissionProgress` (nouveau dictionnaire `_milestones` sauvegardé) ;
- **HUD discret en vol** : rien qui gêne (règle discrétion) — le bilan vient après, pas
  pendant ; option affichage du compte courant dans le GPS seulement.
- **i18n** : ~15 clés FR/EN/ES (`RL_*`), placeholders `%s`/`%d`/`%.1f` — jamais de % nu.
- **Tests** : accumulation au banc (vol scripté → valeurs attendues), attribution de paliers,
  plafond, crash (paliers partiels), sauvegarde/chargement `_milestones`.

## 4. Effort, ordre et valeurs (actées)

~1–1,5 j. Faire après **MS3** (cohérence des récompenses de missions) pour rester dans la
même économie ; indépendant des autres chantiers. Les valeurs de paliers et le plafond sont
**actées par le client le 2026-12-10** : altitude 250/750/1 500 m, durée 5/15/30 min,
rase-mottes 30 s/2/5 min, distance 2/5/10 km, **plafond 30 pièces/vol** (les constantes
restent regroupées en un seul fichier pour ajustement facile à la revue d'économie MS3).

## 5. Vérifications (faites à l'écriture)

- `MissionProgress.AddFlight()` (`MissionController.cs:266`), sauvegarde `progress.json`
  (`PlayerInventory.Saved`, flash `SaveFlash.cs`), volet idées de pièces `MissionsMenu.cs`
  (v20) — l'écosystème pièces/progression existe, aucune récompense de vol libre n'existe.
- Tasks existantes réutilisables comme définitions : `DistanceTask`, `GainTask`
  (`Sim/Missions/Tasks.cs`) ; aucun système « rase-mottes » mesuré aujourd'hui (à créer).
