# Audit PNJ et commandes — lot V33-AUDIT

Date : 2026-12-06 · Version de référence : v31 (commit `663ab62`) · Statut : **audit seulement**, aucun code, aucun autre fichier modifié.

Sources lues : `CLAUDE.md`, `docs/cahier-des-charges.md` (parties B.4 à B.8, D), `docs/fr/ui-guide.md` (§ 1 à 4), `Sim/World/Npcs.cs`, `Sim/Missions/MissionCatalog.cs`, `Sim/Core/ControlLabels.cs`, `Sim/Flight/FlightControls.cs`, `Game/Play/PlayInput.cs`, `Game/HikeFly/HikeFlyDialog.cs`, `Game/HikeFly/HikeFlyGame.cs` (Interact, noms, options), `Game/HikeFly/NpcFigures.cs`, `Game/Paraglider/FirstPersonView.cs`, `Game/UI/GearPreview.cs`, `Game/UI/MapScreen.cs`, `Game/Competition/CompetitionController.cs`, `Game/World/ValleyBootstrap.cs`, `Sim/World/WorldLayout.cs`, `StreamingAssets/i18n/strings.csv`.

Limites : audit statique (lecture du code et des textes). Rien n'a été joué dans Unity. Les points marqués **(à vérifier en jeu)** sont probables mais non constatés à l'écran.

---

## 0. Résumé

- **21 PNJ** placés dans la vallée (plus Jimena Julez, personnage spécial qui n'est pas placé dans le monde). Note moyenne de plus-value : **2,9 / 5**.
- Les deux pôles forts sont **Théo** (boutique, 5/5) et **Julien** (école, 5/5). Les mieux notés ensuite : Marcel, Hélène (4/5).
- Le contenu est **redondant** : trois mécaniques de « photo de survol » ou de « conseil de site » ou de « objet perdu » sont dupliquées par plusieurs PNJ. Quatre « défis » ne font qu'envelopper des missions déjà présentes au catalogue.
- Côté commandes : le **regard est impossible au clavier seul**, la **photo (O) n'est pas liée à la manette**, les **freins et l'accélérateur n'ont pas de dosage intermédiaire au clavier**, **F** a deux fonctions en compétition, et **I** sert à la fois à plier la voile et à ouvrir le sac. Aucun remappage n'existe.

---

## 1. Plus-value des PNJ

### 1.1 Inventaire

Lieu = point d'intérêt de référence de `Npcs.Places`, distance et angle. Utilité = fréquence réelle d'usage pour le joueur. Note = plus-value /5 (ce que le PNJ apporte au joueur, par rapport à ce que ferait le jeu sans lui).

| # | PNJ (id) | Lieu (distance) | Ce qu'il apporte | Type | Fréquence | Doublon avec | Note /5 |
|---|---|---|---|---|---|---|---|
| 1 | Lucie (`lucie`) | Saint-Aile (18 m) | Matériel de marche : bâtons, crampons, **forfait téléphérique** (indispensable au téléphérique) ; eau à 1 pièce | Service | Une fois (matériel), puis ponctuelle (eau) | Bruno (bâtons), Théo (boutique), Anna et Lima (eau) | 3 |
| 2 | Marcel (`marcel`) | Alpages (60 m) | Cloche perdue : 10 pièces, **carte thermique**, révèle le décollage secret « balcon » | Quête, savoir, secret | Une fois | Aucun (seul à donner la carte thermique) | 4 |
| 3 | Anna (`anna`) | Refuge de la Brise (70 m) | Batterie (+4 pièces) et cordelette : révèle la corniche nord-est (secret) | Échange, secret | Une fois par objet | Lima (troc), Julia (indices) | 3 |
| 4 | Théo (`vendeur`) | Saint-Aile (22 m) | Boutique de vol libre : voiles, vestes, casques, gants ; accueil selon le niveau | Économie (cœur) | À chaque passage | Lucie (matériel) | 5 |
| 5 | Julien (`moniteur`) | Atterrissage du Soaring (150 m) | École : leçons de pilotage et SIV | Apprentissage (cœur) | À chaque leçon | Aucun | 5 |
| 6 | Hélène (`organisateur`) | Saint-Aile (60 m) | Inscriptions aux compétitions, palmarès | Compétition | À chaque compétition | Aucun | 4 |
| 7 | Matylde (`mathilde`) | Crête du Lac (300 m) | Confie un colis à porter à Ramón (6 pièces) | Livraison | Une fois | Nieves (panier), Ramón | 2 |
| 8 | Ramón (`ramon`) | Crête du Lac (45 m) | Conseils de site selon le vent du jour (vent, pièges, meilleure heure) ; reçoit le colis | Conseil, livraison | Répétable | Flavie (conseils), bulletin météo | 3 |
| 9 | Gaspard (`gaspard`) | Pente-école (200 m) | Gant jaune perdu au couloir du Speedfly (5 pièces) | Chasse à l'objet | Une fois | Marcel (cloche), Odile (bague) | 2 |
| 10 | Elena (`elena`) | Cumulus (60 m) | Photo : survol du Pic du Cumulus à moins de 150 m et au moins 60 m au-dessus (8 pièces) | Défi de survol | Une fois | **Sylvain** (même règle, même somme) | 3 |
| 11 | Bruno (`bruno`) | Décollage acro (45 m) | Location de bâtons : 2 pièces, 1 rendue au retour | Service | Ponctuelle | **Lucie** (vend les mêmes bâtons) | 1,5 |
| 12 | Chus (`chus`) | Speedfly (40 m) | Défi : vol de précision Speedfly → pente-école (4 pièces + récompense de mission) | Défi | Une fois | Mission `precision_ecole` déjà au catalogue | 2 |
| 13 | Nieves (`nieves`) | Atterrissage du Cross (230 m) | Barre de céréales (2 pièces) ; chaîne panier → Odile → lettre (8 pièces) | Chaîne, service | Une fois (chaîne), répétable (barre) | Lima (barre) | 3 |
| 14 | Odile (`odile`) | Pente-école des Prés (120 m) | Bague perdue sur le sentier (7 pièces) ; reçoit le panier (6 pièces) et remet la lettre | Chasse, chaîne | Une fois chaque | Gaspard, Marcel | 3 |
| 15 | Sylvain (`sylvain`) | Grand Décollage du Cross (60 m) | Survol du Mont Venturi (8 pièces), à partir de 13 h | Défi de survol | Une fois | **Elena** (quasi identique) | 2 |
| 16 | Chusín (`chusin`) | Saint-Aile (60 m) | Défi hike & fly : à pied jusqu'à la crête du Soaring, décollage, posé (10 pièces) | Défi (`hike_soaring`) | Une fois | Adan, Élias (même mécanique) | 3 |
| 17 | Élias (`elias`) | Alpages (90 m) | Défi : rester 10 minutes en vol (8 pièces) | Défi (`duree_alpages_600`) | Une fois | Mission déjà au catalogue | 3 |
| 18 | Adan (`adan`) | Cumulus (90 m) | Défi : aller-retour Cumulus → Saint-Aile → crête du Soaring (12 pièces) | Défi (`aller_retour_cumulus`) | Une fois | Mission déjà au catalogue | 3 |
| 19 | Julia (`julia`) | Mont Venturi (130 m) | Récit de la vallée ; indice sur les lieux cachés (« suivre le vent ») | Histoire, indice | Répétable | Marcel, Anna (indices secrets) | 3 |
| 20 | Flavie (`flavie`) | Port-Thermique (60 m) | Conseils sur le lac et les vents du col (texte fixe) | Conseil | Répétable | Ramón, bulletin | 2 |
| 21 | Lima (`lima`) | Atterrissage du Lac (60 m) | Troc d'objets de collection : carte postale contre barre, quartz contre gourde | Échange | Tant que l'objet existe | Nieves (barre), Lucie et Anna (eau) | 2 |
| — | Jimena Julez (perso spécial) | Non placée (choisie dans la carte) | Répliques en vol : décollage, thermique, posé, crash (`SPECIAL_LINE_*`) | Personnalité | En vol | — | 4 (ambiance) |

**Moyenne des 21 PNJ : 2,9 / 5.**

### 1.2 Doublons et fusions

| Groupe | PNJ concernés | Constat | Proposition |
|---|---|---|---|
| Photo de survol | Elena, Sylvain | Même règle (moins de 150 m, plus de 60 m au-dessus), même récompense en 8 pièces, même texte de demande | **Fusionner** en un photographe qui propose deux sommets (Cumulus, Venturi). Le survol devient une vraie photo avec la touche O (appareil photo, v32) |
| Bâtons | Lucie, Bruno | Les deux vendent ou louent les mêmes bâtons | **Fusionner** : Lucie loue (1 pièce rendue) et vend. Supprimer Bruno |
| Conseils de site | Ramón, Flavie, bulletin | Trois sources d'information sur le vent et la meilleure heure | **Fusionner** Ramón et Flavie en un conseiller de site qui lit la météo du jour. Le bulletin reste la source unique des chiffres |
| Objets perdus | Marcel, Gaspard, Odile | Même mécanique : trouver un objet sur le terrain, le rapporter | Garder Marcel (cloche, savoir). Option : transformer Gaspard et Odile en un seul « tableau des objets perdus » |
| Défis = missions | Chus, Chusín, Élias, Adan | Chaque défi renvoie à une mission du catalogue (`precision_ecole`, `hike_soaring`, `duree_alpages_600`, `aller_retour_cumulus`). Le PNJ ajoute une récompense, rien de plus | Garder les quatre, mais ajouter un récit propre à chacun (pourquoi ce défi). Sinon, les réunir dans un tableau de défis |
| Livraisons | Matylde, Nieves | Deux chaînes à une ou deux étapes, même principe | Garder Nieves (la chaîne à trois étapes est la plus riche) |
| Eau, barre | Lucie, Anna, Nieves, Lima | Quatre points de vente de consommables à petite valeur | Pas de suppression : le besoin est réel (gourde, barre). Garder l'eau chez Lucie et Anna, la barre chez Nieves |

**Suppressions ou fusions proposées** (pas de suppression brutale, les id restent dans la sauvegarde) :
1. Bruno → fusionné dans Lucie.
2. Sylvain → fusionné dans Elena (ou photographe unique).
3. Flavie → fusionnée dans Ramón.
4. Gaspard (option) → remplacé par un tableau des objets perdus avec Odile.

### 1.3 Ce qui manque à chaque PNJ

Les dialogues sont en une ou deux phrases, sans portrait ni voix, et aucun PNJ n'a de personnalité distincte (Jimena Julez est la seule exception). Les améliorations sont classées par impact.

| PNJ | Ce qui manque | Amélioration 1 | Amélioration 2 | Amélioration 3 |
|---|---|---|---|---|
| Lucie | Récit et personnalité ; lien avec la progression (le téléphérique est vendu, sans explication) | Réunir la location de Bruno | Une remise sur le forfait après le premier téléphérique | Un texte qui s'adapte aux sentiers déjà faits |
| Marcel | Une seule quête ; la carte thermique n'est pas réutilisée | Second indice quand la carte thermique est ouverte | Une petite phrase qui reconnaît la météo du jour | Une récompense répétable (un objet à chercher chaque semaine de jeu) |
| Anna | Deux objets seulement, récompense faible (4 pièces) | Donner le bulletin du jour par la radio (les messages radio existent déjà, `RADIO_STORM`) | Récompense plus forte pour le secret de la corniche | Une question de trajet (« tu vas où ? ») |
| Théo | Pas de conseil sur le choix d'une voile | Option « conseil pour mon niveau » | Aperçu 3D tournable au clavier (voir § 2, boutique) | Mention des voiles déjà essayées |
| Julien | Pas de suivi visible de la progression dans sa fenêtre | Afficher la leçon suivante et le niveau atteint | Une réplique par leçon réussie (comme Jimena Julez) | Lien avec les défis de vol (SIV) |
| Hélène | Pas de rappel des conditions d'inscription | Afficher les meilleurs temps du joueur à côté du palmarès | Indiquer la licence requise dans la liste | Une réplique après une victoire |
| Matylde | Une seule étape ; la règle « fragile, pas avec la gourde » n'est pas visible | Appliquer réellement la règle (le colis s'abîme si la gourde est lourde), ou la retirer du texte | Ajouter un lieu de remise de colis plus parlant | Un petit remerciement dans la carte |
| Ramón | Conseils répétés du bulletin ; aucune personnalité | Fusion avec Flavie (voir § 1.2) | Conseil qui parle du vol du joueur (« tu as décollé à 12 h, le vent a tourné ») | Une phrase d'accueil selon le jour |
| Gaspard | Quête sans lien avec l'avancement ; récompense symbolique | Retirer, ou faire de sa quête un tableau d'objets perdus | Lui donner un nom de lieu plus sensible (le couloir) | Une réplique selon le temps écoulé |
| Elena | Même règle que Sylvain ; le survol n'est pas une vraie photo | Passer à la photo O (défi photo, v32) | Fusion avec Sylvain (deux sommets) | Une photo réussie montrée dans le palmarès |
| Bruno | Quasiment aucune valeur propre (1 pièce de différence) | Fusionner dans Lucie | Si conservé, rendre la location gratuite pour le premier usage | — |
| Chus | Défi identique à un vol de précision déjà au catalogue | Donner un récit (le Speedfly, le couloir) | Récompense en matériel plutôt qu'en pièces | Relier à la boutique (accessoire) |
| Nieves | Chaîne intéressante, mais la barre est un produit de plus | Tenir la chaîne jusqu'à la fête (la lettre décide d'un événement) | Une réplique qui prépare la chaîne suivante | Retirer la barre (Lima suffit) |
| Odile | Bague et panier : deux étapes, pas de récit | Donner le motif de la bague (un souvenir de famille) | Lier la lettre à un événement de la vallée | Lui faire rencontrer Nieves dans le dialogue |
| Sylvain | Doublon d'Elena | Fusionner (voir § 1.2) | Si gardé : l'heure de vol (13 h à 16 h) comme défi, pas comme avertissement | — |
| Chusín | Défi de montée sans récit ; même mécanique qu'Adan et Élias | Récit (la crête du Soaring, l'histoire de Saint-Aile) | Varier : une montée chronométrée | Lier la récompense à la boutique |
| Élias | Défi identique à une mission du catalogue | Récit (un pari entre moniteurs) | Un second défi (vol de 20 minutes) | Réplique sur les thermiques de l'après-midi |
| Adan | Défi d'aller-retour trop proche de la mission `aller_retour_cumulus` | Récit (pourquoi le retour) | Un tracé à suivre sur la carte | Récompense en pièces plus visible |
| Julia | Une seule histoire, deux textes ; pas de suite | Une suite de récits débloquée par les secrets trouvés | Donner la carte des secrets (à la place de la phrase « suivre le vent ») | Une voix ou un ton plus marqué |
| Flavie | Conseils fixes, sans lien avec le jour | Fusion avec Ramón (voir § 1.2) | Ou : phrase qui évolue avec la saison | — |
| Lima | Troc sans histoire ; faible intérêt tant que les objets de collection sont rares | Un tableau des objets de collection avec leur valeur | Récompense rare (une gourde spéciale) | Lier le troc aux secrets |
| Jimena Julez | Personnage spécial sans lieu dans la vallée | Une présence à un point de la vallée (lieu, dialogue) | Des répliques dans les menus | — |

### 1.4 Ce qui manque à la vallée

Constats vérifiés dans le code et les textes :

| Manque | Preuve | Proposition |
|---|---|---|
| Repère des PNJ qui ont une quête ou une récompense en attente | Aucun repère au-dessus des figures (`NpcFigures.cs`, `NpcAnchor.cs`) ; la carte affiche seulement des points de PNJ (`HikeFlyGame.cs` vers la ligne 1443) | Pastille sur la carte et au-dessus du PNJ (**à vérifier en jeu**) |
| Mécanicien ou réparation de l'équipement | Le cahier (B.8) parle d'usure avec impact en vol ; aucune clé `usure` ni réparation dans `strings.csv` | Un atelier (ou Lucie) qui répare la voile usée |
| Sponsor, petite carrière | Le cahier (B.5) prévoit des sponsors légers ; aucune clé `sponsor` dans `strings.csv` | Un agent de sponsor qui propose un contrat par niveau |
| Secouriste pédagogue | Le cahier (B.6) demande des procédures de récupération réelles ; le secours existe (`RESCUE_PACKED`) mais aucun PNJ ne l'enseigne | Un secouriste qui explique la cravate, la vrille, la fermeture |
| Rival ou pilote de référence | Les compétitions ont des IA mais aucun personnage qui les incarne | Un rival qui raconte ses défaites et lance un défi |
| Personnalité commune | Textes en une phrase, pas de voix, pas de portrait ; seule Jimena Julez a des répliques propres | Donner à chaque PNJ une phrase signature et une manière de parler |

---

## 2. Expérience selon le périphérique

Touches et boutons lus dans `Game/Play/PlayInput.cs` (clavier : libellés AZERTY, codes Unity entre parenthèses ; manette : liaisons de `ControlLabels.cs`).

Légende : **OK** = fonctionne sans gêne ; **Pénible** = possible mais lent ou ambigu ; **Impossible** = pas de liaison.

### 2.1 Tableau par action

| Action | (a) Clavier seul | (b) Clavier + souris | (c) Manette | Impossible ou pénible | Amélioration proposée |
|---|---|---|---|---|---|
| Marcher | ZQSD ou flèches (Z, Q, S, D) | Idem | Stick gauche | OK | Option de marche verrouillée sur sentier (longues distances) |
| Courir | Maj, ou Z / Haut au sol (courir et gonfler) | Idem | A, ou stick ↑ au sol | **Pénible** : Z court et gonfle, Maj court ; pas de course verrouillée | Course verrouillée (une touche bascule) |
| Regarder (tourner la tête) | **Impossible** : aucune touche de regard (seule la souris et le stick droit donnent le regard) | Souris, curseur verrouillé en jeu | Stick droit, vitesse fixe 720 px/s | **Impossible au clavier seul** ; la sensibilité du réglage ne vaut que pour la souris | Regard au pavé numérique (8, 2, 4, 6) ; réglage de vitesse pour le stick droit |
| Vue (1re personne, poursuite, 3e personne) | V | V | Clic sur le stick droit (RS) | OK | Aucune |
| Étaler la voile | E | E | X | OK | Rappel à l'écran selon le périphérique (voir § 2.3) |
| Gonfler (tirer les A) | Z / Haut, tenu | Idem | A ou stick ↑ au sol, tenu | **Pénible** : il faut tenir ; pas de bascule | Gonflage en bascule (une pression lance, une autre arrête) |
| Plier la voile | Espace, ou I (maintenu) | Idem | X maintenu | **Conflit** : I plie la voile et ouvre le sac | Garder I pour le sac seul (voir § 3, rang 10) |
| Décoller | E (voile étalée), ou Z pour courir et tirer | Idem | X | OK | Aucune |
| Cobra (décollage à plat dos au vent) | P | P | Select + clic LS | **Pénible** : P n'apparaît dans aucun texte COBRA vérifié (le texte parle d'étaler avec E) | Rappeler P dans l'aide du cobra |
| Freins (gauche, droite) | Q / D ou flèches ; tenu : 60 % ; Maj en plus : 100 % | Idem, plus molette possible | Gâchettes LT / RT (analogique) | **Pénible** : au clavier, pas de dosage entre 60 et 100 % (ni 20 à 50 %) | Molette de souris pour doser ; paliers selon la durée d'appui |
| Freins symétriques | S | S | LT + RT | OK | Aucune |
| Accélérateur | Z / Haut (binaire) | Idem | RB (binaire) | **Pénible** : pas de dosage, ni au clavier ni à la manette | Rampe d'accélérateur (même code que les freins, `FlightControls.cs`) |
| Sellette (poids, épaules) | Q et E (codes `qKey` et `eKey`, touches AZERTY A et E) | Idem | Stick gauche ← / → | **Pénible** sur AZERTY : la sellette gauche (A) est à côté du frein gauche (Q) | Indiquer les deux touches dans l'aide, ou donner la sellette à deux touches plus éloignées |
| Oreilles | B, tenu | Idem | LB, tenu | OK | Aucune |
| Fermetures | X (gauche), C (droite) | Idem | Select + LB, Select + RB | **Pénible** en urgence : deux touches simultanées sur la manette | Une touche seule pour la fermeture dominante |
| Carte | M | M, molette pour zoomer | Select seul | OK | Aucune |
| Sac | I | I (clic en plus) | Select + ↓ | **Conflit** avec plier (I) | Retirer I de « plier » |
| Boutique (acheter, équiper) | Voir Théo : E, puis flèches et Entrée | Clic | Stick, A | OK pour la liste | **Impossible** : l'aperçu 3D ne se tourne ni ne zoome au clavier (`GearPreview.cs` ne lit que la souris et la manette) |
| Dialogues PNJ | E (à moins de 4 m), flèches, Entrée, Échap | Clic | Stick, A, B | OK | Rappel « E : parler » ou « X : parler » selon le périphérique |
| Navette | E aux arrêts ; flèches et Entrée | Clic | Stick, A | OK | Aucune |
| Bus magique | ZQSD (conduite) | Idem | Stick gauche | OK | Afficher les touches de conduite quand le bus est pris (**à vérifier en jeu**) |
| Appareil photo (O) | **O** | **Impossible** : pas de liaison souris | **Impossible** : aucune liaison manette (`PlayInput.cs`, bloc manette) | Les défis photo ne sont pas faisables à la manette | Lier O (Select + Start ou autre combinaison libre) et l'ajouter à `ControlLabels.cs` |
| Menus | Flèches, Entrée, Échap | Clic, molette | Croix ou stick, A, B | OK | Aucune |
| Réglages | Idem menus | Idem | Idem | **Pénible** : la sensibilité ne concerne que la souris ; **impossible** de saisir un code secret ou un nom à la manette (pas de clavier à l'écran trouvé dans `UiKit.cs`) | Sensibilité pour le stick droit ; clavier de saisie à la manette |
| Compétitions | F (avance rapide), G (jusqu'à l'approche) | Idem | Select + Y, Select + X | **Conflit** : F sert aussi à recentrer la caméra (`PlayInput.cs`, `RecentrePressed`) | Déplacer le recentrage (voir § 3, rang 1) |
| Recentrer la caméra | F | F | Select + RS | **Conflit** avec F (compétition) | Idem |
| Aide des touches | F1 (ouvre l'aide détaillée) | Idem | Select + ↑ (H) | **Pénible** : F1 n'existe pas à la manette ; l'aide clavier n'est pas la même | Une aide unique, adaptée au périphérique détecté |
| Remappage | Aucun : les touches sont codées en dur dans `PlayInput.cs` | Idem | Idem | **Impossible** | Table de remappage (voir § 3, rang 7 pour la base) |

### 2.2 Idées d'amélioration transverses

1. **Dosage analogique simulé au clavier** : molette de souris pour les freins et l'accélérateur ; au clavier seul, appui court = 30 %, appui long = 60 %, Maj = 100 % (les rampes existent déjà dans `FlightControls.cs`).
2. **Menus navigables partout** : les menus sont déjà au clavier et à la manette (`UiKit`). À vérifier : les curseurs de réglage (sensibilité, volume) au clavier (**à vérifier en jeu**).
3. **Schéma manette cohérent** : Select sert à quatre familles (carte, raccourcis, recentrage, défis). Une seule légende en bas de l'écran, mise à jour à chaque changement de périphérique.
4. **Rappels contextuels** : la boutique, les dialogues et la navette doivent afficher la touche du périphérique actif. Le mécanisme existe (`Loc.SetPadMode`, `ControlLabels`) ; il n'est pas partout.
5. **Remappage** : aucun. Le plus rentable est une table de liaisons lue au démarrage, avec une version par défaut (AZERTY, QWERTY, manette).

### 2.3 Rappels de touches selon le périphérique (ce qui existe)

- Les libellés de touches suivent la disposition (`Loc.cs`, `{k:x}`) et le dernier périphérique utilisé (`Loc.SetPadMode`).
- Les textes de vol (`HELP_FLIGHT`, `MENU_CONTROLS_FLIGHT`) affichent les touches clavier, et la manette via `{c:...}`.
- Manque : les dialogues de PNJ (`HikeFlyDialog.cs`) et la boutique n'affichent aucune touche d'action, et l'aide de sol ne donne pas la touche P du cobra.

---

## 3. Top 10 des améliorations (impact / effort)

Classement par rapport impact / effort (XS = quelques lignes, S = une journée, M = plusieurs jours).

| Rang | Amélioration | Impact | Effort | Fichiers concernés |
|---|---|---|---|---|
| 1 | Lever le conflit de F (recentrer la caméra et avance rapide en compétition) : recentrer sur une autre touche (ou sur Ctrl) | Moyen | XS | `Game/Play/PlayInput.cs` (`RecentrePressed`), `Game/World/ValleyBootstrap.cs` (ligne 540), `Game/Competition/CompetitionController.cs` (ligne 358) |
| 2 | Regard au clavier seul : pavé numérique (8, 2, 4, 6) ajouté à `MouseDelta`, même vitesse que le stick droit | Élevé (clavier seul) | S | `Game/Play/PlayInput.cs`, `Game/Paraglider/FirstPersonView.cs` (lignes 84 à 100) |
| 3 | Photo O à la manette (une combinaison libre, par exemple Select + Start, à confirmer) et l'ajouter à l'aide | Moyen (défis photo) | XS | `Game/Play/PlayInput.cs` (bloc manette, `ReadPadCombos`), `Game/World/ValleyBootstrap.cs` (ligne 537), `Sim/Core/ControlLabels.cs` |
| 4 | Dosage des freins et de l'accélérateur au clavier (molette, paliers d'appui) et rampe d'accélérateur | Élevé (réalisme, clavier) | M | `Sim/Flight/FlightControls.cs`, `Game/Play/PlayInput.cs` (`Scroll`), `Sim/Core/ControlLabels.cs` |
| 5 | Repère « quête ou récompense en attente » au-dessus des PNJ et sur la carte | Élevé (progression) | M | `Game/HikeFly/NpcFigures.cs`, `Game/HikeFly/NpcAnchor.cs`, `Game/HikeFly/HikeFlyGame.cs` (carte, vers la ligne 1443), `Game/UI/MapScreen.cs` |
| 6 | Rappels de touches selon le périphérique dans les dialogues, la boutique et la navette | Moyen | S | `Game/HikeFly/HikeFlyDialog.cs`, `Game/UI/Loc.cs`, `Game/Play/PlayHud.Vol.cs` (aide F1), `Sim/Core/ControlLabels.cs` |
| 7 | Saisie de texte à la manette (codes secrets, nom du pilote) : clavier à l'écran ou lettres à la croix | Moyen (accessibilité) | M | `Game/UI/UiKit.cs` (`TextEntry`), `Game/UI/MainMenu.Settings.cs`, `Game/UI/TitleScreen.cs` |
| 8 | Sensibilité du regard pour le stick droit (aujourd'hui seule la souris a un réglage) | Moyen | XS | `Game/Paraglider/FirstPersonView.cs` (`StickSpeed`), `Game/UI/GameSettings.cs` (`LookSensitivity`), `StreamingAssets/i18n/strings.csv` (MENU_SENSITIVITY) |
| 9 | Fusion des doublons de PNJ : Elena et Sylvain (photo), Lucie et Bruno (bâtons), Ramón et Flavie (conseils) | Moyen (lisibilité, contenu) | M | `Sim/World/Npcs.cs`, `Game/HikeFly/NpcFigures.cs`, `Sim/World/WorldLayout.cs` (`ClearedNpcs`), `StreamingAssets/i18n/strings.csv`, tests dans `sim-tests/` |
| 10 | Retirer I de « plier la voile » (I = sac seul) et clarifier AZERTY (freins Q, sellette A) dans l'aide | Moyen | XS | `Game/Play/PlayInput.cs` (`PackPressed`, `PackHeld`), `StreamingAssets/i18n/strings.csv` (aides de vol) |

---

## 4. Les trois PNJ les plus faibles

| Rang | PNJ | Note | Raison | Action proposée |
|---|---|---|---|---|
| 1 | Bruno | 1,5 | Vend le même service que Lucie, et ne coûte qu'une pièce de différence | Fusion dans Lucie |
| 2 | Sylvain | 2 | Copie d'Elena (même règle, même récompense) | Fusion dans Elena |
| 3 | Gaspard | 2 | Chasse à l'objet sans lien avec la progression, récompense de 5 pièces | Retirer, ou remplacer par un tableau d'objets perdus |

Égalités à 2 : Matylde, Chus, Flavie, Lima.

---

## 5. Suite possible

- Confirmer en jeu les points marqués **(à vérifier en jeu)** : curseurs de réglage au clavier, bus magique, absence de repère de quête.
- Traduire en espagnol (ES) si le lot passe en jalon documenté (règle C.2 de `CLAUDE.md`).
- Aucun code modifié, aucun commit, aucun processus arrêté.

---

## 6. Fait en v33 (lot V33-PNJ)

Ce qui a été appliqué, par point de la mission. Détail dans `docs/CHANGELOG.md` (entrée « personnages : fusions… »).

| Point | Réalisé | Où |
|---|---|---|
| Repère « quête à faire » | Losange doré au-dessus des PNJ qui ont une mission ou un défi à prendre, ou une remise à faire ; visible à 150 m ; anneau doré sur la carte et légende « Personnage (or : quête à faire) » | `Npcs.HasOpenQuest` (Sim), `NpcFigures.cs`, `RegionMap.cs`, `MapScreen.cs`, `HikeFlyGame.RefreshQuests` |
| Fusion Elena / Sylvain | Sylvain retiré de la vallée ; le survol du Venturi est chez Elena (deux accueils selon ses photos). Drapeaux `venturi_quest` et `overfly_venturi` conservés | `Npcs.cs`, `WorldLayout.cs` |
| Fusion Lucie / Bruno | Location des bâtons chez Lucie (drapeau `poles_rent`). Bruno devient conseiller de décollage : texte du cobra | `Npcs.cs` |
| Fusion Ramón / Flavie | Ramón reçoit les conseils du lac et des vents. Flavie devient secouriste du lac (réserve, 30 m, remballage) | `Npcs.cs` |
| Gaspard | Récompense : gants en cuir offerts (équipement) ; 10 pièces si déjà possédés ; motivation dans l'accueil | `Npcs.cs` |
| Odile | Placée à l'atterrissage des Prés (68 m) | `Npcs.cs` |
| Cloche de Marcel | Déplacée à 800 m de la Crête du Lac, sur le sentier du Balcon caché (le Balcon ne bouge pas) : 49 min de marche depuis l'arrêt de navette du hameau de la Crête (avant : 7,4 h) | `WorldItems.cs`, texte `V33P_MARCEL_*` |
| Chaîne Nieves → Odile → Nieves | 84 min (avant : 2 h 30) | mesure dans `V33NpcTests` |
| Répliques | Accueils propres à Lucie, Marcel, Gaspard, Bruno, Elena, Flavie, Hélène ; 26 clés `V33P_*` en fr, en, es | `strings.csv` |

**Tests** : `sim-tests-world/V33NpcTests.cs` (15 tests : fusions, cloche, chaîne, repère pas à pas, sauvegardes d'avant v33, textes) ; `V26`, `V28`, `V30` et `CompetitionHall` adaptés.

**Limites restantes** :
- Le repère doré de la carte ressemble à l'anneau des décollages : à revoir au jeu.
- Pas de partie jouée : la cloche et la chaîne sont mesurées (Naismith), pas parcourues.
- Document en français seulement (la version espagnole de cet audit n'est pas faite).

---

## 7. Fait en v33 (lot V33-ENIGMES)

Ce qui a été ajouté pour la demande du client : « un personnage pour faire des énigmes pour trouver les codes secrets ». Détail des réponses dans `docs/fr/solutions-enigmes.md` (document pour le client).

| Point | Réalisé | Où |
|---|---|---|
| Nouveau PNJ | Aubin, ermite conteur, cabane en forêt à 220 m au 120° de la Dent de la Brise (hors sentier : 62 m ; environ 24 min de marche d'un arrêt de navette) | `Sim/World/Npcs.cs` (`Places`), `Sim/World/RiddleRules.cs` (`SagePoi`, `SageDistM`, `SageDeg`), `WorldLayout.cs` (`ClearedNpcs`) |
| Repère de quête | Aubin a une quête (énigme à poser ou récompense à prendre) : `Npcs.HasOpenQuest` le signale | `Npcs.IsQuestAction`, `RiddleRules.AddOptions` |
| Carte | PNJ et cabane d'Aubin n'apparaissent qu'après la première conversation | `HikeFlyGame.GreetingKey`, `HikeFlyGame.Markers` |
| Une énigme par code | Cinq énigmes : parapente, bicicleta, arcoiris, bus_magique, kim_possible (ordre de difficulté croissant) | `Sim/World/RiddleRules.cs` (`Chain`) |
| Conditions d'accès | Précédente résolue ; le bus demande un brevet ; kim_possible demande cinq vols posés | `RiddleRules.Unlocked` |
| Aide progressive | Première visite : l'énigme ; deuxième : indice 2 ; troisième : indice 3, le plus direct ; ensuite l'indice 3 se répète. Aucun indice ne donne le code | `RiddleRules.Apply` |
| Récompense | Une fois par code, 2 à 5 pièces, remise à la visite suivante d'Aubin (y compris pour un code trouvé sans lui) | `RiddleRules.Apply` (`riddle_reward`) |
| Réaction | Aubin réagit quand un code a été trouvé | `RiddleRules.Greeting` (clés `V33Q_R<n>_FOUND`) |
| Proposer une réponse | Option dans le dialogue quand une énigme est posée : ouvre une saisie du code (même traitement que Réglages), « Valider » ou Entrée | `RiddleRules.ActionAnswer`, `HikeFlyDialog.OpenAnswer` / `SubmitAnswer` |
| Drapeaux | `found_<code>`, `riddle_<code>` (niveau d'aide), `riddle_paid_<code>`, `riddle_met` ; anciennes sauvegardes couvertes par les drapeaux de codes existants | `RiddleRules`, `SecretCodes.Redeem` |
| Textes | 36 clés `V33Q_` en fr, en, es | `StreamingAssets/i18n/strings.csv` |
| Tests | `sim-tests-world/V33EnigmesTests.cs` (20 tests) ; `V33NpcTests` : « aubin » ajouté aux PNJ à repère | |

**Limites restantes** :
- Captures graphiques (`unity/ChMickair/Captures/v33_enigmes/`) : outil écrit (`Assets/Editor/Captures/V33EnigmesCaptures.cs`), à vérifier au jeu.
- Pas joué dans Unity : la cabane et la clairière sont posées par la chaîne `VillageBuilder`, qu'il faut vérifier à l'écran.
- Document en français seulement (pas de version espagnole de cet audit).
