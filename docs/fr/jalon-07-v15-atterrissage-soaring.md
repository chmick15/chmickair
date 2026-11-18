# Jalon 7 (version v15) — Atterrissage, crash et décollage ; corps du pilote ; gammes de voiles ; site de soaring ; audio

> **Objectif du jalon.** La version v15 répond aux retours du client sur le sol et le vol. Le posé devient une vraie épreuve : approche finale, seuils de vitesse, crash avec sa raison. Le décollage est rendu fiable sur le plat et en pente, et les conseils d'échec disent quoi faire. Le corps du pilote est animé en 1re personne. La boutique propose une gamme de voiles cohérente (dix modèles, trois tailles, neuf coloris). Une dune de soaring, la « Crête du Soaring », permet de voler la pente. Le son est procédural : vario, vent, pas.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les seuils et les formules.
> - 🛠️ **Pratique** : ce que tu tapes dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.
>
> Les chiffres viennent des sources du dépôt : `docs/CHANGELOG.md` (entrées v14 et v15), `docs/recherche/physique-reference.md` (§ 15.16 à 15.18 et § 17), `docs/recherche/gamme-voiles.md` et `docs/recherche/audio.md`. Quand un chiffre est une estimation ou une limite, c'est dit.

**Prérequis :** avoir suivi [jalon-06-missions-ecole.md](jalon-06-missions-ecole.md). Les suites de tests C# se lancent avec `dotnet` (voir la partie Pratique du § h).

**Carte du dépôt (ajouts et changements de la v15) :**

```
Chmickair/
├── docs/recherche/gamme-voiles.md             gamme, fiches publiques, banc des dix modèles
├── docs/recherche/audio.md                    choix du vario, du vent et des pas
├── docs/recherche/physique-reference.md       § 15.16-15.18 (sol, posé, décollage), § 17 (soaring)
├── sim-tests/
│   ├── LaunchLandingTests.cs                  posé, crash, décollage, redécollage
│   ├── FlightGroundTests.cs, GroundRulesTests.cs   sol, affaissement, énergie au sol
│   ├── SoaringTests.cs                        vol le long de la dune
│   ├── WingCatalogTests.cs, WingModelBenchTests.cs gammes et banc des dix modèles
│   └── VarioAudioTests.cs                     loi du vario, vent, banc sonore
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Flight/                    LOGIQUE PURE
    │   ├── Paraglider.cs                      posé, crash, décollage (seuils et constantes)
    │   ├── RecoveryGuide.cs                   étapes après un crash
    │   └── WingRange.cs                       gamme : modèles, tailles, coloris
    ├── Scripts/Sim/World/SoaringDune.cs       dune de la Crête du Soaring
    ├── Scripts/Sim/Audio/                     VarioLaw.cs, WindLaw.cs, Tone.cs
    ├── Scripts/Game/Paraglider/FirstPersonView.cs  vue 1re personne (inclinaison, champ)
    ├── Scripts/Game/Audio/                    restitution : GameAudio, ProceduralTone, Synth
    └── Editor/Captures/                       BodyCaptures.cs, V15Captures.cs
```

---

## a. Le posé : approche finale, seuils, arrondi

### 🧠 Explication

Le posé n'est plus automatique. Quand les pieds touchent le sol, le jeu regarde l'approche finale et le contact.

- **Approche finale** : sous 3 m (`ApproachHeightM`), voile ouverte, le pilote se redresse. L'approche est détectée au dernier passage sous 3 m si trois conditions tiennent : descente ≤ 2,5 m/s (`FallVz`), dérive ≤ 2 m/s (`FallLateral`), vitesse sol alignée sur le cap ≤ 7 m/s (`FallAlignedSpeed`). La fermeture de la voile doit aussi rester ≤ 25 % (`ApproachMaxClosed`).
- **Posé** : contact dans les limites et approche détectée → « Atterrissage réussi », pilote debout.
- **Crash** : contact hors limites, ou sans approche détectée → pilote couché, avec sa raison (`EVENT_FALL_*` : touché trop vite, trop fort en vertical, de travers, voile fermée, pas d'approche).
- **Crash violent** : au-delà de 5,5 m/s en vertical ou de 12 m/s de glissade (`EVENT_CRASH`).

L'**arrondi** (le freinage juste avant le contact) convertit la vitesse de la voile en traînée. `Paraglider.FlareCdA` = 20 m² de traînée à plein frein, appliqués tant que le pilote est sous `FlareHeightM` = 2,5 m. Hors de cette zone, les polaires à 1 000 m ne changent pas (§ 15.3 de la physique).

Mesures en air calme (§ 15.16) : avec arrondi progressif, la vitesse sol alignée tombe à 4,7 m/s et la vitesse verticale au contact est de 1,7 m/s : le pilote se pose debout. Sans arrondi : 10 m/s alignés, chute. **Limite connue** : l'objectif du client (moins de 1 m/s au toucher) n'est pas atteint, car le modèle n'a pas de sustentation d'arrondi.

Le **redécollage** après un posé demande du vent de face d'au moins 2 m/s, ou une pente d'au moins 4,6° au centre de la voile (`LaunchAidAvailable`). Sinon, la voile posée ne se gonfle pas, et le menu « Au sol » grise la ligne et dit pourquoi.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~LaunchLandingTests"
```

Tu dois voir, en fin de sortie, une ligne `Réussi!` avec `échec : 0`. Les tests du posé vérifient : posé debout puis redécollage, posé raté puis chute, décollage par bon vent sans message de fermeture.

### ✏️ Exercice

Dans `unity/ChMickair/Assets/Scripts/Sim/Flight/Paraglider.cs`, abaisse `FallVz` de 2,5 à 2,0 m/s. Relance le test ci-dessus. Note quels tests échouent et pourquoi. Remets ensuite la valeur d'origine : `docs/recherche/physique-reference.md` § 15.16 fixe ce seuil pour le client.

---

## b. Le crash et le relevé : l'ordre des étapes

### 🧠 Explication

Après un crash, le joueur doit faire trois gestes dans l'ordre :

1. **Se relever.** Possible dès que le pilote est immobile et que la voile est affalée (`CollapsedFraction` ≥ 85 %), même à l'envers.
2. **Remettre la voile.** Une voile à l'envers, ou de travers au vent, se remet en tenant un frein (A/D ou S, course ≥ 50 %) pendant 3 s (`RightingS`). Relâcher avant la fin la laisse dans sa position d'origine.
3. **Repartir ou ranger.** Le redécollage (`RelaunchFromLanded`) est refusé tant que la voile n'est pas remise. Le rangement reste possible.

Le menu **« Au sol »** (Tab ou Y) regroupe ces actions. Le guide d'étapes (`RecoveryGuide.cs`) n'affiche qu'un seul panneau à la fois : il se masque quand le menu est ouvert, et indique les touches réelles (`{k:w}`, `{k:a}`/`{k:d}`, `{k:e}`).

Le crash ne rebondit pas : le corps glisse avec une décélération de 7 m/s² (`CrashDecel`), puis se couche en 1 s (`CrashLieS`). La voile s'affaisse par-dessus le pilote.

### 🛠️ Pratique

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~FlightGroundTests"
```

Les tests `CrashedPilotComesToRestWithinThreeSeconds` et `UpsideDownCanopyIsRightedByHoldingABrake` doivent passer. Dans le jeu, après un crash, ouvre le menu « Au sol » (Tab) et suis les trois étapes.

### ✏️ Exercice

Dans `Paraglider.cs`, cherche la constante `RightingS` (3 s) et passe-la à 1,5 s. Relance `FlightGroundTests`. Lequel des tests de remise échoue-t-il ? Explique pourquoi un frein tenu plus court ne suffit plus à remettre la voile.

---

## c. Le décollage : gonflage, course, conseils d'échec

### 🧠 Explication

Le décollage se joue en trois phases.

- **Gonflage.** L'angle d'inflation `InflationAngle` monte de 0 (voile au sol) à 1,40 rad (`OverheadAngle`, ≈ 80°, voile au-dessus de la tête). Pendant ce temps, la traction des A et la course du pilote donnent de la vitesse air à la voile. Un vent de face accélère le gonflage.
- **Course et cabré.** Le pilote court. Au zénith, la voile porte à condition d'avoir assez de vitesse air. Les suspentes tirent le pilote vers l'arrière et le cabrent d'environ 8°.
- **Envol.** Le pilote décolle quand la voile le porte. La phase de décollage (`InTakeoff`) couvre le gonflage, la course et les premiers mètres : le vol sous 5 m pendant 6 s (`TakeoffClimbM`, `TakeoffClimbS`).

Trois causes ont été corrigées dans la v15 (§ 15.17), par ordre d'effet :

1. **Contact des pieds.** Le cabré de 8° soulevait la semelle avant de 2 à 5 cm, coupant la poussée de course. La tolérance de contact passe à 6 cm (`Paraglider.FootContactM`).
2. **Cabré dépendant du moment d'entrée au sol.** Le cabré était borné par l'angle où la voile passe sous le seuil de vitesse au zénith, qui dépendait du vent. Il est désormais borné par `OverheadAngle` (1,40 rad), indépendant du vent.
3. **Vitesse de course.** Sans cabré, la sustentation au zénith reste sous le poids à 9-10 m/s d'air. Le décollage sur plat à 3-5 m/s reste donc refusé : ce n'est pas un bug.

Résultats mesurés (§ 15.17), en secondes, pour une entrée standard (course à fond). **Plat** : envol à 6,25 m/s (2,4 s), 6,5 m/s (2,2 s), 7 m/s (1,9 s), 8 m/s (1,7 s) ; échec à 6 m/s et en dessous. Le seuil est donc à 6,2 m/s. **Pente** (terrain qui descend devant le pilote, vent de face) :

| pente \ vent (m/s) | 0 | 2 | 4 | 6 | 8 |
|---|---|---|---|---|---|
| 15° | 6,9 | 4,2 | 3,2 | 5,5 | 7,3 |
| 20° | 5,7 | 4,0 | 3,1 | 3,0 | 3,6 |
| 25° | 5,1 | 3,7 | 3,2 | 2,8 | 2,6 |

Le seuil du jeu sur plat est `LaunchSite.FlatWindMs` = 7 m/s (marge de 0,8 m/s), et le message `LAUNCH_FLAT` l'explique au joueur.

Quand le décollage échoue, un seul conseil est affiché, selon la cause : dérive de plus de 30° (face au vent), vent de face de plus de 10 m/s (trop fort), course trop courte (`LAUNCH_FAIL_RUN` : cours plus longtemps), vent de face de moins de 5 m/s (`LAUNCH_FAIL_WIND_WEAK`), ou voile passée devant (`EVENT_OVERSHOOT` : temporise). Le conseil ne bloque pas le gonflage : le joueur peut toujours réessayer.

### 🛠️ Pratique

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~LaunchLandingTests"
dotnet test sim-tests-flight/FlightTests.csproj --filter "FullyQualifiedName~Takeoff"
```

La seconde commande lance les tests de décollage de la physique (`TakeoffCalmAirFromAlpages`, `TakeoffMatrixOnRealSlopesFliesWithAnyWindUpToEight`, `FlatTakeoffFliesFromAboutSixAndAQuarterToNine`). Ils vérifient les mesures du tableau ci-dessus.

### ✏️ Exercice

Dans `Paraglider.cs`, passe `FootContactM` de 0,06 à 0,02 m (l'ancienne tolérance). Relance `dotnet test sim-tests-flight/FlightTests.csproj --filter "FullyQualifiedName~Takeoff"`. Constate les décollages qui échouent sur pente à 25° : c'est la raison de la correction de la v15. Remets 0,06.

---

## d. Le corps du pilote en 1re personne

### 🧠 Explication

Le corps est animé d'après la position réelle des mains, des jambes et de la sellette (`PilotState`, lu par `GliderSimAdapter`). En 1re personne, le joueur voit ses mains et ses suspentes. La v15 règle la pose pour qu'elles soient lisibles :

- **Coudes** bas et écartés (préférence de coude 0,03 au vol) ;
- **poings** à hauteur du menton, devant les élévateurs, paumes vers l'intérieur, pouces en haut, poignets droits ;
- **frein 100 % à gauche** : la main reste le long de la hanche ;
- **caméra** inclinée de 8° vers le bas (`FirstPersonView.ViewTiltDownDeg`) : les poings sont dans le bas du cadre et l'horizon reste visible.

La vue **centrale** est la seule gardée. Les vues gauche et droite ont été supprimées du menu ; le cycle de la touche V dans `ValleyBootstrap.cs` reste à retirer (valeurs `CameraSide.Gauche/Droite` marquées obsolètes).

La contrainte à vérifier est le **dégagement** : les suspentes ne doivent pas traverser le corps. Le banc `BodyCaptures` mesure la distance minimale suspentes–corps : 2,1 cm dans le pire cas, au-dessus du seuil de 2 cm.

### 🛠️ Pratique

Dans l'éditeur Unity, ouvre le menu **Ch'Mickair ▸ Captures du corps (v14)** : il écrit les images du corps. Les captures de référence de la v15 sont dans `docs/captures/jeu/v15_corps_*.png` (vol bras hauts, frein 100 % à gauche, vue centrale).

Pour lancer les captures en ligne de commande :

```bash
tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.BodyCaptures.Run
```

### ✏️ Exercice

Dans `FirstPersonView.cs`, passe `ViewTiltDownDeg` de 8 à 0. Relance les captures. Compare l'image : les poings sortent-ils du cadre ? Remets 8°, puis explique pourquoi l'inclinaison vers le bas garde l'horizon visible.

---

## e. Gammes de voiles : quatre marques, dix modèles, neuf coloris

### 🧠 Explication

La gamme (`WingRange.cs`, § 2 de `docs/recherche/gamme-voiles.md`) remplace l'ancienne voile unique. Elle comprend quatre marques fictives et dix modèles, du débutant à la voltige et au parakite :

| Marque | Modèles (classe) |
|---|---|
| Niko | Bio (EN-B), École 2 (EN-A), Tranquila 2 (EN-A) |
| Piej | Cross 5 (EN-C), Ruta 3 (EN-C), Vieja 4 (EN-D) |
| Nanard | Mini (parakite, hors EN), Soar (parakite, hors EN) |
| Ch'Mick | Acro (voltige, non homologuée), Pivot (voltige, non homologuée) |

Chaque modèle existe en **trois tailles** (S, M, L) et **neuf coloris** : trois coloris propres, avec leur motif (chevrons, bandes, damier, dégradé, diagonales), et six coloris communs. Donc 10 × 3 × 9 = **270 articles**. Une voile s'achète dans son coloris : il n'y a plus de recoloration dans l'Équipement.

Les tailles S et L sont à ±8 % de surface autour de M. La Bios garde ses trois tailles réelles, la S étant la voile de départ.

La **sauvegarde** est migrée : la Bios devient la Niko Bio S (coloris conservé), l'École devient la Niko École 2 M, la Cross devient la Piej Cross 5 M, la Mini devient la Nanard Mini M. Le départ (Niko Bio S d'origine) reste possédé, gratuit.

Le **banc** (`WingModelBenchTests`) mesure les dix modèles en taille M, à 1 000 m et 85 kg, air calme. Ordre vérifié : finesse parakite < École < Bios < Cross, avec la voltige entre la parakite et l'École ; vitesse de trim École < Bios < Cross < voltige.

**Limites** : les fiches publiques ne donnent ni vitesse ni finesse pour les voltigeurs et les parakites : ces valeurs sont des estimations de charge alaire. La fiche de la Dune a un allongement incohérent avec sa surface. Le Cross, à 41,3 km/h de trim à 85 kg, se place au-dessus des mesures publiées des EN-C voisines (la Cure 2 mesurée vaut environ 37 km/h à 85 kg, par extrapolation) : le client doit valider ce calage.

### 🛠️ Pratique

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~WingCatalogTests|FullyQualifiedName~WingModelBenchTests"
```

Tu dois voir le catalogue (270 articles), la migration de sauvegarde, et les mesures du banc.

### ✏️ Exercice

Dans `WingRange.cs`, change le coloris commun ou le prix d'un modèle, puis relance `WingCatalogTests`. Vérifie que le nombre d'articles reste 270 ; s'il change, explique pourquoi (10 × 3 × 9).

---

## f. Le site de soaring : la Crête du Soaring

### 🧠 Explication

La dune est une crête artificielle posée sur le fond de vallée (`SoaringDune.cs`) :

- **Forme** : crête E–O de 1,2 km, 150 m au-dessus du fond de vallée, centre (4800 ; 150) dans le repère de simulation. Face **nord** à 33°, face **sud** (sous le vent) à 27°, sommet plat de 60 m.
- **Vent** : préréglage « soaring » (`WeatherPreset`, index 6) : vent de nord, 22 km/h au sol, soit environ 10 m/s sur la crête, sans thermique ni cumulus, à 10 h. Le texte affiché au joueur indique 20 km/h : les deux valeurs sont à harmoniser (voir *Limites*).
- **Portance de crête** : le modèle de relief (`Weather.WindAt`) donne `w = 0,7 · (V · ∇h) · exp(−hauteur / L)`. Le préréglage soaring prend `L = 260 m` (`RidgeDecayM`), les autres 180 m. Mesure sur la face : environ +2,4 à +2,8 m/s entre 20 et 100 m au-dessus du sol, environ −2 m/s sous le vent.
- **Déboisement** : les arbres de l'emprise plus 30 m sont retirés à la lecture de la région (636 arbres). Les arbres hors de la zone + 50 m sont identiques.

Pour voler la crête, il faut **voler en crabe** : le cap doit être décalé face au vent, sinon le pilote dérive sous le vent et sort de la bande d'ascendance. Un cap aligné sur la crête perd de l'altitude.

Résultats sur 3 minutes, freins seuls (`SoaringTests`) : Niko Bio S **+56 m**, Nanard Mini M **+8 m**. Trimé à 600 m sous le vent : −68 m ; à 2,5 km de la dune : −350 m. La Mini a donc une marge faible et sort de la bande si le cap n'est pas tenu.

### 🛠️ Pratique

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~SoaringTests"
```

Pour régénérer les captures de la dune (décollage, vol sur la crête à 20, 40 et 60 s) :

```bash
tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V15Captures.Run -captureDir docs/captures/jeu
```

Les images `docs/captures/jeu/v15_soaring_1` à `_5` doivent apparaître.

### ✏️ Exercice

Dans `WeatherPreset.cs`, dans `SoaringPreset()`, passe `RidgeDecayM` de 260 à 180 m. Relance `SoaringTests`. Le gain de la Niko Bio S sur 3 minutes diminue-t-il ? Pourquoi une portance qui s'arrête plus bas profite-t-elle moins au vol de pente ?

---

## g. Audio : vario, vent, pas

### 🧠 Explication

Tout le son est **procédural** : aucun fichier audio externe (`docs/CREDITS.md`). La loi du vario est pure (`Sim/Audio/VarioLaw.cs`), testée hors Unity ; la restitution temps réel est dans `Game/Audio/` (`ProceduralTone`, `Synth`, `SoundBank`).

**Vario** (les valeurs proviennent des notices Flytec, décrites dans `docs/recherche/audio.md`) :

| Paramètre | Valeur | Rôle |
|---|---|---|
| Lissage | 0,4 s | filtre du premier ordre, exact quel que soit le pas d'image |
| Début / fin des bips | +0,15 m/s / +0,10 m/s | hystérésis : pas de va-et-vient au seuil |
| Hauteur | 700 Hz + 120 Hz par m/s, plafonnée vers 1 500 Hz (6,67 m/s) | 1 300 Hz à 5 m/s |
| Intervalle entre bips | 1,0 s − 0,14 s par m/s, minimum 0,22 s | plus serré en montée |
| Durée d'un bip | 0,20 s − 0,02 s par m/s, minimum 0,08 s | durée et silence diminuent ensemble |
| Tonalité de chute | seuil −2,5 m/s (réglable de −4 à −1,5) | 360 Hz au seuil, −20 Hz par m/s de plus, bornée à 300-380 Hz |

Valeurs mesurées sur le banc : à +1 m/s, 11 bips en 10 s à 817 Hz ; à +3 m/s, 17 bips à 1 059 Hz ; à −3 m/s, une tonalité continue à 350 Hz.

**Vent** (`WindLaw.cs`) : volume et brillance selon la vitesse air (silence à 2 m/s, pleine force à 16 m/s), flottement de la toile au-dessus de 9 m/s, claquements quand la voile se replie. **Pas** : herbe, gravier, neige, et **roche** au-delà de 30° de pente.

**Réglages** (menu Réglages, sauvegardés) : volume général (100 %), variomètre (80 %), ambiance (100 %). Silence pendant les menus et les pauses.

### 🛠️ Pratique

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~VarioAudioTests"
```

Le banc de ces tests écrit trois fichiers `.wav` dans le dossier temporaire et mesure la cadence et la hauteur sur le signal. Tu peux les écouter pour juger le réglage.

### ✏️ Exercice

Dans `VarioLaw.cs`, passe `BeepOnMs` de 0,15 à 0,20 m/s. Relance `VarioAudioTests`. Quel test échoue ? Pourquoi le seuil de début des bips et celui de fin doivent-ils rester séparés (hystérésis) ?

---

## h. Tests et captures

### 🧠 Explication

Trois suites C# testent la simulation hors Unity, plus les tests Unity en éditeur :

- `sim-tests/` : posé, crash, sol, soaring, gammes, audio ;
- `sim-tests-flight/` : physique du vol (critères du § 12 de `physique-reference.md`) ;
- `sim-tests-missions/` : missions et école (jalon 6).

Un critère non atteint est marqué `[Ignore]` avec la mesure, au lieu d'être affaibli. Les tests ignorés ne sont donc pas des oublis : ce sont des écarts documentés.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj
dotnet test sim-tests-flight/FlightTests.csproj
dotnet test sim-tests-missions/SimTestsMissions.csproj
```

Chaque suite doit se terminer par `Réussi!` et `échec : 0`. Les tests ignorés sont comptés à part.

Les captures se font dans l'éditeur Unity (menus `Ch'Mickair ▸ …`) ou en ligne de commande avec `tools/unity_batch.sh`. Les images produites sont dans `docs/captures/jeu/v15_*.png`.

### ✏️ Exercice

Lance `dotnet test sim-tests-flight/FlightTests.csproj`. Compte les tests ignorés. Ouvre `docs/recherche/physique-reference.md` § 15.18.4 et retrouve deux d'entre eux : leur mesure est-elle la même que celle du tableau ?

---

## Limites connues

- **Posé** : le toucher reste à 1,7 m/s de vertical, au lieu de moins de 1 m/s demandé. Le posé avec vent de 12 m/s traîne encore le pilote à 9,4 m/s.
- **Affaissement de la voile** : 5,6 à 6,0 s, au lieu de 2 à 4 s. Les tests correspondants sont `[Ignore]`.
- **Décollage** : sur plat, l'envol réussit dès 6,25 m/s de vent de face (seuil mesuré 6,2 m/s, § 15.17). Le jeu le signale à partir de 7 m/s (`LaunchSite.FlatWindMs`, message `LAUNCH_FLAT`) : marge de 0,8 m/s.
- **Soaring** : le sentier d'accès traverse la dune. Le texte du joueur (20 km/h) et le préréglage (22 km/h) diffèrent.
- **Gammes** : les vitesses et finesses des voltigeurs et des parakites sont des estimations ; la fiche de la Dune est incohérente sur l'allongement.
- **Audio** : niveaux et flottement n'ont pas été écoutés en jeu. Le seuil de la tonalité de chute n'a pas de curseur dans le menu.
- **Corps** : la vue gauche et droite n'est pas encore retirée du cycle de la touche V.
- **Suite missions** : au moment de la rédaction, `sim-tests-missions` contient des tests de compétition en cours d'écriture (`CompetitionTests.cs`) qui échouent ; les tests de l'école et des missions de ce jalon passent. Ne pas en déduire un problème de la v15.
