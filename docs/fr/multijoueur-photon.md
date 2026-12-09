# Multijoueur avec Photon : analyse de faisabilité

*Document d'analyse — rien de branché dans cette version. Objectif : dire si on peut jouer à plusieurs avec Photon, comment, et ce que cela implique concrètement dans le code actuel.*

---

## 1. Verdict

**Oui, c'est faisable, et le plus gros du travail réseau est déjà payé par l'architecture.** La simulation est déterministe à pas fixe (120 Hz), pilotée par graines, et le jeu fait déjà voler *plusieurs* parapentes dans le même monde (les concurrents IA des compétitions). Un second joueur n'est, au fond, qu'un concurrent piloté par ses entrées réseau au lieu d'un `AiPilot` : on ne transmet que quelques octets de commandes par seconde.

**Recommandation : Photon Fusion 2 (Shared Mode), plan gratuit 100 CCU (Free100).** C'est le seul produit Photon gratuit *aussi pour une mise en ligne commerciale*, il supporte Unity 6, macOS, iOS, Android **et WebGL** (seul le Shared Mode y est recommandé), et il reste actif (Fusion 2.1.3, septembre 2026). PUN 2 est en maintenance/LTS (20 CCU gratuits, développement uniquement) et Quantum imposerait de réécrire la simulation dans son moteur ECS déterministe : écartés.

**Le budget 0 € est respecté** : le plan Free100 de Fusion est gratuit, y compris pour une publication commerciale (une application par compte). Contrepartie : créer un compte et une AppId sur le dashboard Photon, et accepter une dépendance à un service externe (plafond dur à 100 joueurs simultanés).

---

## 2. Ce que le code donne déjà (les atouts)

| Atout | Où | Ce que ça apporte au multijoueur |
|---|---|---|
| Horloge à pas fixe 120 Hz, indépendante du framerate, avec interpolation d'affichage | `Sim/Core/SimClock.cs` | Tous les clients avancent tick par tick ; la conception cite déjà « replays et synchro réseau » comme objectifs. |
| Déterminisme : aléatoire à graine (PCG32) | `Sim/Core/Rng.cs` | Même graine ⇒ même vol sur toutes les plateformes. |
| Météo analytique fonction de (préréglage, graine, temps, position) | `Sim/Weather/Weather.cs:58` | Partageable en transmettant le préréglage, la graine et l'heure — la décision le dit explicitement (`docs/fr/decisions-techniques.md`, « météo partageable en multijoueur »). |
| Plusieurs voiles simulées dans le même monde | `Sim/Competition/Competitor.cs` | Un `FlightWorld` (air, relief, obstacles) partagé ; physique complète à moins de 500 m, modèle polaire au-delà — exactement ce qu'il faut pour des joueurs proches ou lointains. |
| Manches avec départ commun, compte à rebours, classements, avance rapide déterministe | `Sim/Competition/CompetitionRun.cs` | Le joueur « est un concurrent comme les autres » : la structure d'une course en ligne (humains + IA de remplissage) existe déjà. |
| Commandes de vol minuscules | `Sim/Flight/FlightControls.cs` (`FlightInput`) | ~10 champs (5 booléens + 4 flottants + course au sol) : quelques octets à transmettre à 10–20 Hz. |
| Décision écrite : recaler les simulations sur « entrées + un instantané de l'état toutes les quelques secondes » | `docs/fr/decisions-techniques.md` | La stratégie de resynchronisation entre plateformes est déjà tranchée dans le projet. |
| Simulation pure C# testée hors Unity | `sim-tests/` | Les tampons d'entrées, la resynchronisation et les tests de divergence se développent et se vérifient en `dotnet test`, sans Unity. |

---

## 3. Ce que Photon propose aujourd'hui (vérifié Q4 2026)

| Produit | État 2026 | Gratuit | WebGL | Avis pour Ch'Mickair |
|---|---|---|---|---|
| **Fusion 2** | Recommandé pour les nouveaux projets Unity ; 2.1.3 (sept. 2026) ; Unity 2021.3 → 6.x | 20 CCU en développement, **100 CCU gratuits en production (Free100, une app, usage commercial autorisé)** | Oui, **Shared Mode recommandé** (Host/Server désactivés par défaut : un onglet en arrière-plan suspendrait le serveur) | ✅ Le choix. |
| PUN 2 | Maintenance/LTS, plus de nouvelles fonctions | 20 CCU, développement et non commercial uniquement | Oui (WebSocket) | ⚠️ Fonctionne, mais à éviter pour un projet neuf. |
| Quantum | Actif, moteur ECS déterministe dédié | 100 CCU (comme Fusion) | — | ❌ Imposerait de réécrire toute la simulation dans son cadre ; notre simulation est déjà déterministe. |
| Realtime (bas niveau) | Actif | 20 CCU | Oui | Possible mais moins confortable que Fusion ; gratuit seulement en non commercial. |

Limite commune : les plans gratuits 20/100 CCU sont **plafonnés durement** — au-delà, les clients sont refusés (`MaxCcuReached`). Règle d'approximation Photon : 1 CCU ≈ 20 joueurs actifs par jour. Pour un simulateur de parapente entre passionnés, 100 CCU est très confortable.

---

## 4. Architecture recommandée : « verrouillage souple » sur sim déterministe

Photon sert de **couche session + transport** (salles, présence, relais) ; la physique reste 100 % la nôtre. Principe :

1. **La salle décrit le monde.** Propriétés de salle (fixées par le créateur) : région, préréglage météo, graine, heure de départ simulée, liste des pilotes (pseudo, modèle de voile, taille). Chaque client reconstruit exactement le même monde — c'est quelques centaines d'octets, pas des états à synchroniser.
2. **Chaque client simule tout le monde.** Comme pour les IA : chaque client fait avancer *tous* les parapentes (les siens en physique complète, les autres aussi — le rayon des 500 m de `Competitor` s'applique pareillement). On n'envoie jamais de position à chaque image.
3. **On ne transmet que les commandes.** Chaque joueur diffuse son `FlightInput` compressé (1 octet de drapeaux + 4 octets d'axes) à 10–20 Hz, estampillé du tick visé. Ordre de grandeur : **1–2 Ko/s par joueur** — négligeable, et largement dans les 3 Go/mois/CCU du plan.
4. **Recalage doux.** Chaque pilote diffuse aussi un instantané léger (position, vitesse, cap, courses de frein/sellette) à ~1 Hz. Si l'état simulé du pilote distant s'écarte trop de l'instantané (divergence d'arrondi entre plateformes, paquet en retard), on recale progressivement (~0,5 s) plutôt qu'un saut sec. C'est exactement la stratégie déjà écrite dans `decisions-techniques.md`.
5. **Autorité.** Shared Mode donne naturellement à chacun l'autorité sur *son* pilote (il est le seul à produire ses entrées). Le maître de salle (créateur) arbitre le compte à rebours, le choix de la manche et l'ordre de décollage. Aucune anti-triche : le format est coopératif/amical — voir limites (§ 7).
6. **Arrivée en cours de session.** Un retardataire reçoit les propriétés de salle + les instantanés courants et reprend le vol en cours.

**Portée d'une première version : le vol.** Les joueurs randonnent chacun de leur côté (trajets, navette, vélo restent locaux) et se retrouvent au décollage : la session s'ouvre « au décollage » et se referme au posé. Partager la randonnée à pied (positions, sacs, trainées) est une extension possible mais coûteuse pour peu de valeur.

---

## 5. Ce que cela implique concrètement (travaux, fichier par fichier)

1. **Abstraire la source de pilotage.** Aujourd'hui le parapente du joueur est piloté depuis `PlayInput` (clavier/manette, `Game/Play/PlayInput.cs`) et celui des IA par `AiPilot`. Introduire une source unique (`IPilotSource` : humain local, humain distant, IA) qui produit un `FlightInput` par tick. `CompetitionRun` le dit déjà : « le joueur est un concurrent comme les autres » — il reste à retirer le cas spécial du joueur dans le contrôleur de vol.
2. **Couche session (nouveau dossier `Game/Net/`).** Connexion Fusion, création/rejoindre une salle (code à partager ou liste publique), propriétés de salle, sérialisation `FlightInput`/instantanés, file d'attente par tick, resynchronisation. La logique de rembobinage/recalage peut être écrite **pure et testée en `sim-tests`** (doubler le transport par une file factice).
3. **Déterminisme entre plateformes.** `System.MathF` (sinus, exponentielles…) peut différer d'un dernier bit entre macOS x64/ARM, iOS et WebGL. Deux options : (a) accepter et compter sur le recalage doux (à privilégier pour commencer) ; (b) remplacer les ~150 appels transcendants de `Sim/` par des implémentations maison déterministes. Un test `dotnet` de divergence (deux joueurs IA 30 minutes, écart max mesuré au banc) tranchera sur données.
4. **Économie et sauvegarde : cloisonner.** `PlayerInventory.Shared` (singleton, sauvegardé dans `progress.json` du `persistentDataPath`) ne doit **pas** être touché pendant une session : récompenses de vol gelées en multijoueur (ou mises en escrow décidées plus tard), boutique/équipement lus localement au moment du décollage, progression d'école et de missions strictement locale.
5. **Interface.** Lobby (créer/rejoindre, pseudo, couleur de voile), étiquette de nom au-dessus des voiles distantes (l'affichage des concurrents IA existe déjà), liste des joueurs, reprise après déconnexion (le pilote distant devient une IA de remplacement, puis reprise à l'instantané). La radio (`Sim/Radio/RadioFeed.cs`) est un canal à sens unique : s'en inspirer pour des messages de course partagés, mais un vrai chat est un ajout à part.
6. **Plateformes.** macOS/iOS/Android natifs : Shared Mode sans réserve. WebGL : Shared Mode recommandé, activer « Run In Background », attention à l'onglet masqué (throttle du navigateur) — un client Web suspendu ne gèle personne, puisqu'il n'est jamais l'hôte de la physique.
7. **Compte et dashboard Photon.** Créer l'AppId (gratuit), la stocker hors dépôt (paramètre local/secret, pas dans git), documenter l'inscription dans les docs d'installation.

---

## 6. Effort estimé (jalons)

| Jalon | Contenu | Taille |
|---|---|---|
| M1 | Deux joueurs dans le même monde : salle, graines partagées, relais d'entrées, voit l'autre voler | ~1 semaine |
| M2 | Recalage doux + test de divergence au banc ; déconnexions/reprises | ~1 semaine |
| M3 | Manche de compétition en ligne (départ commun, classements partagés, IA de remplissage) | ~1 semaine |
| M4 | Lobby, noms, pseudo/couleur, réglages, i18n FR/EN/ES | ~1 semaine |
| M5 | WebGL + iOS, vérification des performances et du plafond CCU | ~0,5 semaine |

L'essentiel du risque tient dans M2 (divergence multi-plateforme) : il est mesurable dès maintenant, sans Photon, avec deux simulations à graines identiques qui tournent en parallèle dans `sim-tests`.

---

## 7. Risques et limites honnêtes

- **Dépendance à un service externe.** Photon Cloud est un tiers (compte, disponibilité, évolution des offres). Le plan gratuit respecte le budget 0 €, mais c'est un choix à assumer dans un ADR.
- **100 CCU, plafond dur.** Au-delà, refus de connexion. Sans incidence pour ce jeu ; à surveiller seulement en cas de succès soudain.
- **Pas d'anti-triche.** En Shared Mode, un client malveillant peut déclarer n'importe quelle entrée (voire modifier son client). Acceptable pour du jeu entre amis ; une compétition sérieuse exigerait Host/Server Mode (hors WebGL) ou un serveur dédié — à envisager plus tard, pas pour la v1.
- **Divergence déterministe.** Voir § 5.3 : probable mais mesurable ; le recalage doux la rend invisible pour un jeu de vol (pas un shooter).
- **Frein WebGL.** Onglet masqué = simulation suspendue côté client (rattrapage au retour via le garde-fou `MaxStepsPerFrame` de `SimClock`) ; la salle, elle, vit sur le cloud.
- **Ce qui n'est pas prévu par la v1** : randonnée partagée, biplace synchronisé (deux joueurs dans la même sellette), voix. Tous extensibles ensuite.

---

## 8. Alternatives regardées en une ligne

- **Netcode for GameObjects + Relay/Lobby (Unity)** : gratuit avec quotas, mais Relay plafonne la bande passante gratuite et la solution reste liée aux services Unity ; moins adapté à WebGL.
- **Mirror + serveur à héberger** : gratuit en licence, mais un serveur à payer (opposé au budget 0 €) ou à auto-héberger (indisponible en Web).
- **Steam Networking** : excellent sur desktop, mais pas de WebGL ni de mobile hors Steam.

Aucune ne bat Fusion 2 Free100 sur la combinaison « 0 € + WebGL + iOS + Android + rooms tout compris ».

---

## 9. Décisions tranchées (retour client — voir `docs/fr/multijoueur-branchage.md` § 9)

1. **Portée v1** : vol seul — modes de compétition en ligne (soaring, précision, speedfly, …).
2. **Récompenses** : gelées en multijoueur.
3. **Salles** : privées par code.
4. **Pseudo** : saisi à chaque session (non mémorisé).
5. **Disciplines** : cinq disciplines indépendantes en ligne — speedfly (mini-voiles), gain d'altitude, slalom, soaring, précision d'atterrissage — règles, scoring, écrans et textes définis complètement dans `docs/fr/regles-disciplines-en-ligne.md` (plusieurs manches, durées paramétrables, points de classement général).
6. **Salle** : 6 joueurs max.
7. **Transport** : RPC Fusion.
8. **ADR** : à rédiger au branchage (dépendance Photon acceptée, plan Free100).

---

## Références

- `docs/fr/decisions-techniques.md` — déterminisme et limite entre plateformes ; météo « partageable en multijoueur ».
- `docs/cahier-des-charges.md` — « multijoueur gratuit fonctionnel » listé parmi les succès visés de la v1.
- `unity/ChMickair/Assets/Scripts/Sim/Core/SimClock.cs`, `Sim/Core/Rng.cs` — pas fixe et aléatoire à graine.
- `unity/ChMickair/Assets/Scripts/Sim/Competition/Competitor.cs`, `Sim/Competition/CompetitionRun.cs` — monde multi-voiles et manches.
- Photon : [tarifs Fusion](https://www.photonengine.com/fusion/pricing), [choix du mode (WebGL)](https://doc.photonengine.com/fusion/v2/fusion-choose), [FAQ PUN 2 (maintenance)](https://doc.photonengine.com/pun/current/troubleshooting/faq).
