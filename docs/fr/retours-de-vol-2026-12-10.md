# Retours de vol du 2026-12-10 — bugs, refontes et fonctions demandées

> Retours de jeu du client (4 preuves déposées dans `docs/fr/preuves/`). Ce document est la
> consigne du **chantier 7** du `cahier-de-branchage.md`. Règle habituelle : tester → documenter
> → monter ; chaque correction passe par `docs/CHANGELOG.md` ; les quick wins (§ G, B1) peuvent
> être faits avec le chantier 2 (UI/UX), le reste en chantier dédié. Les questions ❓ vont au
> client, on ne décide pas seul.

## 1. Personnage pilote — identité (✅ acté)

- **Nom** : le pilote s'appelle **JIMENA JULEZ** (et non « Nell Vergara » — ce nom n'existe pas
  dans le dépôt : le chercher là où il apparaît en jeu — scène/préfab, écran de profil, fiches
  itch — et le remplacer partout).
- **Pas d'âge** : aucune mention d'âge du personnage, nulle part (ce n'est pas important).
- **Tenue** : style **Kim Possible** — haut noir moulant à col montant, gants noirs, pantalon
  cargo kaki/beige, chaussures baskets, cheveux roux attachés. À appliquer au modèle/pilote
  affiché en jeu (et aux captures promotionnelles le cas échéant).

## 2. UI/UX — passe complète sur chaque menu (renforce le chantier 2)

- **Preuve `2026-12-10-carte-chevauche-instructions-lecon.jpg`** : la **carte s'affiche au-dessus
  des instructions de leçon** (bas de l'écran de leçon) — deux zones se chevauchent. **B1 ✅ déjà corrigé (V33-RETRY-POSE : panneau de leçon à droite de la mini-carte).** Correction :
  appliquer la charte du chantier 2 (une seule zone par rôle, jamais deux textes au même
  endroit) : la carte et les instructions de leçon doivent occuper des zones distinctes.
- **Passe complète demandée sur TOUS les menus et écrans** : menu principal, options, boutique,
  école, missions, carte, HUD, dialogues, fin de manche — vérifier lecture (lisibilité, tailles,
  contraste), chevauchements, troncatures, navigation au clavier/manette, et cohérence i18n
  FR/EN/ES sur chaque écran. Livrable : liste écran par écran des anomalies + corrections.

## 3. Parachute de secours — refonte (prioritaire)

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
- **3e — Cohérence** : aligner avec les évolutions déjà proposées dans `voiles-par-discipline.md`
  (secours dimensionné au poids, `rescue_lite`) ; conserver les 16 tests `RescueChute` et les
  étendre à la refonte.

## 4. États du pilote et incidents (machine à états)

- **Preuve `2026-12-10-suspentes-zone-bleue-voile-remettre.jpg`** et retour : après une chute,
  le pilote **reste parfois couché** ; il peut **essayer de décoller couché** et le parapente
  **s'étire** — mauvaise gestion des événements. Refonte de la machine à états du pilote au sol :
  chute → couché (durée réaliste) → se relève → debout → prêt à gonfler ; **aucun gonflage ni
  décollage possible tant que le pilote n'est pas debout** ; la voile reste rangée/affaissée
  pendant ce temps ; transition propre et testée (événements `PilotDown/Recover/Ready`).
- **Atterrissage dans le lac** : gérer l'amerrissage (froissement, pilote à l'eau, récupération
  — nage vers la rive / téléportation au posé / fin de vol avec reprise au déco) — ❓ choix du
  client entre nage jouable et récupération rapide.

## 5. Leçons — toujours une action, à hauteur suffisante (renforce le § 2 sexies)

- Chaque instant de leçon doit donner **une action claire au joueur** (déjà spécifié : étapes
  vérifiées, prévisualisation, progression en direct).
- **Nouveau** : s'assurer que les actions en vol ne se déclenchent et ne réussissent qu'
  **à une hauteur suffisante** — ajouter une **altitude minimale par étape** (comme `AcroMinAglM`)
  et, au brief, l'affichage de la hauteur requise ; si le pilote descend sous le seuil utile,
  la leçon le dit tôt (« remonte d'abord ») au lieu d'échouer tard.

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
