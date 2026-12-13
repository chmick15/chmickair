# Jalon 6 — Missions et école

> **Objectif du jalon.** Jusqu'ici, le joueur vole comme il veut, sans but. Ce jalon ajoute deux modes de jeu : l'**école**, douze leçons guidées dans l'ordre (pré-vol, gonflage, décollage, virages, sellette, oreilles, thermique, premier grand vol, approche, brevet de pilote, fermetures), et les **missions** (atteindre une distance, passer des balises dans l'ordre, poser la voile au centre d'une cible, gagner de l'altitude dans une thermique). Une leçon réussie donne une **licence** (« Décollage », « Cross », « SIV ») ; les licences ouvrent les missions. Le tout est écrit comme un **cadre réutilisable** : une tâche de vol lit le parapente à chaque pas de simulation, qu'il soit piloté par le joueur ou, plus tard, par une IA de compétition.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts et le code.
> - 🛠️ **Pratique** : ce que tu tapes dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.
>
> Les extraits de code viennent du dépôt, avec le chemin du fichier. Quand un extrait est raccourci, c'est signalé par `…`.

**Prérequis :** avoir suivi [jalon-R-refonte-unity.md](jalon-R-refonte-unity.md). Les suites `sim-tests` et `sim-tests-missions` doivent se terminer par `Réussi! … échec : 0`.

**Carte du dépôt (ajouts du Jalon 6) :**

```
Chmickair/
├── sim-tests-missions/                    NOUVEAU : tests des missions et de l'école (hors Unity)
│   ├── MissionTests.cs                    balises, distance, gain, posé, catalogue, progression
│   ├── LessonScenarioTests.cs             neuf leçons jouées par un pilote scripté
│   └── ScenarioAir.cs                     air de test : vent et colonne ascendante
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Missions/              LOGIQUE PURE (pas de UnityEngine)
    │   ├── FlightTask.cs                  IFlightTask, TaskRules, Hold (condition tenue)
    │   ├── Tasks.cs                       GateCourse, GatesTask, DistanceTask, GainTask, PrecisionTask
    │   ├── Lessons.cs                     LessonTask, LessonStep, LessonDef, LessonCatalog (9 leçons)
    │   ├── MissionCatalog.cs              MissionDef, les 10 missions, construction depuis la région
    │   └── MissionProgress.cs             licences, leçons, meilleurs scores (dans progress.json)
    ├── Scripts/Game/Missions/             AFFICHAGE ET JEU (UnityEngine)
    │   ├── MissionController.cs           démarrage, météo imposée, résultat, pièces ; MissionText
    │   ├── MissionHud.cs                  panneau de mission, panneau d'étapes, bannière de résultat
    │   ├── MissionScene.cs                balises cylindriques, cible, repères de carte
    │   └── MissionsMenu.cs                onglet « Défis › Missions » du menu principal
    ├── Scripts/Game/World/ValleyBootstrap.cs   branchements (pas de tâche sans vol, météo imposée)
    ├── Scripts/Game/UI/MainMenu.cs             sixième onglet
    ├── Editor/Captures/MissionCaptures.cs      banc de captures du jalon
    └── StreamingAssets/i18n/strings.csv        clés MS_*, LS_*, LIC_* (FR, EN, ES)
```

---

## a. Une tâche de vol : un cadre commun

### 🧠 Explication

Une mission et une leçon font la même chose : **regarder le vol, dire si l'objectif est atteint ou manqué**. Elles implémentent donc la même interface, `IFlightTask`, avec quatre membres : son état (`Running`, `Succeeded`, `Failed`), la clé de texte de la consigne courante, la raison d'un échec, un avancement de 0 à 1 pour la barre, et une méthode `Update(Paraglider pg, float dt)` appelée à chaque pas de simulation (120 Hz).

```csharp
// unity/ChMickair/Assets/Scripts/Sim/Missions/FlightTask.cs
public interface IFlightTask
{
    TaskStatus Status { get; }
    string ObjectiveKey { get; }     // clé Loc de la consigne (vide quand c'est fini)
    string FailKey { get; }          // raison de l'échec
    float Progress { get; }          // 0..1
    void Update(Paraglider pg, float dt);
}
```

Trois règles simplifient l'écriture des tâches. `TaskRules.Ended(pg)` est vrai dès que la voile est posée, tombée, dans un arbre ou abandonnée. `Hold` vérifie qu'une condition reste vraie pendant un temps donné (« vole 10 s stable ») et repart de zéro dès qu'elle cesse. Enfin `TaskRules.WrapDeg` ramène un écart de cap dans (−180°, 180°], pour cumuler un virage sans se tromper au passage du nord.

La tâche **lit** la simulation. Elle ne modifie le parapente que dans un cas : une leçon de fermeture provoque la fermeture à l'entrée de son étape, comme un moniteur. Tout le reste reste dans `Paraglider`, qui n'a pas changé.

Le cadre est pur C# (`System.Numerics`, sans `UnityEngine`) : il se teste hors Unity, comme le reste de `Sim/`.

### 🛠️ Pratique

Ouvre `unity/ChMickair/Assets/Scripts/Sim/Missions/FlightTask.cs` et repère les quatre membres de `IFlightTask`. Compare avec `Tasks.cs` : chaque classe répond `Succeeded` ou `Failed` et renseigne `FailKey`.

### ✏️ Exercice

Ajoute une tâche `ConstantTask` qui réussit au bout de 30 s de vol sans frein (`Hold` sur `TaskRules.Flying(pg) && pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f`). Écris un test dans `sim-tests-missions/MissionTests.cs` qui la lance sur un air calme et vérifie `Succeeded`.

---

## b. Les quatre types de mission

### 🧠 Explication

**Distance** (`DistanceTask`) : atteindre X mètres **à vol d'oiseau** du point de décollage, en vol. La distance est mesurée horizontalement entre le pilote et le décollage, et seule la plus grande distance atteinte compte. Si la voile se pose avant, la mission échoue.

**Balises** (`GatesTask`, `GateCourse`) : passer des **cylindres** verticaux, dans l'ordre, comme en compétition. Chaque balise a un centre (x, z) et un rayon (400 m dans les missions du jeu). Une seule balise compte à la fois, la suivante : une balise franchie avant son tour ne vaut rien.

```csharp
// Sim/Missions/Tasks.cs
public bool Update(float x, float z)
{
    if (Completed) return false;
    var g = _gates[Passed];
    if (TaskRules.Horizontal(x, z, g.X, g.Z) > g.RadiusM) return false;
    Passed++;
    return true;
}
```

Le score d'un parcours de balises est le **temps** de vol depuis le premier vol : plus il est bas, mieux c'est. Les autres missions ont un score « plus haut = mieux ».

**Posé de précision** (`PrecisionTask`) : la voile posée (état `Landed`) à moins de 35 m de la cible est une réussite. Les points valent 100 au centre et tombent à 0 à 50 m (`PrecisionTask.Points`). Un posé plus loin est un échec, une chute aussi.

**Gain d'altitude** (`GainTask`) : cumuler X mètres de montée **pendant que le vario est positif**. Une descente ne compte pas : on ne gagne que dans l'air qui monte.

Chaque mission a une **récompense** en pièces, versée à la première réussite seulement (`MissionProgress.Record`), pour qu'on ne fasse pas fortune en répétant la même mission. Depuis la v17, pendant une mission ou une compétition, les pièces de vol (distance, gain en ascendance, posé précis) ne tombent plus (`RegionRewards.Suspended`) : voir « Mise à jour v17 ».

### 🛠️ Pratique

Lance les tests de logique pure :

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test
```

Tu dois voir `Réussi! - échec : 0, réussite : 27`. Les tests `GateCountsOnlyTheNextGateInOrder` et `PrecisionScoreFallsFromHundredAtTheCentreToZeroAtFiftyMetres` montrent les deux règles les plus délicates.

### ✏️ Exercice

Passe le rayon des balises de 400 m à 150 m dans `MissionCatalog.GateRadiusM`. Relance les tests : `GatesTaskTimesTheCourseFromTakeOff` doit toujours réussir (la balise est au départ). Explique pourquoi une balise trop petite rend la mission plus difficile à réussir, et quelle taille tu choisirais pour un parcours de 5 km.

---

## c. Les missions sur la vraie région

### 🧠 Explication

Les missions ne contiennent **aucune coordonnée écrite à la main**. `MissionDef` ne donne que des identifiants de lieux (`deco_alpages`, `atterro_saint_aile`, `pic_cumulus`…) lus dans `region.json`. `MissionCatalog.Build(def, region)` transforme ces identifiants en positions au moment de lancer la mission.

Pourquoi ce choix ? Si le générateur de région déplace un décollage, les missions suivent. Et les tests vérifient la cohérence : `EveryMissionPointExistsInTheRegionWithTheRightType` contrôle que chaque décollage est bien de type `takeoff` et chaque posé de type `landing`, et que la distance demandée sort bien de la carte pour aucune mission.

Les dix missions :

| Mission | Type | Départ | Cible | Licence | Pièces |
|---|---|---|---|---|---|
| Trois kilomètres depuis les Alpages | distance 3 km | Alpages | — | Décollage | 5 |
| Posé de précision à Saint-Aile | posé | Alpages | Saint-Aile | Décollage | 8 |
| Posé de précision au Lac | posé | Brise | Lac | Décollage | 8 |
| Six kilomètres du Cumulus | distance 6 km | Cumulus | — | Cross | 12 |
| Balises du Cumulus | balises | Cumulus | Atterrissage de Saint-Aile, Saint-Aile | Cross | 15 |
| Balises des Alpages | balises | Alpages | Saint-Aile, Atterrissage de Saint-Aile | Cross | 15 |
| 200 m dans le Cumulus | gain | Cumulus | — | Cross | 12 |
| 150 m dans la Brise | gain | Brise | — | Cross | 10 |
| Huit kilomètres du Venturi | distance 8 km | Venturi | — | SIV | 20 |
| Balises de la Brise | balises | Brise | Atterrissage du Lac, Port-Thermique | SIV | 25 |

Chaque mission impose un **préréglage de météo** existant (`WeatherPreset`, par exemple `cross_day` pour les thermiques, `valley_breeze` pour la brise de vallée). La météo est figée pendant la mission et reste reproductible, grâce à une graine fixe.

### 🛠️ Pratique

Dans `sim-tests-missions`, le test `MissionTargetsAreInsideTheMapAndReachable` vérifie que la distance demandée est atteignable depuis le décollage. Ouvre `MissionCatalog.cs` et trouve la mission `dist_venturi_8` : quel décollage, quelle distance, quelle licence ?

### ✏️ Exercice

Ajoute une onzième mission, « Posé au Lac depuis les Alpages », sur le modèle de `precision_port`, avec le décollage des Alpages. Vérifie que le test `EveryMissionPointExistsInTheRegionWithTheRightType` passe.

---

## d. Les leçons : étapes, conditions vérifiées par la simulation

### 🧠 Explication

Une leçon est une suite d'**étapes**. Chaque étape a une consigne (une clé de texte avec les touches réelles, par exemple « Frein gauche {k:a} »), et une **condition de réussite** : une fonction qui reçoit le parapente et le pas de temps, et renvoie vrai quand l'étape est faite. Quand toutes les étapes sont faites, la leçon est réussie. Une étape fatale (écrasement, arbre, posé avant la fin) la fait échouer, avec sa raison.

```csharp
// Sim/Missions/Lessons.cs : virage de 90° au frein gauche
steps.Add(TurnStep("LS_VIRAGES_LEFT", -1, 90f, false));

static LessonStep TurnStep(string key, int side, float deg, bool shift)
{
    float prev = 0f, acc = 0f;
    ...
    Done = (pg, dt) =>
    {
        float d = TaskRules.WrapDeg(pg.HeadingDeg - prev);
        prev = pg.HeadingDeg;
        bool ok = shift ? (pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.WeightShift * side > 0.5f)
                        : (side < 0 ? pg.BrakeLeft : pg.BrakeRight) > 0.15f;
        if (ok && d * side > 0f) acc += Math.Abs(d);
        return acc >= deg;
    },
}
```

Les douze leçons, dans l'ordre (chaque leçon exige la précédente réussie, sauf indication) — cursus v17 :

1. **Pré-vol et vent** : étaler la voile, la tenir face au vent (± 30°) pendant 2 s. Au sol, sur la pente-école.
2. **Gonflage et temporisation** : gonfler la voile au-dessus de la tête, dos au vent, la retenir 4 s. Le retournement sous la voile n'est pas modélisé : au sol, tourner la voile fait décoller le pilote.
3. **Décollage** : courir jusqu'à 5 m, puis voler 10 s droit et stable.
4. **Virages aux freins** : 90° à gauche, puis 90° à droite.
5. **Virages à la sellette** : 40° à gauche, puis 40° à droite, sans frein.
6. **Oreilles et accélérateur** : tenir les oreilles 3 s, puis l'accélérateur 3 s.
7. **Thermique** : vario positif pendant 3 s, puis 30 m de gain (Alpages, préréglage thermique).
8. **Premier grand vol** : décollage de la pente-école, vol stable 20 s vers l'atterrissage du Soaring, puis posé debout à **moins de 30 m** du repère. Accorde le **Brevet initial** (licence « décollage »).
9. **Approche et posé** : descendre sous 15 m, arrondir et se poser debout.
10. **Brevet de pilote (examen)** : décollage des Alpages, **150 m** de gain en thermique, puis posé debout à **moins de 25 m** du repère de Saint-Aile. Prérequis : virages, sellette, thermique, approche, et **3 vols** (compteur de la progression). Accorde le **Brevet de pilote** (licence « cross »).
11. **Fermeture asymétrique** : une fermeture à gauche est provoquée, on contre-braque, la voile se rouvre, on vole droit 5 s.
12. **Fermeture frontale** : une fermeture devant, on ne freine pas, la voile se rouvre, on vole droit 5 s. Accorde la **Qualification SIV** (licence « siv »).

Les fermetures sont **provoquées par la leçon** à l'entrée de son étape, avec `ProvokeCollapse` ou `ProvokeFrontalCollapse`. Elles se rouvrent seules si les commandes ne bougent pas. Comme elles exigent que les incidents soient activés, la leçon les **active le temps de l'étape** et rétablit le réglage du joueur à la fin (`MissionController`).

Les conditions sont **vérifiées sur la simulation**, pas sur un temps écoulé : le cap réellement tourné, la sellette réellement penchée, la fermeture réellement vue puis rouverte.

### 🛠️ Pratique

Le fichier `sim-tests-missions/LessonScenarioTests.cs` joue les neuf leçons. Un pilote scripté passe les commandes que ferait le clavier (frein, sellette, oreilles, accélérateur) et la leçon doit se terminer par `Succeeded`. Lance :

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --logger "console;verbosity=detailed" --filter "FullyQualifiedName~LessonScenario"
```

Chaque leçon écrit son déroulé : l'étape courante, l'état du parapente, les freins, la sellette, le vario.

### ✏️ Exercice

Durcis la leçon des virages : passe le seuil de la leçon 3 de 90° à 120°, relance les tests de scénario, puis note le temps de réussite. Dans `TurnsWithBrakesAreMadeBothWays`, le pilote tient le frein à 50 % : vérifie qu'il réussit encore. Explique pourquoi un seuil trop haut peut rendre la leçon impossible à réussir sans décrocher.

---

## e. Progression : licences, leçons et meilleurs scores

### 🧠 Explication

La progression est rangée dans `Inventory.Flags`, le dictionnaire libre que la sauvegarde `progress.json` écrit déjà. Aucune nouvelle sauvegarde n'est nécessaire : `MissionProgress` lit et écrit une entrée `missions`, avec des sous-entrées `lessons`, `licences`, `done`, `best`, `tries` et `paid`.

```csharp
// Sim/Missions/MissionProgress.cs
public void Record(MissionDef m, bool success, double score, out bool firstPay)
{
    firstPay = false;
    _tries[m.Id] = (double)(Tries(m.Id) + 1);
    if (!success) return;
    _done[m.Id] = true;
    if (Better(m.LowerIsBetter, score, Best(m.Id))) _best[m.Id] = score;
    if (!_paid.ContainsKey(m.Id)) { _paid[m.Id] = true; firstPay = true; }
}
```

Les règles de déblocage sont simples : une leçon est ouverte si c'est la première ou si la précédente est réussie ; une mission est ouverte si sa licence est acquise. Le meilleur score garde le plus bas temps pour les balises, le plus haut sinon.

Comme les autres données du joueur, la progression survit au redémarrage : `ProgressSurvivesASaveAndLoad` écrit le dictionnaire avec `JsonWriter`, le relit avec `MiniJson` et retrouve les mêmes réussites.

### 🛠️ Pratique

Dans le test `ProgressSurvivesASaveAndLoad`, repère l'appel à `JsonWriter.Write`. Le fichier `progress.json` du joueur contient donc un bloc `missions` lisible à la main, à côté des pièces et des voiles.

### ✏️ Exercice

Ajoute une licence « Vario » accordée par la leçon 6 (thermique) et une mission qui la demande. Écris un test qui vérifie qu'elle est verrouillée avant la leçon, puis ouverte après `GrantLicence`.

---

## f. Le jeu : départ à pied, météo imposée, résultat

### 🧠 Explication

`MissionController` relie la logique au jeu. Lancer une mission ou une leçon suit toujours la même séquence :

1. la tâche précédente est arrêtée (sans message) ;
2. la tâche est construite depuis le catalogue ;
3. la météo du préréglage est **imposée** : `ValleyBootstrap.SetWeatherOverride` remplace la météo des réglages, et `ClearWeatherOverride` la rétablit à la fin ;
4. le joueur est **déposé à pied** au décollage (`TeleportTo`), ou, pour le posé de la leçon 7, en vol à 60 m au-dessus du terrain (`StartFlightForBench`).

Pendant la tâche, `ValleyBootstrap.OnTick` appelle `Missions.OnFlightStep` à chaque pas de vol. Quand la tâche se termine, `Settle` enregistre le résultat : meilleur score, pièces (une seule fois), licence, message. Ranger la voile (retour à pied) abandonne une tâche encore en cours.

Le résultat reste affiché jusqu'au rangement de la voile. Les pièces passent par le même compteur que les autres récompenses de vol (`PlayerInventory.Shared.Add("coin", …)`).

### 🛠️ Pratique

Dans `ValleyBootstrap.cs`, cherche `Missions` : tu trouveras le contrôleur créé dans `EnsureInit`, l'appel dans `OnTick`, le retour à pied (`OnPacked`) et la météo imposée. Lance une mission depuis le menu, pose-toi, et vérifie que la météo reprend celle des réglages après l'arrêt.

### ✏️ Exercice

Fais payer une mission **à chaque réussite** au lieu d'une seule fois, à moitié prix. Modifie `Settle` et explique l'effet sur l'économie du jeu (un joueur pourrait-il gagner des pièces en répétant la même mission ?).

---

## g. Affichage : menu, panneaux, balises 3D et carte

### 🧠 Explication

**L'onglet « Défis › Missions »** (`MissionsMenu`) est le sixième onglet du menu principal. À gauche, la liste de l'école puis des missions, chacune avec son état (réussie, à faire, verrouillée). À droite, la fiche : consigne, départ, météo, licence, récompense, meilleur score, essais, et le bouton **Commencer**. On ne commence qu'à pied ; **Arrêter** stoppe la tâche en cours.

**Le panneau de mission** (`MissionHud`) affiche le nom, l'objectif, la valeur (« Balise 2 sur 3 », « Distance : 2,4 / 3,0 km ») et une barre. **Le panneau de leçon** affiche la consigne courante en grand, avec les touches réelles, et une barre par étape : vert pour faite, doré pour en cours, gris pour à venir. Les deux panneaux se placent à droite à pied et à gauche en vol, parce que les instruments du vol occupent la droite de l'écran.

**Les balises en 3D** (`MissionScene`) sont des cylindres translucides, de la hauteur de 320 m et du rayon de la balise. La balise suivante est cyan, les franchies sont vert pâle. Le posé de précision affiche un disque doré de 35 m sur la cible. Les repères de la carte et du GPS sont numérotés.

Tous les textes passent par `Loc` (`strings.csv`, FR, EN, ES). Les nombres utilisent la virgule en français (`MissionText.F`).

### 🛠️ Pratique

Ouvre `docs/captures/missions/` : les dix images du jalon, produites par le banc (voir la section h). `missions_menu_ecole.png` montre l'onglet ; `missions_balises_vol.png` montre le cylindre cyan de la première balise ; `missions_lecon_virages.png` montre la consigne d'une leçon en vol.

### ✏️ Exercice

Change la couleur de la balise suivante (`GateNext` dans `MissionScene.cs`) pour un orange franc. Relance le banc de captures et compare `missions_balises_vol.png` avant et après.

---

## h. Tests et captures

### 🧠 Explication

Trois niveaux de vérification :

- **La logique pure** (`sim-tests-missions/MissionTests.cs`) : l'ordre des balises, le rayon, le score du posé, le gain en ascendance, la progression, la sauvegarde JSON, et le catalogue contre la vraie région.
- **Les leçons jouées** (`LessonScenarioTests.cs`) : un pilote scripté joue chacune des neuf leçons dans le modèle de vol réel. Une leçon ne peut passer que si la simulation confirme la condition. Ces tests ont trouvé deux défauts réels pendant la mise au point : la leçon de gonflage devait se tenir **au sol** (sinon le pilote décollait), et le pilote devait continuer à courir jusqu'à 5 m (sinon la voile décrochait).
- **Les captures** (`Editor/Captures/MissionCaptures.cs`) : une exécution avec GPU produit dix images. Elles ont montré trois défauts d'affichage (panneau de mission sous le vario, indice de l'onglet trop long, bannière de résultat qui recouvre le panneau de leçon) corrigés ensuite.

### 🛠️ Pratique

```bash
# 1. Logique et leçons (hors Unity)
cd sim-tests-missions && /usr/local/share/dotnet/dotnet test

# 2. Compilation Unity (sans fenêtre)
cd ~/Documents/Chmickair && tools/unity_batch.sh --nographics

# 3. Captures (avec GPU, sans --nographics)
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MissionCaptures.Run \
    -captureDir "$PWD/unity/ChMickair/Captures/missions"
```

Le journal Unity est affiché à la fin ; un `error CS` signale une erreur de compilation.

### ✏️ Exercice

Ajoute une capture de la leçon 8 (fermeture asymétrique) au moment où la fermeture est provoquée : ouvre la leçon, passe à l'étape 3 avec `Frames(boot, …)`, puis appelle `Shot`. Vérifie que la consigne « Fermeture à gauche » s'affiche.

---

## Mise à jour v17 : accueil, moniteur, cursus et faisabilité

### 🧠 Explication

**Accueil au premier lancement** (aucune sauvegarde, `PlayerInventory.FirstLaunch`) : message qui invite à voir Julien à l'école, repère GPS et carte posés sur le moniteur, météo calme (préréglage `calm`, mémorisé ensuite). La proposition initiale est la leçon 1 (`School.FirstOffer`), posée par `MissionProgress` quand la sauvegarde n'a pas de version.

**Moniteur seulement à l'école** : il ne vient proposer la suite que lorsqu'on est à pied et à portée de sa voix (`School.ComesToSuggest`). Dans l'onglet Défis › Missions, les leçons restent listées ; « Commencer » ne lance pas la leçon, il pose le repère sur l'école et affiche « Julien t'attend à l'école » (`MissionController.SendToSchool`).

**Proposition conservée** (point 1.8) : lancer une leçon n'efface plus la proposition. Abandonnée, elle reste ; elle n'est remplacée qu'à la fin de la leçon.

**Faisabilité des missions** (`Sim/Missions/MissionFeasibility.cs`) : sur le relief réel, la finesse requise (distance / perte d'altitude utile, marge de 50 m) est comparée à celle de la voile de départ (9,2). Sans ascendance : finesse requise ≤ voile et aucune montée. Avec thermiques : finesse ≤ 1,3 × voile et montée ≤ 300 m. Trois balises ont été corrigées : celles du Cumulus ne passent plus par le Pic (3 090 m, plus haut que le décollage), celles des Alpages ne vont plus au Mont Venturi (2 805 m), celles de la Brise ne vont plus à la Dent de la Brise (2 360 m). Le vent n'est pas pris en compte : c'est une estimation.

**Repères** : une mission de distance trace un cercle de points autour du décollage (carte et GPS, « Cercle de 3 km autour du décollage ») ; une mission de gain affiche l'altitude cible (décollage + gain).

**[Remplacé au chantier 11, 2026-12-13 : la paie en vol 5 km / 150 m est devenue les paliers du bilan de vol, plafond 30 pièces ; seul le bonus de posé précis reste — voir `recompenses-vol-libre.md` § 6.]** **Récompenses (règles v17)** : les pièces de vol suivent `FlightRewardMeter` : une pièce par 5 km parcourus, une pièce par 150 m de gain au-dessus du record du vol (on ne repaye pas une ascendance déjà payée), plafond de 20 pièces par vol, et un bonus de posé précis de 5 pièces à moins de 10 m du centre d'un terrain officiel, une seule fois par terrain. Pendant une mission ou une compétition, `RegionRewards` ne verse plus ces pièces : la mission paie sa propre récompense, une seule fois. La leçon d'examen et les leçons ne paient pas non plus les pièces de vol.

**Diplômes** : Brevet initial (leçon 8), Brevet de pilote (examen, leçon 10), Qualification SIV (leçon 12). Le diplôme requis par la Précision (`decollage`) inclut un posé. Les sauvegardes v16 gardent leurs leçons et leurs diplômes avec leur date ; un brevet de pilote déjà obtenu compte 3 vols.

### 🛠️ Pratique

```bash
cd sim-tests-missions && /usr/local/share/dotnet/dotnet test --logger "console;verbosity=detailed" --filter "FullyQualifiedName~MissionFeasibility"
```

Chaque mission affiche sa finesse requise, sa montée et sa hauteur d'arrivée. Captures : `docs/captures/missions/v17_*.png` (accueil, carte et repère, offre initiale du moniteur, liste des leçons, cercle de distance). Captures de l'accueil, de l'offre initiale, de la liste et du cercle : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.SchoolCaptures.RunV17`.

### ✏️ Exercice

Remets les anciennes balises des Alpages (`saint_aile`, `mont_venturi`) dans `MissionCatalog.cs`, puis relance `MissionFeasibilityTests`. Que disent la montée et l'arrivée ? Cherche une autre balise qui rende la mission faisable sans préréglage thermique.

## Mise à jour v18 : pièces dès l'école, objectifs visibles, manette

### 🧠 Explication
- **Pièces dès l'école** : chaque leçon paie 2 ou 3 pièces à sa **première** réussite ; chaque brevet ajoute son bonus **une seule fois** : brevet initial +10 (premier vol), brevet de pilote +20 (examen), qualification SIV +30 (`School.PassReward`, `MissionProgress.PassLesson`, `GrantLicence`). Le son de pièce ne joue que si des pièces sont gagnées. Le cursus complet rapporte 90 pièces.
- **Un vol compte au posé** : tout vol qui se termine par un posé (voile posée, `Paraglider.State.Landed`) compte une fois : libre, leçon, mission ou compétition. Une chute, un arbre ou un abandon ne comptent pas. Avant v18, seuls les vols de leçon et de mission comptaient, et les vols libres ne comptaient pas.
- **Verrou explicite** (`School.BlockOf`) : l'ordre de vérification est la leçon précédente, puis les leçons exigées, puis les vols. La fiche affiche la vraie condition manquante : « Réussis d'abord la leçon N : … » ou « Brevet : 3 vols (2/3) ».
- **Boutique** : sous un article non possédé trop cher, « Il te manque N pièces » (`ShopWindow`).
- **Onglet Missions** : une ligne « Prochain objectif » (la première leçon non réussie, avec ce qui la bloque ; à défaut, la première mission ouverte et à faire) et une ligne « Pour gagner des pièces : … » (leçons et brevets, missions, compétitions).
- **Manette** : Select seul ouvre la carte (M) ; Select + croix ← / → / ↓ / ↑ = GPS (N), bulletin (T), sac (I), interface (H) ; Select + Y / X = avance rapide compétition (F / G) ; Select + LB / RB = fermetures (X / C). Tenir Select rend muettes les actions voisines (oreilles, accélérateur, décollage, menu Au sol). Les aides affichent les libellés manette quand la manette est le dernier périphérique utilisé (jetons `{k:x}` pour les commandes, `{p:x}` pour les lettres écrites en majuscule).

### 🛠️ Pratique
- Tests : `sim-tests-missions/SchoolRewardTests.cs` (récompense une fois, bonus de brevet, verrou avec progression).
- Captures : `docs/captures/missions/v18_lecon_verrouillee.png` (brevet verrouillé, 2/3 vols) et `v18_onglet_missions_objectif.png` (prochain objectif et idées de pièces). Commande : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MissionCaptures.RunV18 -captureDir <dossier absolu>` (avec GPU).

### ✏️ Exercice
Additionne les pièces de l'école (12 leçons, 3 brevets) : 2 × 6 pour les six premières, 3 pour la thermique, 3 + 10 pour le premier vol, 3 pour l'approche, 3 + 20 pour le brevet de pilote, 3 pour l'asymétrique, 3 + 30 pour la fermeture frontale. Réponse : **90 pièces**.

Limites v18 : une leçon déjà réussie avant v18 ne paie pas rétroactivement ; l'examen compte ses vols comme les autres (trois vols au total, y compris les vols libres posés).

## Mise à jour v28 : cinq leçons de pilotage après le triangle

L'école compte désormais **vingt-trois leçons** (index 0 à 22). Les leçons 19 à 23 sont des leçons de pilotage, ajoutées après le triangle (leçon 18) et débloquées dans l'ordre comme les autres. Chacune rapporte 4 ou 5 pièces à la première réussite, sans brevet. Leur objectif est mesuré par la simulation, comme les précédentes.

19. **Descente rapide** (`descente`) : départ en vol, 180 m au-dessus du posé du Soaring, air calme. Oreilles tenues 3 s jusqu'à plus de 2 m/s de chute, oreilles relâchées 1 s, spirale engagée (360°, frein droit 30 % au moins, sous 40 m : échec « trop bas »), puis sortie propre (vol droit et stable 4 s au-dessus de 40 m). Les oreilles et le frein ensemble décrochent la voile : la leçon l'apprend en séparant les deux.
20. **Centrage du thermique** (`centrage`) : même décollage et même heure que la leçon 7 (Alpages, 14 h, préréglage « cross_day »). Repérer l'ascendance (vario > 0,5 m/s pendant 3 s), un tour complet au frein franc, puis 25 m de gain dans l'ascendance.
21. **Passage de la manche** (`manche`) : depuis la Crête du Soaring, passer à **moins de 60 m** de la manche à air du Soaring **et sous 40 m du sol**. Les oreilles servent à arriver bas. Le posé ne compte pas : la leçon finit au passage, et un posé avant échoue (« trop loin »).
22. **Vent fort : tenir sur place** (`vent`) : depuis la Crête, préréglage « post_frontal » (vent de nord-ouest, turbulent). Rester à moins de 150 m du décollage pendant 30 s, sans décrocher ni fermer la voile, en freinant face au vent.
23. **Plouf du matin** (`plouf`) : depuis le décollage des Alpages, préréglage « blue_morning ». Accélérateur enfoncé 3 s pour traverser l'air qui descend, puis 1,5 km à vol d'oiseau sans passer sous 30 m du sol une fois monté au-dessus (échec « trop bas »).

**Faisabilité (mesurée sur le relief réel).** La finesse requise est vérifiée par `MissionFeasibility` (`LessonReachTests`) : la manche (balise, 5,6 contre 8,2 pour la voile), le plouf (1,5 km, 3,3 contre 8,2 depuis les Alpages). Le plouf depuis la pente-école des Prés a une finesse requise de 19,6 : infaisable, d'où le décollage des Alpages. Le centrage est un gain d'altitude : il est couvert par `LessonLiftTests` (4 leçons de gain, et non plus 3). Le vent fort ne tient pas dans une estimation de finesse : sur place, il est vérifié par la simulation seule.

**Pourquoi pas de posé de précision (« top landing ») ?** Une première version (posé à 10 m de la manche, depuis la Crête) a été retirée : depuis la Crête, il faut perdre 106 m sur 315 m, soit une pente de 0,34. Les oreilles donnent 0,29 (finesse 3,5), et la spirale sans oreilles ne descend qu'à 1,3 m/s. Un pilote guidé ne tient pas les 10 m, et le joueur non plus sans vent parfait. La leçon « manche » reprend ce travail d'approche, sans le posé précis.

**Tests.** `V28LessonTests` (numéros, récompenses, hauteurs, rayons, pas de brevet), `LessonScenarioTests` (cinq pilotes scriptés : descente réussie et échec sous 40 m, centrage, manche, vent, plouf), `LessonReachTests` / `LessonLiftTests` (faisabilité et ascendance des leçons de gain), `sim-tests/V28LessonTextTests` (noms, briefs et textes de chaque étape dans fr, en, es ; numéro du nom).

## Mise à jour v30 : parcours de pilotage en trois niveaux

> **Pourquoi.** Le retour client demandait plus de leçons différentes : pilotage basique, normal, avancé. Douze leçons (index 23 à 34) s'ajoutent après la plouf ; les indices des leçons existantes ne bougent pas, donc les sauvegardes restent valides.

### 🧠 Explication

Le cursus reste une chaîne d'index : chaque leçon s'ouvre quand la précédente est réussie, donc un niveau s'ouvre quand le précédent est fini. Le champ `LessonDef.Tier` (`basique`, `normal`, `avance`) sert seulement à regrouper l'écran de l'école (`HikeFlySchool.ShowLessons`) : un titre par niveau devant sa première leçon.

- **Basique** (24 à 27) : vol droit à bras hauts (cap tenu à 10°), virages doux à 90° puis 180° au cap visé (frein 60 % au plus), contrôle de vitesse aux freins (30 à 60 %), approche en U et posé dans une zone de 40 m.
- **Normal** (28 à 31) : un huit autour du posé du Soaring, tangage (accélérateur à fond 2 s, relâché, abattée amortie à 6° près), accélérateur et cap tenu, approche en S et posé à 40 m.
- **Avancé** (32 à 35) : virages engagés à 270° (frein 40 % au moins, échec au-delà de 5 m/s de chute), wing-over léger à la sellette (deux balancements de 45°), fermeture asymétrique simulée avec cap tenu à 15° près, approche courte à moins de 20 m puis posé dans 25 m.

Les vérifications sont celles des autres leçons (étapes, `Fatal`, `Aim`, récompenses en pièces, aucune licence). Pour que `LessonLiftTests` garde son compte de quatre leçons de gain, aucune étape nouvelle ne se termine par `_GAIN` ou `_FIND`.

**Ce qui a été changé en cours de route (à connaître).**
- Le huit ne compte qu'un repère : le posé du Soaring, passé, puis 150 m d'écart, puis retour dans son cylindre. Deux repères ne tiennent pas : la Crête est plus haut que le posé, et revenir dessus demande une remontée que `MissionFeasibility` refuse (finesse requise infinie, 50 m à regagner, même avec thermiques). **Le retour client parle de « deux repères » : à trancher.**
- L'approche en U et l'approche courte partent face à l'opposé du posé : une leçon qui part du point même d'arrivée ne peut pas faire de demi-tour utile (le virage tourne autour du posé à environ 60 m).
- Le posé de l'approche courte est testé à 2 m/s de vent. Au préréglage « post_frontal » (6 m/s), la dérive emporte le pilote de 100 à 300 m : **la leçon 35 n'est pas réussie par un pilote scripté dans ce vent**, à valider en jeu.
- Le tangage est déclenché par le joueur (accélérateur à fond puis relâché) : le modèle n'a pas d'événement « abattée » provoqué. La leçon vérifie le retour au tangage de référence, pas la cause.
- La fermeture asymétrique (leçon 34) recoupe les leçons SIV du modèle (`siv_asym`) : elle est gardée comme pilotage, mais elle doit être dédoublonnée avec les étapes SIV de la suite.

### 🛠️ Pratique

Tests des leçons (dans `sim-tests-missions`) :

```bash
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~V30"
```

Tu dois voir les douze leçons jouées (`LessonScenarioTests`, `V30*`), la structure des niveaux (`V30LessonTests`), puis, dans `sim-tests`, `V30LessonTextTests` (noms numérotés 24. à 35., titres de niveau, textes des étapes en fr, en, es).

À l'école, les trois titres « Pilotage basique », « Pilotage normal », « Pilotage avancé » séparent les leçons, et la leçon suivante reste verrouillée tant que la précédente n'est pas réussie.

### ✏️ Exercice

Passe `HuitOutM` de 150 m à 300 m dans `LessonCatalog` et relance `V30NormalFigureOfEightPassesTheMarkerGoesOutAndComesBack`. Dis si le pilote scripté réussit encore, et explique pourquoi un écart plus grand rend la leçon plus dure à tenir dans une ascendance faible.

## Mise à jour v33 : échec d'une leçon, Recommencer ou Quitter (lot V33-ECOLE-FLUX)

> **Pourquoi.** Retour client : « revérifier la logique pour quand un pilote échoue une leçon : recommencer, ou que le bandeau échec disparaisse ; les étapes pour ranger la voile, la remettre en place ; et le style des textes pour qu'ils rentrent bien dans les éléments ».

### 🧠 Explication

Une leçon, un niveau de stage ou un défi est un **essai**. Sa fin suit maintenant une seule règle, écrite dans `Sim/Missions/AttemptFlow.cs` (logique pure, testée hors Unity) :

1. **Le bandeau de résultat** (centre, haut) apparaît à la fin de l'essai, puis **disparaît toujours** : quand la fenêtre de résultat s'ouvre (jamais l'un sur l'autre), sur Échap ou B, au bout de 8 s au plus (`ResultBanner.AutoHideS`), au départ d'un nouvel essai ou d'un départ ailleurs. Avant, il restait affiché tant que la voile n'était pas pliée, et il revenait après « Plus tard ».
2. **Un échec ouvre une fenêtre** 3 s après (`AttemptFlow.WindowDelayS`, tout de suite après Échap ou B) : la cause, la question « Recommencer … ? », puis deux boutons, **Recommencer** (focus par défaut) et **Quitter**. Pour une leçon, c'est la fenêtre du moniteur (avec son conseil) ; pour un niveau de stage (« Niveau raté ») ou un défi (« Défi raté »), la même fenêtre avec leur titre. Avant, un stage ou un défi raté n'avait qu'un message.
3. **Recommencer** (bouton, Entrée, A, ou touche L / clic du stick gauche) remet le pilote au départ de l'essai : voile dans l'état de départ (au sac, étalée ou en l'air), météo et heure de l'essai, **énergie du premier départ** (`AttemptMemory` : pas de recharge gratuite, pas de fatigue cumulée), étapes, bandeau et repères remis à zéro. Un défi repasse par l'écran de chargement et part d'où que l'on soit (avant, la téléportation était refusée tant que la voile était étalée : le défi ne repartait pas).
4. **Quitter** (bouton, Échap, B, ou fermer la fenêtre) ferme l'essai : plus de bandeau, plus de repères, météo libre. On reste où l'on est, au jeu libre. Pour une leçon, le moniteur garde sa proposition de reprise.
5. **Voile pliée pendant l'essai** : l'essai s'interrompt (« Essai interrompu (voile rangée). L : recommencer ») et L le relance. Un départ ailleurs (autre leçon, stage) l'oublie.

Une fenêtre de résultat restée ouverte d'un essai précédent se ferme quand un nouvel essai démarre (`MissionController.AttemptReset`) ; un résultat qui ne peut pas s'ouvrir (menu, sac, dialogue) attend au lieu d'être perdu.

**Messages en double retirés** : « Leçon échouée : écrasé : la leçon est à reprendre. Le moniteur te proposera de reprendre au sol » doublait le bandeau et la fenêtre ; « Niveau raté : … » et « Mission échouée : … » aussi. La fenêtre dit « Leçon échouée : écrasé » (la cause seule), puis la question.

**Voile au sol** (inchangé, vérifié) : E étale, Espace plie (maintenu : plus vite), X à la manette, I n'ouvre que le sac. Le guide « Voile à remettre » attend que le bandeau ait disparu (un seul panneau à la fois).

**Textes** : la liste des 36 leçons est dans une zone qui défile (elle sortait de l'écran par le haut, avec le nom du moniteur et les titres de niveau, qui étaient réduits à rien) ; libellés longs des boutons de l'école réduits jusqu'à 80 % (`UiKit.Shrinkable`) ; à pied, le panneau de leçon (check-list pré-vol) est à gauche de la colonne mini-carte / GPS (il descendait sur le GPS) et sa check-list passe de 14 à 16 px.

### 🛠️ Pratique

Tests purs (dans `sim-tests-missions`) :

```bash
dotnet test sim-tests-missions --filter "FullyQualifiedName~V33EcoleFlux"
```

Essai en jeu, avec graphismes et périphériques virtuels (verrou partagé `/tmp/chmickair_unity.lock`, sans `-quit`) : `Assets/Editor/Captures/V33EcoleFluxPlayTest.cs`. Il joue échec → Recommencer ×4 (L, clic, A, LS), échec → Quitter (Échap, B, clic), Échap sur le bandeau, menu pendant le bandeau, départ ailleurs pendant le bandeau, stage et défi ratés, voile pliée pendant une leçon, puis la voile au sol (étaler, plier, sac, gonfler, décoller, posé, plier à la manette, après un échec, voile Rufus) et mesure les textes des écrans en fr, en, es à 1280 × 720 et 1920 × 1080. Journal et captures : `unity/ChMickair/Captures/v33_ecole/`.

### ✏️ Exercice

Passe `ResultBanner.AutoHideS` à 2 s et relance `BannerDisappearsOnDismissTimeoutAndClear`. Puis explique pourquoi le délai du bandeau doit rester plus long que `AttemptFlow.WindowDelayS` : que verrait le joueur entre la disparition du bandeau et l'ouverture de la fenêtre ?

## Mise à jour v33 : Recommencer pendant le relevé, tuer la voile, conseil de reprise (lot V33-RETRY-POSE)

> **Pourquoi.** Retour client : « si le pilote se crashe et que je clique sur Recommencer alors qu'il n'est pas levé entièrement, au décollage il a la dernière pose qu'il avait au sol, le décollage ne va pas et la voile s'étire ; de plus le texte pour dire de décoller est extrêmement grand ». Puis deux demandes : dire de **tuer la voile** avant de proposer de la ranger, et donner un **conseil précis** au départ d'un essai recommencé.

### 🧠 Explication

**Un départ repart d'un pilote neuf.** La remise en place (Recommencer, « Aller à… », navette, télésiège, refuge, défi) passe par `Paraglider.PackAway` puis `SpreadNow`, `BeginSpreading` ou `StartInFlight`. Ces fonctions remettaient la voile et les suspentes à neuf, mais pas l'état du crash : fraction couchée (`LyingFraction`), pose du pilote, fermeture de la voile, minuteries du relevé, vitesses de la voile. La vue lisait encore « à moitié couché » : elle inclinait le corps (jusqu'à 45° au départ, plus de 100° pendant la course) et y attachait la voile, qui s'étirait. Maintenant `ClearGroundPose` remet tout cela à zéro à chaque départ, et la vue ne couche le corps que pendant un crash (`GliderSimAdapter.ReadPose`).

**Textes à la taille du thème.** La consigne du panneau de leçon (« Cours (Z tenu) jusqu'à décoller… ») avait sa taille écrite en dur (19 px, 28,5 à 150 %) et, en mode parapente au sol, le panneau était sous la mini-carte (texte coupé). Elle passe à la taille Texte du thème (18) par le kit, et le panneau se place à droite de la mini-carte tant qu'elle est affichée. La ligne de messages passe à la taille Titre de section (21 au lieu de 22 / 24). Les pastilles d'invite restent sur une ligne à 125 et 150 % (elles disparaissaient : `UiKit.OneLine`).

**Tuer la voile avant de la ranger** (`WingGroundPrompt`) : voile qui monte ou au-dessus de la tête : « Z : courir et décoller · S+Maj : tuer la voile » ; après un posé, voile encore en l'air : « S+Maj : tuer la voile avant de la plier » ; voile au sol : « Z : repartir · Espace : plier la voile ». À la manette, « LT+RT » (jeton `{c:killWing|…}`).

**Conseil de reprise** (`RetryAdvice`) : au départ d'un essai recommencé après un échec, un bandeau « CONSEIL » donne deux phrases : la **cause** (écrasé, arbre, posé trop tôt, hors cible, trop bas, spirale, mauvais décollage, voile rangée ; le conseil du moniteur de la fenêtre d'échec quand il existe) puis l'**exercice** (gonflage, décollage, pilotage, thermique, approche, fermetures, acro, crête, speedfly, cross, précision, hike & fly). Il reste 9 s, Échap ou B le referme, et il se place au-dessus des invites de la voile.

### 🛠️ Pratique

```bash
dotnet test sim-tests --filter "FullyQualifiedName~V33RetryPose"
dotnet test sim-tests-missions --filter "FullyQualifiedName~V33RetryAdvice"
```

Essai en jeu (graphismes, clavier virtuel, verrou partagé, sans `-quit`) : `Assets/Editor/Captures/V33RetryPosePlayTest.cs` (`-retryLesson pente`, `-retryPrefix avant|apres`). Crash → Recommencer au début, au milieu et à la fin du relevé, trois fois chacun → pilote debout, voile non étirée, décollage ; puis tuer la voile après un posé, voile pliée pendant l'essai, tailles de texte 125 et 150 %. Journal et captures : `unity/ChMickair/Captures/v33_retry/`.

### ✏️ Exercice

Dans `V33RetryPoseTests`, retire l'appel `ClearGroundPose(true)` de `PrepareLaunch` et relance les tests : lesquels échouent, et que verrait le joueur pour chacun ? Ensuite, ajoute un thème « Treuil » à `RetryTopic` et vérifie que `EveryLessonStageAndChallengeHasAnAdviceForEveryCause` t'oblige à écrire ses trois traductions.

## Limites connues

- **Retournement sous la voile non modélisé** : au sol, tourner la voile fait décoller le pilote ; le gonflage reste dos voile, temporisé 4 s.
- **Faisabilité sans vent** : l'estimation ignore le vent. Le premier vol et l'examen ne sont pas joués par un pilote scripté (seuls le pré-vol et le gonflage le sont).
- **« 3 vols » de l'examen** : compteur de la progression (atterrissages des leçons et missions), pas un contrôle pendant l'examen.
- **Compétitions contre IA : hors de ce cadre** : les manches contre des pilotes virtuels existent (jalon 6, suite, `docs/fr/jalon-06-competitions.md`) et se lancent aussi depuis l'onglet Défis › Missions, mais ce ne sont pas des missions de l'école : elles ne donnent ni brevet ni licence d'école, et leurs pièces suivent leurs propres règles (rang, premier paiement).
- **Balises sans contrôle d'altitude** : un cylindre se franchit à toute hauteur, comme dans la version simplifiée du jeu.
- **Posé raté de la leçon 7** : la leçon s'arrête à la chute ; la récupération complète (se relever, remettre la voile, repartir) reste dans le menu « Au sol » du jalon 4 et n'est pas une leçon à part.
- **Captures de posé réussi** : le banc montre le posé raté (384 m de la cible, avec le vent). Le posé réussi est couvert par `PrecisionTaskScoresALandingNearTheTargetAndFailsOneFarAway`.
