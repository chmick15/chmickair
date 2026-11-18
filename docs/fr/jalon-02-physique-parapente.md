# Jalon 2 — Physique du parapente

> **Objectif du jalon.** Au Jalon 1, le randonneur marche. Ici, il vole. Le pilote fantôme disparaît : on le remplace par un **modèle de vol** (une voile et un pilote reliés par leurs suspentes) qui réagit aux freins, à l'accélérateur, à la sellette et à l'air. Le modèle est **étalonné sur la fiche d'une vraie voile**, la Windastur Bio M. Il sait gonfler la voile, décoller, se poser, se fermer et se rouvrir. Il s'affiche avec son vario sonore et ses quatre caméras. L'air reste calme : les thermiques et le vent arrivent au Jalon 3.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts et les formules.
> - 🛠️ **Pratique** : ce que tu tapes dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.
>
> Les extraits de code viennent du dépôt, avec le chemin du fichier. Quand une ligne est ajoutée ou simplifiée pour le cours, je le signale : le fichier réel ne la contient pas.

**Prérequis :** avoir suivi [jalon-01-monde-rando.md](jalon-01-monde-rando.md). `tools/run_tests.sh` doit afficher `50 test(s), 0 échec(s)` à la fin de ce jalon : 30 vérifications des jalons précédents et 20 vérifications de vol.

**Carte du dépôt (mise à jour du Jalon 2) :**

```
chmickair/
├── CLAUDE.md                 règles du projet
├── docs/                     cours FR + ES, ADR, cahier des charges, CHANGELOG
├── tools/
│   ├── calibrate_flight.sh   NOUVEAU : affiche la polaire simulée (étalonnage)
│   └── …                     godot.sh, run_tests.sh, export_web.sh, bake_region.sh
└── game/                     LE projet Godot (res://)
    ├── scenes/game/game.gd   chef d'orchestre : marche ET vol (passage de l'un à l'autre)
    ├── src/
    │   ├── core/             input_setup.gd (touches de vol), settings.gd (incidents, mode accessible, vario)
    │   ├── sim/flight/       SIMULATION PURE DU VOL : rigid_body, atmosphere, wing_spec,
    │   │                     paraglider, flight_bench, incident_bench
    │   ├── world/
    │   │   ├── flight/       paraglider_view (rendu), flight_audio (vario), flight_controls (clavier, manette)
    │   │   └── follow_camera.gd   les 4 vues de vol
    │   └── ui/flight_hud.gd  instruments de vol
    ├── tools/flight_calibrate.gd   banc d'étalonnage (sans fenêtre)
    └── tests/test_flight.gd        20 vérifications de vol
```

---

## a. Ce que doit ressentir un pilote

### 🧠 Explication

Un parapente ne « tombe » pas : il **descend en avançant**. Toute la physique du pilotage tient dans l'équilibre entre deux vitesses. Quatre notions suffisent pour lire une fiche de voile.

- **La polaire** relie la **vitesse dans l'air** (la vitesse par rapport au vent, celle que sent le pilote) au **taux de chute** (la vitesse verticale vers le bas). À chaque vitesse correspond une chute.
- **Le taux de chute** (en m/s) est la vitesse verticale du pilote, comptée négative quand il descend. Dans le code, c'est le `vario` : `pilot.velocity.y`. Une chute de 1,1 m/s fait perdre 66 m par minute.
- **La finesse** (ou plané) est le rapport entre la distance horizontale parcourue et la hauteur perdue : `finesse = vitesse sol / taux de chute`. Une finesse de 9 signifie que, sans vent, le pilote parcourt 9 m pour chaque mètre perdu : 1 500 m de haut donnent 13,5 km.
- **L'incidence** (angle d'attaque, notée α) est l'angle entre la corde du profil (la ligne qui va du bord d'attaque au bord de fuite) et le vent relatif. Quand on freine, l'incidence augmente.
- **La charge alaire** est la masse volante divisée par la surface de la voile. La Windastur Bio M a une surface à plat de 23,5 m² et un poids total volant (PTV) annoncé de 75 à 95 kg. Sa charge alaire va donc de 75 / 23,5 = **3,2 kg/m²** à 95 / 23,5 = **4,0 kg/m²**. Le modèle utilise par défaut 81 kg de pilote et 3,9 kg de voile, soit 84,9 kg, c'est-à-dire **3,6 kg/m²**. Plus la charge monte, plus la voile vole vite, et plus elle chute vite.

La fiche de la Windastur Bio M, taille M, donne les cibles suivantes. Le modèle les vise (voir partie h) :

| Réglage | Fiche constructeur | Simulé (ADR-019) |
|---|---|---|
| Bras hauts (« trim ») | 38 km/h, finesse 9,0 | 38,8 km/h, chute 1,16 m/s, finesse 9,2 |
| Freins 35 % (chute mini) | chute 1,1 m/s | 31,6 km/h, chute 1,02 m/s |
| Accélérateur à fond | 51 km/h | 52,4 km/h, chute 2,15 m/s, finesse 6,7 |

Le pilote **sent** ces trois états : bras hauts, il vole à peu près à 39 km/h en descendant d'environ 1,2 m/s ; freiné à 35 %, il descend le moins vite (plus lentement que bras hauts, mais il avance moins vite : c'est le réglage du plané lent) ; à l'accélérateur, il file à 52 km/h et descend deux fois plus vite. Dans l'accélérateur, la finesse chute à 6,7 : on va plus vite, mais on perd plus de hauteur pour chaque kilomètre.

### 🛠️ Pratique

1. Affiche les cibles de la fiche avec `sed -n 59,63p game/src/sim/flight/wing_spec.gd`. Tu lis `target_trim_kmh`, `target_top_kmh`, `target_min_sink` et `target_glide`.
2. Repère `windastur_bio_m()` (ligne 68) : c'est là que la voile reçoit son identité (`cells = 46`, `certification = "EN-B"`).
3. Lance `tools/calibrate_flight.sh` (partie h) : la première ligne affiche les cibles de la voile.

### ✏️ Exercice

1. Calcule la charge alaire pour un PTV de 75 kg, puis de 95 kg, avec une surface de 23,5 m². Résultats attendus : **3,2 kg/m²** et **4,0 kg/m²**.
2. Depuis 1 500 m d'altitude, sans vent, avec une finesse de 9,2, quelle distance horizontale peut-on parcourir ? Résultat attendu : **13,8 km** (1 500 × 9,2).

---

## b. Forces sur un profil : portance, traînée, atmosphère

### 🧠 Explication

Une voile est un profil d'aile étendu. L'air agit sur elle par une seule force, que l'on décompose en deux :

- la **portance** L, perpendiculaire au vent relatif, qui soutient le pilote ;
- la **traînée** D, dans le sens du vent relatif, qui freine le système.

Les deux se calculent avec la même recette :

```
L = Cl · q · S          D = Cd · q · S          q = ½ · ρ · V²
```

- **q** est la **pression dynamique** (en pascals) : l'énergie cinétique de l'air contre une surface. À 38,8 km/h (10,8 m/s) au niveau de la mer, `q = ½ · 1,225 · 10,8² ≈ 71 Pa`. Elle croît avec le **carré** de la vitesse : à deux fois la vitesse, la force est multipliée par quatre.
- **S** est la surface de référence (23,5 m² à plat pour la Windastur).
- **Cl** et **Cd** sont les **coefficients** sans unité. Ils ne dépendent que de la forme du profil et de l'incidence. Ce sont eux qu'on étalonne.
- **ρ** est la masse volumique de l'air, en kg/m³.

**Les coefficients du profil.** Le fichier `game/src/sim/flight/wing_spec.gd` contient les valeurs par défaut. Les angles sont en radians :

```gdscript
var cl_slope: float = 3.6        ## dCl/dα
var alpha_zero: float = -0.105  ## α de portance nulle (profil très cambré)
var alpha_stall: float = 0.29    ## Décrochage (≈ 16,6°)
var cd0: float = 0.013           ## Traînée de profil
var cd_induced: float = 0.045    ## k : Cd += k·Cl²
```

- **Portance linéaire.** Avant le décrochage, `Cl = 3,6 · (α − α₀)`. Chaque degré d'incidence ajoute environ 0,063 de Cl (3,6 × π/180).
- **Incidence de portance nulle.** `alpha_zero` vaut −0,105 rad, soit −6°. Un profil symétrique ne porte qu'à 0° d'incidence ; celui-ci porte encore à −6°, car son profil est très cambré. Cette cambrure est la raison pour laquelle une voile vole à faible incidence, et donc vite.
- **Traînée polaire.** Le code suit la polaire classique `Cd = cd0 + k·Cl²`. La traînée de profil `cd0` (0,013) est fixe ; la traînée induite `k·Cl²` (0,045·Cl²) croît avec la portance. Exemples : à Cl = 0,5, Cd = 0,013 + 0,045 × 0,25 = 0,024 ; à Cl = 1,0, Cd = 0,058. Ces deux termes s'opposent, et c'est pour cela qu'il existe une vitesse de finesse maximale.
- **Décrochage.** Au-delà de `alpha_stall` (0,29 rad, environ 16,6°), l'écoulement décolle de l'extrados. La portance chute (25 % de perte, `stall_lift_drop`) et la traînée explose (`cd_stall` = 0,45). Le code ne fait pas une marche brutale mais une transition exponentielle :

```gdscript
		var k := 1.0 - exp(-(alpha - a_stall) / 0.07)
		cl = cl_max * (1.0 - spec.stall_lift_drop * k)
```

**L'atmosphère standard.** `game/src/sim/flight/atmosphere.gd` donne la masse volumique de l'air selon l'altitude, avec le modèle de l'atmosphère type de l'OACI :

```gdscript
static func air_density(altitude_m: float) -> float:
	return 1.225 * pow(maxf(1.0 - 2.2558e-5 * altitude_m, 0.1), 4.2559)
```

Soit ρ = 1,225 · (1 − 2,2558·10⁻⁵ · h)^4,2559.

**Exemple à 2 000 m.** `2,2558·10⁻⁵ × 2 000 = 0,0451`, donc `1 − 0,0451 = 0,9549`. Puis `0,9549^4,2559 = 0,822`, et `ρ = 1,225 × 0,822 ≈ 1,007 kg/m³`. Le commentaire du code indique 1,007 ; le calcul exact donne 1,0065, l'écart est un arrondi. C'est **18 % de moins** qu'au niveau de la mer.

Conséquence réelle : à même portance, la voile doit aller plus vite en altitude, d'environ √(1,225 / 1,007) ≈ **10 %** à 2 000 m. C'est pour cela qu'un pilote d'altitude vole plus vite « au compteur » que la fiche ne le laisse croire.

### 🛠️ Pratique

1. Vérifie la formule de l'atmosphère dans le Terminal : `python3 -c "print(1.225*(1-2.2558e-5*2000)**4.2559)"`. Tu dois lire environ **1,006** (le commentaire du code dit 1,007).
2. Retrouve les coefficients : `grep -n "cl_slope\|alpha_zero\|alpha_stall\|cd0\|cd_induced" game/src/sim/flight/wing_spec.gd`.

### ✏️ Exercice

1. Calcule la masse volumique de l'air à 3 000 m. Résultat attendu : **0,909 kg/m³**.
2. Toujours à 3 000 m, à même coefficient de portance, quelle vitesse air faut-il pour porter le même poids qu'à 38,8 km/h au niveau de la mer ? Calcul : 38,8 × √(1,225 / 0,909). Résultat attendu : **environ 45 km/h**.

---

## c. Le choix du modèle : deux corps rigides, air enfermé

### 🧠 Explication

Pourquoi deux corps, et pas un seul ? Une voile seule ne se balance pas comme un parapente ; un pilote seul ne se comporte pas comme une voile. Les phénomènes qui font un parapente (la voile qui passe derrière le pilote, le balancement, les virages) naissent du **couplage** entre les deux :

- la **voile** pivote autour de ses points d'attache, les mousquetons ;
- le **pilote**, assis dans sa sellette, pèse 81 kg et traîne dans l'air ;
- les **suspentes** les relient, et elles ne peuvent que tirer : elles ne poussent jamais.

Le modèle représente donc deux objets. Dans `game/src/sim/flight/paraglider.gd`, ce sont deux instances de `SimRigidBody`, `canopy` pour la voile et `pilot` pour le pilote.

**L'air enfermé.** La voile contient de l'air dans ses caissons. Cet air suit la voile quand elle bouge : il a donc de l'**inertie**, mais il ne **pèse** rien, puisqu'il est retenu par le tissu. Il faut distinguer deux masses :

- la **masse inertielle** : ce qui résiste à l'accélération (`mass`) ;
- la **masse pesante** : ce qui subit la pesanteur (`gravity_mass`).

Le code les sépare dans la construction de la voile :

```gdscript
	var air_volume := spec.flat_area * spec.mean_chord() * 0.13 * 0.65
	canopy.gravity_mass = spec.canopy_mass
	canopy.mass = spec.canopy_mass + 1.2 * air_volume + 2.5
```

Avec la Windastur : la corde moyenne vaut 23,5 / 11 = 2,14 m, et le volume d'air approché vaut 23,5 × 2,14 × 0,13 × 0,65 ≈ **4,2 m³**. La masse de cet air (1,2 kg/m³, proche de la densité au sol) est d'environ 5,1 kg, auxquels s'ajoute un forfait de 2,5 kg pour le tissu et les suspentes en mouvement. La masse inertielle de la voile est donc d'environ **11,5 kg**, pour une masse pesante de **3,9 kg**. Ce rapport explique les **abattées** typiques : la voile, lourde d'inertie, réagit lentement aux mouvements du pilote, et elle continue de tourner quand il s'arrête.

Le pilote, lui, a une masse de 81 kg et une inertie de (11, 9, 8) kg·m² (ligne 193 de `paraglider.gd`). Sa traînée est donnée par une surface de 0,62 m² (`PILOT_CDA`), qui inclut la sellette et environ 300 m de suspentes. Comme la voile fait 23,5 m², cette traînée correspond à un coefficient de 0,62 / 23,5 ≈ 0,026 sur la voile : elle est du même ordre que la traînée de la voile elle-même. C'est pour cela que le pilote compte dans la finesse.

### 🛠️ Pratique

1. Lis la construction des masses : `sed -n 179,193p game/src/sim/flight/paraglider.gd`.
2. Calcule la masse inertielle de la voile à partir des lignes ci-dessus : 3,9 + 1,2 × 4,24 + 2,5 ≈ **11,5 kg**.

### ✏️ Exercice

Dans `paraglider.gd`, ligne 183, remplace `1.2 * air_volume` par `0.0`. La masse inertielle tombe à 6,4 kg. Relance `tools/calibrate_flight.sh`. Les valeurs en régime stable (vitesse, chute, finesse) doivent bouger très peu : en régime établi, l'accélération est nulle, donc l'inertie n'intervient pas. Elle ne joue que pendant les transitions (virages, fermetures). Remets ensuite `1.2 * air_volume`.

---

## d. Corps rigides en 3D : position, orientation, inertie

### 🧠 Explication

Un corps rigide a deux mouvements : il **se déplace** (son centre de masse) et il **tourne**. Le fichier `game/src/sim/flight/rigid_body.gd` stocke l'état de chaque corps :

| Variable | Rôle | Unité |
|---|---|---|
| `position` | centre de masse, dans le repère local de simulation | m |
| `orientation` | quaternion : l'orientation du corps | sans unité |
| `velocity` | vitesse du centre de masse | m/s |
| `angular_velocity` | vitesse de rotation, dans le repère monde | rad/s |
| `inertia` | moments d'inertie principaux, dans le repère du corps | kg·m² |

**Le quaternion.** Une rotation 3D pourrait s'écrire avec trois angles (lacet, tangage, roulis). Mais ces angles se bloquent entre eux (le « blocage de cardan ») et leur calcul est coûteux. Un quaternion `(x, y, z, w)` de norme 1 encode une rotation d'angle θ autour d'un axe unitaire u : `w = cos(θ/2)` et `(x, y, z) = sin(θ/2) · u`. Il se compose par produit, se renormalise facilement, et ne se bloque jamais.

**Mise à jour de l'orientation.** Une vitesse angulaire ω, appliquée pendant un petit pas h, fait tourner le corps d'un vecteur de rotation `ω · h`. La fonction `_rotate` applique la dérivée du quaternion, puis renormalise pour éviter que l'erreur d'arrondi ne le fasse grossir :

```gdscript
func _rotate(rot: Vector3) -> void:
	var dq := Quaternion(rot.x, rot.y, rot.z, 0.0) * orientation
	orientation = Quaternion(orientation.x + 0.5 * dq.x, orientation.y + 0.5 * dq.y,
			orientation.z + 0.5 * dq.z, orientation.w + 0.5 * dq.w).normalized()
```

Le quaternion de petite rotation `(rot, 0)`, multiplié par l'orientation courante, donne la dérivée de l'orientation. On ajoute la moitié de cette dérivée, puis on normalise.

**Inertie et équation d'Euler.** Un corps résiste à la rotation selon son **inertie** I. Un couple τ fait varier la vitesse angulaire selon l'équation d'Euler des corps rigides :

```
I · ω̇ = τ − ω × (I · ω)
```

Le terme `ω × (I · ω)` est l'effet gyroscopique. Il n'apparaît que si les trois inerties diffèrent. Le code calcule tout dans le **repère du corps**, où I est diagonal, puis revient au repère monde :

```gdscript
	var w_local := orientation.inverse() * angular_velocity
	var iw := Vector3(inertia.x * w_local.x, inertia.y * w_local.y, inertia.z * w_local.z)
	var t_local := orientation.inverse() * torque - w_local.cross(iw)
	w_local += Vector3(t_local.x / inertia.x, t_local.y / inertia.y, t_local.z / inertia.z) * h
	angular_velocity = orientation * w_local
```

**Couple et point d'application.** Une force appliquée loin du centre crée un couple : `add_force_at(f, world_point)` ajoute `torque += (world_point − position) × f`. C'est ainsi que la portance d'un panneau situé à droite fait rouler la voile vers la gauche.

**Vitesse d'un point.** La vitesse d'un point quelconque du corps vaut `v + ω × r`, où r est le bras de levier depuis le centre de masse. C'est cette vitesse que voit chaque panneau de la voile (partie f) :

```gdscript
func point_velocity(world_point: Vector3) -> Vector3:
	return velocity + angular_velocity.cross(world_point - position)
```

**L'inertie de la voile.** Elle n'est pas choisie au hasard : `_build_geometry` la calcule comme une somme sur les 8 panneaux, chacun contribuant selon sa masse (proportionnelle à sa surface) et sa position. Un panneau loin du centre, comme un bout d'aile, pèse plus dans l'inertie en lacet et en roulis qu'un panneau central, car son bras de levier est plus grand.

**L'origine flottante.** Les positions du modèle sont relatives à une origine `origin_x`, `origin_y`, `origin_z`, stockée en flottants 64 bits (le `float` de GDScript). Dès que le pilote s'écarte de plus de 0,5 m de l'origine sur un axe, le code décale l'origine vers lui et ramène les positions locales près de zéro :

```gdscript
func _recenter() -> void:
	var p := pilot.position
	if absf(p.x) < ORIGIN_RECENTER and absf(p.y) < ORIGIN_RECENTER and absf(p.z) < ORIGIN_RECENTER:
		return
	origin_x += p.x
	origin_y += p.y
	origin_z += p.z
	pilot.shift_origin(p)
	canopy.shift_origin(p)
```

`ORIGIN_RECENTER` vaut 0,5 (`paraglider.gd`, ligne 21). Le contrôle a lieu à chaque tick. Comme le pilote avance à environ 10 m/s, le recentrage se produit en moyenne toutes les 5 à 6 ticks (0,5 / 10,8 s ≈ 0,046 s). La documentation du projet dit parfois « à chaque pas » : c'est l'ordre de grandeur, mais le décalage n'a lieu que lorsque le seuil est dépassé.

### 🛠️ Pratique

1. Lis l'intégration d'un sous-pas : `sed -n 56,69p game/src/sim/flight/rigid_body.gd`.
2. Repère `point_velocity` et `add_force_at` : `grep -n "func " game/src/sim/flight/rigid_body.gd`.
3. Lis le calcul de l'inertie de la voile : `sed -n 184,190p game/src/sim/flight/paraglider.gd`.

### ✏️ Exercice

1. Un corps tourne à 1 rad/s autour de son axe de lacet. Quel angle parcourt-il en un pas de 1/120 s ? Résultat attendu : **1/120 rad, soit 0,48°**.
2. Un point est à 2 m du centre de masse, et le corps tourne à 0,5 rad/s, sans translation. Quelle est la vitesse de ce point ? Calcul : ω × r = 0,5 × 2. Résultat attendu : **1,0 m/s**. Vérifie-le en pensant à la formule de `point_velocity`.

---

## e. XPBD : intégrer, corriger, déduire

### 🧠 Explication

Le modèle doit relier la voile au pilote par des suspentes **inextensibles** : une suspente ne s'allonge pas, elle est tendue ou détendue. Résoudre cela avec des ressorts donne des systèmes **raides**, qui explosent dès que le pas de temps est trop grand. **XPBD** (*Extended Position-Based Dynamics*, Müller et al., 2020) contourne le problème : on ne calcule pas des forces de tension, on **corrige directement les positions** pour respecter les contraintes.

Un sous-pas de durée h se déroule en trois étapes :

1. **Intégrer.** Appliquer les forces (poids, air) pour prédire la position et l'orientation (`integrate`).
2. **Corriger.** Pour chaque suspente trop longue, rapprocher légèrement ses deux extrémités, en tenant compte de la masse de chaque corps (`_solve_lines`). Le sol est traité de la même manière (`_solve_ground`).
3. **Déduire.** La vitesse est la différence entre la position corrigée et celle du début du pas, divisée par h (`update_velocities`). C'est là que la correction de position devient une vitesse.

```
  sous-pas h :
  1. INTÉGRER   v ← v + (F / m)·h          x* ← x + v·h
  2. CORRIGER   x* ← x* + Δx               (suspentes, sol)
  3. DÉDUIRE    v ← (x* − x_début) / h
```

Le système complet, de haut en bas :

```
                  VOILE   corps rigide, arc de 8 panneaux
          ╭───────────────────────────────────────────────╮
          ╰─┬──┬──┬──────────────────────┬──┬──┬─────────╯
            │  │  │   6 suspentes        │  │  │
            │  │  │   (3 par côté,       │  │  │   unilatérales :
            │  │  │    tirent, ne        │  │  │   elles tirent,
            ▼  ▼  ▼    poussent pas)     ▼  ▼  ▼   ne poussent pas
          ┌──────────────────────────────────────┐
          │   mousquetons (fixés au pilote)      │
          └───────────────────┬──────────────────┘
                              │  sellette
          ┌───────────────────┴──────────────────┐
          │   PILOTE   corps rigide, 81 kg       │
          └───────────────────┬──────────────────┘
                              │  pieds
          ────────────────────┴────────────────────  sol
```

**Contrainte unilatérale.** Une suspente n'agit que si elle est tendue. Dans `_solve_lines`, la distance `c` entre les deux points d'attache est comparée à la longueur de repos :

```gdscript
		var c := dist - length
		if c <= 0.0:
			continue  # suspente détendue : elle ne pousse pas
```

Si `c ≤ 0`, la suspente est détendue et on ne fait rien. Si `c > 0`, elle est trop longue et on la corrige.

**Masse généralisée inverse.** Pour corriger une position au point r, dans la direction n, il faut savoir combien le corps bouge réellement. Un corps répond de deux façons : par sa translation (1/m) et par sa rotation (la masse « vue » au point r). Le code fait la somme des deux :

```gdscript
func generalized_inv_mass(r: Vector3, n: Vector3) -> float:
	var rn := r.cross(n)
	return 1.0 / mass + rn.dot(inv_inertia_world(rn))
```

**La correction.** Pour une suspente tendue de `c`, la correction est `Δλ = −c / (w + α̃)`, où `w` est la somme des masses généralisées inverses des deux extrémités, et `α̃` la **compliance** :

```gdscript
		var compliance := 2e-7 / (h * h)  # ~0,2 mm d'allongement par 1 000 N
		var dl := -c / (w + compliance)
```

La compliance est une souplesse. `2·10⁻⁷ m/N` signifie qu'une suspente s'allonge de 0,2 mm sous 1 000 N. Rapportée au pas h, elle devient `α̃ = α / h²`. Pour h = 1/600 s, on obtient α̃ = 2·10⁻⁷ × 600² = **0,072**. La compliance rend la rigidité indépendante du nombre de sous-pas : sans elle, la contrainte serait parfaitement rigide, et le résultat dépendrait trop du pas de temps.

La tension d'une suspente se déduit de la correction : `tension += -dl / (h * h)`. C'est elle qui sert au facteur de charge affiché dans le HUD (`g_load`).

**Le sous-pas complet.** Le modèle fait 5 sous-pas par tick de 1/120 s, soit **600 Hz** :

```gdscript
func _substep(h: float) -> void:
	_apply_forces()
	canopy.integrate(h)
	pilot.integrate(h)
	_solve_lines(h)
	_solve_ground(h)
	canopy.update_velocities(h)
	pilot.update_velocities(h)
```

### 🛠️ Pratique

1. Lis l'ordre des étapes d'un sous-pas : `sed -n 342,349p game/src/sim/flight/paraglider.gd`.
2. Lis la contrainte unilatérale et la correction : `sed -n 498,511p game/src/sim/flight/paraglider.gd`.
3. Calcule la compliance pour un sous-pas de 1/600 s : `python3 -c "h=1/600; print(2e-7/h**2)"`. Tu dois lire **0,072**.

### ✏️ Exercice

Dans `paraglider.gd`, ligne 18, remplace `const SUBSTEPS := 5` par `const SUBSTEPS := 1`. Le pas du solveur passe de 600 Hz à 120 Hz. Relance `tools/calibrate_flight.sh` et compare les colonnes avec le tableau de la partie h. Si les chiffres bougent beaucoup, ou si la voile oscille, c'est que les suspentes sont trop souples pour un pas aussi grand : c'est la preuve que le nombre de sous-pas compte. Remets ensuite `SUBSTEPS := 5`.

---

## f. La voile en arc et ses 8 panneaux

### 🧠 Explication

La voile réelle est un **arc**. Vue de face, elle n'est pas plate : ses bouts sont en arrière et le centre est en avant. Le fabricant donne deux portées :

- la **portée à plat** `flat_span` = 11 m, la largeur de la voile dépliée ;
- la **portée projetée** `projected_span` = 8,8 m, la distance entre les bouts vue du dessus.

**Résoudre l'arc.** Un arc de cercle de longueur 11 m a un demi-angle φ (en radians) et un rapport entre portée projetée et portée à plat égal à `sin(φ)/φ`. Ici, `sin(φ)/φ = 8,8 / 11 = 0,8`. Il n'y a pas de formule inverse simple : le code cherche φ par la **méthode de Newton**, qui part d'une valeur et se corrige avec la pente :

```gdscript
	var ratio := spec.projected_span / spec.flat_span
	var phi := 1.0
	for i in 30:  # méthode de Newton
		var f := sin(phi) / phi - ratio
		var df := (phi * cos(phi) - sin(phi)) / (phi * phi)
		phi -= f / df
	arc_half_angle = phi
	arc_radius = spec.flat_span / (2.0 * phi)
```

La fonction est `f(φ) = sin(φ)/φ − 0,8`, sa dérivée est `f'(φ) = (φ·cos φ − sin φ)/φ²`, et chaque pas applique `φ ← φ − f/f'`. Trente itérations suffisent largement. Le résultat est **φ ≈ 1,131 rad (64,8°)**, d'où un rayon d'arc `R = 11 / (2 × 1,131) ≈ 4,86 m`.

**Les 8 panneaux.** L'arc est découpé en 8 bandes d'envergure égale (`PANELS := 8`). Chaque panneau a une position `eta` entre −1 (bout gauche) et +1 (bout droit) : `eta = −1 + (i + 0,5) · 2/8`. Sa **corde** suit une répartition presque elliptique, `c = √(1 − 0,82·η²)`, puis le code l'échelonne pour que la surface totale fasse exactement 23,5 m². Au centre (η = ±0,125), la corde vaut environ **2,52 m** ; au bout (η = ±0,875), environ **1,55 m**. La surface d'un panneau central vaut 2,52 × 1,375 ≈ **3,47 m²**.

**L'incidence locale de chaque panneau.** Chaque panneau reçoit le vent relatif **au point où il se trouve**. Ce vent combine la translation de la voile, sa rotation (vitesse angulaire fois bras de levier) et le vent de l'air (nul au Jalon 2) :

```gdscript
		var w := wind - canopy.point_velocity(p_world)
		var wp := w - s * w.dot(s)
		var alpha := atan2(wp.dot(n), -wp.dot(f))
```

- `w` est le vent relatif au point ;
- `wp` retire sa composante le long de l'envergure, car le panneau ne voit que l'écoulement dans le plan de sa corde ;
- `alpha` est l'angle entre cet écoulement et la corde.

**La direction de la portance.** La portance est perpendiculaire au vent relatif, et la traînée lui est parallèle. Le code construit la direction de portance en retirant à la normale `n` sa composante dans le vent :

```gdscript
		var lift_dir := (n - w_hat * n.dot(w_hat)).normalized()
		var q := 0.5 * rho * v * v
		var force := (lift_dir * cl + w_hat * cd) * q * panel_area[i]
```

Chaque panneau pousse donc dans sa propre direction. La somme des huit forces donne la portance et la traînée de la voile. Les virages, le roulis et le lacet sortent de cette somme, car les huit forces ne sont jamais identiques : rien n'est codé « en virage ». Les bouts portent un peu moins, grâce à la perte de portance en bout d'aile (`tip_loss` = 0,20) :

```gdscript
		var tip := 1.0 - spec.tip_loss * panel_eta[i] * panel_eta[i]
```

### 🛠️ Pratique

1. Vérifie la solution de Newton : `python3 -c "import math; p=1.1311; print(math.sin(p)/p)"`. Tu dois lire **0,80**.
2. Lis la résolution de l'arc : `sed -n 133,143p game/src/sim/flight/paraglider.gd`.
3. Lis la boucle des panneaux : `sed -n 360,393p game/src/sim/flight/paraglider.gd`.

### ✏️ Exercice

1. Fais une itération de Newton à la main, en partant de φ₀ = 1,0. Calcule `f(1) = sin(1)/1 − 0,8 = 0,0415`, puis `f'(1) = cos(1) − sin(1) = −0,301`. Résultat : φ₁ = 1 − 0,0415 / (−0,301) ≈ **1,138**. La valeur exacte, 1,131, est atteinte en deux ou trois itérations de plus.
2. Vérifie que la surface totale vaut 23,5 m². Les cordes des quatre panneaux d'une moitié valent 2,52 m (η = ±0,125), 2,39 m (±0,375), 2,09 m (±0,625) et 1,55 m (±0,875). Chaque panneau a une surface égale à sa corde × 1,375 m (son envergure). Somme : 2 × 1,375 × (2,52 + 2,39 + 2,09 + 1,55) = 2 × 1,375 × 8,55 ≈ **23,5 m²**.

---

## g. Freins, accélérateur, sellette : la géométrie qui change

### 🧠 Explication

Le pilote agit sur la voile par trois commandes. Chacune modifie la **géométrie** : elle change les longueurs ou les points d'attache des suspentes, et pas seulement une force.

- **Les freins** tirent l'arrière du bord de fuite vers le bas et l'arrière. Ils **cambrent** le profil (`brake_camber` = 0,20 rad d'incidence de portance nulle à 100 %) et ils **raccourcissent** l'arrière du suspentage, ce qui **cabre** la voile (`brake_pitch` = 0,17 rad, soit environ 9,7°, à 100 %).
- **L'accélérateur** (sous le pied) raccourcit les suspentes avant et fait **piquer** la voile : `speedbar_pitch` = 0,10 rad, soit 5,7°, à fond. La voile vole plus vite, à moindre incidence.
- **La sellette** déplace le pilote de ±20 cm latéralement (`WEIGHT_SHIFT_M` = 0,20 m). Le système s'incline dans le virage sans toucher aux freins.

**Le calage recalculé.** Quand la géométrie change, les longueurs de suspentes doivent changer aussi, sinon les suspentes seraient détendues ou tendues par erreur. Le code recalcule donc, à chaque changement de calage, la longueur exacte de chaque suspente :

```gdscript
func _update_line_lengths() -> void:
	var pitch := -speedbar * spec.speedbar_pitch + (brake_left + brake_right) * 0.5 * spec.brake_pitch
	if absf(pitch - _line_pitch) < 1e-5:
		return
	_line_pitch = pitch
	var rest := _rest_canopy_transform(pitch)
	for ln in lines:
		ln[2] = (rest * (ln[1] as Vector3)).distance_to(ln[0])
```

Pour chaque suspente, `ln[1]` est le point d'attache sur la voile. `rest * ln[1]` est la position de ce point dans la pose de repos, au calage demandé. La distance à `ln[0]` (le mousqueton) est la longueur de repos de la suspente.

**La sellette dans le code.** La sellette ne déplace pas une masse : elle déplace les **points d'attache** du pilote. Le décalage est appliqué dans `_solve_lines` :

```gdscript
	var shift := Vector3(-weight_shift * WEIGHT_SHIFT_M, 0.0, 0.0)
```

**Le freinage asymétrique et l'effet latéral.** Un frein tiré seul freine le côté correspondant. Les panneaux de ce côté se cambrent plus, portent davantage, et la voile est poussée de ce côté. Dans un arc, ce côté porte aussi plus loin, et la voile tourne (lacet) et s'incline. Le paramètre `brake_asym_lift` (4,5) amplifie cet effet pour un frein seul :

```gdscript
		var sym := minf(brake_left, brake_right) * _panel_brake_weight(i)
		var asym := brake - sym
		var camber := sym + asym * spec.brake_asym_lift
```

- `sym` est la part commune aux deux freins : elle vaut zéro quand on ne tire qu'un frein.
- `asym` est la part propre à un frein seul.
- Le facteur `brake_asym_lift` = 4,5 est un paramètre **lumpé** : il regroupe des effets réels (déformation du tissu, air entraîné) qu'on ne modélise pas un par un (voir partie h).

Le frein agit surtout sur l'arrière du profil, pas sur les bouts. Le poids du frein par panneau est donné par `_panel_brake_weight` : zéro au centre (|η| < 0,1), un au bout, avec une courbe en `^0,7` :

```gdscript
	return pow(clampf((absf(panel_eta[i]) - 0.1) / 0.85, 0.0, 1.0), 0.7)
```

**Vitesse limitée des commandes.** Les freins et l'accélérateur ne suivent pas la demande instantanément. La position réelle se rapproche de la demande à vitesse limitée :

```gdscript
	brake_left = move_toward(brake_left, clampf(maxf(cmd_brake_left, _assist_brake), 0.0, 1.0), dt * BRAKE_RATE)
	brake_right = move_toward(brake_right, clampf(maxf(cmd_brake_right, _assist_brake), 0.0, 1.0), dt * BRAKE_RATE)
	speedbar = move_toward(speedbar, clampf(cmd_speedbar, 0.0, 1.0), dt * SPEEDBAR_RATE)
```

`BRAKE_RATE` = 2,5 course par seconde : une main parcourt toute la course de frein en 0,4 s. `SPEEDBAR_RATE` = 1,0 : un pied pousse l'accélérateur en 1 s.

**Le bug qui a imposé cette limite.** Avant ce garde-fou, une commande instantanée « téléportait » le suspentage : les longueurs de suspentes changeaient d'un coup, les contraintes ne suivaient pas, et la voile recevait une impulsion géométrique. Une vraie voile ne change pas de forme en un instant. La limite est donc à la fois physique et numérique (ADR-019).

### 🛠️ Pratique

1. Lis le calage recalculé : `sed -n 220,227p game/src/sim/flight/paraglider.gd`.
2. Repère les vitesses limitées : `grep -n "BRAKE_RATE\|SPEEDBAR_RATE" game/src/sim/flight/paraglider.gd`.
3. Dans le jeu, en vol, tiens la touche Gauche (ou A en QWERTY) : la jauge « Frein G » de l'écran de vol monte en environ **1,3 s**. C'est la rampe clavier de `flight_controls.gd` (partie n) qui fixe ce temps, la limite de 0,4 s du modèle n'étant atteinte qu'ensuite.

### ✏️ Exercice

1. Calcule le temps qu'il faudrait au frein pour atteindre 100 % si la commande sautait directement à 1 : 1 / 2,5 = **0,4 s**.
2. Calcule le déplacement latéral de la sellette à pleine course, avec `WEIGHT_SHIFT_M` = 0,20 m : c'est **20 cm**. Passe-le à `0.30` dans `paraglider.gd` (ligne 28), relance `tools/calibrate_flight.sh` et observe la ligne « virage sellette seule » du banc : la durée du tour doit changer. Remets `0.20`.

---

## h. L'étalonnage : la polaire simulée contre la fiche

### 🧠 Explication

Un modèle n'est crédible que s'il retrouve des chiffres mesurés. La référence ici est la **fiche constructeur** : vitesse bras hauts, vitesse accélérée, chute minimale, finesse. Le banc d'étalonnage, `game/src/sim/flight/flight_bench.gd`, fait voler la voile en air calme, en régime établi : 40 s de mise en régime, puis une moyenne sur 15 s.

```gdscript
static func steady(spec: WingSpec, brake_l: float, brake_r: float, bar: float, settle_s: float = 40.0) -> Dictionary:
```

Les commandes sont appliquées progressivement, en 2 s (`k = clampf(i / 240.0, 0.0, 1.0)`), comme un vrai pilote les donne. Pendant la mesure, le banc relève la vitesse air moyenne, la chute moyenne (`-pg.vario`), la finesse (vitesse sol divisée par la chute), l'incidence, le roulis, le facteur de charge et la présence d'un décrochage.

**Le tableau d'étalonnage** (ADR-019, sortie de `tools/calibrate_flight.sh`) :

| Réglage | Simulé | Fiche |
|---|---|---|
| Bras hauts | 38,8 km/h, chute 1,16 m/s, finesse 9,2 | 38 km/h, finesse 9,0 |
| Freins 35 % (chute mini) | 31,6 km/h, chute 1,02 m/s | chute 1,1 m/s |
| Accélérateur à fond | 52,4 km/h, chute 2,15 m/s, finesse 6,7 | 51 km/h |
| Décrochage | vers 65 % de frein | — |
| Virage, frein 30 % / 50 % | 360° en ~16 s / ~9 s | 12-18 s / 7-10 s |

Les écarts sont faibles : +0,8 km/h au bras hauts, +1,4 km/h à l'accélérateur. Les tolérances du test sont plus larges (partie o).

**Les paramètres « lumpés ».** Le modèle ne décrit pas un à un tous les effets : la déformation du tissu, l'air entraîné par les caissons, la traînée des suspentes. Ces effets sont regroupés dans quelques paramètres, documentés dans `wing_spec.gd` : les amortissements (`pitch_damping`, `yaw_damping`, `roll_damping`, 60 N·m par rad/s), l'efficacité latérale d'un frein seul (`brake_asym_lift`), le moment de sortie de décrochage (`stall_recovery`), et l'amortissement pendulaire (`PENDULUM_DAMPING`, dans `paraglider.gd`). Ils ne sont pas de la triche : ils remplacent des effets réels qui n'ont pas de modèle détaillé.

**Les quatre pièges rencontrés.** Étalonner a révélé quatre problèmes. Chacun a un remède dans le code.

1. **Décrochage permanent dû au calage cabré.** Une voile calée trop cabrée reste décrochée même après avoir relâché les freins : la portion centrale dépasse le seuil d'incidence, et rien ne la ramène vers l'avant. Le remède est un **calage piqué** de −0,035 rad (environ −2°), `trim_pitch` :

   ```gdscript
   var trim_pitch: float = -0.035    ## Calage voile / suspentes (rad, − = nez bas). Ce léger piqué
                                    ## fait « avancer » la voile seule : c'est lui qui la sort
                                    ## d'un décrochage parachutal quand on lève les mains.
   ```

2. **Oscillation numérique due à la précision 32 bits.** Les `Vector3` de Godot sont en flottants 32 bits. Leur précision dépend de la taille du nombre : à 12 km de l'origine du monde, l'arrondi atteint environ 1,4 mm. Or la vitesse est calculée comme une **différence de positions** divisée par h (1/600 s) : une erreur de 1,4 mm devient une vitesse parasite de 1,4 mm × 600 ≈ **0,8 m/s**. À 64 m de l'origine, l'erreur est plus petite, mais l'ADR-019 relève qu'elle suffisait encore à entretenir une fausse oscillation de tangage. Le remède est l'**origine flottante** : les positions du modèle restent près de zéro, et l'origine réelle est stockée en flottants 64 bits (`origin_x`, `origin_y`, `origin_z`). La partie d le détaille.

3. **Virages trop mous.** Avec le seul frein, la voile tournait trop lentement : 360° en 16 s à 30 %, au lieu de 12-18 s. Le remède est le **freinage asymétrique** : `brake_asym_lift` = 4,5 amplifie la part du frein qui n'est pas partagée (partie g).

4. **Piège du décrochage parachutal.** Une voile décrochée reste décrochée tant que les mains sont basses, et même mains hautes elle peut ne pas repartir. Il faut donc deux éléments : le calage piqué ci-dessus, qui pousse la voile vers l'avant quand on lâche les freins, et un **moment de sortie** qui dépend de l'excès d'incidence et de la fraction de mains hautes :

   ```gdscript
   var m := -spec.stall_recovery * (a_c - spec.alpha_stall) * hands * qc * spec.flat_area * spec.root_chord
   ```

   `hands` vaut 1 quand les mains sont hautes et 0 à 70 % de frein. Le moment est donc nul si on tient les freins, et il ramène la voile vers l'avant si on les lâche.

### 🛠️ Pratique

Lance le banc, depuis la racine du dépôt :

```bash
tools/calibrate_flight.sh
```

Le script importe d'abord les ressources Godot en silence, puis lance `game/tools/flight_calibrate.gd`. La sortie comporte :

- une ligne d'en-tête avec les cibles de la fiche ;
- dix lignes de polaire, une par réglage de frein et d'accélérateur, avec vitesse, chute, finesse, incidence, roulis et facteur G. Le mot **DÉCROCHÉ** signale un décrochage ;
- la ligne « virage sellette seule » et quatre lignes « virage frein ».

Compare la ligne `0.00   0.00` (bras hauts) avec le tableau ci-dessus.

### ✏️ Exercice

1. Calcule l'écart entre la vitesse simulée au bras hauts (38,8 km/h) et la fiche (38 km/h), en pourcentage : (38,8 − 38) / 38 ≈ **+2,1 %**. Vérifie que la première ligne du banc donne bien la même valeur.
2. Calcule la vitesse sol en bras hauts à partir de la finesse 9,2 et de la chute 1,16 m/s : 9,2 × 1,16 ≈ 10,7 m/s, soit **38,4 km/h**. Cette valeur doit être proche de la vitesse air simulée, car la voile est en air calme.

---

## i. Incidents : fermetures, décrochage, sorties

### 🧠 Explication

Le modèle traite trois familles d'incidents : la **fermeture**, le **décrochage**, et les **procédures** qui permettent d'en sortir. Tous les incidents peuvent être désactivés (partie n, réglages).

**La fermeture (*collapse*, « plegada » en espagnol).** Une fermeture survient quand la pression d'air sous un caisson tombe : l'intrados se vide et le caisson se replie. Le modèle ferme un panneau quand son **incidence filtrée** passe sous un seuil :

```gdscript
		var a_close := spec.collapse_alpha - 0.03 * absf(panel_eta[i])
```

`collapse_alpha` vaut −0,06 rad, soit −3,4°. L'incidence est **filtrée** sur environ 0,15 s (`panel_alpha_lp`) : une fermeture demande que l'intrados se dégonfle, ce qui prend un instant, donc un simple coup d'incidence ne suffit pas. Les bouts, peu chargés, tolèrent un peu plus (−0,03 × |η| de marge en plus). Une fois le seuil franchi, le caisson se ferme vite :

```gdscript
			if a_lp < a_close and v > 4.0:
				infl -= dt * 7.0  # l'intrados n'est plus sous pression : ça ferme vite
```

Avec `dt * 7`, un caisson passe de plein gonflage à 8 % en environ 0,13 s.

**La propagation.** Le tissu est continu : un caisson fermé entraîne ses voisins. Un caisson ne peut pas être plus gonflé que son voisin de plus de 0,45 :

```gdscript
		if i > 0:
			lo = minf(lo, panel_inflation[i - 1] + 0.45)
```

Le `+ 0,45` est un paramètre lumpé : il règle la vitesse de propagation d'une fermeture d'un caisson à l'autre.

**La réouverture et le pompage.** Quand l'incidence repasse au-dessus de `reinflate_alpha` (0 rad), le caisson se regonfle à `reinflate_rate` = 1,4 par seconde à 10 m/s, et plus vite quand on freine :

```gdscript
			infl += dt * spec.reinflate_rate * clampf(v / 10.0, 0.2, 1.5) * (1.0 + 1.5 * _panel_brake(i))
```

Freiner aide donc à rouvrir : c'est le **pompage**, la technique réelle de réouverture, qui consiste à tirer le frein du côté fermé pour relancer l'écoulement. Le modèle reproduit l'effet, sans le détail physique.

**Les oreilles.** Avec `big_ears` (touche B), les bouts (|η| > 0,7) sont forcés à 25 % de gonflage. C'est une fermeture volontaire qui augmente la traînée et la chute : une descente rapide, contrôlée.

**Le décrochage.** Au-delà de `alpha_stall`, le centre de poussée recule. La voile veut alors repartir vers l'avant dès que les freins sont relâchés. Le code ajoute un moment de sortie, proportionnel à l'excès d'incidence, à la pression dynamique et à la fraction de mains hautes (`hands`) : mains basses, le décrochage est tenu ; mains hautes, la voile sort toute seule. La voile est déclarée décrochée (`stalled`) quand au moins la moitié de ses panneaux sont au-delà du seuil.

**Les modes.** Deux réglages agissent sur le modèle, dans `game/scenes/game/game.gd` (`_apply_settings`) :

```gdscript
		paraglider.incidents_enabled = Settings.incidents_enabled and not Settings.accessible_flight
```

- **Incidents désactivés** : les caissons restent à plein gonflage (`infl = 1.0`), et `provoke_collapse` ne fait rien.
- **Mode accessible** : les incidents sont désactivés, et les freins sont bridés à 55 % (`flight_controls.gd`). L'étalonnage place le décrochage vers 65 % de frein : la limite de 55 % évite donc le décrochage, sans supprimer le virage.

**Les procédures réelles.** En cas de fermeture, on **contre** : on déplace la sellette du côté ouvert et on tire le frein du côté ouvert, pour que la voile tourne et se redresse. En cas de décrochage, on **lâche les freins** et on attend que la voile sorte. Ces procédures marchent dans la simulation pour une raison simple : le modèle calcule les mêmes grandeurs que la réalité (incidence locale, freins, déplacement du centre de gravité). La sellette décale les points d'attache du pilote et fait basculer le système ; le frein du côté ouvert augmente la portance de ce côté et ramène la voile. Ce n'est pas un script : c'est la physique qui fait le travail.

### 🛠️ Pratique

1. Dans le jeu, en vol, appuie sur **X** (fermeture gauche) ou **C** (fermeture droite). Le message « Fermeture ! Contre à la sellette et au frein opposé » apparaît, et l'indicateur d'état de l'écran de vol affiche le pourcentage de fermeture.
2. Lis le déclenchement de la fermeture : `sed -n 543,560p game/src/sim/flight/paraglider.gd`.
3. Lis le réglage des incidents : `grep -n "incidents_enabled" game/scenes/game/game.gd game/src/core/settings.gd`.

### ✏️ Exercice

1. Calcule le seuil de fermeture en degrés au centre (η = 0) et au bout (|η| = 1) : −0,06 rad donne **−3,4°** au centre ; −0,09 rad (−0,06 − 0,03) donne **−5,2°** au bout.
2. Dans `wing_spec.gd`, ligne 49, remplace `collapse_alpha: float = -0.06` par `-0.03`. Le seuil passe à −1,7° : les fermetures arrivent plus tôt, dès que l'incidence descend sous −1,7° au lieu de −3,4°. Relance `tools/run_tests.sh` et observe les vérifications « fermeture » : si l'une échoue, le message indique le pourcentage concerné. Remets ensuite −0,06.

---

## j. Décollage et atterrissage

### 🧠 Explication

**Le gonflage.** Au décollage, le pilote étale la voile derrière lui, puis court. Le vent relatif créé par la course gonfle la voile. Le modèle ne simule pas le tissu pendant cette phase : il décrit l'**angle de la voile** θ (0 quand elle est posée derrière le pilote, π/2 quand elle est au-dessus de lui), par une équation du second ordre. Le code la contient dans `_step_inflation` :

```gdscript
	var acc := 1.8 * q * (1.45 - th / 1.6) - 1.25 * cos(th) - 1.6 * inflation_rate - 3.5 * brake * maxf(inflation_rate, 0.0) - 1.0 * brake
	if run_input > 0.2 and th < 1.25:
		acc += 1.4 * run_input  # on tire sur les A
```

En notation mathématique, avec q = (vitesse relative de la course)² / 25, f le freinage moyen et c la course :

```
θ̈ = 1,8 · q · (1,45 − θ/1,6) − 1,25 · cos θ − 1,6 · θ̇ − 3,5 · f · max(θ̇, 0) − 1,0 · f + 1,4 · c
```

Chaque terme a un sens physique. `1,8 · q` est la portance du vent relatif qui soulève la voile, et `(1,45 − θ/1,6)` la diminue quand elle monte. `− 1,25 · cos θ` est la pesanteur, qui la retient au sol. `− 1,6 · θ̇` est un amortissement. Les termes en `f` sont le frein, qui ralentit la montée. Le terme `1,4 · c` représente la traction sur les suspentes A quand le pilote court.

Si le pilote ne freine pas, la voile dépasse la verticale et retombe derrière lui : c'est l'**abattée au gonflage**. Au-delà de 2 rad (115°), le décollage est annulé (`ABORTED`) et le message « La voile t'a dépassé et s'est effondrée » apparaît.

**La course et le pilote.** Pendant le gonflage, le pilote n'est pas un corps libre : il avance sur le terrain à une vitesse imposée, qui dépend de l'angle de la voile :

```gdscript
	var vmax := lerpf(2.2, 4.6, clampf(inflation_angle / 1.2, 0.0, 1.0)) * run_input
	var v := pilot.velocity.dot(fwd)
	v = move_toward(v, vmax, dt * (3.0 if vmax > v else 4.0))
```

La vitesse maximale monte de 2,2 à 4,6 m/s à mesure que la voile se lève. Quand la voile porte, la tension dans les suspentes diminue et le pilote s'allège : c'est la **course qui s'allège**, décrite plus bas.

**Le passage de relais à la physique.** À 1,40 rad, soit **80°**, la voile est au-dessus du pilote et le modèle complet prend le relais :

```gdscript
	elif inflation_angle > 1.40:  # 80° : voile au-dessus, la physique prend le relais
		_enter_ground_physics()
```

Le commentaire du code mentionne 75° ; le seuil effectif est 1,40 rad, soit 80°. Le cours retient la valeur effective.

Le passage est délicat. La voile doit arriver dans la position que le solveur attend, sinon il la « rattrape » d'un coup, et la voile est projetée. L'auteur a relevé un décalage d'environ **4 cm** lors des essais (ce chiffre n'apparaît pas dans le code). La solution est de **faire pivoter la voile autour de l'axe des mousquetons** : les longueurs de suspentes restent exactes pendant la transition.

```gdscript
	var pivot := Vector3(0.0, 0.42, 0.0)
	canopy.orientation = yaw * back * rest.basis.get_rotation_quaternion()
	canopy.position = pilot.position + yaw * (pivot + back * (rest.origin - pivot))
```

La voile arrive aussi avec une vitesse de rotation, sinon elle « décrocherait » d'un coup. Elle est plafonnée à 0,3 rad/s, et le pilote freine en arrivant pour l'arrêter.

**La course qui s'allège.** Pendant la course, la tension des suspentes mesure ce que la voile porte. Plus elle porte, plus le pilote est léger, et plus sa course s'allonge :

```gdscript
		var unloading := clampf(_line_tension / weight, 0.0, 1.0)
		var target := (4.6 + 4.0 * unloading) * run_input
```

Quand la voile porte le poids total, `unloading` vaut 1 et la vitesse cible monte à 8,6 m/s : le pilote accélère dans la pente jusqu'à l'envol.

**L'assistance au sol.** Pendant la course, un « pilote virtuel » surveille la voile. Si elle dépasse le pilote, il freine ; sinon il la laisse voler :

```gdscript
	_assist_brake = clampf((-rel.z - normal_ahead - 0.8) / 2.0, 0.0, 0.7)
```

L'assistance est activée par défaut (`launch_assist` = true dans `paraglider.gd`). Elle est pensée comme un mode école à venir : aucun réglage ne la désactive encore dans les menus.

**Le rebond au décollage.** Juste après l'envol, un contact avec le sol ramène le pilote en course, sans fin de vol : si moins de 4 s se sont écoulées depuis l'envol et que la vitesse verticale d'impact est inférieure à 3 m/s, l'état revient à `GROUND`.

**L'atterrissage.** Pendant le contact, le modèle mesure la plus forte vitesse verticale (`touchdown_vz`) et la plus forte vitesse horizontale (`touchdown_speed`) :

```gdscript
			if touchdown_vz > 5.5:
				_set_state(State.CRASHED)
				event_text = "EVENT_CRASH"
			elif pilot.velocity.length() < 1.5 and _ground_timer > 0.6:
				_set_state(State.LANDED)
				var hard := touchdown_vz > 3.0 or touchdown_speed > 7.5
```

- au-delà de **5,5 m/s** de vitesse verticale : **crash** ;
- sinon, si le pilote est arrêté pendant 0,6 s : **posé** ;
- posé **dur** au-delà de **3 m/s** verticaux ou de **7,5 m/s** (27 km/h) au sol.

Le crash est aussi déclaré si un bout de la voile touche le relief à plus de 7 m/s.

**L'arrondi.** L'arrondi est le geste qui ralentit la descente juste avant le sol, en freinant progressivement. Le modèle l'applique automatiquement dans le test de l'atterrissage, avec un freinage qui croît à mesure qu'on descend : `b = clamp((3,0 − hauteur) / 2,6, 0, 0,85)`. Dans le jeu, c'est au joueur de le faire.

### 🛠️ Pratique

1. Lance le jeu, ouvre le menu (Échap), et choisis un décollage dans « Partir de… ». Appuie sur **E**, puis tiens **Haut** (ou **W**) : la voile se lève, tu cours, et le message « Voile au-dessus de la tête — cours ! » apparaît.
2. Lis les seuils de l'atterrissage : `sed -n 605,621p game/src/sim/flight/paraglider.gd`.
3. Repère le calcul de la vitesse maximale de course : `grep -n "vmax" game/src/sim/flight/paraglider.gd`.

### ✏️ Exercice

1. Convertis 1,40 rad en degrés : **80,2°**. Pour que la physique prenne le relais à 75°, comme l'annonce le commentaire, il faut une valeur de 75 × π/180 ≈ **1,31 rad**.
2. Dans `paraglider.gd`, remplace `inflation_angle > 1.40` par `inflation_angle > 1.31` (ligne 671), puis relance `tools/run_tests.sh` : le test de décollage « gonflage + course, envol à … s » doit toujours passer.
3. Calcule si un atterrissage est dur : une vitesse verticale de 3,5 m/s au contact est-elle au-delà du seuil ? Oui : 3,5 > 3,0, l'atterrissage est **dur**.

---

## k. Le rendu de la voile : maillage, profil, fermetures, suspentes

### 🧠 Explication

Le rendu lit l'état de la simulation et **ne calcule aucune physique** : `src/sim/` reste pur, et `src/world/` ne fait qu'afficher (`game/src/world/flight/paraglider_view.gd`). Quatre idées suffisent.

**1. Un maillage reconstruit à chaque image.** `_build_canopy()` recrée la surface de la voile à chaque image : 33 coupes le long de l'envergure (`SPAN_STATIONS`), et pour chaque coupe 22 sommets (2 faces × 11 points de profil, `PROFILE_POINTS`). Cela fait 33 × 22 = **726 sommets**, peu pour un GPU. Le maillage est ensuite passé à `ArrayMesh.add_surface_from_arrays`.

**2. Un profil par coupe.** Chaque coupe est un profil d'aile, de son bord d'attaque (`x = 0`) à son bord de fuite (`x = 1`). L'épaisseur et la cambrure suivent des formules simples :

```gdscript
				var shape := 2.9 * sqrt(x) * (1.0 - x) * (1.0 - 0.3 * x)  # épaisseur du profil
				var camber := 0.06 * chord * sin(PI * x)
				var y := camber + (thick * shape * 0.5 if face == 0 else -thick * shape * 0.25)
				var z := (x - 0.5) * chord  # −z = avant
```

L'extrados (face 0) est plus épais que l'intrados (face 1). La corde `chord` suit la répartition de la simulation : elle est donnée par `_chord_k` et la forme en `√(1 − 0,82·η²)`, la même que dans le modèle physique.

**3. Les fermetures et les freins se lisent dans la géométrie.** Une fermeture replie le bord d'attaque du caisson sous l'aile. Les freins abaissent le bord de fuite :

```gdscript
				if collapse > 0.02 and x < 0.65:
					var pivot := 0.65
					var rot := collapse * 2.4 * (pivot - x) / pivot
```

```gdscript
				if x > 0.7:
					var t := (x - 0.7) / 0.3
					var d := brake * 0.55 * t * t
					y -= d * chord
```

Le bord de fuite ne bouge qu'à partir de 70 % de la corde, et ce mouvement est quadratique : le bout de la corde plonge plus que le début. La fermeture est elle aussi progressive : `collapse` vaut 1 − gonflage.

**4. Les couleurs.** `_build_colors()` peint la voile : orange sur la plus grande partie, bouts blancs (|η| > 0,78), bande centrale bleue (|η| < 0,12), et une teinte légèrement plus sombre une coupe sur deux, pour faire apparaître les coutures entre caissons.

**Les suspentes.** Elles sont dessinées avec un `ImmediateMesh` en mode `PRIMITIVE_LINES`, reconstruit à chaque image par `_draw_lines`. Chaque côté compte une ligne qui relie le mousqueton au sommet de l'élévateur, quatre rangées de cascades (A, B, C, D) qui se rejoignent sur l'élévateur, et une ligne de frein qui part du bord de fuite extérieur jusqu'à la poignée. Le rendu reste simplifié : il suit la géométrie logique, pas le détail de la fabrication.

**Le pilote assis ou debout.** La scène pilote contient deux groupes, `seated` (dans la sellette, en vol) et `standing` (debout, au gonflage et à l'atterrissage). Leur visibilité suit l'état :

```gdscript
	var flying := pg.state == Paraglider.State.FLYING
	seated.visible = flying
	standing.visible = not flying
```

**L'interpolation entre deux ticks.** La simulation tourne à 120 Hz, l'écran à 30, 60 ou plus. Pour que le mouvement reste fluide, le rendu mélange la position du tick précédent et celle du tick courant, avec le coefficient `SimClock.alpha` :

```gdscript
	var tp := _prev_pilot.interpolate_with(_cur_pilot, a)
	var tc := _prev_canopy.interpolate_with(_cur_canopy, a)
```

`before_tick()` mémorise l'état avant le tick, `after_tick()` lit l'état après. C'est le même mécanisme qu'au Jalon 0 (`SimClock`, ADR-004).

### 🛠️ Pratique

1. Repère les constantes de rendu : `grep -n "SPAN_STATIONS\|PROFILE_POINTS" game/src/world/flight/paraglider_view.gd`.
2. Lis la mise en place des couleurs : `sed -n 60,72p game/src/world/flight/paraglider_view.gd`.
3. Fais une capture de la vue du vol avec l'outil de captures (partie o) : tu peux comparer la voile en vol et au gonflage.

### ✏️ Exercice

Dans `paraglider_view.gd`, ligne 64, remplace `Color(0.98, 0.42, 0.08)` (orange) par `Color(0.2, 0.5, 0.9)` (bleu). Lance les captures (partie o) : la voile des images doit être bleue sur ses zones orange. Les bouts restent blancs et la bande centrale reste bleu foncé, car ces règles (lignes 65 à 68) ne changent pas.

---

## l. Le son : vario, vent, une sinusoïde jouée plus ou moins vite

### 🧠 Explication

Tous les sons du vol sont **fabriqués par code** : aucun fichier audio n'est téléchargé. L'astuce tient en une seule onde. Une sinusoïde d'exactement 1 seconde (22 050 échantillons) est bouclée sans clic, et jouée plus ou moins vite (`pitch_scale`) pour donner toutes les notes. Elle est enrichie d'une harmonique, pour un timbre de bip plutôt que de sinus pur :

```gdscript
		s = 0.8 * s + 0.2 * sin(TAU * BASE_HZ * 2.0 * i / RATE)
```

La référence est `BASE_HZ` = 440 Hz. Une note de fréquence `hz` s'obtient donc avec `pitch_scale = hz / 440`. Une note à 880 Hz est jouée à `pitch_scale = 2`, soit une octave au-dessus.

**Le vario.** `game/src/world/flight/flight_audio.gd` produit deux sons, selon la vitesse verticale `v` mesurée sur 0,4 s (un vrai vario lisse aussi sa mesure) :

```gdscript
	_vario_f = lerpf(_vario_f, pg.vario, clampf(delta / 0.4, 0.0, 1.0))
```

- **Bips** (montée, `v > 0,1 m/s`) : fréquence `700 + 120 × v` Hz, donc 940 Hz à 2 m/s. Plus il monte vite, plus le bip est aigu et rapide. La cadence suit la période `clampf(0.6 - 0.05 * v, 0.14, 0.6)` secondes ; le bip occupe la première moitié de chaque période.
- **Alarme de chute** (`v < −2,5 m/s`) : une tonalité continue dont la hauteur baisse quand la chute s'accentue.

En air calme, le pilote descend presque toujours : les bips ne se déclenchent donc que rarement (au décollage, après un rebond). L'alarme, elle, se déclenche dès que la chute dépasse 2,5 m/s : c'est le cas pendant un décrochage (le test vérifie une chute de plus de 4 m/s). Les thermiques du Jalon 3 feront chanter le vario pour de bon.

**Le vent relatif.** Un souffle de bruit blanc, filtré deux fois par des passe-bas, sert de vent. Son volume croît avec la vitesse air, à partir de 2 m/s :

```gdscript
	var loud := clampf((air - 2.0) / 14.0, 0.0, 1.0) + pg.collapsed_fraction * 0.6
	_wind.volume_db = linear_to_db(maxf(loud * volume * 0.5, 0.0005))
	_wind.pitch_scale = clampf(0.7 + air / 25.0, 0.6, 1.6)
```

La fermeture augmente aussi le volume (`collapsed_fraction`). L'ADR-020 parle d'un claquement du tissu : le code ne fait pas de son séparé, il ajoute seulement du volume au vent pendant une fermeture.

**Le réglage.** Le volume du vario se règle dans le menu (Échap), curseur « Volume du vario » (`Settings.vario_volume`), qui alimente `flight_audio.volume`.

### 🛠️ Pratique

1. Lis la logique du vario : `sed -n 56,68p game/src/world/flight/flight_audio.gd`.
2. Calcule les notes : à 2 m/s, `hz = 700 + 120 × 2 = 940` Hz, donc `pitch_scale = 940 / 440 ≈ 2,14`. À 0 m/s, pas de bip.
3. Lis la synthèse de l'onde : `sed -n 77,86p game/src/world/flight/flight_audio.gd`.

### ✏️ Exercice

Dans `flight_audio.gd`, ligne 57, remplace `700.0 + 120.0 * v` par `700.0 + 200.0 * v`. Calcule la nouvelle fréquence à 2 m/s : **1 100 Hz**, soit `pitch_scale = 2,5`, contre 940 Hz avant. La hausse de fréquence par m/s est plus forte : une montée se distingue mieux du palier. Pour l'entendre, il faut une montée, donc un thermique (Jalon 3), ou un rebond au décollage.

---

## m. Les caméras et le HUD de vol

### 🧠 Explication

**Quatre vues de vol.** `game/src/world/follow_camera.gd` définit le cycle des vues en vol. La touche **V** passe à la suivante :

```gdscript
const FLIGHT_CYCLE: Array[Mode] = [Mode.THIRD, Mode.CHASE, Mode.FIRST, Mode.SPECTATOR]
```

- **3e personne** : la caméra orbite autour du pilote, à 16 m au décollage (`camera.distance = 16.0`). Souris ou stick droit tournent la caméra ; molette change la distance.
- **Poursuite** (`CHASE`) : la caméra se place derrière la trajectoire. La direction de référence est la vitesse du pilote, lissée (`_chase_dir.slerp(...)` à 1,5 par seconde), pour que la caméra ne tourne pas à chaque coup de vent.
- **1re personne** : la caméra est placée dans la sellette, à `Vector3(0, 0.78, 0.05)` du pilote, et regarde dans l'axe de son cap. En vol, le lacet de la souris devient un décalage par rapport à ce cap.
- **Spectateur libre** (`SPECTATOR`) : la caméra est détachée. La molette avance de 8 m par cran, Page↑ et Page↓ montent et descendent à 25 m/s, et la caméra ne descend jamais sous le relief.

Toutes les vues respectent la même règle : elles ne passent jamais sous le terrain. Le code vérifie la hauteur du sol sous la caméra et la remonte à 0,6 m au-dessus :

```gdscript
func _place(pos: Vector3, look: Vector3) -> void:
	var ground := _ground(pos.x, pos.z) + 0.6
	if pos.y < ground:
		pos.y = ground
```

**Le HUD de vol.** `game/src/ui/flight_hud.gd` reprend la disposition des écrans de vol libre (XCTrack) :

- **à droite**, un grand vario (vert en montée, rouge sous −2 m/s), une barre verticale de ±5 m/s, puis l'altitude (au-dessus de la mer), la hauteur sous le pilote, les vitesses air et sol, la finesse instantanée, le cap et le facteur de charge G ;
- **à gauche**, les jauges des freins G et D, de l'accélérateur, et le déplacement de la sellette ;
- **à côté des jauges**, l'état de la voile : « Oreilles », « Fermeture N % » ou « DÉCROCHAGE » ;
- **au centre-haut**, les événements (gonflage, décollage, fermeture, atterrissage), qui s'effacent après quelques secondes ;
- **en bas**, l'aide des touches, masquée avec **H**.

La finesse instantanée est calculée directement à partir de la vitesse sol et du vario :

```gdscript
	var glide := pg.ground_speed / maxf(-pg.vario, 0.05) if pg.vario < -0.05 else INF
```

Tant que le pilote ne descend pas (vario au-dessus de −0,05 m/s), la finesse n'est pas définie et le HUD affiche un tiret.

### 🛠️ Pratique

1. Repère le cycle des vues : `grep -n "FLIGHT_CYCLE" game/src/world/follow_camera.gd`.
2. En vol, appuie sur **V** : le centre de l'écran affiche le nom de la vue (« Vue poursuite », « Vue 1re personne », etc.).
3. Repère la finesse calculée : `grep -n "glide" game/src/ui/flight_hud.gd`.

### ✏️ Exercice

Dans `follow_camera.gd`, ligne 104, remplace `maxf(distance, 10.0)` par `maxf(distance, 25.0)`. En vue poursuite, la caméra se place alors à au moins 25 m derrière le pilote, au lieu de 10 m. Compare les captures des vues 3 (poursuite) avant et après.

---

## n. Commandes clavier et manette, passage rando ↔ vol

### 🧠 Explication

**Les touches de vol.** Elles sont déclarées dans `game/src/core/input_setup.gd`, au même endroit que les touches de marche du Jalon 1 :

```gdscript
	"brake_left": [KEY_LEFT, KEY_A],
	"brake_right": [KEY_RIGHT, KEY_D],
	"brakes_both": [KEY_DOWN, KEY_S],
	"speedbar": [KEY_UP, KEY_W],
	"shift_left": [KEY_Q],
	"shift_right": [KEY_E],
	"big_ears": [KEY_B],
	"collapse_left": [KEY_X],
	"collapse_right": [KEY_C],
```

Les freins, l'accélérateur et la sellette figurent dans `PHYSICAL_ONLY` : seule leur **position physique** compte. Sur un clavier AZERTY, la position QWERTY de `A` porte la lettre **Q**, et celle de `Q` porte la lettre **A** : la sellette se fait donc sur les positions Q et E, qui sont A et E sur AZERTY. Le HUD affiche les lettres du clavier du joueur (ADR-017).

**Le clavier est progressif.** On ne tire pas un frein d'un coup : tenir la touche fait monter la commande, et la relâcher la fait redescendre. Les constantes sont dans `game/src/world/flight/flight_controls.gd` :

```gdscript
const PULL_RATE := 0.8      ## Course par seconde quand on tient la touche
const RELEASE_RATE := 2.2
```

Tenir la touche pendant 1,25 s amène le frein à fond (1 / 0,8). Le relâcher le ramène à zéro en 0,45 s. Ces commandes passent ensuite par la limite de vitesse du modèle (partie g) : deux rampes en cascade.

```gdscript
func _ramp(v: float, held: bool, delta: float) -> float:
	return move_toward(v, 1.0 if held else 0.0, delta * (PULL_RATE if held else RELEASE_RATE))
```

L'accélérateur au clavier suit une rampe semblable : 0,7 par seconde pour monter, 1,5 pour descendre.

**Les gâchettes.** Une gâchette de manette donne directement la position du frein. Le code prend le maximum de la touche et de la gâchette :

```gdscript
	var bl := maxf(_kb_left, Input.get_action_strength("brake_left_axis"))
```

**Le mode accessible** plafonne les deux freins à 55 % :

```gdscript
	if accessible:
		# Mode accessible : les freins s'arrêtent avant le décrochage.
		bl = minf(bl, 0.55)
		br = minf(br, 0.55)
```

**La sellette** est lue sur les touches Q et E, ou sur l'axe horizontal du stick gauche, selon `pg.weight_shift` :

```gdscript
	pg.weight_shift = clampf(Input.get_action_strength("shift_right") - Input.get_action_strength("shift_left"), -1.0, 1.0)
```

**La manette.** Les boutons sont déclarés par `PAD_BUTTONS` :

| Action | Manette |
|---|---|
| Courir et gonfler (au sol) | stick gauche vers le haut |
| Lancer la préparation (E) | bouton X |
| Accélérateur | épaule droite |
| Grandes oreilles (B) | épaule gauche |
| Freins | gâchettes |
| Sellette | stick gauche, gauche/droite |
| Vue | clic sur le stick droit |

**Le passage rando ↔ vol.** Le jeu n'a qu'une scène (`game/scenes/game/game.gd`) qui gère les deux modes. Un booléen, `flying`, décide qui reçoit les ticks. Pendant la marche, le tick appelle `walker.step(dt)`. Pendant le vol, il appelle `paraglider.step(dt)` :

```gdscript
func _on_tick(_tick: int, dt: float) -> void:
	if flying:
		pg_view.before_tick()
		paraglider.step(dt)
		pg_view.after_tick()
		_handle_flight_event()
		return
	hiker.before_tick()
	walker.step(dt)
```

**Le décollage** (`_start_launch`, touche E) fait passer le jeu en mode vol : le marcheur est masqué, la voile apparaît et la caméra suit le pilote. Le cap du décollage est pris sur le décollage le plus proche (moins de 80 m) ou, à défaut, sur la direction de la caméra.

**La fin du vol** (`_end_flight`) survient de trois façons : 4 s après un atterrissage ou un crash ; 3 s après un dépassement de la voile (`ABORTED`), le message proposant alors E pour réessayer, et appuyer sur E relance le décollage ; ou dès qu'un site est choisi dans le menu. Le randonneur reprend alors la place du pilote, avec son cap.

### 🛠️ Pratique

1. Lis les touches de vol : `sed -n 19,29p game/src/core/input_setup.gd`.
2. Lis les constantes de rampe : `sed -n 9,10p game/src/world/flight/flight_controls.gd`.
3. Vérifie l'affichage AZERTY : en vol, l'aide (H) doit lire « Q D » pour les freins sur un clavier AZERTY, « A D » sur un QWERTY.

### ✏️ Exercice

Dans `flight_controls.gd`, ligne 9, passe `PULL_RATE` de 0,8 à 1,6. Un frein tenu jusqu'à fond prend désormais 1 / 1,6 = **0,6 s**, au lieu de 1,25 s. Chronomètre le temps de montée de la jauge « Frein G » de l'écran de vol pour le vérifier. Remets 0,8 ensuite.

---

## o. Les tests du Jalon 2 et l'outil de captures

### 🧠 Explication

Le jalon ajoute **20 vérifications** dans `game/tests/test_flight.gd`. Elles sont lancées par `game/tests/test_runner.gd` avec les 30 autres. Chaque vérification compare une valeur mesurée à une cible, avec une tolérance. Le tableau suivant liste les 20, par test, et ce que chacune prouve.

| Test | Vérifications | Ce qu'elles prouvent |
|---|---|---|
| `test_density` (1) | densité de l'air à 2 000 m = 1,007 ± 0,005 kg/m³ | l'atmosphère standard |
| `test_polar` (5) | vitesse bras hauts à ±2,5 km/h de 38 ; finesse à ±0,8 de 9,0 ; vitesse accélérée à ±3 km/h de 51 ; chute freiné à 35 % inférieure au bras hauts et proche de 1,1 (±0,2) ; chute accélérée entre 1,8 et 2,6 m/s | la polaire correspond à la fiche |
| `test_turns` (3) | virage frein 30 % : 360° en 10 à 22 s ; virage frein 50 % : 6 à 13 s avec chute inférieure à 5 m/s ; sellette seule : 360° en moins de 90 s | la réaction aux freins et à la sellette |
| `test_stall_and_recovery` (2) | freins à 95 % : la voile décroche (chute au-delà de 4 m/s) ; sortie spontanée, mains hautes, en moins de 6 s | le décrochage et sa sortie |
| `test_collapses` (4) | fermetures de 30, 50 et 70 % : rotation inférieure à 360°, retour en vol normal (chute inférieure à 2 m/s) ; incidents désactivés : aucune fermeture possible | les incidents et leur désactivation |
| `test_launch` (2) | décollage (gonflage + course) avant 15 s ; vol stable 30 s plus tard, à plus de 20 m du sol | le gonflage, la course, l'envol |
| `test_landing` (2) | sans arrondi : atterrissage dur ; avec arrondi : atterrissage doux (vitesse verticale inférieure à 1,5 m/s) | l'effet de l'arrondi |
| `test_determinism` (1) | mêmes commandes, même état final | le déterminisme (ADR-005) |

**Le compte.** 1 + 5 + 3 + 2 + 4 + 2 + 2 + 1 = **20**. Avec les 30 vérifications des jalons précédents, `tools/run_tests.sh` affiche **50 test(s), 0 échec(s)**.

**L'outil de captures.** Pour juger le rendu, il faut voir la voile. L'option `--shots` de `game.gd` (`_run_shots`) joue une scène automatique : elle téléporte le randonneur au décollage du Cumulus, le fait décoller, enregistre la vue, puis affiche les quatre vues et deux situations (un virage et une fermeture). Chaque image est enregistrée en PNG :

- `0_launch_ready` : voile étalée, avant le gonflage ;
- `1_takeoff` : après l'envol ;
- `2_view_0`, `2_view_3`, `2_view_1` et `2_view_4` : les quatre vues de vol, dans l'ordre troisième personne, poursuite, première personne, spectateur (les numéros sont ceux de l'énumération `FollowCamera.Mode`) ;
- `3_turn` : virage au frein droit ;
- `4_collapse` : fermeture à gauche.

La scène affiche aussi le nombre moyen d'images par seconde en vol. Le navigateur intégré, bridé quand il n'est pas au premier plan, ne permet pas de juger les images ni les IPS : utilise cet outil.

### 🛠️ Pratique

1. Lance les tests : `tools/run_tests.sh`. Tu dois lire **50 test(s), 0 échec(s)**.
2. Lance le banc d'étalonnage : `tools/calibrate_flight.sh` (partie h).
3. Fais les captures, depuis la racine du dépôt :

   ```bash
   mkdir -p "$PWD/captures/jalon2"
   tools/godot.sh --path game -- --shots="$PWD/captures/jalon2"
   ```

   Utilise un chemin absolu, pour éviter toute ambiguïté sur le répertoire de travail.

### ✏️ Exercice

Dans `game/tests/test_flight.gd`, ligne 30, remplace la tolérance `< 2.5` par `< 0.5` dans la vérification de la vitesse bras hauts. Relance `tools/run_tests.sh` : une vérification de plus doit échouer, avec le message « polaire : vitesse bras hauts ... ». Remets `< 2.5` ensuite, et vérifie que le total revient à 0 échec.

---

## ✅ Récapitulatif

À la fin du Jalon 2, tu sais :

- lire une fiche de voile : **polaire**, **finesse**, **taux de chute**, **incidence**, **charge alaire** ;
- calculer la **portance** et la **traînée** avec la **pression dynamique** et des coefficients **Cl** et **Cd** ; expliquer **l'incidence de portance nulle** et le **décrochage** ;
- calculer la masse volumique de l'air avec la formule de l'atmosphère standard, et en déduire l'effet de l'altitude sur la vitesse ;
- justifier **deux corps rigides** couplés par des suspentes, et distinguer **masse inertielle** et **masse pesante** ;
- représenter l'orientation par un **quaternion**, et intégrer l'**équation d'Euler** ;
- résoudre une **contrainte** par **XPBD** (intégrer, corriger, déduire), avec **masse généralisée inverse** et **contrainte unilatérale** ;
- résoudre un **arc** par la **méthode de Newton**, et calculer l'incidence locale et la direction de portance de chacun des **8 panneaux** ;
- relier freins, accélérateur et sellette à la **géométrie** des suspentes, et expliquer la **vitesse limitée des commandes** ;
- étalonner un modèle sur une fiche, reconnaître les **paramètres lumpés**, et expliquer les **pièges** résolus, dont l'**origine flottante** ;
- modéliser les **fermetures**, leur **propagation**, la **réouverture**, le **décrochage** et ses **procédures** ;
- décrire le **gonflage** par une équation, le **passage à la physique**, l'**arrondi** et la mesure de l'**impact** ;
- rendre une voile déformable à partir de la simulation, avec **interpolation** entre ticks ;
- produire un **vario** et un **vent** sonores par code, avec une seule sinusoïde jouée à différentes vitesses ;
- organiser quatre **caméras** et un **HUD** de vol ;
- relier le clavier (touches **physiques**, rampes, gâchettes) à la simulation, et passer de la marche au vol dans une même scène ;
- écrire **20 vérifications** de vol, et produire des captures automatiques.

**Les décisions prises** sont consignées dans [decisions-techniques.md](decisions-techniques.md) (ADR-019 et ADR-020) : le modèle de vol, puis le ciel, les sons et les caméras. Les corrections sont dans [CHANGELOG.md](../CHANGELOG.md).

## ➡️ Prochain jalon

**Jalon 3 — Aérologie et météo.** Le pilote vole dans un air calme ; au Jalon 3, l'air bouge. On remplace `Atmosphere.wind_at()`, aujourd'hui nul, par une vraie aérologie : gradient de vent avec l'altitude, brises de vallée, effet Venturi, Fœhn, rafales, et **thermiques** qui font monter la voile. Le vario se met alors à chanter, et les cumulus du ciel deviennent des repères. Le modèle de voile ne change pas : seule l'atmosphère change.

**Critère de validation client** (cahier des charges, partie D) : **voler dans des thermiques réalistes**. Le jalon 2 doit d'abord être validé : voler dix minutes et ressentir la voile.

