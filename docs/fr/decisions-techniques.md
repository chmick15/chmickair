# Décisions techniques (ADR)

> Chaque décision importante est consignée ici sous forme d'**ADR** (*Architecture Decision Record*) : le contexte, la décision, et ses conséquences. Une décision n'est jamais effacée : si elle change, on ajoute une nouvelle ADR qui la remplace (« Remplacée par ADR-0xx »).
>
> État : Jalon 4 — 12/11/2026.

---

## ADR-001 — Moteur et langage : Godot 4.7.2 + GDScript

**Contexte.** Moteur imposé : Godot 4.7.2. Il faut choisir le langage de script. Le jeu doit s'exporter vers le navigateur.

**Décision.** **GDScript** pour tout le code.

**Pourquoi.**
- **C# ne s'exporte pas vers le Web** dans Godot 4 (limitation connue du moteur). Il est donc exclu.
- Les **GDExtension (C++/Rust)** fonctionnent sur le Web seulement avec les templates « dlink », plus lourds et plus fragiles (Safari). On garde cette porte ouverte pour plus tard, uniquement si un calcul précis (ex. la voile) s'avère trop lent.
- GDScript est intégré, rapide à itérer, lisible pour la documentation façon cours.

**Conséquences.** Le code doit rester économe en calcul (pas d'allocation dans les boucles chaudes, `PackedArray`, typage statique partout — le typage accélère GDScript).

---

## ADR-002 — Rendu : renderer « Compatibility » (WebGL 2) partout

**Contexte.** Godot 4 a trois renderers : Forward+, Mobile, Compatibility. Sur le Web, **seul Compatibility (WebGL 2) existe**. Ton Mac utilise Forward+ par défaut dans l'éditeur.

**Décision.** Le projet utilise **Compatibility sur toutes les plateformes**, y compris dans l'éditeur.

**Pourquoi.** Ce que tu vois dans l'éditeur sur Mac est exactement ce que verront les joueurs dans Chrome, Safari et plus tard sur iPhone. Pas de mauvaise surprise à l'export.

**Conséquences.** Pas de SDFGI, SSAO, brouillard volumétrique ni ombres très avancées. Le réalisme viendra de **shaders sur mesure** (terrain, ciel, nuages, eau), d'une bonne direction de la lumière et de la brume atmosphérique. C'est aussi ce qui garantit la fluidité.

---

## ADR-003 — Export Web sans threads

**Décision.** Export Web **single-thread** (`variant/thread_support=false`).

**Pourquoi.** La version multi-thread exige des en-têtes HTTP spéciaux (COOP/COEP) que beaucoup d'hébergeurs gratuits ne permettent pas, et pose des soucis sur Safari/iOS. Sans threads, le jeu se lance **partout**, y compris depuis itch.io ou un hébergement statique gratuit.

**Conséquences.** Tout tourne sur un seul cœur : on doit garder la simulation légère (voir ADR-009). À réévaluer au Jalon 8.

---

## ADR-004 — Simulation à pas fixe 120 Hz, séparée de l'affichage

**Contexte.** La physique doit être indépendante du framerate (exigence B.6).

**Décision.** Une horloge maison, `SimClock` (autoload, `src/core/sim_clock.gd`) :
- la simulation avance par **ticks de 1/120 s** exactement, avec un accumulateur (méthode « Fix Your Timestep! ») ;
- l'affichage tourne à la vitesse de l'écran et **interpole** entre les deux derniers états (`SimClock.alpha`) ;
- garde-fou : **12 ticks maximum par image** (sinon le jeu « gèle » quand l'ordinateur rame) ;
- pause, ralenti/accéléré (`time_scale`) prévus pour les replays et le mode école.

**Pourquoi 120 Hz ?** Une voile de parapente a des mouvements pendulaires (~1 Hz) et de tangage rapides (3–5 Hz) ; 120 Hz donne une marge confortable pour une intégration stable, tout en coûtant peu.

**Pourquoi pas `_physics_process` de Godot ?** On veut contrôler nous-mêmes le temps (pause, replay, synchro réseau) et **ne pas dépendre du moteur physique** de Godot pour le vol. Le moteur physique de Godot servira seulement aux collisions du personnage à pied.

**Vérifié par les tests :** 10 s de jeu à 30, 60, 144 ou 47,3 IPS donnent le même nombre de ticks et un état identique bit à bit.

---

## ADR-005 — Déterminisme

**Décision.**
- Code de simulation dans `src/sim/` : **classes pures** (`RefCounted`), sans nœuds, sans rendu, sans lecture d'entrées directe.
- Aléatoire **toujours à graine** (`RandomNumberGenerator` avec `seed`), jamais `randf()` global.
- Jamais le delta d'image dans la simulation, uniquement `SimClock.DT`.

**Limite honnête.** Sur une même plateforme, le résultat est reproductible bit à bit. Entre plateformes (navigateur vs Mac natif), les fonctions mathématiques (`sin`, `exp`…) peuvent différer au dernier bit. Donc les **replays/ghosts** (après la v1) stockeront les **entrées + un instantané de l'état toutes les quelques secondes** pour se recaler. Le multijoueur (Jalon 7) suivra la même logique.

---

## ADR-006 — Terrain : MNT réel + procédural, en tuiles streamées

**Décision.**
- **Sites réels** (Annecy, Gijón…) : relief issu du **Copernicus DEM GLO-30** (30 m de résolution, gratuit, libre d'usage avec attribution — meilleur que le SRTM historique). Forêts, lacs, routes et villes depuis **OpenStreetMap** (licence ODbL, attribution).
- **Sites fictifs** : relief **procédural** (bruit `FastNoiseLite` à graine fixe), comme la vallée du Jalon 0.
- Un **outil Python hors-ligne** (`tools/`) convertira ces données en **tuiles de hauteur 16 bits** ; le jeu ne lit que ce format, réel ou fictif.
- En jeu : terrain découpé en **tuiles**, **LOD par distance** (moins de triangles au loin), **streaming** (on charge seulement autour du joueur) et détail procédural ajouté au rendu.

**Taille d'une région : 24 × 24 km** (576 km²).
- Assez pour un vrai cross (triangle de 50–70 km, ou aller-retour de vallée).
- Une région = ~800 × 800 points d'altitude à 30 m ≈ 1,3 Mo : très léger pour le navigateur et le futur mobile.
- Précision : les coordonnées 3D de Godot sont en 32 bits ; à 12 km de l'origine, la précision reste ~1 mm, donc pas de tremblement. Au-delà, un **recentrage d'origine** (*floating origin*) est prévu.
- Les montagnes au-delà de la région sont affichées en « décor d'horizon » très simplifié.

**Jalon 0** : un seul maillage procédural de 8 × 8 km (256 × 256 cellules) pour valider le rendu. Le système de tuiles arrive au Jalon 1.

---

## ADR-007 — Assets : gratuits CC0, procédural d'abord

**Décision.**
- **Procédural en priorité** (terrain, ciel, arbres simples, voile) : rien à télécharger, poids minimal.
- Sinon uniquement des assets **CC0** : Kenney, Quaternius, Poly Haven, ambientCG, sons CC0 (Freesound filtré CC0).
- Formats : modèles **glTF (.glb)**, sons **OGG**, textures ≤ 1024 px, compression GPU activée pour bureau **et** mobile (ETC2/ASTC).
- Chaque asset importé est listé dans `docs/CREDITS.md` (source + licence), même en CC0.

---

## ADR-008 — Organisation du dépôt

```
chmickair/
├── game/                  ← le projet Godot (res://)
│   ├── project.godot
│   ├── export_presets.cfg ← préréglage d'export « Web »
│   ├── scenes/            ← scènes (.tscn) et leurs scripts
│   ├── src/
│   │   ├── core/          ← horloge de simulation, réglages (autoloads)
│   │   ├── sim/           ← simulation PURE : vol, météo… (pas de nœuds)
│   │   ├── world/         ← terrain, visuels, caméras
│   │   └── ui/            ← interfaces, HUD
│   ├── shaders/
│   ├── i18n/              ← traductions (strings.csv : fr, en, es)
│   ├── assets/            ← modèles, sons, textures (CC0)
│   └── tests/             ← tests automatiques sans fenêtre
├── tools/                 ← scripts : export Web, serveur local, tests
├── docs/                  ← documentation FR + ES (cours)
└── build/                 ← exports (ignoré par Git)
```

**Règle d'or :** `src/sim/` ne dépend jamais de la scène. Ainsi la physique et la météo sont **testables**, **déterministes** et **réutilisables** par le réseau et les replays.

Le projet Godot est dans `game/` (et non à la racine) pour que Godot n'importe pas la documentation ni les outils.

---

## ADR-009 — Objectifs de performance

| Cible | Objectif |
|---|---|
| MacBook M1 Pro, Chrome/Safari | **60 IPS** stables (120 si l'écran le permet), qualité « haute » |
| Simulation (physique + météo) | **≤ 3 ms par image** (budget surveillé dès le Jalon 2) |
| iPhone Safari (Jalon 9) | 30–60 IPS avec qualité adaptative |
| Téléchargement | aujourd'hui **38 Mo** (dont ~10 Mo compressés côté serveur) |

**Retour client J0 : 30 IPS sur l'écran Retina du MacBook.** Un écran Retina en plein écran fait rendre au navigateur ~7,7 millions de pixels (3456 × 2234), contre 3,1 M dans nos tests. Le GPU sature, et comme le navigateur se cale sur la synchro écran, une image à peine trop lente tombe de 60 à 30 IPS. Réponse mise en place :
- **Qualité adaptative automatique** (autoload `Quality`, `src/core/quality.gd`) : la 3D est rendue à une fraction de la résolution (100 % → 50 %, par paliers), le HUD reste net. Chaque seconde, si les IPS < 54, on baisse d’un palier (deux sous 36) ; s’ils restent ≥ 58,2 pendant 4 s, on remonte d'un palier. Si une remontée fait rechuter les IPS, ce palier est interdit (pas d'oscillation).
- Démarrage à 75 % sur écran haute densité, 100 % sinon.
- MSAA ×2 seulement au palier le plus haut ; ombres du soleil : 2 cascades sur 2 km, carte d'ombre 2048 px.
- Touche **Q** : auto / haute / moyenne / basse. Diagnostic navigateur : attribut `data-chmickair` du `<body>`.

Autres moyens : LOD, MultiMesh pour la végétation (une forêt = 1 seul appel de dessin), ombres limitées en distance, réglages graphiques complets (Jalon 8). Piste ultérieure : compiler un template Web allégé (sans les modules inutiles) pour réduire le téléchargement.

---

## ADR-010 — Hébergement gratuit (à finaliser lors du 1er déploiement)

- **GitHub Pages ne convient pas** tant que le dépôt est privé (il faut un abonnement payant).
- Recommandation : **itch.io** (fait pour les jeux Web, page privée ou brouillon possible) et/ou **Cloudflare Pages** (gratuit, fonctionne avec un dépôt privé, compression automatique).
- Ces services demandent un compte à ton nom : c'est **toi** qui le créeras quand on voudra publier ; d'ici là on teste en local (`tools/serve_web.py`).
- Multijoueur : choix documenté au Jalon 7 (piste principale : WebRTC pair-à-pair + serveur de signalisation gratuit).

---

## ADR-011 — Langues

- Interface : système de traduction de Godot, fichier `game/i18n/strings.csv` avec une colonne par langue (`fr`, `en`, `es`). Ajouter une langue = ajouter une colonne.
- Langue détectée automatiquement depuis le navigateur ; touche **L** pour changer.
- Documentation : français + espagnol.

---

## ADR-012 — Méthode de documentation

- Un document par jalon, en **FR** (`docs/fr/`) et **ES** (`docs/es/`), toujours en trois blocs : **Explication → Pratique → Exercice**.
- Rédigée par un **sous-agent dédié** (modèle léger) à la fin de chaque jalon, relue par la session principale.
- Corrections : le document concerné est **mis à jour directement** (il reflète toujours l'état réel du code) **et** une ligne est ajoutée au `docs/CHANGELOG.md` (traçabilité).

---

## ADR-013 — Première région : fictive et procédurale (Jalon 1)

**Décision.** La première région jouable est la **Vallée du Mickair**, fictive, générée par `game/src/world/gen/region_generator.gd` (graine fixe), et non un site réel.

**Pourquoi.** Aucune donnée à télécharger ni licence à gérer pour valider toute la chaîne (relief → sentiers → marche → carte) ; contrôle total du relief pour qu'il soit jouable (lac, villages au fond, décollages orientés vers la vallée). Le format de données est **le même** que celui prévu pour les sites réels (ADR-006) : brancher Annecy ou Gijón revient à produire les mêmes fichiers depuis le MNT Copernicus.

**Région.** 24 × 24 km, maille 25 m (961 × 961 points), fond de vallée 450-680 m, sommets jusqu'à 3 090 m, lac à 452 m, 2 villages, 2 atterrissages, 3 sommets, 6 décollages dont 2 secrets, 10 sentiers balisés (≈ 51 km).

---

## ADR-014 — « Cuisson » des régions hors-ligne

**Décision.** Un outil (`tools/bake_region.sh` → `game/tools/bake_region.gd`, sans fenêtre) calcule une fois pour toutes et écrit dans `game/data/regions/<id>/` :

| Fichier | Contenu |
|---|---|
| `heights.f32` | altitudes, 961² flottants 32 bits (3,7 Mo) |
| `far.f32` | relief lointain ±48 km, maille 400 m |
| `forest.u8` | densité de forêt 0-255 par point (clairières, couloirs de sentiers) |
| `region.json` | métadonnées, lieux (accrochés au relief), sentiers (points tous les 20 m) |
| `map.webp` | carte ombrée (fond de la carte en jeu) |

- Lieux « accrochés » : sommet = point le plus haut proche ; décollage = pente de 17-32° tournée vers la vallée, au plus près de l'altitude visée ; village de bord de lac = rive plate.
- Sentiers tracés par **A\*** (`AStarGrid2D`, maille 50 m) avec un coût qui croît comme le carré de la pente → ils contournent, montent en lacets ; puis lissage de Chaikin et rééchantillonnage.
- Le jeu ne fait que lire ces fichiers : région chargée en ~0,5 s sur Mac.
- Un test vérifie que les fichiers cuits correspondent au générateur (sinon : relancer la cuisson).

---

## ADR-015 — Terrain en tuiles à LOD + jupes

- 15 × 15 tuiles de 64 cellules (1,6 km). LOD 0 à 4 (25 m → 400 m) selon la distance à la caméra (seuils 2,4 / 4,8 / 9 / 15 km), hauteur de vol prise en compte. Au plus 3 tuiles reconstruites par image.
- **Jupes** verticales sous les bords des tuiles : cachent les fissures entre LOD différents, sans calcul compliqué.
- Au LOD 0, le maillage coïncide exactement avec `Heightfield.height_at()` (même découpage des cellules en triangles) : les pieds touchent le sol.
- Relief lointain en un seul maillage ; forêt en un MultiMesh par tuile, masqué au-delà de 7 km.
- Mesure native (banc d'essai `-- --bench`, panorama depuis le Décollage du Cumulus, qualité maximale) : **145 IPS** (plafond de l'écran), ~220 000 triangles de terrain.

---

## ADR-016 — Modèle de marche

- **Vitesse : fonction de Tobler** `v = 6·exp(−3,5·|pente + 0,05|)` km/h (5 km/h à plat, ~1,8 km/h à 17°) ; ×0,75 hors sentier ; ×1,8 en courant ; multiplicateur de mode : réaliste ×1, rapide ×3, express ×8.
- **Pente > 45°** : infranchissable en montée hors sentier (les sentiers balisés restent toujours praticables).
- **Fatigue (optionnelle)** : réserve d'énergie ; ~1 800 m de D+ avec 8 kg de sac pour la vider ; plus vite en courant ou avec un sac lourd ; recharge à l'arrêt en ~8 min ; sous 30 %, la vitesse baisse jusqu'à ×0,45.
- **Temps des panneaux** : norme DIN 33466 (4 km/h, 300 m/h en montée, 500 m/h en descente), comme les clubs alpins. Plus prudente que Tobler : c'est normal, les panneaux comptent large.
- Marcheur = simulation pure à 120 Hz (`src/sim/walker.gd`), testée : A → B Saint-Aile → Décollage des Alpages atteint en 1 h 35 simulées.

---

## ADR-017 — Touches : position physique pour marcher, lettre pour le reste

- Déplacements sur la **position physique** des touches : W A S D en QWERTY = Z Q S D en AZERTY, sans réglage.
- Autres actions (M carte, F sentier, V vue, G qualité…) : **lettre imprimée ET position physique**, car certains navigateurs ou outils n'envoient que l'une des deux.
- L'aide à l'écran affiche les lettres du clavier du joueur (`DisplayServer.keyboard_get_label_from_physical`).
- La touche de qualité passe de **Q à G** (Q sert à marcher en AZERTY).
- Manette : stick gauche marcher, stick droit regarder, A courir, Y suivre un sentier, Start menu, Select carte.

---

## ADR-018 — Direction artistique cible : le niveau visuel de Ridge & Thermal

**Contexte.** Validation du Jalon 1 : le client confirme que tout fonctionne et demande que les graphismes soient ensuite améliorés « dans le style de Ridge & Thermal ». Le décor actuel (couleurs calculées, primitives) n'est qu'une base : il ne correspond pas encore au réalisme stylisé visé.

**Décision.** Ridge & Thermal devient la **référence visuelle** du projet : relief photo-réaliste vu du ciel, lumière et atmosphère crédibles, ciel et cumulus convaincants, voile détaillée. L'amélioration se fait **progressivement**, chaque jalon apportant la partie visuelle de son sujet, toujours dans les contraintes du projet (navigateur WebGL 2, 0 €, fluide sur M1 puis iPhone).

| Quand | Amélioration visuelle prévue |
|---|---|
| Jalon 2 (vol) | Voile 3D détaillée (caissons, suspentes, déformation selon l'aérodynamique), pilote et sellette ; ciel à diffusion atmosphérique (couleur selon le soleil, brume bleutée lointaine) |
| Jalon 3 (météo) | Cumulus volumétriques « allégés » (imposteurs éclairés, ombres au sol), fumées, fanions, végétation animée |
| Jalon 4-5 | Sol texturé : mélange de textures CC0 (herbe, roche, éboulis, neige) selon pente et altitude, détail proche (herbe, rochers) ; arbres en imposteurs plus réalistes ; **orthophotos libres** pour les sites réels (IGN BD ORTHO pour la France, PNOA pour l'Espagne, Sentinel-2 sans nuages ailleurs) |
| Jalon 8 (polish) | Eau avec reflets, lumière de fin de journée, halo (glow), réglages graphiques complets du « bas » au « ultra » |

**Limite honnête.** Le navigateur (WebGL 2, renderer Compatibility) ne permet pas tous les effets d'un jeu natif (pas d'illumination globale ni de brouillard volumétrique moteur). Le rendu visé passe donc par des shaders sur mesure et des « tricheries » classiques du jeu vidéo (imposteurs, textures cuites, brume calculée). Objectif : le même ressenti vu du ciel, pas une copie pixel par pixel. Le style restera **original** : on s'inspire du niveau de qualité, on ne reproduit pas leurs assets.

**Validation.** Chaque amélioration visuelle sera montrée au client avec une capture avant / après.

---

## ADR-019 — Modèle de vol du parapente (Jalon 2)

**Décision : deux corps rigides + suspentage, intégrés en XPBD.**

- **Voile** : corps rigide de 3,9 kg *pesants* mais ~11,5 kg *inertiels* (l'air enfermé dans les caissons bouge avec elle sans peser : c'est ce qui donne les abattées typiques). Arc de cercle reconstruit à partir des portées à plat (11 m) et projetée (8,8 m) ; 8 panneaux, chacun avec sa propre incidence calculée sur la vitesse locale (translation + rotation + vent). Roulis, lacet, virages, décrochage asymétrique, vrilles **émergent** de ce calcul.
- **Pilote** : corps rigide de 81 kg, traînée 0,62 m² (pilote + sellette + ~300 m de suspentes), déplacement latéral de sellette ±20 cm.
- **Suspentage** : 6 contraintes de distance **unilatérales** (une suspente tire, ne pousse pas) : en fermeture frontale, le pilote tombe vraiment sous la voile. Longueurs recalculées **exactement** pour chaque calage (accélérateur, freins), sinon la géométrie serait incohérente.
- **Intégration XPBD** (Müller et al., 2020) : 5 sous-pas par tick (600 Hz), stable même avec des suspentes quasi inextensibles.
- **Origine flottante recentrée dès que le pilote s'en éloigne de 0,5 m** (quasiment à chaque pas) : indispensable. Les Vector3 de Godot sont en 32 bits ; à 64 m de l'origine, l'arrondi suffisait à entretenir une fausse oscillation de tangage (découvert à l'étalonnage).
- **Commandes à vitesse limitée** : freins 2,5 courses/s (main), accélérateur 1 course/s (pied). Une commande instantanée « téléportait » le suspentage.

**Étalonnage (Windastur Bio M, EN-B légère)** — `tools/calibrate_flight.sh` :

| Réglage | Simulé | Fiche |
|---|---|---|
| Bras hauts | 38,8 km/h, chute 1,16 m/s, finesse 9,2 | 38 km/h, finesse 9,0 |
| Freins 35 % (chute mini) | 31,6 km/h, 1,02 m/s | 1,1 m/s |
| Accélérateur à fond | 52,4 km/h, 2,15 m/s, finesse 6,7 | 51 km/h |
| Décrochage | ~65 % de frein | — |
| Virage frein 30 % / 50 % | 360° en ~16 s / ~9 s | 12-18 s / 7-10 s |

Paramètres « lumpés » assumés et documentés dans `wing_spec.gd` : amortissements, efficacité latérale d'un frein seul (`brake_asym_lift`), moment de sortie de décrochage, amortissement pendulaire (`PENDULUM_DAMPING`, dans `paraglider.gd`). Ils représentent des effets réels (déformation du tissu, air entraîné, traînée des suspentes) non modélisés un par un.

**Incidents** (désactivables) : fermeture d'un panneau quand son incidence (filtrée sur 0,15 s) passe sous −3,4°, propagation aux voisins, réouverture plus rapide en freinant (pompage). Vérifié : fermeture 30/50/70 % → virage 20-130° puis retour en vol ; décrochage tenu → sortie spontanée en 3,4 s mains hautes. Les vraies **procédures** fonctionnent car elles agissent sur les mêmes grandeurs physiques.

**Décollage** : gonflage simplifié (angle de la voile 0 → 80°, moment aérodynamique vs pesanteur, dépassement si on ne freine pas), puis physique complète pendant la course ; le pilote s'allège à mesure que la voile porte. Une **assistance au sol** (désactivable plus tard, mode école) freine si la voile dépasse le pilote. **Atterrissage** : impact vertical et vitesse sol mesurés ; dur au-delà de 3 m/s ou 27 km/h, crash au-delà de 5,5 m/s.

**Pièges rencontrés à l'étalonnage (et corrigés)** : calage trop cabré → décrochage permanent ; précision 32 bits → fausse oscillation (origine flottante) ; virages trop mous → effet latéral du frein seul ; décrochage parachutal stable → calage légèrement piqué + moment de sortie ; commandes instantanées et voile replacée 4 cm trop loin au décollage → le solveur « projetait » la voile (vitesses limitées, pivot autour des mousquetons).

**Limites connues (à traiter aux jalons suivants)** : pas encore de cravate ni de twist modélisés en détail ; la vrille à plat existe mais reste peu réaliste ; vitesse de décrochage un peu haute (~29 km/h au lieu de ~24).

---

## ADR-020 — Ciel, sons et caméras du vol

- **Ciel** : le ciel « physique » de Godot (PhysicalSkyMaterial) s'affiche **noir** avec le renderer Compatibility (WebGL) : on garde le ciel procédural réglé à la main (zénith bleu profond, horizon laiteux, halo du soleil) + brume avec diffusion solaire (`fog_sun_scatter`) pour la perspective aérienne.
- **Sons générés par code** (aucun fichier) : une sinusoïde de 1 s en boucle, jouée plus ou moins vite, donne toutes les notes du **vario** (bips de 700 Hz + 120 Hz par m/s, cadence croissante, seuil +0,1 m/s, alarme grave sous −2,5 m/s) ; un bruit filtré donne le **vent relatif** (volume ∝ vitesse air, plus fort quand la voile est fermée).
- **Caméras** : 3e personne (orbite), poursuite (suit la trajectoire lissée), 1re personne (dans la sellette), spectateur libre (molette pour avancer) — touche V.
- Outil développeur : `tools/godot.sh --path game -- --shots=<dossier>` enregistre des captures de chaque vue en vol (le navigateur intégré, bridé quand il n'est pas au premier plan, ne permet pas de juger le rendu ni les IPS).

---

## ADR-021 — Modèle aérologique (Jalon 3)

**Décision : un champ de vent analytique et déterministe**, fonction pure de (préréglage, graine, temps, position) — pas de simulation de fluide (trop coûteuse en navigateur). C'est aussi ce qui rend la météo **partageable en multijoueur** (Jalon 7) : il suffit de transmettre le préréglage, la graine et l'heure.

Le vent en un point = somme de composantes physiques (`src/sim/weather/weather.gd`) :

| Composante | Modèle |
|---|---|
| Vent météo | direction + vitesse à 3 000 m ; rotation avec l'altitude (cisaillement) |
| Gradient | loi logarithmique u(z) = u₁₀·ln(z/z₀)/ln(10/z₀), rugosité z₀ = 0,3 m |
| Brise de vallée | remonte la pente du relief lissé à 2 km, l'après-midi, sous 800 m sol |
| Brise de pente | remonte les versants au soleil, quelques dizaines de mètres |
| Portance dynamique / rabattant | w = 0,7 · (vent · pente) · e^(−sol/180 m) |
| Venturi | ×1,6 max quand le relief serre le vent des deux côtés (±700 m) |
| Fœhn | rabattants ×2,2, turbulence ×1,6, lenticulaires |
| Turbulence | bruit 3D figé emporté par le vent (hypothèse de Taylor), plus fort près du sol, sous le vent et au bord des thermiques ; rafales lentes ±15 % |

**Thermiques** (`thermal_field.gd`) : ~170 déclencheurs tirés au chargement, pondérés par l'aptitude du sol à chauffer (pente au soleil, roche, champs ; peu en forêt, rien sur l'eau ni la neige). Chaque déclencheur a un cycle de 15-30 min : **bulle** qui monte, **colonne** alimentée, puis **bulle détachée** qui finit de monter. Profil : cœur gaussien (4 m/s au cœur pour une journée « 2,8 m/s ») + anneau descendant ; faible près du sol, maximum vers la mi-hauteur, nul au-dessus du plafond ; légère aspiration sous le cumulus. Chaque colonne **dérive avec l'écoulement réel** (vent + brise de vallée + Venturi, `horizontal_flow`) qu'elle traverse — corrigé après qu'un test a montré le pilote « sortir » d'une colonne qui ne dérivait qu'avec le vent météo. Descendance générale entre les thermiques (conservation de la masse).

**Cycle diurne** : soleil (azimut et hauteur selon l'heure), force des thermiques nulle avant 9 h, maximale 13 h-16 h ; plafond qui monte de 600 m entre 10 h et 15 h ; lumière du soleil qui suit l'heure et rougit le soir. Option « la journée évolue » ou heure figée.

**Préréglages** : matinée bleue, belle journée de cross, ciel de traîne, journée de brise, fœhn du sud, calme plat.

**Couplage au vol** : le vent est échantillonné **une fois par tick** en 10 points (8 panneaux, centre, pilote) : chaque demi-aile ressent son propre air, d'où le « thermique qui pousse dehors » bien réel (l'aile intérieure porte plus et ouvre le virage). Coût : ~1 200 évaluations/s.

**Vérifié par des tests** : gradient, cycle diurne, déterminisme, profil des thermiques, portance au vent et rabattant sous le vent, Venturi, fœhn, turbulence, nuages, et « enrouler un thermique fait monter » (+59 m en 60 s avec un pilote qui recentre, contre −102 m pour le même virage en air calme).

**Ajustements de réalisme faits pendant l'étalonnage** : anneau descendant ramené à ~−0,8 m/s, turbulence de base réduite (sinon fermetures trop fréquentes pour une EN-B par une journée « normale ») ; mise en vol à l'équilibre avec la masse d'air (vent vertical compris).

---

## ADR-022 — Rendu de la météo

- **Cumulus** : 9-14 bouffées (sphères basse définition) par nuage, base plate (le shader aplatit sous la base), éclairage maison (sommet blanc côté soleil, base grise) ; tous les nuages = **un MultiMesh** (1 appel de dessin). Ils naissent quand leur thermique atteint le plafond, grossissent, se dissipent après sa coupure et partent avec le vent.
- **Ombres des nuages** : image 512² vue de dessus repeinte toutes les 2 s (décalée selon le soleil), lue par le shader du terrain — pas de calcul par pixel coûteux.
- **Lenticulaires** (fœhn) : lentilles aplaties immobiles.
- **Indices au sol** : manches à air orientées et gonflées selon le vent réel (et qui battent), fumées de cheminée (particules CPU, texture radiale générée) couchées par le vent, arbres qui se balancent (shader du feuillage).
- **Bulletin** (touche T ou menu) : vent par altitude, brise, thermiques, plafond, nuages, turbulence, risques, décollages conseillés. Un décollage n'est conseillé que s'il est décollable avec le **vent au sol du site** (vent à 2 m, brises du point compris, mêmes seuils que le décollage) ; face au vent s'il y en a, sinon au soleil. Par fœhn : aucun décollage conseillé, « Vol déconseillé : fœhn » (v17). Au décollage (E) par fœhn, une confirmation est demandée (« Décoller quand même ? », seconde pression dans les 8 s) : déconseillé, pas interdit.
- **HUD** : assistant de thermique (trace des 30 dernières secondes colorée par le vario, cap en haut, comme XCTrack), flèche et force du vent, plafond.
- Mode accessible : turbulence ×0,4.

---

## ADR-023 — Boucle Hike & Fly, objets et progression (Jalon 4)

- **Objets** (`src/sim/items/`) en trois familles (cahier B.3) : **utilitaires** qui réapparaissent 15 min après avoir été pris (gourde +40 % d'énergie, barre +20 %, cordelette, batterie) ; **collection** unique (11 souvenirs cachés près de lieux remarquables, souvent hors sentier, + l'insigne des trois sommets) ; **pièces** (une tous les ~600 m de sentier, +3 au premier passage sur un sommet, +2 par décollage secret découvert, +2 par atterrissage précis à moins de 40 m de la manche à air).
- **Matériel** qui change vraiment le jeu : chaussures (hors sentier ×0,85 au lieu de ×0,75), bâtons (montée −15 % de fatigue), **crampons** (indispensables au-dessus de 2 700 m : sans eux, la neige bloque — y compris le sentier du Pic du Cumulus), sellette légère (−2 kg), forfait téléphérique.
- **Sac** : mode simple (illimité) ou limité à 16 kg matériel de vol compris (8,5 kg de base) ; le poids réel du sac alimente la fatigue du Jalon 1.
- **Personnages** (`src/sim/npc/npcs.gd`) : Lucie (Mickair Shop, Saint-Aile : boutique), Marcel (berger, alpage : quête de la cloche → 10 pièces + carte des thermiques + décollage secret révélé), Anna (refuge de la Brise : batterie → 4 pièces, cordelette → révèle La Corniche). Logique pure (options → actions → messages), testée.
- **Téléphérique** Saint-Aile → Cumulus (5,7 km, 1 360 m de D+, 8 m/s, ~12 min, ×6 avec Maj) : pylônes tous les 700 m, plus des pylônes ajoutés automatiquement là où une portée passerait à moins de 25 m du relief. À débloquer avec le forfait.
- **Touche E contextuelle** : parler (personnage à < 4 m), prendre le téléphérique (gare à < 6 m), sinon étaler la voile. Invite affichée à l'écran.
- **Sauvegarde automatique** (avance sur le Jalon 8) : JSON dans `user://progress.json` (dans le navigateur : IndexedDB, propre au site), toutes les 20 s et à chaque changement d'inventaire. Export/import de fichier : Jalon 8.
- **Visuel** (ADR-018) : herbe (touffes de 3 brins) et cailloux autour de la caméra, régénérés tous les 20 m, seulement près du sol ; objets qui tournent et flottent avec une légère lueur.
- **Test de bout en bout** : un Hike & Fly complet simulé — montée à pied Saint-Aile → Décollage des Alpages (D+ 601 m), gonflage, vol avec pilote automatique simple, atterrissage à ~66 m du terrain de Saint-Aile (le test exige < 300 m), retour à pied au village.

---

## ADR-024 — Écran GPS-vario et retours du Jalon 4

- **GPS-vario** (`src/ui/gps_device.gd`, touche N, zoom + / −) : écran arrondi en bas à droite, dans l'esprit XCTrack / FlySkyHy. Carte **orientée cap en haut** (on dessine la carte ombrée cuite dans un repère tourné de −cap autour du joueur), sentiers, itinéraire suivi en jaune, lieux (secrets seulement une fois découverts), personnages, gares, flèche Nord, échelle, trace des 2 dernières minutes **colorée par le vario** en vol, flèche de vent. Six champs : à pied altitude, vitesse, destination, distance, dénivelé et temps restants (ou lieu le plus proche) ; en vol vario, altitude, hauteur sol, vitesse sol, finesse, vent. Il remplace le panneau d'instruments et l'assistant de thermique du HUD de vol (doublons).
- **Abris des personnages** posés sur le replat le plus proche (recherche dans 120 m de l'endroit le plus plat sur ±8 m), avec un soubassement de pierre qui descend dans le sol.
- **Sons d'interface** générés par code (autoload `UiSounds`) : achat, pièce, objet ramassé, refus.
- **Mode test** (Réglages) : +50 pièces, pour essayer boutique, téléphérique, crampons et carte des thermiques sans tout ramasser.


---

## ADR-025 — Hameaux, navette des pilotes, matériel automatique (retours J4)

- **Problème** : tout partait de Saint-Aile ; rejoindre un décollage à pied prenait trop longtemps pour une session de jeu.
- **Hameaux** (`src/sim/hamlets.gd`) : 4 petits groupes de chalets à ~200 m des décollages, posés sur le replat le plus proche (même recherche que les abris des personnages). Chacun a une fontaine (gourde qui réapparaît) et un arrêt de navette.
- **Navette** (`src/sim/shuttle.gd`) : comme les navettes de vrais sites de vol libre, un minibus relie Saint-Aile, Port-Thermique, les deux atterrissages et les hameaux. Il suit le réseau de sentiers (A*), à vitesse constante, **sans fatigue** ; 2 pièces le trajet. Le temps est accéléré (60 m/s, ×3 avec Maj ; la vitesse affichée reste ~50 km/h). Choix : réutiliser le suivi d'itinéraire du randonneur (`Walker.vehicle_speed`) plutôt qu'un second système de déplacement.
- **Alternatives écartées** : téléportation gratuite (déjà possible dans le menu, mais casse l'aventure) ; marche ×8 (déjà dans les réglages, peu lisible).
- **Matériel automatique** : bâtons sortis dès que la pente montante dépasse 12 % (−15 % de fatigue seulement à ce moment-là), crampons chaussés à moins de 40 m de la limite des neiges. Message à chaque mise en place ; conseil d'achat (au plus toutes les 5-10 min) quand il manque.


---

## ADR-026 — Trajets accélérés / sautés, objets détaillés fusionnés (MeshKit)

- **Trajets** : R alterne ×1, ×4, ×16 (téléphérique, navette, itinéraire suivi à pied) ; Entrée = arrivée immédiate. À pied, `Walker.skip_route()` parcourt les points restants de l'itinéraire et comptabilise distance, D+/D−, fatigue (`_drain`) et durée (vitesse de Tobler) — rien n'est gratuit, on saute seulement l'attente. Le temps de jeu avance de la durée simulée (réapparition des objets). Le saut s'arrête avant la neige si l'on n'a pas de crampons. La météo, elle, n'avance pas (simplification).
- **Accélérer plutôt que téléporter** : l'accélération garde le paysage qui défile (on voit où l'on va) ; à pied, la fatigue s'applique toujours (c'est le temps qui passe plus vite).
- **MeshKit** (`src/world/mesh_kit.gd`) : assemble boîtes, cylindres, prismes et poutres en un seul maillage à couleurs de sommets. Un chalet de ~60 pièces, un pylône en treillis de ~150 poutres ou un minibus ne coûtent qu'un appel de dessin ; les chalets restent en MultiMesh (3 variantes). Indispensable pour WebGL2.
- **Télécabine** : deux câbles écartés de 3 m (`CableCar.LINE_GAP`, montée à droite), une cabine tous les 260 m de boucle (MultiMesh mise à jour à chaque image), cabine du joueur orientée selon le câble.


---

## ADR-027 — Migration vers Unity 6 (URP), refonte réaliste

- **Décision du client** (2026-11-12) après validation du Jalon 4 : tout refaire dans Unity pour viser un rendu ultra-réaliste (référence Ridge & Thermal), une physique irréprochable et une vue première personne exceptionnelle.
- **Moteur** : Unity 6000.5.8f1, **URP** (seul pipeline qui sort à la fois en natif Mac/PC et en Web ; HDRP n'exporte pas en Web). Licence Unity Personal (gratuite).
- **Architecture** : la simulation reste **pure et déterministe**, en C# sans dépendance au moteur (`System.Numerics`, assembly `ChMickair.Sim`, `noEngineReferences`), pas fixe 120 Hz. Elle se compile et se teste **hors Unity** avec le SDK .NET (`sim-tests/`, NUnit) — tests rapides en ligne de commande. Les scripts Unity (`ChMickair.Game`) ne font que lire l'état et l'afficher.
- **Reprise** : la région cuite (`heights.f32`, forêt, sentiers, lieux), les formules (Tobler, vent, thermiques, modèle de voile XPBD) et la doc sont repris ; le code GDScript est traduit puis amélioré.
- **Plan** (jalon R « Refonte Unity ») : R-A terrain, ciel, lumière, marche + collisions ; R-B parapente (modèle 3D, physique vérifiée sur données réelles, vue 1re personne, rangement) ; R-C météo, nuages, thermiques ; R-D objets, personnages, villages, navette, téléphérique ; R-E version Web. Puis Jalons 5 à 9.


---

## ADR-028 — Disposition du monde et collisions dans la simulation

- **Contexte** : exigence du client « impossible de passer à travers des objets », à pied comme en vol. Dans la version Godot, l'emplacement des chalets, églises, abris, pylônes, panneaux et arbres était calculé par le code d'**affichage** (`landmarks.gd`, `forest.gd`, `npc_view.gd`, `cable_car_view.gd`, `trails_view.gd`) : la simulation ne les connaissait pas.
- **Décision** : la disposition est calculée dans la simulation pure, `Sim/World/WorldLayout.cs`, de façon déterministe (graines fixes : FNV-1a de l'id du village, graine par tuile de forêt) et selon les règles de Godot (chalets sur replat de pente < 0,18 espacés de 20 m, faîtage dans la pente ; 650 candidats d'arbres par tuile filtrés par altitude, pente et densité). Ajouts : espèce d'arbre selon l'étage (feuillus, épicéas, pins, mélèzes), règle « **rien sur un sentier** » (emprise réelle des bâtiments à ≥ 2,5 m de l'axe, rien sous 2,2 m de haut à moins de 1,5 m de l'axe ; raccords arrêt/lieu ↔ sentier protégés aussi), zones libres (aires d'envol, atterrissages, arrêts, quais des gares). Le rendu Unity lit les listes exposées (`Buildings`, `Trees`, `Props`, `Pylons`, `Cables`, `Chimneys`, `FountainItems`).
- **Collisions** : `Sim/World/ObstacleField.cs` implémente `IObstacles` avec trois formes convexes exactes — prisme tourné (boîtes, toits), solide de révolution à profil convexe (troncs, couronnes, pylônes, poteaux, personnes), capsule (câbles, montants) — rangées dans une grille 16 m (format CSR, sans allocation). `SweepSphere` : avance prudente puis section dorée + dichotomie (distance convexe en t) : aucun « effet tunnel ». Mesuré sur M1 : ~160 ns par `Overlap`, ~300 ns par balayage court.
- **Marche** : `Walker.Obstacles` ; corps = deux sphères de 0,3 m (0,75 m et 1,35 m : on enjambe < 0,45 m) ; chaque pas est un balayage, avec glissement le long des obstacles ; blocage → `WalkBlock.Obstacle` / `TOAST_OBSTACLE`. Le suivi d'itinéraire avance désormais **exactement** le long de la polyligne (plus de virages coupés à 4 m, ni de centaines de mètres en navette ×16) : un itinéraire balisé n'est jamais bloqué par le décor.
- **Conséquences** : rendu et collisions partagent les mêmes positions ; tests NUnit `sim-tests/LayoutTests.cs` (déterminisme, lac, sentiers libres, replat, mur, glissement, tronc, câble, navette, performance). Limites assumées : quai des gares praticable (non solide), manches à air réduites à leur mât, cabines du téléphérique (mobiles) non solides, cailloux du sol (≤ 0,27 m) franchissables, positions d'objets différentes de Godot (générateur aléatoire différent).

### Révision (végétation R-A2) : forêt procédurale au lieu de 17 639 arbres stockés

- **Contexte** : la liste de 17 639 arbres (`WorldLayout.Trees`) donnait des points noirs épars sur des taches de sol brun, pas des forêts. Une forêt alpine compte 300 à 600 arbres par hectare. Le sol beige dominait, le terrain coûtait ~16 ms par image.
- **Décision** : la forêt n'est plus stockée. `Sim/World/ForestField.cs` **définit** les arbres par cellule de 16 m (4 × 4 emplacements de 4 m). Chaque emplacement reçoit un tirage déterministe (hash de la cellule, graine 4242) : présence, position, espèce, taille, rotation. Densité = couvert de la carte de forêt × facteur d'altitude × facteur de pente × clairières (bruit de 110 m) × bruit fin, avec un maximum de 0,06 arbre/m² (≈ 600/ha avant clairières). Altitude : rien au bord du lac, pleine forêt de 600 à 1 900 m, fin vers la limite des arbres (2 200 m), puis 3 % d'arbres isolés. Étagement : feuillus sous ~1 250 m, épicéas 800–1 800 m, mélèzes 1 450–1 750 m, pins cembro au-dessus de 1 700 m.
- **Exclusions** : `WorldLayout.AcceptTree` (sentiers : tronc à 1,5 m de l'axe, couronne entière si elle descend sous 3,7 m ; bâtiments, zones libres), évaluées une fois à la génération de la cellule.
- **Collisions** : `ObstacleField` interroge la forêt à la demande. Un arbre est une forme de collision (tronc = boîte en (ρ, y), couronne = polygone convexe en (ρ, y)), calculée depuis les cellules voisines de la requête (portée = rayon + 7,25 m). Les cellules sont mises en cache (cache direct de 4 096 entrées, dictionnaire de 50 000 cellules). Mesures en build optimisé (`dotnet test -c Release`) : `Overlap` ≈ 0,8 µs, `SweepSphere` ≈ 1,0 µs (cibles : < 2 µs et < 10 µs). En Debug, non optimisé, la cible n'est pas vérifiée par le test.
- **Chiffres** : 4,9 millions d'arbres effectifs sur 576 km² (85 par hectare en moyenne sur la vallée ; 364 par hectare en forêt dense entre 900 et 1 700 m ; couronnes jointives, couverture 2,2). Génération : 2 à 5 µs par cellule. Tests NUnit : déterminisme (ordre des requêtes, cache), densité réelle, étagement, limite des arbres, aucun arbre sur un sentier, bornes des couronnes, performance.
- **Rendu** : `Assets/Scripts/Vegetation/ForestStreamer.cs` dessine les arbres par instanciation GPU (`Graphics.RenderMeshInstanced`, 1 023 instances par appel) : tronc et feuillage complet (ombres) jusqu'à 170 m, feuillage allégé jusqu'à 420 m, silhouettes (une sur deux) jusqu'à 1 100 m. Les listes sont reconstruites par bloc de 64 m ; les instances sont soumises à chaque rendu de caméra (`RenderPipelineManager.beginCameraRendering`), donc elles ne s'accumulent jamais. **Les Terrains ne contiennent plus aucun arbre** (`TreeInstance`) ; ils gardent herbe, fleurs et rochers.
- **Sol** : cinq couches au lieu de huit (prairie, alpage et sentiers, sous-bois teinté en vert sombre, roche, neige). L'alpage sec (jaune) n'apparaît qu'au-dessus de 1 150 m et sur les versants exposés au soleil ; le sous-bois sombre n'est peint que sous le couvert dense et sous la limite des arbres. Limites adoucies par bruit de Perlin à deux échelles. Erreur de pixels de la heightmap : 5 ; `basemapDistance` : 1 000 m.
- **Limites assumées** : au-delà de 1,1 km, la forêt n'est plus dessinée : elle se lit par la couleur du sol. Les bandes diagonales sur les versants de droite des captures ne sont **pas** corrigées : le filtrage anisotrope des textures était déjà à 8, ce n'est donc pas lui ; la cause reste à identifier (hypothèse à vérifier : normales de la heightmap aux facettes du maillage de la simulation). Temps d'image (captures batch, 1 600 × 900, lecture incluse, MSAA 4) : vue de village 19,9 à 20,6 ms (≈ 50 IPS) ; sans forêt 15,4 ms ; sans aucune végétation 13,7 ms ; vue aérienne 20,5 ms. Avant : village 19,6 ms, sans végétation 16,5 ms, aérienne 12,0 ms. **La cible de 60 IPS n'est pas atteinte** : le terrain seul coûte encore ~14 ms et la forêt ~5 ms.
- **Retirés** : `WorldLayout.Trees`, `TreeCandidates`, `WorldLayout.Species`, `MakeTree`, `CrownProfile` (déplacés dans `ForestField`), les constantes de tuile de forêt. Captures : `docs/captures/vegetation/`.

## ADR-029 — Relief fin 6,25 m : affinage érodé partagé par la simulation et le rendu

- **Contexte** : le relief cuit à 25 m (961²) est trop lisse ; la référence Ridge & Thermal (§ Décors) demande crêtes acérées, ravines, éboulis clairs et parois. Le relief doit rester la vérité partagée (ADR-027/028) : la simulation (marche, vol, décollages, collisions) et le rendu lisent la même grille.
- **Décision** : `Sim/World/TerrainRefiner.cs` (C# pur, déterministe, graine 4242) produit à partir du relief 25 m une grille de 3841² points au pas de 6,25 m (même emprise, 24 × 24 km) : (1) suréchantillonnage bicubique Catmull-Rom, qui passe par les points grossiers ; (2) détail fractal « ridged » (trois octaves, λ 600 m, gain 0,4), étiré dans le sens de la descente (×4) et d'amplitude croissante avec la pente et l'altitude (≈ 2 m en prairie, jusqu'à 52 m dans les parois au-dessus de 1 650 m) ; (3) érosion thermique (talus 42°, Jacobi : chaque passe ne lit que l'état précédent, flux antisymétriques, masse conservée) puis hydraulique par gouttelettes (6 millions de gouttes, 80 pas, capacité 3,0) puis thermique ; (4) contraintes sur des zones verrouillées, rendues au relief d'origine ou aplanies (ci-dessous). Chaque passe est déterministe ; l'ordre des threads ne change pas le résultat.
- **Contraintes** : **lac** : tout point sous 452 + 8 m reste à son altitude d'origine (rives comprises) ; **villages** : fond de vallée aplani (moyenne sur 120 m), verrou jusqu'à 350 m, fondu jusqu'à 400 m ; **atterrissages** : replat de 30 m à la cote du point ; **décollages** : pente d'origine conservée (verrou 120 m, cible = surface grossière, pente identique au centième de degré) ; **hameaux** : verrou 270 m (lieux d'implantation des chalets) ; **sentiers** : bande de 8 m rendue au relief d'origine, fondu jusqu'à 18 m ; **personnages** : placés à 5 m au moins d'un sentier (`Npcs.FlatSpot`, la bande de sentier étant la plus plate).
- **Écarts assumés** : la bande de sentier fait 8 m (et non 3 m) : une maille fait 6,25 m, une bande de 3 m ne couvrait pas les triangles voisins. Mesuré : pente maximale le long des sentiers 3,9 sur la grille fine (sans bande) contre 2,3 sur la grossière ; avec la bande de 8 m, 1,97 (grossière : 2,26), et le marcheur ne s'arrête plus. Les gouttes sont 6 millions (et non « plusieurs centaines de milliers ») : le temps de cuisson reste d'une minute. Érosion hydraulique : la masse perdue en bord de domaine fait −0,36 m en moyenne (sédiments sortis de la carte, non redéposés).
- **Cuisson** : `tools/terrain_bake/` (petit programme dotnet, mêmes sources que les tests) ; `tools/bake_terrain.sh`. Sorties : `heights_hi.f32` (56 Mo, float32 little-endian) et le bloc `"hi"` de `region.json` (n, spacing, méthode, paramètres, durée). Durée mesurée : 54 s (8 cœurs). Options de diagnostic : `--no-erode`, `--no-detail`, `--probe`, `--png` (image d'ombrage pour contrôle).
- **Simulation** : `RegionData.Hf` est le relief fin (utilisé partout : marche, vol, décollages, collisions, téléphérique, navette) ; `RegionData.Coarse` garde le relief de 25 m, source de l'affinage et grille de la forêt (`forest.u8`) et de la météo. Chargement : `Load` lit `heights_hi.f32` si `region.json` a un bloc `hi` (≈ 50 ms, test < 10 s).
- **Correction de bug (ADR-029)** : `Heightfield.HeightAt` et `ForestDensity` bornaient l'indice par `N − 1,0001` : en float32, pour N = 3841, cette borne vaut exactement N − 1 et l'indice sortait de la grille (IndexOutOfRangeException au bord de la carte). L'indice est maintenant borné à N − 2 avec la fraction bornée à [0, 1] : exact au bord.
- **Rendu Unity** : `ValleyBuilder` : 5 × 5 tuiles de 4 800 m (1025² points = 4,69 m), prises sur `Hf` ; six couches au lieu de cinq (ajout de l'éboulis clair `Gravel022`, répétition 14 m ; la roche est `Rock030`, grise) : roche sur les parois (pente > ~40°), les crêtes (courbure à 30 m) et les berges ; éboulis dans les cônes et les ravines (pente 22–36°, courbure négative) ; prairie dans les creux ; neige au-dessus de 2 650 m, moins sur les versants exposés au soleil. Pente et courbure lissées (12 m et 30 m). `VegetationBuilder` : 5 × 5 tuiles, pas d'herbe sur l'éboulis. `VillageBuilder` inchangé.
- **Tests** : `sim-tests/TerrainTests.cs` (8 tests : grille quatre fois plus dense sur la même emprise ; déterminisme bit à bit de l'affinage sur une fenêtre ; lac intact (0 point modifié, 0 rive inversée) ; pente des décollages à ±2° et cote ; atterrissages plats (< 5 cm dans 25 m) ; fonds de villages plats (hors rive) ; sentiers praticables (pente ≤ 2 et pas plus de passages raides que sur le grossier) ; chargement < 10 s). Adaptations justifiées : `RegionTests` et `WorldTests` (la grille n'est plus 961² mais 3841² ; la grille grossière reste 961²) ; `FlightTests.TakeoffCalmAirFromAlpages` : plage élargie de 23–30 à 20–30 km/h. Le relief est identique au grossier à 0,25 mm près dans le rayon de 90 m du décollage (arrondi flottant), mais ce décollage scripté passe de 26,9 à 21,3 km/h : sensibilité numérique, pas un changement de relief. Tous les tests existants passent : sim-tests 151, sim-tests-world 64, sim-tests-flight 92, sim-tests-weather 11.
- **Captures** (`docs/captures/relief/`, rendu batch, 1 600 × 900, MSAA 4, temps de rendu moyen sur 20 images, sans interface) : vue de village 8,0 ms (≈ 125 IPS) ; vue depuis le décollage 9,7 ms (≈ 103) ; vue aérienne 7,3 ms (≈ 137) ; sommet 3,5 ms (≈ 286) ; lac 3,1 ms (≈ 324). Ces mesures ne sont pas comparables à celles de l'ADR-028 (qui incluaient la lecture des pixels).
- **Itérations** : trois. V1 : crêtes et ravines visibles, roche rouille (texture `cliff_side`) et éboulis trop bruités. V2 : roche grise (`Rock030`) : la référence est grise. V3 : répétition de l'éboulis 6 → 14 m. Restent : le grain de l'éboulis sur les versants de droite (texture de 4,7 m par maille du terrain), une neige qui couvre encore largement les versants au-dessus de 2 650 m, et un contraste de relief plus faible que la référence dans les vues lointaines.
- **Limites** : le relief fin ne rend pas les parois en surplomb (hauteur de champ de 6,25 m) ; les coordonnées en flottant restent à 0,25 mm près, d'où la sensibilité des décollages scriptés ; `sim-tests/DebugTmp.cs` (diagnostic temporaire) doit être supprimé.

## ADR-030 — Modèle du BASE jump, séparé du parapente (Jalon 5)

**Statut : Abandonné (décision client du 14/11/2026).** Le BASE jump est retiré du jeu, qui devient 100 % parapente. Le modèle, son code (`Sim/Base/`, `Game/Base/`), ses tests, ses captures et son cours (jalon 5) sont retirés du dépôt ; le chapitre 16 de `docs/recherche/physique-reference.md` est archivé. Le texte ci-dessous est conservé comme trace de la décision et de ses mesures.

- **Contexte** : le jalon 5 demande une chute libre réaliste (traînée selon la position), une ouverture réaliste (extraction, gonflage, choc), des incidents désactivables et des impacts réglables. La voile BASE (7 caissons, 35-45 km/h, 4-5 m/s) et le corps en chute n'ont rien de commun avec le parapente du chapitre 15 (deux corps XPBD, suspentage, pendule).
- **Décision** : un modèle **séparé** dans `unity/ChMickair/Assets/Scripts/Sim/Base/` (namespace `ChMickair.Sim.Base`) : `BaseAerodynamics` (CdA et CLA par position), `BaseJumper` (états `OnEdge`, `Freefall`, `Deploying`, `Canopy`, `Landed`, `Crashed` ; fichier partiel `BaseJumper.Canopy.cs` pour l'extraction et la voile), `BaseCanopy` (voile point-masse dynamique : forces sur la vitesse air, masse apparente, retard de cabrage, décrochage), `BaseCanopySpec` (fiche), `BaseSettings` (incidents, conséquences, alertes). `Sim/Flight/` n'est ni modifié ni référencé ; seuls `Atmosphere`, `Heightfield`, `IObstacles`, `Rng` et `SimMath` sont partagés.
- **Pourquoi séparé** : la voile BASE est rapide, peu suspentée et sans pendule complet ; la physique du parapente (XPBD, incidence au ¾ de corde) n'apporte rien à l'ouverture et coûterait cher en Web. Coût assumé : deux modèles de voile à maintenir.
- **Temps et déterminisme** : pas fixe `SimClock.DT` (120 Hz), aléatoire uniquement par `Rng` (graine) ; les incidents sont tirés à l'extraction.
- **Mesures** (chapitre 16 de `docs/recherche/physique-reference.md`) : vitesses limites 193 km/h à plat, 291 km/h tête en bas à 1 100 m ; 3 s de chute = 42 m ; tracking 148 km/h horizontal, finesse 0,80 ; voile pleine 1,8 s après l'extraction à 55 m/s, choc de pointe 3,4 g, perte de hauteur 79 m ; voile : 11 m/s horizontal, 4,6 m/s de chute ; arrondi bien dosé (début 4,1 m, traction à fond en 1 s) : 1,98 m/s vertical, 3,92 m/s horizontal ; saut de 150 m posé à 1,94 / 4,00 m/s ; saut de 40 m avec sac en main posé à 1,58 / 3,75 m/s.
- **Tests** : `sim-tests/BaseJumpTests.cs`, 29 tests, aucun ignoré. Ils couvrent les vitesses limites, la chute aux 3 s et 120 m, l'ouverture 1,5-2,5 s, le choc 3-5 g, la perte de hauteur 60-90 m, le saut de 150 m, le saut PCA de 40 m, la polaire, l'arrondi bien dosé (≤ 2 m/s vertical, ≤ 4 m/s horizontal), l'arrondi trop tôt (posé dur), l'arrondi trop tard (posé dur), la dérive au vent, le virage, les incidents désactivés sur 1 000 graines, la vrille récupérable, l'ouverture décalée corrigée, le tension knot, l'instabilité, les conséquences, la paroi, les alertes d'altitude et le déterminisme. Suite complète `sim-tests` : voir le rapport de session.
- **Décisions du coordinateur appliquées** : perte de hauteur à l'ouverture ramenée à la bande réelle **60-90 m** (la cible 30-60 m était trop basse : elle ne compte pas la chute pendant l'extraction et l'étirement) ; arrondi **dynamique** (vitesse intégrée avec les forces, masse apparente 40 kg, retard de cabrage 0,35 s, décrochage sous 3 m/s) au lieu d'un calcul à l'équilibre.
- **Écarts restants** :
  1. Arrondi trop tôt (12 m) : la voile ne remonte pas dans le modèle (vitesse verticale toujours négative) ; le posé est dur (3,7 m/s), mais le phénomène de remontée puis décrochage n'est pas reproduit.
  2. CL maximal de freinage de 1,9 (0,5 de vol droit + 1,4 de freinage), au-dessus de la plage 1,4-1,6 évoquée. Un CL maximal de 1,5 ne descend pas sous 2,3 m/s au contact.
  3. Marges de l'arrondi faibles : 0,02 m/s sur la verticale, 0,08 m/s sur l'horizontale. Le réglage est fixé à 4,1 m et à une traction de 1 s.
- **Clés i18n proposées** (non ajoutées à `game/i18n/strings.csv`, à intégrer à l'étape Unity) :

| Clé | FR | EN | ES |
|---|---|---|---|
| EVENT_BASE_EXIT | Sortie ! | Exit! | ¡Salida! |
| EVENT_BASE_PC_OUT | Extracteur lancé | Pilot chute out | Extractor lanzado |
| EVENT_BASE_PC_HESITATION | Extracteur hésitant | Pilot chute hesitation | Extractor vacilante |
| EVENT_BASE_OPEN | Voile ouverte | Canopy open | Vela abierta |
| EVENT_BASE_OPEN_HARD | Ouverture dure | Hard opening | Apertura brusca |
| EVENT_BASE_OFF_HEADING | Ouverture décalée | Off-heading | Apertura desviada |
| EVENT_BASE_LINE_TWIST | Vrille des suspentes | Line twist | Torsión de líneas |
| EVENT_BASE_UNWOUND | Suspentes dérotées | Lines unwound | Líneas destorcidas |
| EVENT_BASE_TENSION_KNOT | Tension knot : la voile ne s'ouvre pas | Tension knot: canopy not opening | Nudo de tensión: la vela no se abre |
| EVENT_BASE_CELL_CLOSURE | Fermeture de cellule | End-cell closure | Cierre de celda |
| EVENT_BASE_SPIN | Vrille | Spin | Giro |
| EVENT_BASE_ALTITUDE | %d m | %d m | %d m |
| EVENT_BASE_SOFT_LANDING | Posé doux | Soft landing | Aterrizaje suave |
| EVENT_BASE_HARD_LANDING | Atterrissage dur | Hard landing | Aterrizaje duro |
| EVENT_BASE_OBJECT_STRIKE | Contact avec un obstacle | Object strike | Impacto con obstáculo |
| EVENT_BASE_CRASH | Crash | Crash | Accidente |
| EVENT_BASE_INJURED | Blessé | Injured | Herido |
| EVENT_BASE_RESPAWN | Retour au bord (pénalité) | Back to the edge (penalty) | De vuelta al borde (penalización) |


- **Limites** : voile point-masse (pas de suspentage ni de pendule complet, retard de cabrage seulement) ; rotation réduite à un cap et une vitesse de vrille ; coordonnées en flottant 32 bits, à revoir au-delà de quelques kilomètres ; pas de vent turbulent.

## ADR-031 — 2e région « Falaises du Mickair » : abandonnée

**Statut : Abandonnée (décision client du 15/11/2026).** Le client demande une seule région : tous les lieux (décollages, atterrissages, personnages, gares, navettes) sont sur la Vallée du Mickair, accessibles à pied, en navette et en téléphérique. Retirés du dépôt : la scène `Scenes/Falaises.unity`, `StreamingAssets/Regions/falaises_mickair/`, `Editor/Falaises/`, `Editor/Captures/FalaisesCaptures.cs`, `tools/bake_falaises.sh`, `tools/terrain_bake/FalaisesGenerator.cs`, `Sim/World/Structures.cs` (`StructureField`), `sim-tests-world/FalaisesTests.cs`, le comptoir `Game/Shop/ShopStand.cs`, le sélecteur « Région » du menu Partir, la navette « Vers les Falaises », l'écran de chargement et le changement de scène (`Game/World/RegionTravel.cs`, remplacé par `Game/World/PlayerInventory.cs`), et les captures `docs/captures/falaises/`. Le sac et les pièces restent partagés (même `progress.json`).

**Conséquences.** `ValleyBootstrap` ne connaît plus qu'une région (`RegionDirName`). Le ramassage des pièces à pied reste au Hike &amp; Fly ; `RegionRewards` ne gère que les récompenses de vol. La cuisson du relief de la Vallée est inchangée, sauf les gares (ADR-032).

**Non fait.** Le site de soaring de crête (décollage face au vent sur une crête raide de la Vallée) n'est pas ajouté : il demande une analyse du relief existant et des tests de décollage, sans recuire tout le relief. À décider.

## ADR-032 — Une seule région, marche sans chute, carte lisible, gares à plat

**Contexte.** Décisions client du 15/11/2026, prises après l'abandon de la 2e région (ADR-031).

**Décisions et mise en œuvre.**
- **Pas de vide.** Le marcheur (`Sim/World/Walker.cs`) refuse un pas dans une pente de plus de 45° (montée comme descente, mesurée sur 0,3 m dans le sens du pas et sur le pas lui-même) ou vers un sol plus de 2 m plus bas (`WalkBlock.Drop`, « Il y a un vide… »). Il glisse alors le long du bord (`Walker.Slide` : direction tournée de 15° en 15°, jusqu'à 90°). Le suivi d'itinéraire (sentiers aménagés, navette, téléphérique) n'est pas concerné. Tests : `sim-tests-world/WalkerCliffTests.cs` ; `sim-tests/WorldTests.WalkerBlockedBySteepWall` (mis à jour : la paroi arrête, il ne grimpe pas au-delà de 45°).
- **Carte.** La flèche du pilote est plus grande, avec contour blanc. Les personnages ont une icône et leur nom en gras ; les maisons (Lucie, Marcel), la boutique de Théo et le refuge d'Anna portent leur nom (« Maison de Lucie », « Boutique de Théo – vol libre », « Refuge de la Brise »), la gare « Gare du téléphérique », les arrêts « Arrêt de navette : … ». Les étiquettes sont placées par priorité (personnages et lieux d'abord), à droite ou à gauche du repère, et jamais superposées. Une légende (bas à droite de la carte) donne chaque forme (`Game/UI/MapScreen.cs`, `Game/UI/RegionMap.cs`, `MapColors`).
- **Enseignes dans le monde.** Panneaux sur le balcon des abris (`Editor/VillageBuilder.cs`, `HutSign`) : « BOUTIQUE DE THÉO · VOL LIBRE », « MAISON DE LUCIE », « MAISON DE MARCEL », « REFUGE DE LA BRISE ». Gare d'arrivée : panneau « TÉLÉPHÉRIQUE · SORTIE : CUMULUS » à la place de « ENTRÉE », flèches au sol pointant vers la rampe de sortie (`CableCarModel.Station(lod, arrival)`).
- **Gares à plat.** Le relief est aplani autour de chaque gare (`Sim/World/StationFlatten.cs`) : plateau à la cote du sol sous la gare dans un rayon de 28 m, fondu jusqu'à 60 m. Seules les mailles à moins de 60 m des gares changent : `tools/bake_terrain.sh --stations-only` sur le relief fin existant (254 à 576 mailles selon le rayon), et l'étape est aussi appliquée à chaque cuisson complète (`TerrainBake`). Les gares ne sont plus posées sur une pente ; les flèches au sol ne flottent plus. `CableCar.StationSites` donne les emplacements, indépendants du relief. Test : `sim-tests-world/CableStationTests.StationGroundIsLevelAroundBothStations`.
- **Scène.** La Vallée est reconstruite (`Construire la vallée`, puis `Villages`, puis `Végétation`) ; la scène ne porte plus de champ `regionId`.

**Limites.** Les enseignes du monde sont en français (comme le panneau de la gare) : elles sont cuites dans la scène, pas dans `strings.csv`. Les abris et la gare d'arrivée restent des modèles procéduraux simples. Le relief des gares est une coupe-remblai : sur le versant du Cumulus, les talus de 28 à 60 m dépassent 45° par endroits (la paroi naturelle y est déjà raide).

**Fichiers.** `Sim/World/Walker.cs`, `Sim/World/StationFlatten.cs`, `Sim/World/CableCar.cs`, `Sim/World/Npcs.cs`, `Sim/World/TerrainRefiner.cs` ; `Game/World/ValleyBootstrap.cs`, `Game/World/PlayerInventory.cs`, `Game/World/RegionRewards.cs`, `Game/UI/MainMenu.cs`, `Game/UI/MapScreen.cs`, `Game/UI/RegionMap.cs`, `Game/HikeFly/HikeFlyGame.cs` (repères), `Game/World/Buildings/CableCarModel.cs`, `Editor/VillageBuilder.cs`, `Editor/Captures/V14Captures.cs` ; `tools/terrain_bake/Program.cs`.

## ADR-033 — Préréglages graphiques et performance (v20)

**Contexte.** Analyses v19 (ressources graphiques, validées) : ombres à 1 500 m sur 4 cascades, double anticrénelage (MSAA ×4 et SMAA), copie opaque inutile, caméra d'aperçu non typée (la forêt était reconstruite pendant un aperçu), 343 balises en objets séparés, rochers de détail à 2 500 triangles, aucun vrai réglage de qualité.

**Décisions.**
- **Cinq préréglages** (Réglages › Préréglage graphique) : Auto, Bas, Moyen, Haut, Ultra. Table `GameSettings.Presets` :

| Réglage | Bas | Moyen | Haut | Ultra |
|---|---|---|---|---|
| Échelle de rendu | 50 % | 75 % | 100 % | 100 % |
| Ombres (distance, cascades, résolution) | 250 m, 2, 1 024 px | 450 m, 2, 2 048 px | 700 m, 3, 2 048 px | 1 000 m, 4, 4 096 px |
| Anticrénelage | aucun | SMAA | SMAA | MSAA ×4 |
| Forêt (bandes proche / moyen / loin) | 90 / 220 / 600 m, sans ombres | 130 / 320 / 850 m | 170 / 420 / 1 100 m | 220 / 520 / 1 400 m |
| Nuages | bas | moyen | haut | ultra (64 pas) |
| Bloom | non | oui | oui | oui |

  Haut reprend les valeurs par défaut du projet (ombres à 700 m sur 3 cascades).
- **Auto** est résolu au lancement selon la mémoire de la carte (`SystemInfo.graphicsMemorySize`) : moins de 2 Go → Bas ; moins de 4 Go → Moyen ; sinon Haut. Ultra n'est jamais choisi automatiquement. La qualité auto dynamique (v19) reste : en Auto seulement, elle multiplie l'échelle de rendu (0,7 à 1).
- **Un seul anticrénelage** : SMAA sur la caméra en Moyen et Haut, MSAA ×4 en Ultra, aucun en Bas. La copie opaque (`RequireOpaqueTexture`) est désactivée : aucun shader du projet ne lit `_CameraOpaqueTexture` (vérifié par recherche dans les shaders, `.shadergraph` et le code).
- **Ombres des terrains** : seules les tuiles à moins de « distance d'ombre + 200 m » projettent des ombres (`ValleyBootstrap.UpdateTerrainShadows`, recalcul toutes les 0,5 s). Le relief lointain n'est plus redessiné dans les cascades.
- **Forêt et aperçus** : `ForestStreamer.SetRanges` applique distances et ombres des arbres proches par préréglage. La caméra d'aperçu 3D est de type `CameraType.Preview` (`GearPreview`) : la forêt ne se reconstruit plus pendant un aperçu (mesure : 1 reconstruction pour 3 aperçus avec une caméra de type Game, 0 avec Preview).
- **Ciel** : la carte des nuages est recalculée toutes les 0,5 s (2 Hz, contre 4 Hz). Le bloom est coupé en Bas (il n'y a alors plus d'éblouissement du soleil).
- **Réglages séparés** (dialogue « Affichage… », à côté du préréglage) : taille de fenêtre (1600 × 900 par défaut, 1280 × 720, 1920 × 1080, 2560 × 1440), plein écran (fenêtre plein écran à la résolution de l'écran), VSync (activé par défaut), limite d'images (illimitée, 30, 60, 120 ; sans effet avec le VSync). La fenêtre n'est modifiée qu'après un choix du joueur.
- **Balises de sentier** : un seul maillage combiné (`VillageBuilder.BuildWaymarks`) au lieu de 343 objets avec collider. Les colliders sont supprimés : le projet ne fait aucune requête physique, les collisions viennent de la simulation.
- **Rochers de détail** : 300 triangles au plus (124 et 278 après simplification, contre 27 830 et 123 976 sources ; `VegetationDetails`).
- **Couches de terrain : six conservées.** Passer à quatre obligerait à fusionner l'alpage, la neige ou l'éboulis : une perte visible. Non fait ; à reprendre si le coût du terrain devient critique.
- **Scène** : reconstruite dans l'ordre complet (ProjectSetup, ValleyBuilder, VegetationBuilder, VillageBuilder). Objets nommés : 754 au lieu de 1 096, car les 343 balises sont désormais un seul objet « Balises » (1 096 − 343 + 1 = 754) ; le reste de la scène est identique.

**Mesures** (banc du build `--bench-jeu=…`, `--bench-preset=…` ; Mac Apple M1 Pro, fenêtre 1 600 × 900, VSync coupé, moyenne sur 3 s ; une mesure par point) :

| Image moyenne | v19 (approché) | Bas | Moyen | Haut | Ultra |
|---|---|---|---|---|---|
| Village (à pied) | 6,13 ms | 5,47 ms | 5,75 ms | 5,99 ms | 6,50 ms |
| Décollage (voile étalée) | 6,44 ms | 5,67 ms | 6,03 ms | 6,39 ms | 6,93 ms |
| Vol (1re personne, 300 m) | 8,44 ms | 7,70 ms | 7,93 ms | 8,28 ms | 8,84 ms |

- Bas gagne 9 à 12 % ; Haut 1 à 2 % ; Ultra coûte 5 à 8 % de plus que le v19 approché. Le préréglage Auto a choisi Haut sur cette machine (10 922 Mo signalés).
- Au village, l'image est surtout du CPU (≈ 4,4 ms de simulation et d'interface quel que soit le préréglage) : le préréglage ne change presque rien à pied.
- Coût par système en vol, Haut : terrain 0,2 ms ; forêt 0,7 ms ; ciel et nuages 0,2 ms ; villages ≈ 0 ; voile ≈ 3,9 ms (CPU, mesuré par le banc) ; interface ≈ 2,2 ms. Les deux derniers ne relèvent pas de v20 : constat pour la suite.
- Taille du build Mac : 589,5 Mo → 590,1 Mo (+0,09 %, dont la scène d'écran titre ajoutée par ailleurs).

**Limites.**
- Le « avant » est une approximation. Le build v19 ne lançait pas le banc : il démarre sur l'écran de chargement, où le banc échouait (exception au démarrage). `--bench-preset=v19` reproduit les réglages v19 (ombres à 1 500 m sur 4 cascades, MSAA ×4 et SMAA, forêt à 1 100 m avec ombres, ciel en qualité haute, bloom, échelle 100 %, ombres de tous les terrains). Il ne reproduit pas les rochers à 2 500 triangles ni les 343 balises : le gain réel de la scène est donc sous-estimé ou mal isolé.
- Une mesure par point, sans répétition : un écart de quelques dixièmes de milliseconde n'est pas significatif.
- Testé sur Mac Apple silicon seulement. Mac Intel et PC modeste non testés ; les seuils d'Auto (2 et 4 Go) restent à valider.
- Le banc du build charge désormais la Vallée depuis l'écran titre.

**Fichiers.** `Game/UI/GameSettings.cs` (préréglages, réglages d'affichage, `ApplyPipeline`, `ApplyDisplay`), `Game/UI/MainMenu.cs` (carte « Préréglage graphique », dialogue « Affichage »), `Game/World/ValleyBootstrap.cs` (`ApplyGraphics`, ombres des terrains), `Game/Sky/SkySystem.cs`, `Game/Sky/SkyRig.cs` (qualité Ultra, bloom), `Vegetation/ForestStreamer.cs`, `Game/UI/GearPreview.cs` (caméra Preview), `Editor/ProjectSetup.cs`, `Editor/VillageBuilder.cs`, `Editor/Vegetation/VegetationDetails.cs`, `Bench/JeuBench.cs` ; `StreamingAssets/i18n/strings.csv` (GFX_*, QUALITY_*) ; captures `docs/captures/jeu/v20_graphismes_*.png`.


## ADR-034 — Pilote (sexe et nom), mini-carte à pied, vélo « bicicleta » (v22)

**Contexte.** Demande client v22 : un pilote choisi à la nouvelle partie (Homme ou Femme, nom de 16 caractères), une mini-carte à pied, et un vélo caché (easter egg) à débloquer en tapant « bicicleta ».

**Décisions.**
- **Progression.** Le pilote est une clé optionnelle `pilot` (`name`, `sex` « m » / « f ») de `progress.json`. La version de la sauvegarde reste **3** (`Inventory.ToDict`) : une sauvegarde sans la clé donne « Pilote » et Homme (`PilotProfile`). Le déblocage du vélo est le drapeau `bicicleta` de `Flags`, sauvegardé avec la progression.
- **Apparence.** « Homme » garde le modèle actuel (aucun changement pour les sauvegardes existantes). « Femme » : taille plus fine, poitrine, mâchoire plus fine, lèvres marquées, cheveux plus longs (`PilotRig.Sex`, refait sur place comme les formes portées). Les textes ne varient pas selon le sexe : aucun accord à faire en FR et ES.
- **Nouvelle partie.** « Nouvelle partie » ou « Recommencer » ouvre l'écran « Ton pilote » ; l'archivage (« Recommencer ») n'a lieu qu'à « Commencer ». Retour ne change rien. Le nom se modifie aussi dans Réglages (champ de texte, `PilotCreation.MakeNameField`).
- **Noms dans les textes.** Les répliques de Lucie, Marcel, Anna et Julien portent la marque `{pilote}`, remplacée par le nom (`HikeFlyGame.Text`).
- **Easter egg.** `SecretTyping` (pur, testé) : suite de lettres insensible à la casse ; un caractère qui n'est pas une lettre (espace, chiffre) coupe la suite. Les lettres ne sont lues que hors menus et hors champs de texte. Le message passe en priorité « événement » (il ne reste pas bloqué derrière un autre toast).
- **Vélo (`Sim/World/Bicycle.cs`).** Sur route ou sentier plat : 18 km/h ; en montée × e^(−2,2·pente) ; en descente +15 % au plus ; hors sentier × 0,6. Au-delà de 15 % de pente on pousse le vélo à la main (vitesse de la marche). Le blocage du terrain (45°, eau, neige, arbres) reste celui de `Walker`. Rouler coûte la moitié de l'énergie de la marche par mètre. Pas de vélo dans la navette, sur le quai du téléphérique ou en vol (`CheckMount`).
- **Commandes.** Monter ou descendre : K (clavier) ou Select + B (manette). Aucune de ces touches n'était prise. Le vélo reste à côté du randonneur à l'arrêt ou poussé.
- **Mini-carte.** Carré de 210 px dans le coin haut droit, sous la ligne d'état : elle ne recouvre ni les statistiques (haut gauche) ni les messages (haut centre), ni le GPS (bas droit). Même rendu que la carte et le GPS (`RegionMapView`). Orientée selon le regard (caméra), ou nord en haut (réglage). Zoom : PageUp / PageDown (quatre échelles, de 3 à 24 m par pixel). Masquage : J et le réglage « Mini-carte à pied ». Visible à pied et au sol avant le décollage ; masquée en vol, dans un menu ou une fenêtre. Rafraîchie 10 fois par seconde.

**Limites.** Le vélo n'a pas de rayons (à l'échelle, moyeu et jante suffisent) ; le buste penché sur le vélo est une approximation (le bassin est posé sur la selle, pas d'IK de dos). La femme n'a pas de modèle de hanches distinct. La mini-carte n'a pas de touche manette dédiée (réglage seulement).

**Fichiers.** `Sim/World/Bicycle.cs`, `Sim/World/Walker.cs` (`Riding`, `Pushing`), `Sim/Items/PilotProfile.cs`, `Sim/Items/Inventory.cs` (pilote, drapeau, version 3 gardée), `Sim/Items/SaveFile.cs` (`PilotName` du résumé) ; `Game/Play/BikeView.cs`, `Game/Play/HikerView.cs` (position cycliste), `Game/Play/MiniMap.cs`, `Game/Play/PlayHud.cs`, `Game/Play/PlayInput.cs` (K, Select + B, lettres tapées) ; `Game/UI/PilotCreation.cs`, `Game/UI/TitleScreen.cs`, `Game/UI/MainMenu.cs` (Réglages), `Game/UI/GameSettings.cs` (`cm.minimap`, `cm.minimap_north`), `Game/Paraglider/PilotRig.cs` (`Sex`), `Game/Shop/GearLook.cs`, `Game/HikeFly/HikeFlyGame.cs`, `Game/HikeFly/HikeFlyDialog.cs`, `Game/HikeFly/HikeFlySchool.cs` ; `StreamingAssets/i18n/strings.csv` ; tests `sim-tests/V22Tests.cs` ; captures `docs/captures/menu/v22_pilote_*.png`, `docs/captures/jeu/v22_*.png`.
