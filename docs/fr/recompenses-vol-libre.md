# Récompenses de vol libre — bilan de vol payé en pièces (chantier 11)

> **Statut (2026-12-13) : ✅ code fait, à valider à l'écran.** Branché : accumulateurs `Sim/Items/FlightBilan.cs` (`FlightLog`),
> paliers et plafond (`FlightBilans`), valeurs réglables en un seul fichier `Sim/Items/FlightRewardValues.cs`, sauvegarde
> `milestones` dans `MissionProgress` (`progress.json`), paiement et panneau `Game/Play/FlightBilanPanel.cs` via `Game/World/RegionRewards.cs`,
> textes `RL_*` (fr/en/es), tests `sim-tests/FlightBilanTests.cs`. Détails et choix en § 6.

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

## 6. Réalisation (2026-12-13)

**Articulation avec `FlightRewardMeter` / `RegionRewards` : REMPLACEMENT des paiements en vol, bonus de précision gardé.**
L'ancienne règle payait en vol 1 pièce par 5 km et 1 pièce par 150 m de gain au-dessus du record (plafond 20) : mêmes mesures que
les paliers distance et altitude du bilan. Les garder aurait payé deux fois la même chose ; elles sont donc **supprimées du jeu**
(`RegionRewards.FlightStep` ne paie plus rien en vol, et les toasts `REWARD_DISTANCE` / `REWARD_LIFT` / `REWARD_CAP` ne sont plus
émis ; les clés restent dans `strings.csv`, testées par `V20TextTests`). Restent : le **bonus de posé précis** (5 pièces, une fois par
terrain, hors plafond : `FlightRewardMeter.PrecisionBonus`, toast inchangé) ; `FlightRewardMeter.FlightCapCoins` qui vaut désormais
`FlightRewardValues.CapCoins` (30, un seul plafond) pour les estimations « ≈ N vols » de la boutique ; `AddDistance` / `AddAltitude`
conservés pour leurs tests, non appelés par le jeu. `TypicalCoinsPerFlight` (5) reste une estimation prudente.

**Mesures (par pas de simulation, `dt` borné à 0,25 s, déterministe)** : durée de vol (état `Flying`) ; distance = somme des pas
horizontaux (intégrale de la vitesse sol ; `DistanceTask` mesure l'éloignement maximal, le bilan paie le chemin parcouru) ; gain =
définition de `GainTask` (pas montant avec vario > 0) ; au ras du relief = hauteur sol < 15 m, comptée seulement après un premier
passage au-dessus de 25 m (garde du décollage), le dernier passage bas (approche et posé) étant retiré ; thermique exploité = montée
(vario ≥ 0,8 m/s, tenue tant que le vario reste ≥ 0,3 m/s, coupée après 8 s en dessous) d'au moins 50 m de gain, mesurée au vario
(pas encore de lien avec la météo P1).

**Paiement** : 2 / 5 / 10 pièces pour le palier 1 / 2 / 3 de chaque mesure, +5 si ≥ 3 ascendances, plafond 30 par vol. Crash (état
`Crashed`) : seuls les paliers altitude et relief paient ; distance, durée et thermiques ne paient pas (le bilan le dit). Pas de bilan
sous 30 s de vol, ni quand une leçon, une mission ou une compétition a été active pendant le vol (leurs écrans existent). Un vol libre
ne compte pas dans `Flights` (vols d'école, déverrouillage des leçons). `milestones` (dans `missions` de `progress.json`) garde le nombre
de fois que chaque palier a été payé, le nombre de vols libres et le meilleur de chaque mesure (badge « Record ! » quand un record non
nul est battu ; un crash ne bat pas de record de durée ou de distance).

**Écran** : panneau `FlightBilanPanel` au centre (zone `MessageZones.Bilan` : 704 × 360 à y = 176, entre la pile du haut et les zones
du bas, aucun recouvrement testé), grille de 8 px, tailles du thème (aucune police géante). Il reste jusqu'à Entrée, Échap, B ou clic
sur « Continuer » (le curseur est verrouillé en vol : Entrée/Échap), ou jusqu'au décollage suivant.
