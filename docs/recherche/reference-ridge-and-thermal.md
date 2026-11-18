# Référence : Ridge & Thermal (et simulateurs comparables)

*Recherche du 12/11/2026. Objectif : savoir ce qu'il faut reproduire dans Unity 6 URP pour un rendu réaliste et une vue première personne en parapente de très bon niveau.*

## 0. Ce qu'il faut savoir avant de lire

- **Ridge & Thermal est un prototype très jeune.** Il est développé par une seule personne depuis **août 2026**, pour Windows PC, en anglais et en espagnol. Une sortie Steam est annoncée, mais sans page boutique pour l'instant. La première version jouable est réservée aux mécènes « Test Pilot » sur Patreon [S1].
- **Le billet Patreon « New version » (post 174278906) n'est pas accessible.** Patreon renvoie une erreur HTTP 403, donc l'accès demande une connexion ou un abonnement. Son contenu n'a pas pu être lu [S2].
- **Les autres sources publiques n'ont presque rien donné.** La chaîne YouTube (@GabriGlider) passe par une page de consentement que l'outil n'a pas pu franchir. Discord demande une connexion. Une recherche web sur « Ridge & Thermal » ne renvoie aucun article, forum ou test [S3].
- **Ce qui a pu être vérifié vient du site officiel** [S1]. Il ne dit **rien** du moteur de jeu, de la résolution du terrain, des textures ni de la caméra.
- **Les techniques de rendu présentées plus bas sont donc des recommandations.** Elles s'appuient sur l'état de l'art et sur des simulateurs comparables documentés (Glider Sim, Paragliding Simulator). **Elles ne sont pas confirmées pour Ridge & Thermal.** Chaque point indique **[Confirmé R&T]**, **[Comparable]** ou **[Recommandation]**.

## 1. Ce que Ridge & Thermal met en avant [Confirmé R&T, S1]

| Domaine | Ce qui est annoncé |
|---|---|
| Philosophie | « Simulateur réaliste, pas un jeu d'arcade ». Le développeur vise le réalisme maximal. |
| Voile | **Vrai tissu simulé**, gonflé par l'air qui la remplit. Elle fléchit, se replie et se regonfle seule. |
| Suspentes | **Chaque suspente est simulée et touche le tissu**, freins compris. Tirer sur une suspente fait réagir toute la voile. |
| Incidents | Fermetures frontales et asymétriques, décrochage, vrille, spirale et oreilles : **rien n'est scripté**, tout découle de la physique. |
| Aérologie | Le vent suit le relief : ascendance dynamique face à la falaise, rotor derrière l'arête, rafales et turbulence. La force et la direction se règlent en vol. |
| Commandes | Freins analogiques progressifs sur les gâchettes, sellette (déplacement du poids), accélérateur qui reste là où on le lâche, oreilles. Manette Xbox ou clavier. |
| Atterrissage | Posé possible au sommet de la falaise. Un posé trop dur fait passer le pilote en **ragdoll**. |
| Instruments | **Vario à encre électronique** : altitude, vitesse sol et indication du vent. |
| Son | Bruit du vent, bips du vario, sons de fermeture. Le développeur a fait le son lui-même. |
| Ciel | « Ciel vivant » : atmosphère réaliste et heure du jour réglable. |
| Décor | **Une seule zone** : « The Cliff », une île fictive avec une falaise maritime. Le terrain est **sculpté à la main avec de l'érosion**, la mer en contrebas. Une image d'accroche montre la falaise au coucher du soleil. |
| Pas encore présent | **Thermiques et nuages** (prochaine grosse étape), grands massifs pour le cross, décollage à pied (marcher, courir), multijoueur, VR (« voler depuis la sellette »), autres disciplines (paramoteur, speed-riding, BASE, wingsuit). |

**À retenir.** Le réalisme de Ridge & Thermal vient d'abord de la **physique visible** (tissu, suspentes, incidents non scriptés) et d'un **terrain sculpté avec érosion**. Il ne vient pas de photos aériennes. Il n'y a **pas encore de nuages**.

## 2. Comparables documentés (techniques de rendu réalistes)

- **Glider Sim (5D Realities, Unity)** [S4, S5, S6]
  - **Terrain :** Cesium for Unity et **Google Photorealistic 3D Tiles** couvrent toute la planète. Trois cartes hors ligne en textures haute résolution (Sun Valley, Walenstadt, Grand Teton).
  - **Voile :** corps souple (*soft-body*) qui permet wingovers, spirales et décrochages.
  - **Aérologie visible :** particules de vent qui rendent les thermiques et l'ascendance dynamique visibles. Plafond des nuages réglable.
  - **Plateformes et caméras :** VR OpenXR, vue première et troisième personne.
  - **⚠ Incompatible avec notre budget à 0 €.** L'accès à la planète entière est payant (abonnement), et les Google 3D Tiles sont soumises à une licence et à des quotas d'API.
- **Paragliding Simulator (Evan Burrows, Steam, accès anticipé)** [S7] : voile en corps souple, vent dynamique (dynamique, rotor, thermiques), vue première personne.
- **Glide (Johan Hammes)** [S8] : simulation couplée tissu et aérodynamique. On pilote en tirant sur des suspentes, ce qui déforme la voile. Même approche que Ridge & Thermal.

## 3. Ce qui fait un rendu réaliste en vol libre [Recommandation]

| Élément | Ce qui compte vu de la sellette | Notes |
|---|---|---|
| **Relief** | Silhouettes d'érosion (ravines, éboulis, crêtes) lisibles de 50 m à 20 km. La géométrie compte plus que la texture. | Ridge & Thermal mise sur l'érosion sculptée [S1]. Chez nous : MNT réels (IGN RGE ALTI, licence ouverte) + érosion procédurale. |
| **Textures du sol** | Mélange selon la pente, l'altitude et l'orientation (herbe, roche, éboulis, neige), plus des macro-variations qui cassent la répétition. | Une orthophoto (IGN BD ORTHO, licence ouverte) donne de bonnes couleurs en vue lointaine, mais contient des ombres « cuites ». La mélanger avec le splat procédural. |
| **Végétation** | Forêts en masse : impostors au loin, arbres instanciés près du sol. Herbe seulement près du décollage et de l'atterrissage. | Le pilote passe le plus clair du vol à 100-2000 m du sol : le loin compte plus que le près. |
| **Perspective atmosphérique** | **Point le plus important.** Diffusion de Rayleigh et Mie qui bleuit et éclaircit le lointain, brume de vallée, voile de chaleur. | C'est ce qui donne l'échelle des montagnes. |
| **Ciel et soleil** | Ciel physique, soleil à halo, heure du jour, ambiance tirée du ciel. | « Ciel vivant » chez Ridge & Thermal [S1]. |
| **Nuages** | Cumulus à base plate posés sur la base des nuages, liés aux thermiques. Ombres de nuages qui défilent au sol. | Prévu chez Ridge & Thermal [S1]. Les ombres au sol sont un gros gain de réalisme pour un faible coût. |
| **Eau** | Lac ou mer : reflet du ciel par Fresnel, normales animées, scintillement du soleil. | La mer est centrale dans « The Cliff ». |
| **Lumière et ombres** | Ombres en cascade adaptées à la sellette (voile et pilote nets) et ombre lointaine du relief. Ombre de la voile au sol à l'approche. | L'ombre de sa propre voile au sol est un repère très fort à l'atterrissage. |
| **Post-traitement** | Tonemapping ACES ou Neutral, légère exposition auto, bloom discret, éventuellement lens flare. | Ne pas en faire trop. |

## 4. Vue première personne en vol [Recommandation, fondée sur S1 et la pratique réelle]

**Ce qu'on doit voir en regardant devant soi :**
- **Les élévateurs A/B/C** qui montent depuis les mousquetons.
- **Le faisceau de suspentes**, qui s'ouvre en éventail jusqu'à l'intrados.
- **Le bord d'attaque et ses ouvertures de caissons**, à environ 7-8 m au-dessus. Il faut lever la tête pour le voir.
- **Les mains sur les poignées de frein.**
- **L'accélérateur** sous les pieds.
- **Les jambes et la sellette.**
- **Le cockpit avec le vario.** Chez Ridge & Thermal, c'est un vario à encre électronique, donc **dans le monde 3D** et non en HUD [S1].

**Mouvements de caméra :**
- **Le pilote est un pendule sous la voile.** Il prend du tangage à l'accélération, à l'abattée et au freinage, et du roulis en virage, avec un temps de retard sur la voile.
- **La tête stabilise partiellement l'horizon.** C'est un réflexe humain : il faut amortir sans annuler.
- **Regard libre** à la souris ou au stick droit, pour regarder la voile en levant la tête, le sol sous les pieds, et regarder dans le virage par anticipation.
- **Micro-secousses de turbulence**, en vibrations basse fréquence corrélées au vent réel.
- **Champ de vision** d'environ 75-90° horizontalement, réglable. Un léger élargissement avec la vitesse est possible.

**Sons :**
- **Vent** dont le volume et le timbre varient avec la vitesse air.
- **Claquement du tissu et sifflement des suspentes** à haute vitesse.
- **Bips du vario :** fréquence qui augmente avec le taux de montée, grave continu en descente.
- **Sons d'incident :** claquement d'une fermeture, froissement au regonflage.
- Tous ces sons sont confirmés comme catégories chez Ridge & Thermal [S1].

## 5. Retours visuels et sonores de la physique

- **La voile se déforme réellement** : courbure en virage, froissement du bout d'aile aux oreilles, fermeture frontale en « fer à cheval », regonflage par vague [Confirmé R&T, S1].
- **Les suspentes se détendent** quand la voile se ferme [Confirmé R&T, S1].
- **Wingover et spirale :**
  - le force G se ressent via la caméra (enfoncement, léger effet tunnel optionnel) ;
  - le vent monte en volume ;
  - l'horizon bascule fortement.
- **Posé raté :** ragdoll du pilote [Confirmé R&T, S1].
- **Aérologie lisible** : particules de vent en mode aide [Comparable, S5].

## 6. Interface, sol et pliage

- **Interface :**
  - Ridge & Thermal mise sur un **instrument simulé dans le monde** (vario e-ink) plutôt que sur un HUD [Confirmé R&T, S1].
  - Il existe un menu de réglage du vent et de l'heure, mais la forme exacte des menus n'est pas documentée publiquement.
  - **Recommandation :** HUD masqué par défaut, avec un mode « aide » qui l'active.
- **Décollage :** pas encore de décollage à pied chez Ridge & Thermal, c'est prévu (« marcher, courir, décoller ») [S1]. Notre cahier des charges (Hike & Fly) en a besoin : gonflage face voile ou dos voile, course, mise en charge.
- **Atterrissage :** au sommet de la falaise, avec ragdoll en cas de choc [S1].
- **Pliage et rangement de la voile :** **aucune mention** publique chez Ridge & Thermal. C'est un point de différenciation possible pour Ch'Mickair.

## 7. Liste priorisée pour Unity 6 URP

Échelle des coûts : **faible** (moins de 0,5 ms GPU), **moyen** (0,5-2 ms), **élevé** (plus de 2 ms), sur un **Mac M1 Pro** à 1080p. Pour le **Web**, il faut compter un coût 2 à 4 fois plus élevé, des fonctions absentes en WebGL2 (compute shaders, entre autres) et une cible WebGPU encore expérimentale dans Unity 6.

### P1 — indispensable (le cœur de « l'exceptionnel »)

| # | Fonctionnalité | Technique Unity recommandée | Coût M1 Pro / Web |
|---|---|---|---|
| 1 | Perspective atmosphérique et brume de distance | Diffusion Rayleigh/Mie dans un *Full Screen Pass Renderer Feature* ou une fonction de brouillard personnalisée dans les shaders de terrain. Couleur tirée du ciel. | Faible / faible |
| 2 | Ciel physique et heure du jour | Skybox procédurale (Shader Graph, Bruneton simplifié ou Hillaire précalculé en LUT). Soleil directionnel, ambiance par *Environment Lighting* mise à jour. | Faible / faible (LUT précalculées pour le Web) |
| 3 | Terrain réel de grande étendue | **Unity Terrain** en tuiles (heightmap IGN RGE ALTI 5-25 m) avec LOD natif, ou maillage de tuiles personnalisé en *quadtree*. *Streaming* par tuiles. | Moyen / moyen (limiter la distance de vue et la taille des tuiles) |
| 4 | Textures du sol réalistes | Shader Graph de terrain : splat procédural (pente, altitude, orientation) mélangé à une **orthophoto** IGN. Triplanar sur les falaises, macro-variation, *detail normals*. | Moyen / moyen (moins de couches sur le Web) |
| 5 | Voile en tissu et suspentes visibles | Simulation masses-ressorts « maison » (Burst/Jobs en natif, version simplifiée sur le Web). Maillage de voile déformé par vertex. Suspentes en *LineRenderer* ou rubans instanciés. | Moyen CPU / élevé CPU sur le Web (pas de multithread Burst en WebGL : réduire le nombre de nœuds) |
| 6 | Caméra 1re personne en pendule | Rig maison : caméra attachée à la tête du pilote, filtre ressort-amortisseur sur le roulis et le tangage, regard libre. **Cinemachine 3** pour les autres vues (3e personne, cinématiques). Bruit de turbulence avec Cinemachine Noise ou Perlin corrélé au vent. | Faible / faible |
| 7 | Cockpit visible : mains, freins, élévateurs, sellette, jambes, vario | Modèles low-poly (CC0 ou maison) avec animation procédurale : IK des bras vers les poignées de frein (*Animation Rigging*, contrainte *Two Bone IK*). Vario en *RenderTexture* ou UI *World Space*. | Faible / faible |
| 8 | Audio du vol | `AudioSource` en boucle pour le vent, avec pitch et volume indexés sur la vitesse air (*AudioMixer*, filtre passe-bas). Vario synthétisé avec `OnAudioFilterRead` en natif, WebAudio ou samples sur le Web. Sons de fermeture déclenchés par la physique. | Faible / faible |

### P2 — gros gain de réalisme

| # | Fonctionnalité | Technique Unity recommandée | Coût M1 Pro / Web |
|---|---|---|---|
| 9 | Cumulus et base des nuages | En natif : **nuages volumétriques raymarchés** (bruit 3D, *Renderer Feature*, rendu en demi ou quart de résolution + reprojection temporelle). Sur le Web : **impostors ou billboards** de cumulus éclairés, ou couche 2,5D. | Élevé (1,5-3 ms) / nuages volumétriques **non viables** sur le Web, impostors faibles |
| 10 | Ombres de nuages au sol | Texture de bruit défilante projetée (*Light Cookie* sur le soleil ou échantillonnage dans le shader terrain), cohérente avec la position des nuages. | Faible / faible |
| 11 | Forêts et végétation | Arbres instanciés (`Graphics.RenderMeshInstanced` / *GPU instancing*), impostors octaédriques au loin. Herbe en instancing près du sol. | Moyen / moyen (densité réduite) |
| 12 | Eau (lacs, mer) | Shader Graph : Fresnel, normales qui défilent, reflet de la skybox, scintillement du soleil, couleur selon la profondeur. Pas de réflexion planaire sur le Web. | Faible-moyen / faible |
| 13 | Ombres de qualité près de la sellette | URP *Main Light Shadows* en 2-4 cascades, distance adaptative selon la hauteur sol. *Contact shadows* non dispo : ombre de la voile au sol par *decal* URP à l'approche. | Moyen / moyen (1-2 cascades) |
| 14 | Retours d'incidents | Déformation de la voile (P1 #5), son de claquement, secousse de caméra, vibration de la manette (*Input System*). | Faible / faible |
| 15 | Post-traitement | URP *Volume* : Tonemapping, Bloom léger, *Color Adjustments*, *Vignette* très légère, éventuellement exposition auto maison. | Faible-moyen / faible (bloom basse résolution) |

### P3 — finitions et différenciation

| # | Fonctionnalité | Technique Unity recommandée | Coût M1 Pro / Web |
|---|---|---|---|
| 16 | Visualisation de l'aérologie (mode aide) | *VFX Graph* en natif (compute), *Particle System* (Shuriken) sur le Web. | Faible / faible |
| 17 | Ragdoll au posé raté | Unity *Ragdoll* (`CharacterJoint`), activé à l'impact. | Faible / faible |
| 18 | Gonflage, course et décollage à pied | Machine à états, voile tissu au sol, animation du pilote (*Animator* + IK). | Moyen CPU / moyen |
| 19 | **Pliage et rangement de la voile** (absent de Ridge & Thermal) | Mini-jeu par étapes : animation de la voile en accordéon (*blend shapes* ou morph du maillage) et passage au sac. | Faible / faible |
| 20 | Effets de vitesse et force G | Légère variation du champ de vision, voile sombre aux bords en spirale forte, son grave. | Faible / faible |
| 21 | VR plus tard | OpenXR (natif uniquement). | — / non |

## 8. Points de vigilance

- **Budget 0 € et licences.** Les Google Photorealistic 3D Tiles (utilisées par Glider Sim) sont **exclues** : licence, quotas et coûts. Il faut utiliser les données IGN en licence ouverte Etalab (à vérifier et lister dans `docs/CREDITS.md`) ou du procédural.
- **Export Web.** La simulation de tissu, les nuages volumétriques et la densité de végétation devront avoir des **niveaux de qualité séparés** natif / Web. Il faut prévoir un réglage « Qualité » dès le départ.
- **Ce qui différencie Ridge & Thermal, c'est la physique du tissu.** Une caméra 1re personne « exceptionnelle » perd beaucoup si la voile au-dessus est un maillage rigide animé. La simulation de voile (P1 #5) est donc **le plus gros chantier**.

## Sources

- [S1] Site officiel : https://www.ridgeandthermal.com/ (consulté le 12/11/2026). Liens trouvés dans son script : Patreon https://www.patreon.com/cw/ridgeandthermal, YouTube https://www.youtube.com/@GabriGlider, Discord https://discord.gg/66JnRK6MU2, Facebook https://www.facebook.com/RidgeAndThermal/, Instagram https://www.instagram.com/ridgeandthermal, TikTok @ridgeandthermal. Pas encore d'URL Steam.
- [S2] https://www.patreon.com/ridgeandthermal/posts/new-version-174278906 : **HTTP 403, connexion requise, non lu.**
- [S3] Recherches web « Ridge & Thermal » (12/11/2026) : aucun article, forum ou test trouvé. YouTube non lu (page de consentement), Discord non lu (connexion requise).
- [S4] Cesium, « With Cesium, players fly the world in Glider Sim » (21/10/2025) : https://cesium.com/blog/2025/10/21/with-cesium-players-fly-the-world-in-glider-sim/ et https://community.cesium.com/t/new-user-story-glider-sim-using-cesium-for-unity/43855
- [S5] Glider Sim sur Steam : https://store.steampowered.com/app/1422940
- [S6] Cesium for Unity et Photorealistic 3D Tiles : https://cesium.com/learn/unity/unity-photorealistic-3d-tiles
- [S7] Paragliding Simulator sur Steam : https://store.steampowered.com/app/3349300
- [S8] Glide (Johan Hammes), annonce sur r/SimulationGaming, septembre 2024 (vue seulement dans un résumé de recherche web, page non lue directement).
