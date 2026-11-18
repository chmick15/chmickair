# Hito 4 — Hike & Fly completo

> **Objetivo del hito.** Hasta el Hito 3, andar y volar son dos modos separados: se camina por un mundo y se vuela por otro, y nada los une. Aquí la partida se convierte en un **bucle**: caminar hasta un despegue, equiparse, volar en el aire que acabamos de modelar, aterrizar y volver a pie. Para ello hacen falta una **mochila** (inventario), **objetos** repartidos por el mundo, **personajes** que dan misiones y venden material, un **teleférico** que se desbloquea y un **guardado** de la progresión. El modelo de vuelo y el modelo de viento no cambian: se añade todo lo que los rodea.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el «por qué» y el «cómo», con los conceptos y el código.
> - 🛠️ **Práctica**: lo que escribes en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado verificable.
>
> Los fragmentos de código vienen del repositorio, con la ruta del archivo. Las tabulaciones se conservan cuando es posible. Cuando un fragmento está acortado, se indica con `…`.

**Requisitos previos:** haber seguido [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md). `tools/run_tests.sh` debe terminar con una línea `N test(s), 0 échec(s)`. El registro indica **104** para este hito; la parte n explica cómo contar las verificaciones.

**Mapa del repositorio (actualizado en el Hito 4):**

```
chmickair/                             (Documents/Chmickair)
├── docs/                              cursos FR + ES, ADR, pliego de condiciones, CHANGELOG
└── game/                              EL proyecto Godot (res://)
    ├── scenes/game/game.gd            director de orquesta: objetos, PNJ, teleférico, guardado
    ├── shaders/
    │   ├── pickup.gdshader            NUEVO: objetos que giran, flotan y brillan
    │   └── grass.gdshader             NUEVO: matas de hierba que ondulan
    ├── src/
    │   ├── sim/items/                 SIMULACIÓN DE LOS OBJETOS
    │   │   ├── item_catalog.gd        el catálogo: familias, pesos, precios, efectos
    │   │   ├── inventory.gd           la mochila, la carga, el uso, el guardado
    │   │   └── world_items.gd         colocación determinista, recogida, reaparición
    │   ├── sim/npc/npcs.gd            Lucie, Marcel, Anna: opciones, acciones, mensajes
    │   ├── sim/cable_car.gd           teleférico: pilones, trayecto, velocidad
    │   ├── sim/walker.gd              material (nieve, crampones), carga, fatiga
    │   ├── world/items_view.gd        tres MultiMesh (monedas, utilitarios, colección)
    │   ├── world/npc_view.gd          los personajes y sus refugios
    │   ├── world/cable_car_view.gd    estaciones, pilones, cable, cabina
    │   ├── world/ground_detail.gd     hierba y piedras alrededor de la cámara
    │   └── ui/                        inventory_screen.gd (I), dialog_box.gd (E),
    │                                  main_menu.gd (pestañas), hike_hud.gd (aviso, monedas),
    │                                  map_screen.gd (marcadores), weather_bulletin.gd (compose)
    ├── tests/test_hikefly.gd          31 verificaciones del Hito 4, con el Hike & Fly automático
    └── i18n/strings.csv               claves ITEM_, NPC_, INV_, PROMPT_, TOAST_…
```

---

## a. El Hike & Fly y el bucle de juego

### 🧠 Explicación

El **Hike & Fly** es una disciplina que combina dos deportes: se sube a pie hasta un despegue, se extiende la vela, se vuela, después se aterriza y se baja a pie o en un medio de transporte por cable. El juego reproduce este bucle, y cada etapa es un **estado** de la partida.

```
 ANDAR ──E (despegue)──► VUELO ──aterrizaje──► ANDAR
   ▲                       │                      │
   │                       │ (caída / sobrepasado)│
   │                       ▼                      │
   └──── regreso a pie ◄── FIN DEL VUELO ◄────────┘
 ANDAR ──E (cabina)──► TELEFÉRICO ──llegada──► ANDAR
```

El juego no tiene un «gestor de estados» aparte: la escena `game.gd` guarda una variable `flying` (vuelo en curso) y otra `riding` (en la cabina). Cada tick de simulación y cada imagen miran esas dos banderas, en este orden. Esta es la función que lanza la simulación en cada tick, con los tres estados:

```gdscript
func _on_tick(_tick: int, dt: float) -> void:
	weather.step(dt)
	game_time += dt
	if riding:
		if cable.step(dt):
			_end_ride()
		return
	if flying:
		pg_view.before_tick()
		paraglider.step(dt)
		pg_view.after_tick()
		_handle_flight_event()
		return
	hiker.before_tick()
	walker.step(dt)
```

Tres reglas sostienen el bucle:

1. **Una sola simulación a la vez.** Cuando se vuela, el excursionista no se mueve: su posición se copia del piloto (`_process_flight`). En la cabina, es la cabina quien da la posición.
2. **El tiempo de juego es común.** `game_time` avanza en cada tick, andando o volando. Sirve para que reaparezcan los objetos utilitarios (parte e). Se detiene cuando el menú está abierto, porque `SimClock` está en pausa.
3. **Las transiciones son funciones de efecto único.** `_start_launch()` pasa al vuelo, `_end_flight()` vuelve a andar, `_start_ride()` y `_end_ride()` gestionan la cabina. Cada una ajusta la cámara, la visibilidad de los instrumentos y la posición del jugador.

El Hike & Fly completo no es solo una serie de funciones. El **criterio de validación** del hito es del cliente: «hacer un Hike & Fly completo». El mismo bucle lo prueba la máquina (parte n): caminar desde el pueblo de Saint-Aile hasta el despegue de los Alpages, inflar, volar con un piloto automático, aterrizar y volver a pie.

### 🛠️ Práctica

1. Localiza las tres transiciones en `game/scenes/game/game.gd`: `grep -n "flying = true\|flying = false\|riding = true\|riding = false" game/scenes/game/game.gd`. Debes ver cuatro líneas, en `_start_launch`, `_end_flight`, `_start_ride` y `_end_ride`.
2. Ejecuta la prueba de extremo a extremo: `tools/run_tests.sh`. La última verificación del Hito 4 se llama «retorno a pie al pueblo — bucle cerrado».

### ✏️ Ejercicio

¿Se excluyen mutuamente los estados `flying` y `riding`? Lee `_interact()` y `_unhandled_input()`: el teleférico solo se toma a pie, y las teclas de movimiento se bloquean en la cabina (`elif riding: return`). Respuesta esperada: sí, un solo estado está activo a la vez, así que el orden de las pruebas en `_on_tick` no cambia el comportamiento actual. Retén de todos modos la regla: tener un solo estado activo evita que dos simulaciones avancen a la vez.

---

## b. El catálogo de objetos: datos en lugar de clases

### 🧠 Explicación

El juego contiene una veintena de objetos: cantimploras, monedas, recuerdos, material. La tentación sería escribir una clase `Cantimplora`, una clase `Moneda`, etc. El proyecto elige otra cosa: **un único diccionario de datos** que describe cada objeto. Este es su inicio:

```gdscript
## id → {kind, weight (kg), color, + effet}
const ITEMS := {
	# --- Utilitaires (réapparaissent ~15 min après avoir été pris) ---
	"water": {"kind": Kind.UTILITY, "weight": 0.8, "color": Color(0.3, 0.6, 1.0), "energy": 0.4},
	"bar": {"kind": Kind.UTILITY, "weight": 0.1, "color": Color(0.85, 0.6, 0.25), "energy": 0.2},
	...
	# --- Matériel (boutique, quêtes) ---
	"crampons": {"kind": Kind.GEAR, "weight": 0.5, "color": Color(0.7, 0.7, 0.75), "price": 12},
```

Hay **cuatro familias**, declaradas en `enum Kind`:

| Familia | Comportamiento | Ejemplos |
|---|---|---|
| `UTILITY` | se consume o se usa, **reaparece** 15 min después de haberlo recogido | cantimplora, barrita, cordino, batería |
| `COLLECTION` | **único**: solo puede haber un ejemplar | edelweiss, pluma de águila, cencerro, insignia |
| `COIN` | cuenta las **monedas**, que sirven para comprar | la moneda |
| `GEAR` | **material**: se posee o no, y cambia el comportamiento al andar o volar | zapatillas, crampones, forfait del teleférico |

Los efectos no están en el código que los aplica, sino en el diccionario: `"energy": 0.4` dice «devuelve un 40 % de energía», `"price": 12` dice «cuesta 12 monedas». El código solo **lee** esos campos. Tres funciones de lectura bastan: `kind()`, `weight()` y `color()`. Los textos no se guardan aquí: `name_key()` y `desc_key()` construyen la clave de traducción (`ITEM_CRAMPONS`, `ITEM_CRAMPONS_DESC`) a partir del identificador, y `strings.csv` da el texto en las tres lenguas.

**¿Por qué datos y no clases?**

1. **Añadir un objeto = añadir una línea.** Sin archivo nuevo, sin escena nueva, sin script que registrar.
2. **Los sistemas trabajan con familias, no con tipos.** La mochila, la colocación en el mundo y la pantalla solo necesitan `kind`; no conocen las cantimploras.
3. **Los datos se prueban.** `test_world_items` cuenta los objetos de cada familia, sin instanciar nada.
4. **El juego sigue siendo determinista.** Un diccionario constante no cambia de una ejecución a otra, lo que simplifica el guardado (parte d): solo se guardan identificadores y números.

El material de vuelo básico tiene un peso fijo, `BASE_PACK_KG := 8.5` (vela, arnés, casco), que se cuenta aparte de los objetos.

### 🛠️ Práctica

1. Cuenta los objetos de cada familia: `grep -c '"kind": Kind.UTILITY' game/src/sim/items/item_catalog.gd` debe mostrar **4** (agua, barrita, cordino, batería). Sustituye `UTILITY` por `COLLECTION`: debes leer **12**.
2. Comprueba que un identificador tiene sus traducciones: `grep "^ITEM_CRAMPONS" game/i18n/strings.csv`. Debes ver la clave y su versión descriptiva (`_DESC`).

### ✏️ Ejercicio

Calcula el peso base de la mochila, con los valores de la parte c: 8,5 kg. Añade 5 cantimploras (0,8 kg cada una): ¿cuánto pesa? Respuesta: **12,5 kg**. Compruébalo leyendo `ItemCatalog.ITEMS["water"]["weight"]` en `item_catalog.gd`.

---

## c. El inventario: dos modos, peso, fatiga y consumibles

### 🧠 Explicación

El inventario es la clase `Inventory` (`game/src/sim/items/inventory.gd`). Contiene **la mochila** del piloto, su **progresión** (monedas, material, banderas de misión) y sus reglas. No dibuja nada: la pantalla se encarga de eso (parte n).

**Dos modos**, elegidos en el menú (pestaña Ajustes):

```gdscript
enum Mode { SIMPLE, BACKPACK }

const MAX_PACK_KG := 16.0
```

- **SIMPLE**: se lleva todo, el peso no cuenta. `can_carry()` devuelve siempre `true`.
- **BACKPACK**: la mochila está limitada a 16 kg, material de vuelo incluido. Cada objeto pesa en la mochila, y el peso total hace más pesada la marcha.

El peso se calcula en `pack_kg()`:

```gdscript
func pack_kg() -> float:
	var kg := ItemCatalog.BASE_PACK_KG
	if has_gear("light_harness"):
		kg -= 2.0  # sellette légère réversible : -2 kg
	for id in items:
		kg += ItemCatalog.weight(id) * items[id]
	for id in gear:
		kg += ItemCatalog.weight(id)
	return kg
```

Un detalle: el **arnés ligero** resta 2 kg al peso base. Es un material, pero también un aligeramiento. La mochila puede admitir entonces más objetos.

**Añadir un objeto.** `add()` elige la regla según la familia. Una moneda se suma al contador, un material se marca como poseído, un objeto de colección entra una sola vez, y un utilitario solo entra si la mochila lo permite:

```gdscript
func add(id: String, n: int = 1) -> bool:
	match ItemCatalog.kind(id):
		ItemCatalog.Kind.COIN:
			coins += n
		ItemCatalog.Kind.GEAR:
			gear[id] = true
		ItemCatalog.Kind.COLLECTION:
			if items.has(id):
				return false
			if not can_carry(id):
				return false
			items[id] = 1
		_:
			if not can_carry(id, n):
				return false
			items[id] = count(id) + n
	changed.emit()
	return true
```

Un `false` solo es una negativa: la recogida lo señala (`full:<id>`, «Mochila llena: … se queda aquí»). El objeto permanece en el mundo.

**Consumir.** `use()` solo acepta los objetos que tienen un campo `energy` en el catálogo, y devuelve energía al excursionista, limitada a 1:

```gdscript
func use(id: String, walker: Walker) -> bool:
	var data: Dictionary = ItemCatalog.ITEMS[id]
	if not data.has("energy") or count(id) == 0:
		return false
	remove(id)
	walker.energy = minf(walker.energy + float(data["energy"]), 1.0)
	return true
```

El botón «Usar» de la pantalla de la mochila solo aparece para la cantimplora y la barrita.

**El material modifica la marcha.** `apply_to_walker()` copia los efectos del material en el excursionista. Se llama en cada cambio de inventario y en cada cambio de ajuste:

```gdscript
func apply_to_walker(walker: Walker) -> void:
	walker.allow_snow = has_gear("crampons")
	walker.off_trail_factor = 0.85 if has_gear("boots") else Walker.OFF_TRAIL_FACTOR
	walker.climb_drain_mult = 0.85 if has_gear("poles") else 1.0
	walker.pack_kg = pack_kg() if mode == Mode.BACKPACK else 8.0
```

- los **crampones** permiten la nieve (parte h);
- las **zapatillas** reducen la penalización fuera de sendero de 0,75 a 0,85;
- los **bastones** reducen la fatiga de subida un 15 %;
- el **peso de la mochila** alimenta la fatiga (`_drain()` en `walker.gd`). En modo SIMPLE se usa el valor fijo de 8 kg.

La fatiga en sí se describe en el Hito 1 (parte f); este hito solo le da un peso real.

### 🛠️ Práctica

1. Lee la regla de la cantimplora en `item_catalog.gd`: `grep -n '"energy"' game/src/sim/items/item_catalog.gd`. Deben aparecer dos líneas (agua y barrita).
2. En el juego, pon la mochila en «Limitada a 16 kg» (menú, pestaña Ajustes). Abre la mochila con **I**: el encabezado muestra el peso, por ejemplo `8.5 / 16 kg`.

### ✏️ Ejercicio

En `test_inventory`, la prueba espera **9 cantimploras** antes de que la mochila esté llena. Compruébalo a mano: 8,5 + 9 × 0,8 = 15,7 kg ≤ 16 kg; con 10 cantimploras, 16,5 kg. Cambia `MAX_PACK_KG` de 16,0 a 15,0 y calcula el nuevo número de cantimploras (respuesta: **8**, porque 8,5 + 8 × 0,8 = 14,9). Observa que la prueba fallaría: su valor esperado (9 cantimploras) debe cambiar con el nuevo límite. Vuelve a poner 16,0 después.

---

## d. Guardado JSON en `user://` y guardado automático

### 🧠 Explicación

La progresión debe sobrevivir al cierre del juego. Godot ofrece una carpeta reservada para cada juego, designada por el prefijo **`user://`**. El proyecto escribe allí un archivo JSON:

```gdscript
const SAVE_PATH := "user://progress.json"

func to_dict() -> Dictionary:
	return {"version": 1, "mode": mode, "items": items, "gear": gear, "coins": coins, "flags": flags}

func save(path: String = SAVE_PATH) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(to_dict()))
```

El formato JSON es legible, y sus tipos son simples: números, cadenas, listas y diccionarios. Basta, pues, con convertir el inventario en un diccionario y volcarlo. Un detalle que hay que recordar: **JSON solo conoce un tipo de número**. Al leerlo de nuevo, las cantidades llegan como decimales (`float`). Por eso `from_dict()` las vuelve a convertir:

```gdscript
func from_dict(d: Dictionary) -> void:
	items = d.get("items", {})
	for k in items:
		items[k] = int(items[k])
	gear = d.get("gear", {})
	coins = int(d.get("coins", 0))
	flags = d.get("flags", {})
	changed.emit()
```

**Qué se guarda.** La mochila (`items`), el material (`gear`), las monedas (`coins`) y las banderas (`flags`). Las banderas contienen las misiones (`bell_quest`), las cumbres visitadas (`summit_<id>`), las monedas ya recogidas en los senderos (`taken`) y los despegues secretos descubiertos (`discovered`, que añade `_save()` en `game.gd`).

**Qué no se guarda.** La posición del excursionista: el juego siempre arranca en Saint-Aile. Los ajustes (`Settings`) tampoco se escriben en disco: vuelven a sus valores por defecto en cada arranque. El campo `mode` sí se escribe, pero `from_dict()` no lo vuelve a leer: manda el ajuste (desviación señalada en el informe del hito).

**Cuándo se guarda.** Dos disparadores, ambos en `game.gd`:

```gdscript
inventory.changed.connect(func() -> void:
	inventory.apply_to_walker(walker)
	_save())
```

- en **cada cambio** del inventario (una recogida, una compra, una misión);
- **cada 20 segundos**, desde `_process()`, como red de seguridad.

**¿Dónde está `user://`?** Depende de la plataforma.
- En ejecución nativa o en el editor, en macOS, el archivo está en `~/Library/Application Support/Godot/app_userdata/Ch'Mickair/` (el nombre viene de `config/name` en `project.godot`).
- **En el navegador**, no hay carpeta del sistema. Godot vincula `user://` a un sistema de archivos virtual, almacenado en **IndexedDB**, la base de datos del navegador. Esa base es **propia de cada origen**: cuenta la dirección completa (protocolo, dominio y puerto). `http://localhost:8060` no tiene el mismo guardado que `http://localhost:8061`, ni que el sitio desplegado más adelante. Borrar los datos del sitio en el navegador borra el guardado, y una ventana de navegación privada empieza desde cero.

> La documentación anterior habla de «almacenamiento local». Es la expresión habitual; el mecanismo real es IndexedDB, como se describe arriba.

**Lectura al arrancar.** `_build_hikefly()` llama a `inventory.load_saved()` antes que todo lo demás, y luego vuelve a poner las zonas descubiertas en el diccionario `discovered`. `load_saved()` devuelve `false` si no hay archivo, lo que deja una mochila nueva.

### 🛠️ Práctica

1. Arranca el juego, recoge una moneda y espera 20 segundos (o recoge un objeto, lo que guarda de inmediato). En macOS, mira en la carpeta indicada antes: `ls ~/Library/Application\ Support/Godot/app_userdata/`. Debes ver una carpeta con el nombre del juego, que contiene `progress.json`.
2. Lee el archivo: `cat "$HOME/Library/Application Support/Godot/app_userdata/Ch'Mickair/progress.json"`. Debes ver una línea JSON que empieza por `{"version":1,"mode":0,…`.
3. La prueba `test_inventory` escribe y relee `user://test_progress.json`: aparece en la misma carpeta después de `tools/run_tests.sh`.

### ✏️ Ejercicio

Abre `inventory.gd` y explica la línea `items[k] = int(items[k])`. Respuesta esperada: tras un viaje de ida y vuelta por JSON, `2` vuelve como número decimal (`float`); sin esa línea, las cantidades de la mochila seguirían siendo decimales, y `count()` ya no devolvería un entero. Compruébalo con `print(typeof(JSON.parse_string('{"a": 2}')["a"]))` en un script temporal: la salida es `3` (TYPE_FLOAT). Borra después ese script.

---

## e. Objetos en el mundo: colocación, recogida, reaparición y memoria

### 🧠 Explicación

`WorldItems` (`game/src/sim/items/world_items.gd`) coloca los objetos en la región. **No usa ningún azar sin semilla**: el mismo mundo tiene siempre los mismos objetos, en los mismos lugares. El `RandomNumberGenerator` recibe una semilla fija (7 por defecto).

Hay tres clases de colocación.

**1. Las monedas, a lo largo de los senderos.** Para cada sendero, el código recorre sus puntos y coloca una moneda cada **600 m** (`COIN_SPACING`). La primera se coloca a mitad de intervalo, es decir, a 300 m de la salida. Cada moneda se desplaza de 2,5 a 6 m hacia un lado, de un lado u otro, para no quedar exactamente sobre la traza:

```gdscript
var acc := COIN_SPACING * 0.5
var k := 0
for i in range(1, pts.size()):
	acc += pts[i].distance_to(pts[i - 1])
	if acc >= COIN_SPACING:
		acc = 0.0
		var dir := (pts[i] - pts[i - 1]).normalized()
		var side := Vector2(-dir.y, dir.x) * rng.randf_range(2.5, 6.0) * (1.0 if rng.randf() < 0.5 else -1.0)
		_add("coin:%s:%d" % [t["id"], k], "coin", pts[i] + side, false)
		k += 1
```

**2. Los objetos de colección, en lugares notables.** La tabla `COLLECTION_SPOTS` da para cada objeto un **lugar de referencia** (un identificador de la región, como `dent_brise` o `pic_cumulus`), una distancia y un ángulo:

```gdscript
const COLLECTION_SPOTS := {
	"edelweiss": ["dent_brise", 60.0, 140.0],
	"eagle_feather": ["pic_cumulus", 25.0, 30.0],
	...
	"bell": ["secret_balcon", 70.0, 320.0],
}
```

La posición se calcula con `_around()`. Un ángulo de 0° apunta al norte (−z), 90° al este. Si el punto cae en el lago, la función lo acerca al lugar de referencia, en pequeños pasos, hasta encontrarlo en tierra firme:

```gdscript
func _around(poi_id: String, dist: float, deg: float) -> Vector2:
	var p := region.poi(poi_id)
	var a := deg_to_rad(deg)
	var q := Vector2(p["x"], p["z"]) + Vector2(sin(a), -cos(a)) * dist
	# Jamais dans le lac : on recule vers le lieu de référence si besoin.
	for k in 10:
		if region.hf.height_at(q.x, q.y) > region.lake_level + 1.0:
			break
		q = q.lerp(Vector2(p["x"], p["z"]), 0.3)
	return q
```

La prueba `test_world_items` comprueba después que **ningún** objeto queda por debajo del nivel del lago.

**3. Los utilitarios, cerca de los pueblos y de los despegues.** `UTILITY_SPOTS` sigue la misma lógica: una lista `[id, lugar, distancia, ángulo]`. Estos objetos están marcados como `respawn`: reaparecen.

**Recoger.** `pickup()` mira los objetos a menos de **2,5 m** (`PICKUP_RADIUS`). Comprueba la disponibilidad, intenta añadirlo a la mochila y marca el objeto:

```gdscript
var id: String = s["id"]
if not inv.add(id):
	if not got.has("full:" + id):
		got.append("full:" + id)
	continue
got.append(id)
if s["respawn"]:
	s["taken_at"] = t
elif ItemCatalog.kind(id) == ItemCatalog.Kind.COIN:
	inv.flags.get_or_add("taken", {})[s["key"]] = true
```

**Reaparición.** Un utilitario está disponible cuando `t - taken_at >= RESPAWN_S`, es decir, 900 segundos (15 minutos) de **tiempo de juego**. Ese tiempo está en pausa cuando el menú está abierto. Como `taken_at` vale `-INF` al principio, todos los utilitarios están presentes al arrancar.

**Unicidad de la colección.** Un objeto de colección está disponible mientras la mochila no tenga ninguno: `inv.count(id) == 0`. Una vez recogido, desaparece del mundo para siempre, y `Inventory.add()` rechaza un segundo ejemplar.

**Memoria de las monedas.** Una moneda no reaparece nunca. Su identificador (`coin:<sendero>:<rango>`) se anota en `inv.flags["taken"]`, por lo que se guarda (parte d). Por eso la clave debe ser estable: solo depende del identificador del sendero y del rango, nunca del orden de recogida.

**Más allá de la mochila.** Si la mochila está llena, el objeto se queda en su sitio y el jugador ve «Mochila llena: … se queda aquí».

### 🛠️ Práctica

1. Comprueba el número de objetos: `tools/run_tests.sh` debe mostrar las líneas `monde : N pièces le long des sentiers` (N al menos igual a 25), `monde : 11 objets de collection` y `utilitaire : réapparaît après 15 min`. Los textos de las pruebas están en francés, como en el código.
2. Localiza las monedas en el mapa: abre el mapa (**M**) y sigue un sendero. Las monedas no aparecen en el mapa, pero debes encontrar una aproximadamente cada 600 m.

### ✏️ Ejercicio

**Añadir un objeto de colección y su lugar.** Añade la «piña»:

1. En `item_catalog.gd`, en la familia de los objetos de colección, añade la línea: `"pine_cone": {"kind": Kind.COLLECTION, "weight": 0.1, "color": Color(0.5, 0.35, 0.2)},`
2. En `world_items.gd`, en `COLLECTION_SPOTS`, añade: `"pine_cone": ["saint_aile", 90.0, 270.0],`
3. En `strings.csv`, añade una línea `ITEM_PINE_CONE,Pomme de pin,Pine cone,Piña` (las tres columnas).
4. Vuelve a ejecutar `tools/run_tests.sh`: la línea pasa a ser `monde : 12 objets de collection`. La prueba `test_world_items` compara el número de objetos con el número de lugares, así que sigue en verde. En el juego, el cuaderno (I) muestra ahora «Collection 0 / 13».

---

## f. Dibujar los objetos: un MultiMesh por familia, un shader que gira y flota

### 🧠 Explicación

Un objeto no es un nodo. Hay cientos (monedas, utilitarios, recuerdos), y cada nodo tendría su propia llamada de dibujo. `ItemsView` (`game/src/world/items_view.gd`) crea por tanto **tres `MultiMesh`**: uno para las monedas, uno para los utilitarios y uno para los objetos de colección. Un MultiMesh dibuja una misma forma varias veces, en una sola llamada, con una transformación y un color por instancia.

```gdscript
for kind in [["coin", coin], ["utility", bag], ["collection", star]]:
	var m: Mesh = kind[1]
	m.surface_set_material(0, mat)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.mesh = m
	mm.instance_count = world.spawns.size()
	mm.visible_instance_count = 0
	...
```

Las formas son sencillas: una moneda es un cilindro plano, un utilitario una pequeña bolsa cúbica, un objeto de colección una esfera facetada (`radial_segments = 4`). El color de cada objeto viene del catálogo (`ItemCatalog.color()`).

`refresh()` reconstruye las tres listas **cada 0,5 segundos**: solo dibuja los objetos disponibles (`is_available()`), y ajusta `visible_instance_count` para ocultar los demás. Una moneda se levanta (rotación de 90° alrededor del eje X), los demás permanecen derechos:

```gdscript
var basis := Basis(Vector3.RIGHT, PI * 0.5) if k == "coin" else Basis.IDENTITY
mm.set_instance_transform(i, Transform3D(basis, s["pos"]))
mm.set_instance_color(i, ItemCatalog.color(id))
```

**El shader.** Los objetos deben verse entre la hierba. El archivo `shaders/pickup.gdshader` los hace girar sobre sí mismos, flotar y brillar:

```glsl
void vertex() {
	tint = COLOR.rgb;
	float phase = MODEL_MATRIX[3].x * 0.37 + MODEL_MATRIX[3].z * 0.61;
	float a = TIME * 1.6 + phase;
	VERTEX.xz = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))) * VERTEX.xz;
	VERTEX.y += 0.12 * sin(TIME * 2.0 + phase);
}

void fragment() {
	ALBEDO = tint;
	EMISSION = tint * 0.35;
	METALLIC = 0.4;
	ROUGHNESS = 0.35;
}
```

- `TIME` es el tiempo transcurrido desde que arrancó el shader. No depende del juego: sigue avanzando aunque esté en pausa. Los objetos siguen girando con el menú abierto, lo cual es intencionado.
- `phase` desfasa cada objeto según su posición en el mundo (`MODEL_MATRIX[3]`, la posición de la instancia): no todos giran a la vez.
- `VERTEX.xz` se gira un ángulo `a` alrededor del eje vertical: el objeto gira sobre sí mismo.
- `EMISSION = tint * 0.35` añade un brillo suave, sin iluminar a los demás objetos. Es lo que ayuda a distinguir un objeto entre la hierba.

> Nota: el shader gira los vértices, pero no las normales. La iluminación sigue siendo la de un objeto inmóvil. Con un brillo tan débil, el efecto no se nota; es un atajo asumido, anotado aquí para constancia.

### 🛠️ Práctica

1. Localiza el shader en la carpeta `shaders/`: `grep -n "TIME" game/shaders/pickup.gdshader`. Debes ver tres líneas que usan `TIME`.
2. En el juego, acércate a una moneda junto a un sendero: gira y flota. Un objeto de colección, más lejos, es una estrella dorada o blanca.

### ✏️ Ejercicio

Cambia la velocidad de rotación: `TIME * 1.6` pasa a `TIME * 3.0` en `pickup.gdshader`. Vuelve a generar el juego (`tools/export_web.sh`, luego `python3 tools/serve_web.py`) y observa: los objetos giran el doble de rápido. Vuelve a poner 1,6 después. El cambio no toca la simulación, así que `tools/run_tests.sh` sigue igual.

---

## g. Personajes: datos, opciones, acciones, misión del pastor y tienda

### 🧠 Explicación

Los personajes los describe `Npcs` (`game/src/sim/npc/npcs.gd`). No tienen guion ni animación: cada uno es una **posición** y una **lista de opciones**. Tres personajes habitan el valle:

| Personaje | Lugar | Papel |
|---|---|---|
| Lucie | 18 m al suroeste de Saint-Aile (`saint_aile`, 200°) | tienda: material, forfait, cantimplora |
| Marcel | 60 m al sur del alpage de los Alpages (`deco_alpages`, 180°) | pastor: misión del cencerro |
| Anna | 70 m del refugio de la Brisa (`deco_brise`, 200°) | guardesa: intercambios, información |

Las posiciones se calculan al crear el objeto (`_init`), como los objetos del mundo. Una sola función determina el personaje cercano: `nearest()`, en un radio de **4 m** (`TALK_RADIUS`).

**Opciones.** `options()` devuelve la lista de elecciones propuestas, cada una en la forma `{key, arg, action}`: una clave de traducción, un argumento para el texto y una **acción** en forma de cadena. La lógica es así comprobable sin interfaz:

```gdscript
"anna":
	if inv.count("battery") > 0:
		out.append({"key": "NPC_ANNA_BATTERY", "arg": "", "action": "give_battery"})
	if inv.count("cord") > 0 and not inv.flags.has("corniche_hint"):
		out.append({"key": "NPC_ANNA_CORD", "arg": "", "action": "give_cord"})
	out.append({"key": "NPC_BUY_WATER", "arg": "", "action": "buy_water"})
```

**Acciones.** `apply()` ejecuta la acción elegida y devuelve `[ok, clave del mensaje, argumento]`. Modifica el inventario y las banderas de misión, y nada más. Ejemplo, la entrega de la batería:

```gdscript
"give_battery":
	inv.remove("battery")
	inv.add("coin", 4)
	return [true, "NPC_ANNA_THANKS_BATTERY", ""]
```

**La misión del pastor.** El estado de la misión vive en una bandera, `inv.flags["bell_quest"]`, que toma tres valores:

| Valor | Significado | Lo que dice Marcel |
|---|---|---|
| `""` (ausente) | no empezada | «Mi vieja campana se fue volando con una tormenta… ¿Me ayudas?» (opción: aceptar) |
| `"active"` | aceptada, campana aún no mostrada | «Entonces, ¿esa campana?» (opción: mostrarla, si está en la mochila) |
| `"done"` | terminada | «¡Buen vuelo! Mira mi mapa…» (sin opciones) |

Aceptar pasa a `"active"`. Mostrar la campana (`bell_done`) pasa a `"done"`, da 10 monedas y el mapa de térmicas, y **revela** el despegue secreto `secret_balcon` en el mapa:

```gdscript
"bell_done":
	inv.flags["bell_quest"] = "done"
	inv.add("coin", 10)
	inv.add("thermal_map")
	discovered["secret_balcon"] = true
	return [true, "NPC_MARCEL_REWARD", ""]
```

El diccionario `discovered` es el de la escena: `apply()` lo recibe como parámetro, lo que permite revelar un lugar sin que `Npcs` conozca el mapa.

**La tienda de Lucie.** Las opciones de compra vienen de la lista `SHOP` (zapatillas, bastones, crampones, arnés, forfait). Un artículo ya poseído ya no se ofrece. El precio viene del catálogo, y `buy:` comprueba el saldo antes de gastarlo:

```gdscript
if action.begins_with("buy:"):
	var g := action.substr(4)
	var price: int = ItemCatalog.ITEMS[g]["price"]
	if inv.has_gear(g):
		return [false, "NPC_ALREADY", g]
	if not inv.spend(price):
		return [false, "NPC_NO_MONEY", str(price)]
	inv.add(g)
	return [true, "NPC_BOUGHT", g]
```

**El cuadro de diálogo.** `DialogBox` (`game/src/ui/dialog_box.gd`) es un `CanvasLayer` anclado en la parte inferior de la pantalla. No tiene reglas: muestra la frase de saludo (`greeting()`), reconstruye los botones a partir de `options()` después de cada acción, y envía el clic a `apply()`. El botón «Adiós» o la tecla **Esc** cierran el cuadro. Cuando una opción lleva un argumento (el precio de un artículo), `_rebuild()` lo formatea:

```gdscript
var label := tr(o["key"])
if o["arg"] != "":
	var g: String = o["arg"]
	label = label % [tr(ItemCatalog.name_key(g)), ItemCatalog.ITEMS[g].get("price", 0)]
```

**La tecla E contextual.** Una sola tecla sirve para tres cosas. `_interact()` mira lo que hay cerca, en este orden: un personaje (4 m), una estación del teleférico (6 m), y si no, el despegue (se extiende la vela). Un aviso, mostrado en la parte inferior por `_prompt_text()`, anuncia en cada imagen la acción posible: «E: hablar con Lucie», «E: coger el teleférico», «E: extender la vela y despegar».

Los textos de aviso y de respuesta están en `strings.csv`, con los prefijos `PROMPT_` y `NPC_`.

### 🛠️ Práctica

1. Lista las opciones de Marcel según la misión: `grep -n "bell_quest" game/src/sim/npc/npcs.gd`. Debes ver los tres estados.
2. En el juego, ve a ver a Lucie (busca el personaje rojo delante del refugio «Mickair Shop») y pulsa **E**. Compra los crampones si tienes 12 monedas: la frase de respuesta es «Aquí tienes: Crampones ligeros.»

### ✏️ Ejercicio

**Añadir una opción de diálogo a Anna.** Anna acepta una **barrita de cereales** (utilitario que se encuentra en los senderos) a cambio de 2 monedas. Añade:

1. En `npcs.gd`, en el `match` de `options()`, para `"anna"`: `if inv.count("bar") > 0: out.append({"key": "NPC_ANNA_BAR", "arg": "", "action": "give_bar"})`.
2. En `apply()`, antes del `return [false, "", ""]` final, la acción `"give_bar"`: se retira la barrita, se dan 2 monedas y se devuelve `[true, "NPC_ANNA_THANKS_BAR", ""]`, escrita en varias líneas como las demás.
3. En `strings.csv`, añade `NPC_ANNA_BAR,Donner une barre de céréales (+2 pièces),Give a cereal bar (+2 coins),Dar una barrita de cereales (+2 monedas)` y `NPC_ANNA_THANKS_BAR,"Merci, ça me tiendra jusqu'au soir ! Voilà 2 pièces.","Thanks, that will last me until evening! Here are 2 coins.","¡Gracias! Toma 2 monedas."`.
4. Arranca el juego, recoge una barrita, ve a ver a Anna: la opción aparece, y desaparece cuando no queda ninguna barrita en la mochila.

---

## h. El material que cambia el juego: zapatillas, bastones, crampones, arnés y la línea de nieve

### 🧠 Explicación

El material no es solo una línea de cuenta: cambia lo que el excursionista puede hacer. Hay cuatro efectos, todos descritos en el Hito 4:

| Material | Precio | Efecto en `Walker` |
|---|---|---|
| Zapatillas de aproximación (`boots`) | 5 monedas | penalización fuera de sendero: 0,75 → **0,85** |
| Bastones (`poles`) | 8 monedas | fatiga de subida × **0,85** (−15 %) |
| Crampones ligeros (`crampons`) | 12 monedas | permiten la **nieve** (`allow_snow`) |
| Arnés ligero (`light_harness`) | 15 monedas | **−2 kg** en la mochila |

El más importante es el que **bloquea** el juego: los crampones. Por encima de la **línea de nieve**, fijada en 2 700 m, el suelo está nevado y helado. Sin crampones, el excursionista no puede subir más:

```gdscript
## Au-dessus, le sol est enneigé et glacé : impossible sans crampons (Jalon 4).
const SNOW_LINE := 2700.0
```

La comprobación está en `Walker.step()`. Bloquea **solo** una subida hacia la nieve, no el paso sobre la nieve ya alcanzada: si el suelo del paso siguiente está por encima de la línea y más alto que la posición actual, el movimiento se rechaza y el bloqueo queda anotado.

```gdscript
elif not allow_snow and region.hf.height_at(next.x, next.y) > SNOW_LINE and region.hf.height_at(next.x, next.y) > position.y:
	blocked = Block.SNOW
	v = 0.0
	next = Vector2(position.x, position.z)
```

El bloqueo produce una ayuda: `_report_block()` muestra «Nieve y hielo: hacen falta crampones (Mickair Shop)», como máximo una vez cada 3 segundos.

La **prueba** de este comportamiento es la más clara. `test_snow_and_crampons` camina dos veces hasta la Cumbre del Cumulus (3 091 m), en modo acelerado: sin crampones, la nieve bloquea; con crampones, se llega a la cumbre. Es el mismo trayecto, el mismo mapa; solo cambia el inventario.

**¿Por qué se vende el material?** Porque es la primera razón para gastar monedas: mientras no se tengan los crampones, una parte de las cumbres está fuera de alcance. El material es, por tanto, a la vez una recompensa (abre el mundo) y una necesidad (hay que ganarlo, en los senderos, practicando Hike & Fly).

### 🛠️ Práctica

1. Observa el bloqueo sin crampones: teletranspórtate al Cumulus (menú, pestaña Salir), y luego camina hacia la Cumbre del Cumulus. Por encima de 2 700 m, la nieve detiene al jugador y aparece el aviso.
2. Ejecuta la prueba: `tools/run_tests.sh`. Las dos verificaciones «sin crampones: bloqueado por la nieve…» y «con crampones: se alcanza la Cumbre del Cumulus» deben estar en verde.

### ✏️ Ejercicio

**Cambiar el precio de los crampones.** Pasa el precio de 12 a 15 monedas en `item_catalog.gd` (`"price": 15`). Vuelve a ejecutar `tools/run_tests.sh`: la prueba «boutique : crampons achetés (12 pièces)» falla, porque espera 8 monedas restantes (20 − 12) y encuentra 5. Corrige la prueba en consecuencia (esperado: 5 monedas restantes; y su texto, que todavía cita 12 monedas). El precio se muestra solo en la tienda, porque viene del catálogo.

**Cambiar `SNOW_LINE`.** Pasa `SNOW_LINE` de 2700 a 2900 en `walker.gd`. El cambio toca dos sitios: la constante, y el texto `ITEM_CRAMPONS_DESC` («por encima de 2 700 m») en las tres lenguas. Vuelve a ejecutar las pruebas: la de la nieve puede cambiar de resultado según la altura de la cumbre (3 091 m). Anota el resultado y explícalo en una frase.

---

## i. El teleférico: estaciones, pilones, algoritmo de inserción, trayecto y aceleración

### 🧠 Explicación

El teleférico une **Saint-Aile** (la estación de abajo) con el **Cumulus** (la de arriba). Acorta más de mil metros de desnivel sin caminar. No se compra en la estación: hace falta el **forfait**, que vende Lucie (parte g).

**Las estaciones.** `CableCar._init()` sitúa la estación de abajo a 140 m de Saint-Aile, desplazada 60 m hacia un lado, y la de arriba a 90 m antes del Cumulus, ambas sobre el relieve:

```gdscript
var a := region.poi_position("saint_aile")
var b := region.poi_position("deco_cumulus")
var d := Vector2(b.x - a.x, b.z - a.z).normalized()
bottom = _ground(Vector2(a.x, a.z) + d * 140.0 + Vector2(-d.y, d.x) * 60.0)
top = _ground(Vector2(b.x, b.z) - d * 90.0)
```

**Primero, los pilones regulares.** El cable es una sucesión de tramos. La primera pasada es regular: un pilón cada **700 m** (`PYLON_SPACING`), colocado a la altura de la línea recta entre las estaciones, pero nunca más bajo que el relieve más 37 m:

```gdscript
path = PackedVector3Array([bottom + Vector3(0, 8, 0)])
var total := Vector2(top.x - bottom.x, top.z - bottom.z).length()
var n := maxi(int(total / PYLON_SPACING), 1)
for k in range(1, n):
	var t := float(k) / n
	var xz := Vector2(bottom.x, bottom.z).lerp(Vector2(top.x, top.z), t)
	var straight := lerpf(bottom.y, top.y, t) + 8.0
	path.append(Vector3(xz.x, maxf(straight, region.hf.height_at(xz.x, xz.y) + CLEARANCE + 12.0), xz.y))
path.append(top + Vector3(0, 8, 0))
```

**… luego pilones adaptados al relieve.** Un tramo entre dos pilones puede rozar una cresta: el cable pasaría demasiado cerca del suelo. `CLEARANCE` (25 m) es la altura mínima del cable sobre el relieve. El algoritmo busca, en cada tramo, el punto más crítico, y allí añade un pilón. Después vuelve a empezar con la mitad del tramo que precede, y avanza:

```gdscript
var seg := 0
while seg < path.size() - 1 and path.size() < 40:
	var a := path[seg]
	var b := path[seg + 1]
	var worst := 0.0
	var worst_t := -1.0
	for k in range(1, 40):
		var t := k / 40.0
		var p := a.lerp(b, t)
		# Près des gares, le câble est forcément bas : marge réduite.
		var near := minf(Vector2(p.x - bottom.x, p.z - bottom.z).length(), Vector2(p.x - top.x, p.z - top.z).length())
		var need := CLEARANCE * clampf(near / 200.0, 0.0, 1.0)
		var lack := region.hf.height_at(p.x, p.z) + need - (p.y - 3.0)
		if lack > worst:
			worst = lack
			worst_t = t
	if worst_t < 0.0:
		seg += 1
		continue
	var q := a.lerp(b, worst_t)
	path.insert(seg + 1, Vector3(q.x, region.hf.height_at(q.x, q.z) + CLEARANCE + 12.0, q.z))
```

Tres puntos que retener:

1. **El punto más crítico** es aquel donde el relieve supera más al cable (`lack` máximo). Allí se planta un pilón, a la altura del suelo más 37 m.
2. **Margen reducido cerca de las estaciones.** Un cable bajo en la llegada es normal: el margen pasa de 25 m a cero en los primeros 200 m, de forma lineal (`clampf(near / 200.0, 0, 1)`).
3. **Un límite de seguridad.** El bucle se detiene en 40 puntos. Sin este límite, un relieve muy accidentado podría hacer crecer la lista sin fin.

El resultado es un cable cuyos tramos quedan siempre por encima del suelo. La prueba `test_cable_car` lo verifica por muestreo: se comprueban 192 puntos, todos a más de 5 m sobre el relieve.

**El trayecto.** `board()` pone en marcha la cabina, `step()` avanza a lo largo del cable a `SPEED` = 8 m/s, y `cabin_position()` da la posición (en sentido de subida o de bajada). La cabina va 3 m por debajo del cable (`point_at`), para que se vea.

```gdscript
func step(dt: float) -> bool:
	if not riding:
		return false
	s += SPEED * speed_mult * dt
	if s >= length:
		riding = false
		return true
	return false
```

**La aceleración.** Mantener **Mayús** (acción `run`) multiplica la velocidad por 6 (`_process_ride`). El trayecto dura entonces unos 2 minutos, en lugar de 12.

**La vista.** Durante el trayecto, `game.gd` coloca al excursionista dentro de la cabina (`_process_ride`), y la cámara lo sigue. `CableCarView` construye las dos estaciones (cajas blancas con etiqueta), los pilones (cilindros desde el suelo hasta el cable), el cable (una viga fina por tramo) y la cabina roja. Fuera del trayecto, la cabina va y viene para animar la estación.

### 🛠️ Práctica

1. Ejecuta las pruebas: `tools/run_tests.sh`. La verificación «teleférico: la cabina queda por encima del relieve (… m de cable, … m de D+)» muestra la longitud real del cable y el desnivel: anótalos.
2. En el juego, sin forfait, ve a la estación de Saint-Aile: el aviso dice «Teleférico: forfait a la venta en Mickair Shop». Compra el forfait a Lucie (10 monedas), y vuelve: la estación está abierta.

### ✏️ Ejercicio

**Cambiar la separación de los pilones.** Sustituye `PYLON_SPACING := 700.0` por `500.0` en `cable_car.gd`. El número de pilones regulares pasa de `int(total / 700)` a `int(total / 500)`. Calcúlalo a partir de la longitud del cable que muestra la prueba (`length`): para un cable de 5 700 m (orden de magnitud del ADR-023), se pasa de 8 a 11 tramos regulares, es decir, de 7 a 10 pilones regulares. Comprueba el total en la salida de `tools/run_tests.sh`. Vuelve a poner 700.

---

## j. Recompensas: cumbres, insignia, despegues secretos, aterrizaje preciso

### 🧠 Explicación

El juego recompensa tres gestos: **alcanzar una cumbre**, **descubrir un despegue secreto**, **aterrizar con precisión**. Todas las reglas están en `game.gd`, en las funciones `_check_places()` y `_landing_reward()`, porque tocan el mapa y la interfaz tanto como el inventario.

**Las cumbres.** Cuando el excursionista está a menos de **25 m** de una cumbre, por primera vez, la cumbre se anota (`_reached`) y la moneda de recompensa se cuenta una sola vez, gracias a una bandera `summit_<id>`:

```gdscript
if p["type"] == "summit" and not inventory.flags.has(key):
	inventory.flags[key] = true
	inventory.add("coin", 3)
	extra = "  +3 " + tr("HUD_COINS")
	var all_done := region.pois_of_type("summit").all(func(q): return inventory.flags.has("summit_" + str(q["id"])))
	if all_done and inventory.add("summit_badge"):
		extra += "\n" + tr("TOAST_SUMMIT_BADGE")
```

Cuando se han alcanzado las tres cumbres de la región, la **insignia de las tres cumbres** (`summit_badge`, un objeto de colección) entra en el cuaderno. No tiene lugar en el mundo: solo se obtiene por la cumbre.

**Los despegues secretos.** Son despegues que no aparecen en el mapa mientras no se encuentren. En un radio de **80 m** (`DISCOVERY_RADIUS`), el lugar se revela, se añade a `discovered` y se dan dos monedas:

```gdscript
if p.get("secret", false) and not discovered.has(p["id"]):
	discovered[p["id"]] = true
	_reached[p["id"]] = true
	inventory.add("coin", 2)
```

Algunos secretos también los revelan los personajes: el despegue del balcón lo revela Marcel, el de la cornisa lo revela Anna (parte g). En ese caso, no se paga dos veces: el descubrimiento pasa por `discovered`, que es compartido.

**El aterrizaje preciso.** Cuando el piloto toma tierra, `_landing_reward()` comprueba si un campo oficial (una manga de viento, de tipo `landing`) está a menos de **40 m**. Si es así, se dan dos monedas y aparece el mensaje de precisión:

```gdscript
func _landing_reward() -> void:
	var w := paraglider.pilot_world_position()
	for p in region.pois_of_type("landing"):
		if Vector2(p["x"] - w.x, p["z"] - w.z).length() < 40.0:
			inventory.add("coin", 2)
			flight_hud.show_event(tr("TOAST_PRECISION_LANDING"), 5.0)
			return
```

La recompensa solo se concede una vez por aterrizaje, porque el `return` detiene el bucle. No está limitada en el tiempo: se puede ganar en cada vuelo.

**El papel de las monedas.** Compran el material y el forfait (parte g). Una economía sencilla y clara: caminar aporta poco, y las cumbres, los secretos y los aterrizajes precisos aportan más.

### 🛠️ Práctica

1. Localiza las recompensas: `grep -n "inventory.add(\"coin\"" game/scenes/game/game.gd`. Debes ver tres líneas: cumbre (3), secreto (2), aterrizaje preciso (2). Las monedas de los senderos vienen de `world_items.gd` (parte e).
2. En el juego, acércate a una cumbre (por ejemplo el Pico del Cumulus): aparece un mensaje «+3 monedas». La segunda visita no da nada.

### ✏️ Ejercicio

**Cambiar la recompensa del aterrizaje preciso de 2 a 3 monedas.** Atención: el texto mostrado también contiene el número de monedas. En `game.gd`, cambia `inventory.add("coin", 2)` **solo dentro de `_landing_reward()`** (los otros dos `add("coin", 2)` son los de los despegues secretos). En `strings.csv`, cambia `TOAST_PRECISION_LANDING`: «+2 pièces» pasa a «+3 pièces» en las tres lenguas. Comprueba que el texto y la recompensa coinciden, leyendo las dos líneas antes de terminar.

---

## k. El mapa: marcadores adicionales y mapa de térmicas

### 🧠 Explicación

El mapa (tecla **M**, `game/src/ui/map_screen.gd`) dibuja la región, los senderos, los lugares y el excursionista. No conoce a los personajes ni al teleférico: esos datos no están en `MapScreen`, sino que los aporta `game.gd`. Es una **función de retorno** (`Callable`):

```gdscript
var markers: Callable      ## fonction qui renvoie [{pos, color, label}]
```

El mapa llama a esa función en cada imagen, y dibuja cada marcador como un pequeño cuadrado de color, con su nombre si lo tiene:

```gdscript
if markers.is_valid():
	for m in markers.call():
		var ms := _to_screen((m["pos"] as Vector3).x, (m["pos"] as Vector3).z)
		_canvas.draw_rect(Rect2(ms - Vector2(4, 4), Vector2(8, 8)), m["color"])
```

La conexión se hace en `_build_hikefly()`:

```gdscript
map.markers = func() -> Array: return _map_markers()
```

`_map_markers()` devuelve tres tipos de marcadores:

- **los personajes**, en rosa, con su nombre;
- **las dos estaciones del teleférico**, en rojo, con la etiqueta «Teleférico»;
- **el mapa de térmicas del pastor** (si se posee `thermal_map`): los 40 mejores disparadores de térmicas, en naranja, ordenados por aptitud del suelo.

```gdscript
if inventory.has_gear("thermal_map"):
	var trig := weather.thermals.triggers.duplicate()
	trig.sort_custom(func(a, b): return float(a["soil"]) > float(b["soil"]))
	for t in trig.slice(0, 40):
		out.append({"pos": Vector3(t["x"], t["h"], t["z"]), "color": Color(1.0, 0.55, 0.1, 0.8), "label": ""})
```

La ordenación se hace por `soil`, la aptitud del suelo para calentarse (parte f del Hito 3). Los marcadores son, por tanto, los que tienen más probabilidades de disparar una térmica. El pastor lo dice él mismo: «las térmicas siempre salen del mismo sitio»: es el sentido del objeto.

**¿Por qué un `Callable`?** `MapScreen` se construye antes que los personajes y el teleférico. En lugar de pasarle una lista fija, se le pasa una función que busca los datos **en cada visualización**: si el inventario cambia (se obtiene el mapa del pastor), el mapa se actualiza sin tener que reconstruirse.

**En vuelo.** El mapa se abre en solo lectura (`read_only = true`): se consulta, sin ruta ni teletransporte. Los marcadores son los mismos.

### 🛠️ Práctica

1. Abre el mapa (**M**): debes ver los cuadrados rosas (personajes) y los cuadrados rojos (estaciones).
2. Lee la ordenación: `grep -n "slice(0, 40)" game/scenes/game/game.gd`. Es la única línea que fija el número de marcadores térmicos.

### ✏️ Ejercicio

Cambia el número de marcadores térmicos de 40 a 15 (`trig.slice(0, 15)`). Abre el mapa después de haber obtenido el mapa del pastor (`bell_done`, o la prueba `test_npcs` para el principio): el número de puntos naranjas pasa a 15. Observa que la función se llama en cada imagen: una lista más larga costaría más tiempo.

---

## l. Detalles en el suelo: hierba y piedras alrededor de la cámara

### 🧠 Explicación

Una pradera vacía resulta triste. La dirección artística (ADR-018) pide hierba y piedras **cerca del jugador**, y solo allí: miles de briznas repartidas por toda la región costarían demasiado. `GroundDetail` (`game/src/world/ground_detail.gd`) solo coloca matas en un **radio de 45 m** alrededor de la cámara.

La colocación es **determinista**, por celda. El suelo se divide en celdas de **1,6 m**. Para cada celda se obtiene un entero a partir de sus coordenadas, con `hash()`: el mismo número sale siempre para la misma celda, y dos celdas vecinas no se parecen.

```gdscript
var h := absi(hash(Vector2i(i, j)))
var x := (i + float(h % 1000) / 1000.0) * CELL
var z := (j + float((h / 1000) % 1000) / 1000.0) * CELL
...
var roll := float((h / 1000000) % 100) / 100.0
```

El mismo entero sirve para tres decisiones: la posición dentro de la celda (`h % 1000`, `h / 1000`) y un valor `roll` entre 0 y 1 que elige el tipo de objeto. Así, mover la cámara y volver al mismo sitio devuelve exactamente el mismo paisaje.

**Reglas de colocación.** Una celda da:
- una **piedra** si la pendiente es fuerte (más de 0,45) o si la altitud supera los 2 300 m, con una probabilidad del 12 % (`roll < 0.12`);
- si no, una **mata de hierba** si el suelo está por debajo de 2 400 m, con pendiente suave (menos de 0,7), con una probabilidad del 75 %;
- nada en el lago (`y < lake_level + 0.5`) ni a más de 150 m sobre el suelo: visto desde arriba, el detalle es inútil y caro.

**Regeneración.** El detalle solo se recalcula si la cámara se ha movido más de **20 m** (`update_around()`). Entre dos regeneraciones no pasa nada.

**La hierba.** Una mata está formada por tres brizas cruzadas, oscuras en la base y claras en la punta. El shader `grass.gdshader` las hace ondular con el viento (el valor `wind` viene de la meteorología, parte f del Hito 3). No hay culling: las brizas se ven por ambas caras.

**El fallo de la hierba negra.** En el primer intento, las matas salían **negras**. La causa: la malla de la mata no tenía **normales**. Sin normal, la luz no sabe qué cara está iluminada, y el render cae en negro. La corrección es una línea por vértice:

```gdscript
# Normales vers le haut : l'herbe est éclairée comme le sol (sinon noire).
normals.append_array([Vector3.UP, Vector3.UP, Vector3.UP])
```

Lección: una malla construida a mano (`ArrayMesh`) no tiene normales por defecto. Hay que proporcionarlas; si no, la iluminación falla sin error visible.

### 🛠️ Práctica

1. Comprueba la regeneración: `grep -n "20.0" game/src/world/ground_detail.gd`. La línea `< 20.0` debe aparecer en `update_around()`.
2. En el juego, camina por un prado: las matas están a tu alrededor, y desaparecen cuando te alejas 45 m. Sube a 150 m sobre el suelo: desaparecen.

### ✏️ Ejercicio

Reduce el radio de 45 a 30 m (`const RADIUS := 30.0`). Justifica el cambio: se ahorra cerca de un 56 % de las celdas (el radio se divide entre 1,5, así que la superficie se divide entre 2,25: quedan cerca de un 44 % de las celdas). Compruébalo en el juego, caminando: la hierba se detiene más cerca. Vuelve a poner 45.

---

## m. Comentarios del cliente sobre el Hito 3

El cliente probó el Hito 3 y señaló cuatro problemas. Cada uno se trata en este hito, y el detalle está en el registro de cambios (`CHANGELOG.md`, entrada «Retours client sur le Jalon 3»). Esta parte explica el mecanismo de cada corrección.

### 🧠 Explicación

**1. El boletín estaba oculto detrás del menú.** Godot dibuja las interfaces por **capas**: un `CanvasLayer` tiene una propiedad `layer`, y una capa de número más alto se muestra encima. Antes de la corrección, el boletín quedaba debajo del menú. Los números de capa del juego son ahora:

| Capa | Elemento | Archivo |
|---|---|---|
| 5 | HUD de excursión | `hike_hud.gd` |
| 6 | HUD de vuelo | `flight_hud.gd` |
| 10 | Mapa | `map_screen.gd` |
| 18 | Mochila y cuaderno (I) | `inventory_screen.gd` |
| 19 | Cuadro de diálogo | `dialog_box.gd` |
| 20 | Menú principal | `main_menu.gd` |
| 25 | Boletín meteorológico (T) | `weather_bulletin.gd` |

El boletín está en la 25, por tanto encima de todo (`layer = 25  # au-dessus du menu (20)`). Además, la tecla **T** se trata la primera en `_unhandled_input()`, antes que el menú: funciona incluso con el menú abierto.

**2. El menú era una página larga.** Se rehace en **pestañas** con un `TabContainer`: Salir, Meteo, Pilotaje, Ajustes. Cada pestaña es una página construida por `_page()`, que crea un `MarginContainer` añadido al contenedor de pestañas. Al arrancar, el menú se abre en la pestaña Meteo: es el briefing.

```gdscript
func _page(tab_name: String) -> VBoxContainer:
	var margin := MarginContainer.new()
	margin.name = tab_name
	...
	_tabs.add_child(margin)
```

**3. El boletín se integra en el menú.** El texto del boletín ya no está solo en su ventana: `WeatherBulletin.compose()` es una función **estática**, que devuelve el BBCode (el texto enriquecido) a partir del tiempo y de la región. La ventana del boletín y la pestaña Meteo la llaman las dos. La pestaña se actualiza en directo cuando cambia un ajuste meteorológico:

```gdscript
static func compose(weather: Weather, region: RegionData) -> String:
	var p := weather.preset
	var hr := weather.hour()
	...
```

Una función estática no tiene estado: solo depende de sus argumentos. Puede llamarse desde dos sitios sin crear un objeto, y probarse sin escena.

**4. El variómetro era mudo en el navegador.** Godot, en el navegador, reproduce los sonidos por defecto en modo **samples** (WebAudio), que no sigue bien los cambios continuos de tono y de volumen. El variómetro, que debe subir en frecuencia y en cadencia al subir, se quedaba en silencio. La corrección fuerza el modo **stream** (la mezcla clásica) en cada reproductor:

```gdscript
for p in [_beep, _sink, _wind]:
	p.volume_db = -80.0
	# Dans le navigateur, Godot joue par défaut les sons en mode « samples »
	# (WebAudio), qui ne suit pas bien nos changements continus de hauteur et
	# de volume : on force le mélangeur classique (« stream »).
	p.playback_type = AudioServer.PLAYBACK_TYPE_STREAM
	add_child(p)
```

**El botón «Probar sonido».** La pestaña Pilotaje lo ofrece: `FlightAudio.test()` reproduce una demostración de 5,5 segundos, que permite comprobar el sonido sin volar. La demostración empieza en −1,5 m/s, sube hasta +2,5 m/s y luego cae a −4 m/s durante 1,5 s.

> Precisión sobre el comentario de `test()`: anuncia «de 0 a +4 m/s», pero el cálculo produce valores de −1,5 a +2,5 m/s. El sonido es correcto; el comentario es el que no es exacto (desviación señalada).

**5. El proyecto se ha movido a `Documents/Chmickair`.** El repositorio Git se conserva. Los comandos se ejecutan desde esa carpeta (ver `docs/es/00-instalacion.md`, sección «¿Dónde está el proyecto?»).

### 🛠️ Práctica

1. Comprueba las capas: `grep -rn "layer = " game/src/ui/`. Debes encontrar los siete valores de la tabla.
2. En el juego, abre el menú (**Esc**): se abre en la pestaña Meteo, con el boletín a la derecha. Pulsa **T** con el menú abierto: el boletín pasa por encima del menú.
3. En la pestaña Pilotaje, pulsa «Probar sonido»: debes oír una subida de pitidos, y después un tono grave.

### ✏️ Ejercicio

Cuenta las llamadas a `compose`: `grep -n "compose(" game/src/ui/*.gd`. Debes encontrar **tres** líneas: la definición, la llamada de la ventana y la llamada del menú. Explica por qué la definición también aparece en la búsqueda.

---

## n. Pruebas del Hito 4 y capturas

### 🧠 Explicación

El hito añade **31 verificaciones** en `game/tests/test_hikefly.gd`. Las lanza `test_runner.gd`, después de las de los hitos anteriores, bajo el título «Hito 4: Hike & Fly completo». Cada verificación compara un valor con un objetivo. La tabla siguiente enumera los seis tests y lo que prueban.

| Test | Verificaciones | Qué prueban |
|---|---|---|
| `test_inventory` | 7 | mochila de 8,5 kg al principio; 9 cantimploras antes de que la mochila esté llena; modo simple sin límite; objeto de colección único; cantimplora a +40 %; arnés a −2 kg; guardado releído idéntico |
| `test_world_items` | 6 | al menos 25 monedas; tantos objetos de colección como lugares; ningún objeto en el lago; una moneda se recoge y no reaparece; un utilitario reaparece tras 15 min |
| `test_npcs` | 7 | la tienda rechaza la compra sin monedas; crampones comprados (12 monedas); Marcel no tiene nada que mostrar sin la campana, y después la recibe; recompensa (mapa, despegue, 10 monedas); la cuerda revela La Cornisa; cada personaje está bien colocado |
| `test_cable_car` | 4 | cerrado sin forfait; embarque con forfait; cabina por encima del relieve en 192 puntos; trayecto de la duración esperada |
| `test_snow_and_crampons` | 2 | sin crampones, la nieve bloquea; con crampones, se alcanza la Cumbre del Cumulus |
| `test_full_hike_and_fly` | 5 | subida a pie hasta el despegue; despegue; aterrizaje; posado a menos de 300 m del campo; regreso a pie al pueblo |

**El cómputo.** 7 + 6 + 7 + 4 + 2 + 5 = **31**. Es el número de líneas `check.call` de `test_hikefly.gd` (`grep -c "check.call"`).

**La prueba de extremo a extremo.** `test_full_hike_and_fly()` es el criterio del hito. No arranca el juego: ensambla los mismos objetos que el juego (`Walker`, `Paraglider`, `WingSpec`, `Atmosphere`), y avanza el tiempo en pasos de 1/120 s:

1. el excursionista sigue la ruta de Saint-Aile al despegue de los Alpages (`follow_route`), a velocidad 8 veces la real;
2. el piloto se prepara en el despegue (`prepare_launch`);
3. en cada tick, un **piloto automático** gobierna la vela (`_autopilot`);
4. la prueba verifica el despegue, el aterrizaje, la distancia al campo y el regreso a pie.

El piloto automático es deliberadamente simple: apunta al objetivo, da vueltas para perder altura cuando está demasiado alto, y redondea cerca del suelo. No tiene por qué ser bueno: solo debe demostrar que el bucle se cierra.

```gdscript
if to.length() < 350.0 and agl > 90.0:
	br = 0.4  # on enroule pour descendre
```

**Las capturas.** La opción `--shots4` lanza `_run_shots4()` (`game.gd`). La escena coloca al jugador delante de Lucie, abre el cuadro de diálogo, hace una compra, abre la mochila y luego sube al teleférico. Guarda cinco imágenes:

- `a_npc_prompt`: el aviso «E: hablar con Lucie»;
- `b_shop`: la tienda;
- `c_bought`: después de comprar el forfait;
- `d_inventory`: la mochila y el cuaderno;
- `e_cable_ride`: la cabina en trayecto.

### 🛠️ Práctica

1. Ejecuta las pruebas: `tools/run_tests.sh`. La salida termina con `N test(s), 0 échec(s)`, con las líneas de cabecera de los cuatro hitos. El registro indica **104** en total; si tu salida muestra otro número, lee el total real y anota la diferencia: no debe haber ningún fallo.
2. Haz las capturas, desde la raíz del repositorio:

   ```bash
   mkdir -p "$PWD/captures/jalon4"
   tools/godot.sh --path game --rendering-driver opengl3 --resolution 1280x720 -- --shots4="$PWD/captures/jalon4"
   ```

   Usa una ruta absoluta, como en los hitos anteriores.

### ✏️ Ejercicio

Cuenta las verificaciones: `grep -c "check.call" game/tests/test_hikefly.gd` debe mostrar **31**. Añade después, justo después de la línea de `test_full_hike_and_fly` que verifica el despegue (`check.call(events.has("EVENT_TAKEOFF")…`), esta línea:

```gdscript
	check.call(true, "ejercicio: verificación de control")
```

Vuelve a ejecutar `tools/run_tests.sh`: el total sube en 1 y sigue sin haber fallos. Borra la línea después.

---

## ✅ Resumen

Al final del Hito 4, sabes:

- describir el **bucle** caminar → despegue → vuelo → aterrizaje → regreso a pie, y el papel de las banderas `flying` y `riding` en `_on_tick`;
- explicar por qué el **catálogo** es un diccionario de datos, con sus cuatro familias, y añadir un objeto en una línea;
- gestionar el **inventario**: los dos modos, el peso de la mochila, `add()`, `use()`, y `apply_to_walker()` que conecta el material con la marcha;
- guardar la progresión en **JSON en `user://`**, releer los enteros tras JSON, y saber qué es `user://` en un navegador (IndexedDB, propio del origen);
- colocar los objetos de forma **determinista** (monedas a lo largo de los senderos, lugares alrededor de los puntos de interés, nunca en el lago), recogerlos, hacerlos reaparecer, garantizar la **unicidad** de la colección y recordar las monedas recogidas;
- dibujar los objetos con **MultiMesh** por familia, y escribir un shader que hace girar y flotar un objeto a partir de `TIME`;
- escribir los **personajes** como datos (posiciones, opciones, acciones, mensajes), gestionar la **misión del pastor** con su bandera de tres estados, y abrir un **cuadro de diálogo**;
- explicar la **tecla E contextual** y el aviso en pantalla;
- hacer del **material** un elemento de juego, con los crampones frente a la **línea de nieve** (`SNOW_LINE`);
- construir un **teleférico**: estaciones, pilones regulares, luego adaptados mediante inserción en el punto más crítico, con margen reducido cerca de las estaciones, trayecto y aceleración;
- conceder **recompensas** (cumbres, secretos, aterrizaje preciso) sin pagarlas dos veces;
- conectar el **mapa** con el resto del juego mediante un `Callable`, y el **mapa de térmicas**;
- colocar la **hierba** y las **piedras** por hash de celda, regenerarlas cada 20 m, y corregir la hierba negra con normales;
- explicar los **cuatro comentarios del cliente** sobre el Hito 3: capas de `CanvasLayer`, menú en `TabContainer`, función estática `compose`, modo `stream` para el variómetro;
- describir las **31 verificaciones** y el **Hike & Fly automático**, y producir las capturas `--shots4`.

**Las decisiones tomadas** están recogidas en [decisiones-tecnicas.md](decisiones-tecnicas.md) (ADR-023). Las correcciones están en [CHANGELOG.md](../CHANGELOG.md).

## ➡️ Próximo hito

**Hito 5 — BASE jump.** Hasta ahora, la disciplina es el Hike & Fly. En el Hito 5 se abre una segunda región, con caída libre, apertura de paracaídas realista, incidentes propios del BASE jump y lugares de otro tipo: una grúa, un acantilado, un tejado. La elección de disciplina pasa a formar parte del menú. El modelo de viento, el catálogo y el sistema de guardado se reutilizan tal cual.

**Criterio de validación del cliente**: ver el pliego de condiciones, parte D («Saltos de prueba superados»).

## Complemento (comentarios del cliente): aldeas, minibús, material automático

**Explicación.** Cuatro aldeas (Les Granges, Hameau de la Brise, Venturi-le-Haut, Plan du Cumulus) están cerca de los despegues, cada una con fuente y parada del **minibús de los pilotos** (cartel amarillo). El minibús sigue los caminos (la misma búsqueda A* que el seguimiento de ruta) a velocidad constante y sin fatiga: `Walker.vehicle_speed > 0` pasa la marcha a «modo vehículo». Bastones y crampones se ponen solos cuando sirven (`using_poles`, `using_crampons`) y un mensaje lo indica.

**Práctica.** En Saint-Aile, acércate al cartel amarillo, pulsa E, elige «Les Granges» (2 monedas). Mantén Mayús para ir más rápido. El despegue de los Alpages está a ~250 m de la parada.

**Ejercicio.** En `src/sim/shuttle.gd`, pon `PRICE` a 1 y relanza: el menú muestra «1 moneda» en singular. ¿Por qué `UiKit.coins` comprueba `absi(n) == 1`?

## Complemento: acelerar o saltar un trayecto, objetos en una sola malla

**Explicación.** Durante un trayecto (teleférico, minibús, ruta a pie), R multiplica la velocidad (×1, ×4, ×16) e Intro hace llegar enseguida. A pie, `Walker.skip_route()` suma para cada tramo restante distancia, desnivel, fatiga y duración (Tobler): se salta la espera, no el esfuerzo. Los decorados detallados (chalets, pilones, minibús) se construyen con `MeshKit`, que fusiona decenas de formas simples en una sola malla.

**Práctica.** En Saint-Aile, M y luego F hacia el despegue de los Alpages, después Intro: la energía baja y el desnivel (~600 m) se cuenta.

**Ejercicio.** En `Landmarks.chalet_mesh`, añade una segunda chimenea (una `k.box` más) y relanza: todos los chalets cambian a la vez. ¿Por qué?
