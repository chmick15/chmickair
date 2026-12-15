# Kit de branchage — multijoueur Photon (compétitions en ligne)

*Document d'exécution : tout ce qu'il faut pour brancher le multijoueur décrit dans `docs/fr/multijoueur-photon.md`. Le socle pur est **déjà écrit et testé** sur cette branche ; ce kit décrit ce qui reste, étape par étape, avec les décisions actées, les squelettes de code et les points de vérification.*

---

## 0. Statut du branchage (2026-12-14) — transport Fusion branché et prouvé à deux instances

Le multijoueur tourne **de bout en bout sur un transport factice** (relais en mémoire, latence, gigue et pertes à graine) derrière une
interface **`INetTransport`** ; **Photon Fusion 2 (Shared Mode) est branché derrière la même interface** (étape 2, ADR-041) et a été
éprouvé avec deux processus du build Mac sur le vrai cloud Photon (région `eu`) : voir « Preuves du transport réel » ci-dessous. Tests : `sim-tests/OnlineNetTests.cs`
(35) + socle `NetSessionTests.cs` (29, dont 2 adaptés — voir § 1 bis), filtre `FullyQualifiedName~Net`.

| Étape | Statut | Ce qui est fait / ce qui reste |
|---|---|---|
| **0. Compte Photon + AppId** | ✅ fait (client) | AppId dans `unity/ChMickair/Assets/PhotonAppId.txt` (36 caractères, gitignoré, chmod 600) ; lu au runtime, jamais écrit ailleurs (voir `00-installation.md` A12). |
| **1. Installer Fusion 2** | ✅ fait (client) | Fusion 2.1.4 dans `Assets/Photon/` (**gitignoré, ne jamais commiter**, import par machine : `00-installation.md` A12). Topologie Shared choisie par le code (`GameMode.Shared`), `Allow Client Server Modes In WebGL` désactivé, « Run In Background » activé. `PhotonAppSettings.asset` du SDK reste vide. |
| **2. Transport Fusion** (`Game/Net/Fusion/FusionNetTransport.cs`) | ✅ | Assemblage `ChMickair.NetFusion` (contrainte `CHM_FUSION`, posée par `Editor/FusionSwitch` via un `csc.rsp` local : n'est compilé que si le SDK est importé ; prouvé dans les deux cas), enregistré par `FusionRegistration` → `OnlineAvailability.FusionInstalled`. `NetworkRunner` `GameMode.Shared`, salle = code (`SessionName`), privée, `PlayerCount` 6, région `eu`, AppId injecté dans une copie des réglages (`CustomPhotonAppSettings`). **Canaux = données fiables Fusion** (`SendReliableDataToPlayer`), pas RPC : voir « Choix des canaux ». Hôte = `GetMasterClient`, `HostChanged` sur migration, `SetRoomOpen` = `SessionInfo.IsOpen`, horloge commune NTP (`NetTimeSync`). `OnlineController` : « Créer » sans fantôme = salle Fusion, avec fantômes = salle d'essai locale ; « Rejoindre » par code ; le client de salle ne change pas. |
| **3. Source de pilotage unifiée** | ✅ | `IPilotSource` (`LocalPilotSource`, `NetPilot`, `AiPilotSource`), `NetPilot` (tampon de commandes + recalage), pilotes distants dessinés par `ParagliderView` (`Game/Net/OnlineViews.cs`) **sans modifier `PilotRig`**. `CompetitionRun` gagne `Entrant.Glider` (pilote humain) et `AddHuman` : additif. |
| **4. Manche en ligne** | ✅ | `OnlineRound` : départ commun (tick partagé), compte à rebours, chrono, classement, fin ; manches 1 à 3, points 10/8/6/4/2/1, remplacement par une IA (déconnexion), reprise, abandon. **Les 5 disciplines** sont jouables (speedfly ×3 épreuves, gain d'altitude, slalom, soaring, précision) — `CompetitionKind.Altitude`, `Laps`, `OnlineEvents()`. |
| **5. Économie gelée** | ✅ | `Inventory.SessionReadOnly` + `OnlineEconomyGuard` (photo à l'entrée, restauration à la sortie) ; `PlayerInventory.Save` refuse d'écrire en session. Test : hash de `progress.json` inchangé octet pour octet. |
| **6. Interface et textes** | ✅ (à valider à l'écran) | Bouton « En ligne » au pied du menu → dialogue (`MainMenu.Online.cs`) : pseudo, créer (discipline, épreuve, durée, manches, tours, IA, pilotes fantômes), rejoindre (code), salle (code, 6 places, prêt, lancer), `NET_ROOM_FULL`, HUD de manche et tableaux (`OnlineHudView`), 69 clés fr/en/es, musique `MusicMultiLobby` / `MusicMultiRound`. « Rejoindre » est **désactivé avec explication** tant que Fusion ou l'AppId manquent ; la salle d'essai locale (pilotes fantômes) reste jouable. |
| **7. Plateformes et mesures** | ✅ (Mac, WebGL compilé) / 🟡 (WebGL non lancé) | Build Mac : 0 erreur. Compilation WebGL des scripts (`BuildMac.CompileWebGL`) : 0 erreur, 30 assemblages dont `ChMickair.NetFusion`. Mesures réelles (deux instances, Internet) : voir « Preuves du transport réel ». WebGL n'a **pas** été exécuté dans un navigateur (pas de build WebGL complet fait ici) : réglages requis listés ci-dessous. |

### Preuves du transport réel (2026-12-14, Mac, deux processus, Photon Cloud région `eu`)

Autotest sans interface `Game/Net/Fusion/OnlineSelfTest.cs` (`-chmNetTest create|join`, procédure : `00-installation.md` A12). Un processus crée la salle (code à 6 caractères écrit dans un fichier), l'autre la rejoint par ce code ; chacun joue un pilote humain « fantôme » (IA `AiPilotSource`) + IA de remplissage, l'hôte lance une manche de 60 à 90 s :

| Vérification | Résultat mesuré |
|---|---|
| Connexion, code, 2 joueurs | code aléatoire à 6 caractères (ex. `MDM9V5`), hôte = pair 2, invité pair 3 (pair = identifiant Fusion + 1) (« Joined » avec hôte connu), lobby à 2, « prêt », lancement par l'hôte |
| Manche partagée jusqu'au bout | les deux instances arrivent à `MatchEnd` ; mêmes pilotes, mêmes IA, mêmes points |
| Classement identique | précision 60 s : `Hote=969.2` / `968.7` sur les deux instances (écart 0,5 m), mêmes noms dans le même ordre ; 2 autres IA (NaN : non posées) identiques |
| Divergence de position à la fin d'une manche de 70 s | pilote hôte (5040,6 ; 954,8 ; −67,6) contre (5040,6 ; 954,8 ; −68,4) ; invité (5048,3 ; 954,1 ; −100,1) contre (5047,6 ; 954,1 ; −99,6) : **< 1 m** sur 70 s, avec des commandes qui voyagent par Internet |
| Horloge commune | rtt mesuré 220-290 ms (canal fiable de Fusion), écart entre les deux instances de `SharedTimeS` à un même instant UTC : **≈ 13 ms** |
| Bande passante (charge utile du jeu, hors en-têtes Fusion) | ≈ **200 o/s émis par joueur** (15 Hz de commandes + 1 Hz d'instantanés + lobby) ; 260 o/s avec l'encadrement des lots et la synchronisation d'horloge. Cible du § 6 : < 2 Ko/s : **atteinte avec un facteur 8** |
| Code inconnu | `GameNotFound` → `JoinRefused(UnknownCode)` → `NET_CODE_INVALID` (sans créer de salle vide) |

**Choix des canaux (écart documenté à la décision § 9.4 « RPC Fusion »).** Un RPC Fusion exige un `NetworkObject` apparu en réseau (prefab enregistré, code tissé par Fusion) alors que le jeu n'a aucun objet réseau : la physique des parapentes est la nôtre. Les données fiables (`SendReliableDataToPlayer`, relayées par le serveur entre deux clients en Shared Mode) n'en demandent aucun. **Mesures et leçons** : (1) le rappel `OnReliableDataReceived` n'indique pas l'émetteur d'une donnée relayée (il donne le pair local) → l'émetteur voyage dans la clé (`NetChannelKey`) ; (2) 15 envois par seconde ont fait gonfler la file du canal (rtt de 1 s à 3,6 s en 70 s) → les paquets vers un pair sont **groupés en lots** envoyés au plus tous les 0,1 s (`NetBundle`) : file stable, rtt 220-290 ms constant ; (3) tous les canaux sont fiables et ordonnés (perte = retard : `NetInputBuffer` refuse la commande périmée, le recalage à 1 Hz rattrape). Latence de commande d'un joueur à l'autre ≈ 110-150 ms + 0,1 s de groupage : un pilote distant est donc vu avec ~0,2-0,3 s de retard (le recalage et l'extrapolation masquent), sans conséquence sur le classement (calculé par chaque instance). **Repli si ce retard gêne à l'écran** : RPC non fiable (`RpcChannel.Unreliable`) sur un unique `NetworkObject` de relais (prefab dans `Assets/`) ; seule `FusionNetTransport` changerait.

**Réglages requis par plateforme.**
- **Mac / Windows** : rien de plus. Le build Mac copie `PhotonAppId.txt` dans `ChMickair.app/Contents/` (`BuildMac.CopyPhotonAppId`).
- **WebGL** : Shared Mode seulement (WebSocket, `Allow Client Server Modes In WebGL` désactivé ✅), « Run In Background » ✅ (`runInBackground: 1`), l'AppId est lu dans `StreamingAssets/PhotonAppId.txt` (gitignoré) par requête web : posé puis retiré par `BuildMac.BuildWebGL` (build complet non lancé ici). `PhotonWebSocket.asmdef` du SDK fournit le socket. Tout le code compile pour WebGL ; l'exécution dans un navigateur reste à éprouver.

**À faire par le client** (2 à 5 tests) :
1. Deux fenêtres du jeu (`open -n unity/ChMickair/Builds/Mac/ChMickair.app`, ou deux Mac avec le même `.app`) : 1re : « En ligne », pseudo, **pilotes fantômes = 0**, « Créer la salle en ligne », relever le code ; 2e : « En ligne » → « Rejoindre » → code → « Prêt » ; 1re : « Lancer ».
2. Voler la manche dans chaque fenêtre ; à la fin, les deux tableaux donnent le même classement ; `progress.json` inchangé.
3. Salle d'essai locale (fantômes ≥ 1) : toujours disponible, comme avant.
4. Tester un code faux (message « Code inconnu ») et un 7e joueur (« Salle pleine »).

---

## 1. Ce qui est déjà écrit et testé (sur cette branche)

Le socle « verrouillage souple » est en place dans `unity/ChMickair/Assets/Scripts/Sim/Net/` — **pur C#, sans référence Unity ni Photon**, donc testé hors Unity :

| Fichier | Rôle | Points clés |
|---|---|---|
| `NetInput.cs` | Commandes filaires d'un pilote distant | 5 octets (1 de drapeaux + 4 axes quantifiés) ; `FromFlightInput`/`ToFlightInput` ; la sellette voyage en axe signé (`FlightControls.Apply` ne lit que la différence) |
| `NetInputBuffer.cs` | Tampon par pilote distant | Refuse doublons/retards et trous > 2 s ; `Sample(tick)` tient la dernière commande dans un trou ; `Starved` signalé au-delà de 0,25 s de silence |
| `NetSnapshot.cs` | Instantané d'état (~1 Hz, 66 octets) | `Capture` (lecture des champs publics), `ErrorM`, `ApplyHard` (**repasse par `StartInFlight`**, ne jamais écrire l'état interne), `Nudge` (décale pilote + voile du même delta : l'arc des suspentes est préservé), encode/décode little-endian explicite |
| `NetReconciler.cs` | Recalage | < 0,75 m : rien ; au-delà : rattrapage exponentiel (τ = 0,5 s, plafonné à 0,05 m/tick) ; > 60 m : recalage fort ; état final distant ≠ local : `StateMismatch` (la session clôt le pilote, l'instantané fait foi) |
| `NetClock.cs` | Alignement des horloges de tick | Estimateur du plus petit écart (idée NTP) ; `ToLocal(remoteTick)` |
| `NetSessionConfig.cs` | Description de la salle | Région + préréglage météo + graine + heure/tick de départ + roster (id, pseudo, voile, taille) en JSON déterministe (`JsonWriter`/`MiniJson`) |

**29 tests** dans `sim-tests/NetSessionTests.cs` — dont l'épreuve de bout en bout : deux parapentes pilotés par le même scénario, l'un recevant ses commandes « par le réseau » (15 Hz, gigue 0–8 ticks, 8 % de pertes) et se recalant sur des instantanés à 1 Hz → écart final < 25 m, aucun NaN, vol sain ; flux propre → < 8 m. Commande :

```bash
cd sim-tests && PATH=$HOME/.dotnet:$PATH DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 \
  dotnet test --nologo -v q --filter "FullyQualifiedName~Net"
```

**Conclusion déjà prouvée : l'architecture tient sans transport réel.** Le branchage de Fusion est une couche d'assemblage au-dessus.

---

### 1 bis. Ce que le branchage a trouvé dans le socle (corrigé, tests adaptés)

Le branchage sur le monde réel a révélé trois défauts que les tests du socle (monde plat, deux voiles au même point de départ) ne pouvaient pas voir :
1. **Repère** : `NetSnapshot.Capture` lisait `Pilot.Position`, **relatif à l'origine flottante de chaque voile** (`StartInFlight` recentre l'origine). Deux clients ne partagent pas cette origine après un recentrage, et `ApplyHard` repassait cette position locale à `StartInFlight` comme si elle était monde (téléportation au pied du monde). Désormais l'instantané, `ErrorM` et le recalage sont en **repère monde** (`PilotWorldPosition()`).
2. **Rattrapage 60 fois trop faible** : le plafond de 0,05 m/tick était appliqué avant le facteur exponentiel (soit 0,0008 m/tick). Il est maintenant appliqué après : τ = 0,5 s comme documenté.
3. **Instantané périmé** : la cible vieillissait (1 s = 10 m d'écart apparent) et la correction de vitesse injectait ~0,6 m de bruit en 10 s sans aucune perte. `Correct(pg, dt, tick)` extrapole la cible à sa vitesse (au plus 0,3 s, au-delà : plus de tirage) et ne touche à rien tant que la position est dans la tolérance. Mesuré : réseau sans perte → copie distante à moins de 0,5 m (les IA, elles, identiques au mètre près partout).
Deux tests du socle ont changé en conséquence (`SoftCorrectionConvergesWithoutOvershoot`, `HardCorrectionBeyondThreshold` : même point de départ monde, instantanés frais).

## 2. Décisions actées (client, ce jour)

1. **Portée v1 : les compétitions en ligne.** Un lobby où l'hôte choisit le mode (soaring, précision, course, distance…), tous sur le même site et la même météo, départ commun, classements partagés, on rejoue. La randonnée reste locale : la session réseau s'ouvre au décollage de la manche et se referme au classement.
2. **Récompenses gelées en session** : `progress.json` (`PlayerInventory.Shared`) n'est JAMAIS écrit pendant une session multijoueur — ni pièces, ni missions, ni licences. Les gains restent l'affaire du jeu solo.
3. **Salles privées par code** : pas de liste publique. Le créateur reçoit un code à 6 caractères ; les autres le saisissent.
4. **Budget 0 €** : plan **Fusion Free100** (100 CCU, usage commercial autorisé, une application par compte).

Recommandations restées ouvertes (à trancher au branchage, cf. § 9) : **toutes tranchées depuis** — voir § 9 et la spécification complète des disciplines dans `docs/fr/regles-disciplines-en-ligne.md` (règles, scoring, écrans, i18n, config, tests : le branchage n'a plus qu'à vérifier et brancher).

---

## 3. Les modes du lobby (état réel du catalogue)

`Sim/Competition/CompetitionCatalog.cs` — 7 événements, 4 types. Le lobby les propose tels quels, **regroupés par discipline** (speedfly, gain d'altitude, slalom, soaring, précision — règles et épreuves nouvelles : `docs/fr/regles-disciplines-en-ligne.md`), plus un mode « vol libre ensemble » :

| Mode de lobby | EventId | Type | Décollage | Remarques |
|---|---|---|---|---|
| Course des Alpages | `course_alpages` | Race | `deco_alpages` | balises en ordre |
| Précision au soaring | `precision_soaring` | Precision | `deco_soaring` | distance au centre |
| Course longue | `course_longue` | Race | `deco_cumulus` | |
| Vitesse en brise | `vitesse_brise` | Race | `deco_brise` | |
| Distance libre | `distance_libre` | Distance | `deco_cumulus` | le plus loin |
| Précision en série | `precision_serie` | Precision | `deco_soaring` | plusieurs manches |
| Soaring : durée | `soaring_duree` | Endurance | `deco_soaring` | le plus longtemps en l'air |
| Vol libre ensemble | *(nouveau)* | — | au choix de l'hôte | pas de classement : on vole ensemble, on se voit |

**Speedfly : décision actée — ajout au catalogue (§ 9).** Le site existe (`deco_speedfly`, cuisiné en v26, utilisé par la leçon « speedfly » de `Lessons.cs`). Discipline à part entière (mini-voiles, 3 épreuves) : règles, scoring et textes dans `docs/fr/regles-disciplines-en-ligne.md` § 1.1 — à faire dans la même étape que le lobby (lignes `CompetitionCatalog` + textes i18n).

**IA de remplissage** : le lobby laisse le choix du niveau (`AiLevel`, déjà dans `CompetitionController.Start(d, level)`) et du nombre ; les IA prennent les `Entrants` restants, exactement comme en solo.

---

## 4. Plan de branchage, étape par étape (pour Claude)

### Étape 0 — Compte Photon et secret (15 min, hors code)
1. Créer un compte sur photonengine.com, créer une application **Fusion** (région Europe).
2. Récupérer l'AppId. **Ne pas le committer** : le mettre dans `unity/ChMickair/Assets/PhotonAppId.txt` déclaré dans `.gitignore` (déjà en place : l'entrée gitignore est commitée, le fichier lui-même est local à chaque machine — une ligne, l'AppId seul), ou en variable d'environnement de la machine de build. Fusion le lit via son menu (Fusion → Real Time Settings). L'AppId a été transmis par le client au branchage ; sur une autre machine, recréer le fichier (une ligne).
3. Rédiger l'ADR-XXX dans `docs/fr/decisions-techniques.md` : « Multijoueur via Photon Fusion 2 (service tiers gratuit, plan Free100) » — dépendance acceptée, plafond 100 CCU, mode Shared.

### Étape 1 — Installer Fusion 2 (1 h)
1. Asset Store : « Photon Fusion - Multiplayer SDK » (2.1.3+ ; versions listées pour Unity 6.0.x — notre 6000.5.8f1 est couvert). Importer dans `unity/ChMickair/`.
2. `NetworkProjectConfig` : **topologie Shared Mode**, WebGL : laisser « Enable ClientServer Modes in WebGL builds » **désactivé** (Shared seulement).
3. Build WebGL : activer « Run In Background » (Player Settings) — un onglet en arrière-plan suspend sinon la boucle.
4. Vérification : scène vide, deux instances (éditeur + build), connexion à une salle test, un cube synchronisé. **Ne pas utiliser les `NetworkObject` de Fusion pour les parapentes** (§ Étape 3 : la physique reste la nôtre).

### Étape 2 — Le transport : `Game/Net/` (✅ fait, voir § 0 — le texte ci-dessous est l'ancien plan ; la réalisation diffère : `Game/Net/Fusion/FusionNetTransport` derrière `INetTransport`, canaux en données fiables groupées en lots, horloge NTP)

Nouveau dossier `unity/ChMickair/Assets/Scripts/Game/Net/` (asmdef `ChMickair.Game`, qui référence déjà `ChMickair.Sim`). Trois classes :

**`NetSession.cs`** — cycle de vie de la salle (MonoBehaviour persistant) :

```csharp
// Squelette — à compléter avec l'API Fusion 2 Shared Mode.
public sealed class NetSession : MonoBehaviour
{
    NetworkRunner _runner;

    // Code à 6 caractères (alphabet sans ambiguïté : 23456789ABCDEFGHJKMNPQRSTUVWXYZ).
    public string CreateRoom(NetSessionConfig config) { /* StartGame + SetSessionProperties */ }
    public void JoinRoom(string code, NetSessionConfig config) { /* StartGame ; lit les propriétés */ }

    // Propriétés de salle : clé "cfg" = NetSessionConfig.Encode() (JSON, ~300 o).
    // Le créateur (SharedModeMasterClient) les écrit ; les autres les lisent à l'entrée
    // et reconstruisent le même monde : région, préréglage, graine, tick de départ, roster.
}
```

**`NetRelay.cs`** — les deux canaux du protocole en **RPC Fusion** (décision § 9.4 ; les RPC suffisent à 15 Hz) :

```csharp
// Canaux (voir formats dans Sim/Net) :
//   Cmd  : (int pilotIndex, byte[5] netInput, int targetTick)  — 15 Hz par pilote
//   Snap : (int pilotIndex, byte[66] snapshot)                 — 1 Hz par pilote
// Chaque client diffuse SON pilote (State Authority naturelle du Shared Mode)
// et reçoit ceux des autres. Rien d'autre ne voyage.
```

**`NetSessionHost.cs`** (côté contrôleur de jeu) — fait le pont avec `HikeFlyGame` : crée la session, applique `NetSessionConfig.Decode` (météo, graine, site, roster), démarre la manche au tick `StartTick`, distribue les entrées/instantanés aux pilotes distants.

### Étape 3 — La source de pilotage unifiée (2–3 jours, le cœur)

État actuel : le parapente du joueur est piloté par `PlayInput` → `FlightControls.Apply` ; les IA par `AiPilot` → `Competitor.Actuate`. Objectif : **tout pilote est un `Entrant` de `CompetitionRun`**, piloté par une source parmi trois :

```csharp
// Game/Net/PilotSource.cs — abstraction minime, côté Game.
public interface IPilotSource
{
    FlightInput ReadFlightInput(long tick);   // commande brute du tick
}

// Trois implémentations :
//   LocalPilotSource  : PlayInput → FlightInput (clavier/manette, comme aujourd'hui)
//   NetPilotSource    : NetInputBuffer.Sample(tick) → ToFlightInput()   [socle déjà écrit]
//   AiPilotSource     : AiPilot.Decide(...) → AiCommand (via Competitor, inchangé)
```

Et le pilote distant (l'équivalent « humain » de `Competitor`) :

```csharp
// Game/Net/NetPilot.cs — toujours en physique complète (le rayon des 500 m des IA est inutile :
// il n'y a que quelques humains).
public sealed class NetPilot
{
    public Paraglider Pg;                 // sa voile
    readonly FlightControls _controls = new FlightControls();
    readonly NetInputBuffer _buffer = new NetInputBuffer();   // socle
    readonly NetReconciler _reconciler = new NetReconciler(); // socle

    public void OnCommand(long targetTick, byte[] payload) => _buffer.Push(targetTick, NetInput.Decode(payload, payload.Length));
    public void OnSnapshot(byte[] payload) => _reconciler.Observe(NetSnapshot.Decode(payload, payload.Length));

    public void Step(long tick, float dt, FlightWorld world)
    {
        _controls.Apply(Pg, dt, false, _buffer.Sample(tick).ToFlightInput());
        Pg.Step(dt);
        _reconciler.Correct(Pg, dt);       // après le pas, comme les tests
    }
}
```

Intégration dans `CompetitionRun`/`CompetitionController` : `Entrant` gagne un champ `NetPilot` (comme il a déjà `Competitor Ai`) ; la manche le lit à chaque pas comme elle lit le joueur (« le joueur est un concurrent comme les autres » — l'IA de remplissage et le joueur local gardent leur chemin actuel). C'est la **seule** modification du code de vol existant, et elle est additive.

### Étape 4 — La manche en ligne (2–3 jours)
1. Le master client démarre la manche : compte à rebours depuis `StartTick` (le `RunPhase.Countdown` de `CompetitionRun` existe déjà, avec IA figées — les humains aussi).
2. Classements : `CompetitionRun.Ranking()` est déjà calculé localement par tous (déterministe) ; il suffit de l'afficher pour tous les `Entrants` (humains compris — le `IsPlayer` par entrant existe).
3. Fin de manche → écran de classement → « rejouer » (nouveau `NetSessionConfig` avec nouvelle graine météo : le master incrémente).
4. Déconnexions : pilote starvé > 5 s → remplacé par une IA de niveau moyen (l'`Entrant` bascule `NetPilot` → `Competitor`) ; retour du joueur → reprise sur son dernier instantané (le `ApplyHard` du socle fait exactement ça).

### Étape 5 — Économie gelée (0,5 jour, mais critique)
- La session multijoueur tourne sur une **copie** du profil : au moment de créer la salle, lire `PlayerInventory.Shared` (voile, taille, équipement) dans la `NetSessionConfig`, puis **intercepter toute écriture** : les gains de vol (`FlightRewards`), missions et licences sont suspendus en session (un booléen `SessionReadOnly` sur l'inventaire suffit ; le test `V25CoinsTests` donne le patron).
- Vérification : voler une manche complète en multijoueur → `progress.json` inchangé octet pour octet (test : hash avant/après).

### Étape 6 — Interface, textes, i18n (2–3 jours)
1. Écran « Multijoueur » depuis le menu : Créer (choix du mode, du niveau d'IA, du nombre d'IA) → affiche le code ; Rejoindre (saisie du code).
2. Étiquette de pseudo au-dessus des voiles distantes (le rendu des concurrents IA existe déjà — même chemin, couleur du joueur).
3. Clés i18n à créer dans `game/i18n/strings.csv` (FR/EN/ES) : la **liste complète des ~50 clés, avec les textes FR/EN/ES déjà rédigés**, est dans `docs/fr/regles-disciplines-en-ligne.md` § 3 (lobby, salle d'attente, chargement, HUD par discipline, tableaux, disciplines et épreuves speedfly).
4. Pseudo : saisi à chaque session (pas de compte), stocké dans les réglages locales (`GameSettings`).

### Étape 7 — Plateformes et limites (1–2 jours)
1. WebGL : Shared Mode uniquement, « Run In Background » activé, vérifier le rattrapage après onglet masqué (le garde-fou `SimClock.MaxStepsPerFrame` le fait déjà).
2. iOS/macOS : rien de spécial (WebSocket/UDP natifs).
3. Divergence entre plateformes : **mesurer** (§ 5) avant de promettre quoi que ce soit ; le recalage à 1 Hz la rend invisible par conception (test bout-en-bout déjà écrit).

---

## 5. Tests à écrire au branchage (dans `sim-tests`, transport factice)

Le socle est testé ; le branchage ajoute :
1. **Assemblage** : un `NetPilot` branché sur `NetInputBuffer` + `NetReconciler` reproduit le comportement des tests bout-en-bout existants (les réutiliser tel quels).
2. **Manche en ligne** : `CompetitionRun` avec 1 humain distant (entrées injectées) + 3 IA → classement identique calculé sur deux instances distinctes (déterminisme de la manche complète, pas seulement du parapente).
3. **Économie** : manche complète → hash de `progress.json` inchangé.
4. **Divergence plateforme** : ne peut pas être testée ici — à mesurer sur deux machines (Mac natif vs navigateur) avec le scénario scripté des tests, en comparant les positions à graine et commandes égales. Si l'écart sans correction dépasse 60 m en 20 min, envisager le remplacement des `MathF` transcendants (~150 appels dans `Sim/`) par des implémentations maison — décision chiffrée, pas au doigt mouillé.

Commande de régression : `dotnet test sim-tests` (la suite complète ~15 min, bancs compris).

---

## 6. Formats filaires (récapitulatif, figés par les tests du socle)

| Paquet | Taille | Fréquence | Contenu |
|---|---|---|---|
| Commandes | 5 o | 15 Hz / pilote | 1 o drapeaux (6 touches) + 4 o axes (1/255, sellette signée 1/127) + tick visé dans l'enveloppe |
| Instantané | 66 o | 1 Hz / pilote | tick (8) + position (12) + vitesse (12) + 8 flottants (32) + état (1) + pieds au sol (1) |
| Config de salle | ~300 o (JSON) | à l'entrée | région, préréglage, graine, heure/tick de départ, roster |

Bande passante par joueur : **< 2 Ko/s** (hors en-têtes Fusion) — **mesuré ≈ 0,2 Ko/s** en réel (§ 0). À 100 CCU plein régime : ~0,15 Mo/s par salle de 6, très loin sous les 3 Go/mois/CCU du plan.

---

## 7. Risques et plan de repli (rappel de l'analyse)

- **Plafond 100 CCU dur** (refus au-delà) : sans incidence au lancement ; surveiller le dashboard.
- **Pas d'anti-triche en Shared Mode** (un client déclare ses entrées) : assumé v1, jeu entre passionnés ; une compétition « sérieuse » passerait en Host/Server Mode (hors WebGL) — porte ouverte, pas bloquée.
- **Dépendance tiers** : actée dans l'ADR ; si Photon disparaissait, le socle `Sim/Net` est transport-agnostique — seule `Game/Net` est à réécrire.
- **Repli intégral** : si le branchage de Fusion se compliquait (SDK, licence WebGL…), tout ce qui est décrit ici fonctionne avec n'importe quel relais qui sait livrer des paquets ordonnés ; les tests bout-en-bout du socle restent la référence.

---

## 8. Ordre de grandeur total

| Étape | Durée |
|---|---|
| 0. Compte + ADR | 0,5 j |
| 1. Fusion installé | 0,5 j |
| 2. Transport | 2–3 j |
| 3. Source de pilotage | 2–3 j |
| 4. Manche en ligne | 2–3 j |
| 5. Économie gelée | 0,5 j |
| 6. UI + i18n | 2–3 j |
| 7. Plateformes + mesures | 1–2 j |
| **Total** | **~2,5 semaines** |

Les étapes 3 et 4 portent les vrais risques (toucher au contrôleur de vol) ; tout le reste est périphérique. Les tests du socle donnent le filet : à chaque étape, `dotnet test --filter "FullyQualifiedName~Net"` doit rester vert.

---

## 9. Décisions actées (retour client)

1. **Cinq disciplines en ligne : speedfly, gain d'altitude, slalom, soaring, précision d'atterrissage** — disciplines **indépendantes**, chacune avec ses règles, son scoring et son HUD, définies **complètement** (règles de manche, formules de score, fautes, durées et bornes, plafonds, comportement IA, points de classement général) dans `docs/fr/regles-disciplines-en-ligne.md` : le branchage n'a plus **aucune** décision de conception à prendre, seulement vérifier et brancher (y compris écran de chargement, salle d'attente, compte à rebours, HUD par discipline, tableaux de fin de manche et classement final, textes i18n FR/EN/ES rédigés, extension `NetSessionConfig`, nouveau kind `Altitude` et tests d'acceptation — doc § 2 à § 5).
2. **Pseudo : saisi à chaque session** (non mémorisé) — à l'entrée d'une salle, champ texte ; stocké dans le roster de `NetSessionConfig`, jamais écrit sur disque.
3. **Nombre max de joueurs par salle : 6** — roster limité à 6 (humains + IA de remplissage confondus). Vérifier au branchage : limite appliquée à la création de salle et au join (refus au-delà, message `NET_ROOM_FULL`).
4. **Transport des paquets : RPC Fusion** — les RPC suffisent à 15 Hz pour 5 octets ; pas de `IInputElement`. *(Réalisation 2026-12-14 : données fiables Fusion groupées en lots à la place des RPC, faute de `NetworkObject` ; justification et repli RPC dans § 0, ADR-041.)*
