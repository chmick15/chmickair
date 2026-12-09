# Kit de branchage — multijoueur Photon (compétitions en ligne)

*Document d'exécution : tout ce qu'il faut pour brancher le multijoueur décrit dans `docs/fr/multijoueur-photon.md`. Le socle pur est **déjà écrit et testé** sur cette branche ; ce kit décrit ce qui reste, étape par étape, avec les décisions actées, les squelettes de code et les points de vérification.*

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

## 2. Décisions actées (client, ce jour)

1. **Portée v1 : les compétitions en ligne.** Un lobby où l'hôte choisit le mode (soaring, précision, course, distance…), tous sur le même site et la même météo, départ commun, classements partagés, on rejoue. La randonnée reste locale : la session réseau s'ouvre au décollage de la manche et se referme au classement.
2. **Récompenses gelées en session** : `progress.json` (`PlayerInventory.Shared`) n'est JAMAIS écrit pendant une session multijoueur — ni pièces, ni missions, ni licences. Les gains restent l'affaire du jeu solo.
3. **Salles privées par code** : pas de liste publique. Le créateur reçoit un code à 6 caractères ; les autres le saisissent.
4. **Budget 0 €** : plan **Fusion Free100** (100 CCU, usage commercial autorisé, une application par compte).

Recommandations restées ouvertes (à trancher au branchage, cf. § 9).

---

## 3. Les modes du lobby (état réel du catalogue)

`Sim/Competition/CompetitionCatalog.cs` — 7 événements, 4 types. Le lobby les propose tels quels, plus un mode « vol libre ensemble » :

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

**Speedfly : décision actée — ajout au catalogue (§ 9).** Le site existe (`deco_speedfly`, cuisiné en v26, utilisé par la leçon « speedfly » de `Lessons.cs`). Spécification complète des épreuves en § 9.1 — à faire dans la même étape que le lobby (lignes `CompetitionCatalog` + textes i18n `CP_SPEEDFLY_*`).

**IA de remplissage** : le lobby laisse le choix du niveau (`AiLevel`, déjà dans `CompetitionController.Start(d, level)`) et du nombre ; les IA prennent les `Entrants` restants, exactement comme en solo.

---

## 4. Plan de branchage, étape par étape (pour Claude)

### Étape 0 — Compte Photon et secret (15 min, hors code)
1. Créer un compte sur photonengine.com, créer une application **Fusion** (région Europe).
2. Récupérer l'AppId. **Ne pas le committer** : le mettre dans `unity/ChMickair/Assets/PhotonAppId.txt` déclaré dans `.gitignore`, ou en variable d'environnement de la machine de build. Fusion le lit via son menu (Fusion → Real Time Settings).
3. Rédiger l'ADR-XXX dans `docs/fr/decisions-techniques.md` : « Multijoueur via Photon Fusion 2 (service tiers gratuit, plan Free100) » — dépendance acceptée, plafond 100 CCU, mode Shared.

### Étape 1 — Installer Fusion 2 (1 h)
1. Asset Store : « Photon Fusion - Multiplayer SDK » (2.1.3+ ; versions listées pour Unity 6.0.x — notre 6000.5.8f1 est couvert). Importer dans `unity/ChMickair/`.
2. `NetworkProjectConfig` : **topologie Shared Mode**, WebGL : laisser « Enable ClientServer Modes in WebGL builds » **désactivé** (Shared seulement).
3. Build WebGL : activer « Run In Background » (Player Settings) — un onglet en arrière-plan suspend sinon la boucle.
4. Vérification : scène vide, deux instances (éditeur + build), connexion à une salle test, un cube synchronisé. **Ne pas utiliser les `NetworkObject` de Fusion pour les parapentes** (§ Étape 3 : la physique reste la nôtre).

### Étape 2 — Le transport : `Game/Net/` (2–3 jours)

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
3. Clés i18n à créer dans `game/i18n/strings.csv` (FR/EN/ES) : `NET_MENU_NAME`, `NET_CREATE`, `NET_JOIN`, `NET_CODE`, `NET_CODE_INVALID`, `NET_WAITING_HOST`, `NET_START_COUNTDOWN`, `NET_PLAYER_LEFT`, `NET_RECONNECT`, `NET_REWARDS_FROZEN`, `NET_MODE_FREEFLIGHT`, `CP_SPEEDFLY_NAME`, `CP_SPEEDFLY_BRIEF` (événement speedfly acté, § 9.1).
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

Bande passante par joueur : **< 2 Ko/s** (hors en-têtes Fusion). À 100 CCU plein régime : ~0,15 Mo/s par salle de 6, très loin sous les 3 Go/mois/CCU du plan.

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

1. **Événement speedfly : oui, ajouté au catalogue** — spécification en § 9.1.
2. **Pseudo : saisi à chaque session** (non mémorisé) — à l'entrée d'une salle, champ texte ; stocké dans le roster de `NetSessionConfig`, jamais écrit sur disque.
3. **Nombre max de joueurs par salle : 6** — roster limité à 6 (humains + IA de remplissage confondus). Vérifier au branchage : limite appliquée à la création de salle et au join (refus au-delà, message `NET_CODE_INVALID` ou clé dédiée).
4. **Transport des paquets : RPC Fusion** — les RPC suffisent à 15 Hz pour 5 octets ; pas de `IInputElement`.

### 9.1 Épreuves speedfly (catalogue de compétitions)

Le speedfly devient une discipline du catalogue à part entière, sur le site `deco_speedfly`. Trois familles d'épreuves, plusieurs manches et une durée choisissable à la création de la salle :

| Épreuve | Principe | Implémentation proposée |
|---|---|---|
| **Gain d'altitude** | celui qui prend le plus de hauteur en un temps donné (3 min, 5 min, durée paramétrable 1–10 min) | nouveau kind `Altitude` : score = max(Pilot.Position.y) − altitude au départ ; chrono de manche existant de `CompetitionRun` |
| **Slalom soaring** | portes à franchir en vol de pente, dans le vent du relief | kind `Race` existant sur un circuit de portes posées autour de `deco_speedfly` (dorsale/dune) |
| **Précision d'atterrissage** | toucher le plus près de la cible | kind `Precision` existant, cible posée sur l'atterro du site |

Règles de manches : une session peut enchaîner **plusieurs manches** (même épreuve répétée ou épreuves combinées) ; le classement final cumule les points de manche (même scoring que les compétitions solo). La durée (pour le gain d'altitude) et le nombre de manches sont des champs de la config de salle (`NetSessionConfig`) : extensions JSON déterministes, rétrocompatibles avec le socle déjà testé.

Textes i18n : `CP_SPEEDFLY_NAME`, `CP_SPEEDFLY_BRIEF` (déjà listés à l'étape 6) + libellés des trois épreuves et du choix de durée/manches (à nommer au branchage, préfixe `CP_SPEEDFLY_`).
