# Glossaire

**A\*.** Algorithme de recherche de chemin : il explore une grille de cases en privilégiant celles qui semblent proches de l'arrivée, avec un coût par case. Le projet l'utilise (`AStarGrid2D`) pour tracer les sentiers, à la cuisson. Voir la partie d de [jalon-01-monde-rando.md](jalon-01-monde-rando.md).

**Accélérateur.** Barre de pied qui raccourcit les suspentes avant et fait piquer la voile, pour la faire avancer plus vite. Voir la partie g.

**Accumulateur.** Variable qui garde le temps réel non encore simulé. Elle sert à exécuter le bon nombre de ticks à pas fixe, le reste servant à l'interpolation. Voir `SimClock` dans [jalon-00-fondations.md](jalon-00-fondations.md).

**ADR (Architecture Decision Record).** Document court qui consigne une décision technique : le contexte, la décision et ses conséquences. Les ADR du projet sont dans [decisions-techniques.md](decisions-techniques.md). Une décision n'est jamais effacée : une nouvelle ADR la remplace.

**Arrondi.** Geste qui freine progressivement juste avant le contact avec le sol, pour poser la voile en douceur. Voir la partie j.

**Assistant de thermique.** Vue de dessus de la trace des 30 dernières secondes de vol, centrée sur le pilote, cap en haut et colorée par le vario : vert pour l'ascendance, rouge pour la descente. Voir la partie l du [Jalon 3](jalon-03-aerologie-meteo.md).

**Autoload.** Nœud ou script créé automatiquement au lancement du jeu et accessible partout par son nom (ici `SimClock` et `Settings`). Déclaré dans la section `[autoload]` de `project.godot`.

**Base des cumulus.** Altitude à laquelle la vapeur d'une thermique humide se condense : c'est la base plate du nuage. Dans le jeu, tous les cumulus d'une journée partagent la même base, `convection_top()`. Voir les parties c et i du [Jalon 3](jalon-03-aerologie-meteo.md).

**BASE jump.** Saut depuis un point fixe (bâtiment, antenne, falaise, pont) avec un parachute. C'est l'une des deux disciplines du jeu, avec le parapente.

**Brise de pente.** Vent ascendant qui remonte un versant ensoleillé, sur quelques dizaines de mètres. Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**Brise de vallée.** Vent qui remonte la vallée l'après-midi, sous l'effet du réchauffement du fond ; il s'inverse la nuit. Dans le jeu, le relief est lissé sur environ 2 km. Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**CanvasLayer (couches).** Nœud qui dessine une interface par-dessus la scène, avec un numéro de couche : plus il est grand, plus l'interface est au-dessus. Voir la partie m du [Jalon 4](jalon-04-hike-and-fly.md).

**Chaikin (lissage de).** Méthode qui arrondit une ligne brisée : à chaque passe, chaque segment est remplacé par deux points, situés au quart et aux trois quarts. Deux passes suffisent à rendre un sentier naturel. Voir la partie d du [Jalon 1](jalon-01-monde-rando.md).

**Charge alaire.** Rapport entre la masse totale du pilote et du matériel et la surface de la voile, souvent exprimé en kg/m². Elle influence la vitesse, le taux de chute et la réaction de la voile aux sollicitations.

**Cisaillement.** Variation du vent avec l'altitude, en vitesse et surtout en direction. Dans le jeu, la direction tourne de `veer_deg_per_km` par kilomètre. Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**Cl et Cd.** Coefficients sans unité de la portance (Cl) et de la traînée (Cd) d'un profil. Ils ne dépendent que de la forme du profil et de l'incidence : ce sont eux qu'on étalonne. Voir la partie b.

**Contrainte unilatérale.** Contrainte qui n'agit que dans un sens : une suspente tire quand elle est tendue, mais ne pousse jamais. Voir la partie e.

**COOP / COEP.** En-têtes HTTP (*Cross-Origin-Opener-Policy* et *Cross-Origin-Embedder-Policy*) exigés par les navigateurs pour utiliser les threads WebAssembly. Notre export n'utilise pas les threads ([ADR-003](decisions-techniques.md)) : ils ne sont pas nécessaires aujourd'hui, mais `tools/serve_web.py` les envoie déjà.

**Crampons.** Matériel qui permet de marcher sur la neige et la glace, au-dessus de la ligne de neige. Voir la partie h du [Jalon 4](jalon-04-hike-and-fly.md).

**Cuisson (baking).** Calcul fait une seule fois, hors-ligne, dont le résultat est écrit sur disque pour que le jeu le relise au lancement : altitudes, lieux, sentiers, carte. Commande : `tools/bake_region.sh`. Voir la partie c du [Jalon 1](jalon-01-monde-rando.md).

**Cycle diurne.** Évolution de la journée au fil des heures : position du soleil, force des thermiques, plafond. Voir la partie c du [Jalon 3](jalon-03-aerologie-meteo.md).

**Déclencheur (thermique).** Point du relief où naît une thermique : pente exposée au soleil, roche, champ. La forêt et l'eau en déclenchent peu ou pas. Les déclencheurs sont tirés au chargement, avec un poids qui dépend de l'aptitude du sol. Voir la partie f du [Jalon 3](jalon-03-aerologie-meteo.md).

**Décrochage.** Moment où l'écoulement décolle de l'extrados, quand l'incidence dépasse un seuil : la portance s'effondre et la traînée explose. Voir la partie i.

**Déterminisme.** Propriété d'un programme qui produit toujours le même résultat à partir du même état et des mêmes entrées. Il est nécessaire pour rejouer un vol et pour le réseau. Voir ADR-005.

**DIN 33466.** Norme allemande de temps de marche, reprise par les clubs alpins pour les panneaux : 4 km/h à plat, 300 m/h de montée, 500 m/h de descente. Le temps est le plus grand des deux temps partiels, plus la moitié du plus petit. Voir la partie i du [Jalon 1](jalon-01-monde-rando.md).

**DT / tick.** Un *tick* est un pas de simulation. `DT` est sa durée, ici `1/120 s` (environ 8,33 ms). Tout ce qui est physique avance par ticks de durée constante, jamais au rythme de l'écran.

**Enrouler (une thermique).** Voler en cercles à l'intérieur d'une thermique pour prendre de l'altitude. Le pilote fantôme du Jalon 0 fait exactement cela.

**Export template.** Ensemble de fichiers précompilés par Godot pour une plateforme donnée (ici le Web). L'export assemble ces fichiers avec le projet pour produire le build final. Version requise : 4.7.2.

**Fermeture.** Repli d'un caisson de la voile quand la pression d'air qui le gonfle tombe (*collapse*). Elle peut être provoquée (touches X et C) ou subie. Voir la partie i.

**Fill-rate.** Débit de remplissage du GPU : nombre de pixels qu'il peut colorier par seconde. Avec un écran qui a beaucoup de pixels, le fill-rate devient le goulot d'étranglement ; voir la partie m du cours et [ADR-009](decisions-techniques.md).

**Finesse.** Rapport entre la distance horizontale parcourue et la hauteur perdue : vitesse sol divisée par taux de chute. Une finesse de 9 donne 9 km pour 1 000 m de hauteur, en air calme. Voir la partie a.

**Fœhn.** Vent fort qui franchit une chaîne de montagnes et redescend du côté sous le vent : chaud, sec et très turbulent. Il forme des nuages lenticulaires et des rabattants violents : c'est une situation à éviter. Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**Fonction de Tobler.** Formule de vitesse de randonnée, établie à partir de mesures : `v = 6 · exp(−3,5 · |S + 0,05|)` km/h, où `S` est la pente dans le sens de la marche. Elle donne environ 5 km/h sur le plat. Voir la partie k du [Jalon 1](jalon-01-monde-rando.md).

**Gradient de vent.** Augmentation de la vitesse du vent avec la hauteur, près du sol, à cause de la rugosité. Elle suit une loi logarithmique : `u(z) = u₁₀ · ln(z/z₀) / ln(10/z₀)`. Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**Hike & Fly.** Discipline qui combine la randonnée à pied et le vol libre : on marche jusqu'à un point haut, puis on décolle en parapente pour redescendre. Voir le [Jalon 4](jalon-04-hike-and-fly.md) : la boucle complète.

**Hypothèse de Taylor.** Hypothèse selon laquelle une turbulence est figée et emportée par le vent moyen : ce que l'on ressent en un point, à un instant donné, est ce qui se trouvait en amont à l'instant précédent. Voir la partie e du [Jalon 3](jalon-03-aerologie-meteo.md).

**Incidence.** Angle (noté α) entre la corde d'un profil, c'est-à-dire la ligne qui va du bord d'attaque au bord de fuite, et le vent relatif. Quand on freine, elle augmente. Voir la partie b.

**Inclinaison (bank).** Angle de roulis d'une voile ou d'un pilote dans un virage, mesuré depuis la verticale. En virage stabilisé, tan(φ) = V²/(g·R) ; le projet le calcule dans `DemoThermalPilot.bank_angle()` (environ 9,6° pour V = 10 m/s et R = 60 m). Voir la partie d du cours.

**Interpolation.** Calcul d'une valeur intermédiaire entre deux valeurs connues. Ici, l'affichage place le pilote entre son état au dernier tick et son état au tick suivant, selon `alpha`. Le mouvement reste fluide même si l'écran est plus rapide que la simulation.

**Inventaire.** Le sac du pilote et sa progression : pièces, matériel, objets et drapeaux de quête. Il a deux modes, illimité ou limité à 16 kg. Voir la partie c du [Jalon 4](jalon-04-hike-and-fly.md).

**Inversion.** Couche d'air où la température augmente avec l'altitude au lieu de diminuer. Elle bloque les thermiques et impose un plafond bas. Voir la partie a du [Jalon 3](jalon-03-aerologie-meteo.md).

**Jupe (skirt).** Bande verticale ajoutée sous le bord d'une tuile de terrain, pour cacher les fissures entre deux tuiles de niveaux de détail différents. Voir la partie f du [Jalon 1](jalon-01-monde-rando.md).

**Label3D.** Nœud Godot qui affiche un texte dans le monde 3D. Il peut faire face à la caméra (*billboard*) et garder une taille fixe à l'écran (`fixed_size`). Utilisé pour les noms des lieux et les poteaux indicateurs. Voir les parties i et j du [Jalon 1](jalon-01-monde-rando.md).

**Lenticulaire.** Nuage en forme de lentille, immobile au-dessus des crêtes, produit par le fœhn. Voir la partie i du [Jalon 3](jalon-03-aerologie-meteo.md).

**Ligne de neige.** Altitude (2 700 m, constante `SNOW_LINE`) au-dessus de laquelle le sol est enneigé : sans crampons, le randonneur ne peut plus monter. Voir la partie h du [Jalon 4](jalon-04-hike-and-fly.md).

**LOD (Level of Detail).** Niveau de détail : on utilise un maillage plus simple pour les objets lointains, afin d'économiser des triangles. Prévu pour le terrain au Jalon 1 ([ADR-006](decisions-techniques.md)).

**Masque de forêt.** Grille de densité (de 0 à 255) qui indique où il y a de la forêt. Elle est cuite dans `forest.u8`, lue par le shader du sol et par le placement des arbres : les deux restent d'accord. Voir les parties g et h du [Jalon 1](jalon-01-monde-rando.md).

**MNT / DEM / Heightfield.** Modèle numérique de terrain (*Digital Elevation Model*) : une grille de hauteurs qui décrit le relief réel. Le projet utilisera le MNT Copernicus GLO-30 (30 m de résolution) pour les sites réels. La classe `Heightfield` (`game/src/sim/heightfield.gd`) lit cette grille, quelle qu'en soit l'origine. Voir la partie e du [Jalon 1](jalon-01-monde-rando.md).

**MultiMesh.** Ressource Godot qui dessine de nombreuses instances d'un même maillage en un seul appel de dessin, avec une transformation par instance. Utilisée pour la forêt.

**Objet de collection.** Souvenir unique, trouvé une seule fois et rangé dans le carnet (touche I). Le jeu en compte douze, dont l'insigne des trois sommets. Voir la partie e du [Jalon 4](jalon-04-hike-and-fly.md).

**Objet utilitaire.** Gourde, barre, cordelette, batterie : on le consomme ou on l'utilise, et il réapparaît 15 minutes de temps de jeu après avoir été pris. Voir la partie e du [Jalon 4](jalon-04-hike-and-fly.md).

**Oreilles.** Pliage volontaire des bouts de voile, qui augmente la traînée et la chute pour une descente rapide. Touche B. Voir la partie i.

**Origine flottante.** Technique qui garde les positions de simulation près de zéro en déplaçant l'origine (stockée en flottants 64 bits) vers le pilote. Elle évite l'erreur d'arrondi des flottants 32 bits. Voir la partie d.

**Physical keycode.** Code d'une touche selon sa **position** physique sur le clavier, et non selon la lettre imprimée. La touche W est en haut à gauche sur QWERTY comme sur AZERTY, où elle porte la lettre Z. Les déplacements l'utilisent. Voir la partie n du [Jalon 1](jalon-01-monde-rando.md).

**Plafond (de thermique).** Altitude maximale à laquelle une thermique monte. Au-delà, elle se disperse et il faut en trouver une autre. Dans le jeu, le pilote fantôme revient au plancher quand il atteint le plafond. Au Jalon 3, il est donné par `convection_top()` (partie c du [Jalon 3](jalon-03-aerologie-meteo.md)).

**PNJ (personnage non joueur).** Personnage de la vallée à qui l'on parle avec la touche E : Lucie, Marcel, Anna. Voir la partie g du [Jalon 4](jalon-04-hike-and-fly.md).

**Polaire.** Courbe qui donne la vitesse de descente d'une voile en fonction de sa vitesse dans l'air. Elle permet de choisir la vitesse de vol la plus efficace. Voir la partie h de [jalon-02-physique-parapente.md](jalon-02-physique-parapente.md).

**Portance dynamique.** Ascendance produite quand le vent monte une pente ou une crête. Elle décroît avec la hauteur au-dessus du relief. Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**Pression dynamique.** Énergie cinétique de l'air par unité de volume, notée q = ½ρV², en pascals. Elle multiplie la surface et les coefficients pour donner la portance et la traînée. Voir la partie b.

**Pylône.** Support qui maintient le câble du téléphérique au-dessus du relief. Les pylônes sont réguliers, puis ajoutés là où le câble passerait trop près du sol. Voir la partie i du [Jalon 4](jalon-04-hike-and-fly.md).

**Quaternion.** Nombre à quatre composantes (x, y, z, w) de norme 1, qui encode une rotation 3D sans le blocage des angles de cardan. Voir la partie d.

**Quête.** Mission donnée par un personnage, suivie par un drapeau à trois états (absente, active, terminée). Voir la partie g du [Jalon 4](jalon-04-hike-and-fly.md).

**Rabattant.** Descente d'air qui retombe sous le vent d'un relief, avec des tourbillons. Dangereux près du sol. Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**Renderer.** Module de Godot qui transforme la scène en image. Le projet utilise **Compatibility** (WebGL 2) partout ([ADR-002](decisions-techniques.md)).

**Résolution 3D / `scaling_3d_scale`.** Proportion de la résolution d'affichage utilisée pour dessiner la scène 3D (1.0 = pleine résolution). L'interface 2D reste à pleine résolution. La valeur est réglée par `Quality` (`src/core/quality.gd`) ; voir la partie m du cours.

**Sauvegarde.** Écriture de la progression dans un fichier JSON (`user://progress.json`), faite à chaque changement d'inventaire et toutes les 20 secondes. Voir la partie d du [Jalon 4](jalon-04-hike-and-fly.md).

**Sellette.** Harnais qui relie le corps du pilote aux suspentes. Par extension, son déplacement latéral, qui incline le système dans les virages. Voir la partie g.

**Shader.** Programme écrit en langage proche du GLSL et exécuté sur la carte graphique. Il contient une étape par sommet (`vertex`) et une étape par pixel (`fragment`). Exemple : `shaders/terrain.gdshader`.

**Smoothstep.** Fonction qui passe doucement de 0 à 1 entre deux bornes, avec une courbe en « S ». Elle sert à mélanger deux couleurs sans frontière nette.

**Streaming.** Chargement à la demande : on ne garde en mémoire que les tuiles de terrain proches du joueur, et on charge les autres au fur et à mesure. Prévu au Jalon 1.

**TabContainer.** Conteneur d'interface qui affiche une page par onglet, comme le menu principal (Partir, Météo, Pilotage, Réglages). Voir la partie m du [Jalon 4](jalon-04-hike-and-fly.md).

**Taux de chute.** Vitesse verticale du pilote, comptée négative quand il descend. Le code la nomme `vario`. Une chute de 1,1 m/s fait perdre 66 m par minute. Voir la partie a.

**Téléphérique.** Remontée par câble de Saint-Aile au Cumulus, débloquée par le forfait. Voir la partie i du [Jalon 4](jalon-04-hike-and-fly.md).

**Thermique.** Masse d'air chaud qui monte. Le parapentiste y gagne de l'altitude en tournant à l'intérieur (on dit « enrouler » ou « centrer » la thermique). Le Jalon 3 la modélise : voir la partie f du [Jalon 3](jalon-03-aerologie-meteo.md).

**Tonemapping.** Conversion d'une lumière calculée, qui peut dépasser la luminosité maximale de l'écran, vers une image affichable. Le projet utilise la courbe ACES.

**user://.** Dossier réservé à un jeu pour y écrire ses données. Sur macOS, il se trouve dans Application Support ; dans le navigateur, il est stocké dans IndexedDB, propre à chaque adresse. Voir la partie d du [Jalon 4](jalon-04-hike-and-fly.md).

**Vario (variomètre).** Instrument qui indique la vitesse verticale de la voile, généralement avec un bip sonore en montée. Dans le HUD, la ligne « Vario » donne le taux de montée en mètres par seconde.

**Venturi.** Accélération du vent quand il passe entre deux reliefs qui le resserrent (col, vallée étroite). Voir la partie d du [Jalon 3](jalon-03-aerologie-meteo.md).

**wasm (WebAssembly).** Format binaire portable que les navigateurs exécutent à une vitesse proche du natif. Le moteur Godot exporté pour le Web est un fichier `index.wasm` d'environ 39 Mo.

**WebGL 2.** Interface de programmation graphique pour navigateur, basée sur OpenGL ES 3.0. C'est le seul rendu disponible pour l'export Web de Godot 4 : le renderer Compatibility la cible.

**XPBD.** *Extended Position-Based Dynamics* : méthode d'intégration qui corrige directement les positions pour respecter les contraintes, au lieu de calculer des forces de rappel. Elle reste stable avec des suspentes presque inextensibles. Voir la partie e.

**Z-fighting.** Scintillement qui apparaît quand deux surfaces sont presque à la même place : le GPU ne sait pas laquelle est devant, et alterne d'une image à l'autre. Les sentiers sont décalés légèrement vers la caméra pour l'éviter. Voir la partie i du [Jalon 1](jalon-01-monde-rando.md).
