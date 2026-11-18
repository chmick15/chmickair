# Hito 1 — Mundo y senderismo

> **Objetivo del hito.** Sustituir el valle de demostración por una **región real** de 24 × 24 km, que se recorre a pie: relieve, senderos señalizados, lugares a los que llegar, mapa, marcha simulada con su fatiga. El jugador todavía no vuela: el vuelo llega en el Hito 2. Este hito pone las bases del **mundo** y del **caminante**.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el «por qué» y el «cómo», con los conceptos.
> - 🛠️ **Práctica**: lo que haces en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado verificable.
>
> Los fragmentos de código provienen del repositorio, con la ruta del archivo. Cuando añado comentarios para el curso, lo indico: el archivo real no los contiene.

**Requisitos previos:** haber seguido [hito-00-fundamentos.md](hito-00-fundamentos.md). Al terminar este hito, `tools/run_tests.sh` debe mostrar `30 test(s), 0 échec(s)`: 8 pruebas del Hito 0 y 22 verificaciones del Hito 1.

**Mapa del repositorio (actualizado en el Hito 1):**

```
chmickair/
├── CLAUDE.md                 reglas del proyecto (leídas por el asistente de desarrollo)
├── docs/                     documentación (cursos FR + ES, pliego de condiciones, ADR)
├── tools/                    scripts: Godot, pruebas, exportación, servidor, cocción de regiones
└── game/                     EL proyecto Godot (res://)
    ├── data/regions/vallee_mickair/   DATOS COCIDOS, leídos por el juego (heights.f32, far.f32, forest.u8, region.json, map.webp)
    ├── scenes/
    │   ├── boot/             demo del Hito 0 (main.tscn + main.gd)
    │   └── game/             escena del Hito 1 (game.tscn + game.gd)
    ├── shaders/              terrain.gdshader (H0), terrain_region.gdshader, trail.gdshader
    ├── src/
    │   ├── core/             sim_clock, settings, quality (H0), input_setup (H1)
    │   ├── sim/              heightfield, region_data, trail_network, walker: simulación PURA
    │   ├── world/
    │   │   ├── gen/          region_generator.gd: el generador de relieve
    │   │   ├── terrain/      terrain_chunks.gd (teselas + LOD), far_terrain.gd (relieve lejano)
    │   │   ├── scenery/      forest.gd, trails_view.gd, landmarks.gd
    │   │   └── hiker_view.gd, follow_camera.gd
    │   └── ui/               ui_kit, hike_hud, map_screen, main_menu
    ├── tools/bake_region.gd  la cocción (script sin ventana)
    └── tests/                test_runner.gd (H0) y test_region.gd (H1)
tools/bake_region.sh          lanza la cocción
```

Las carpetas `build/` y `docs/` no cambian; `tools/bake_region.sh` es el único script nuevo.

---

## a. Visión general: generar, cocer, cargar, mostrar, simular

### 🧠 Explicación

El Hito 1 se basa en un bucle de cinco pasos. Los tres primeros se hacen **fuera de línea**, una sola vez, en tu Mac. Los dos últimos se hacen **en cada arranque** del juego.

```
 ┌───────────┐    ┌──────────┐    ┌───────────┐    ┌───────────┐    ┌───────────┐
 │  GENERAR  │ →  │  COCER   │ →  │  CARGAR   │ →  │  MOSTRAR  │ →  │  SIMULAR  │
 │ region_   │    │ bake_    │    │ RegionData│    │ terreno,  │    │ Walker    │
 │ generator │    │ region   │    │           │    │ bosque,...│    │ (120 Hz)  │
 └───────────┘    └──────────┘    └───────────┘    └───────────┘    └───────────┘
  fuera de línea, una vez ◄───────────────┤  en cada arranque del juego  ├──────►
```

1. **Generar**: `game/src/world/gen/region_generator.gd` describe la región mediante una función matemática `height_at(x, z)`. Da la altitud de cualquier punto, a partir de una semilla fija (`SEED = 4242`).
2. **Cocer**: `game/tools/bake_region.gd`, lanzado por `tools/bake_region.sh`, evalúa esta función sobre una rejilla de 961 × 961 puntos, traza los senderos, sitúa los lugares y escribe los resultados en `game/data/regions/vallee_mickair/`.
3. **Cargar**: al arrancar, `RegionData` lee estos archivos. No hay cálculos pesados: el juego lee datos ya preparados.
4. **Mostrar**: el terreno se divide en teselas con niveles de detalle, se colocan el bosque y los referencias, se dibuja la cinta de los senderos.
5. **Simular**: el caminante (`Walker`) avanza con paso fijo de 1/120 s, igual que el piloto del Hito 0. La simulación no conoce la pantalla ni las teselas: solo lee la altura del suelo.

**¿Por qué separar «cocer» y «cargar»?** Calcular 923 521 altitudes y trazar diez senderos con A\* lleva unos segundos en un Mac, y mucho más en un navegador. El resultado no cambia de una sesión a otra: conviene calcularlo una vez. Es la misma idea que la compilación de un programa: se distribuye el resultado, no la receta.

**¿Por qué un formato de archivos?** El mismo formato servirá más adelante para los **sitios reales** (MDT Copernicus, ADR-006). Conectar Annecy o Gijón consistirá en producir los mismos archivos. El código del juego no tendrá que cambiar.

### 🛠️ Práctica

En la Terminal, en la raíz del repositorio:

```bash
find game/src/world game/src/sim game/src/ui -name '*.gd' | sort
ls -la game/data/regions/vallee_mickair/
```

Debes ver cinco archivos en la segunda carpeta: `heights.f32`, `far.f32`, `forest.u8`, `region.json` y `map.webp` (además de `map.webp.import`, creado por Godot).

### ✏️ Ejercicio

Para cada archivo de `game/src/world/` y `game/src/sim/`, anota en qué paso del bucle (generar, cocer, cargar, mostrar, simular) interviene. Un archivo puede pertenecer a dos pasos: la respuesta esperada es «cargar y mostrar» para `region_data.gd`, por ejemplo.

Verificación: `heightfield.gd` pertenece a «cargar» (lee `heights.f32`) y a «simular» (el caminante lee la altura del suelo); es el mismo archivo el que sirve para ambas cosas, y es intencionado (ver la parte e).

---

## b. El generador de región

### 🧠 Explicación

La región se llama **Valle del Mickair**. Es un valle glaciar orientado de este a oeste que serpentea, con un lago al oeste, laderas en ambas orillas, un macizo dominante (el **Pico del Cumulus**) y una corona de crestas que cierra la región. Todo se describe mediante una sola función: `height_at(x, z)` devuelve la altitud en metros. El sistema de coordenadas es el de Godot: `x` hacia el este, `z` hacia el **sur**, y `-z` designa el norte.

El archivo `game/src/world/gen/region_generator.gd` contiene las constantes de la región:

```gdscript
const ID := "vallee_mickair"
const NAME := "Vallée du Mickair"
const SIZE_M := 24000.0
const SPACING_M := 25.0
const LAKE_LEVEL := 452.0
const SEED := 4242
```

`SIZE_M` es el tamaño de la región, `SPACING_M` la distancia entre dos puntos de la rejilla (25 m). Con 24 000 m y un paso de 25 m, se obtienen `24000 / 25 + 1 = 961` puntos por lado.

Se crean tres generadores de ruido (`FastNoiseLite`) en `_init()`: `_ridges` para las crestas, `_detail` para el relieve menor, `_warp` para deformar las formas. Cada uno tiene una semilla derivada de `SEED`, para que el resultado sea siempre el mismo.

**Lectura de `height_at`, línea por línea.** Esta es la función, en el orden en que se ejecuta.

```gdscript
func valley_center_z(x: float) -> float:
	return 1400.0 * sin(x / 4200.0) + 500.0 * sin(x / 1900.0 + 1.0)
```

**1. El eje del valle.** `valley_center_z(x)` da la línea media del fondo del valle para una abscisa `x`. Dos senos de periodos distintos la hacen serpentear. No es una recta: el valle gira a la izquierda y luego a la derecha.

```gdscript
func height_at(x: float, z: float) -> float:
	var zc := valley_center_z(x)
	var d := absf(z - zc) + 300.0 * _warp.get_noise_2d(x, z)
```

**2. La distancia al eje.** `d` es la distancia (en metros, a escala del valle) entre el punto y el eje. El ruido `_warp` añade hasta 300 m de deformación: las laderas no son líneas rectas paralelas.

```gdscript
	var floor_h := lerpf(470.0, 680.0, smoothstep(-12000.0, 12000.0, x))
```

**3. El fondo del valle.** Sube suavemente de oeste a este: de 470 m a 680 m. `smoothstep` hace la transición de forma suave entre `-12 000` y `12 000` m.

```gdscript
	var xl := x + 1100.0 * _warp.get_noise_2d(z * 0.8 + 5000.0, x * 0.8)
	var lake := smoothstep(-1500.0, -4500.0, xl) * (1.0 - smoothstep(700.0, 1800.0, d))
	floor_h -= 60.0 * lake
```

**4. El lago.** La orilla es irregular porque `x` está deformado (`xl`) por un ruido lento. `smoothstep(-1500, -4500, xl)` vale 0 al este de `-1500` y 1 al oeste de `-4500`: los límites están invertidos, y la función desciende. El segundo factor limita el lago al fondo del valle: vale 1 a menos de 700 m del eje, y 0 más allá de 1 800 m. El fondo se rebaja 60 m: el lago es una cubeta.

```gdscript
	var side := smoothstep(650.0, 7000.0, d)
	var ridge := (_ridges.get_noise_2d(x, z) + 1.0) * 0.5
	var mount := side * (1050.0 + 800.0 * ridge)
```

**5. Las laderas.** `side` vale 0 en el fondo del valle y 1 a partir de 7 km del eje. `ridge` es un ruido «en cresta» llevado al intervalo de 0 a 1: crea aristas. Las montañas añaden entre 1 050 y 1 850 m.

```gdscript
	var edge := maxf(absf(x), absf(z)) / (SIZE_M * 0.5)
	mount += 400.0 * smoothstep(0.72, 1.0, edge) * (0.6 + 0.4 * ridge)
```

**6. La corona de crestas.** `edge` vale 0 en el centro y 1 en el borde de la región. Más allá del 72 % del radio, se añaden hasta 400 m de cresta: la región queda cerrada por cumbres, no se ve el fin del mundo.

```gdscript
	var dc := Vector2(x - 3500.0, z + 6500.0).length()
	mount += 700.0 * exp(-dc * dc / (2.0 * 2100.0 * 2100.0)) * side
```

**7. El macizo del Pico del Cumulus.** Una **gaussiana** (una campana con `exp`) centrada en `(3500, -6500)`, de anchura 2,1 km, añade hasta 700 m. Se multiplica por `side`: el macizo está en las laderas, no en el fondo. La cima real supera los 3 000 m.

```gdscript
	var detail := _detail.get_noise_2d(x, z) * (5.0 + 95.0 * side)
	return floor_h + mount + detail
```

**8. El relieve menor.** El ruido `_detail` añade pequeñas ondulaciones: menos de 5 m en el fondo, hasta 100 m en las laderas. Luego se suma todo.

**Esquema en sección**, a ambos lados del valle (escala indicativa):

```
 altitud
 3000 m |           ▲                                ▲
        |        ▲▲▲▲▲                           ▲▲▲▲
 1500 m |   ▲▲▲▲▲▲▲▲▲▲▲                     ▲▲▲▲▲▲▲▲▲▲
        |▲▲▲▲                                         ▲▲▲
  470 m |▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁ fondo del valle ▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁
        └─────────────────────────┬───────────────────────────
                             eje (valley_center_z)
```

Lo que hay que retener: el fondo del valle es llano gracias a `side = 0`, las laderas suben gracias a `side → 1`, y todo lo demás (lago, crestas, macizo) es una corrección añadida a ese esqueleto.

**Los puntos de interés.** La misma clase proporciona los lugares (`poi_seeds()`) y los senderos (`trail_links()`). Son **posiciones aproximadas**: la cocción las «ancla» después al relieve real (parte c).

```gdscript
out.append({"id": "pic_cumulus", "name": "Pic du Cumulus", "type": "summit", "x": 3500.0, "z": -6500.0, "radius": 2000.0})
```

### 🛠️ Práctica

1. Abre `game/src/world/gen/region_generator.gd` y localiza la función `height_at`.
2. Verifica la lectura con un cálculo a mano: para `x = 0`, `valley_center_z(0)` vale `500 · sin(1) ≈ 421 m`. Es la línea media del valle en el centro de la región, la que hay que reconocer en `d = absf(z - zc)`.
3. Ejecuta `sed -n 46,67p game/src/world/gen/region_generator.gd` para releer la función en la Terminal.

El generador no se ejecuta dentro del juego: se ejecuta durante la cocción, y para el relieve lejano. Para modificarlo, después vuelves a cocer (parte c).

### ✏️ Ejercicio

**Eleva el Pico del Cumulus.**

1. En `region_generator.gd`, sustituye `mount += 700.0 * exp(` por `mount += 900.0 * exp(` (línea 65).
2. Ejecuta `tools/bake_region.sh` (parte c). El registro muestra `Pic du Cumulus  summit  alt ...`.
3. Compara con el registro anterior: la altitud debe aumentar unos 200 m (la cima es el punto más alto en un radio de 2 km alrededor del centro del macizo).
4. Ejecuta `tools/run_tests.sh`. La prueba `región : datos cocidos al día con el generador` debe pasar. Si olvidaste cocer, fallaría: ese es su papel.
5. Vuelve a `700.0` para recuperar la referencia.

---

## c. La cocción: por qué, los archivos y el anclaje de los lugares

### 🧠 Explicación

**¿Por qué cocer?** La función `height_at` es sencilla, pero la región entera necesita 923 521 llamadas, y los senderos necesitan una búsqueda de caminos sobre una rejilla de 481 × 481 nodos. Además, hay que situar los lugares sobre un relieve real, no sobre coordenadas aproximadas. El resultado es fijo: se calcula una vez, se escribe en disco, y el juego lo vuelve a leer en unos 0,5 s (ADR-014).

**Los cinco archivos.** Se escriben en `game/data/regions/vallee_mickair/`.

| Archivo | Tamaño | Contenido | Lo lee |
|---|---|---|---|
| `heights.f32` | 3,7 Mo | 961 × 961 altitudes, 32 bits, fila por fila | `RegionData.hf`: caminar, render del terreno, cámara |
| `far.f32` | 0,2 Mo | 241 × 241 altitudes, malla de 400 m, ±48 km | `RegionData.far`: relieve lejano |
| `forest.u8` | 0,9 Mo | 961 × 961 bytes: densidad de bosque de 0 a 255 | el shader del terreno y la colocación de los árboles |
| `region.json` | texto | metadatos, lugares, senderos (puntos cada 20 m) | `RegionData.load_region()` |
| `map.webp` | 960 × 960 px | mapa sombreado, tintes según la altitud | `MapScreen` (tecla M) |

El nombre `.f32` significa «flotantes de 32 bits». El archivo solo contiene números, sin cabecera: es la longitud del archivo y los metadatos de `region.json` lo que indica cómo leerlo. La lectura se hace en una línea:

```gdscript
var bytes := FileAccess.get_file_as_bytes(path)
var hf := from_arrays(meta["origin_x"], meta["origin_z"], meta["spacing"], int(meta["n"]), bytes.to_float32_array())
```

(`game/src/sim/heightfield.gd`, función `load_file`.)

**Anclar los lugares al relieve.** Las coordenadas de `poi_seeds()` son ideas, no verdades. La cocción las desplaza según su tipo:

- **Cumbre** (`_snap_to_summit`): se busca el punto más alto en un radio de 2 000 a 2 500 m, sin acercarse a menos de 500 m del borde de la región.
- **Despegue** (`_snap_to_takeoff`): se busca un punto cuya pendiente esté entre **17° y 32°** (`0.31 < pendiente < 0.62` en tangente), cuya pendiente **mire hacia el valle** (`facing > 0.5`), y cuya altitud sea la más próxima al objetivo (`alt`). En un radio de 1 500 m, con un paso de búsqueda de 25 m. El rumbo del despegue (`heading_deg`) es la dirección de la máxima pendiente, en grados, 0 = norte.
- **Orilla del lago** (`_snap_to_shore`): el punto más cercano situado entre 3 y 12 m sobre el agua, y casi llano (pendiente inferior a 0,08).

Las pendientes se miden sobre ±50 m (`_smooth_gradient`), para ignorar las pequeñas ondulaciones. Cada lugar recibe después su altitud redondeada a décimas (`p["y"]`) y sus coordenadas redondeadas a 0,1 m.

El registro de la cocción da el resultado. Estas son líneas reales de `region.json`, en el formato de la cocción:

```
  Pic du Cumulus               summit   alt 3090 m
  Décollage du Cumulus         takeoff  alt 2049 m
  Décollage des Alpages        takeoff  alt 1250 m
```

**El formato de `region.json`.** Es un JSON corriente. Los campos importantes son `origin_x`, `origin_z`, `spacing`, `n` (para la rejilla), `lake_level`, `far` (la rejilla lejana), `pois` y `trails`. Un sendero es una lista de coordenadas planas `[x0, z0, x1, z1, ...]`, más compacta que una lista de pares.

**El comando de cocción.** `tools/bake_region.sh` hace tres cosas, en este orden:

```bash
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --script res://tools/bake_region.gd
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
```

1. `--import`: Godot prepara sus archivos de importación (sin ventana);
2. `--script res://tools/bake_region.gd`: la cocción en sí;
3. un segundo `--import`: Godot importa la imagen `map.webp` que acaba de escribirse.

El script `bake_region.gd` extiende `SceneTree` (como las pruebas): se ejecuta sin ventana y termina solo mediante `quit(0)`.

### 🛠️ Práctica

En la Terminal:

```bash
tools/bake_region.sh
```

El registro debe mostrar una línea por lugar, una línea por sendero, y terminar con `Cuisson terminée en … s` (cocción terminada en … s). Las líneas de sendero tienen esta forma:

```
  sentier Montée des Alpages         4.1 km  D+  601 m  D-    4 m
```

Comprueba después las fechas de los archivos: `ls -la game/data/regions/vallee_mickair/` debe mostrar archivos modificados hace un momento.

### ✏️ Ejercicio

**Cambia la semilla y vuelve a cocer.**

1. En `region_generator.gd`, sustituye `const SEED := 4242` por `const SEED := 1789`.
2. Ejecuta `tools/bake_region.sh`. Observa las advertencias si aparecen (`push_warning`, `push_error`): un lugar puede dejar de encontrar una pendiente de despegue, o un sendero puede volverse imposible.
3. Ejecuta `tools/run_tests.sh`: la prueba de coherencia debe seguir pasando (los archivos y el generador vuelven a coincidir), y la prueba `sentiers : tous les lieux non secrets sont reliés` indica si la nueva región sigue siendo transitable.
4. Vuelve a `4242` y vuelve a cocer para recuperar la región de referencia.

Reflexión: ¿por qué la cocción no cambia el código de `game/src/`? Porque el juego solo lee los datos: la región es un dato, no una regla.

---

## d. Los senderos con A\*: rejilla, costes, suavizado

### 🧠 Explicación

**El problema.** Un sendero señalizado es un camino que evita las pendientes pronunciadas, rodea los lagos y sube en zigzag. Hace falta un algoritmo de **búsqueda de caminos** sobre una rejilla: es **A\*** (A estrella). Godot ofrece la clase `AStarGrid2D`: una rejilla de celdas, cada una transitable o no, con un coste.

El código de la cocción (`game/tools/bake_region.gd`, función `_trace_trails`) construye esta rejilla.

```gdscript
var gn := (hf.n - 1) / PATH_STEP + 1
var astar := AStarGrid2D.new()
astar.region = Rect2i(0, 0, gn, gn)
astar.diagonal_mode = AStarGrid2D.DIAGONAL_MODE_ALWAYS
astar.default_compute_heuristic = AStarGrid2D.HEURISTIC_OCTILE
astar.default_estimate_heuristic = AStarGrid2D.HEURISTIC_OCTILE
```

- `PATH_STEP := 2`: una celda de la rejilla de búsqueda equivale a 2 celdas del relieve, es decir **50 m**. La red es más grosera que el relieve, lo que acelera la búsqueda sin perjudicar el trazado: el suavizado (más abajo) redondea los codos.
- `DIAGONAL_MODE_ALWAYS`: se puede ir en diagonal, como un caminante que corta por lo más corto.
- `HEURISTIC_OCTILE`: la estimación de la distancia restante, adaptada a un desplazamiento en diagonal.

**Las celdas prohibidas.** Una celda es **sólida** (infranqueable) si:

```gdscript
if h < RegionGenerator.LAKE_LEVEL + 1.0 or s > TRAIL_MAX_SLOPE or gi < 4 or gj < 4 or gi > gn - 5 or gj > gn - 5:
	astar.set_point_solid(cell, true)
```

Tres razones: está en el agua (`h` por debajo del nivel del lago, más 1 m), es demasiado empinada (`s > 0.85`, unos 40°), o está a menos de 4 celdas (200 m) del borde de la región.

**Los costes.** Las demás celdas tienen un **peso** que depende de la pendiente:

```gdscript
astar.set_point_weight_scale(cell, 1.0 + 40.0 * s * s)
```

Una celda llana cuesta 1. Una pendiente del 10 % (`s = 0,1`) cuesta `1 + 40 × 0,01 = 1,4`. Una pendiente del 30 % (`s = 0,3`) cuesta `1 + 40 × 0,09 = 4,6`. El coste crece con el **cuadrado** de la pendiente: una pendiente suave se cruza casi gratis, una pendiente empinada cuesta muy cara. Eso hace que el sendero zigzaguee. La cifra `40` es un ajuste: es la que modificaremos en el ejercicio.

**Los extremos.** Una cumbre o un despegue suele estar en medio de una pendiente pronunciada, rodeado de celdas prohibidas. El código abre un paso en un radio de 300 m (6 celdas) alrededor de cada extremo: se vuelven transitables, con un peso alto (`60`), para que el sendero solo pase por ahí si es necesario.

```gdscript
var cells := astar.get_id_path(ca, cb)
```

`get_id_path` devuelve la lista de celdas, desde la salida hasta la llegada.

**Suavizado de Chaikin.** La lista de celdas da una línea quebrada, con ángulos rectos o de 45°. El **suavizado de Chaikin** redondea esos ángulos: en cada pasada, cada segmento `AB` se sustituye por dos puntos, situados a un cuarto y a tres cuartos del segmento. Bastan dos pasadas.

```gdscript
func _chaikin(pts: PackedVector2Array) -> PackedVector2Array:
	var out := PackedVector2Array([pts[0]])
	for k in pts.size() - 1:
		out.append(pts[k].lerp(pts[k + 1], 0.25))
		out.append(pts[k].lerp(pts[k + 1], 0.75))
	out.append(pts[pts.size() - 1])
	return out
```

Esquema indicativo de un codo (el punto de ángulo `B` queda «cortado»):

```
   Línea quebrada de la rejilla              Tras una pasada de Chaikin

   A ●━━━━━━━━━━━━━━━━● B                    A ●━━━━━━━━━━━━●  ╲
                       ┃                                        ●  ← a ¾ de AB
                       ┃                                      ╱
                       ● C                                 ●  C
```

(Esquema indicativo: los puntos exactos son los de la fórmula `A + ¼·(B − A)` y `A + ¾·(B − A)`.)

**Remuestreo.** Tras el suavizado, los puntos no están espaciados de forma regular. `_resample(…, 20.0)` recorre el sendero y coloca un punto **cada 20 m** a lo largo de la línea. Estos son los puntos que se guardan en `region.json`, y los que sirven para el render y para el cálculo de la ruta.

```gdscript
pts = _resample(_chaikin(_chaikin(pts)), 20.0)
```

**Estadísticas.** `_trail_stats` recorre los puntos y calcula la longitud, el desnivel positivo (D+) y el negativo (D−), a partir de las altitudes del relieve. Es lo que se escribe en el registro y lo que se muestra en el mapa.

### 🛠️ Práctica

1. En `game/data/regions/vallee_mickair/region.json`, busca el sendero `"id": "alpages"`. Allí encontrarás `length_m`, `ascent_m` y `descent_m` (4 086, 601 y 4 m), y la lista `points`.
2. Vuelve a ejecutar `tools/bake_region.sh` y compara la línea `sentier Montée des Alpages` con esos tres valores: deben coincidir.
3. Abre `game/tools/bake_region.gd` y localiza `TRAIL_MAX_SLOPE` y `PATH_STEP`.

### ✏️ Ejercicio

**Cambia el peso de las pendientes y compara.**

1. En `game/tools/bake_region.gd`, sustituye `1.0 + 40.0 * s * s` por `1.0 + 80.0 * s * s`.
2. Ejecuta `tools/bake_region.sh` y anota los D+ de cada sendero.
3. Resultado esperado: los números cambian. Un peso mayor para las pendientes empuja al algoritmo hacia pendientes más suaves, por lo que a menudo el camino es más largo. El D+ puede subir o bajar: precisamente eso debe mostrarte la comparación.
4. Vuelve a `40.0`, vuelve a cocer y comprueba que los valores regresan a 601 m.

---

## e. `Heightfield`: la altitud exacta, triángulo a triángulo

### 🧠 Explicación

`Heightfield` (`game/src/sim/heightfield.gd`) es la **rejilla de altitudes** de una región: una tabla de `n × n` números. Es la «verdad del terreno»: la simulación y el render la usan ambos.

Una rejilla solo da las altitudes **en los puntos**. Entre dos puntos hace falta una **interpolación**: un valor calculado a partir de los puntos vecinos. La elección de la interpolación importa, porque la malla que se muestra está hecha de triángulos, y el caminante debe apoyar los pies **sobre el triángulo que se ve**, no al lado.

Cada celda cuadrada de la rejilla se divide en dos triángulos, siempre en el mismo sentido:

```
  a(i,j) ──── b(i+1,j)
    │       ╱  │
    │    ╱     │
  c(i,j+1) ── d(i+1,j+1)

  Triángulo 1: (a, b, c)        Triángulo 2: (b, d, c)
```

La función `height_at` determina en qué triángulo está el punto `(x, z)`, y después interpola linealmente sobre ese triángulo:

```gdscript
func height_at(x: float, z: float) -> float:
	var fx := clampf((x - origin_x) / spacing, 0.0, n - 1.0001)
	var fz := clampf((z - origin_z) / spacing, 0.0, n - 1.0001)
	var i := int(fx)
	var j := int(fz)
	var u := fx - i
	var v := fz - j
	var a := data[j * n + i]
	var b := data[j * n + i + 1]
	var c := data[(j + 1) * n + i]
	if u + v <= 1.0:
		return a + (b - a) * u + (c - a) * v
	var d := data[(j + 1) * n + i + 1]
	return d + (c - d) * (1.0 - u) + (b - d) * (1.0 - v)
```

- `u` y `v` son la posición del punto dentro de la celda, entre 0 y 1.
- Si `u + v ≤ 1`, el punto está en el triángulo `(a, b, c)`: se combinan `a`, `b` y `c`.
- Si no, está en `(b, d, c)`: se combinan `d`, `c` y `b`, partiendo de `d`.

**¿Por qué tanta precisión?** Tres razones.

1. **Los vértices son exactos.** En los puntos de la rejilla, `height_at` devuelve el valor almacenado. La prueba `heightfield : altitudes exactes aux sommets` lo verifica (en español: altitudes exactas en los vértices).
2. **La interpolación es continua**, incluso sobre la diagonal que separa los dos triángulos. La prueba `continu sur la diagonale` lo verifica comparando dos puntos situados a ambos lados.
3. **La malla mostrada coincide.** El render (parte f) corta las celdas en el mismo sentido. Si la simulación usara otra interpolación (por ejemplo, bilineal suave), el caminante flotaría o se hundiría unos centímetros en las pendientes.

**La pendiente.** `gradient(x, z)` devuelve la pendiente del triángulo bajo el punto, como vector `(dh/dx, dh/dz)`, **sin unidad**: 1.0 = 45°. Es lo que sirve para la velocidad de marcha (función de Tobler, parte k) y para la colocación de los lugares.

```gdscript
func gradient(x: float, z: float) -> Vector2:
	# … mêmes calculs de cellule que height_at …
	if u + v <= 1.0:
		return Vector2(b - a, c - a) / spacing
	var d := data[(j + 1) * n + i + 1]
	return Vector2(d - c, d - b) / spacing
```

El gradiente es constante en cada triángulo: es la pendiente exacta del plano que sostiene el triángulo.

**La normal** (`normal_index`) es otra cuestión: sirve para la iluminación, y se calcula **en el punto de la rejilla**, por diferencias centradas. Está suavizada, así que difiere ligeramente de la pendiente exacta: es intencionado, para que la luz no muestre facetas demasiado duras.

### 🛠️ Práctica

Ejecuta `tools/run_tests.sh` y localiza las tres líneas:

```
  OK   heightfield : altitudes exactes aux sommets
  OK   heightfield : continu sur la diagonale (…)
  OK   heightfield : pente du triangle (…)
```

La prueba de continuidad usa los puntos `(4.999, 5.0)` y `(5.001, 5.0)`, a ambos lados de la diagonal de la celda.

### ✏️ Ejercicio

**Calcula la altitud a mano y después verifícala.**

Con los datos de prueba del archivo (`[0, 10, 20, 5, 15, 40, 9, 3, 7]`, paso de 10 m):

1. Calcula a mano `height_at(5, 5)`. El punto está en el centro de la celda, cuyos vértices son `a = 0`, `b = 10`, `c = 5`: `u = v = 0,5`, así que `u + v ≤ 1` y el resultado es `a + (b − a)·u + (c − a)·v = 7,5`.
2. Calcula igualmente `height_at(15, 15)`: la celda tiene vértices `a = 15`, `b = 40`, `c = 3`, `d = 7`, con `u = v = 0,5`. Resultado esperado: `15 + 12,5 − 6 = 21,5`.
3. Añade temporalmente en `test_region.gd`, dentro de `test_heightfield_exact`, la línea `check.call(absf(hf.height_at(5.0, 5.0) - 7.5) < 0.01, "ejercicio : centro de celda")`.
4. Ejecuta `tools/run_tests.sh`: la línea debe mostrar `OK`. Sustituye `7.5` por `8.0`: debe mostrar `FAIL`, con código de salida `1`.
5. Elimina la línea añadida.

Reflexión: ¿por qué la prueba de pendiente `gradient` verifica `Vector2(1.0, 0.5)` para el punto `(2, 2)`? Porque en la pequeña rejilla de prueba, el triángulo `(a, b, c)` tiene como pendientes `(b − a)/10 = 1.0` y `(c − a)/10 = 0.5`.

---

## f. Terreno en teselas, niveles de detalle y faldones

### 🧠 Explicación

**El problema.** La región tiene 923 521 puntos. Si se construye una sola malla, se dibujan 1,8 millones de triángulos en cada imagen: demasiado para un navegador. Pero no hace falta todos los triángulos: los que están lejos de la cámara pueden ser más grandes.

**La solución: teselas y LOD.** El terreno se divide en **15 × 15 teselas** (`CHUNK_CELLS := 64` celdas, es decir 1,6 km de lado). Cada tesela tiene un **nivel de detalle** (LOD, *Level of Detail*) que depende de su distancia a la cámara. El LOD n conserva una celda de cada `2^n`: una de cada dos, una de cada cuatro, etc.

| LOD | Paso de las celdas | Celdas por tesela | Triángulos por tesela | Usado a partir de |
|---|---|---|---|---|
| 0 | 25 m | 64 × 64 | 8 192 | 0 m (distancia < 2 400 m) |
| 1 | 50 m | 32 × 32 | 2 048 | 2 400 m |
| 2 | 100 m | 16 × 16 | 512 | 4 800 m |
| 3 | 200 m | 8 × 8 | 128 | 9 000 m |
| 4 | 400 m | 4 × 4 | 32 | 15 000 m |

Los umbrales están en `LOD_DISTANCES`: `[2400.0, 4800.0, 9000.0, 15000.0]`. La distancia de una tesela no es solo horizontal: `_chunk_distance` añade la mitad de la altura de vuelo sobre el suelo. Visto desde arriba, el detalle importa menos, así que un piloto en altura ve teselas más gruesas a igual distancia.

```gdscript
func _chunk_distance(k: int, focus: Vector3) -> float:
	# … distancia horizontal al rectángulo de la tesela …
	var dy := maxf(focus.y - ground, 0.0) * 0.5
	return Vector3(dx, dy, dz).length()
```

**El presupuesto de reconstrucción.** Cambiar de LOD exige reconstruir la malla de una tesela. Ese cálculo es caro, así que se hacen como máximo **tres por imagen** (`rebuilds_per_frame = 3`). Las teselas más cercanas van primero: `todo.sort()` ordena por distancia, y `todo.slice(0, budget)` conserva las primeras. Al arrancar, todo se construye de golpe (`update_lods(focus, 1 << 20)`), durante la pantalla de carga.

**Los faldones.** Dos teselas vecinas pueden tener LOD distintos. Sus bordes no coinciden, y aparecen **grietas**. Para ocultarlas, se añade bajo cada borde un **faldón**: una franja vertical que baja unos metros.

```
 vista de lado, en la unión de dos teselas de LOD distinto

   tesela LOD 0           tesela LOD 1
   ●─●─●─●─●─●─●─●─●─●─●─●─●  ← borde fino (25 m)
   │ │ │ │ │ │ │ │ │ │ │ │ │
   │ │ │ │ │ │ │ │ │ │ │ │ │  faldón: franja vertical, 23 m
   ●─●─●─●─●─●─●─●─●─●─●─●─●  ← vértices duplicados, bajados
```

La altura del faldón vale `8 + paso × 25 × 0,6` metros: 23 m en LOD 0, 248 m en LOD 4. Es más alto cuando el paso es grande, porque las diferencias entre teselas también lo son.

```gdscript
var skirt := 8.0 + step * hf.spacing * 0.6
```

**En LOD 0, la malla es exacta.** Los triángulos del LOD 0 siguen exactamente el corte de `Heightfield` (parte e): `indices[t] = ia; indices[t + 1] = ib; indices[t + 2] = ic`, luego `ib, id, ic`. Los pies del caminante tocan, por tanto, el suelo mostrado. En los niveles más gruesos, el suelo se separa unos metros de la simulación: se acepta, porque el caminante solo se acerca a las teselas de LOD 0 y 1.

**El relieve lejano.** `far_terrain.gd` construye **una sola malla** para todo lo que está más allá de la región: una rejilla de 241 × 241 puntos, espaciados 400 m, sobre ±48 km. Las celdas que están **dentro** de la región se omiten (`continue`), puesto que la región tiene su propio terreno detallado. La unión con la región queda oculta por los faldones del terreno regional (parte f), que bajan bajo sus bordes.

```gdscript
var inside := x0 >= r0.x and z0 >= r0.y and x0 + far.spacing <= r1.x and z0 + far.spacing <= r1.y
if inside:
	continue
```

### 🛠️ Práctica

1. En `terrain_chunks.gd`, localiza `const LOD_DISTANCES` y `const CHUNK_CELLS := 64`.
2. Inicia el juego (`tools/godot.sh --path game`) y pulsa **Esc** y luego **Salir desde…**: al principio, la cámara está en vista general.
3. El registro de carga muestra el número de árboles. Para ver el número de triángulos, ejecuta el banco de pruebas (parte q): muestra `tris_terrain=…` cada segundo.

### ✏️ Ejercicio

**Modifica la distancia de detalle.**

1. En `terrain_chunks.gd`, sustituye `const LOD_DISTANCES: Array[float] = [2400.0, 4800.0, 9000.0, 15000.0]` por `[1200.0, 2400.0, 4500.0, 7500.0]`.
2. Inicia el juego y camina: el LOD 0 solo dura 1,2 km alrededor del caminante.
3. En el banco de pruebas (`--bench`, parte q), el número `tris_terrain` debe bajar de forma notable, porque las teselas lejanas pasan antes a un LOD alto.
4. Vuelve a la línea original. Compara la calidad visual: las pendientes se vuelven facetadas a unos cientos de metros, es el precio a pagar.

---

## g. El shader del terreno regional

### 🧠 Explicación

El terreno de la región no tiene texturas: todo se **calcula** en el shader `game/shaders/terrain_region.gdshader`. Es intencionado: no hay archivos de imagen que descargar, y el render sigue siendo ligero (ADR-007). El shader decide el color de cada píxel en función de la **altitud** (`h`), de la **pendiente** (`slope`) y de una **máscara de bosque** leída de una textura.

El shader está escrito en un **GLSL** simplificado, interpretado por Godot. Empieza por los uniformes, es decir, los parámetros que el código GDScript ajusta:

```glsl
uniform float lake_level = 452.0;
uniform float tree_line = 1750.0;
uniform float snow_line = 2850.0;
uniform sampler2D forest_mask : filter_linear, repeat_enable;
uniform vec3 region_rect = vec3(-12000.0, -12000.0, 24000.0); // origen x, z, tamaño
```

`region_rect` indica dónde está la región en el mundo. `forest_mask` es la textura creada a partir de `forest.u8` (`game/scenes/game/game.gd`, función `_build_world`).

**El ruido.** Tres versiones del ruido de valor (`vnoise`) a tres escalas: `big` (manchas grandes), `mid` (formas medias), `fine` (detalles). La variable `var` mezcla estos tres ruidos. Desplaza los umbrales de altitud y de pendiente, para que las fronteras entre capas nunca sean líneas rectas.

**Las capas**, de la más baja a la más alta:

| Capa | Dónde | Cómo |
|---|---|---|
| Pradera | en todas partes | verde (`meadow`) modulado por el ruido |
| Campos | fondo del valle, pendiente suave, hasta unos 260 m sobre el lago (degradado de 120 a 260 m) | un tablero de parcelas (celdas de 120 × 80 m), tres tonos elegidos por `hash` |
| Sotobosque | piso forestal, `forest_mask` > 0,35-0,6 | verde muy oscuro (`forest_floor`) |
| Pastos de altura | por encima del límite de los árboles (1 650-1 950 m) | verde-pardo (`alpine`) |
| Pedregal | pendientes de 0,30 a 0,42 | gris (`scree`) |
| Roca | pendientes de 0,45 a 0,6 | pardo-gris (`rock`) |
| Nieve | hacia 2 850 m, y solo donde la pendiente la retiene | blanco (`snow`) |
| Orilla | a ras del lago (a menos de 3 m) | pedregal claro |

El campo de parcelas es un tablero deformado: `floor(world_pos.xz / vec2(120.0, 80.0) + …)`. Cada celda recibe un tono al azar gracias a `hash(cell)`. La cuadrícula sigue siendo legible desde el cielo, lo que ayuda a orientarse en vuelo (Hito 2).

**La máscara de bosque.** Es el vínculo entre el suelo y los árboles. El shader lee la densidad en el punto del mundo:

```glsl
float density = texture(forest_mask, (world_pos.xz - region_rect.xy) / region_rect.z).r;
```

Las coordenadas del mundo se llevan al intervalo `[0, 1]` restando el origen y dividiendo por el tamaño de la región. El valor leído (de 0 a 1) indica si el suelo es forestal. Los árboles se colocan con **el mismo** valor (parte h): el suelo oscuro y los árboles coinciden.

**La nieve** combina altitud y pendiente: se mantiene en las caras poco inclinadas, y resbala en las pendientes fuertes.

```glsl
float snow_amt = smoothstep(snow_line - 150.0, snow_line + 150.0, h + var * 300.0)
		* (1.0 - smoothstep(0.42, 0.62, slope));
```

El ruido `var * 300.0` desplaza el umbral de altitud algunos cientos de metros: el límite de la nieve no es una curva de nivel perfecta.

Por último, la orilla es una capa final, por encima de todo lo demás: `c = mix(c, scree * 1.1, 1.0 - smoothstep(lake_level + 0.5, lake_level + 3.0, h));`.

### 🛠️ Práctica

1. Abre `game/shaders/terrain_region.gdshader` y localiza las líneas `uniform`: son los parámetros que el juego puede ajustar sin tocar el código del shader.
2. En `game/scenes/game/game.gd`, función `_build_world`, localiza los tres `set_shader_parameter`: `lake_level`, `forest_mask`, `region_rect`.
3. Inicia el juego y mira el fondo del valle desde la vista general: debes ver las parcelas en tablero.

### ✏️ Ejercicio

**Baja la línea de nieve.**

1. En `game/scenes/game/game.gd`, añade una línea después de `mat.set_shader_parameter("lake_level", region.lake_level)`: `mat.set_shader_parameter("snow_line", 3000.0)`.
2. Inicia el juego y sitúate en el Pico del Cumulus (3 090 m) a través del mapa.
3. La cima debe teñirse de nieve de forma menos intensa que antes: la nieve solo cubre la parte alta, porque el límite ha subido a 3 000 m.
4. Elimina la línea añadida para volver al valor de referencia (2 850 m en el shader).

---

## h. El bosque en MultiMesh, coherente con el suelo

### 🧠 Explicación

Una región tiene miles de árboles: unos 17 500 en total (ADR-015). Dibujarlos uno a uno costaría otras tantas llamadas de dibujo. Se usa un **MultiMesh** (ver el Hito 0, parte h) **por tesela**: cada tesela de 1,6 km tiene su propio lote de árboles, dibujado en una sola llamada.

El modelo de árbol es una **conífera de bajo polígono** de unos 40 triángulos: un tronco y dos pisos de conos (`_tree_mesh`). Combina dos materiales: el tronco pardo, y las hojas teñidas **por instancia**, gracias a `vertex_color_use_as_albedo` y `use_colors = true`: cada árbol tiene su propio tono.

La colocación es **determinista**: cada tesela tiene una semilla derivada de su índice, `rng.seed = 1000003 * (cj * per_side + ci) + 17`. El mismo mundo produce siempre los mismos árboles, aunque se reinicie el juego.

Para cada uno de los 650 intentos por tesela (`CANDIDATES_PER_CHUNK`), se elige una posición al azar, y solo se conserva si cumple cuatro reglas:

| Regla | Código | Por qué |
|---|---|---|
| Ni en el agua ni en la orilla | `h < region.lake_level + 40.0` → descartado | sin árboles en el lago |
| Por debajo del límite de los árboles | `h > TREE_LINE - 80.0 + keep * 150.0` → descartado | el límite varía entre 1 670 y 1 820 m |
| No demasiado empinada | `hf.gradient(x, z).length() > 0.65` → descartado | sin árboles en las paredes (unos 33°) |
| Dentro del bosque | `region.forest_density(x, z) < 0.45 + keep * 0.25` → descartado | la **misma** máscara que el shader |

La regla más importante es la última. Une los árboles con el suelo: `region.forest_density` lee el mismo `forest.u8` que `terrain_region.gdshader`. Un claro dibujado en el suelo (sin árboles) es un claro cocido, y por tanto verdadero en todas partes.

El color de cada árbol baja un poco con la altitud: los árboles de altura son más oscuros y azulados (abetos, alerces).

```gdscript
var alt := clampf((h - 600.0) / 1200.0, 0.0, 1.0)
colors.append(Color(0.75 + tint - alt * 0.1, 0.95 + tint, 0.8 + alt * 0.1))
```

Cada MultiMesh recibe `visibility_range_end = VISIBLE_RANGE` (7 000 m): más allá, el motor ya no dibuja la tesela. Es el mismo principio que el LOD, aplicado a los árboles, que son demasiado pequeños para verse de lejos.

```gdscript
mmi.visibility_range_end = VISIBLE_RANGE
mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
```

Los árboles no proyectan sombra: el coste sería elevado, y la sombra del terreno basta.

### 🛠️ Práctica

1. En `game/src/world/scenery/forest.gd`, localiza `TREE_LINE`, `CANDIDATES_PER_CHUNK` y `VISIBLE_RANGE`.
2. Inicia el juego: en la consola (la salida de la Terminal), la línea `Région chargée en … ms (… arbres)` da el número de árboles colocados.
3. Camina por un bosque y observa el borde: el suelo oscuro y los árboles deben detenerse en el mismo lugar.

### ✏️ Ejercicio

**Baja el límite de los árboles.**

1. En `forest.gd`, sustituye `const TREE_LINE := 1750.0` por `const TREE_LINE := 1500.0`.
2. Inicia el juego: la línea `Région chargée … (… arbres)` debe mostrar un número menor que antes.
3. Atención: el shader tiene su propio límite (`tree_line` en `terrain_region.gdshader`, fijado en 1750). Los dos ya no coinciden: hay zonas de suelo oscuro sin árboles entre 1 500 y 1 750 m. Es un buen ejemplo de lo que ocurre cuando dos partes del código describen lo mismo en dos sitios distintos.
4. Vuelve a poner 1750.0 en `forest.gd`.

---

## i. Los senderos en pantalla: cinta, balizas, postes

### 🧠 Explicación

**La cinta.** Un sendero se dibuja como una **cinta**: una franja de triángulos que sigue la línea del sendero, con 1,2 m de ancho (`HALF_WIDTH := 0.6`, a ambos lados de la línea). `trails_view.gd` la construye punto a punto, con un paso de 4 m (`RIBBON_STEP`), leyendo la altura del suelo bajo cada punto.

```gdscript
var tangent := (b - a).normalized()
var side := Vector2(-tangent.y, tangent.x)
for s: float in [-1.0, 1.0]:
	var q := p + side * HALF_WIDTH * s
	verts.append(Vector3(q.x, hf.height_at(q.x, q.y) + LIFT, q.y))
```

Para cada punto, la dirección de marcha es `tangent`; `side` es la perpendicular. Los dos vértices del borde se sitúan a `HALF_WIDTH` a cada lado. `LIFT` (8 cm) los levanta un poco sobre el suelo.

**El problema del z-fighting.** La cinta y el terreno están casi en el mismo lugar. Cuando dos superficies coinciden, la GPU no sabe cuál está delante: alterna, y se ven píxeles que parpadean. Es el **z-fighting**. Los 8 cm de `LIFT` no bastan a 1 km, donde la precisión del búfer de profundidad es baja.

**El truco del desplazamiento hacia la cámara.** El shader `trail.gdshader` acerca cada vértice a la cámara un 0,15 % de su distancia:

```glsl
vec3 to_cam = CAMERA_POSITION_WORLD - VERTEX;
VERTEX += to_cam * 0.0015;
```

A 1 km, la cinta avanza 1,5 m hacia la cámara: siempre gana la prueba de profundidad, incluso lejos. Es un desplazamiento **relativo**, así que pasa desapercibido de cerca y es eficaz de lejos.

**El descarte a partir de 2,3 km.** El fragment shader elimina los píxeles demasiado lejanos: `if (length(VERTEX) > fade_end) { discard; }`, con `fade_end = 2300.0`. Más allá, el terreno se dibuja con un nivel de detalle más grueso, y la cinta flotaría o se hundiría. Mejor no dibujarla.

**La trampa de la cinta negra.** Al principio, la cinta aparecía **negra**. La causa: el shader usa `cull_disabled`, es decir, dibuja las dos caras de un triángulo. Ahora bien, Godot invierte la normal de una cara vista por detrás. Si el orden de los vértices hace que el triángulo se vea «al revés» desde el cielo, su normal apunta hacia el suelo, la iluminación no le llega y se vuelve negro. La corrección está en el orden de los índices:

```gdscript
# Ordre des sommets choisi pour que la face avant regarde le ciel
# (avec cull_disabled, Godot inverse la normale des faces arrière → noir).
indices.append_array([base - 2, base, base - 1, base - 1, base, base + 1])
```

Este comentario está en el código. La lección: **con `cull_disabled`, el orden de los vértices sigue importando**, aunque se vean las dos caras.

**Las balizas.** Cada 150 m (`POST_EVERY`), un pequeño **piquete** con franja blanca y roja se coloca junto al sendero, a 1,3 m del trazado. Se dibujan en un único MultiMesh (`_build_posts`): tres cajas por piquete, cada una con su material (madera, franja blanca, franja roja). Más allá de unos 600 m, desaparecen en **degradado punteado** (`DISTANCE_FADE_PIXEL_DITHER`): el motor dibuja puntos cada vez más escasos, sin transparencia, lo que sigue siendo compatible con WebGL 2.

**Los postes indicadores.** Un poste amarillo se coloca al inicio y al final de cada sendero, con una placa por dirección. Cada placa indica el destino y el tiempo de marcha. La placa se orienta hacia el destino:

```gdscript
plate.rotation.y = atan2(-dir.y, dir.x)  # la plaque pointe vers la destination
```

El texto es un `Label3D`: un texto en 3D que se lee de frente. Su tamaño se ajusta con `pixel_size`. El ancho de la placa depende del número de caracteres: `0.3 + text.length() * 0.062`. Los postes solo son visibles hasta 250 m (`visibility_range_end = 250.0`): más allá, el texto sería ilegible.

**El tiempo de marcha: norma DIN 33466.** El tiempo que muestran los paneles sigue la norma alemana DIN 33466, usada por los clubes alpinos: 4 km/h en llano, 300 m/h de subida, 500 m/h de bajada. El tiempo es el mayor de los dos (llano y desnivel) más la mitad del menor:

```
t_llano    = longitud / 4 km/h
t_desnivel = D+ / 300 m/h  +  D- / 500 m/h
t = max(t_llano, t_desnivel) + min(t_llano, t_desnivel) / 2
```

Ejemplo real: el sendero «Montée des Alpages» mide 4,086 km, con D+ de 601 m y D− de 4 m.

- `t_llano` = 4,086 / 4 = 1,022 h;
- `t_desnivel` = 601 / 300 + 4 / 500 = 2,003 + 0,008 = 2,011 h;
- `t` = 2,011 + 1,022 / 2 = 2,522 h, es decir 151 min.

`format_duration` redondea a 5 minutos, como los paneles: 150 min, mostrado como «2 h 30». La prueba `temps DIN 33466 : 4 km / D+ 600 m = 2 h 30` verifica lo mismo.

### 🛠️ Práctica

1. En `game/src/world/scenery/trails_view.gd`, localiza `HALF_WIDTH`, `POST_EVERY`, y la función `hiking_time_hours` en `trail_network.gd`.
2. Inicia el juego y camina por el sendero de la Montée des Alpages (tecla M, clic en Saint-Aile y después **Seguir el sendero señalizado**). Localiza las balizas rojas y blancas y, a la llegada, el poste amarillo.
3. En Python, verifica el cálculo DIN:

```bash
python3 -c "L=4.086; Dp=601; Dm=4; th=L/4; tv=Dp/300+Dm/500; print(round((max(th,tv)+min(th,tv)/2)*60), 'min')"
```

Resultado esperado: `151 min`.

### ✏️ Ejercicio

**Ensancha la cinta.**

1. En `trails_view.gd`, sustituye `const HALF_WIDTH := 0.6` por `const HALF_WIDTH := 1.0`.
2. Inicia el juego y camina por un sendero: la cinta mide ahora 2 m de ancho.
3. Observa el efecto sobre el z-fighting: la cinta es más ancha, así que sus bordes parpadean menos.
4. Vuelve a `0.6`.

---

## j. Repères: pueblos, mangas de viento, cruces, nombres

### 🧠 Explicación

El mundo tiene cuatro tipos de referencias, gestionados por `game/src/world/scenery/landmarks.gd`: los **pueblos**, las **mangas de viento** (en los despegues y aterrizajes), las **cruces** (en las cumbres) y los **nombres** flotantes. Todo está hecho con primitivas: cajas, cilindros, prismas. Ningún archivo externo.

**Los pueblos.** Cada pueblo es un MultiMesh de **34 casas** (`while xforms.size() < 34`), colocadas al azar en un disco de 25 a 345 m alrededor del centro. Una casa solo se acepta si:

- el terreno es casi llano (pendiente inferior a 0,18);
- no está en el lago;
- está a más de 9 m de un sendero (`trails.distance_to_trail(q.x, q.y) < 9.0`);
- está a más de 20 m de las demás casas.

El sorteo es determinista: `rng.seed = hash(p["id"])`. El mismo pueblo tiene siempre las mismas casas.

El **color** de cada casa se sortea entre cuatro tonos claros, gracias a `set_instance_color` (el mismo mecanismo que para los árboles).

La orientación de una casa viene dada por la pendiente: `var yaw := atan2(g.x, g.y)`. El eje largo de la casa (su eje z, 12 m) se alinea con la **línea de máxima pendiente**. El comentario del código dice «cumbrera paralela a las curvas de nivel»: hay una diferencia entre el comentario y el comportamiento real, señalada en el informe de redacción.

La **iglesia** se coloca aparte, en el centro del pueblo, con una nave (una caja) y un campanario puntiagudo (un cilindro de cuatro caras, `radial_segments = 4`). Está desplazada `(-30, 0, -20)`.

**Las mangas de viento.** Una manga es un mástil blanco de 6 m, rematado por un cono naranja truncado, inclinado 60° para quedar «caída»: el viento es débil (el viento real llega en el Hito 3). En el despegue, la manga se coloca **aguas abajo**: cuelga hacia el valle, a 15 m del punto de despegue (`pos + _downslope(p) * 15.0`).

**Las cruces de las cumbres.** Una cruz de madera, de 4 m de alto y 2 m de brazos. Es visible hasta 2 km, y su nombre sigue legible hasta 6 km (`6000.0` en `landmarks.gd`).

**Los nombres.** Cada lugar lleva un `Label3D` con contorno negro:

```gdscript
l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
l.fixed_size = true  # taille constante à l'écran, lisible de loin
l.pixel_size = 0.0009 * scale_k
```

- `BILLBOARD_ENABLED`: el texto siempre mira hacia la cámara;
- `fixed_size`: su tamaño en pantalla no depende de la distancia. Un nombre sigue siendo legible a 6 km, como a 100 m;
- `visibility_range_end`: el nombre desaparece más allá de un alcance (9 km para un pueblo, 2,5 km para un despegue).

### 🛠️ Práctica

1. En `landmarks.gd`, localiza `while xforms.size() < 34` y el parámetro `rng.seed = hash(p["id"])`.
2. Inicia el juego y elige Saint-Aile en el menú (**Esc**, luego **Salir desde…**). El pueblo está bajo tus pies: el sendero del fondo del valle lo atraviesa.
3. Desde la vista general, localiza el pueblo de Port-Thermique, a orillas del lago: sus casas están en la orilla llana.

### ✏️ Ejercicio

**Amplía el pueblo de Saint-Aile.**

1. En `landmarks.gd`, sustituye `while xforms.size() < 34 and tries < 900:` por `while xforms.size() < 60 and tries < 2000:`.
2. Inicia el juego y elige Saint-Aile: el número de casas pasa de 34 a unas 60, si el terreno lo permite.
3. Si el pueblo sigue siendo pequeño, es que falta espacio: las pendientes y los senderos reducen los lugares libres. Aumenta el radio (`sqrt(rng.randf()) * 320.0 + 25.0`) para ver el efecto.
4. Restaura los valores originales.

---

## k. El caminante (`Walker`): velocidad, pendiente, fatiga, itinerario

### 🧠 Explicación

El caminante es una **simulación pura** (`game/src/sim/walker.gd`): un objeto `RefCounted` sin nodo, que avanza únicamente mediante `step(dt)` a paso fijo, igual que el piloto del Hito 0. No lee el teclado ni la pantalla: el juego le asigna una dirección (`input_dir`) antes de cada tick. Tampoco sabe si se muestra: la vista (`HikerView`) solo lo lee.

**La velocidad: la función de Tobler.** En senderismo, la velocidad depende de la pendiente. Waldo Tobler publicó en 1993 una función ajustada con mediciones reales:

```
v (km/h) = 6 · exp(−3,5 · |S + 0,05|)
```

donde `S` es la pendiente **en el sentido de la marcha** (positiva al subir, negativa al bajar). El código la escribe en m/s:

```gdscript
static func tobler_speed(s: float) -> float:
	return 6.0 * exp(-3.5 * absf(s + 0.05)) / 3.6
```

Los valores (calculados con la fórmula, pendiente en grados, marcha realista, por sendero):

| Pendiente | S | Velocidad en sendero | Fuera de sendero (×0,75) | Corriendo (×1,8) |
|---|---|---|---|---|
| 0° (llano) | 0 | 5,0 km/h | 3,8 km/h | 9,1 km/h |
| +5° (subida) | 0,087 | 3,7 km/h | 2,8 km/h | 6,7 km/h |
| −5° (bajada) | −0,087 | 5,3 km/h | 4,0 km/h | 9,5 km/h |
| +10° | 0,176 | 2,7 km/h | 2,0 km/h | 4,9 km/h |
| +17° | 0,306 | 1,7 km/h | 1,3 km/h | 3,1 km/h |
| +30° | 0,577 | 0,7 km/h | 0,5 km/h | 1,2 km/h |
| −30° (bajada empinada) | −0,577 | 0,9 km/h | 0,7 km/h | 1,7 km/h |

Lectura: el máximo se alcanza en una ligera bajada (`S = −0,05`, es decir unos −3°), a 6 km/h. El llano da 5 km/h; la subida al 17° da menos de 2 km/h. La prueba `Tobler : 5,04 km/h sur le plat` verifica el primer valor.

**Fuera de sendero y carrera.** Tobler propone un factor de 0,6 fuera de sendero. El juego toma 0,75 (`OFF_TRAIL_FACTOR`), porque el terreno alpino de hierba es menos difícil que las pistas del estudio. Correr multiplica la velocidad por 1,8 (`RUN_FACTOR`), pero consume mucha energía (ver más abajo). El modo de velocidad (realista, rápido, exprés) multiplica el conjunto: ×1, ×3 u ×8 (`Settings.WALK_SPEEDS`).

**Los bloqueos.** El caminante puede quedar bloqueado de tres formas, codificadas por la enumeración `Block`:

```gdscript
enum Block { NONE, STEEP, WATER, BORDER }
```

- **STEEP**: fuera de sendero, una pendiente de más de 45° no se sube (`grad.length() > MAX_CLIMB_GRADIENT` con `MAX_CLIMB_GRADIENT := 1.0`, y `s > 0.3`: se sube). Los senderos señalizados siempre son transitables: están acondicionados, con zigzags y escalones.
- **WATER**: el paso siguiente quedaría por debajo del nivel del lago, más 0,3 m. Se queda en el sitio.
- **BORDER**: se acerca a los bordes de la región (margen de 60 m).

El juego muestra un mensaje cuando se produce un bloqueo, como máximo cada 3 segundos (`_report_block` en `game.gd`).

**La fatiga.** Es una opción (`fatigue_enabled`). Una reserva de energía `energy` vale 1 al principio, y se vacía según el camino recorrido:

```gdscript
func _drain(dist: float, dh: float) -> void:
	var pack := 1.0 + (pack_kg - 8.0) / 25.0
	var run := 2.2 if input_run else 1.0
	var cost := dist / 50000.0
	if dh > 0.0:
		cost += dh / 1800.0 * pack
	else:
		cost += -dh / 8000.0
	energy = maxf(energy - cost * run, 0.0)
```

Lectura de la fórmula:

- el llano cuesta `distancia / 50 km`: 2 % por cada km;
- la subida cuesta `desnivel / 1 800 m`, multiplicado por el factor de mochila: con una mochila de 8 kg (`pack_kg`), el factor vale 1, y 1 800 m de D+ vacían la reserva;
- la bajada cuesta `desnivel / 8 000 m`: mucho menos, pero no es nulo;
- correr multiplica el coste por 2,2.

El factor de mochila vale `1 + (kg − 8) / 25`: con 15 kg vale 1,28, y la reserva se vacía tras 1 800 / 1,28 ≈ 1 406 m de D+.

La **recuperación** se produce parado: `energy = minf(energy + dt / 480.0, 1.0)`, es decir, el 100 % en 8 minutos.

Por debajo del 30 % de energía, la velocidad baja:

```gdscript
func fatigue_factor() -> float:
	if not fatigue_enabled or energy >= 0.3:
		return 1.0
	return 0.45 + 0.55 * energy / 0.3
```

Con 0 %, el factor vale 0,45: se camina a menos de la mitad de la velocidad normal.

**El seguimiento de itinerario.** `follow_route(path, target_id)` da al caminante una lista de puntos que seguir. En cada tick, `_route_direction` apunta al siguiente punto (4 m de tolerancia, 1 m para el último), y pasa al siguiente cuando lo alcanza. En cuanto das una dirección manual (más de 0,2 de longitud), el seguimiento se detiene: recuperas el control.

Cuando se alcanza el último punto, el caminante emite una señal:

```gdscript
signal arrived(poi_id: String)
```

`game.gd` la conecta a `_on_arrived`, que muestra el nombre del lugar y su altitud. Así la simulación se comunica con el resto del juego sin conocerlo.

### 🛠️ Práctica

1. En `walker.gd`, localiza `tobler_speed` y `_drain`. Recalcula a mano la velocidad al 10°: `6 · exp(−3,5 · |0,176 + 0,05|) / 3,6 ≈ 0,76 m/s`, es decir 2,7 km/h.
2. Inicia el juego, activa la fatiga (**Esc**, luego **Ajustes → Fatiga**) y camina por la Montée des Alpages: la barra de energía (HUD, abajo a la izquierda) debe bajar al subir, y volver a subir parado.
3. Prueba **Velocidad de marcha → Exprés**: el tiempo de marcha en el mapa disminuye, pero la energía se consume mucho más deprisa por segundo, porque cada segundo cubre ocho veces más distancia.

### ✏️ Ejercicio

**Ponte una mochila de 15 kg.**

1. En `game/scenes/game/game.gd`, función `_build_player`, añade una línea justo después de `walker = Walker.new(region, trails)`: `walker.pack_kg = 15.0`.
2. Inicia el juego, activa la fatiga y sube desde Saint-Aile hasta el Despegue de los Alpages.
3. La energía debe llegar a 0 tras unos 1 400 m de D+ en lugar de 1 800 m (relación 1,28).
4. Vuelve a poner `pack_kg = 8.0` o elimina la línea (el valor por defecto es 8).

---

## l. `TrailNetwork`: el grafo de senderos y el índice espacial

### 🧠 Explicación

El caminante necesita saber dos cosas: **si está sobre un sendero**, y **cuál es el camino hasta un lugar**. `TrailNetwork` (`game/src/sim/trail_network.gd`) responde a ambas preguntas, a partir de los senderos guardados en `region.json`.

**El grafo.** Cada punto de sendero se convierte en un **nodo** de un grafo `AStar3D` (la versión 3D del algoritmo de la parte d); dos puntos consecutivos se unen mediante una **arista**. El grafo sirve para calcular el itinerario.

```gdscript
var astar := AStar3D.new()
```

**La fusión de nodos.** Los senderos que salen del mismo lugar se encuentran en la misma coordenada. Si se creara un nodo por punto, habría dos nodos superpuestos, y el itinerario no pasaría de un sendero a otro. El código fusiona, por tanto, los nodos situados a menos de 2 m (`MERGE_DIST`):

```gdscript
func _node_for(pos: Vector3) -> int:
	var key := _key(pos.x, pos.z)
	for dk in [Vector2i(0, 0), Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
		for seg in _grid.get(key + dk, []):
			for idx in [seg.x, seg.y]:
				if _positions[idx].distance_to(pos) < MERGE_DIST:
					return idx
	# … sinon : nouveau nœud …
```

Para no comparar cada punto con todos los demás, la búsqueda solo examina las celdas vecinas del índice espacial (siguiente sección).

**El índice espacial.** El plano se divide en **celdas de 50 m** (`HASH_CELL`). Cada celda contiene la lista de los segmentos que la atraviesan. Para saber si el caminante está sobre un sendero, solo se miran las pocas celdas que lo rodean, en lugar de todos los segmentos (unos 2 500 para los 50 km de senderos):

```gdscript
func distance_to_trail(x: float, z: float) -> float:
	var p := Vector2(x, z)
	var best := INF
	var key := _key(x, z)
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			for seg in _grid.get(key + Vector2i(dx, dz), []):
				# … distancia del punto al segmento …
```

`Geometry2D.get_closest_point_to_segment` da el punto del segmento más cercano: se toma la distancia mínima. El caminante está «sobre el sendero» a menos de 4 m (`ON_TRAIL_DIST`). Esta distancia sirve también para colocar las casas (parte j) y para la velocidad fuera de sendero (parte k).

**El itinerario hasta un lugar.** `route_to_poi(from, poi_id)`:

1. busca el nodo más cercano a la posición del caminante (`nearest_node`);
2. pide a A\* el camino hasta el nodo del lugar;
3. añade el propio lugar al final, si el último punto del camino está a más de un metro de él.

Un lugar tiene nodo solo si se encuentra a menos de 30 m de un punto de sendero (`_poi_node`). Un **despegue secreto** no está conectado a la red: `route_to_poi` devuelve una lista vacía, y el mapa muestra «Ningún sendero señalizado lleva allí». Es una regla del juego, no un error.

**Las estadísticas.** `path_stats(path)` devuelve un vector `(longitud, D+, D−)` para una sucesión de puntos. `hiking_time_hours` aplica la norma DIN (parte i) y `format_duration` lo escribe como «2 h 30». Son funciones `static`: se pueden llamar sin crear un objeto.

### 🛠️ Práctica

1. En `trail_network.gd`, localiza `MERGE_DIST`, `HASH_CELL` y `ON_TRAIL_DIST`.
2. Inicia el juego, abre el mapa (**M**), haz clic en «Décollage des Alpages» (desde Saint-Aile, donde empiezas). La ficha muestra «Por senderos: 4,1 km», «D+ 601 m» y un tiempo de «panel». Estos valores vienen de `route_to_poi`, y después de `path_stats`.
3. Haz clic en «La Corniche» (un despegue secreto, una vez descubierto): la ficha muestra «Ningún sendero señalizado lleva allí».

### ✏️ Ejercicio

**Añade un sendero.**

1. En `game/src/world/gen/region_generator.gd`, función `trail_links`, añade una línea antes del `]` final:

```gdscript
{"id": "essai", "name": "Sentier d'essai", "from": "saint_aile", "to": "dent_brise"},
```

2. Ejecuta `tools/bake_region.sh`. El registro debe mostrar una línea `sentier Sentier d'essai …` con sus D+ y su longitud.
3. Inicia el juego, abre el mapa y haz clic en la Dent de la Brise: la ficha muestra ahora un itinerario por senderos, y el tiempo de «panel» asociado.
4. Ejecuta `tools/run_tests.sh`: todas las pruebas deben pasar.
5. Elimina la línea y vuelve a cocer para recuperar la referencia.

---

## m. La vista del caminante y la cámara

### 🧠 Explicación

**Lo que ve el jugador.** `HikerView` (`game/src/world/hiker_view.gd`) es una silueta hecha de primitivas: un cuerpo (cápsula), una cabeza (esfera), una gran mochila naranja (caja) y dos piernas (cápsulas giratorias). Lee el estado del `Walker` y lo **interpola** entre dos ticks, igual que el piloto del Hito 0 (parte d del Hito 0).

Antes de cada tick, `game.gd` llama a `hiker.before_tick()`, que memoriza la posición y el rumbo anteriores. Después, `_process` coloca la silueta en el punto intermedio:

```gdscript
func _process(delta: float) -> void:
	var a := SimClock.alpha
	position = _prev_pos.lerp(walker.position, a)
	rotation.y = -lerp_angle(_prev_heading, walker.heading, a)
```

`lerp` es la interpolación lineal, `lerp_angle` la interpolación angular (toma el camino más corto alrededor del círculo). `a` es `SimClock.alpha`, la fracción de tick en curso (parte c del Hito 0).

**La animación de las piernas.** La velocidad controla el balanceo. `stride` es la velocidad real, dividida por el multiplicador de modo: a ×8, las piernas no se mueven ocho veces más rápido, o la marcha parecería absurda.

```gdscript
var stride := walker.speed / maxf(walker.speed_mult, 1.0)
_phase += delta * stride * 4.2
var swing := sin(_phase) * clampf(stride, 0.0, 1.6) * 0.5
_legs[0].rotation.x = swing
_legs[1].rotation.x = -swing
```

Las dos piernas oscilan en oposición. El cuerpo se eleva ligeramente en cada paso (`_body.position.y`), 4 cm como máximo.

**La cámara.** `FollowCamera` (`game/src/world/follow_camera.gd`) tiene tres modos, definidos por la enumeración `Mode`:

| Modo | Tecla | Comportamiento |
|---|---|---|
| `THIRD` | por defecto | orbita alrededor del caminante, a una distancia de 2,5 m a 400 m (rueda del ratón) |
| `FIRST` | **V** | a la altura de los ojos (1,75 m), mira en la dirección de `yaw` y `pitch` |
| `OVERVIEW` | menú al arrancar | a 16 km, a 7 km de altitud, gira lentamente sobre el centro de la región |

En **tercera persona**, la posición de la cámara se calcula a partir de una cabeza de referencia (1,6 m sobre el caminante):

```gdscript
var head := target.global_position + Vector3(0, 1.6, 0)
var dir := Vector3(sin(yaw) * cos(pitch), -sin(pitch), cos(yaw) * cos(pitch))
var pos := head + dir * distance
```

**No pasar nunca bajo el suelo.** Después del cálculo, la cámara comprueba la altitud del terreno en su posición, y se eleva si hace falta:

```gdscript
var ground := _ground(pos.x, pos.z) + 0.6
if pos.y < ground:
	pos.y = ground
```

`_ground` consulta el `Heightfield` de la región, o el relieve lejano fuera de la región (`far_hf`). Sin esta regla, una colina entre el caminante y la cámara cortaba la vista, y la cámara podía pasar bajo el terreno.

**Los desplazamientos son relativos a la cámara.** Cuando pulsas «avanzar», quieres ir **hacia donde miras**, no hacia el norte. `forward_flat()` da la dirección «adelante» proyectada en el suelo, y `game.gd` combina los ejes:

```gdscript
var fwd := camera.forward_flat()
var right := Vector2(-fwd.y, fwd.x)
walker.input_dir = fwd * move.y + right * move.x
```

`move` es el vector de las teclas (adelante, atrás, izquierda, derecha). El resultado es una dirección en el plano horizontal, de longitud como mucho 1: es lo que lee `Walker.step`.

### 🛠️ Práctica

1. Inicia el juego y pulsa **V**: pasas a la primera persona. Gira la cabeza con el ratón (arrastrando): `yaw` y `pitch` cambian.
2. Vuelve a la tercera persona (**V** de nuevo) y aleja con la rueda hasta 400 m: la cámara nunca pasa bajo el relieve.
3. Camina hacia la derecha de la pantalla y luego hacia la izquierda: el caminante sigue la dirección de la cámara, no los puntos cardinales.

### ✏️ Ejercicio

**Cambia la distancia inicial.**

1. En `follow_camera.gd`, sustituye `var distance: float = 7.0` por `var distance: float = 15.0`.
2. Inicia el juego: la cámara está más lejos, y el caminante se ve más pequeño en pantalla.
3. Vuelve a `7.0`. Piensa qué pasaría si la cámara estuviera encima de una cresta: es la regla de la parte anterior la que la levanta.

---

## n. Las entradas: teclado, AZERTY, mando

### 🧠 Explicación

**Las acciones de entrada.** El código no mira las teclas, sino **acciones**: `move_forward`, `map_toggle`, `quality_cycle`… Una acción está ligada a una o varias teclas. Así, cambiar una tecla no exige modificar el código del juego.

En el Hito 0, las acciones se declaraban en `project.godot`. En el Hito 1, las nuevas acciones se declaran **por código**, en `game/src/core/input_setup.gd`, autoload leído al arrancar. Es más legible que una decena de líneas `Object(InputEventKey, …)` en `project.godot`, y el archivo se documenta solo.

```gdscript
const KEYS := {
	"move_forward": [KEY_W, KEY_UP],
	"move_back": [KEY_S, KEY_DOWN],
	"move_left": [KEY_A, KEY_LEFT],
	"move_right": [KEY_D, KEY_RIGHT],
	"run": [KEY_SHIFT],
	"map_toggle": [KEY_M, KEY_TAB],
	"menu_toggle": [KEY_ESCAPE],
	"follow_trail": [KEY_F],
	"view_toggle": [KEY_V],
	"quality_cycle": [KEY_G],
}
```

**¿Teclas físicas o letras?** El teclado AZERTY (francés, belga…) coloca Z, Q, S, D donde un teclado QWERTY (inglés, estadounidense…) coloca W, A, S, D. Los desplazamientos deben usar, por tanto, la **posición física** de la tecla, no la letra impresa. El código distingue dos casos:

```gdscript
var ev := InputEventKey.new()
ev.physical_keycode = k
InputMap.action_add_event(action, ev)
if not action.begins_with("move_"):
	var logical := InputEventKey.new()
	logical.keycode = k
	InputMap.action_add_event(action, logical)
```

- Para los **desplazamientos**, solo se añade la posición física: **W** en QWERTY y **Z** en AZERTY es la misma tecla, arriba a la izquierda. No hace falta ningún ajuste.
- Para las **demás acciones**, se añade también la letra (`keycode`): **M** sigue siendo «mapa» en todos los teclados, y algunos navegadores solo envían una de las dos informaciones.

El HUD va más allá: muestra las **letras del teclado del jugador**. `DisplayServer.keyboard_get_label_from_physical` pregunta al sistema qué letra está impresa en la tecla física. Un jugador AZERTY ve así «Z Q S D», y no «W A S D»:

```gdscript
var k := DisplayServer.keyboard_get_label_from_physical(physical)
return OS.get_keycode_string(k if k != KEY_NONE else physical)
```

**La tecla de calidad pasa de Q a G.** En el Hito 0, la calidad gráfica estaba en **Q**. En AZERTY, Q sirve para caminar hacia la izquierda (Z Q S D): el conflicto es directo. La calidad pasa, pues, a **G**, tecla libre en ambas disposiciones. Esta decisión está registrada en [CHANGELOG](../CHANGELOG.md), versión 0.1.0, y la acción se declara ahora en `input_setup.gd` (`"quality_cycle": [KEY_G]`).

**El mando.** Los botones y los ejes se declaran de la misma forma (`PAD_BUTTONS` y `PAD_AXES`):

| Acción | Mando |
|---|---|
| caminar | stick izquierdo |
| mirar | stick derecho |
| correr | botón A |
| seguir un sendero | botón Y |
| menú | botón Start |
| mapa | botón Select (Back) |
| vista 1.ª/3.ª persona | pulsar el stick derecho |

El código sabe leer un eje analógico: `InputEventJoypadMotion` con un `axis_value` de −1 o +1. `Input.get_vector` combina los cuatro ejes (izquierda, derecha, arriba, abajo) en un vector propio.

**Las acciones del Hito 0 se mantienen.** `project.godot` sigue declarando `cam_toggle` (V), `lang_cycle` (L), `hud_toggle` (H) y `sim_pause` (P). La demo del Hito 0 las usa. El Hito 1 añade `view_toggle` (V) en `input_setup.gd`: dos acciones para la misma tecla, sin conflicto, porque cada escena usa solo las suyas.

### 🛠️ Práctica

1. Inicia el juego y pulsa **H**: la ayuda aparece arriba a la izquierda, con las letras de **tu** teclado.
2. En `game/src/core/input_setup.gd`, localiza `KEYS` y `PAD_BUTTONS`.
3. Si tienes un teclado AZERTY, verifica que la ayuda muestra «Z Q S D» para caminar. En un teclado QWERTY, muestra «W A S D».

### ✏️ Ejercicio

**Añade una tecla de respaldo para el mapa.**

1. En `input_setup.gd`, dentro de `KEYS`, sustituye `"map_toggle": [KEY_M, KEY_TAB],` por `"map_toggle": [KEY_M, KEY_TAB, KEY_C],`.
2. Inicia el juego: **C** abre ahora el mapa, igual que **M** y **Tab**.
3. Verifica que la tecla **C** no tiene efecto en los desplazamientos (`move_*`): no está en su lista.
4. Elimina `KEY_C` para volver a la configuración original.

---

## o. La interfaz: HUD, mapa, menú de lugares, despegues secretos

### 🧠 Explicación

La interfaz se crea íntegramente por código, con `Control` (botones, etiquetas, paneles). El estilo común está en `UiKit` (`game/src/ui/ui_kit.gd`): paneles oscuros translúcidos, texto con sombra, y las funciones `km()` y `duration()` para dar formato a los números.

**El HUD de senderismo** (`hike_hud.gd`) se divide en cuatro zonas:

- **arriba a la izquierda**: el título y la ayuda de las teclas (`HELP_HIKE`, traducida);
- **arriba a la derecha**: una línea técnica (IPS, calidad, escala del render 3D), oculta junto con la ayuda (**H**);
- **abajo a la izquierda**: el panel de cifras: altitud, velocidad, distancia, D+ y D−, tiempo de marcha, sendero o fuera de sendero, y la barra de energía;
- **en el centro**: la **guía** (cuando se sigue un itinerario: destino, distancia restante, rumbo, D+ y D− restantes) y los **mensajes** que aparecen y desaparecen.

El HUD no hace ningún cálculo de reglas: **lee** el `Walker` y lo muestra. Por ejemplo, el rumbo de la guía sale de la posición del caminante y del destino:

```gdscript
var to := Vector2(end.x - walker.position.x, end.z - walker.position.z)
var bearing := fposmod(rad_to_deg(atan2(to.x, -to.y)), 360.0)
```

**El mapa** (`map_screen.gd`) es un `Control` que se dibuja a sí mismo: es la función `_draw_map`, llamada mediante la señal `draw` en cada imagen mientras el mapa está abierto (`queue_redraw`). Dibuja:

1. la imagen `map.webp` (el relieve sombreado, cocido en la parte f del Hito 0);
2. los senderos, en rojo (`draw_polyline`);
3. el itinerario en curso, en amarillo y más grueso;
4. los lugares, con un icono por tipo: círculo para pueblos y despegues (con un punto blanco), triángulo para las cumbres, círculo para los aterrizajes;
5. la posición y el rumbo del caminante, en flecha rosa;
6. una escala de 2 km y la indicación del norte.

La **conversión mundo → pantalla** es una sola función:

```gdscript
func _to_screen(x: float, z: float) -> Vector2:
	var r := _map_rect()
	var s := region.hf.size_m()
	return r.position + Vector2((x - region.hf.origin_x) / s, (z - region.hf.origin_z) / s) * r.size
```

La posición se lleva al intervalo de 0 a 1 sobre la región (`(x − origen) / tamaño`), y después se escala al rectángulo del mapa. La conversión inversa (pantalla → mundo) no es necesaria: el clic busca el lugar más cercano al ratón, en un radio de 22 píxeles.

```gdscript
func _on_input(event: InputEvent) -> void:
	# … para cada lugar visible: distancia entre el centro del lugar y el ratón …
```

**La ficha de un lugar.** Un clic en un lugar muestra su ficha: nombre, tipo, altitud, y para un despegue su rumbo y su pendiente. Si un sendero lleva allí, la ficha da la distancia, el D+ y D− y el tiempo de «panel» del itinerario **desde la posición actual**. De ahí salen dos botones: **Seguir el sendero señalizado** (si existe un itinerario) y **Ir directamente** (teletransporte, que coloca al caminante en el lugar, de cara a la pendiente en el caso de un despegue).

**El menú de lugares** (`main_menu.gd`) se abre con **Esc**. A la izquierda, la lista de lugares, agrupada por tipo (pueblos, despegues, cumbres, aterrizajes). A la derecha, los ajustes: velocidad de marcha (realista, rápido, exprés), fatiga, idioma, calidad gráfica, y un resumen de los controles.

Los **despegues secretos** (La Corniche, El Balcón escondido) están ocultos en la lista mientras no se descubren. La lista muestra «? ? ? (despegue secreto por descubrir)». Un secreto se descubre de dos formas: pasando a pie a menos de 80 m (`DISCOVERY_RADIUS`), o teletransportándose desde el mapa. Un mensaje anuncia el descubrimiento. Los secretos no tienen sendero: no se pueden alcanzar siguiendo el itinerario.

### 🛠️ Práctica

1. Abre el mapa (**M**) y haz clic en Saint-Aile. La ficha debe mostrar la altitud (653 m) y, si existe el itinerario, «Por senderos: …» con el tiempo de «panel».
2. Haz clic en **Seguir el sendero señalizado**: el mapa se cierra, y el banda del centro de la pantalla muestra el nombre del destino, la distancia restante, el rumbo y los D+ y D− restantes.
3. Abre el menú (**Esc**) y cambia el idioma a español con la lista desplegable: toda la interfaz cambia, sin reiniciar.

### ✏️ Ejercicio

**Añade una escala de mapa diferente.**

No es un ejercicio de código completo; es una lectura guiada:

1. En `map_screen.gd`, función `_draw_map`, localiza el bloque `# Échelle : barre de 2 km.`.
2. Sustituye `2000.0` por `5000.0` en la línea `var two_km := 2000.0 / region.hf.size_m() * r.size.x`, y sustituye `"2 km"` por `"5 km"` en el texto.
3. Abre el mapa: la barra de escala representa ahora 5 km.
4. Vuelve a los dos valores originales.

---

## p. El director de orquesta: `game.gd`

### 🧠 Explicación

`game/scenes/game/game.gd` es la escena principal del Hito 1. Su papel es **conectar** las piezas: carga la región, construye el decorado, crea la simulación y sus vistas, y conecta las señales. No contiene **ninguna regla del juego**: las reglas están en `src/sim/`. Si buscas la velocidad de marcha, la encontrarás en `walker.gd`, no aquí.

**La carga en dos fotogramas.** Durante la carga, el juego muestra una pantalla azul «Cargando el valle…». No puede mostrarla durante el cálculo, porque el cálculo bloquea el fotograma: el código espera, pues, dos fotogramas antes de empezar.

```gdscript
func _ready() -> void:
	_show_loading()
	# Deux images pour que l'écran de chargement s'affiche avant le gros calcul.
	await get_tree().process_frame
	await get_tree().process_frame
```

**El orden de construcción.** Cada paso depende del anterior:

1. `RegionData.load_region(REGION_ID)`: lee los archivos cocidos;
2. `TrailNetwork.new(region)`: construye el grafo de senderos, que usan el caminante y el mapa;
3. `_build_environment()`: el cielo, la neblina, la luz del sol;
4. `_build_world()`: el terreno en teselas, el relieve lejano, el lago, el bosque, los senderos, los referencias;
5. `_build_player()`: el `Walker`, su silueta, la cámara;
6. `_build_ui()`: el HUD, el mapa, el menú;
7. después `_loading.queue_free()`, que retira la pantalla de carga.

El `Walker` se crea después del grafo (lo necesita), y la interfaz después del jugador (el HUD lee al jugador). El orden importa.

**El bucle: dos entradas.** El juego tiene dos puntos de entrada en el bucle, igual que en el Hito 0.

- `_on_tick`, llamada por `SimClock` a 120 Hz, hace avanzar la simulación:

```gdscript
func _on_tick(_tick: int, dt: float) -> void:
	hiker.before_tick()
	walker.step(dt)
```

- `_process`, llamada en cada fotograma, hace todo lo demás: actualizar el LOD del terreno, leer las teclas de desplazamiento, verificar los lugares alcanzados, mostrar los mensajes de bloqueo.

```gdscript
func _process(_delta: float) -> void:
	terrain.update_lods(camera.global_position)
	if not started or menu.visible:
		walker.input_dir = Vector2.ZERO
		return
	var move := Input.get_vector("move_left", "move_right", "move_back", "move_forward")
	# …
	walker.input_dir = fwd * move.y + right * move.x
```

La regla es la misma que en el Hito 0: la simulación solo avanza mediante `_on_tick`, nunca mediante `_process` (ADR-004). `_process` solo **asigna entradas** (`input_dir`) y **lee** el estado para mostrarlo.

**Las señales.** El juego conecta los componentes mediante señales, sin conocerlos directamente:

- `walker.arrived` → `_on_arrived`: el caminante llegó a un lugar;
- `map.follow_requested` → `_follow_to`: se sigue un itinerario;
- `map.teleport_requested` → `_teleport_to`: teletransporte;
- `menu.site_chosen` → `_teleport_to`: se parte de un lugar;
- `Settings.changed` → `_apply_settings`: los ajustes de marcha se aplican al caminante.

**Las acciones de entrada.** `_unhandled_input` trata las teclas que la interfaz no ha consumido: Esc, M, F, V, L, H, G, P. Las traduce en acciones, como vimos en la parte n, y llama a la función correspondiente.

### 🛠️ Práctica

1. Abre `game.gd` y localiza la función `_ready`, y después las llamadas a `_build_*` en orden.
2. Inicia el juego: la pantalla de carga aparece brevemente, y después se abre el menú. El registro muestra `Région chargée en … ms (… arbres)`.
3. En `_unhandled_input`, localiza la cadena `if … elif … elif`: cada tecla solo se trata una vez.

### ✏️ Ejercicio

**Añade una tecla para detener solo al caminante.**

Ya existe **P** para suspender la simulación, pero no para detener al caminante sin suspender el mundo. Esta lectura guiada te muestra dónde conectarlo:

1. En `game.gd`, la rama `elif event.is_action_pressed("sim_pause"):` suspende `SimClock.paused`.
2. Para pausar solo al caminante, habría que añadir una variable `var hiker_frozen := false` y una rama que la invierta.
3. En `_on_tick`, añade `if hiker_frozen: return` antes de `walker.step(dt)`.

Reflexión: ¿por qué hay que bloquear `_on_tick` y no `_process`? Porque la simulación solo avanza por ticks: bloquear `_process` solo detendría las entradas, y el caminante seguiría por inercia.

---

## q. Las pruebas del Hito 1 y el banco de pruebas

### 🧠 Explicación

**Las 22 verificaciones del Hito 1.** Están en `game/tests/test_region.gd`, llamadas por `test_runner.gd` después de las 8 pruebas del Hito 0. El total pasa, pues, a **30 pruebas**. El archivo `test_region.gd` extiende `RefCounted` y recibe la función `check` del runner.

| Verificación | Lo que demuestra |
|---|---|
| `heightfield : altitudes exactes aux sommets` | la rejilla devuelve sus valores en los vértices |
| `heightfield : continu sur la diagonale` | la interpolación no salta entre los dos triángulos |
| `heightfield : pente du triangle` | el gradiente vale la pendiente exacta del triángulo |
| `région : 24 × 24 km à 25 m` | las dimensiones cocidas son correctas (961 puntos) |
| `région : N décollages dont M secrets` | hay al menos 5 despegues, 2 de ellos secretos |
| `région : aucun lieu sous le niveau du lac` | ningún lugar está colocado en el agua |
| `région : décollages entre 17° et 33° de pente` | los despegues están dentro del margen de la cocción |
| `région : données cuites à jour avec le générateur` | los archivos coinciden con el generador (si no: volver a cocer) |
| `sentiers : tous les lieux non secrets sont reliés` | la red alcanza todos los lugares públicos |
| `itinéraire Saint-Aile → Pic du Cumulus` | existe un itinerario de más de 10 puntos y 2 000 m de D+ |
| `sentiers : le village est sur un sentier` | Saint-Aile está conectado a la red |
| `temps DIN 33466 : 4 km / D+ 600 m = 2 h 30` | la fórmula de los paneles es correcta |
| `Tobler : 5,04 km/h sur le plat` | la velocidad base es exacta |
| `Tobler : … km/h en montée à 17°, 6 km/h en légère descente` | la curva tiene la forma correcta |
| `terrain : il existe des parois > 45°` | el relieve contiene paredes reales (prueba del bloqueo) |
| `marcheur : bloqué face à une paroi > 45° hors sentier` | el caminante no sube una pared |
| `fatigue : l'énergie baisse en montée` | la subida vacía la reserva |
| `fatigue : l'énergie remonte à l'arrêt` | la recuperación funciona |
| `fatigue désactivée : énergie constante` | la opción desactivada no consume nada |
| `marcheur : mêmes entrées → même état` | el caminante es determinista |
| `A → B : Saint-Aile → Décollage des Alpages atteint` | el caminante alcanza el lugar |
| `A → B : … de marche simulée (panneau DIN : …)` | el tiempo simulado está entre 0,6 y 1,6 veces el tiempo de los paneles |

**La prueba A → B** es el **criterio de validación** del Hito 1, fijado por el pliego de condiciones (parte D): caminar de un punto A a un punto B. Toma Saint-Aile como salida, el Despegue de los Alpages como llegada, y hace caminar al caminante a velocidad realista hasta que se emite la señal `arrived`. Verifica la llegada, y después la duración simulada: debe estar entre 0,6 y 1,6 veces el tiempo indicado por los paneles. Los dos límites son amplios, porque la función de Tobler y la norma DIN no son lo mismo.

```gdscript
var ticks := 0
while arrived[0] == "" and ticks < 120 * 3600 * 4:
	w.step(1.0 / 120.0)
	ticks += 1
```

El bucle está acotado a 4 horas simuladas: si el caminante no llega nunca, la prueba falla en lugar de girar indefinidamente.

**El banco de pruebas nativo (`--bench`).** La prueba verifica la lógica. El banco de pruebas verifica el **rendimiento**. `game.gd` contiene una función `_run_benchmark` que se lanza con el argumento `--bench`:

```bash
tools/godot.sh --path game -- --bench
```

El banco fuerza la calidad al máximo, pone la velocidad en exprés, se teletransporta al Despegue del Cumulus, y gira la cámara alrededor durante 30 segundos. Cada segundo muestra los IPS y el número de triángulos del terreno. Al final, muestra la mediana y el peor resultado.

**El resultado.** El banco de pruebas nativo (en Mac, calidad máxima, panorámica desde el Despegue del Cumulus) da **145 IPS**, es decir el techo de la pantalla (ADR-015). Esta cifra es el techo de la pantalla de la máquina de desarrollo; no representa la cadencia de la simulación, que sigue a 120 Hz. Es un resultado nativo, no del navegador: la medición en Chrome y Safari llegará en el Hito 8.

### 🛠️ Práctica

1. Ejecuta `tools/run_tests.sh`. El total debe ser `30 test(s), 0 échec(s)`, y las líneas `OK` de la sección «Hito 1: región y senderismo» aparecen después de las del Hito 0.
2. Ejecuta el banco de pruebas: `tools/godot.sh --path game -- --bench`. Durante 30 segundos, la consola muestra `BENCH t=00 fps=…`, y después `BENCH résultat : médiane … IPS`.
3. No cierres la ventana durante el banco de pruebas: termina solo.

### ✏️ Ejercicio

**Añade una prueba de distancia.**

1. En `test_region.gd`, en la función `test_trail_network`, añade antes de la última línea:

```gdscript
check.call(st.x > 5000.0 and st.x < 20000.0, "itinéraire : longueur plausible (%.1f km)" % (st.x / 1000.0))
```

2. Ejecuta `tools/run_tests.sh`: la nueva línea `OK` debe aparecer, y el total pasar a `31 test(s)`.
3. Extra: pon el límite superior en `3000.0` y verifica que la prueba falla, con código de salida `1`. Restaura el límite original.

---

## r. Exportación: lo que viaja al navegador

### 🧠 Explicación

El Hito 0 exportó el proyecto para el navegador (ADR-003: sin hilos). El Hito 1 añade **archivos de datos** que no son recursos de Godot: `heights.f32`, `forest.u8`, `region.json`. La exportación por defecto (`all_resources`) solo incluye los recursos que Godot reconoce, es decir imágenes, escenas y scripts; hay, pues, que **añadir** los archivos de datos.

`game/export_presets.cfg` contiene los dos filtros:

```ini
export_filter="all_resources"
include_filter="data/regions/*.f32,data/regions/*.u8,data/regions/*.json"
exclude_filter="tests/*,tools/*"
```

- `export_filter="all_resources"`: todos los recursos que Godot reconoce, incluido `map.webp` (una imagen, por tanto un recurso importado);
- `include_filter`: los archivos de datos de las regiones, que no son recursos;
- `exclude_filter`: ni las pruebas ni las herramientas (`game/tools/bake_region.gd` solo sirve para cocer, no debe viajar al navegador).

Las rutas son relativas a `game/`: `data/regions/*.f32` designa `game/data/regions/…f32`.

Los datos viajan, pues, dentro del archivo `index.pck`, y el juego los lee como archivos corrientes con `FileAccess`. El archivo `map.webp`, en cambio, se lee con `load()`, como un recurso.

**El tamaño.** La región pesa unos 5 Mo de datos (`heights.f32` es la mayor parte), a lo que se suma el motor. Sigue siendo razonable para una descarga. Si el tamaño llega a ser un problema, más adelante se podrán comprimir estos datos: hoy no es necesario.

### 🛠️ Práctica

```bash
tools/export_web.sh
tools/serve_web.py    # o: python3 tools/serve_web.py
```

Abre http://localhost:8060: la demo se convierte en el juego, que muestra el menú del Valle del Mickair. Para verificar la presencia de los datos, busca la ruta de un archivo en el paquete:

```bash
strings build/web/index.pck | grep "heights.f32"
```

Si el comando muestra una línea que contiene `data/regions/vallee_mickair/heights.f32`, el archivo está en el paquete. Si no encuentra nada, revisa `export_presets.cfg` (parte siguiente).

### ✏️ Ejercicio

**Comprueba lo que falta sin el filtro.**

1. En `export_presets.cfg`, elimina `,data/regions/*.json` del `include_filter`.
2. Ejecuta `tools/export_web.sh` y abre el juego en el navegador.
3. La región no se carga: `region.json` no está en el paquete, `FileAccess.get_file_as_string` devuelve una cadena vacía, y `JSON.parse_string` devuelve `null`. La consola del navegador muestra un error en `meta["id"]`.
4. Restaura el filtro, vuelve a exportar y verifica que el juego se carga.

---

## ✅ Resumen

Al terminar el Hito 1, sabes:

- describir un **relieve** mediante una función (`height_at`): eje del valle, lago, laderas, crestas, macizo gaussiano, pequeño relieve con ruido;
- **cocer** un mundo fuera de línea: escribir datos binarios y JSON, anclar los lugares al relieve (cumbre, despegue a 17-32°, orilla);
- trazar **senderos** con A\* sobre una rejilla de pendientes, y después suavizarlos con Chaikin y remuestrearlos;
- interpolar una rejilla de altitudes **exactamente por triángulos**, y mantener esa interpolación coherente con la malla mostrada;
- dividir un terreno en **teselas**, con **niveles de detalle** y un **presupuesto** de reconstrucción, y ocultar las grietas con **faldones**;
- escribir un **shader** de terreno que lee una máscara de bosque y decide las capas (campos, sotobosque, pastos, pedregal, roca, nieve, orilla);
- colocar un **bosque** determinista en MultiMesh, cuya densidad sigue la misma máscara que el suelo;
- dibujar una **cinta** de sendero sin z-fighting, con el truco del desplazamiento hacia la cámara, y corregir una cinta negra mediante el orden de los vértices;
- calcular un **tiempo de marcha** según la norma DIN 33466;
- simular un **caminante**: velocidad por la función de Tobler, bloqueos, fatiga, seguimiento de itinerario, señal de llegada;
- representar un **grafo** de senderos y un **índice espacial** por celdas;
- hacer que la cámara siga al caminante sin pasar bajo el suelo, y desplazar al caminante **en relación con la cámara**;
- declarar **acciones de entrada** por código, distinguir teclas **físicas** y **letras**, y gestionar el mando;
- construir una interfaz: HUD, mapa dibujado a mano, menú, secretos;
- orquestar todo en una escena que conecta la simulación y sus vistas sin añadirle reglas;
- escribir **22 verificaciones** automáticas, entre ellas la prueba A → B, y medir el rendimiento con `--bench`;
- exportar **datos** para el navegador con `include_filter`.

**Las decisiones tomadas** están registradas en [decisiones-tecnicas.md](decisiones-tecnicas.md) (ADR-013 a ADR-017): la región ficticia, la cocción, el terreno en teselas, el modelo de marcha, las teclas. Las correcciones están en el [registro de cambios](../CHANGELOG.md).

## ➡️ Próximo hito

**Hito 2 — Física del parapente.** El caminante camina; en el Hito 2, vuela. Sustituimos el piloto fantasma por una **simulación de la vela**: polar de la vela, velocidad horizontal y vertical, inclinación en los virajes, y una primera versión de la térmica. El despegue del mapa (el Despegue del Cumulus, por ejemplo) se convierte en el punto de partida de un vuelo real. El módulo `src/sim/` acoge la nueva física, siempre a paso fijo de 120 Hz, y siempre probada.

**Criterio de validación del cliente** (pliego de condiciones, parte D): volar 10 minutos y sentir la vela. El hito también cubre el despegue, el aterrizaje, los incidentes desactivables, el variómetro sonoro y las cámaras.
