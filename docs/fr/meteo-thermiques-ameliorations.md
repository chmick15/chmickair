# Météo, thermiques et lecture de l'air — analyse et améliorations possibles

*Analyse du code réel (`main`), sans rien brancher : ce qui existe, ce que le pilote perçoit aujourd'hui, les manques, et des propositions chiffrées et priorisées. Tout est cohérent avec les règles du projet : budget 0 €, assets procéduraux ou CC0, tests avant montée, déterminisme de la simulation (`docs/cahier-des-charges.md`, `CLAUDE.md`).*

---

## 1. Ce qui existe déjà (état réel, vérifié dans le code)

### 1.1 Le modèle aérologique (Sim) — complet et testé

| Élément | Où | Détail |
|---|---|---|
| Vent météo + gradient | `Sim/Weather/Weather.cs:147` (`FreeWind`), `:182` (`WindAt`) | profil logarithmique (rugosité `Z0 = 0,3 m`), cisaillement directionnel (`VeerDegPerKm`) |
| Brise de vallée | `Weather.cs` (`ValleyBreeze`) | l'air remonte le relief général, max `ValleyBreezeMs` l'après-midi |
| Brise de pente | `Weather.cs:190` | versants au soleil, décroissance `exp(-agl/60 m)` |
| Effet Venturi | `Weather.cs:237` | resserrement perpendiculaire au vent |
| Portance dynamique / rabattant | `Weather.cs:196` | au vent de la pente × décroissance `RidgeDecayM` ; rabattant sous le vent ; fœhn ×2,2 |
| Thermiques | `Sim/Weather/ThermalField.cs` | déclencheurs pondérés par l'aptitude du sol (`SoilFactor`, grille 100 m, max 170), cycles de 15–30 min par graine, colonne qui penche avec le vent (`CenterAt`), cœur ascendant + anneau descendant, bord = turbulence, profils vertical et horizontaux, plafond (`ConvectionTop`) |
| Descendance compensatoire | `Weather.cs:206` | −0,12 × force thermique sous le plafond, hors des colonnes |
| Turbulence et rafales | `Weather.cs:210` | bruit Simplex 3D advecté par le vent + rafales ±15 % ; fœhn ×1,6 ; mode accessible réduit |
| Cumulus | `Weather.cs:306` (`Clouds`) | **un nuage par thermique ayant atteint le plafond** (uniquement préréglages `Humid`), croissance/fanage, nuage « orphelin » qui part au vent |
| Lenticulaires | `Weather.cs:333` | 5 lentilles sous le vent du relief en fœhn |
| Journées types | `Sim/Weather/WeatherPreset.cs:35` | 7 préréglages : matinée bleue, journée de cross, post-frontale, brise de vallée, fœhn, calme, soaring (sans thermique) |
| Évolution de la journée | `Weather.cs:129` (`Step`), `:48-50` | horloge du jour (`DaySpeed`), `Dynamic` (heure figée ou non), surdéveloppement en fin de journée (`Overdevelop`) |
| Bulletin météo par site | `Sim/Weather/WeatherBulletin.cs` + `Game/UI/BulletinText.cs` | vent au site, thermiques (`BULLETIN_THERMALS` : force + plafond), risque de surdéveloppement |
| Porte fœhn | `Sim/Weather/FoehnGate.cs` | le décollage en fœhn demande une confirmation (2 appuis en 8 s) |
| Radio emportée | `Sim/Radio/RadioFeed.cs` | alertes « vent qui forcit » (avec hystérésis), risque d'orage (surdéveloppement + humide + ≥ 16 h), consigne de mission ; silence sans la radio |
| Vario | `Game/UI/VarioInstrument.cs` | aiguille + histogramme 30 s (`HistN = 60`), moyenne pondérée, altitude/AGL/vitesse/heure |

### 1.2 Ce que le pilote voit de l'air aujourd'hui

1. **Cumulus rendus dans le ciel** (`Game/Sky/SkyRig.cs`, shader `ChMickair/Clouds`, max 64) — mais **seulement si le préréglage est `Humid`** : les « thermiques bleus » (matinée bleue, fœhn) ne donnent **aucun** indice visuel.
2. **Ombres des nuages au sol** (shader `CloudMap`, texel ≈ 23 m) + nuages sur la carte.
3. **Vario** (vario + tendance 30 s) : le pilote *sent* le thermique une fois dedans, pas avant.
4. **Équipement `thermal_map`** (`ItemCatalog.cs:75`, affichage `HikeFlyGame.cs:1115`) : sur la **carte**, les 40 meilleurs **déclencheurs** (points du sol), orange. Rien en vol, rien sur les colonnes actives, rien sur la dérive.
5. **Radio** : alertes de vent et d'orage, rien sur les thermiques.
6. **Audio** : chants d'oiseaux existent (`Game/Audio`), indépendants des thermiques.

### 1.3 Le déséquilibre d'information IA / joueur

L'IA « triche » : `AiPilot.cs:22` sonde l'air à 25 m de part et d'autre pour recentrer son enroulement, et connaît le champ (`ThermalField`) directement. Le joueur humain, lui, n'a que le vario et les cumulus. **Toute aide au joueur devrait passer par la même API que l'IA** (`Weather.WindAt` / `Thermals.VerticalAt` sur des points proches) pour rester équitable et déterministe.

---

## 2. Manques et opportunités

| # | Manque | Conséquence |
|---|---|---|
| M1 | Les thermiques bleus (`Humid = false`) sont invisibles | le matin bleu et le fœhn ne se « lisent » pas dans le ciel |
| M2 | `thermal_map` montre des points du sol figés | pas de colonnes actives, pas de dérive, pas d'état (montée/coupé) ; rien en vol |
| M3 | Aucun indice physique en vol (oiseaux, poussière, feuilles) | la lecture de l'air repose uniquement sur le vario, après coup |
| M4 | Pas de sonde/l'indication « vario prévu » autour de soi | impossible de choisir entre deux ascendances ; l'IA le fait, pas le joueur |
| M5 | Pas de brume matinale, de ciel voilé ni de pluie | les journées se ressemblent visuellement ; l'après-frontale et le fœhn se distinguent surtout par le vent |
| M6 | Préréglages en dur dans le code | ajouter une journée type = modifier du C# |
| M7 | Le vent ne tourne pas au fil de la journée (`WindDirDeg` fixe) | une vraie journée évolue (rotation, renforcement) |

---

## 3. Propositions (priorisées, coût/risque/effet)

### P1 — Voir les thermiques actifs sur la carte `thermal_map` (petit, fort effet)

> **Statut (14/12/2026) : ✅ fait.** `Sim/Weather/ThermalViews.cs` (`ThermalMarks`), `RegionMapView.DrawThermals`, légende `THERMMAP_LEGEND` ; carte, GPS et mini-carte ; 48 colonnes les plus fortes (lisibilité), déclencheurs gardés en fond. Écart : le branchage est dans `ValleyBootstrap.ThermalMarksForMap` / `RegionMap.cs` (et non dans le bloc de `HikeFlyGame.cs`, qui ne garde que les déclencheurs) ; tests dans `sim-tests-weather` (`ThermalAirTests`)**


- **Objectif** : la carte passe de « points figés » à « air vivant ».
- **Contenu** : afficher les **colonnes actives** (`ThermalField.Active`) au lieu des seuls déclencheurs : pied de colonne, + force (taille/teinte du marqueur), + **flèche de dérive** (`Drift`), + distinction « montée du sol » vs « coupé du sol » (`EndAge > 0`, contour grisé). Garder les déclencheurs en fond (points discrets).
- **Fichiers** : `HikeFlyGame.cs` (bloc `thermal_map` :1115) + `Sim/Weather/ThermalField.cs` (rien à changer, l'état public existe déjà : `Active`, `Drift`, `EndAge`, `CloudAge`).
- **Tests** : `sim-tests` — à heure et graine fixes, la liste renvoyée à l'UI contient les colonnes attendues (déterminisme), et une colonne coupée est marquée comme telle.
- **Effort** : ~0,5 j. **Risque** : nul (lecture seule d'états publics). **Effet** : le thermique devient une chose qu'on planifie, pas qu'on subit.

### P2 — Oiseaux en thermique (petit, immersion forte, 0 €)

> **Statut (14/12/2026) : ✅ fait.** `ThermalBirds` (pur, testé) + `Game/World/ThermalBirdsView.cs` ; 3 à 5 oiseaux par colonne active, ils montent avec la bulle. Écart : l'audio des oiseaux n'est pas lié aux colonnes (laissé de côté, optionnel) ; les silhouettes sont agrandies (4,5 m d'envergure) pour se lire de loin**


- **Objectif** : lire l'air **en vol** comme en vrai : les oiseaux marquent les ascendances.
- **Contenu** : petits oiseaux procéduraux (3–5 par colonne active, sans texture : formes simples animées) tournant autour du cœur de la colonne à mi-hauteur, position tirée **de la sim** (`Active`, `CenterAt`), visibles de loin. Les oiseaux audio existent déjà — les lier aux colonnes proches (volume selon distance).
- **Fichiers** : nouveau `Game/World/ThermalBirds.cs` (ou extension `SkyRig`), lecture seule de `Weather.Thermals`.
- **Tests** : pas de test Sim (pur rendu) ; vérification par capture (`tools/unity_batch.sh`) et règle : **aucune écriture** dans la sim, position dérivée uniquement de `ThermalField`.
- **Effort** : ~1 j. **Risque** : perf (5 oiseaux × colonnes proches seulement, budget : colonnes dans un rayon de 3 km). **Effet** : les thermiques bleus deviennent lisibles dans le ciel (comble M1 en partie).

### P3 — Sonde d'air (moyen, équitable par construction)

> **Statut (14/12/2026) : ✅ fait.** `AirProbe` / `AirProbeState`, `PlayHud.Probe.cs`, zone `Sonde` de la charte. Écarts : touche **U** (T est déjà le bulletin), pas de raccourci manette ; la sonde lit `ThermalField.VerticalAt` (l'air thermique), pas le vent complet**


- **Objectif** : laisser le joueur faire ce que fait l'IA : **sonder l'air autour de lui** avant de s'engager.
- **Contenu** : touche dédiée (ex. `T`) : mesure le vario simulé (`Weather.WindAt`) en 4 points autour du pilote (±25 m, comme `AiPilot`), affiche un « +x,x m/s à droite / −x,x à gauche » pendant 3 s (HUD discret, clé i18n). Pas de portée magique : seulement ce que l'IA sonde. Consommation : aucune (c'est de la lecture d'instrument), mais cadence limitée (1 sonde / 2 s).
- **Fichiers** : `Game/UI` (HUD) + `HikeFlyGame` (entrée clavier) ; **aucun** changement Sim (l'API existe).
- **Tests** : test Sim de la fonction pure de sondage (points, arrondi, cadence) — le rendu HUD reste hors sim.
- **Effort** : ~1 j. **Risque** : faible. **Effet** : comble M4 ; l'écart d'information IA/joueur devient rattrapable.

### P4 — Brume de vallée matinale et ciel voilé (moyen, visuel météo)

- **Objectif** : distinguer les journées autrement que par le vent ; préparer la pluie.
- **Contenu** : deux nouveaux champs de préréglage — `MorningFog` (brume dans le fond de vallée qui se lève avec le soleil, épaisseur ∝ `1 − Diurnal()`, plafond ~600 m) et `HighCloud` (voile d'altitude 0..1 qui **réduit** `ThermalMs` et adoucit le contraste des ombres). Fœhn et post-frontale en profitent immédiatement (valeurs non nulles).
- **Fichiers** : `Sim/Weather/WeatherPreset.cs` (2 champs + valeurs), `Sim/Weather/Weather.cs` (fonction `FogDensity(p)` pure), `Game/Sky/SkyRig.cs` (rendu : nappe de brume + voile), bulletin (1 ligne « voilé »).
- **Tests** : Sim — `FogDensity` à heure/graine fixes (brume max au matin, nulle l'après-midi), effet `HighCloud` sur `ThermalStrengthNow` (réduction bornée) ; bulletin contient la ligne.
- **Effort** : ~2 j. **Risque** : moyen (rendu ciel) ; tenu par des fonctions pures testées + réglages visuels en batch. **Effet** : comble M5 ; ambiance des 7 journées différenciée.

### P5 — Préréglages météo en JSON (petit, ouvre la modération)

- **Objectif** : ajouter une journée type sans toucher au C# (et préparer les « journées de la communauté »).
- **Contenu** : `StreamingAssets/Meteo/*.json` chargés en complément des préréglages code ; schéma = champs de `WeatherPreset` ; validation stricte (champs manquants → défauts, comme `NetSessionConfig`).
- **Fichiers** : `WeatherPreset.cs` (chargement + fusion), dossier JSON, doc.
- **Tests** : aller-retour chargement/validation (déjà le patron des tests config réseau).
- **Effort** : ~0,5 j. **Risque** : faible. **Effet** : comble M6.

### P6 — Vent qui évolue dans la journée (moyen, réalisme)

- **Objectif** : comble M7 : direction et force qui tournent doucement (rotation de quelques degrés/heure, renforcement midi→après-midi), par graine et préréglage.
- **Contenu** : `WindDirNow(h)` = `WindDirDeg` + courbe lente (bruit 1D sur l'heure, amplitude `±15°` paramétrable) ; le bulletin affiche la tendance. **Attention déterminisme** : la rotation doit dépendre de (graine, heure) seulement, jamais du wall-clock.
- **Fichiers** : `Weather.cs` (`FreeWind`, `WindAt`), `WeatherPreset.cs` (amplitude), bulletin.
- **Tests** : Sim — monotonicité douce, réversibilité à graine fixe, invariance au `DaySpeed` (la même heure donne le même vent).
- **Effort** : ~1 j. **Risque** : moyen — touche tout le vol ; à plafonner (l'aérologie actuelle est bien équilibrée et testée). **Effet** : les longues manches ne se ressemblent plus.

### P7 — Voir les colonnes en vol : visualisation au choix du joueur (décision client : oui, en option)

> **Statut (14/12/2026) : ✅ fait.** `ThermalVizPolicy` (pur, testé), `Game/World/ThermalViz.cs`, `GameSettings.ThermalViz` (`cm.thermviz`), sélecteur des Réglages (groupe jeu). Écarts : le fichier de réglage est `Game/UI/GameSettings.cs` ; le marqueur est posé à l'altitude du pilote (borné à la colonne) et non au pied ; le rendu « colonne de fumée » est fait de disques translucides tournés vers la caméra (au plus ~5 000 sommets)**


**Décision actée** : le pilote pourra voir les colonnes de thermique en vol, avec **le mode d'apparition choisi dans les options**. Le réglage est un sélecteur à quatre positions (une clé `GameSettings`, persistée comme les autres réglages) :

| Mode | Contenu | Effet de jeu |
|---|---|---|
| **Off** (défaut) | rien | immersion complète : lecture de l'air par vario, cumulus, oiseaux (P2), sonde (P3) |
| **Marqueurs** | crochets/ancres à l'écran aux pieds de colonne dans le champ de vue (style points d'intérêt), avec distance et force (m/s) | discret, rien n'est ajouté dans le monde 3D |
| **Colonnes** | colonne semi-transparente animée (fumée douce procédurale, particules lentes montantes dans le volume `CenterAt`/rayon) + lueur au sommet quand la colonne a atteint le plafond (`CloudAge > 0`) | lecture directe : pied, inclinaison (la colonne suit `Drift`), sommet, diamètre (rayon réel) |
| **Complet** | « Colonnes » + anneau au sol au pied + bord de colonne en surbrillance (zone de turbulence, `edge` de `VerticalAt`) | tout visible, pensé pour l'apprentissage et le mode accessible |

Règles communes à tous les modes :

- **Honnêteté et déterminisme** : l'affichage est une **lecture pure** de `ThermalField.Active` (positions, `CenterAt`, rayon, force, états `EndAge`/`CloudAge`) — jamais de donnée que la sim ne connaît pas, jamais d'écriture dans la sim. Le réglage ne modifie aucun calcul de vol.
- **Portée et perf** : colonnes dans un rayon de 3 km, plafond de ~8 colonnes affichées, LOD (marqueurs seuls au-delà de 2 km, colonnes complètes en dessous) — vérifié par capture batch.
- **Équité en compétition** : le réglage est **local** (rendu uniquement) ; en multijoueur il n'est transmis à personne et ne change ni commandes ni scores.
- **Accessibilité** : le mode « Complet » est activé automatiquement en vol accessible (`Weather.TurbulenceScale < 1` est déjà le marqueur du mode).
- **Fichiers** : nouveau `Game/World/ThermalViz.cs` (rendu, lecture seule) + `Game/UI/GameSettings.cs` (clé de réglage) + branchement dans `HikeFlyGame` ; **aucun** fichier Sim.
- **Tests** : fonction pure de sélection des colonnes affichées (tri par distance, plafond de 8, filtrage `EndAge`) testée en `sim-tests` ; rendu vérifié par capture batch (`tools/unity_batch.sh`), une capture par mode.
- **Effort** : ~1,5 j (les quatre modes partagent la sélection et la lecture). **Risque** : faible (rendu uniquement), perf tenue par le plafond et le LOD.
- **Textes i18n** : `THERMIVIZ_OFF` (« Aucune aide thermique » / « No thermal aid » / « Sin ayuda térmica »), `THERMIVIZ_MARKERS` (« Marqueurs » / « Markers » / « Marcadores »), `THERMIVIZ_COLUMNS` (« Colonnes » / « Columns » / « Columnas »), `THERMIVIZ_FULL` (« Complet » / « Full » / « Completo ») + entrée correspondante dans le menu des options.

### Non recommandé (pourquoi)

- **Révéler les colonnes par défaut** : la décision client est « visible en option » (P7), pas « visible d'office » — le défaut reste Off pour préserver la lecture de l'air comme compétence.
- **Pluie/orage jouables** : le modèle n'a pas de précipitations ; le risque d'orage est déjà annoncé par la radio et borne le surdéveloppement — une vraie pluie est un gros chantier (physique + visuel + gameplay) pour un gain mince. À ne faire qu'après P1–P4 si envie.
- **Oiseaux « magiques » hors sim** (décor aléatoire) : ils doivent venir de `ThermalField`, sinon ils mentent.

### Ordre conseillé

**P1 → P2 → P3** (tout « lecture de l'air », ~2,5 j, risque faible) puis **P7** (visualisation optionnelle, réutilise P1/P2) puis **P4** (ambiance) puis **P5/P6** (facultatifs). Chaque proposition est indépendante : on peut n'en brancher que certaines.

---

## 4. Vérification effectuée pour cette analyse

- Suite météo : `dotnet test --filter "FullyQualifiedName~Weather"` → **12/12 réussis** sur `main` (baseline saine avant tout branchage).
- Inventaire du rendu ciel : `Game/Sky/SkyRig.cs` (64 cumulus max, ombres au sol), `Game/UI/VarioInstrument.cs`, `Game/UI/BulletinText.cs`, `Game/UI/RegionMap.cs` / `HikeFlyGame.cs:1115` (`thermal_map`), `Sim/Radio/RadioFeed.cs`.
- Aucun fichier modifié dans cette analyse (documents uniquement).
