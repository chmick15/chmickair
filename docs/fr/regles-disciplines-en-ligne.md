# Règles des disciplines en ligne — spécification complète

*Document d'exécution, annexé au kit `docs/fr/multijoueur-branchage.md`. Tout est défini ici : disciplines, règles de manche, scoring, écrans, textes i18n et extensions de config. Le branchage n'a plus qu'à **vérifier et brancher** — aucune décision de conception ne reste à prendre. Règle générale : **le joueur est un concurrent comme les autres** (`CompetitionRun`), récompenses **gelées** en session (aucune pièce écrite), **6 joueurs max** par salle, mêmes météo et graine pour tous.*

---

## 1. Les cinq disciplines

Chaque discipline est **indépendante** : son propre objectif, son propre scoring, ses propres épreuves et son propre HUD. Le lobby les liste comme cinq entrées distinctes.

| # | Discipline | Kind du moteur (`CompetitionKind`) | État |
|---|---|---|---|
| 1 | **Speedfly** | `Race` ou `Precision` (voiles imposées mini-voiles) | nouveau |
| 2 | **Gain d'altitude** | `Altitude` — **nouveau kind = 4** | nouveau |
| 3 | **Slalom** | `Race` (circuit court fermé, tours) | nouveau (paramétrage) |
| 4 | **Soaring** | `Endurance` | existe (`soaring_duree`) |
| 5 | **Précision d'atterrissage** | `Precision` | existe (`precision_soaring`, `precision_serie`) |

Le moteur gère déjà : départ en l'air synchronisé au-dessus du décollage (`CourseSpec.Start`), compte à rebours (`RunPhase.Countdown`), chrono de manche (`RaceS`), plafond (`CourseSpec.CeilingM`), fin de manche quand tout le monde est posé/arrivé **ou** à l'échéance (`TimeLimitS`), plusieurs manches (`CompetitionDef.Rounds`, scores de manche dans `RoundM`), voiles imposées (`WingsOverride`), IA de remplissage (`Roster`), hors-course (`StandingStatus.Dnf`).

### 1.1 Speedfly (mini-voiles)

- **Identité** : discipline à part entière, vole uniquement en **mini-voiles** (`WingsOverride` = modèles Nanard : Brisa, Soar, Mini, Sprint, Volta). Site : `deco_speedfly` (cuisiné en v26).
- **Épreuves** (trois) :
  - **Descente-vitesse** (`Kind = Race`) : du décollage, franchir les portes de descente dans l'ordre puis poser sur l'atterro du site. Score = chrono (plus petit = mieux). Plafond : départ + 300 m. `TimeLimitS` par défaut **120 s** (paramétrable 60–300).
  - **Slalom speedfly** (`Kind = Race`) : circuit fermé serré de portes sur la pente (règles du slalom, § 1.3) en mini-voile. `TimeLimitS` par défaut **90 s**.
  - **Précision speedfly** (`Kind = Precision`) : poser le plus près de la cible du site (règles de la précision, § 1.5). `TimeLimitS` par défaut **120 s**.
- **Fautes** : identiques à la discipline d'origine (porte manquée à repasser ; pas posé en précision = pénalité 100 m).

### 1.2 Gain d'altitude — nouveau kind `Altitude`

- **Objectif** : prendre le plus de hauteur possible au-dessus de l'altitude de départ, dans un temps donné.
- **Score** = `max(Pilot.Position.y) − Course.Start.y`, en **mètres** (plus grand = mieux), arrondi à 0,1 m. Redescendre ne retire rien : c'est le maximum atteint qui compte.
- **Manche** : départ en l'air au-dessus du décollage (moteur commun). La manche finit **pour tout le monde à l'échéance** `TimeLimitS` — ou plus tôt si tous les concurrents sont posés/crashés (score figé au moment de l'arrêt). Un posé volontaire met fin à la manche du concurrent avec le score acquis.
- **Durée** : paramétrable **60–600 s**, défauts proposés au lobby : **3 min (180 s)** et **5 min (300 s)**.
- **Plafond** : aucun (`CeilingM = MaxValue`) — le score étant un maximum, pas d'abus possible.
- **IA** : comportement thermique de l'Endurance (spirales au-dessus du décollage) — même cible `Course.TargetX/Z = décollage`.
- **Implémentation moteur** : `CompetitionRun` suit par concurrent `MaxY` (mis à jour chaque pas en `Running`) ; `EndRound()` fige `e.RoundM.Add(e.MaxY − Course.Start.y)` ; classement trié par gain décroissant. `CompetitionCatalog.Check` : rien à vérifier (pas de POI) ; `Build` : branche `default` existante (tourner autour du décollage) + `CeilingM = MaxValue`.

### 1.3 Slalom

- **Objectif** : boucler un circuit fermé de portes le plus vite possible.
- **Circuit** : 6 à 10 portes serrées (rayon `MissionCatalog.GateRadiusM`, celui du moteur) posées en boucle autour de la crête du site. **Tours** : paramétrable **1–3**, défaut 1.
- **Score** = chrono (plus petit = mieux). Les portes se franchissent **dans l'ordre** (`GateCourse` du moteur) ; une porte manquée invalide le passage : il faut revenir la franchir (le compteur `GatesPassed` n'avance pas).
- **Fin de manche** : circuit bouclé (tous les tours), ou `TimeLimitS` échue → hors-course (`Dnf`), ou posé → `Dnf`. Plafond : départ + 300 m (comme les courses).
- **Implémentation** : `CompetitionDef` du slalom = `Kind = Race`, `GatePois` = portes en boucle, nouveau champ `Laps` (1 défaut ; le `GateCourse` est réinitialisé à chaque tour — le branchage ajoute la boucle : à la complétion, si `lap < Laps`, remise à zéro du compteur et continuation du chrono).

### 1.4 Soaring (vol de pente / durée)

- **Objectif** : rester en l'air le plus longtemps en vol de dynamique sur la crête.
- **Score** = temps en l'air en **secondes** (fixé au posé ou au crash, moteur existant). La manche finit quand tous sont posés **ou** à l'échéance `TimeLimitS` — les retardataires sont classés à leur score du moment.
- **Défauts** : `TimeLimitS` **300 s** (paramétrable 120–600). Événement existant : `soaring_duree` sur `deco_soaring` (préréglage vent établi). En ligne : durée et préréglage sont des choix du lobby (la config de salle les transmet).
- **Plafond** : départ + 250 m (moteur).

### 1.5 Précision d'atterrissage

- **Objectif** : toucher le plus près possible du centre du posé (cible).
- **Score** = distance au centre en **mètres** (plus petit = mieux, 2 décimales). Pas posé avant la fin de manche, posé dur ou sortie du posé : **pénalité 100 m** (`SeriesPenaltyM`, moteur existant). Plafond : départ + 10 m (les IA quittent la thermique et se posent — moteur).
- **Séries** : `Rounds` paramétrable **1–3**, défaut 1 (`precision_serie` en propose déjà). Classement = **somme des distances** des manches jouées ; égalité → meilleure manche.
- **`TimeLimitS`** défaut **180 s** (paramétrable 120–300).

### 1.6 Règles communes à toutes les disciplines

- **Salle** : 6 concurrents max, humains + IA de remplissage confondus. Pseudo saisi à chaque session (jamais écrit sur disque).
- **Départ** : tous en l'air au même tick (`StartTick`), même météo (préréglage + graine + heure) — aucune ressource locale ne peut diverger avant le compte à rebours.
- **Plusieurs manches** : `Rounds` paramétrable 1–3 (toutes disciplines). Entre deux manches : tableau des scores de manche + classement général (écran § 2.6). Une nouvelle manche repart du même décollage, même météo, graine dérivée déterministe (`AttemptSeed(id, level, round)` — existant).
- **Classement général** : **points par manche selon le rang** : 1ᵉʳ = 10, 2ᵉ = 8, 3ᵉ = 6, 4ᵉ = 4, 5ᵉ = 2, 6ᵉ = 1 ; hors-course ou abandon = 0. Total cumulé ; égalité → meilleur score de manche ; sinon ex æquo.
- **Récompenses** : **gelées** — aucune pièce, aucun objet : le tableau final affiche uniquement rangs et points, avec la mention « Récompenses gelées » (`NET_REWARDS_FROZEN`). Le solo garde son économie.
- **Déconnexion** : pilote starvé > 5 s → remplacé par une IA de niveau moyen (son classement continue) ; retour → reprise sur son dernier instantané ; abandon volontaire → `Dnf`, 0 point.
- **Fautes et invalidations** : résumées par discipline ci-dessus ; dans tous les cas un score figé par le moteur est définitif (déterministe, vérifiable par tous les clients via `StateMismatch`).

---

## 2. Écrans (tout est défini — le branchage ne fait que les construire)

### 2.1 Écran de chargement
Affiché dès le lancement de la manche (après le lobby) : nom de l'épreuve + discipline, site, météo du jour (secteur + force), numéro de manche (`Manche 2/3`), barre de progression du chargement de la région (réutiliser le chargement existant). Clé `NET_LOADING` (« Chargement de la manche… » / « Loading the round… » / « Cargando la manga… »). Le chargement se fait **pendant** la salle d'attente si possible (préchargé en fond dès la config reçue) : au « Lancer », seuls le compte à rebours et le fade restent.

### 2.2 Menu multijoueur (lobby)
Entrée « Multijoueur » du menu. Deux colonnes : **Créer** (pseudo → discipline (5) → épreuve → durée / manches / tours / niveau et nombre d'IA) et **Rejoindre** (pseudo → code 6 caractères). Le code s'affiche à la création. Départ impossible si la salle est pleine (`NET_ROOM_FULL`).

### 2.3 Salle d'attente
Code de salle en grand (cliquable = copier), roster 6 cases (pseudo + voile + taille + hôte), état « prêt » par joueur, bouton **Lancer** pour l'hôte seulement, compte à rebours 5 s au lancement (`NET_START_COUNTDOWN`).

### 2.4 HUD de manche — par discipline
| Discipline | Affichage (coin haut-gauche, sous le HUD de vol existant) |
|---|---|
| Descente-vitesse / Slalom speedfly | chrono, porte courante `X/N`, vitesse km/h |
| Gain d'altitude | gain courant en m (+ en live), temps restant |
| Slalom | chrono, porte `X/N`, tour `T/Laps`, temps de référence du 1ᵉʳ |
| Soaring | temps en l'air, vario (m/s), temps restant |
| Précision | distance live au centre de la cible, altitude |

### 2.5 Fin de manche
Tableau : rang, pseudo, score de la manche (unité de la discipline : s / m / m), points de manche. Boutons « Manche suivante » (hôte) / « Attendre l'hôte » si `round < Rounds`, sinon « Classement final ».

### 2.6 Classement final
Rangs cumulés, points totaux, mention `NET_REWARDS_FROZEN`, boutons **Rejouer** (re-crée une salle avec les mêmes réglages) et **Quitter** (retour menu ; `progress.json` inchangé — test hash).

---

## 3. Clés i18n (`game/i18n/strings.csv`, FR / EN / ES — textes prêts à l'emploi)

| Clé | FR | EN | ES |
|---|---|---|---|
| `NET_MENU_NAME` | Multijoueur | Multiplayer | Multijugador |
| `NET_CREATE` | Créer une salle | Create a room | Crear una sala |
| `NET_JOIN` | Rejoindre | Join | Unirse |
| `NET_CODE` | Code de salle | Room code | Código de sala |
| `NET_CODE_INVALID` | Code inconnu | Unknown code | Código desconocido |
| `NET_ROOM_FULL` | Salle pleine (6 max) | Room full (max 6) | Sala llena (máx. 6) |
| `NET_PSEUDO` | Ton pseudo | Your nickname | Tu apodo |
| `NET_WAITING_HOST` | En attente de l'hôte… | Waiting for the host… | Esperando al anfitrión… |
| `NET_READY` | Prêt | Ready | Listo |
| `NET_LAUNCH` | Lancer | Launch | Lanzar |
| `NET_HOST` | Hôte | Host | Anfitrión |
| `NET_START_COUNTDOWN` | Départ dans %d s | Start in %d s | Salida en %d s |
| `NET_LOADING` | Chargement de la manche… | Loading the round… | Cargando la manga… |
| `NET_PLAYER_LEFT` | %d a quitté (remplacé par une IA) | %d left (replaced by an AI) | %d se fue (sustituido por una IA) |
| `NET_RECONNECT` | %d est de retour | %d is back | %d ha vuelto |
| `NET_REWARDS_FROZEN` | Récompenses gelées en ligne | Rewards frozen online | Recompensas congeladas en línea |
| `NET_MODE_FREEFLIGHT` | Vol libre ensemble | Free flight together | Vuelo libre juntos |
| `NET_ROUND_OF` | Manche %d/%d | Round %d/%d | Manga %d/%d |
| `NET_STANDINGS` | Scores de la manche | Round standings | Puntuación de la manga |
| `NET_FINAL_STANDINGS` | Classement final | Final standings | Clasificación final |
| `NET_POINTS` | pts | pts | pts |
| `NET_REPLAY` | Rejouer | Play again | Jugar de nuevo |
| `NET_LEAVE` | Quitter | Leave | Salir |
| `NET_HUD_GATE` | Porte %d/%d | Gate %d/%d | Puerta %d/%d |
| `NET_HUD_LAP` | Tour %d/%d | Lap %d/%d | Vuelta %d/%d |
| `NET_HUD_TIME_LEFT` | Temps restant %d s | Time left %d s | Tiempo restante %d s |
| `NET_HUD_GAIN` | Gain %+.1f m | Gain %+.1f m | Ganancia %+.1f m |
| `NET_HUD_TARGET` | Cible %.1f m | Target %.1f m | Blanco %.1f m |
| `NET_HUD_AIRTIME` | En l'air %d s | Airtime %d s | En el aire %d s |
| `DIS_SPEEDFLY` | Speedfly | Speedfly | Speedfly |
| `DIS_SPEEDFLY_DESC` | Mini-voiles : vitesse, slalom, précision | Mini-wings: speed, slalom, precision | Minivelas: velocidad, slalom, precisión |
| `DIS_ALTITUDE` | Gain d'altitude | Altitude gain | Ganancia de altura |
| `DIS_ALTITUDE_DESC` | Le plus de hauteur en 3 ou 5 min | Most height in 3 or 5 min | La mayor altura en 3 o 5 min |
| `DIS_SLALOM` | Slalom | Slalom | Slalom |
| `DIS_SLALOM_DESC` | Circuit de portes en boucle | Gate loop circuit | Circuito de puertas en bucle |
| `DIS_SOARING` | Soaring | Soaring | Dinámica |
| `DIS_SOARING_DESC` | Rester en l'air le plus longtemps | Stay airborne the longest | Permanecer en el aire el mayor tiempo |
| `DIS_PRECISION` | Précision d'atterrissage | Precision landing | Precisión de aterrizaje |
| `DIS_PRECISION_DESC` | Poser le plus près de la cible | Land closest to the target | Aterrizar lo más cerca del blanco |
| `CP_SPEEDFLY_VITESSE_NAME` | Speedfly — descente-vitesse | Speedfly — downhill dash | Speedfly — bajada rápida |
| `CP_SPEEDFLY_VITESSE_BRIEF` | Portes puis posé, le plus vite possible | Gates then land, as fast as possible | Puertas y aterrizar, lo más rápido posible |
| `CP_SPEEDFLY_SLALOM_NAME` | Speedfly — slalom | Speedfly — slalom | Speedfly — slalom |
| `CP_SPEEDFLY_SLALOM_BRIEF` | Boucle de portes en mini-voile | Gate loop on a mini-wing | Bucle de puertas en minivela |
| `CP_SPEEDFLY_PRECISION_NAME` | Speedfly — précision | Speedfly — precision | Speedfly — precisión |
| `CP_SPEEDFLY_PRECISION_BRIEF` | Posé de précision en mini-voile | Precision landing on a mini-wing | Aterrizaje de precisión en minivela |
| `CP_ALTITUDE_NAME` | Gain d'altitude — %d min | Altitude gain — %d min | Ganancia de altura — %d min |
| `CP_ALTITUDE_BRIEF` | Prends le plus de hauteur avant la fin du chrono | Climb as high as you can before time runs out | Gana la mayor altura antes de que acabe el tiempo |
| `CP_SLALOM_NAME` | Slalom — %d tours | Slalom — %d laps | Slalom — %d vueltas |
| `CP_SLALOM_BRIEF` | Boucle les portes le plus vite possible | Loop the gates as fast as you can | Completa las puertas lo más rápido posible |
| `CP_SOARING_NAME` | Soaring — %d min | Soaring — %d min | Dinámica — %d min |
| `CP_SOARING_BRIEF` | Tiens le plus longtemps dans le vent de la crête | Stay up on the ridge as long as you can | Aguanta lo máximo en el viento de la cresta |

Les clés de l'ancienne liste (`NET_*` de l'étape 6 du kit, `CP_SPEEDFLY_NAME`, `CP_SPEEDFLY_BRIEF`) sont conservées et complétées par ce tableau. Les `%d`/`%.1f` suivent le formatage existant de `strings.csv` (« %s », « %d », « %.1f », « %% » — comme Godot, cf. `Loc.cs` ; pas de `%` nu — cf. correctif école v26).

---

## 4. Extensions de la config de salle (`NetSessionConfig`, JSON déterministe)

| Champ | Type | Défaut | Rôle |
|---|---|---|---|
| `discipline` | string | `"precision"` | id de discipline : `speedfly`, `altitude`, `slalom`, `soaring`, `precision` |
| `event` | string | `""` | id d'épreuve `CompetitionCatalog` (vide = épreuve générée des choix du lobby) |
| `durationS` | int | selon discipline | `TimeLimitS` de la manche (altitude : 180/300 ; bornes § 1) |
| `rounds` | int | 1 | nombre de manches (1–3) |
| `laps` | int | 1 | tours du slalom (1–3) |
| `aiLevel`, `aiCount` | int | Beginner, 3 | IA de remplissage (6 concurrents max) |

Extension rétrocompatible : champs absents = valeurs par défaut (`Decode` existant, try/catch inchangé). Roster inchangé (id, pseudo, voile, taille) + limité à **6** entrées.

**Catalogue** : les épreuves en ligne peuvent réutiliser les 7 événements existants (précision, course, distance, durée) + les nouveaux `speedfly_*`, `altitude_*`, `slalom_*` définis dans `CompetitionCatalog.All()` (`WingsOverride` = Nanard pour le speedfly ; `Preset`/`Hour` repris du préréglage du site, la météo reste graine + heure).

---

## 5. Tests d'acceptation (le branchage les écrit, ils doivent passer)

1. **Catalogue** : `Check` et `Build` valables pour les nouvelles épreuves (speedfly : `WingsOverride` non vide, POI du site existants ; altitude : aucun POI requis, `CeilingM = MaxValue` ; slalom : portes en boucle ≥ 6, `Laps` 1–3).
2. **Score altitude** : à `TimeLimitS` échue, chaque `RoundM` = `max(y) − Start.y` ± 0,1 m ; un concurrent posé plus tôt garde son maximum atteint.
3. **Slalom multi-tours** : `Laps = 2` → le chrono continue après le 1ᵉʳ tour, `GatesPassed` repart de zéro, score = chrono final.
4. **Points** : tableau de 6 → 10/8/6/4/2/1 ; `Rounds = 3` → total = somme ; égalité de total → départage au meilleur score de manche.
5. **Config** : aller-retour `Encode`/`Decode` avec les nouveaux champs ; champs absents → défauts ; roster de 7 refusé.
6. **Économie** : manche complète en ligne → hash de `progress.json` inchangé (test existant de l'étape 5 du kit).
7. **Déterminisme** : même graine + mêmes commandes → mêmes scores de manche sur deux exécutions (tests du socle).

---

## 6. Écarts constatés au branchage (chantier 3, 2026-12-14) — décisions mineures, à valider

1. **Catalogue** : les épreuves en ligne vivent dans `CompetitionCatalog.OnlineEvents()` (`speedfly_vitesse`, `speedfly_slalom`, `speedfly_precision`, `altitude`, `slalom`, `soaring`, `precision`), pas dans `All()` : celui-ci porte inscription, licence et pièces du solo, que la session en ligne ne doit pas voir.
2. **Slalom** : `GateRadiusM` du moteur vaut 400 m, trop large pour un slalom. Les portes sont des cylindres de 60 m (40 m en speedfly) en anneau de 8 portes (rayon 220 m, 140 m en speedfly) autour du décollage ; météo `blue_morning` à 12 h (le préréglage « soaring » donne 10 m/s de vent debout : on n'avance plus).
3. **`CompetitionKind.Altitude = 4`** : `MaxY` initialisé à l'altitude de départ (gain jamais négatif) ; arrondi à 0,1 m ; aucun plafond.
4. **Points** : la règle § 1.6 (10/8/6/4/2/1 par manche) s'applique à toutes les disciplines, **précision en série comprise** (la somme des distances du § 1.5 est remplacée par la somme des points ; la distance sert de score de manche et de départage). Course et slalom : seul un arrivé marque ; précision : seul un posé marque ; durée et gain : le score du moment compte. Abandon : 0.
5. **Textes** : `NET_PLAYER_LEFT` et `NET_RECONNECT` prennent le pseudo (`%s`, pas `%d`). 18 clés ajoutées pour les écrans (`NET_ONLINE_BTN`, `NET_UNAVAILABLE*`, `NET_PSEUDO_REQUIRED`, `NET_DISCIPLINE`, `NET_EVENT`, `NET_DURATION`, `NET_ROUNDS`, `NET_LAPS`, `NET_AI_LEVEL`, `NET_AI_COUNT`, `NET_GHOSTS`, `NET_CREATE_LOCAL`, `NET_LOCAL_INFO`, `NET_JOIN_INFO`, `NET_JOIN_NEEDS_ONLINE`, `NET_NEXT_ROUND`).
6. **Vol libre ensemble** (`NET_MODE_FREEFLIGHT`) : clé présente, mode non construit (pas de classement : à décider avec Fusion).
7. **Mini-voiles du speedfly** : imposées à tous (la voile du pilote est gardée si c'en est une, sinon `Brisa, Soar, Mini, Sprint, Volta` selon la place) ; la voile du joueur local est prêtée pour la manche (`ValleyBootstrap.SetOnlineWing`).
8. **Tests d'acceptation** : les 7 du § 5 sont dans `sim-tests/OnlineNetTests.cs` (`NetAcceptanceTests.T1` à `T7`).
