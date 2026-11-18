# Jalon 0 — Fondations

> **Objectif du jalon.** Mettre en place la chaîne complète : un dépôt Git propre, un projet Godot configuré, une première scène qui tourne, des tests automatiques, et un export qui s'ouvre dans le navigateur. Le jeu lui-même n'est pas encore jouable : on construit ici les **fondations** sur lesquelles tout le reste repose.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts.
> - 🛠️ **Pratique** : ce que tu fais dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.
>
> Les extraits de code viennent du dépôt, avec le chemin du fichier. Quand j'ajoute des commentaires pour le cours, je le signale : le fichier réel ne les contient pas.

**Prérequis :** avoir suivi [00-installation.md](00-installation.md). Godot 4.7.2 doit être installé, et `tools/run_tests.sh` doit afficher `8 test(s), 0 échec(s)`.

**Carte du dépôt (ADR-008) :**

```
chmickair/
├── CLAUDE.md                 règles du projet (lues par l'assistant de développement)
├── docs/                     documentation (cours FR + ES, cahier des charges, ADR)
├── tools/                    scripts : Godot, tests, export, serveur
├── build/                    exports (ignoré par Git)
└── game/                     LE projet Godot (res://)
    ├── project.godot         configuration du projet
    ├── export_presets.cfg    préréglage d'export « Web »
    ├── scenes/boot/          scène d'entrée (main.tscn + main.gd)
    ├── src/
    │   ├── core/             horloge et réglages (autoloads)
    │   ├── sim/              simulation PURE, sans nœud
    │   ├── world/            terrain, forêt, pilote visuel, caméra
    │   └── ui/               HUD
    ├── shaders/              terrain.gdshader
    ├── i18n/                 strings.csv (fr, en, es)
    └── tests/                test_runner.gd (sans fenêtre)
```

---

## a. Organisation du dépôt et Git

### 🧠 Explication

**Pourquoi un dossier `game/` séparé ?** Godot range tout ce qui se trouve dans son dossier projet : il importe les images, crée un cache, et exporte ce qu'il trouve. Si le projet était à la racine, Godot tenterait d'importer les PDF, les fichiers Markdown et les scripts d'outils. En gardant le projet dans `game/`, le dépôt peut contenir la documentation et les outils à côté, sans que Godot s'en préoccupe. C'est la règle `res://` : `res://` désigne le dossier `game/`, rien au-dessus.

**Git, à quoi ça sert ici ?** Git garde l'historique de chaque modification. Pour un projet de cours, c'est aussi une garantie : tu peux toujours revenir à un état qui marche. Un commit doit représenter une idée complète.

**Le fichier `.gitignore`** liste ce qu'on ne versionne **jamais** :

```gitignore
# Cache d'import Godot (régénéré automatiquement)
.godot/
game/.godot/
# Traductions compilées depuis i18n/strings.csv
*.translation
# Exports
build/
*.tpz
```

Règle à retenir : tout ce qui se **régénère** à partir d'autre chose n'est pas versionné. Le cache `.godot/` se recrée à l'ouverture du projet ; les `.translation` se recréent depuis `strings.csv` ; `build/` se recrée avec `tools/export_web.sh`. Ce qui est versionné, c'est la **source** : `strings.csv`, les scripts, les scènes.

**Le fichier `.gitattributes`** décide comment Git traite les fins de ligne et les fichiers binaires :

```gitattributes
* text=auto eol=lf
*.png binary
*.jpg binary
*.wasm binary
*.pck binary
```

`text=auto eol=lf` veut dire : Git normalise les fins de ligne en LF, même si tu travailles sous Windows. `binary` empêche Git de tenter de fusionner ou de « corriger » un fichier qui n'est pas du texte.

### 🛠️ Pratique

Dans le Terminal, à la racine du dépôt :

```bash
git status
git log --oneline
git check-ignore -v build/web/index.wasm game/.godot/uid_cache.bin
```

La dernière commande affiche la règle du `.gitignore` qui exclut chaque fichier. Tu dois voir une ligne pour `build/` et une pour `.godot/`.

### ✏️ Exercice

1. Crée un fichier de test : `touch build/essai.txt`.
2. Lance `git status`. Le fichier **n'apparaît pas** : il est ignoré.
3. Lance `git check-ignore -v build/essai.txt`. Tu dois voir la règle `build/` qui s'applique.
4. Supprime le fichier : `rm build/essai.txt`.

Question : pourquoi `*.translation` est-il ignoré alors que `strings.csv` ne l'est pas ?

---

## b. `project.godot` : la configuration du projet

### 🧠 Explication

`game/project.godot` est un fichier texte que Godot écrit lui-même. Tu peux l'ouvrir dans un éditeur de texte, mais il vaut mieux passer par **Projet → Paramètres du projet** dans l'éditeur. Il contient :

- **`[application]`** : le nom, la version (`0.0.1`), la scène d'entrée et les fonctionnalités :

```ini
config/name="Ch'Mickair"
run/main_scene="res://scenes/boot/main.tscn"
config/features=PackedStringArray("4.7", "GL Compatibility")
```

> **Mise à jour (Jalon 1).** Depuis le Jalon 1, `project.godot` indique la version `0.1.0` et la scène d'entrée `res://scenes/game/game.tscn` (la vallée à pied). La démo de ce jalon reste disponible dans `res://scenes/boot/main.tscn` (ouvre-la dans l'éditeur et lance-la avec F6). L'action `quality_cycle` n'est plus déclarée dans `project.godot` mais par code dans `game/src/core/input_setup.gd` (voir le cours du Jalon 1, section n).


- **`[rendering]`** : le **renderer**. Godot 4 en propose trois : *Forward+*, *Mobile* et *Compatibility*. Le projet utilise `Compatibility` partout :

```ini
renderer/rendering_method="gl_compatibility"
renderer/rendering_method.mobile="gl_compatibility"
```

**Pourquoi Compatibility ?** Sur le Web, Godot ne peut utiliser que **WebGL 2**, et seul le renderer Compatibility le cible. Si on développait avec Forward+ sur Mac, on verrait des effets (ombres avancées, éclairage global) qui n'existeraient pas chez le joueur. Compatibility dans l'éditeur, c'est ce que verront Chrome, Safari et l'iPhone plus tard (ADR-002).

- **`[autoload]`** : des nœuds créés automatiquement au lancement, accessibles partout par leur nom :

```ini
[autoload]

SimClock="*res://src/core/sim_clock.gd"
Settings="*res://src/core/settings.gd"
Quality="*res://src/core/quality.gd"
```

L'étoile `*` signifie « activé comme singleton ». Dans n'importe quel script, on peut écrire `SimClock.alpha` ou `Settings.cycle_locale()` sans rien importer.

- **`[input]`** : les **actions d'entrée**. Une action relie un nom logique (`hud_toggle`) à une touche. Ainsi le code dit « quand l'action `hud_toggle` est pressée » et non « quand la touche H est pressée » : on peut changer la touche sans toucher au code. Les cinq actions de Ch'Mickair :

| Action | Touche | `physical_keycode` |
|---|---|---|
| `cam_toggle` | V (suivre le pilote) | 86 |
| `lang_cycle` | L (changer de langue) | 76 |
| `hud_toggle` | H (aide et diagnostics) | 72 |
| `sim_pause` | P (pause simulation) | 80 |
| `quality_cycle` | G (qualité graphique) *(G depuis le Jalon 1 : Q sert à marcher sur un clavier AZERTY)* | 71 |

Les codes sont ceux de la lettre majuscule en ASCII (V = 86, L = 76, H = 72, P = 80, G = 71). `physical_keycode` désigne la **position** physique de la touche sur le clavier, et non la lettre imprimée dessus. Selon la disposition du clavier (AZERTY, QWERTY), la lettre affichée peut changer alors que la position reste la même.

- **`[internationalization]`** : les fichiers de traduction et la langue de secours :

```ini
locale/translations=PackedStringArray("res://i18n/strings.fr.translation", "res://i18n/strings.en.translation", "res://i18n/strings.es.translation")
locale/fallback="en"
```

- **`[display]`** : la fenêtre de 1280 × 720, et `window/stretch/mode="canvas_items"` : l'interface est étirée proprement quand la fenêtre change de taille.

- **`[physics]`** : `common/physics_ticks_per_second=60` règle la fréquence du moteur physique **intégré de Godot**. Attention : Ch'Mickair n'utilise pas ce moteur pour le vol (ADR-004). Ce réglage ne correspond donc pas à la simulation à 120 Hz, qui est dans `SimClock`.

### 🛠️ Pratique

1. Ouvre le projet dans l'éditeur (voir [00-installation.md](00-installation.md), section 5).
2. Menu **Projet → Paramètres du projet → Entrées** (ou *Input Map*). Repère les cinq actions ci-dessus.
3. Menu **Projet → Paramètres du projet → Rendu** : vérifie que le renderer est *Compatibility*.
4. Appuie sur **F5**, appuie sur **H** : le HUD se masque ou s'affiche. C'est l'action `hud_toggle` qui fait ça.

### ✏️ Exercice

Change la touche de `hud_toggle` : remplace H par **J** (`physical_keycode` = 74).

1. Dans `game/project.godot`, dans le bloc `hud_toggle`, remplace `"physical_keycode":72` par `"physical_keycode":74` et `"keycode":0` reste inchangé. Remplace aussi `"unicode":104` par `"unicode":106`.
2. Lance le jeu : **J** doit masquer le HUD, **H** ne doit plus rien faire.
3. Pour que l'aide affichée soit juste, modifie aussi la chaîne `HELP` dans `game/i18n/strings.csv` (voir la partie j).
4. Remets la touche d'origine si tu veux garder le jeu tel quel.

Vérification : aucun script n'a été modifié ; seule la configuration a changé.

---

## c. Le pas de temps fixe : `SimClock`

### 🧠 Explication

**Le problème.** Un ordinateur n'affiche pas toujours au même rythme : 60 images par seconde (IPS) un moment, 47 le suivant, 144 sur un écran rapide. Si on écrit « la voile avance de 10 m par image », le vol va plus vite sur un écran rapide. C'est inacceptable pour une simulation qui doit être **crédible** (cahier des charges B.6).

**La solution : le pas fixe.** La simulation avance toujours par **ticks** de durée constante, ici `DT = 1/120 s` (≈ 8,33 ms). Peu importe combien d'images l'écran affiche : pour 10 secondes de jeu, il y a toujours exactement 1200 ticks.

**L'accumulateur.** On garde une « réserve » de temps non encore simulé, l'**accumulateur**. À chaque image :

1. on ajoute à la réserve le temps réel écoulé depuis la dernière image ;
2. tant que la réserve contient au moins un tick, on exécute un tick et on retire `DT` de la réserve ;
3. ce qui reste (moins d'un tick) sert à l'**interpolation** de l'affichage.

Le reste s'appelle `alpha` : `alpha = réserve / DT`, un nombre entre 0 et 1.

**Schéma : ticks et images.** Ici, l'écran affiche à 60 IPS (une image toutes les 16,7 ms) et la simulation tourne à 120 Hz (un tick toutes les 8,3 ms). Les images ne tombent jamais exactement sur un tick : la réserve sert donc à l'interpolation.

```
Temps réel (ms)   0       8,3      16,7     25,0     33,3     41,7     50,0
                  |--------|--------|--------|--------|--------|--------|
Ticks (DT)        T0       T1       T2       T3       T4       T5       T6
Images (écran)    F1                         F2                         F3
                  (0 ms)                     (16,7 ms)                  (33,3 ms)
```

Lecture : entre `F1` et `F2` (16,7 ms), la simulation exécute exactement **deux** ticks (`T1` et `T2`). Entre `F2` et `F3`, deux autres (`T3` et `T4`), et ainsi de suite. Si une image tombe à 20 ms, par exemple, le dernier tick exécuté est `T2` (16,7 ms) et il reste 3,3 ms dans la réserve : `alpha = 3,3 / 8,3 ≈ 0,4`. L'affichage place alors le pilote à 40 % du chemin entre l'état de `T2` et l'état de `T3`. Le mouvement reste fluide, même si la simulation n'a pas encore fait le tick suivant.

**Le code réel.** Extrait de `game/src/core/sim_clock.gd` :

```gdscript
const TICK_RATE: int = 120
const DT: float = 1.0 / TICK_RATE
const MAX_STEPS_PER_FRAME: int = 12
const MAX_FRAME_DELTA: float = 0.25
```

```gdscript
func _process(delta: float) -> void:
	advance(delta)
```

```gdscript
func advance(delta: float) -> int:
	last_steps = 0
	if paused:
		return 0
	_accumulator += minf(delta, MAX_FRAME_DELTA) * time_scale
	while _accumulator >= DT:
		if last_steps >= MAX_STEPS_PER_FRAME:
			dropped_steps += int(_accumulator / DT)
			_accumulator = fmod(_accumulator, DT)
			break
		ticked.emit(tick, DT)
		tick += 1
		_accumulator -= DT
		last_steps += 1
	alpha = _accumulator / DT
	return last_steps
```

Le même code, avec des **commentaires de cours** ajoutés (le fichier réel n'en contient pas) :

```gdscript
func advance(delta: float) -> int:
	last_steps = 0
	if paused:
		return 0                                  # pause : rien n'avance
	# Pédagogie : on ajoute le temps réel à la réserve, borné à 0,25 s
	# (MAX_FRAME_DELTA) et multiplié par time_scale (ralenti / accéléré).
	_accumulator += minf(delta, MAX_FRAME_DELTA) * time_scale
	while _accumulator >= DT:                     # au moins un tick « dû » ?
		if last_steps >= MAX_STEPS_PER_FRAME:     # garde-fou : 12 ticks max
			dropped_steps += int(_accumulator / DT)   # on note ce qu'on abandonne
			_accumulator = fmod(_accumulator, DT)     # on jette le surplus
			break
		ticked.emit(tick, DT)                     # les abonnés font UN pas de DT
		tick += 1
		_accumulator -= DT                        # on consomme ce tick
		last_steps += 1
	alpha = _accumulator / DT                     # 0..1 : position entre deux ticks
	return last_steps
```

Trois points importants :

- **`ticked.emit(tick, DT)`** envoie `DT`, jamais le `delta` de l'image. C'est la clé du déterminisme (partie e).
- **Le garde-fou** (`MAX_STEPS_PER_FRAME = 12`). Si l'ordinateur rame et qu'une image dure 200 ms, il faudrait 24 ticks pour rattraper. Au lieu de « geler » en essayant de tout rattraper (la **spirale de la mort**), on abandonne le surplus : le jeu ralentit, mais il reste réactif. `MAX_FRAME_DELTA = 0,25` fait la même chose pour les longues pauses (onglet en arrière-plan).
- **`process_priority = -1000`** dans `_ready()` : cette horloge s'exécute avant tous les autres `_process`. Les visuels lisent donc un état déjà à jour.

### 🛠️ Pratique

1. Lance le jeu (F5 dans l'éditeur, ou export + serveur).
2. Appuie sur **H** si le HUD est masqué. Lis la ligne « Simulation : 120 Hz | tick N (k/frame) ».
3. Le numéro `tick` augmente de 120 par seconde réelle. Compte mentalement, ou regarde-le deux fois à dix secondes d'intervalle : l'écart doit être d'environ 1200.
4. Appuie sur **P** : le tick s'arrête, `PAUSE` apparaît, mais la caméra continue de tourner (la pause n'arrête que la simulation).
5. Lance `tools/run_tests.sh` et repère le test « 10 s simulées = 1200 ticks ». Il vérifie exactement ce que tu viens d'observer.

### ✏️ Exercice

**Passe `TICK_RATE` à 60 et relance les tests : que se passe-t-il ?**

1. Dans `game/src/core/sim_clock.gd`, remplace `const TICK_RATE: int = 120` par `const TICK_RATE: int = 60`.
2. Lance `tools/run_tests.sh`.
3. Observe : le test « 10 s simulées = 1200 ticks » **échoue**, parce que le test écrit en dur la valeur 1200 (= 10 × 120). Avec 60 Hz, on obtient environ 600 ticks.
4. Pose-toi la question : le problème vient-il de la simulation ou du test ? Réponse : le test suppose une fréquence de 120 Hz sans le dire. Une amélioration possible est de remplacer `1200` par `10 * SimClockScript.TICK_RATE` dans `game/tests/test_runner.gd`.
5. Remets `120`. Tous les tests doivent repasser.

---

## d. Séparer simulation et affichage

### 🧠 Explication

Le jeu contient **deux couches** qui ne doivent jamais se confondre :

1. **La simulation** (`src/sim/`) : elle décrit *ce qui se passe* — position, cap, altitude. Elle n'a aucune idée de ce qu'est un écran. Elle n'avance que par `step(dt)`.
2. **L'affichage** (`src/world/`) : il décrit *ce qu'on voit*. Il lit l'état de la simulation et le dessine, en interpolant entre deux ticks.

Cette séparation a trois avantages : on peut **tester** la simulation sans fenêtre ; on peut la **rejouer** à l'identique (replays, réseau) ; on peut **changer le visuel** sans toucher à la physique.

**La simulation : `DemoThermalPilot`.** C'est une classe `RefCounted` (pas un `Node`) : elle n'est pas dans l'arbre de scène, elle n'a pas de rendu. Extrait de `game/src/sim/demo_thermal_pilot.gd` :

```gdscript
func step(dt: float) -> void:
	heading = fposmod(heading + (airspeed / radius) * dt, TAU)
	var alt := position.y + climb_rate * dt
	if alt > ceiling_alt:
		alt = floor_alt
	position = Vector3(center.x + cos(heading) * radius, alt, center.z + sin(heading) * radius)
```

Ce pilote fait un cercle de rayon 60 m à 10 m/s, et monte de 1,8 m/s. Quand il atteint le **plafond** (`ceiling_alt`), il retourne au **plancher** (`floor_alt`) : c'est un thermique qui se « recharge ». Remarque que `dt` est un paramètre : la fonction ne sait pas si elle est appelée à 120 Hz ou à 30 Hz. Elle se contente d'avancer de `dt`.

**L'affichage : `GhostPilotView`.** Ce nœud 3D lit la simulation et la dessine. Extrait de `game/src/world/ghost_pilot_view.gd` :

```gdscript
func _on_tick(_tick: int, dt: float) -> void:
	_prev_pos = pilot.position
	_prev_heading = pilot.heading
	pilot.step(dt)
```

```gdscript
func _process(_delta: float) -> void:
	var a := SimClock.alpha
	var p := _prev_pos.lerp(pilot.position, a)
	# Saut de plafond → plancher : ne pas interpoler à travers 1000 m.
	if absf(pilot.position.y - _prev_pos.y) > 50.0:
		p = pilot.position
	var hdg := lerp_angle(_prev_heading, pilot.heading, a)
	position = p
	var fwd := Vector3(-sin(hdg), 0.0, cos(hdg))
	# Inclinaison en virage : le haut de la voile penche VERS le centre du
	# cercle. On ne choisit pas un signe « à la main » : on construit le
	# vecteur « haut » à partir de la direction du centre, donc c'est juste
	# quel que soit le sens de rotation.
	basis = Basis.looking_at(fwd, DemoThermalPilot.banked_up(p, pilot.center, pilot.bank_angle()))
```

Le mécanisme, pas à pas :

- `setup()` branche le signal `SimClock.ticked` sur `_on_tick`. Donc, à chaque tick, la simulation avance **puis** l'affichage garde l'état d'avant (`_prev_pos`).
- `_process` (à la fréquence de l'écran) calcule la position intermédiaire : `lerp` signifie « interpolation linéaire » ; `_prev_pos.lerp(pilot.position, a)` donne le point au fraction `a` du chemin.
- **`lerp_angle` et non `lerp`** : un cap est un angle, et les angles « bouclent ». Entre 350° et 10°, un `lerp` classique ferait presque un tour complet (340° de chemin) au lieu de 20°. `lerp_angle` prend le plus court chemin, par 20°.

**Le cas du saut plafond → plancher.** Quand le pilote atteint le plafond, il revient au plancher **en un seul tick** : la position change de 900 m d'un coup. Si on interpolait, on verrait le pilote « traverser » la vallée pendant une image. Le code détecte un saut de plus de 50 m en altitude entre deux ticks et, dans ce cas, affiche directement la position réelle (`p = pilot.position`). La valeur 50 m est un compromis : une montée normale fait 1,8 m/s × 8 ms ≈ 0,015 m par tick, donc un écart de 50 m ne peut être qu'un saut.

**L'inclinaison en virage.** Un parapente qui tourne de façon stable s'incline. La portance est perpendiculaire à la voile. Quand la voile est inclinée d'un angle φ, la portance a deux composantes : une verticale, qui équilibre le poids, et une horizontale, qui fournit la **force centripète** qui maintient le virage. D'où l'équilibre :

tan(φ) = V² / (g · R)

Pour V = 10 m/s et R = 60 m : V² = 100 et g · R = 9,81 × 60 ≈ 588,6, donc tan(φ) ≈ 0,170 et **φ ≈ 9,6°**. C'est la valeur calculée par `bank_angle()` :

```gdscript
func bank_angle() -> float:
	return atan(airspeed * airspeed / (9.81 * radius))
```

Le vecteur « haut » de la voile est construit par `banked_up()` :

```gdscript
static func banked_up(pos: Vector3, turn_center: Vector3, bank: float) -> Vector3:
	var inward := Vector3(turn_center.x - pos.x, 0.0, turn_center.z - pos.z).normalized()
	return (Vector3.UP * cos(bank) + inward * sin(bank)).normalized()
```

Il part de la verticale et se penche vers le centre du cercle (`inward`) d'un angle `bank`. `Basis.looking_at(fwd, up)` oriente ensuite le visuel : l'axe avant suit la direction de vol, et le haut suit ce vecteur.

**Pourquoi construire le haut vers le centre, plutôt que choisir un signe ?** Une rotation « de 28° » posée à la main suppose un sens de rotation et une convention d'axes. Or le cap augmente dans un sens (`heading + …`) : un signe fixé à la main n'est juste que dans un sens. Construire le vecteur à partir de la position du pilote et du centre du virage donne le bon résultat, quel que soit le sens de rotation.

> **Retour du client.** La voile penchait vers l'**extérieur** du virage. C'était un bug de signe, et l'angle (28°) était trop grand : avec la formule ci-dessus, on obtient environ 9,6°. Le test de régression `test_bank_into_turn` vérifie désormais que le haut de la voile pointe vers le centre sur tout le cercle (partie k).

### 🛠️ Pratique

1. Ouvre `game/src/sim/demo_thermal_pilot.gd` : repère les mots `extends RefCounted`. Il n'y a **aucun** `Node` ni `Camera` : c'est le signe d'une simulation pure.
2. Ouvre `game/src/world/ghost_pilot_view.gd` : repère `extends Node3D`. C'est un nœud : il fait partie de la scène.
3. Lance le jeu, appuie sur **V** pour suivre le pilote, puis observe le virage.
4. Dans `game/src/ui/debug_hud.gd`, la ligne `var alt := pilot.position.y if pilot else 0.0` lit la simulation pour l'afficher : c'est le sens normal de la dépendance (l'affichage lit la simulation, jamais l'inverse).
5. Lance `tools/run_tests.sh` et repère la ligne « voile inclinée vers l'intérieur du virage sur tout le cercle » : c'est le test de régression du retour client (partie k).

### ✏️ Exercice

**Observe le saut de plafond sans son garde-fou.**

1. Dans `game/src/world/ghost_pilot_view.gd`, remplace le seuil `50.0` par `1000.0`.
2. Dans `game/scenes/boot/main.gd`, remplace `pilot.ceiling_alt = pilot.floor_alt + 900.0` par `pilot.ceiling_alt = pilot.floor_alt + 120.0`. Le cycle dure alors environ 67 s (120 m à 1,8 m/s) au lieu de 500 s.
3. Lance le jeu, suis le pilote avec **V** et attends le retour au plancher. Tu peux remarquer, pendant une image, le pilote à **mi-hauteur** entre le plafond et le plancher : c'est l'interpolation qui traverse le vide.
4. Remets `50.0` dans `ghost_pilot_view.gd` et `900.0` dans `main.gd`.

**Deuxième exercice : change le rayon.** Le virage est le cœur de la physique ci-dessus.

1. Dans `game/src/sim/demo_thermal_pilot.gd`, remplace `var radius: float = 60.0` par `var radius: float = 30.0`.
2. Calcule l'inclinaison attendue : tan(φ) = 10² / (9,81 × 30) ≈ 0,340, donc φ ≈ **18,8°**. Vérifie ce calcul avant de lancer le test.
3. Lance `tools/run_tests.sh`. Le test « inclinaison physique… » **échoue** : sa ligne affiche `FAIL` et le code de sortie vaut `1`. C'est normal : le test fixe la valeur attendue pour R = 60 m (fourchette de 8° à 12°). Changer le rayon change la physique, donc le test doit être mis à jour pour le nouveau rayon. Le premier contrôle, « voile inclinée vers l'intérieur… », passe toujours.
4. Annule la modification (`60.0`) et relance les tests : ils doivent repasser à `8 test(s), 0 échec(s)`.

---

## e. Déterminisme

### 🧠 Explication

**Définition.** Un programme est **déterministe** si, à partir du même état de départ et des mêmes entrées, il produit toujours exactement le même résultat. Pour une simulation de vol, c'est essentiel : on veut pouvoir rejouer un vol, comparer deux exécutions, et un jour synchroniser des joueurs sur Internet.

**Ce qui casse le déterminisme.**

| Source | Exemple | Solution du projet |
|---|---|---|
| **Delta variable** | `position += vitesse * delta` où `delta` dépend de l'image | Utiliser uniquement `dt` = `SimClock.DT` |
| **Aléatoire global** | `randf()` : graine différente à chaque lancement | `RandomNumberGenerator` avec une `seed` fixe |
| **Ordre d'exécution** | deux scripts qui s'appellent dans un ordre différent selon la machine | horloge unique, émission ordonnée des ticks |
| **Arithmétique flottante** | `(a + b) + c` ≠ `a + (b + c)` au dernier bit | même ordre d'opérations à chaque exécution |

**La règle du projet** (ADR-005) : le code de `src/sim/` est une classe pure, l'aléatoire est toujours à graine, et le delta de l'image n'entre jamais dans la simulation.

**La limite honnête.** Sur une même machine et un même navigateur, le résultat est reproductible **bit à bit**. Entre plateformes (un Mac natif et Chrome, par exemple), des fonctions comme `sin` ou `exp` peuvent donner des résultats qui diffèrent au dernier bit. C'est pour cette raison que les futurs replays et ghosts stockeront des **entrées** et des **instantanés** réguliers pour se recaler (ADR-005).

**Où est le déterminisme dans le code ?**

- Dans `game/src/sim/demo_thermal_pilot.gd`, le pas n'utilise que `dt` (voir partie d).
- Dans `game/src/world/terrain_generator.gd`, la forêt utilise son propre générateur à graine :

```gdscript
var rng := RandomNumberGenerator.new()
rng.seed = seed + 7
```

- Le terrain utilise des `FastNoiseLite` à graine fixe, donc la même altitude en chaque point à chaque lancement.

**Test de déterminisme.** Le test `test_pilot_determinism` fait 50 000 pas de simulation sur deux pilotes identiques et compare leurs empreintes (`state_hash()`). Si le résultat diffère, le test échoue.

### 🛠️ Pratique

1. Lance `tools/run_tests.sh` et repère les lignes « pilote : 50 000 pas → états identiques » et « terrain : même graine → mêmes altitudes ».
2. Cherche les sources d'aléatoire dans le code :

```bash
grep -rn "randf" game/src
```

Tu verras `rng.randf_range` et `rng.randf()` : ce sont des méthodes **d'un objet** `RandomNumberGenerator` à graine. Une fonction globale `randf()` (sans `rng.`) serait un problème : elle n'est pas à graine.

### ✏️ Exercice

**Fais échouer le déterminisme volontairement, puis annule.**

1. Dans `game/src/sim/demo_thermal_pilot.gd`, dans `step`, ajoute une ligne avant le calcul de `alt` : `climb_rate += randf() * 0.001`.
2. Lance `tools/run_tests.sh`. Le test « pilote : 50 000 pas → états identiques » doit **échouer**, car chaque pilote reçoit un aléa différent.
3. Explique pourquoi `randf()` (global, sans graine) casse le déterminisme, alors que `rng.randf()` d'un `RandomNumberGenerator` à graine ne le casse pas.
4. Annule la modification et relance les tests : ils doivent repasser.

---

## f. Génération procédurale du terrain

### 🧠 Explication

**Procédural** signifie que le relief n'est pas dessiné à la main ni chargé depuis un fichier : il est **calculé** par une formule. Avantage : rien à télécharger, un poids minimal, et une graine suffit pour recréer exactement la même montagne. Le Jalon 1 remplacera ce module par des données réelles (MNT), mais la fonction de hauteur restera utile.

**Le bruit : `FastNoiseLite`.** Godot fournit un générateur de bruit cohérent : deux points proches ont des valeurs proches, et deux points éloignés sont décorrélés. Avec quelques paramètres, on obtient des collines naturelles.

- `frequency` : la taille des motifs (petite valeur = grandes formes).
- `fractal_octaves` : le nombre de couches de détail superposées.
- `FRACTAL_RIDGED` : un bruit « en arêtes » qui fait des crêtes marquées.

**La fonction `height_at`.** Extrait de `game/src/world/terrain_generator.gd` :

```gdscript
func height_at(x: float, z: float) -> float:
	var d := Vector2(x, z).length() / (size_m * 0.5)
	var massif := exp(-d * d * 2.2)                  # dôme central
	var ridge := (_ridges.get_noise_2d(x, z) + 1.0) * 0.5  # arêtes 0..1
	var detail := _detail.get_noise_2d(x, z)
	return 380.0 + 2100.0 * massif * (0.35 + 0.65 * ridge) + 90.0 * detail - 120.0 * (1.0 - massif)
```

Décomposée :

- `d` est la distance au centre, normalisée : 0 au centre, 1 au milieu d'un bord.
- `massif = exp(-d² × 2,2)` vaut 1 au centre et décroît vite : c'est le **dôme** qui fait une grande montagne au milieu et une vallée en bordure.
- `ridge` est le bruit d'arêtes ramené de −1..1 à 0..1.
- La hauteur finale combine une base de 380 m, un massif de 2100 m modulé par les crêtes, un détail de ±90 m, et un creux de 120 m en périphérie (il contribue à faire apparaître le lac).

Cette fonction est **pure** : elle ne dépend que de `(x, z)` et de la graine. C'est pour ça qu'on peut l'appeler depuis la physique (savoir l'altitude du sol) sans lire le maillage.

**Construire le maillage : `build_mesh()`.** Le terrain est une grille de `resolution × resolution` cellules (256 × 256 au Jalon 0), soit 257 × 257 sommets. Chaque cellule fait 8000 / 256 = 31,25 m de côté.

Étapes :

1. **Calculer les hauteurs** sur la grille des sommets : `heights[j * n + i] = height_at(...)`. Le tableau est aplati : l'indice d'un point de la grille `(i, j)` est `j * n + i`.
2. **Placer les sommets** : `Vector3(x, hauteur, z)`.
3. **Calculer les normales par différences centrées.** La normale d'une surface `y = h(x, z)` est proportionnelle à `(−∂h/∂x, 1, −∂h/∂z)`. La dérivée est approchée par la différence entre les voisins :

```gdscript
var hl := heights[j * n + maxi(i - 1, 0)]
var hr := heights[j * n + mini(i + 1, n - 1)]
var hd := heights[maxi(j - 1, 0) * n + i]
var hu := heights[mini(j + 1, n - 1) * n + i]
normals[k] = Vector3(hl - hr, 2.0 * step, hd - hu).normalized()
```

`maxi` et `mini` bornent les indices au bord de la grille. La dérivée vaut `(hr − hl) / (2 × step)`. On multiplie les trois composantes par `2 × step` pour supprimer le dénominateur : la composante verticale devient `2 × step`, et les deux autres deviennent `hl − hr` et `hd − hu`. Seule la direction compte, donc le résultat est normalisé pour obtenir un vecteur de longueur 1.

4. **Construire les triangles.** Chaque cellule carrée est coupée en **deux triangles**. Avec `a` le coin en haut à gauche, `b` son voisin de droite, `c` le voisin du dessous et `d` le coin diagonal :

```gdscript
indices[t] = a; indices[t + 1] = b; indices[t + 2] = c
indices[t + 3] = b; indices[t + 4] = d; indices[t + 5] = c
```

Ce qui donne :

```
a ───── b        triangle 1 : a, b, c
│     / │        triangle 2 : b, d, c
│   /   │
│ /     │
c ───── d
```

**Le sens de l'enroulement.** Godot considère qu'une face est « de face » quand ses sommets se suivent dans le sens **horaire** vu de devant. Ici, vu du ciel, la suite `a → b → c` tourne dans le sens horaire : le terrain est donc visible du dessus, et le culling `cull_back` du shader garde les faces voulues.

> **Note.** Le commentaire du code source le rappelle : « Ordre horaire vu du dessus = face avant chez Godot ». Si tu inverses l'ordre des indices, le terrain devient invisible vu du ciel (essaie !).

**Les UV** (`uvs[k]`) donnent des coordonnées de 0 à 1 sur la surface. Au Jalon 0, aucune texture ne les utilise, mais elles sont prêtes pour les textures futures.

**Assembler le maillage.** On range les tableaux dans `arrays`, puis :

```gdscript
var mesh := ArrayMesh.new()
mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
```

Un `ArrayMesh` peut contenir plusieurs « surfaces » (une par matériau). Ici il n'y en a qu'une.

### 🛠️ Pratique

1. Dans `game/scenes/boot/main.gd`, repère `terrain.build_mesh()`.
2. Lance le jeu et observe le dôme central et le lac. Appuie sur **V** puis ralentis la caméra en zoomant.
3. Ouvre `game/src/world/terrain_generator.gd` et repère `var resolution: int = 256`. Calcule le nombre de triangles : 256 × 256 cellules × 2 triangles = 131 072 triangles pour le terrain.

### ✏️ Exercice

**Change la graine du terrain.**

1. Dans `game/src/world/terrain_generator.gd`, remplace `var seed: int = 1337` par `var seed: int = 2024`.
2. Lance le jeu : le relief change complètement, et la forêt aussi (elle utilise `seed + 7`).
3. Lance `tools/run_tests.sh`. Surprise : le test « sommet central crédible » donne toujours **2480 m**, quelle que soit la graine. Pourquoi ? Le bruit simplex vaut exactement 0 à l'origine (0, 0), donc le bruit « ridged » y vaut toujours 1 (une crête) et le bruit de détail 0 : `height_at(0, 0)` = 380 + 2100 × 1 = 2480 m. Le sommet central est donc garanti ; seul le relief autour change.
4. Remets 1337 pour revenir au relief de référence.

---

## g. Le shader de terrain

### 🧠 Explication

Un **shader** est un petit programme qui s'exécute sur la carte graphique. Il existe deux étapes principales :

- le **vertex shader** (`vertex()`) : il s'exécute pour chaque **sommet** et peut modifier sa position ou ses normales ;
- le **fragment shader** (`fragment()`) : il s'exécute pour chaque **pixel** et décide de sa couleur.

Les deux étapes communiquent par des **varyings** : des variables déclarées en dehors des fonctions. Le vertex shader les écrit ; Godot les interpole entre les sommets ; le fragment shader les lit. Dans `game/shaders/terrain.gdshader` :

```glsl
varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
```

`VERTEX` et `NORMAL` sont les données du sommet, dans l'espace du modèle. `MODEL_MATRIX` les transforme en coordonnées du monde. Le `1.0` (point) et le `0.0` (direction) indiquent si la translation s'applique ou non.

**Le choix de couleur.** Dans `fragment()` :

```glsl
void fragment() {
	float h = world_pos.y;
	float slope = 1.0 - world_normal.y; // 0 = plat, 1 = vertical
	float n = vnoise(world_pos.xz * 0.02) * 0.6 + vnoise(world_pos.xz * 0.15) * 0.4;

	vec3 c = mix(valley_green, alpine_green, smoothstep(700.0, 1500.0, h + n * 150.0));
	c *= 0.85 + 0.3 * n;
	c = mix(c, rock * (0.8 + 0.4 * n), smoothstep(0.28, 0.42, slope + n * 0.08));
	float snow_amt = smoothstep(snow_line - 120.0, snow_line + 120.0, h + n * 200.0)
			* (1.0 - smoothstep(0.38, 0.55, slope));
	c = mix(c, snow, snow_amt);

	ALBEDO = c;
	ROUGHNESS = 0.95;
}
```

Lecture couche par couche :

1. **`slope`** : la normale verticale (`world_normal.y`) vaut 1 sur un plat et 0 sur une paroi verticale. `1 − y` donne donc 0 pour le plat et 1 pour la verticale.
2. **`mix(a, b, t)`** : mélange linéaire, `a` quand `t = 0`, `b` quand `t = 1`.
3. **`smoothstep(bord1, bord2, x)`** : renvoie 0 sous `bord1`, 1 au-dessus de `bord2`, et une courbe douce (en « S ») entre les deux. C'est ce qui évite une frontière trop nette entre prairie et alpage.
4. **Le bruit de valeur** `vnoise` : une valeur aléatoire par nœud d'une grille, interpolée en douceur entre les nœuds (`u = f²(3 − 2f)`). Il casse l'uniformité sans charger de texture.

La couleur passe donc successivement de la **prairie** (`valley_green`) à l'**alpage** (`alpine_green`) selon l'altitude, puis à la **roche** dans les pentes raides, et enfin à la **neige** au-dessus de `snow_line` (2050 m), sauf sur les parois trop verticales.

Les `uniform` (`valley_green`, `snow_line`, etc.) sont des paramètres réglables depuis le code (`ShaderMaterial.set_shader_parameter`). Ici, ils gardent leurs valeurs par défaut déclarées dans le shader.

### 🛠️ Pratique

1. Ouvre `game/shaders/terrain.gdshader` dans l'éditeur (double-clic dans le système de fichiers).
2. Repère `source_color` dans les déclarations `uniform` : c'est un indice qui convertit la couleur de l'espace sRGB vers l'espace linéaire, ce qui donne des couleurs plus justes.
3. Lance le jeu et repère la neige sur les sommets.

### ✏️ Exercice

**Fais descendre la neige.**

1. Dans `game/shaders/terrain.gdshader`, change `uniform float snow_line = 2050.0;` en `uniform float snow_line = 1600.0;`.
2. Lance le jeu : la neige doit descendre sur les crêtes. Vérifie qu'elle ne couvre pas les parois raides (le facteur `1.0 - smoothstep(0.38, 0.55, slope)` la retire).
3. Remets `2050.0`.

---

## h. La forêt en MultiMesh

### 🧠 Explication

**Le coût d'un dessin.** Chaque fois que le processeur demande à la carte graphique de dessiner un objet, il y a un coût (un **draw call**). Six mille arbres en six mille nœuds `MeshInstance3D` feraient six mille appels : le navigateur ramerait. Un **MultiMesh** contient **un seul maillage** et une liste de **transformations** (position, rotation, taille). La carte graphique dessine toutes les instances en **un seul appel**.

**Placement à graine fixe.** Dans `game/src/world/terrain_generator.gd` :

```gdscript
func forest_transforms(count: int) -> Array[Transform3D]:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed + 7
	var out: Array[Transform3D] = []
	var half := size_m * 0.5 * 0.95
	var tries := 0
	while out.size() < count and tries < count * 8:
		tries += 1
		var x := rng.randf_range(-half, half)
		var z := rng.randf_range(-half, half)
		var h := height_at(x, z)
		if h < 420.0 or h > 1500.0:
			continue
		var slope := absf(height_at(x + 10.0, z) - h) + absf(height_at(x, z + 10.0) - h)
		if slope > 9.0:
			continue
		# Densité modulée par un bruit : clairières et lisières naturelles.
		if _detail.get_noise_2d(x * 0.5, z * 0.5) < -0.05:
			continue
		var s := rng.randf_range(0.8, 1.5)
		var basis := Basis(Vector3.UP, rng.randf() * TAU).scaled(Vector3(s, s * rng.randf_range(0.9, 1.3), s))
		out.append(Transform3D(basis, Vector3(x, h - 0.5, z)))
	return out
```

Cette technique s'appelle le **rejet** (*rejection sampling*) : on tire un point au hasard, on le garde s'il respecte les règles (altitude entre 420 et 1500 m, pente faible, pas de clairière), sinon on en tire un autre. `tries < count * 8` borne le nombre d'essais : si la carte est trop contraignante, on s'arrête plutôt que de boucler indéfiniment. Le résultat peut donc contenir **moins** d'arbres que demandé.

Le test de pente compare l'altitude en un point à celle à 10 m de distance sur x et sur z. La somme des deux écarts est une bonne approximation de la pente locale.

**Mise en place dans la scène.** Dans `game/scenes/boot/main.gd` :

```gdscript
var transforms := terrain.forest_transforms(6000)
var mm := MultiMesh.new()
mm.transform_format = MultiMesh.TRANSFORM_3D
mm.mesh = cone
mm.instance_count = transforms.size()
for i in transforms.size():
	var t := transforms[i]
	t.origin.y += 8.0
	mm.set_instance_transform(i, t)
var mmi := MultiMeshInstance3D.new()
mmi.name = "Forest"
mmi.multimesh = mm
mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
add_child(mmi)
```

Le cône est un `CylinderMesh` de rayon 0 au sommet et 4 m à la base, haut de 16 m, centré sur son origine. Le `+ 8.0` remonte donc sa base au niveau du sol. Les ombres sont désactivées pour la forêt : elle serait coûteuse à calculer et se verrait peu.

### 🛠️ Pratique

1. Dans `main.gd`, repère `terrain.forest_transforms(6000)` et `mmi.name = "Forest"`.
2. Lance le jeu et observe la forêt sur les versants entre 420 et 1500 m, en dehors du lac.
3. Temporairement, ajoute `print(transforms.size())` juste après la ligne `var transforms := ...`. Lance le jeu et lis le résultat dans la sortie de l'éditeur. Retire la ligne ensuite.

### ✏️ Exercice

**Rends la forêt plus rare sur les pentes.**

1. Dans `terrain_generator.gd`, change `if slope > 9.0:` en `if slope > 4.0:`.
2. Lance le jeu : les arbres ne poussent plus que sur les parties plates. Compte le nombre d'arbres avec la méthode de la partie Pratique.
3. Remets `9.0`.

---

## i. Environnement : ciel, brume, lumière

### 🧠 Explication

Le rendu d'une scène 3D dépend de l'environnement : ce qu'on voit au loin, la couleur du ciel, et la lumière du soleil. Dans `game/scenes/boot/main.gd`, `_build_environment()` construit trois choses.

**1. Un ciel procédural.** `ProceduralSkyMaterial` calcule le ciel à partir de quatre couleurs (haut, horizon, horizon du sol, fond du sol). Aucune image à charger : le ciel est une formule. Le `Sky` le contient, et `Environment.BG_SKY` l'utilise comme fond. L'éclairage ambiant (la lumière « diffuse » qui vient de partout) est aussi tiré du ciel : `ambient_light_source = AMBIENT_SOURCE_SKY`, avec une énergie de `0.25`.

**2. La brume atmosphérique.** Plus un objet est loin, plus il se fond dans la couleur de l'air. C'est un indice de profondeur très puissant, et c'est une technique peu coûteuse :

```gdscript
env.fog_enabled = true
env.fog_light_color = Color(0.62, 0.74, 0.88)
env.fog_density = 0.000035
env.fog_sky_affect = 0.0
```

La densité `0.000035` est **très faible**. Elle a été réduite lors du premier test dans le navigateur : la valeur initiale de `0.00012` délavait l'image. Le relief lointain perdait son contraste et se fondait dans la brume. Cet exemple est un cas typique : une valeur qui semble correcte sur le papier doit être **vérifiée à l'écran**. `fog_sky_affect = 0.0` garde le ciel net.

L'éclairage ambiant a aussi été baissé : l'image était « délavée » et la lumière diffuse trop forte écrasait les contrastes entre faces ensoleillées et faces à l'ombre. La valeur actuelle est `ambient_light_energy = 0.25`.

**3. Tonemapping et soleil.** Le **tonemapping** convertit la lumière calculée (qui peut dépasser 1, c'est-à-dire « trop blanc ») vers l'écran. Godot propose ACES, une courbe de référence qui préserve les couleurs saturées :

```gdscript
env.tonemap_mode = Environment.TONE_MAPPER_ACES
env.tonemap_exposure = 0.9
```

Le soleil est une `DirectionalLight3D` : une lumière « à l'infini », parallèle, comme le soleil réel.

```gdscript
sun.rotation_degrees = Vector3(-38.0, -35.0, 0.0)
sun.light_energy = 1.15
sun.shadow_enabled = true
sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
sun.directional_shadow_max_distance = 2000.0
```

L'angle de `-38°` donne un soleil assez haut. `SHADOW_PARALLEL_2_SPLITS` découpe les ombres en **deux cascades** : une carte très nette près de la caméra, une carte plus grossière au loin. `directional_shadow_max_distance` limite les ombres à 2 km de la caméra : au-delà, elles coûteraient trop cher et ne se verraient pas. La taille de la carte d'ombre (2048 px) se règle dans `project.godot`, section `[rendering]`.

**Le lac.** Un plan de 60 km de côté, placé à 300 m d'altitude, couvre tout l'horizon. Comme la brume rend le bord lointain invisible, le massif semble être une île. La couleur est sombre et la rugosité faible (`roughness = 0.25`) pour évoquer une eau calme.

### 🛠️ Pratique

1. Ouvre `main.gd` et repère `_build_environment()`.
2. Lance le jeu et regarde le fond, puis zoome vers l'horizon : la brume doit adoucir les crêtes lointaines sans les effacer.
3. Lance le jeu depuis Safari et Chrome et compare les couleurs. Note les éventuelles différences à l'écran.

### ✏️ Exercice

**Refais l'erreur, puis corrige-la.**

1. Dans `main.gd`, remets `env.fog_density = 0.00012`.
2. Lance le jeu et observe : le relief lointain devient gris, le contraste baisse.
3. Remets `0.000035`. Explique en deux phrases pourquoi une valeur « correcte sur le papier » ne suffit pas, et pourquoi il faut toujours vérifier à l'écran.

---

## j. HUD et traduction

### 🧠 Explication

**Les textes ne sont jamais écrits en dur.** Dans le code, on n'écrit pas « Altitude » mais `tr("STAT_ALT")`. `tr()` cherche la clé dans les fichiers de traduction, selon la langue active. Ainsi, changer de langue ne demande aucune modification du code (ADR-011).

**Le fichier `game/i18n/strings.csv`** est une table : une ligne par clé, une colonne par langue.

```csv
keys,fr,en,es
TITLE,Ch'Mickair,Ch'Mickair,Ch'Mickair
STAT_ALT,Altitude pilote,Pilot altitude,Altitud piloto
STAT_VARIO,Vario,Vario,Vario
PAUSED,PAUSE,PAUSED,PAUSA
```

Godot importe ce CSV et produit les fichiers `strings.fr.translation`, `strings.en.translation` et `strings.es.translation`. Ces fichiers sont **compilés** et ignorés par Git : on modifie toujours le CSV. Ajouter une langue, c'est ajouter une colonne (partie Exercice).

**L'autoload `Settings`** (`game/src/core/settings.gd`) gère la langue :

```gdscript
const LOCALES: PackedStringArray = ["fr", "en", "es"]

signal locale_changed(locale: String)

func _ready() -> void:
	var os_lang := OS.get_locale_language()
	set_locale(os_lang if os_lang in LOCALES else "en")

func cycle_locale() -> void:
	var current := TranslationServer.get_locale().substr(0, 2)
	var i := LOCALES.find(current)
	set_locale(LOCALES[(i + 1) % LOCALES.size()])
```

- Au démarrage, la langue vient du navigateur (`OS.get_locale_language()` sur le Web). Si elle n'est pas dans `LOCALES`, on prend l'anglais.
- `cycle_locale()` passe à la langue suivante. L'opérateur `%` (modulo) fait revenir à la première langue après la dernière.
- Le signal `locale_changed` prévient les interfaces. Le HUD y est abonné :

```gdscript
Settings.locale_changed.connect(func(_l: String) -> void: _refresh_text())
```

Les textes sont donc recalculés à chaque changement, sans relancer le jeu.

**Les diagnostics** du HUD (`game/src/ui/debug_hud.gd`) combinent du texte traduit et des valeurs changeantes avec l'opérateur `%` :

```gdscript
_stats.text = "%s : %d   |   %s : %s   |   ..." % [
	tr("STAT_FPS"), Engine.get_frames_per_second(),
	...
]
```

### 🛠️ Pratique

1. Lance le jeu et appuie sur **L** : le texte passe du français à l'anglais, puis à l'espagnol, puis revient au français.
2. Ouvre `game/i18n/strings.csv` dans un éditeur de texte (ou un tableur). Repère la clé `HELP` : sa valeur contient des virgules, donc elle est entourée de guillemets `"`.
3. Modifie la valeur française de `TITLE` (par exemple, ajoute « v0 »), puis reviens dans Godot : l'éditeur réimporte le CSV. Lance le jeu, vérifie, puis annule.

### ✏️ Exercice

**Ajoute une 4e langue : l'allemand.**

1. Dans `game/i18n/strings.csv`, ajoute une colonne `de` : l'en-tête devient `keys,fr,en,es,de`, et chaque ligne reçoit une valeur allemande en dernière position. Pour commencer, traduis seulement quelques clés, par exemple `PAUSED,PAUSE,PAUSED,PAUSA,PAUSIERT`. Une clé sans valeur allemande retombe sur la langue de secours, définie par `locale/fallback` dans `project.godot` (l'anglais).
2. Dans `game/src/core/settings.gd`, ajoute `"de"` à `LOCALES` : `["fr", "en", "es", "de"]`.
3. Réimporte le projet dans l'éditeur (ouvre-le, Godot régénère les `.translation`). Vérifie que `project.godot` contient bien la liste des traductions : si `strings.de.translation` n'y figure pas, ajoute-le à `locale/translations`.
4. Lance le jeu et appuie sur **L** : la quatrième langue doit apparaître. Si la langue du navigateur est l'allemand, le jeu démarre désormais en allemand, car `Settings._ready()` accepte toute langue présente dans `LOCALES`.

Question : pourquoi n'a-t-il pas fallu modifier `debug_hud.gd` ? (Indice : que fait `tr()` avec la langue active, et que fait `cycle_locale()` ?)

---

## k. Tests automatiques sans fenêtre

### 🧠 Explication

Un test automatique vérifie une règle **sans** intervention humaine. Ici, les règles à ne jamais casser sont dans `game/tests/test_runner.gd`.

**Un script qui n'est pas une scène.** La plupart des scripts Godot étendent `Node`. Le test étend `SceneTree` : c'est la racine de l'exécution, ce qui permet d'écrire un programme qui se lance et se termine sans fenêtre.

```gdscript
extends SceneTree

func _initialize() -> void:
	test_fixed_step_independent_of_framerate()
	test_spiral_of_death_guard()
	test_pilot_determinism()
	test_terrain_determinism()
	test_bank_into_turn()
	print("\n%d test(s), %d échec(s)" % [_count, _failures])
	quit(1 if _failures > 0 else 0)
```

- `_initialize()` est appelée au démarrage du script ;
- `quit(code)` ferme Godot et renvoie le code de sortie : `0` pour succès, `1` pour échec. C'est ce code que lit un script d'intégration continue.

**La fonction `check`** compte les vérifications :

```gdscript
func check(cond: bool, name: String) -> void:
	_count += 1
	if cond:
		print("  OK   ", name)
	else:
		_failures += 1
		printerr("  FAIL ", name)
```

`print` écrit sur la sortie standard ; `printerr` écrit sur la sortie d'erreur. Dans le Terminal, les deux apparaissent, mais un échec se repère à `FAIL`.

**Les cinq tests**, qui contiennent huit vérifications :

| Fonction | Ce qu'elle vérifie |
|---|---|
| `test_fixed_step_independent_of_framerate` | 10 s simulées donnent 1200 ticks à 30, 60, 144 et 47,3 IPS, et un état identique |
| `test_spiral_of_death_guard` | un delta énorme ne produit jamais plus de 12 ticks |
| `test_pilot_determinism` | deux pilotes identiques après 50 000 pas ont le même état |
| `test_terrain_determinism` | même graine, mêmes altitudes ; sommet central entre 1500 et 3500 m |
| `test_bank_into_turn` | la voile reste inclinée vers le centre sur tout le cercle ; inclinaison physique entre 8° et 12° (≈ 9,6° attendus) |

Le test du pas fixe utilise `SimClockScript.new()` et non l'autoload `SimClock` : un test doit créer ses propres objets, pour ne pas dépendre de l'état du jeu.

**Lire la sortie.** Exemple de sortie réussie :

```
  OK    10 s simulées = 1200 ticks quel que soit le FPS [...]
  OK    même nombre de ticks → état identique bit-à-bit
  OK    garde-fou : max 12 ticks par frame (obtenu 12)
  OK    pilote : 50 000 pas → états identiques
  OK    terrain : même graine → mêmes altitudes
  OK    terrain : sommet central crédible (... m)
  OK    voile inclinée vers l'intérieur du virage sur tout le cercle
  OK    inclinaison physique V=10 m/s, R=60 m ≈ 10° (obtenu 9.6°)

8 test(s), 0 échec(s)
```

Un échec affiche `FAIL` suivi du nom de la vérification. Le nom donne le contexte : il dit *ce qui était attendu*.

> **Note.** Tous les tests sont regroupés dans `game/tests/test_runner.gd` ; pour en ajouter un, crée une fonction `test_...()` et appelle-la dans `_initialize()`.

### 🛠️ Pratique

1. Lance `tools/run_tests.sh`. Compte les lignes `OK` et vérifie qu'il y en a huit.
2. Vérifie le code de sortie : `tools/run_tests.sh; echo "code: $?"` doit afficher `code: 0`.
3. Lis la commande exacte dans `tools/run_tests.sh` : elle utilise `--headless` (pas de fenêtre) et `--script res://tests/test_runner.gd`.

### ✏️ Exercice

**Ajoute un test.**

1. Dans `test_runner.gd`, écris une fonction :

```gdscript
func test_tick_rate_constant() -> void:
	check(is_equal_approx(SimClockScript.DT, 1.0 / 120.0), "horloge : DT vaut 1/120 s")
```

2. Ajoute l'appel `test_tick_rate_constant()` dans `_initialize()`, avant la ligne `print`.
3. Relance `tools/run_tests.sh` : la sortie doit afficher `9 test(s), 0 échec(s)`.
4. Bonus : fais échouer volontairement le test (change `120.0` en `60.0`), vérifie que `FAIL` apparaît et que le code de sortie est `1`, puis annule.

---

## l. Export Web

### 🧠 Explication

**Le préréglage d'export.** Le fichier `game/export_presets.cfg` décrit comment fabriquer le build Web. Il est écrit par l'éditeur (**Projet → Exporter**), mais il est versionné : tout le monde exporte de la même façon. Extrait :

```ini
[preset.0]

name="Web"
platform="Web"
runnable=true
export_filter="all_resources"
exclude_filter="tests/*"
export_path="../build/web/index.html"
```

- `exclude_filter="tests/*"` : les tests ne sont pas embarqués dans le jeu final.
- `export_path="../build/web/index.html"` : le chemin est **relatif au dossier `game/`**, donc le build atterrit dans `build/web/` à la racine du dépôt.

**Pas de threads** (ADR-003) :

```ini
[preset.0.options]

variant/thread_support=false
```

Les threads (fils d'exécution) du navigateur (Web Workers) exigent des en-têtes HTTP spéciaux, COOP et COEP. Beaucoup d'hébergeurs gratuits ne les permettent pas, et Safari/iOS les gèrent mal. Sans threads, le jeu se lance **partout**, depuis n'importe quel hébergement statique. Le prix : tout tourne sur un seul cœur. C'est pour cela que la simulation doit rester légère (ADR-009).

**Les en-têtes COOP/COEP** sont tout de même envoyés par `tools/serve_web.py`, « prêts si on active les threads un jour ». Ils ne sont pas nécessaires aujourd'hui.

**Le format du build.** L'export produit :

| Fichier | Rôle | Taille (Jalon 0) |
|---|---|---|
| `index.html` | page qui charge le moteur | ~5 Ko |
| `index.js` | colle JavaScript de Godot | ~280 Ko |
| `index.wasm` | le moteur Godot compilé en WebAssembly | ~39 Mo |
| `index.pck` | le projet : scripts, scènes, shader, traductions | ~33 Ko |
| `index.*.worklet.js`, icônes | audio et icônes | quelques Ko |

**WebAssembly (wasm)** est un format binaire que les navigateurs exécutent à une vitesse proche du natif. Godot entier y est compilé : c'est pourquoi le `.wasm` pèse 39 Mo. Le total est d'environ **38 Mo** (ADR-009), et environ **10 Mo** compressés côté serveur. Les hébergeurs compressent ces fichiers (gzip ou brotli) : l'ordre de grandeur de 10 Mo compressés (ADR-009) est celui qu'on observe chez eux. Le serveur local `tools/serve_web.py`, lui, ne compresse pas.

**Pourquoi un serveur et pas `file://` ?** Le navigateur refuse de charger le `.wasm` et le `.pck` depuis un fichier local, par sécurité. Un serveur HTTP est donc indispensable, même pour un test local.

### 🛠️ Pratique

1. Lance `tools/export_web.sh`. Le script affiche la taille finale du dossier.
2. Liste les fichiers :

```bash
ls -lh build/web/
```

Tu dois retrouver le tableau ci-dessus.

3. Lance `python3 tools/serve_web.py` et ouvre http://localhost:8060.

### ✏️ Exercice

**Vérifie que les tests ne sont pas exportés.**

1. Lance `tools/export_web.sh`.
2. Cherche le nom du fichier de test dans le paquet :

```bash
grep -c "test_runner" build/web/index.pck
```

Le résultat attendu est `0`, car le filtre `tests/*` exclut le dossier. Si tu obtiens autre chose, lis `export_presets.cfg` et explique pourquoi.

3. Compare avec le mode debug : `tools/export_web.sh debug`. Note la taille de `index.wasm` dans les deux cas (la version debug est plus grosse) et explique la différence.

---

## m. Qualité adaptative (retour client : 30 IPS)

### 🧠 Explication

**Le fill-rate.** Le *fill-rate* (débit de remplissage) est le nombre de pixels que le GPU peut colorier par seconde. Le navigateur rend la scène à la résolution physique de l'écran, et non à la taille que la page annonce. Un écran Retina a deux fois plus de pixels par côté, donc **quatre fois plus** à surface égale. En plein écran, le MacBook affiche 3456 × 2234, soit environ **7,7 millions de pixels**, contre environ 3,1 M dans nos tests. Le GPU doit alors colorier plus de pixels que sa cadence ne le permet : le goulot d'étranglement est là, et la simulation n'y est pour rien.

**Pourquoi 30 IPS et pas 50 ?** Le navigateur présente les images en se calant sur la synchronisation verticale de l'écran (vsync activée, `window/vsync/vsync_mode=1` dans `project.godot`). Sur un écran à 60 Hz, une image qui prend 16,6 ms est présentée à temps. Une image qui prend 17 ms rate la synchro et attend la suivante : elle n'arrive qu'à 33 ms. Les cadences stables sont donc 60, 30, 20 et 15 IPS (60 divisé par 1, 2, 3 et 4). Il n'existe pas de palier à 50 : un léger retard coûte la moitié de la fréquence.

**Les paliers.** Le fichier `game/src/core/quality.gd` définit sept niveaux, du plus beau au plus léger. `scale` est la fraction de la résolution d'affichage utilisée pour la 3D : le HUD, lui, reste à pleine résolution. Au niveau le plus bas, la 3D compte quatre fois moins de pixels (0,5 × 0,5).

```gdscript
const LEVELS: Array[Dictionary] = [
	{"scale": 1.0, "msaa": Viewport.MSAA_2X},
	{"scale": 1.0, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.85, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.75, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.67, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.58, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.5, "msaa": Viewport.MSAA_DISABLED},
]
```

**L'algorithme `_adapt()`.** Une fois par seconde, `_process` calcule les IPS mesurés (après 2 s de chargement). En mode `AUTO`, c'est `_adapt()` qui décide :

```gdscript
func _adapt() -> void:
	if measured_fps < TARGET_FPS * 0.9:
		if _last_was_raise:
			_best_allowed = level + 1  # le cran du dessus était trop lourd
		var drop := 2 if measured_fps < TARGET_FPS * 0.6 else 1
		_last_was_raise = false
		_good_seconds = 0
		_apply(mini(level + drop, LEVELS.size() - 1))
	elif measured_fps >= TARGET_FPS * 0.97:
		_good_seconds += 1
		_last_was_raise = false
		if _good_seconds >= 4 and level > _best_allowed:
			_good_seconds = 0
			_last_was_raise = true
			_apply(level - 1)
```

- sous **54 IPS** (0,9 × 60), on baisse d'un cran ; sous **36 IPS** (0,6 × 60), de deux crans ;
- à partir de **58,2 IPS** (0,97 × 60), on compte les secondes « bonnes » ; après **4 secondes** d'affilée, on remonte d'un cran (`level - 1`) ;
- entre les deux, rien ne change : cette zone de confort évite les allers-retours.

**Le palier interdit.** Si l'on vient de remonter d'un cran et que les IPS retombent à la mesure suivante, le cran qui vient d'échouer est mémorisé dans `_best_allowed` : on ne remonte plus jusqu'à lui. Sans cette règle, le jeu oscillerait sans fin entre deux niveaux. La touche G remet ce plafond à zéro.

**Le démarrage.** Dans `_ready()`, `DisplayServer.screen_get_scale()` donne le facteur d'échelle de l'écran (en général 2 sur un Retina). À partir de 1,5, le jeu démarre au niveau 3 (75 %) ; sinon au niveau 1 (100 %, sans MSAA).

**La touche G.** `main.gd` appelle `Quality.cycle_mode()` quand l'action `quality_cycle` est pressée. Le cycle est : auto → haute (niveau 0) → moyenne (niveau 3) → basse (niveau 6) → auto.

**Le diagnostic navigateur.** Sur le Web, chaque seconde, `quality.gd` écrit via `JavaScriptBridge.eval` dans l'attribut `data-chmickair` du `<body>` une chaîne du type `fps=… level=… scale=… mode=…`. `mode` est la valeur de l'énumération : 0 = auto, 1 = haute, 2 = moyenne, 3 = basse. On la lit dans la console avec `document.body.dataset.chmickair`.

### 🛠️ Pratique

1. Lance `tools/export_web.sh`, puis `python3 tools/serve_web.py`, et ouvre http://localhost:8060.
2. Ouvre la console de Chrome (**⌥⌘J** sur Mac).
3. Tape `document.body.dataset.chmickair` et appuie sur Entrée. La valeur se met à jour chaque seconde.
4. Ouvre `game/src/core/quality.gd` et repère `LEVELS` et `_adapt()`. Le fichier est un autoload : son nom `Quality` est déclaré dans `project.godot`.

### ✏️ Exercice

**Compare la qualité automatique et la qualité basse.**

1. Lance le jeu dans le navigateur, ouvre la console et tape `document.body.dataset.chmickair`. Note `level` et `scale`.
2. Appuie trois fois sur **G** (auto → haute → moyenne → basse). Dans la seconde qui suit, la console doit afficher `level=6 scale=0.50 mode=3`.
3. Compare la netteté du relief lointain et celle du HUD. Le HUD doit rester net : seule la 3D est réduite. Explique pourquoi en une phrase.
4. Appuie une quatrième fois sur **G** pour revenir à **auto**. Le niveau remonte tout seul si les IPS le permettent, après quelques secondes.

---

---

## ✅ Récapitulatif

À la fin du Jalon 0, tu sais :

- organiser un dépôt Git avec le projet Godot dans `game/` et ce qui doit être ignoré ;
- configurer un projet Godot : renderer Compatibility, autoloads, actions d'entrée, traductions ;
- faire une **simulation à pas fixe** (120 Hz) avec un accumulateur et une interpolation d'affichage ;
- séparer une **simulation pure** de son **affichage**, et expliquer pourquoi ;
- calculer l'**inclinaison d'un virage** (tan(φ) = V²/(g·R)) et vérifier son sens par un test ;
- garantir le **déterminisme** : pas de delta dans la simulation, aléatoire à graine ;
- générer un **terrain procédural** avec `FastNoiseLite`, construire un `ArrayMesh` avec normales et triangles ;
- écrire un **shader** qui colore selon l'altitude et la pente ;
- afficher **6000 arbres en un seul appel** avec un MultiMesh ;
- régler un **environnement** (ciel, brume, tonemapping, soleil) et vérifier le rendu à l'écran ;
- traduire l'interface avec `tr()` et un CSV ;
- écrire et lancer des **tests sans fenêtre** ;
- exporter pour le **navigateur** sans threads, et servir le build en local.
- garder une cadence stable sur écran Retina grâce à une **qualité adaptative** (résolution 3D, fill-rate).

**Les décisions prises** sont consignées dans [decisions-techniques.md](decisions-techniques.md) (ADR-001 à ADR-012). Si tu changes une décision, ajoute une nouvelle ADR qui remplace l'ancienne : on n'efface jamais une décision.

## ➡️ Prochain jalon

**Jalon 1 — Monde & rando.** On passe de la vallée de démonstration à une **vraie région de 24 × 24 km**, en tuiles streamées avec LOD (ADR-006). Le joueur marchera à pied, suivra des sentiers balisés, pourra se fatiguer selon la pente et le poids du sac, et trouvera des décollages sur une carte. Le module `terrain_generator.gd` sera remplacé par un système de tuiles, alimenté par des hauteurs réelles (Copernicus GLO-30) pour les sites réels, et par le bruit procédural pour les sites fictifs.

**Critère de validation client** (cahier des charges, partie D) : marcher d'un point A à un point B.
