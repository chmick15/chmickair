# Voiles par discipline : catalogue, manques, propositions et plans de branchage

> Document d'analyse et de conception (v27 suite). **Rien de ce qui est proposé ici n'est branché** : pas de
> `WingSpec`/`WingRange` modifiés, pas de boutique, pas de déblocage. Chaque section dit « ce qui existe »,
> « ce qui manque » et « ce qu'il faut brancher » (avec les fichiers et les points d'accroche exacts).
> Objectif : donner à Claude un dossier prêt à implémenter en une passe, avec les mêmes méthodes que la v27
> (fiches calées en soufflerie, tests, i18n FR/EN/ES).

## 1. Les disciplines du jeu (état réel du code)

Les disciplines existent déjà côté missions, école et compétitions — c'est le catalogue de voiles qui ne les
couvre pas toutes finement.

| Discipline | Portage dans le jeu | Licence | Sites / événements |
|---|---|---|---|
| École, premiers vols | `School.cs` (leçons), missions `MissionKind.Distance` faciles | `decollage` | deco_alpages, atterro_saint_aile |
| Cross, distance, balises | missions `Distance` et `Gates` | `cross` | deco_cumulus, deco_mont_venturi, gates_alpages… |
| Soaring / thermique | missions `Lift` (200 m à cumulus, 150 m à brise) | `cross` | deco_cumulus, deco_brise |
| Soaring dune / brise côtière | missions `Lift` à `deco_brise`, site port | `cross` | deco_brise, atterro_port |
| Atterrissage de précision | missions `MissionKind.Precision` | `decollage` | precision_saint_aile, precision_port |
| SIV / voltige | compétitions et missions licence `siv`, voiles hors EN | `siv` | deco_mont_venturi |
| Compétition | `CompetitionCatalog` : 7 événements, rangs payés (`PrizeTable` {30,20,12,8,5,3} × `PrizeScale` × niveau) | `cross`/`siv` | voir `CompetitionCatalog.cs` |
| Hike & fly | `Game/HikeFly/` (sac, navette, remballage) | `decollage` | tout site à pied |
| Biplace | voile `niko_duo` (Duo 40), passager | — | — |

Les pièces gagnées en compétition vont déjà dans l'économie : `CompetitionController.cs:410`
`PlayerInventory.Shared.Add("coin", coins)` avec `coins = CompetitionProgress.Record(...)` — c'est le point
d'accroche naturel des déblocages (§ 5).

## 2. Couverture actuelle : 20 voiles, les manques par discipline

Catalogue actuel (détails chiffrés dans `docs/fr/guide-des-voiles.md`) :

| Discipline | Voiles existantes | Verdict |
|---|---|---|
| École / loisir | École 2 (EN-A), Tranquila 2 (EN-A), Bio (EN-B), Zenith 2 (EN-B+) | ✅ couvert |
| Cross / compétition | Cross 5 (EN-C), Ruta 3 (EN-C), Zenith 2 (EN-B+), Vieja 4 (EN-D), Borée 2 (EN-D), Javelot 2 (EN-D) | ✅ couvert |
| SIV / voltige | Vortex 3, Acro, Pivot (hors EN) | ✅ couvert |
| Soaring pente / vent fort | Soar, Brisa 16, Mini, Sprint 11 (hors EN) | ✅ couvert (expert) |
| **Soaring dune, vent doux** | rien d'accessible : la plus proche est Brisa (hors EN, confirmé) | ⚠️ manque un EN-B dune pour breveté |
| **Précision d'atterrissage** | Volta 13 seulement (hors EN, réservée expert) | ⚠️ manque une précision accessible (EN-A/B) pédagogique |
| **Hike & fly course** | Épure 2 (EN-C, 2,8 kg), Alizé 4 (EN-B, 3,5 kg) | ⚠️ manque la course sub-2 kg (mondial race) |
| Hike & fly randonnée | Alizé 4, Épure 2 | ✅ couvert |
| Biplace | Duo 40 (EN-B, école) | ✅ couvert (un biplace sportif serait un bonus, pas un manque) |
| Vitesse / parakite | Sprint 11, Volta 13, Mini | ✅ couvert |

## 3. Fiches proposées (à brancher, pas encore dans le code)

Quatre fiches à créer dans `WingSpec.cs` + `WingRange.cs`, une par manque, avec les leviers physiques du
cahier des charges (§ 15). Les cibles ci-dessous sont des **intentions de départ** : comme en v27, chaque fiche
doit être calée en soufflerie (`Soufflerie.Run`) sur les trois tailles avant d'arrêter les valeurs
(`Target*` = mesures banc, tolérances des tests ±2,5/±3/±1).

### 3.1 Piej Picado 9 — précision d'atterrissage accessible (EN-B)

- **Usage** : missions `precision_*`, apprentissage de l'arrondé. Plafond de gamme Piej : passer par Nanard si
  besoin (voir plafonds § 6).
- **Caractère** : trim bas pour viser la cible, freinage très progressif mais franc au demi-frein, forte inertie
  en tangage (elle pardonne l'arrondi raté), moteur de roulis docile (`AngularDamping` 2,6).
- **Valeurs de départ** : surface M 24 m², allongement 5,4 ; trim **29**, top **38**, finesse **6,5**,
  chute mini **1,15** ; `AlphaZero` ≈ −0,10, `AlphaStall` 0,30 (décrochage franc et prévenant),
  `SpeedbarACm` 6 (peu de barre, elle n'en a pas besoin), `handTravelCm` 85 (course longue = précision du dosage) ;
  bande de classe à ajouter : `PrecisionAttero` (trim 27–31, top ≤ 40, finesse 6–7).
- **Tailles / PTV** : S 22 m² (60–85), M 24 m² (80–105), L 26,5 m² (95–120).
- **Coloris (3 clés uniques)** : `brique` (terracotta), `pastel` (bleu ciel pâle), `noisette` (beige-brun).
- **Prix** 40 pièces ; vent 3–28 km/h ; i18n `SHOP_WING_PIEJ_PICADO*`, `SHOP_WCOL_BRIQUE/PASTEL/NOISETTE`.

### 3.2 Piej Embat 5 — soaring dune, vent doux (EN-B)

- **Usage** : missions `Lift` à `deco_brise`, vol de pente côtier dès le brevet initial. Si le plafond Piej est
  atteint : alternative gamme Niko (voir § 6).
- **Caractère** : le rendement dans le vent faible est sa signature — forte finesse à 30–35 km/h, tangage
  très stable (`ClSlope` plus élevé, `SeparationLag` long), très grande envergure relative (allongement 6,2).
- **Valeurs de départ** : surface M 26 m², trim **35**, top **47**, finesse **8,8**, chute mini **1,02** ;
  `AlphaZero` ≈ −0,09 ; bande `DuneSoaring` (finesse 8,5–9,2, trim 33–37, vent min ≤ 8).
- **Tailles / PTV** : S 24 m² (60–85), M 26 m² (80–105), L 28,5 m² (95–120).
- **Coloris** : `ecume` (blanc écume), `goemon` (ocre), `estran` (vert-gris).
- **Prix** 45 ; vent 6–32 ; i18n `SHOP_WING_PIEJ_EMBAT*`, `SHOP_WCOL_ECUME/GOEMON/ESTRAN`.

### 3.3 Ch'Mick Plume — hike & fly course (EN-D léger, « race »)

- **Usage** : hike & fly de course (sub-2 kg), randonnée fly experte, missions HikeFly exigeantes ;
  concurrente de l'Épure (EN-C, 2,8 kg) qui reste la voile sage.
- **Caractère** : la légèreté comme unique vert : finesse honnête (9,0) mais inertia quasi nulle, manche
  nerveux (`AngularDamping` 0,6), n'encaisse pas l'accélérateur en turbu (`CollapseAlpha` −0,02, la plus
  fermée du jeu avec la Vieja S — fermeture possible, § 15).
- **Valeurs de départ** : surface M 19 m², voile M **1,9 kg**, trim **41**, top **55**, finesse **9,0**,
  chute mini **1,10** ; `AeroelasticRelief` 0 (à étudier : 0,15 en option de calage) ;
  bande `HikeRace` (masse M ≤ 2,1 kg, finesse ≥ 8,8).
- **Tailles / PTV** : S 17 m² (55–80), M 19 m² (75–100), L 21 m² (95–115).
- **Coloris** : `givre` (blanc translucide), `oxalis` (jaune vif), `orage` (gris bleuté sombre).
- **Prix** 145 ; vent 8–34 ; i18n `SHOP_WING_CHMICK_PLUME*`, `SHOP_WCOL_GIVRE/OXALIS/ORAGE`.

### 3.4 Ch'Mick Étoile — la voile spéciale (récompense de championnat)

- **Usage** : trophée narratif, pas un outil. Non homologuée, **pas à la vente**, débloquée en gagnant le
  championnat (détail § 5). Reprend le fil des codes secrets (`SecretCodes`, coloris arc-en-ciel `arcoiris`)
  : un objet « gagné », pas « acheté ».
- **Caractère** : le meilleur de ce que la gamme sait faire — trim **44**, top **59**, finesse **10,0**
  (niveau Javelot), frein court et précis (`handTravelCm` 70, `asymGain` 2,0 : elle tourne à la pensée),
  encaisse barre et turbu (`CollapseAlpha` −0,08, la plus robuste du jeu).
- **Valeurs de départ** : surface M 20,5 m², voile M 3,6 kg, PTV 65–105 ; 3 tailles comme les autres.
- **Coloris** : un seul, `etoile` (fond nuit, motif arc-en-ciel — réutilise le motif secret) ; clé non vendue
  comme le coloris secret (`c.Secret` côté `ShopCatalog`).
- **i18n** : `SHOP_WING_CHMICK_ETOILE*` + `SHOP_WING_LOCKED_*` (message « Gagnée en compétition »).
- **Tests** : jamais dans le `WingTotal` de la boutique (comme le coloris secret n'y est pas), présente dans
  les tests voiles (20 → 24 modèles si les trois autres passent avant).

### 3.5 (Bonus, priorité basse) Niko Duo 42 Sport — biplace performant

Biplace EN-B plus rapide que le Duo 40 (trim 32, top 42, finesse 8,4) pour les vols à deux « tourisme ».
Ne brancher que si les quatre fiches ci-dessus passent, plafond Niko à revoir (§ 6).

## 4. Tailles selon le poids pilote : ce qui existe, ce qui manque

**Existe déjà** : chaque modèle a 3 tailles S/M/L (`WingSpec.Resized`, S/L à ∓8 % de surface) avec un
`PtvMin/PtvMax` par taille (ex. Bio M 85–105 kg) — visible dans la boutique et le guide.

**Manque** : la boutique n'aide pas à choisir la taille. Proposition (branchage § 6.2) :

1. Un conseil taille par poids : à PTV donné, la taille dont la fourchette contient le poids, sinon la plus
   proche (au-dessus si vol léger/école, en-dessous si performance) ;
2. Affichage dans la fiche article : « Ta PTV 88 kg → taille M conseillée (80–105) » ;
3. Avertissement si le pilote sort des fourchettes de toutes les tailles.

## 5. Déblocages : voiles gagnées en compétition

**Ce qui existe** : compétitions payées en pièces (`CompetitionController` → `PlayerInventory.Add("coin")`),
codes secrets avec drapeaux de progression (`SecretCodes.Redeem` → `Inventory` flag, une seule fois),
coloris secret non vendable (`c.Secret`). **N'existe pas** : un objet de boutique verrouillé par une
victoire. Deux options :

- **Option A (recommandée)** — déblocage par palmarès :
  1. `CompetitionCatalog.CompetitionDef` : nouveau champ `string UnlockWingKey = ""` (et `int UnlockRank = 3`).
     À poser sur le championnat SIV (licence `siv`, `PrizeScale` le plus élevé) pour la Ch'Mick Étoile.
  2. `CompetitionProgress.Record` : si rank ≤ UnlockRank et drapeau absent, poser le drapeau
     `unlocked_<wing>` dans `PlayerInventory` (même mécanique que `SecretCodes`, persisté comme lui) et
     afficher une ligne radio/bannière « Nouvelle voile débloquée » (i18n `CP_UNLOCK_WING`).
  3. `ShopCatalog` : article Étoile `Locked` (flag absent) — affiché grisé, `SHOP_WING_LOCKED_*` au clic,
     jamais compté dans `WingTotal` (comme le coloris secret).
  4. Équipement : si drapeau présent, l'article est « possédé » à prix 0 (pattern `DefaultWing`).
- **Option B (plus simple, moins narratif)** — palier de gains : `CompetitionProgress` cumule les gains
  totaux ; au-delà de 150 pièces gagnées en compétition, l'Étoile se débloque. Aucun changement de schéma
  de `CompetitionDef`, mais un déblocage « à la forge », pas lié à un exploit.

Recommandation : **A pour l'Étoile** (un championnat → un trophée), B possible en filet de sécurité si le
drapeau de rang se révèle fragile en sauvegarde.

## 6. Règles d'intégration à respecter au branchage (les plafonds de la v27)

1. **Plafonds de gamme** (tests actuels) : Niko et Piej sont à 5 modèles — les nouvelles EN-A/B Piej
   (Picado, Embat) imposent de **relever le plafond à 6** dans `WingCatalogTests`/`WingRangeTests`
   (justifié : chaque nouveau modèle porte une discipline sans voile), ou de répartir autrement.
2. **Fiche → soufflerie → cibles** : méthode v27 inchangée (`SoufflerieTests` : chaque fiche mesurée dans sa
   bande, polaire cohérente, « les physiques se distinguent »).
3. **Comptages à suivre** : 20 → 24 modèles, 60 → 80 combinaisons (24×3, coloris secrets hors total ?
   à trancher comme en v27 : l'Étoile hors boutique), EN-D 3 → 4 (Javelot, Vieja, Borée, Plume).
4. **i18n** : `SHOP_WING_<KEY>`, `_DESC`, `SHOP_WI_<KEY>_LEVEL/_PRACT/_PLUS/_LIMIT`, `SHOP_WCOL_<COLOUR>`
   en FR/EN/ES, clés stables de sauvegarde, aucune collision (les clés § 3 ont été inventées pour).
5. **Coloris** : 3 uniques par modèle + le commun global si besoin ; vérifier l'unicité globale dans
   `WingRangeTests`.
6. **Docs** : `guide-des-voiles.md` (tableau, progression), `CHANGELOG.md`, et régénérer le visualiseur
   (`sim-tests/VisualiseurVoilesDump.cs` → `docs/fr/voiles-data.js`) — le visualiseur affichera les
   nouvelles voiles automatiquement.

## 7. Le parachute de secours : il existe et il fonctionne

**Conclusion : oui, il existe (`RescueChute.cs`, v19) et il fonctionne** — la suite de tests dédiée
`sim-tests/RescueTests.cs` passe intégralement (**16/16**, rejouée pour ce document).

Fonctionnement réel (vérifié code + tests) :

- **Équipement** : article boutique `rescue_std` (slot `Rescue`, **90 pièces**, 1,6 kg,
  `ClothingRange.cs:131`) posé dans la sellette ; **sans lui, l'ouverture est refusée** (test
  `CannotOpenWithoutTheItemOrHigh`).
- **Déclenchement** : en vol, « Lancer le secours » = **R tenu 1 s** (ou manette Select + A) ;
  refusé au sol et sous **30 m** (`MinDeployHeightM`), refusé si déjà ouvert ; remballage obligatoire au
  sol (menu « Au sol ») avant de repartir (`RescueMustBeRepackedBeforeRelaunching`).
- **Descente** : phase d'ouverture 3 s avec pic à 7 m/s (≈ 15 m perdus), puis descente stabilisée à
  **5,2 m/s** ; dérive qui rejoint le vent (τ = 3 s).
- **Posé** : sans crash grave si la vitesse verticale au sol est < 6 m/s (`SafeTouchdownMs`), sinon crash ;
  la voile principale est remise étalée au sol.

Améliorations proposées (à brancher plus tard, en option) :

1. **Secours dimensionné au poids** : `DescentMs` est une constante (5,2) — la rendre dépendante de la masse
   totale (pilote + matériel) : `DescentMs ≈ 5,2 × √(masse / 95)` (physique de frottement quadratique).
   Test ajouté : un biplace chargé descend plus vite qu'un pilote léger.
2. **Secours rando** : `rescue_lite` (1,0 kg, 70 pièces, descente 6,0 m/s — compromis poids/sécurité)
   pour les montages hike & fly ; donnerait un vrai choix d'équipement.
3. **Radio** : un message radio après ouverture (file `RadioFeed` existe déjà) pour l'ambiance.

## 8. Plan de branchage pour Claude (ordre conseillé)

| Étape | Contenu | Fichiers |
|---|---|---|
| 1 | Fiches Picado, Embat, Plume (`WingSpec` + `WingRange`), calage soufflerie S/M/L, bandes `PrecisionAttero`/`DuneSoaring`/`HikeRace`, plafonds de gamme relevés, i18n | `WingSpec.cs`, `WingRange.cs`, `strings.csv`, `SoufflerieTests.cs`, `WingCatalogTests.cs`, `V25WingsTests.cs`, `WingRangeTests.cs`, `V19ShopTests.cs` |
| 2 | Voile spéciale Étoile : fiche + test (hors boutique), **sans** déblocage dans un premier temps | `WingSpec.cs`, `WingRange.cs`, `WingCatalogTests.cs` |
| 3 | Conseil boutique : taille par PTV + suggestion par discipline/usage (option A du § 5 d'abord désactivée) | `ShopCatalog.cs` (ou nouveau `WingAdvisor.cs`), `Game/Shop/ShopWindow.cs`, `strings.csv` |
| 4 | Déblocage compétition (option A) : `UnlockWingKey` + drapeau `unlocked_<wing>` + article grisé + i18n | `CompetitionCatalog.cs`, `CompetitionProgress.cs`, `ShopCatalog.cs`, `ShopWindow.cs`, `strings.csv` |
| 5 | Secours dimensionné au poids (+ éventuel `rescue_lite`) | `RescueChute.cs`, `ClothingRange.cs`, `RescueTests.cs` |
| 6 | Docs et visualiseur : guide, CHANGELOG, régénérer `voiles-data.js` | `docs/fr/guide-des-voiles.md`, `docs/CHANGELOG.md`, `sim-tests/VisualiseurVoilesDump.cs` |

Chaque étape se livre avec sa régression (`dotnet test`) avant la suivante, comme en v27.

## Références

- `unity/ChMickair/Assets/Scripts/Sim/Flight/WingSpec.cs` (fiches), `WingRange.cs` (catalogue, coloris)
- `unity/ChMickair/Assets/Scripts/Sim/Missions/MissionCatalog.cs`, `School.cs` (disciplines, licences)
- `unity/ChMickair/Assets/Scripts/Sim/Competition/CompetitionCatalog.cs`, `CompetitionProgress.cs`, `Game/Competition/CompetitionController.cs`
- `unity/ChMickair/Assets/Scripts/Sim/Items/ShopCatalog.cs`, `ClothingRange.cs`, `SecretCodes.cs`
- `unity/ChMickair/Assets/Scripts/Sim/Flight/RescueChute.cs`, `sim-tests/RescueTests.cs`
- `docs/fr/guide-des-voiles.md`, `docs/cahier-des-charges.md` § 15 (physique), § 15.12.4 (plafond clavier par voile depuis 2026-12-13, 0,9 × frein de décrochage)
