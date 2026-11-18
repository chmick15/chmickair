# Jalon 3 — Aérologie et météo

> **Objectif du jalon.** Au Jalon 2, l'air est immobile : la voile vole dans le vide, et le vario ne dit jamais autre chose que la chute de la voile. Ici, l'air bouge. On remplace l'atmosphère nulle du Jalon 2 par un **modèle aérologique** : un vent qui se lève avec la hauteur, des brises de vallée et de pente, un relief qui fait monter ou descendre l'air, un effet Venturi, du fœhn, de la turbulence, et surtout des **thermiques** qui font monter la voile. Les cumulus, qui marquent le sommet des thermiques, deviennent des repères dans le ciel. Le modèle de voile ne change pas : seule l'atmosphère change.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts et les formules.
> - 🛠️ **Pratique** : ce que tu tapes dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.
>
> Les extraits de code viennent du dépôt, avec le chemin du fichier. Quand une ligne est ajoutée ou simplifiée pour le cours, je le signale : le fichier réel ne la contient pas.

**Prérequis :** avoir suivi [jalon-02-physique-parapente.md](jalon-02-physique-parapente.md). `tools/run_tests.sh` doit afficher `71 test(s), 0 échec(s)` à la fin de ce jalon : 50 vérifications des jalons précédents et 21 vérifications d'aérologie.

**Carte du dépôt (mise à jour du Jalon 3) :**

```
chmickair/
├── docs/                          cours FR + ES, ADR, cahier des charges, CHANGELOG
└── game/                          LE projet Godot (res://)
    ├── scenes/game/game.gd        chef d'orchestre : horloge, soleil, menu météo, captures
    ├── shaders/
    │   ├── cloud.gdshader         NOUVEAU : cumulus (base plate, éclairage maison, bords)
    │   ├── tree_leaf.gdshader     NOUVEAU : feuillage qui se balance avec le vent
    │   └── terrain_region.gdshader   ombre des nuages posée sur le sol
    ├── src/
    │   ├── sim/weather/           SIMULATION PURE DE L'AÉROLOGIE
    │   │   ├── weather_preset.gd  les six journées types
    │   │   ├── weather.gd         le vent en un point, le soleil, les nuages
    │   │   └── thermal_field.gd   déclencheurs, cycles, colonnes de thermiques
    │   ├── sim/flight/paraglider.gd   couplage : vent échantillonné par panneau
    │   ├── world/weather/         cloud_layer.gd (nuages, ombres), weather_props.gd (manches, fumées, arbres)
    │   └── ui/                    weather_bulletin.gd (bulletin, touche T), flight_hud.gd (assistant de thermique)
    ├── tests/test_weather.gd      21 vérifications d'aérologie
    └── i18n/strings.csv           clés WX_ (préréglages) et BULLETIN_ (bulletin)
```

---

## a. L'aérologie pour pilotes

### 🧠 Explication

Un pilote de vol libre ne lit pas la météo comme un météorologue. Il cherche trois choses : **où l'air monte, où il descend, et jusqu'où**. Une poignée de phénomènes couvrent presque tout ce qu'il faut savoir.

**D'où vient l'ascendance.** Le soleil chauffe le sol de façon inégale. Une prairie sombre, une pente tournée vers le soleil, un champ nu ou une route chauffent bien plus qu'un lac ou une forêt dense. L'air au contact du sol se réchauffe, se dilate, et devient **moins dense** que l'air qui l'entoure. Comme un bouchon lâché dans l'eau, il monte. C'est un **thermique** : une bulle d'air chaud qui se détache du sol et monte. Une voile qui reste dans un thermique de 2 m/s monte à 2 m/s.

Le vol libre distingue trois sortes d'ascendance :
- le **thermique**, bulle ou colonne d'air chaud de quelques dizaines de mètres de large ;
- la **portance dynamique** (ou portance de pente), quand le vent bute sur une crête et que l'air est forcé de monter le long de la pente ;
- la **brise de pente**, quand un versant ensoleillé chauffe et fait monter l'air le long de lui-même.

**Plafond et base des cumulus.** Un thermique monte tant qu'il est plus chaud que l'air qui l'entoure. Il s'arrête à une altitude, le **plafond** (en anglais « ceiling »). Si le thermique est humide, sa vapeur se condense en arrivant au niveau où l'air est saturé : c'est la **base des cumulus**. Le cumulus marque donc le sommet visible d'un thermique, et sa base donne le plafond des thermiques **humides**. Une journée « bleue » n'a pas de nuage : ses thermiques sont secs, ils montent tout aussi haut, mais on les repère moins bien. En montagne, en été, la base se situe souvent entre 1 500 et 3 000 m.

**Inversion.** Quand une couche d'air chaud se trouve au-dessus d'air frais (c'est le cas le matin en fond de vallée, ou sous un anticyclone), la température **augmente** avec l'altitude au lieu de baisser. Un thermique qui arrive dans cette couche perd sa flottabilité et s'arrête : c'est une inversion, un **plafond bas** qui bloque la convection. Le modèle ne calcule pas l'inversion : il la représente par un plafond fixé dans le préréglage (partie c).

**Brises.** Le relief ne chauffe pas uniformément. L'après-midi, le fond de vallée chauffe plus que les sommets, et l'air remonte la vallée : c'est la **brise de vallée**, que l'on sent monter depuis la plaine. Le soir, elle s'inverse. Sur un versant, l'air réchauffé remonte la pente : c'est la **brise de pente**, qui donne une ascendance de quelques dizaines de mètres au-dessus d'un versant ensoleillé.

**Vent et relief.** Le vent qui rencontre un relief doit le contourner ou le franchir.
- **Face au vent**, la pente ou la crête force l'air à monter : c'est la **portance dynamique**, utile au pilote qui vole devant la pente.
- **Sous le vent**, l'air retombe et tourbillonne : c'est le **rabattant**, dangereux près du sol.
- **Dans un col**, l'air qui passe entre deux massifs accélère : c'est l'effet **Venturi**.

**Fœhn.** Quand un vent fort franchit une chaîne de montagnes, il redescend du côté sous le vent. En descendant, il se réchauffe et se dessèche : c'est le **fœhn**, un vent chaud et sec, rabattant et très turbulent sous le vent des crêtes. Il forme souvent des nuages **lenticulaires**, immobiles au-dessus des crêtes. C'est une situation à éviter : le préréglage « Fœhn du sud » du jeu porte le même avertissement.

### 🛠️ Pratique

1. Lis les six journées types du jeu, qui décrivent ces situations : `sed -n 28,36p game/src/sim/weather/weather_preset.gd`. Chaque ligne de `_make` est un paramètre de bulletin.
2. Lance le jeu (`tools/godot.sh --path game`), puis appuie sur **T** : le bulletin reprend les notions de cette partie (vent par altitude, brise, plafond, risques).

### ✏️ Exercice

Calcule le plafond de la journée de cross (`cross_day`) à 12 h. La base des cumulus est à 2 900 m, et le plafond est 600 m plus bas tant que l'heure est proche de 10 h (partie c). Le facteur de montée à 12 h vaut 1 − smoothstep(10, 15, 12) = **0,648**. Résultat attendu : 2 900 − 600 × 0,648 = **2 511 m** environ.

---

## b. Un modèle analytique plutôt qu'une simulation de fluide

### 🧠 Explication

Le calcul le plus « juste » serait de simuler l'air : résoudre les équations du fluide sur une grille 3D, avec la température, l'humidité et le relief. C'est ce que font les modèles météo professionnels, sur des calculateurs puissants. Un navigateur ne peut pas le faire en temps réel. Une région de 24 × 24 km, avec une maille de 50 m et 40 niveaux verticaux, compte environ 480 × 480 × 40 ≈ **9 millions de cellules**, et chaque cellule porte plusieurs grandeurs à recalculer à chaque pas de temps.

Le projet choisit donc un **modèle analytique** : le vent en un point est une **formule**, qui additionne des effets physiques simples (gradient, brises, relief, thermiques, turbulence), chacun avec sa propre équation. Un point coûte quelques dizaines d'opérations. Aucun état n'est à maintenir d'un instant à l'autre, à l'exception des thermiques (partie f), qui sont eux-mêmes calculés à partir de la graine.

Ce choix a trois conséquences.

1. **Déterminisme.** La même combinaison (préréglage, graine, instant, position) donne toujours le même vent. Aucune simulation ne dépend de l'ordre dans lequel on a calculé les choses.
2. **Multijoueur (Jalon 7).** Deux joueurs qui connaissent le préréglage, la graine et l'heure ont exactement la même météo. Il suffit de transmettre trois nombres, pas une grille de millions de valeurs.
3. **Lisibilité et tests.** Chaque effet est une fonction identifiable, que l'on peut tester seule. `test_weather.gd` vérifie séparément le gradient, le Venturi et le fœhn.

Le prix : le modèle ne **calcule** pas la physique, il l'**approche**. Les coefficients (rugosité du sol, force des brises, hauteur du plafond) sont choisis pour que le résultat ait l'allure d'une vraie journée, comme on a étalonné le modèle de voile sur une fiche au Jalon 2. Ce compromis est consigné dans l'ADR-021.

### 🛠️ Pratique

1. Lis la description du modèle en tête de fichier : `sed -n 1,19p game/src/sim/weather/weather.gd`. La liste numérotée de ces huit effets est la table des matières de cette partie du cours.
2. Compte les évaluations : pendant un vol, `paraglider.gd` appelle `wind_at()` dix fois par tick (8 panneaux, le centre de la voile et le pilote), à 120 Hz. Cela fait 1 200 évaluations par seconde.

### ✏️ Exercice

Combien d'évaluations de vent le jeu fait-il pendant un vol de 10 minutes ? Calcul : 1 200 × 600 = **720 000**. Compare avec une grille fluide de 480 × 480 × 40 cellules, recalculée 120 fois par seconde : cela fait 9,2 millions × 120 ≈ 1,1 milliard de cellules par seconde. Le rapport avec les 1 200 évaluations analytiques est d'environ **920 000 fois** (ordre de grandeur).

---

## c. Préréglages et cycle diurne

### 🧠 Explication

Une journée de vol se résume à quelques nombres. Le fichier `game/src/sim/weather/weather_preset.gd` les regroupe dans la classe `WeatherPreset`. Un préréglage n'est pas une simulation : c'est une **fiche de bulletin**.

Les champs principaux sont :
- le **vent synoptique** : `wind_dir_deg` (d'où il vient, 0 = nord, 90 = est), `wind_kmh_3000` (à 3 000 m), `wind_kmh_ground` (au sol, terrain dégagé) et `veer_deg_per_km` (rotation avec l'altitude) ;
- la **convection** : `thermal_ms` (force des thermiques au meilleur de la journée), `thermal_density` (part des déclencheurs actifs), `cloud_base_m` (base des cumulus en milieu d'après-midi), `humid` (cumulus ou thermiques bleus), `overdevelop` (tendance au surdéveloppement en fin de journée) ;
- les **brises et la stabilité** : `valley_breeze_ms`, `turbulence`, `foehn` ;
- `start_hour`, l'heure de départ conseillée.

Les six préréglages sont créés dans `WeatherPreset.all()`. Voici les deux premiers :

```gdscript
	out.append(_make("blue_morning", 30.0, 12.0, 6.0, 8.0, 1.6, 0.8, 2300.0, false, 0.0, 2.5, 0.7, false, 10.0))
	out.append(_make("cross_day", 300.0, 15.0, 6.0, 10.0, 2.8, 1.0, 2900.0, true, 0.15, 3.0, 1.0, false, 11.0))
```

Le **cycle diurne** commande presque tout le reste. La fonction `hour()` donne l'heure de la journée simulée : l'heure de départ, plus le temps écoulé (si la journée évolue), bornée entre 5 h et 21 h.

```gdscript
func hour() -> float:
	var h := preset.start_hour + (time_s * day_speed / 3600.0 if dynamic else 0.0)
	return clampf(h, 5.0, 21.0)
```

Avec `day_speed = 1`, une seconde de jeu vaut une seconde de journée. Trois fonctions en découlent.

- **`sun_direction()`** donne le vecteur unitaire vers le soleil. L'azimut tourne linéairement de 90° (est, au lever) à 270° (ouest, au coucher) entre 6 h et 20 h, donc il vaut 180° (sud) à 13 h. La hauteur suit `62° × sin(π × (h − 6) / 14)`, avec un maximum de 62° à 13 h et un minimum de 1° :

```gdscript
	var az := deg_to_rad(90.0 + (hr - 6.0) / 14.0 * 180.0)
	var elev := deg_to_rad(maxf(62.0 * sin(PI * clampf((hr - 6.0) / 14.0, 0.0, 1.0)), 1.0))
```

- **`diurnal()`** est le facteur de convection, entre 0 et 1. Il vaut 0 avant 9 h, 1 de 13 h à 16 h 30, puis redescend à 0 à 19 h 30 (deux rampes `smoothstep`). C'est le facteur qui fait « démarrer » la journée.
- **`convection_top()`** donne le plafond. Il vaut la base des cumulus, moins 600 m avant 10 h ; il remonte pendant la matinée et atteint la base vers 15 h.

Pour la journée de cross (base à 2 900 m), le cycle donne :

| Heure | Facteur diurne | Plafond |
|---|---|---|
| 9 h | 0 | 2 300 m |
| 10 h | 0,16 | 2 300 m |
| 13 h | 1 | 2 689 m |
| 16 h | 1 | 2 900 m |
| 18 h | 0,5 | 2 900 m |
| 19 h 30 | 0 | 2 900 m |

La force effective des thermiques est `thermal_ms × diurnal()`, donnée par `thermal_strength_now()`. Les thermiques ne sont calculés que si cette force dépasse 0,2 m/s (partie f).

### 🛠️ Pratique

1. Affiche les six préréglages : `sed -n 28,36p game/src/sim/weather/weather_preset.gd`.
2. Affiche le soleil et le cycle : `sed -n 62,91p game/src/sim/weather/weather.gd`.
3. Dans le jeu, le menu (Échap) permet de choisir un préréglage et une heure de départ. Essaie « Journée de brise » à 10 h, puis à 14 h : le bulletin (T) change.

### ✏️ Exercice

1. À quelle heure `thermal_strength_now()` vaut-il la moitié de `thermal_ms` ? Réponse : à 11 h, car `smoothstep(9, 13, h) = 0,5` pour h = 11. Vérifie avec le tableau ci-dessus.
2. Ajoute un préréglage « vent du sud » en fin de liste de `WeatherPreset.all()`, juste avant `return out` (ligne 36). Ajoute la ligne suivante après la ligne 35 :

   ```gdscript
   	out.append(_make("south_wind", 180.0, 20.0, 8.0, 5.0, 2.0, 1.0, 2600.0, true, 0.0, 3.0, 1.0, false, 11.0))
   ```

   Le préréglage est en fin de liste pour ne pas décaler les index déjà enregistrés (`Settings.weather_index`). Il faut aussi ajouter deux clés dans `game/i18n/strings.csv`, `WX_SOUTH_WIND` et `WX_SOUTH_WIND_SUMMARY`, en fr, en et es : sans elles, le menu affiche la clé brute. Le menu parcourt `WeatherPreset.all()`, donc le préréglage y apparaît seul. Résultat attendu : à 3 000 m, le bulletin annonce un vent « S » (sud), car la direction tourne de 10° entre 1 000 et 3 000 m, de 180° à 190°.

---

## d. Le vent : gradient, cisaillement, brises, relief, Venturi, fœhn

### 🧠 Explication

Le vent en un point est une somme d'effets. La fonction `wind_at()` (`game/src/sim/weather/weather.gd`, lignes 136 à 183) les additionne dans cet ordre :

1. le vent libre, freiné près du sol (gradient) ;
2. la brise de vallée ;
3. la brise de pente ;
4. l'effet Venturi, qui multiplie le vent horizontal ;
5. le relief : portance dynamique et rabattant, qui agissent sur la composante verticale ;
6. les thermiques et la descendance ;
7. la turbulence et les rafales (partie e).

**Vent libre et cisaillement.** La fonction `free_wind(h)` donne le vent loin du sol, à l'altitude `h`. Sa direction tourne avec l'altitude : c'est le **cisaillement** directionnel, réglé par `veer_deg_per_km`.

```gdscript
	var u_bl := lerpf(preset.wind_kmh_ground / 3.6 * 1.6, u3000, clampf((h - 1200.0) / 1800.0, 0.0, 1.0))
	var dir := deg_to_rad(preset.wind_dir_deg + preset.veer_deg_per_km * (h - 1000.0) / 1000.0)
	# Le vent VIENT de dir : il souffle vers dir + 180°.
	return Vector2(-sin(dir), cos(dir)) * u_bl
```

Trois points à retenir. Le vent est pris à 1,6 fois le vent au sol en dessous de 1 200 m, puis sa vitesse rejoint celle de 3 000 m entre 1 200 et 3 000 m. La direction de référence est celle du préréglage à 1 000 m, et elle tourne de `veer_deg_per_km` par kilomètre. Enfin, le vent « vient de » la direction donnée : le vecteur pointe donc vers l'opposé. Exemple : `post_frontal`, direction 320° et cisaillement de 14° par km, donne une direction de 320° à 1 000 m et de 348° à 3 000 m.

**Gradient logarithmique.** Près du sol, le vent est freiné par la rugosité (herbe, buissons, arbres). Le profil de vitesse suit la **loi logarithmique** :

> u(z) = u₁₀ · ln(z / z₀) / ln(10 / z₀)

où u₁₀ est la vitesse à 10 m et z₀ = 0,3 m la **rugosité** (constante `Z0`, ligne 21). C'est exactement le calcul de la ligne 142 : `near = u10 * log(maxf(agl, Z0 * 1.5) / Z0) / log(10.0 / Z0)`. Le code prend le plus petit entre cette valeur et le vent libre : au-delà d'une centaine de mètres, c'est le vent libre qui prend le relais.

Exemple chiffré avec `post_frontal` (14 km/h au sol, donc u₁₀ = 3,9 m/s) :

| Hauteur z | ln(z/z₀) / ln(10/z₀) | Vitesse u(z) |
|---|---|---|
| 2 m | 1,897 / 3,507 = 0,54 | 2,1 m/s (7,6 km/h) |
| 10 m | 1 | 3,9 m/s (14 km/h) |
| 30 m | 4,605 / 3,507 = 1,31 | 5,1 m/s (18,4 km/h) |

Le rapport entre 2 m et 30 m vaut 0,41 : à 2 m, le vent est deux fois et demie plus faible qu'à 30 m. Cela explique qu'un décollage au ras du sol soit « mou » et qu'une voile à 30 m « sente » déjà un autre air.

**Brise de vallée.** Le relief est d'abord **lissé** : `_build_breeze_terrain()` (lignes 208 à 229) échantillonne la hauteur tous les 400 m (`BREEZE_GRID`), puis remplace chaque point par la moyenne de ses voisins sur un carré de 5 × 5 points (environ 2 km de côté). Il ne reste que la forme générale des vallées. `_breeze_gradient()` donne la direction dans laquelle ce relief lissé monte, sous forme d'un vecteur unitaire, nul sur le plat.

```gdscript
	var valley := breeze_dir * preset.valley_breeze_ms * day * (1.0 - smoothstep(300.0, 800.0, agl)) * (1.0 - smoothstep(1400.0, 2000.0, g_h))
```

L'air remonte donc la pente générale de la vallée. La brise dépend de `diurnal()` : elle est nulle le matin et maximale l'après-midi. Elle est forte près du sol, s'éteint au-dessus de 800 m au-dessus du sol, et ne concerne que les fonds de vallée (altitude inférieure à 1 400 – 2 000 m). Avec `cross_day`, la brise atteint 3 m/s, soit environ 11 km/h.

**Brise de pente.** Chaque point a une pente locale, `_local_gradient()`, mesurée sur 40 m. La normale de la pente est `(−gx, 1, −gz)`. Le produit scalaire avec la direction du soleil donne la **chaleur** du versant :

```gdscript
	var heat := maxf(normal.dot(sun), 0.0) * day
	var slope_flow := grad.normalized() * 1.2 * heat * exp(-agl / 60.0) if grad.length() > 0.05 else Vector2.ZERO
```

Plus la pente regarde le soleil, plus elle chauffe. Le vent de pente ne vit que quelques dizaines de mètres au-dessus du versant (`exp(−agl / 60)`). L'air qui monte la pente reçoit en plus une petite composante verticale (`0,8 × |slope_flow| × |grad|`, ligne 167).

**Portance dynamique et rabattant.** Le vent horizontal est projeté sur la pente : `into_slope = horiz · grad`. Il est positif quand le vent monte la pente, négatif quand il la descend. La composante verticale qui en résulte vaut :

```gdscript
	var ridge_decay := exp(-agl / 180.0)
	var w := 0.7 * into_slope * ridge_decay
```

En clair : `w = 0,7 × (vent · pente) × e^(−hauteur sol / 180 m)`. Face au vent, `w` est positif : c'est la portance dynamique. Exemple : un vent de 5,6 m/s (20 km/h) qui frappe perpendiculairement une pente de 0,5 (environ 26°), à 30 m du sol, donne `w ≈ 0,7 × 2,8 × e^(−30/180) ≈ 1,7 m/s`. La portance décroît en quelques centaines de mètres : à 540 m du sol, il n'en reste que 5 %.

Sous le vent, `into_slope` est négatif et `w` aussi : c'est le **rabattant**. Il est renforcé par le fœhn (`w *= 2.2`, ligne 166), et la zone sous le vent augmente la turbulence (partie e).

**Venturi.** Quand le relief serre le vent, celui-ci accélère. `_venturi()` (lignes 194 à 203) regarde la hauteur du relief à 700 m de part et d'autre du vent, perpendiculairement à sa direction. Si le relief dépasse le point d'au moins 50 m des deux côtés, le vent horizontal est multiplié par `1 + 0,6 × min(1 ; mur / 500)`. Le facteur atteint donc **×1,6** dans un couloir d'au moins 500 m de haut. Au-dessus de la crête la plus basse, plus 100 m, il ne s'applique plus.

**Fœhn.** Le préréglage `foehn` = `true` change trois choses : le rabattant est multiplié par 2,2 (ligne 166), la turbulence par 1,6 (ligne 178), et la convection est étouffée (`thermal_ms = 0,6` dans le préréglage). Des nuages lenticulaires sont dessinés (partie i).

### 🛠️ Pratique

1. Repère les lignes qui calculent le gradient logarithmique : `grep -n "log(" game/src/sim/weather/weather.gd`. Tu dois voir les lignes 130 (écoulement horizontal) et 142 (vent en un point).
2. Lis les vents libres par altitude : le bulletin (T) affiche 3 000, 2 000 et 1 000 m (`weather_bulletin.gd`, lignes 58 à 60).
3. Lance `tools/run_tests.sh` : la ligne « gradient : vent à 2 m (…) < vent à 30 m (…) » affiche les deux valeurs mesurées.

### ✏️ Exercice

Dans `weather.gd`, ligne 21, passe `Z0` de `0.3` à `0.03`. Il s'agit d'un sol plus lisse, comme une piste ou une étendue d'herbe rase. Le calcul de la loi donne, pour z₀ = 0,03, un rapport `ln(2/0,03) / ln(10/0,03) = 0,72` et `ln(30/0,03) / ln(10/0,03) = 1,19`, soit un rapport entre 2 m et 30 m de **0,61**, contre **0,41** avec z₀ = 0,3. Relance `tools/run_tests.sh` : la vérification « gradient » reste verte, car la mesure du test reste inférieure à 0,8 fois le vent à 30 m. Lis les valeurs mesurées dans la ligne OK : elles diffèrent un peu du calcul pur, car `wind_at()` ajoute la brise de vallée à 11 h. Remets `0.3` ensuite.

---

## e. Turbulence : bruit figé, hypothèse de Taylor, rafales

### 🧠 Explication

La turbulence est la part du vent qu'une moyenne ne résume pas : petits tourbillons, rafales, creux soudains. Le modèle la produit avec un **bruit** 3D (`FastNoiseLite`, simplex lissé, fréquence 1/35 m, 2 octaves). Un bruit est un champ aléatoire, mais continu : sa valeur change doucement d'un point à l'autre. Trois bruits indépendants donnent les trois composantes (u, v, w), et un bruit 2D donne les rafales lentes.

**L'hypothèse de Taylor.** Pour qu'un champ turbulent ait un sens dans le temps, on suppose qu'il est **figé** et qu'il est **emporté par le vent moyen**. Ce que l'on ressent en un point, à l'instant t, est ce qui se trouvait à `p − U·t` au départ. Le code l'écrit directement :

```gdscript
	var drift_t := Vector3(horiz.x, 0.0, horiz.y) * time_s
	var q := p - drift_t
	var turb := Vector3(_noise_u.get_noise_3d(q.x, q.y, q.z), 0.6 * _noise_w.get_noise_3d(q.x, q.y, q.z), _noise_v.get_noise_3d(q.x, q.y, q.z)) * sigma * 1.8
```

Le bruit est évalué en `q = p − U·t` : une bosse d'air est donc fixe dans le référentiel du vent, et elle passe devant la voile à la vitesse du vent. C'est ce qui rend la turbulence **spatiale** : une bosse se traverse, elle ne clignote pas. La composante verticale est réduite (×0,6).

**Où elle est plus forte.** L'amplitude `sigma` (ligne 176) est la somme de plusieurs termes :

```gdscript
	var sigma := preset.turbulence * turbulence_scale * (0.10 + 0.08 * speed * exp(-agl / 300.0) + 1.2 * lee + 0.4 * th.y)
```

- un fond de `0,10` partout ;
- un terme qui croît avec la vitesse du vent et décroît avec la hauteur : près du sol, par vent fort, l'air est agité ;
- `lee`, le rabattant : sous le vent des crêtes, la turbulence est forte ;
- `th.y`, le **bord des thermiques** : c'est là que l'air chaud rencontre l'air froid (le maximum est à un rayon du centre, cf. partie f).

Deux multiplicateurs s'ajoutent : `turbulence` (le préréglage, de 0,3 pour le calme à 2,6 pour le fœhn) et `turbulence_scale` (0,4 en mode accessible, dans `game.gd`). Le fœhn multiplie encore par 1,6 (ligne 178).

**Rafales.** Une variation lente de la vitesse horizontale, de ±15 % pour une turbulence normale, vient d'un bruit 2D de fréquence 1/400 m :

```gdscript
	var gust := 1.0 + 0.15 * preset.turbulence * turbulence_scale * _gust.get_noise_2d(q.x, q.z)
```

Les rafales sont donc plus longues que la turbulence : quelques centaines de mètres. Elles font varier la vitesse sans changer la direction.

### 🛠️ Pratique

1. Lis les lignes qui calculent `sigma`, la turbulence et les rafales : `sed -n 175,183p game/src/sim/weather/weather.gd`.
2. Le test « turbulence » échantillonne l'air toutes les 0,5 s : `tools/run_tests.sh` affiche « turbulence : l'air bouge dans le temps (écart … m/s) » et « calme plat bien plus calme que la traîne ».

### ✏️ Exercice

Calcule la distance parcourue par une figure de turbulence pendant une minute, emportée par un vent de 5 m/s : 5 × 60 = **300 m**. Une bosse d'air ne reste donc pas au même endroit : elle passe, et la voile la traverse une fois. C'est pour cela que la turbulence ressemble à une succession de secousses, et non à une vibration continue.

Puis, dans `weather.gd`, ligne 182, remplace le coefficient `0.15` par `0.30`. Les rafales doublent. À 20 km/h de vent, la vitesse oscillait entre 17 et 23 km/h, elle oscille désormais entre 14 et 26 km/h. Relance les tests, puis remets `0.15`.

---

## f. Thermiques : déclencheurs, cycle de vie, profil, dérive

### 🧠 Explication

Le thermique est le phénomène central du jalon. Il est calculé par `ThermalField` (`game/src/sim/weather/thermal_field.gd`), en trois temps : on choisit où ils naissent, on suit leur cycle de vie, puis on calcule leur effet sur l'air.

**Les déclencheurs.** Un thermique naît d'un endroit où le sol chauffe bien. `_find_triggers()` (lignes 34 à 65) découpe le relief en cellules de 100 m, tire un point au hasard dans chaque cellule, et mesure son **aptitude** `soil_factor()` :

```gdscript
	return clampf(1.0 - 0.55 * forest + 0.25 * rock, 0.05, 1.2)
```

- une forêt dense chauffe moins (`forest` ∈ [0 ; 1], coefficient −0,55) ;
- une pente raide et rocheuse chauffe mieux (`rock` = `smoothstep(0,35 ; 0,6 ; pente)`, coefficient +0,25) ;
- l'eau du lac et la neige au-dessus de 2 850 m ne chauffent pas du tout (aptitude nulle).

Chaque point candidat reçoit un poids `soil × (0,5 + relief)` : les pentes et les crêtes déclenchent mieux que le plat. Le tirage des 170 déclencheurs (`MAX_TRIGGERS`) est **pondéré** :

```gdscript
	for k in MAX_TRIGGERS:
		var idx := mini(cumulative.bsearch(rng.randf() * total), candidates.size() - 1)
```

Les poids cumulés forment un tableau croissant (`cumulative`). Un nombre tiré entre 0 et le total tombe dans le segment d'un candidat, et la probabilité d'être choisi est proportionnelle à son poids. `bsearch` trouve ce segment en log(n) comparaisons, au lieu de parcourir tout le tableau. Le générateur est initialisé par `seed * 7919 + 13` : même graine, mêmes déclencheurs.

Chaque déclencheur reçoit aussi une **période** (900 à 1 800 s, soit 15 à 30 min) et une **phase** aléatoires.

**Le cycle de vie.** Chaque déclencheur « respire ». À chaque cycle, une bulle se détache, monte, puis s'interrompt. Le cycle de numéro `c` commence à `t_start = c × période − phase + 0,3 × période × U`, où U est un tirage entre 0 et 1. Pendant une durée `vie = période × U(0,35 ; 0,7)`, le thermique reste une **colonne** attachée au sol. Ensuite, il se coupe du sol et devient une **bulle détachée**, qui finit de monter. Le code (lignes 110 à 115) donne :

- la force : `strength = w_day × heating × k`, avec `w_day = thermal_ms × diurnal()`, `heating = soil × (0,35 + 0,65 × max(normale · soleil ; 0))` et `k` tiré entre 0,6 et 1,3 ;
- la vitesse de montée : `rise = 0,8 × strength + 0,5` (m/s) ;
- le **sommet** : `top(t) = min(base + rise × (t − t_start) ; plafond)` ;
- le **pied** : `bottom(t) = base` tant que `t < t_start + vie`, puis `bottom(t) = base + rise × (t − t_start − vie)`.

La colonne occupe donc l'intervalle [pied ; sommet]. Pendant la phase « colonne », le pied reste au sol. Après, le pied monte à son tour : c'est la bulle détachée, qui se vide par le haut. Un thermique trop faible (`strength < 0,4`) ou trop bas (base au-dessus de `plafond − 150 m`) est écarté. Exemple : une force de 2,4 m/s donne une montée de 0,8 × 2,4 + 0,5 = **2,4 m/s**. Il faut alors 1 500 / 2,4 ≈ **10 minutes** pour aller d'une base à 1 400 m à un plafond à 2 900 m.

**Profil vertical.** `vertical_at()` (lignes 142 à 171) calcule la vitesse verticale au point (x, h, z) à partir des thermiques actifs proches. Le profil vertical dépend de `z = (h − base) / (plafond − base)`, compris entre 0 et 1 :

```gdscript
	var prof := (0.35 + pow(zs, 0.4)) * (1.0 - 0.85 * pow(zs, 3.0))
```

Au sol, le facteur vaut 0,35 : le thermique est faible au départ. Il est maximal vers la moitié de sa hauteur (environ 1,0 pour z entre 0,45 et 0,5), puis s'affaiblit vers le plafond (environ 0,2 en z = 1). Un cumulus humide ajoute une légère « aspiration » juste sous sa base (`prof *= 1,2` au-dessus de z = 0,85).

**Profil radial.** Dans le plan horizontal, le thermique est un **cœur ascendant** entouré d'un **anneau descendant** :

```gdscript
	var rr := d / radius
	var core := 1.1 * exp(-2.0 * rr * rr)
	var ring := 0.22 * exp(-pow((rr - 1.6) / 0.5, 2.0))
	w += float(th["strength"]) * prof * ends * (core - ring)
```

Le rayon `radius = radius0 + 0,1 × (h − base)` croît avec la hauteur (`radius0` est tiré entre 35 et 60 m). Le net `core − ring`, à la position rr, donne :

| Distance au centre rr | core | ring | net |
|---|---|---|---|
| 0 | 1,10 | 0,00 | +1,10 |
| 0,5 | 0,67 | 0,00 | +0,67 |
| 1,0 | 0,15 | 0,05 | +0,10 |
| 1,6 | 0,01 | 0,22 | −0,21 |

Le cœur monte, le net s'annule vers un rayon et un dixième, et l'anneau redescend au voisinage de 1,6 rayon. C'est l'air qui redescend autour du thermique, la **descendance locale**. Un pilote qui s'écarte du cœur tombe donc dans l'anneau : c'est pour cela qu'il doit recentrer (partie h).

**Dérive avec l'écoulement réel.** Une colonne monte, et le vent la déporte. Sa position à la hauteur h est donnée par `center_at()` :

```gdscript
	var climb_time := (h - float(th["base"])) / float(th["rise"])
	return Vector2(th["x"], th["z"]) + (th["drift"] as Vector2) * maxf(climb_time, 0.0)
```

La dérive (`drift`) est l'écoulement horizontal à mi-hauteur, calculé au moment de la mise à jour (ligne 129) avec `horizontal_flow()`. Ce n'est pas le vent météo seul : c'est le vent libre, corrigé du gradient, de la brise de vallée et du Venturi, c'est-à-dire l'air qui traverse réellement la colonne. Au départ, la colonne ne dérivait qu'avec le vent météo. Un test de vol a montré que le pilote sortait de la colonne alors qu'il la suivait : à basse altitude, la brise de vallée déviait l'air réel. La dérive a donc été corrigée pour suivre `horizontal_flow()`.

**Descendance compensatoire.** L'air qui monte dans les thermiques doit redescendre quelque part (conservation de la masse). Entre les colonnes, l'air descend donc doucement, au-dessus de 30 m du sol et sous le plafond :

```gdscript
	if agl > 30.0 and p.y < convection_top():
		w -= 0.12 * thermal_strength_now()
```

Avec une force de 2,4 m/s, la descendance moyenne est de −0,3 m/s. C'est pour cela qu'on ne monte que dans les thermiques, et qu'un vol au hasard descend.

**Déterminisme par graine.** Chaque cycle a son propre générateur, initialisé par un **hachage** de sa graine, de son identifiant et de son numéro de cycle :

```gdscript
	rng.seed = hash([seed, trig["id"], c])
```

Le hachage d'un tableau donne un entier stable : le cycle `c` du déclencheur `id` a toujours la même durée, la même force et la même phase, quel que soit l'instant où on le calcule. Rien n'est stocké : on peut demander l'état des thermiques à t = 1 234 s sans avoir simulé ce qui précède. `update()` est appelé deux fois par seconde (`step()` tous les 0,5 s de temps simulé) et recalcule la liste des thermiques actifs. Les cycles `c` et `c − 1` sont tous deux examinés, pour qu'une bulle encore visible ne disparaisse pas à la frontière d'un cycle.

Deux joueurs avec la même graine et le même préréglage voient donc les mêmes thermiques, au même endroit, au même moment. C'est la base du multijoueur (Jalon 7).

### 🛠️ Pratique

1. Lis le calcul de l'aptitude du sol : `sed -n 68,76p game/src/sim/weather/thermal_field.gd`.
2. Lis le cycle de vie : `sed -n 107,118p game/src/sim/weather/thermal_field.gd`.
3. Lance `tools/run_tests.sh` : la ligne « thermiques : N actifs à 14 h, journée de cross » doit donner un N supérieur à 15. Le test « même graine + même instant → même air » doit être vert.

### ✏️ Exercice

Calcule la force d'un thermique « moyen » de cross à 14 h. Avec `thermal_ms = 2,8`, `diurnal() = 1`, un sol plat (`soil = 1`), un versant dont la normale fait un produit scalaire de 0,8 avec le soleil, et `k = 1` : `heating = 1 × (0,35 + 0,65 × 0,8) = 0,87`, donc `strength = 2,8 × 0,87 = 2,4 m/s`. Sa montée vaut `0,8 × 2,4 + 0,5 = 2,4 m/s`. Combien de temps faut-il pour aller de 1 400 m à 2 900 m ? Résultat attendu : 1 500 / 2,4 ≈ **625 s**, soit environ 10 minutes.

---

## g. Couplage au vol : vent par panneau, mise en vol, départ

### 🧠 Explication

Au Jalon 2, la voile vivait dans un air immobile. Maintenant, chaque partie de la voile voit **son** vent. `_sample_wind()` (`game/src/sim/flight/paraglider.gd`, lignes 349 à 354) évalue le vent une fois par tick, en dix points :

```gdscript
func _sample_wind() -> void:
	_wind.resize(PANELS + 2)
	for i in PANELS:
		_wind[i] = atmosphere.wind_at(to_world(canopy.to_world(panel_pos[i])), time_s)
	_wind[PANELS] = atmosphere.wind_at(to_world(canopy.position), time_s)
	_wind[PANELS + 1] = atmosphere.wind_at(to_world(pilot.position), time_s)
```

Les huit panneaux de la voile, son centre et le pilote. Ensuite, `_apply_forces()` calcule pour chaque panneau la vitesse relative à l'air : `w = _wind[i] − canopy.point_velocity(p_world)`. Cette vitesse tient compte de la rotation de la voile (partie d du Jalon 2). Le vent est échantillonné une fois par tick de 120 Hz et reste constant pendant les sous-pas du solveur : l'air varie lentement devant 1/120 s, c'est une approximation assumée.

**Pourquoi le thermique « pousse dehors ».** Une thermique n'agit pas uniformément sur la voile. Quand le pilote enroule, la demi-aile intérieure, plus proche du cœur, reçoit un air plus ascendant que la demi-aile extérieure. Elle porte donc davantage, elle s'élève et ouvre le virage : le thermique semble pousser le pilote vers l'extérieur. C'est la sensation réelle du thermique : il déstabilise, et le pilote doit tenir son virage. Si la voile ne voyait qu'un vent moyen, ce phénomène n'existerait pas.

**Mise en vol à l'équilibre avec la masse d'air.** `start_in_flight()` (lignes 264 à 283) place le pilote directement en vol, à la vitesse de trim :

```gdscript
	var air := atmosphere.wind_at(world_pos, time_s)
	pilot.velocity = fwd * speed + Vector3(0, -1.2, 0) + air
	canopy.velocity = pilot.velocity
```

La vitesse de trim (10,5 m/s) et la chute (−1,2 m/s) sont des vitesses **par rapport à l'air**. Pour obtenir la vitesse dans le monde, il faut donc ajouter la masse d'air, vent vertical compris. C'est le terme `+ air`. La version du Jalon 2 l'oubliait : la voile démarrait avec une vitesse relative à l'air fausse, et subissait un transitoire de départ (décrochage ou plongeon) sans rapport avec la physique réelle. Le terme `+ air` a été ajouté au Jalon 3 (commit « Jalon 3 (1/2) »). Le test « en thermique » démarre à l'équilibre, comme le fait le jeu.

### 🛠️ Pratique

1. Lis l'échantillonnage du vent : `sed -n 349,354p game/src/sim/flight/paraglider.gd`.
2. Lis la mise en vol : `sed -n 264,283p game/src/sim/flight/paraglider.gd`. Repère le terme `+ air`, à la ligne 276.
3. Lance `tools/run_tests.sh` : la ligne « en thermique : enrouler 60 s fait monter de … m » doit être verte.

### ✏️ Exercice

Un pilote lancé dans une ascendance de 2,5 m/s démarre avec une vitesse verticale par rapport à l'air de −1,2 m/s, et une vitesse verticale par rapport au sol de −1,2 + 2,5 = **+1,3 m/s**. Si l'on retirait le terme `+ air` de la ligne 276, il démarrerait à −1,2 m/s par rapport au sol, alors que l'air monte à 2,5 m/s : la voile serait en retard de **2,5 m/s** sur sa masse d'air, et subirait un transitoire. Vérifie en calculant la différence de vitesse que produirait le terme `+ air`.

---

## h. Technique pour enrouler : le recentrage

### 🧠 Explication

Le test « en thermique » (`test_flight_in_thermal`, `game/tests/test_weather.gd`, lignes 189 à 206) doit prouver qu'un pilote qui enroule gagne de l'altitude. Il utilise une fonction `_center()` (lignes 173 à 185), qui imite le geste d'un pilote :

```gdscript
	var p := pg.pilot_world_position()
	var core := ThermalField.center_at(th, p.y)
	var off := Vector2(p.x, p.z) - core
	var d := off.length()
	var air := Vector2(pg.pilot.velocity.x, pg.pilot.velocity.z) - (th["drift"] as Vector2)
	var radial := air.dot(off / maxf(d, 0.1))  # > 0 : on s'éloigne du cœur
	var brake := clampf(0.36 + 0.06 * radial + 0.006 * (d - 25.0), 0.18, 0.6)
	pg.cmd_brake_right = brake
	pg.cmd_brake_left = 0.1
	pg.weight_shift = 0.5
```

Lisons-le pas à pas.

- `off` est la position du pilote par rapport au **centre** de la colonne à sa hauteur, en tenant compte de la dérive (`center_at`).
- `d` est la distance au centre.
- `radial` est la composante de la vitesse du pilote, **par rapport à l'air**, dans la direction qui l'éloigne du cœur. Elle est positive quand le thermique le pousse dehors.
- `brake` est le frein droit, dont le virage à droite dépend. Il vaut 0,36 de base, augmente quand on est poussé dehors (`radial`) et quand on est loin (`d`), et reste entre 0,18 et 0,6. Le frein gauche reste léger (0,1), et le poids est au milieu (0,5).

Le commentaire du test résume la règle : on **resserre** le virage quand on s'éloigne du cœur, et on **l'ouvre** quand on se trouve dans le cœur. Un pilote qui serre son virage décrit un cercle plus petit, donc il reste dans l'ascendance.

**Lien avec la technique réelle.** Ce geste s'appelle **centrer** la thermique. Paul Reichmann le décrit dans *Cross-Country Soaring* (vol à voile), et la méthode vaut aussi en parapente : on resserre le virage quand on se trouve en bordure de l'ascendance, là où elle faiblit, pour revenir vers le cœur ; on l'élargit quand on sent qu'on y est, pour ne pas être chassé vers l'extérieur. La fonction `_center()` applique cette règle avec des chiffres. Le test `test_flight_in_thermal` vérifie ce que la règle promet : **enrouler fait monter**.

### 🛠️ Pratique

1. Lis la fonction : `sed -n 173,185p game/tests/test_weather.gd`.
2. Lis le critère : `sed -n 188,206p game/tests/test_weather.gd`. Il fait tourner le pilote 60 s dans le thermique le plus fort, puis le même virage en air calme.
3. Lance `tools/run_tests.sh` : note le gain en mètres affiché par la vérification « en thermique ». Le test exige plus de 50 m.

### ✏️ Exercice

Dans `test_weather.gd`, ligne 182, remplace `0.006 * (d - 25.0)` par `0.0`. Le pilote ne resserre plus en fonction de sa distance au cœur, seulement selon `radial`. Relance `tools/run_tests.sh` et compare le gain affiché avant et après. Tu dois voir le gain changer : c'est la mesure de l'effet du resserrement. Remets ensuite le terme d'origine.

---

## i. Nuages : de la colonne au cumulus

### 🧠 Explication

**Du thermique au cumulus.** Un cumulus n'est pas une forme posée au hasard : c'est un thermique qui a atteint son plafond humide. `Weather.clouds()` (`game/src/sim/weather/weather.gd`, lignes 255 à 276) ne crée un nuage que si le thermique a atteint la base, c'est-à-dire si son âge (`cloud_age`) est positif. Trois grandeurs gouvernent le nuage :

- l'**âge** : `grow = clamp(âge / 240 s ; 0 ; 1)`. Le nuage grossit pendant quatre minutes ;
- la **fin** : quand le thermique se coupe du sol, `fade = 1 − fin / 360 s`. Le nuage se dissipe en six minutes ;
- la **dérive** : un nuage orphelin, dont le thermique est coupé, part avec le vent libre (`c += free_wind(base) × end_age`).

Le rayon vaut `radius = (220 + 110 × force) × (0,4 + 0,6 × grow) × (0,6 + 0,4 × fade)`. Son épaisseur vaut `radius × (0,8 + 1,5 × late) × grow`, où `late` augmente en fin d'après-midi si la journée surdéveloppe. Tous les cumulus d'une journée partagent la même base, `convection_top()`, comme dans la réalité. Un préréglage `humid = false` (thermiques bleus) n'a aucun nuage.

**Rendu en bouffées.** `CloudLayer` (`game/src/world/weather/cloud_layer.gd`) représente chaque nuage par 9 à 14 sphères, les « bouffées », disposées en dôme au-dessus d'une base plate. Une bouffée est placée à la distance `d = √(aléatoire) × 0,75 × rayon` du centre : la racine carrée répartit les bouffées uniformément sur le disque. Sa taille décroît vers le bord, et sa hauteur est plus grande au centre :

```gdscript
			var y := base + s * 0.6 + (1.0 - d / r) * th * rng.randf_range(0.3, 0.8)
```

Toutes les bouffées de tous les nuages vont dans **un seul MultiMesh** (1 800 instances au plus), donc un seul appel de dessin pour tout le ciel. La forme de chaque nuage est déterminée par son identifiant : il garde la même silhouette pendant sa vie.

**Le shader.** `game/shaders/cloud.gdshader` fait trois choses :

- la **base est plate** : `VERTEX.y = max(VERTEX.y, base_h)` ramène sous la base les sommets qui descendent trop bas ;
- l'**éclairage** est maison : la couleur mélange un gris-bleu (`shade_color`) et un blanc (`lit_color`) selon `0,25 + 0,55 × sun + 0,45 × up`. Le facteur `sun` vient du côté tourné vers le soleil, et `up` croît avec la hauteur au-dessus de la base (400 m). Le sommet est donc blanc et la base reste grise ;
- les **bords** sont translucides : l'alpha dépend de l'angle entre la normale et la direction de vue (`smoothstep(0 ; 0,45 ; rim)`), et de `puff_alpha`, qui fait naître et mourir le nuage en douceur.

**Lenticulaires.** `lenticulars()` (lignes 280 à 291) crée cinq lentilles immobiles, à 4 200 – 5 200 m d'altitude, décalées de 3 km **sous le vent** des crêtes. `_build_lenticulars()` en fait des sphères aplaties (rayon en x et z, 12 % du rayon en hauteur). Elles n'existent que si `foehn` est vrai, et elles ne bougent pas : c'est l'air qui passe à travers elles.

### 🛠️ Pratique

1. Lis la création des nuages : `sed -n 255,276p game/src/sim/weather/weather.gd`.
2. Compte les nuages dans le test : `tools/run_tests.sh` affiche « nuages : N cumulus à 15 h, journée de cross ». Le test « tous à la base des cumulus » vérifie que la base est bien celle de `convection_top()`.

### ✏️ Exercice

Dans `game/src/sim/weather/thermal_field.gd`, ligne 16, mets `MAX_TRIGGERS` à **60** au lieu de 170. Relance `tools/run_tests.sh` et note N dans « nuages : N cumulus à 15 h ». Le nombre de cumulus baisse : il est lié au nombre de déclencheurs actifs, donc, à peu près, au tiers de la valeur précédente (60 / 170 ≈ 0,35). Le test reste vert tant que N dépasse 3. Remets 170 ensuite.

---

## j. Ombres des nuages

### 🧠 Explication

Une ombre de nuage est l'un des indices les plus parlants au sol : une zone sombre qui avance, c'est un thermique qui se coupe, ou une masse d'air plus fraîche. Le rendu ne calcule pas une ombre par pixel, ce qui serait coûteux dans un navigateur. Il peint une **image de 512 × 512 pixels vue de dessus**, `shadow_img` (`cloud_layer.gd`, ligne 19).

Chaque nuage est un disque sombre, d'intensité `0,75 × alpha`, décalé dans le sens opposé au soleil, d'autant plus loin que le nuage est haut :

```gdscript
	var drop := float(c["base"]) - 1000.0
	var off := Vector2(-sun.x, -sun.z) / maxf(sun.y, 0.2) * drop
```

Le décalage est le produit de la hauteur du nuage par la tangente de l'élévation du soleil : une géométrie de rayons simple. Le code prend 1 000 m comme altitude du sol, pour simplifier : c'est une approximation (voir les écarts relevés en fin de document). Avec un soleil à 45° et un nuage à 2 900 m, le décalage vaut 1 900 m dans la direction opposée au soleil.

Les disques se combinent par `max` (ligne 129) : deux ombres qui se chevauchent ne deviennent pas plus sombres que la plus sombre. L'image est repeinte toutes les 2 s (`_shadow_timer`, lignes 74 à 76), car les nuages et le soleil bougent lentement.

**Lecture dans le shader du terrain.** L'image couvre tout le rectangle de la région (`shadow_rect`, ligne 52). Le shader du terrain la lit en convertissant la position monde en coordonnées de texture (`terrain_region.gdshader`, lignes 80 à 82) :

```glsl
	vec2 suv = (world_pos.xz - shadow_rect.xy) / shadow_rect.z;
	float cs = (suv.x > 0.0 && suv.y > 0.0 && suv.x < 1.0 && suv.y < 1.0) ? texture(cloud_shadow, suv).r : 0.0;
	c *= 1.0 - 0.5 * cs;
```

L'ombre ne plonge pas le sol dans le noir : elle en retire la moitié de la couleur (`0,5 × cs`). Le soleil direct est masqué, mais la lumière du ciel reste, comme dans la réalité. Cette ombre est indépendante de l'ombre portée du soleil, calculée par la lumière directionnelle de `game.gd`.

### 🛠️ Pratique

1. Lis la peinture de l'ombre : `sed -n 110,130p game/src/world/weather/cloud_layer.gd`.
2. Repère la lecture dans le shader : `grep -n "cloud_shadow" game/shaders/terrain_region.gdshader`.
3. Dans le jeu, la vue « 5 » en captures (partie n) montre les ombres au sol depuis le ciel.

### ✏️ Exercice

La taille d'un pixel de l'image d'ombre vaut 24 000 m / 512 = **46,9 m**. Un nuage de rayon 400 m produit un disque d'ombre dont le rayon, en pixels, vaut `400 × 0,9 / 46,9 ≈ 7,7` (le code met 90 % du rayon). Dans `terrain_region.gdshader`, ligne 82, remplace `0.5 * cs` par `0.8 * cs`. Les ombres deviennent nettement plus contrastées. Relance le jeu pour le voir, puis remets `0.5`.

---

## k. Indices visibles : manches, fumées, arbres

### 🧠 Explication

Un pilote lit le vent sur le terrain avant de lire les chiffres. `WeatherProps` (`game/src/world/weather/weather_props.gd`) rend trois indices à partir du **même** vent que la physique, `weather.wind_at()`, mis à jour toutes les 0,2 s.

**Manches à air.** Chaque manche pointe vers l'aval : son axe suit le vent horizontal, avec un lissage (`lerp_angle(…, 0.3)`). Sa **force** vaut `lift = clamp(vitesse / 7 ; 0 ; 1)` : à 7 m/s, soit environ 25 km/h, la manche est à l'horizontale. Ses segments se redressent quand le vent forcit, et battent avec `sin(temps × 0,012 + k) × lift`.

```gdscript
			var flap := 0.06 * sin(Time.get_ticks_msec() * 0.012 + k) * lift
```

**Fumées de cheminée.** Ce sont des `CPUParticles3D`, 24 particules par cheminée, qui vivent 14 s. La texture de la bouffée est un dégradé radial généré par code : aucun fichier image. Les particules montent (air chaud), puis la gravité des particules est réglée à chaque frame sur le vent :

```gdscript
		p.gravity = Vector3(w.x * 0.5, 0.25, w.z * 0.5)
```

Ainsi la fumée monte légèrement (0,25) puis se couche dans le sens du vent (×0,5). Sa couleur part d'un gris clair et s'estompe vers un gris plus pâle, à la ligne 40 du même fichier.

**Arbres.** Le feuillage des conifères se balance. Le décalage est proportionnel au carré de la hauteur (`k = y / 16`), à la vitesse du vent au sol et aux rafales. Chaque arbre a sa phase, dérivée de sa position :

```glsl
	float sway = (0.03 * length(wind) + 0.02 * gust) * (1.0 + 0.5 * sin(TIME * 1.7 + phase));
	...
	VERTEX.xz += dir * sway * k * k * 4.0;
```

Le vent au sol est échantillonné en un seul point (`weather.wind_at()` à la position (0 ; sol + 10 m)) et transmis au shader par un uniforme (`weather_props.gd`, lignes 92 à 95). Tous les arbres bougent donc avec le même vent : c'est une simplification, consignée dans les écarts.

### 🛠️ Pratique

1. Lis la logique des manches et des fumées : `sed -n 84,95p game/src/world/weather/weather_props.gd`.
2. Repère la couleur des fumées : `grep -n "set_color" game/src/world/weather/weather_props.gd`.

### ✏️ Exercice

Dans `weather_props.gd`, ligne 40, remplace `Color(0.75, 0.75, 0.78, 0.55)` par `Color(0.95, 0.55, 0.25, 0.55)`. La fumée naît orange, puis se fond vers le gris pâle de la ligne 41. Relance le jeu et regarde les cheminées du village (vue 1re ou 3e personne, la fumée est visible jusqu'à 4 000 m). Remets la couleur d'origine ensuite.

---

## l. Bulletin météo et assistant de thermique

### 🧠 Explication

**Le bulletin (touche T).** `WeatherBulletin` (`game/src/ui/weather_bulletin.gd`) résume la journée comme un briefing de pilote : situation, vent par altitude, brise, convection (force, plafond, base des cumulus, meilleur créneau), turbulence, risques et décollages conseillés. Il utilise les **mêmes fonctions** que la physique (`free_wind()`, `convection_top()`, `thermal_ms`), donc il ne contredit jamais le vol.

Le vent est donné par `free_wind(altitude)` à 3 000, 2 000 et 1 000 m. Les directions sont exprimées en points cardinaux par `_dir_name()`, avec la convention météo : le nom indique **d'où vient** le vent.

**Décollages conseillés.** `recommended_takeoffs()` (lignes 87 à 110) classe les décollages selon une règle simple :

- on calcule le vent libre à 1 500 m ; s'il dépasse 2,5 m/s (environ 9 km/h), on privilégie les pentes **face au vent**, avec le score `−face · vent` ;
- sinon, on privilégie les pentes **exposées au soleil**, avec le score `face · soleil` ;
- les décollages secrets sont exclus, et l'on garde les deux meilleurs dont le score est positif. Sinon, le bulletin écrit « aucun (rester au sol) ».

`face` est la direction vers laquelle descend la pente, déduite du cap du décollage (`heading_deg`). Un vent qui arrive de face va dans le sens inverse de `face`, donc `−face · vent` est positif : c'est la définition d'un décollage face au vent.

**Assistant de thermique (HUD).** `FlightHud` (`game/src/ui/flight_hud.gd`) garde en mémoire les 30 dernières secondes de vol : une position toutes les 0,25 s, soit 120 points (lignes 128 à 135). Le cercle de l'assistant, en haut à droite, montre ces points **vus d'en haut, centrés sur le pilote, cap en haut**, comme XCTrack. Chaque point est coloré par le vario lissé :

```gdscript
		var col := Color(0.3, 0.95, 0.4) if v > 0.2 else (Color(0.95, 0.4, 0.3) if v < -1.5 else Color(0.9, 0.9, 0.9, 0.6))
```

Vert au-dessus de +0,2 m/s, rouge sous −1,5 m/s, gris entre les deux. Son rayon croît avec la valeur absolue du vario. Le bord du cercle représente 80 m. On lit ainsi d'un coup d'œil où l'on a monté : la trace forme une colonne de points verts, et l'on voit où elle se trouve par rapport à soi.

La **flèche de vent** est calculée au pilote (`weather.wind_at(me)`). Elle pointe là où le vent souffle, par rapport au cap. Le texte affiche la vitesse du vent et le plafond (`convection_top()`).

### 🛠️ Pratique

1. Ouvre le bulletin avec **T** dans le jeu, puis compare les décollages conseillés aux pentes du préréglage.
2. Lis la règle de classement : `sed -n 87,110p game/src/ui/weather_bulletin.gd`.

### ✏️ Exercice

Dans `weather_bulletin.gd`, ligne 90, remplace le seuil `2.5` par `4.0`. Avec le préréglage `cross_day`, le vent à 1 500 m vaut environ 2,9 m/s (calcul : 1,6 × 1,67 + 0,17 × (4,17 − 2,67) ≈ 2,9). Avec le seuil de 2,5, le classement est donc « face au vent » ; avec 4,0, il devient « au soleil ». Vérifie en ouvrant le bulletin : la liste des décollages change. Remets `2.5` ensuite.

---

## m. Menu météo, changement de journée et soleil

### 🧠 Explication

**Le menu.** Dans `game/src/ui/main_menu.gd` (lignes 124 à 142), la section « Météo du jour » propose les six préréglages (`WeatherPreset.all()`), l'heure de départ (la liste `HOURS` de la ligne 30, où −1 signifie « heure du préréglage »), la case « La journée évolue », le bouton du bulletin et « Autre tirage ». Chaque changement appelle `_apply_weather()` :

```gdscript
func _apply_weather(new_seed: bool) -> void:
	var seed_ := Settings.weather_seed + (1 if new_seed else 0)
	Settings.set_weather(_wx.selected, HOURS[maxi(_wx_hour.selected, 0)], _wx_dynamic.button_pressed, seed_)
```

`Settings` (`game/src/core/settings.gd`, lignes 19 à 24) garde l'index du préréglage (par défaut 1, le cross), l'heure (−1 pour l'heure conseillée), la journée évolutive et la **graine**. La graine est le « tirage » de la journée : elle fixe les thermiques (partie f). « Autre tirage » ajoute 1 à la graine : même préréglage, mais d'autres thermiques, d'autres nuages, d'autres détails de turbulence.

**Changement de journée.** `Settings.set_weather()` (lignes 74 à 79) émet le signal `weather_changed`. `game.gd` le reçoit et appelle `_on_weather_changed()` (lignes 622 à 630). Cette fonction reconstruit l'objet `Weather` par `_make_weather()`, puis le transmet à tout ce qui le lit : l'atmosphère de la voile (`paraglider.atmosphere`), les nuages, les indices au sol, le bulletin, le HUD, et le soleil. Il n'existe qu'un seul objet météo à la fois : il n'y a aucune copie à synchroniser, seulement des références à mettre à jour.

```gdscript
func _make_weather() -> Weather:
	...
	var w := Weather.new(region, preset, Settings.weather_seed)
	w.dynamic = Settings.weather_dynamic
	w.turbulence_scale = 0.4 if Settings.accessible_flight else 1.0
	return w
```

Le préréglage est recréé à chaque appel par `WeatherPreset.all()`. Modifier son heure de départ ne laisse donc aucune trace pour la suivante.

**Le soleil.** `_update_sun()` (lignes 633 à 638) oriente la lumière directionnelle selon `sun_direction()`. Quand le soleil est bas, `low = 1 − clamp(d.y / 0.5 ; 0 ; 1)` fait virer la couleur de la lumière vers l'orangé et diminuer son énergie, de 1,15 à 0,7. La fonction est appelée toutes les 2 s (`_process`, lignes 262 à 265). Le soleil suit donc l'heure de la journée simulée, qui avance en temps réel quand « La journée évolue » est coché.

**Le tick.** À chaque tick de simulation, `_on_tick()` (lignes 246 à 256) appelle `weather.step(dt)`. `Weather.step()` n'actualise les thermiques que toutes les 0,5 s de temps simulé.

### 🛠️ Pratique

1. Ouvre le menu (Échap), change de préréglage, puis clique sur « Autre tirage » : les nuages changent, le préréglage reste le même.
2. Lis les fonctions de la météo du jeu : `sed -n 611,638p game/scenes/game/game.gd`.

### ✏️ Exercice

Dans `main_menu.gd`, ligne 30, ajoute `18.0` à la fin de la liste `HOURS` (qui devient `[-1.0, 10.0, 12.0, 14.0, 16.0, 18.0]`). Une option « 18:00 » apparaît dans le menu. À 18 h, le facteur diurne vaut 0,5 et le soleil est bas : son élévation vaut 62 × sin(π × 12 / 14) ≈ **27°**. Lance le jeu, choisis 18:00 et regarde la lumière du soir. Retire `18.0` ensuite.

---

## n. Tests du Jalon 3 et captures

### 🧠 Explication

Le jalon ajoute **21 vérifications** dans `game/tests/test_weather.gd`. Elles sont lancées par `game/tests/test_runner.gd`, à la suite des 50 du Jalon 2. Chaque vérification compare une valeur mesurée à une cible, avec une tolérance. Le tableau suivant liste les neuf tests et ce que chaque vérification prouve.

| Test | Vérifications | Ce qu'elles prouvent |
|---|---|---|
| `test_gradient` (1) | vent à 2 m inférieur à 0,8 fois le vent à 30 m | le gradient près du sol |
| `test_diurnal` (2) | thermiques à 10 h inférieurs à la moitié de ceux de 14 h ; plafond qui monte | le cycle diurne |
| `test_thermals_exist_and_deterministic` (4) | plus de 15 thermiques actifs à 14 h ; même graine, même air ; autre graine, autre journée ; aucun déclencheur sur le lac | les déclencheurs et le déterminisme |
| `test_thermal_profile` (3) | cœur supérieur à 1,5 m/s à mi-hauteur ; descendance à 1,6 rayon ; rien au-dessus du plafond | le profil vertical et radial |
| `test_ridge_lift` (2) | portance supérieure à +1 m/s face à la pente ; rabattant inférieur à −1 m/s derrière la crête | la portance dynamique et le rabattant |
| `test_venturi_and_foehn` (2) | Venturi supérieur à ×1,25 quelque part ; fœhn avec convection étouffée et lenticulaires | le Venturi et le fœhn |
| `test_turbulence` (2) | l'air bouge dans le temps (écart supérieur à 0,5 m/s) ; le calme est plus calme que la traîne | la turbulence et l'hypothèse de Taylor |
| `test_clouds` (3) | plus de 3 cumulus à 15 h ; tous à la base des cumulus ; aucun nuage en thermiques bleus | les nuages |
| `test_flight_in_thermal` (2) | enrouler 60 s fait monter de plus de 50 m ; le même virage hors thermique fait descendre de plus de 60 m | le couplage au vol, critère du jalon |

**Le compte.** 1 + 2 + 4 + 3 + 2 + 2 + 2 + 3 + 2 = **21**. Avec les 50 vérifications précédentes, `tools/run_tests.sh` affiche **71 test(s), 0 échec(s)**.

**L'outil de captures.** L'option `--shots` lance `_run_shots()` (`game.gd`, lignes 551 à 602). La scène fixe la journée de cross à 14 h 30, la graine 3, puis enregistre les images suivantes :

- `w0_bulletin` : le bulletin ;
- `w1_village` : le village, vu de loin ;
- `0_launch_ready` et `1_takeoff` : la voile étalée, puis l'envol au décollage du Cumulus ;
- `2_view_<n>` : les quatre vues de vol ;
- `3_turn` : un virage au frein droit ;
- `4_collapse` : une fermeture à gauche ;
- `5_sky_overview` : une vue d'ensemble du ciel, qui montre les cumulus et leurs ombres.

La scène affiche aussi le nombre moyen d'images par seconde en vol (« SHOTS IPS moyen en vol »).

### 🛠️ Pratique

1. Lance les tests : `tools/run_tests.sh`. Tu dois lire **71 test(s), 0 échec(s)**, avec la ligne d'en-tête « Jalon 3 : aérologie et météo ».
2. Fais les captures, depuis la racine du dépôt :

   ```bash
   mkdir -p "$PWD/captures/jalon3"
   tools/godot.sh --path game -- --shots="$PWD/captures/jalon3"
   ```

   Comme au Jalon 2, utilise un chemin absolu. Le navigateur intégré ne permet pas de juger le rendu ni les IPS : utilise cet outil.

### ✏️ Exercice

Compte les vérifications du test : `grep -c "check.call" game/tests/test_weather.gd` doit afficher **21**. Ajoute ensuite, juste après la ligne 37 (dans `test_gradient`), la ligne suivante :

```gdscript
	check.call(true, "exercice : vérification de contrôle")
```

Relance `tools/run_tests.sh` : tu dois lire **72 test(s), 0 échec(s)**. Retire la ligne ensuite, et vérifie le retour à 71.

---

## ✅ Récapitulatif

À la fin du Jalon 3, tu sais :

- expliquer d'où vient l'**ascendance** (soleil, sol qui chauffe, air chaud plus léger), le **plafond**, la **base des cumulus**, l'**inversion**, les **brises** de vallée et de pente, le **rabattant**, le **Venturi** et le **fœhn** ;
- justifier un **modèle analytique déterministe** plutôt qu'une simulation de fluide, et ses trois conséquences (déterminisme, multijoueur, tests) ;
- décrire un **préréglage**, le **cycle diurne** (`hour()`, `sun_direction()`, `diurnal()`, `convection_top()`) et ajouter une journée type ;
- calculer le **gradient logarithmique** du vent et son rapport entre deux altitudes, décrire le **cisaillement**, la **brise de vallée** sur relief lissé, la **portance dynamique** et le **rabattant**, et l'échantillonnage du **Venturi** ;
- modéliser la **turbulence** par un bruit figé emporté par le vent (**hypothèse de Taylor**), et les **rafales** ;
- expliquer les **déclencheurs** pondérés (`bsearch`), le **cycle de vie** d'un thermique (bulle, colonne, bulle détachée) en équations, son **profil** vertical et radial, sa **dérive** avec l'écoulement réel, la **descendance** compensatoire et le **déterminisme par graine** (`hash`) ;
- échantillonner le vent **par panneau** une fois par tick, expliquer pourquoi le thermique « pousse dehors », et mettre une voile **à l'équilibre avec la masse d'air** ;
- décrire le **recentrage** d'un thermique et le relier à la technique réelle de centrage ;
- représenter un **cumulus** par son âge, sa croissance et sa dissipation, le rendre en **bouffées** dans un MultiMesh, et écrire un shader à **base plate** ;
- peindre des **ombres de nuages** dans une image vue de dessus et les lire dans le shader du terrain ;
- rendre le vent **visible** : manches à air, fumées, arbres qui se balancent ;
- produire un **bulletin** et des **décollages conseillés** à partir du même modèle que la physique, et un **assistant de thermique** dans le HUD ;
- écrire **21 vérifications** d'aérologie, dont « enrouler fait monter », et produire des captures automatiques.

**Les décisions prises** sont consignées dans [decisions-techniques.md](decisions-techniques.md) (ADR-021 et ADR-022) : le modèle aérologique, puis le rendu de la météo. Les corrections sont dans [CHANGELOG.md](../CHANGELOG.md).

## ➡️ Prochain jalon

**Jalon 4 — Hike & Fly complet.** Jusqu'ici, la marche et le vol sont deux modes successifs. Au Jalon 4, la partie devient une boucle complète : marcher jusqu'à un décollage, voler dans l'air que l'on vient de modéliser, se poser, puis revenir à pied. Le modèle de vent et de thermiques ne change pas ; ce sont les transitions et le suivi de la journée qui deviennent le sujet.

**Critère de validation client** : voir le cahier des charges, partie D.
