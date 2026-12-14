# Retours de vol du 2026-12-10 — bugs, refontes et fonctions demandées

> Retours de jeu du client (4 preuves déposées dans `docs/fr/preuves/`). Ce document est la
> consigne du **chantier 7** du `cahier-de-branchage.md`. Règle habituelle : tester → documenter
> → monter ; chaque correction passe par `docs/CHANGELOG.md` ; les quick wins (§ G, B1) peuvent
> être faits avec le chantier 2 (UI/UX), le reste en chantier dédié. Les questions ❓ vont au
> client, on ne décide pas seul.

## 1. Personnage pilote — identité (✅ acté)

- **Nom** : le pilote s'appelle **JIMENA JULEZ** (et non « Nell Vergara » — coquille du retour ; le personnage s'appelait « Nell Varga »
  depuis la v30). **✅ 2026-12-13 : renommé partout** (textes `strings.csv` fr/en/es, code, docs courantes ; les
  jalons et le CHANGELOG historiques gardent l'ancien nom, avec une note).
- **Pas d'âge** : aucune mention d'âge du personnage, nulle part (ce n'est pas important). **✅ 2026-12-13** : « 17 ans » retiré de la fiche (fr/en/es) ; aucun âge ailleurs.
- **Tenue** : style **Kim Possible** — haut noir moulant à col montant, gants noirs, pantalon
  cargo kaki/beige, chaussures baskets, cheveux roux attachés. À appliquer au modèle/pilote
  affiché en jeu (et aux captures promotionnelles le cas échéant). **✅ 2026-12-13 (partiel)** : gants noirs, pantalon
  cargo kaki/beige, col montant moulant du haut noir. **À vérifier à l'écran** : cheveux roux *attachés* (la chevelure
  longue libre de la v32 est inchangée), baskets (chaussures noires actuelles).

## 2. UI/UX — passe complète sur chaque menu (renforce le chantier 2)

- **Preuve `2026-12-10-carte-chevauche-instructions-lecon.jpg`** : la **carte s'affiche au-dessus
  des instructions de leçon** (bas de l'écran de leçon) — deux zones se chevauchent. **B1 ✅ déjà corrigé (V33-RETRY-POSE : panneau de leçon à droite de la mini-carte).** Correction :
  appliquer la charte du chantier 2 (une seule zone par rôle, jamais deux textes au même
  endroit) : la carte et les instructions de leçon doivent occuper des zones distinctes.
- **Passe complète demandée sur TOUS les menus et écrans** : menu principal, options, boutique,
  école, missions, carte, HUD, dialogues, fin de manche — vérifier lecture (lisibilité, tailles,
  contraste), chevauchements, troncatures, navigation au clavier/manette, et cohérence i18n
  FR/EN/ES sur chaque écran. Livrable : liste écran par écran des anomalies + corrections.

## Statut du chantier 7 (2026-12-13)

| § | Statut |
|---|---|
| 3a–3e secours | ✅ code + tests (voir ci-dessous) ; rendu à vérifier à l'écran |
| 4 états du pilote | ✅ machine à états (`PilotPhaseNow`, événements `PilotDown/Recover/Ready`), gardes, couché ≥ 2,5 s ; **lac : récupération rapide** ✅ |
| 1 identité | ✅ nom, âge ; tenue ✅ partielle (voir § 1) |
| 5 leçons à hauteur suffisante | ✅ `LessonHeights` + `LessonStep.MinAglM`, brief, « remonte d'abord » |
| 6 mobile du pilote | 🔜 reporté (pas dans ce lot) |

## 3. Parachute de secours — refonte (prioritaire)

**Retours client du 14/12 (✅ corrigés, rendu à revoir à l'écran)** : coupole « moche / pas toujours visible » → toile pleine à 12 fuseaux, double face, suspentes vers un maillon unique ; « suspentes trop longues » et « vue bizarre » au rangement → la voile principale était posée en repère monde au posé sous secours (bug sim, test ajouté) ; caméra recadrée sur pilote + coupole sous secours. Détails dans `docs/CHANGELOG.md` (2026-12-14).

Verdict client : « c'est de la merde ». Preuve `2026-12-10-secours-ouvert-voile-principale-pendante.jpg` :
secours ouvert au-dessus du pilote alors que **la voile principale reste déployée et pendante**,
pilote incliné anormalement.

- **3a — Ranger le secours** : le rangement du secours ne marche pas correctement — revoir le
  process (état du secours dans la sauvegarde/équipement, remballage au sol uniquement, retour
  d'information clair quand c'est impossible).
- **3b — Lancer le secours** : revoir le process de déclenchement (conditions, animation,
  latence réaliste d'ouverture ~3 s — l'existant `RescueChute` v19 tient 1 s et ouvre en 3 s,
  revoir les seuils et le retour visuel/sonore au lancement).
- **3c — Apparition et rendu** : le secours apparaît mal (position, échelle, suspentes) — revoir
  l'apparition (dôme au-dessus du pilote, oscillation, contrôle directionnel limité).
- **3d — Comportement couplé** : à l'ouverture du secours, la **voile principale doit se
  dégonfler/se détacher** (couloir, traînée qui freine), pas rester pendante au-dessus du
  pilote ; gestion de la descente (pente d'avancement, oscillation) et de l'atterrissage.
- **Réalisé (2026-12-13)** — `RescueChute` : lancer 0,8 s (`Stage.Throw`, coupole non dessinée, message « Secours lancé »,
  statut HUD « SECOURS LANCÉ » puis « OUVERTURE »), gonflage jusqu'à 3 s (`DomeInflationAt` : la coupole sort du sac
  à 1,2 m au-dessus des épaules, monte à 4,6 m et se gonfle), **voile principale qui se dégonfle** en 2,5 s
  (`MainDeflationAt` : écrasée par la vue, elle retombe derrière le pilote, puis n'est plus dessinée), pilote
  **redressé** en 1,5 s (plus d'inclinaison héritée) puis oscillation amortie (`SwayAt`, période 2,8 s, τ 4 s), contrôle
  directionnel limité (freins : 0,35 rad/s au plus, avancée 0,8 m/s). **3a** : `RepackRescueRefusal` donne la raison
  du refus (en vol, déjà rangé, pas posé) ; bug corrigé : un « Recommencer » pendant que le secours était ouvert ou
  posé le laissait ouvert (`Rescue.Reset()` à tout nouveau départ en vol, `PackAway`, et garde dans `Step`) ; maintien de R :
  message dès le début du maintien (`RESCUE_HOLD`). **Reste** : son du lancer (pas de fichier audio dédié), lecture à
  l'écran de la coupole (échelle, suspentes).
- **3e — Cohérence** : aligner avec les évolutions déjà proposées dans `voiles-par-discipline.md`
  (secours dimensionné au poids, `rescue_lite`) ; conserver les 16 tests `RescueChute` et les
  étendre à la refonte. **✅ tests** : les 16 d'origine conservés, 10 ajoutés (`RescueTests`). **Reste** : secours dimensionné
  au poids / `rescue_lite` (chantier voiles, non fait ici).

## 4. États du pilote et incidents (machine à états)

- **Preuve `2026-12-10-suspentes-zone-bleue-voile-remettre.jpg`** et retour : après une chute,
  le pilote **reste parfois couché** ; il peut **essayer de décoller couché** et le parapente
  **s'étire** — mauvaise gestion des événements. Refonte de la machine à états du pilote au sol :
  chute → couché (durée réaliste) → se relève → debout → prêt à gonfler ; **aucun gonflage ni
  décollage possible tant que le pilote n'est pas debout** ; la voile reste rangée/affaissée
  pendant ce temps ; transition propre et testée (événements `PilotDown/Recover/Ready`).
- **Atterrissage dans le lac** : gérer l'amerrissage (froissement, pilote à l'eau, récupération
  — nage vers la rive / téléportation au posé / fin de vol avec reprise au déco) — ✅ **décision client : récupération rapide**
  (pas de nage). **Réalisé (2026-12-13)** : posé sur l'eau (`OnWater`), 3 s plus tard `RecoverToShore` remet le pilote debout
  sur la berge sèche la plus proche (`FindShore`), voile étalée à re-ranger, secours rangé ; messages `EVENT_WATER_*`.
  **Machine à états** : `PilotPhaseNow` (Airborne/Down/Recovering/Ready), événements `PilotDown/PilotRecover/PilotReady`,
  couché au moins `CrashMinDownS` = 2,5 s ; ni étalage, ni relance, ni gonflage tant que le pilote n'est pas debout
  (déjà fait en v33 : `ClearGroundPose`, tests `V33RetryPose*`).

## 5. Leçons — toujours une action, à hauteur suffisante (renforce le § 2 sexies)

- Chaque instant de leçon doit donner **une action claire au joueur** (déjà spécifié : étapes
  vérifiées, prévisualisation, progression en direct).
- **Nouveau** : s'assurer que les actions en vol ne se déclenchent et ne réussissent qu'
  **à une hauteur suffisante** — ajouter une **altitude minimale par étape** (comme `AcroMinAglM`)
  et, au brief, l'affichage de la hauteur requise ; si le pilote descend sous le seuil utile,
  la leçon le dit tôt (« remonte d'abord ») au lieu d'échouer tard. **✅ 2026-12-13** : `Sim/Missions/LessonHeights.cs`
  (fermetures provoquées 100 m, figures 70 m, oreilles 80 m, secours 30 m ; toutes ≥ `AcroMinAglM` + 30 m) ; l'étape
  n'est ni déclenchée (la fermeture n'est pas provoquée) ni validée plus bas ; elle reste « armée » une fois la hauteur atteinte ;
  fiche de la leçon : « Hauteur requise » ; HUD : « Remonte d'abord… ». Tests : `sim-tests-missions/LessonHeightTests.cs`.

## 6. Le mobile du pilote (nouvelle fonction)

Le pilote a un **mobile en jeu** — bouton/objet accessible en vol et au sol — avec des
applications :

- **Photos** : prendre des captures du vol en jeu (mode photo, cadrage, galerie locale) ;
- **Journal de vol** : enregistrer et consulter ses vols (date, site, durée, distance, gain,
  voile) — s'ajoute au `progress.json` ;
- **Options/applications** : accéder aux réglages et outils depuis le mobile ;
- ✅ validé par le client (2026-12-10) : **3 applications seulement** — Photos, Journal de vol,
  Options (carte/météo/radio reportées) ; « photographier des POI » pour missions bonus :
  reporté avec elles.

## 7. Bugs divers (quick wins — à faire avec le chantier 2)

| # | Bug | Correction attendue |
|---|---|---|
| G1 ✅ | **La map ne s'actualise pas quand on la regarde** (corrigé 2026-12-13 : la carte suit le pilote sous la voile, `PlayerPosition`) | rafraîchir le rendu de la carte à l'ouverture et en continu (position pilote, repères) |
| G2 ✅ | **Impossible de changer le volume de la musique** (corrigé 2026-12-13 : clip manquant quand la musique est allumée après coup ; musique des Réglages liée au curseur) | vérifier le réglage → bus audio : le curseur doit agir immédiatement sur musique et sons, persister dans les options |
| G3 ✅ | **Changer de langue ajoute une piste audio sur l'existante** (double musique) (corrigé 2026-12-13 : l'ambiance en vol se tait pendant la musique des Réglages) | le changement de langue recrée le lecteur audio sans détruire l'ancien — détruire/re-démarrer proprement (`InGameMusic`/`TitleMusic`), un seul `AudioSource` actif en toute circonstance |

## 8. Vérifications (faites à l'écriture)

- Preuves déposées : `2026-12-10-suspentes-zone-bleue-voile-remettre.jpg`,
  `2026-12-10-lecon-manche-balisese-voile-surchargee.jpg`,
  `2026-12-10-carte-chevauche-instructions-lecon.jpg`,
  `2026-12-10-secours-ouvert-voile-principale-pendante.jpg` (compressées 1600 px, ≤ 235 Ko).
- Code : `RescueChute` (v19, 16 tests) et `rescue_std` existent ; aucune occurrence de
  « Nell Vergara » dans le dépôt (nom à localiser dans le jeu/les fiches à la correction) ;
  machine à états du pilote à inventorier (`Paraglider.State`, `PilotState`) avant refonte.
- Leçons : les exigences « une action » et « hauteur suffisante » s'ajoutent au § 2 sexies de
  `lecons-ecole-ameliorations.md` (altitude minimale par étape, pattern `AcroMinAglM` existant).
