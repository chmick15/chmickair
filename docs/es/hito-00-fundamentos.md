# Hito 0 — Fundamentos

> **Objetivo del hito.** Montar la cadena completa: un repositorio Git limpio, un proyecto Godot configurado, una primera escena que funciona, pruebas automáticas y una exportación que se abre en el navegador. El juego en sí todavía no es jugable: aquí construimos los **fundamentos** sobre los que descansa todo lo demás.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el «por qué» y el «cómo», con los conceptos.
> - 🛠️ **Práctica**: lo que haces en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado verificable.
>
> Los fragmentos de código provienen del repositorio, con la ruta del archivo. Cuando añado comentarios para el curso, lo indico: el archivo real no los contiene.

**Requisitos previos:** haber seguido [00-instalacion.md](00-instalacion.md). Godot 4.7.2 debe estar instalado, y `tools/run_tests.sh` debe mostrar `8 test(s), 0 échec(s)`.

**Mapa del repositorio (ADR-008):**

```
chmickair/
├── CLAUDE.md                 reglas del proyecto (leídas por el asistente de desarrollo)
├── docs/                     documentación (curso FR + ES, pliego de condiciones, ADR)
├── tools/                    scripts: Godot, pruebas, exportación, servidor
├── build/                    exportaciones (ignorado por Git)
└── game/                     EL proyecto Godot (res://)
    ├── project.godot         configuración del proyecto
    ├── export_presets.cfg    preajuste de exportación «Web»
    ├── scenes/boot/          escena de entrada (main.tscn + main.gd)
    ├── src/
    │   ├── core/             reloj y ajustes (autoloads)
    │   ├── sim/              simulación PURA, sin nodos
    │   ├── world/            terreno, bosque, piloto visual, cámara
    │   └── ui/               HUD
    ├── shaders/              terrain.gdshader
    ├── i18n/                 strings.csv (fr, en, es)
    └── tests/                test_runner.gd (sin ventana)
```

---

## a. Organización del repositorio y Git

### 🧠 Explicación

**¿Por qué una carpeta `game/` separada?** Godot gestiona todo lo que hay en su carpeta de proyecto: importa las imágenes, crea una caché y exporta lo que encuentra. Si el proyecto estuviera en la raíz, Godot intentaría importar los PDF, los archivos Markdown y los scripts de herramientas. Al guardar el proyecto en `game/`, el repositorio puede contener la documentación y las herramientas junto a él, sin que Godot se preocupe por ellas. Es la regla de `res://`: `res://` designa la carpeta `game/`, nada por encima.

**¿Para qué sirve Git aquí?** Git guarda el historial de cada cambio. En un proyecto de curso es además una garantía: siempre puedes volver a un estado que funciona. Un commit debe representar una idea completa.

**El archivo `.gitignore`** enumera lo que **nunca** se versiona:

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

Regla que hay que recordar: todo lo que se **regenera** a partir de otra cosa no se versiona. La caché `.godot/` se recrea al abrir el proyecto; los `.translation` se recrean a partir de `strings.csv`; `build/` se recrea con `tools/export_web.sh`. Lo que sí se versiona es la **fuente**: `strings.csv`, los scripts, las escenas.

**El archivo `.gitattributes`** decide cómo trata Git los finales de línea y los archivos binarios:

```gitattributes
* text=auto eol=lf
*.png binary
*.jpg binary
*.wasm binary
*.pck binary
```

`text=auto eol=lf` significa: Git normaliza los finales de línea a LF, incluso si trabajas en Windows. `binary` impide que Git intente fusionar o «corregir» un archivo que no es texto.

### 🛠️ Práctica

En la Terminal, en la raíz del repositorio:

```bash
git status
git log --oneline
git check-ignore -v build/web/index.wasm game/.godot/uid_cache.bin
```

El último comando muestra la regla de `.gitignore` que excluye cada archivo. Debes ver una línea para `build/` y otra para `.godot/`.

### ✏️ Ejercicio

1. Crea un archivo de prueba: `touch build/essai.txt`.
2. Ejecuta `git status`. El archivo **no aparece**: está ignorado.
3. Ejecuta `git check-ignore -v build/essai.txt`. Debes ver la regla `build/` aplicándose.
4. Borra el archivo: `rm build/essai.txt`.

Pregunta: ¿por qué `*.translation` está ignorado mientras que `strings.csv` no lo está?

---

## b. `project.godot`: la configuración del proyecto

### 🧠 Explicación

`game/project.godot` es un archivo de texto que Godot escribe por sí mismo. Puedes abrirlo con un editor de texto, pero es mejor usar **Proyecto → Configuración del proyecto** en el editor. Contiene:

- **`[application]`**: el nombre, la versión (`0.0.1`), la escena de entrada y las características:

```ini
config/name="Ch'Mickair"
run/main_scene="res://scenes/boot/main.tscn"
config/features=PackedStringArray("4.7", "GL Compatibility")
```

> **Actualización (Hito 1).** Desde el Hito 1, `project.godot` indica la versión `0.1.0` y la escena de entrada `res://scenes/game/game.tscn` (el valle a pie). La demo de este hito sigue disponible en `res://scenes/boot/main.tscn` (ábrela en el editor y ejecútala con F6). La acción `quality_cycle` ya no se declara en `project.godot` sino por código en `game/src/core/input_setup.gd` (ver el curso del Hito 1, sección n).


- **`[rendering]`**: el **renderer**. Godot 4 ofrece tres: *Forward+*, *Mobile* y *Compatibility*. El proyecto usa `Compatibility` en todas partes:

```ini
renderer/rendering_method="gl_compatibility"
renderer/rendering_method.mobile="gl_compatibility"
```

**¿Por qué Compatibility?** En la Web, Godot solo puede usar **WebGL 2**, y solo el renderer Compatibility lo soporta. Si desarrolláramos con Forward+ en el Mac, veríamos efectos (sombras avanzadas, iluminación global) que el jugador no tendría. Compatibility en el editor es lo que verán Chrome, Safari y, más adelante, el iPhone (ADR-002).

- **`[autoload]`**: nodos creados automáticamente al arrancar, accesibles desde cualquier parte por su nombre:

```ini
[autoload]

SimClock="*res://src/core/sim_clock.gd"
Settings="*res://src/core/settings.gd"
Quality="*res://src/core/quality.gd"
```

El asterisco `*` significa «activado como singleton». En cualquier script se puede escribir `SimClock.alpha` o `Settings.cycle_locale()` sin importar nada.

- **`[input]`**: las **acciones de entrada**. Una acción asocia un nombre lógico (`hud_toggle`) a una tecla. Así el código dice «cuando se pulsa la acción `hud_toggle`» y no «cuando se pulsa la tecla H»: se puede cambiar la tecla sin tocar el código. Las cinco acciones de Ch'Mickair:

| Acción | Tecla | `physical_keycode` |
|---|---|---|
| `cam_toggle` | V (seguir al piloto) | 86 |
| `lang_cycle` | L (cambiar de idioma) | 76 |
| `hud_toggle` | H (ayuda y diagnósticos) | 72 |
| `sim_pause` | P (pausa de la simulación) | 80 |
| `quality_cycle` | G (calidad gráfica) *(G desde el Hito 1: Q sirve para caminar con un teclado AZERTY)* | 71 |

Los códigos son los de la letra mayúscula en ASCII (V = 86, L = 76, H = 72, P = 80, G = 71). `physical_keycode` designa la **posición** física de la tecla en el teclado, no la letra impresa en ella. Según la distribución del teclado (AZERTY, QWERTY), la letra mostrada puede cambiar aunque la posición siga siendo la misma.

- **`[internationalization]`**: los archivos de traducción y el idioma de respaldo:

```ini
locale/translations=PackedStringArray("res://i18n/strings.fr.translation", "res://i18n/strings.en.translation", "res://i18n/strings.es.translation")
locale/fallback="en"
```

- **`[display]`**: la ventana de 1280 × 720, y `window/stretch/mode="canvas_items"`: la interfaz se escala correctamente cuando cambia el tamaño de la ventana.

- **`[physics]`**: `common/physics_ticks_per_second=60` regula la frecuencia del motor físico **integrado de Godot**. Atención: Ch'Mickair no usa ese motor para el vuelo (ADR-004). Este ajuste no corresponde, por tanto, a la simulación a 120 Hz, que está en `SimClock`.

### 🛠️ Práctica

1. Abre el proyecto en el editor (ver [00-instalacion.md](00-instalacion.md), sección 5).
2. Menú **Proyecto → Configuración del proyecto → Entradas** (o *Input Map*). Localiza las cinco acciones anteriores.
3. Menú **Proyecto → Configuración del proyecto → Renderizado**: comprueba que el renderer es *Compatibility*.
4. Pulsa **F5** y después **H**: la ayuda y los diagnósticos se ocultan o se muestran. Es la acción `hud_toggle` la que hace eso.

### ✏️ Ejercicio

Cambia la tecla de `hud_toggle`: sustituye H por **J** (`physical_keycode` = 74).

1. En `game/project.godot`, dentro del bloque `hud_toggle`, sustituye `"physical_keycode":72` por `"physical_keycode":74`. El valor `"keycode":0` se queda como está. Sustituye también `"unicode":104` por `"unicode":106`.
2. Ejecuta el juego: **J** debe ocultar el HUD, y **H** ya no debe hacer nada.
3. Para que la ayuda mostrada sea correcta, modifica también la cadena `HELP` en `game/i18n/strings.csv` (ver la parte j).
4. Vuelve a poner la tecla original si quieres dejar el juego como estaba.

Verificación: ningún script ha cambiado; solo ha cambiado la configuración.

---

## c. El paso de tiempo fijo: `SimClock`

### 🧠 Explicación

**El problema.** Un ordenador no siempre dibuja al mismo ritmo: 60 imágenes por segundo (IPS) en un momento, 47 en el siguiente, 144 en una pantalla rápida. Si escribimos «la vela avanza 10 m por imagen», el vuelo irá más rápido en una pantalla rápida. Eso es inaceptable para una simulación que debe ser **creíble** (pliego de condiciones B.6).

**La solución: el paso fijo.** La simulación avanza siempre en **ticks** de duración constante, aquí `DT = 1/120 s` (≈ 8,33 ms). Da igual cuántas imágenes muestre la pantalla: para 10 segundos de juego siempre hay exactamente 1200 ticks.

**El acumulador.** Guardamos una «reserva» de tiempo aún no simulado, el **acumulador**. En cada imagen:

1. se añade a la reserva el tiempo real transcurrido desde la imagen anterior;
2. mientras la reserva contenga al menos un tick, se ejecuta un tick y se retira `DT` de la reserva;
3. lo que queda (menos de un tick) sirve para la **interpolación** de la imagen.

Ese resto se llama `alpha`: `alpha = reserva / DT`, un número entre 0 y 1.

**Esquema: ticks e imágenes.** Aquí la pantalla muestra a 60 IPS (una imagen cada 16,7 ms) y la simulación funciona a 120 Hz (un tick cada 8,3 ms).

```
Tiempo real (ms)  0       8,3      16,7     25,0     33,3     41,7     50,0
                  |--------|--------|--------|--------|--------|--------|
Ticks (DT)        T0       T1       T2       T3       T4       T5       T6
Imágenes (pant.)  F1                         F2                         F3
                  (0 ms)                     (16,7 ms)                  (33,3 ms)
```

Lectura: entre `F1` y `F2` (16,7 ms), la simulación ejecuta exactamente **dos** ticks (`T1` y `T2`). Entre `F2` y `F3`, otros dos (`T3` y `T4`), y así sucesivamente. Si una imagen cae a los 20 ms, por ejemplo, el último tick ejecutado es `T2` (16,7 ms) y quedan 3,3 ms en la reserva: `alpha = 3,3 / 8,3 ≈ 0,4`. La visualización coloca entonces al piloto al 40 % del camino entre el estado de `T2` y el de `T3`. El movimiento sigue siendo fluido, aunque la simulación todavía no haya hecho el tick siguiente.

**El código real.** Extracto de `game/src/core/sim_clock.gd`:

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

El mismo código, con **comentarios de curso** añadidos (el archivo real no los contiene):

```gdscript
func advance(delta: float) -> int:
	last_steps = 0
	if paused:
		return 0                                  # pausa: nada avanza
	# Pedagogía: añadimos el tiempo real a la reserva, limitado a 0,25 s
	# (MAX_FRAME_DELTA) y multiplicado por time_scale (cámara lenta / rápida).
	_accumulator += minf(delta, MAX_FRAME_DELTA) * time_scale
	while _accumulator >= DT:                     # ¿hay al menos un tick pendiente?
		if last_steps >= MAX_STEPS_PER_FRAME:     # limitador de seguridad: 12 ticks máx.
			dropped_steps += int(_accumulator / DT)   # anotamos lo que se abandona
			_accumulator = fmod(_accumulator, DT)     # descartamos el excedente
			break
		ticked.emit(tick, DT)                     # los suscriptores dan UN paso de DT
		tick += 1
		_accumulator -= DT                        # consumimos ese tick
		last_steps += 1
	alpha = _accumulator / DT                     # 0..1: posición entre dos ticks
	return last_steps
```

Tres puntos importantes:

- **`ticked.emit(tick, DT)`** envía `DT`, nunca el `delta` de la imagen. Esa es la clave del determinismo (parte e).
- **El limitador de seguridad** (`MAX_STEPS_PER_FRAME = 12`). Si el ordenador va lento y una imagen tarda 200 ms, harían falta 24 ticks para ponerse al día. En lugar de «bloquearse» intentando recuperarlo todo (la **espiral de la muerte**), se descarta el excedente: el juego se ralentiza, pero sigue respondiendo. `MAX_FRAME_DELTA = 0,25` hace lo mismo con las pausas largas (pestaña en segundo plano).
- **`process_priority = -1000`** en `_ready()`: este reloj se ejecuta antes que todos los demás `_process`. Así, las visualizaciones leen un estado ya actualizado.

### 🛠️ Práctica

1. Ejecuta el juego (F5 en el editor, o exportación + servidor).
2. Pulsa **H** si el HUD está oculto. Lee la línea «Simulación: 120 Hz | tick N (k/frame)».
3. El número `tick` aumenta 120 por segundo real. Cuenta mentalmente, o mira el valor dos veces con diez segundos de diferencia: la diferencia debe ser de unos 1200.
4. Pulsa **P**: el tick se detiene, aparece `PAUSA`, pero la cámara sigue girando (la pausa solo detiene la simulación).
5. Ejecuta `tools/run_tests.sh` y localiza la prueba «10 s simulées = 1200 ticks». Comprueba exactamente lo que acabas de observar.

### ✏️ Ejercicio

**Cambia `TICK_RATE` a 60 y vuelve a ejecutar las pruebas: ¿qué ocurre?**

1. En `game/src/core/sim_clock.gd`, sustituye `const TICK_RATE: int = 120` por `const TICK_RATE: int = 60`.
2. Ejecuta `tools/run_tests.sh`.
3. Observa: la prueba «10 s simulées = 1200 ticks» **falla**, porque la prueba escribe el valor 1200 directamente (= 10 × 120). Con 60 Hz se obtienen unos 600 ticks.
4. Pregúntate: ¿el problema está en la simulación o en la prueba? Respuesta: la prueba supone una frecuencia de 120 Hz sin decirlo. Una mejora posible es sustituir `1200` por `10 * SimClockScript.TICK_RATE` en `game/tests/test_runner.gd`.
5. Vuelve a poner `120`. Todas las pruebas deben pasar de nuevo.

---

## d. Separar simulación y visualización

### 🧠 Explicación

El juego contiene **dos capas** que nunca deben mezclarse:

1. **La simulación** (`src/sim/`): describe *lo que ocurre*: posición, rumbo, altitud. No sabe lo que es una pantalla. Solo avanza mediante `step(dt)`.
2. **La visualización** (`src/world/`): describe *lo que se ve*. Lee el estado de la simulación y lo dibuja, interpolando entre dos ticks.

Esta separación tiene tres ventajas: la simulación puede **probarse** sin ventana; puede **reproducirse** de forma idéntica (repeticiones, red); y se puede **cambiar la visualización** sin tocar la física.

**La simulación: `DemoThermalPilot`.** Es una clase `RefCounted` (no un `Node`): no está en el árbol de escena y no tiene renderizado. Extracto de `game/src/sim/demo_thermal_pilot.gd`:

```gdscript
func step(dt: float) -> void:
	heading = fposmod(heading + (airspeed / radius) * dt, TAU)
	var alt := position.y + climb_rate * dt
	if alt > ceiling_alt:
		alt = floor_alt
	position = Vector3(center.x + cos(heading) * radius, alt, center.z + sin(heading) * radius)
```

Este piloto describe un círculo de 60 m de radio a 10 m/s, y sube a 1,8 m/s. Cuando alcanza el **techo** (`ceiling_alt`), vuelve al **suelo** (`floor_alt`): es una térmica que se «recarga». Observa que `dt` es un parámetro: la función no sabe si se la llama a 120 Hz o a 30 Hz. Se limita a avanzar `dt`.

**La visualización: `GhostPilotView`.** Este nodo 3D lee la simulación y la dibuja. Extracto de `game/src/world/ghost_pilot_view.gd`:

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

El mecanismo, paso a paso:

- `setup()` conecta la señal `SimClock.ticked` a `_on_tick`. Así, en cada tick la simulación avanza **y después** la visualización guarda el estado anterior (`_prev_pos`).
- `_process` (a la frecuencia de la pantalla) calcula la posición intermedia: `lerp` significa «interpolación lineal»; `_prev_pos.lerp(pilot.position, a)` da el punto a la fracción `a` del camino.
- **`lerp_angle` y no `lerp`**: un rumbo es un ángulo, y los ángulos «dan la vuelta». Entre 350° y 10°, un `lerp` clásico daría casi una vuelta completa (340° de recorrido) en lugar de 20°. `lerp_angle` toma el camino más corto, de 20°.

**El caso del salto techo → suelo.** Cuando el piloto alcanza el techo, vuelve al suelo **en un solo tick**: la posición cambia 900 m de golpe. Si se interpolara, se vería al piloto «atravesar» el valle durante una imagen. El código detecta un salto de más de 50 m de altitud entre dos ticks y, en ese caso, muestra directamente la posición real (`p = pilot.position`). El valor 50 m es un compromiso: una subida normal da 1,8 m/s × 8 ms ≈ 0,015 m por tick, así que una diferencia de 50 m solo puede ser un salto.

**La inclinación en el viraje.** Un parapente que gira de forma estable se inclina. La sustentación es perpendicular a la vela. Cuando la vela está inclinada un ángulo φ, la sustentación tiene dos componentes: una vertical, que equilibra el peso, y una horizontal, que aporta la **fuerza centrípeta** que mantiene el giro. De ahí el equilibrio:

tan(φ) = V² / (g · R)

Para V = 10 m/s y R = 60 m: V² = 100 y g · R = 9,81 × 60 ≈ 588,6, luego tan(φ) ≈ 0,170 y **φ ≈ 9,6°**. Es el valor que calcula `bank_angle()`:

```gdscript
func bank_angle() -> float:
	return atan(airspeed * airspeed / (9.81 * radius))
```

El vector «arriba» de la vela lo construye `banked_up()`:

```gdscript
static func banked_up(pos: Vector3, turn_center: Vector3, bank: float) -> Vector3:
	var inward := Vector3(turn_center.x - pos.x, 0.0, turn_center.z - pos.z).normalized()
	return (Vector3.UP * cos(bank) + inward * sin(bank)).normalized()
```

Parte de la vertical y se inclina hacia el centro del círculo (`inward`) un ángulo `bank`. `Basis.looking_at(fwd, up)` orienta después el visual: el eje delantero sigue la dirección de vuelo, y el eje superior sigue ese vector.

**¿Por qué construir el «arriba» hacia el centro y no elegir un signo?** Una rotación «de 28°» fijada a mano supone un sentido de giro y una convención de ejes. El rumbo aumenta en un sentido (`heading + …`), así que un signo fijado a mano solo es correcto en un sentido. Construir el vector a partir de la posición del piloto y del centro del giro da el resultado correcto, sea cual sea el sentido de rotación.

> **Retorno del cliente.** La vela se inclinaba hacia el **exterior** del viraje. Era un error de signo, y además el ángulo (28°) era demasiado grande: con la fórmula anterior se obtiene unos 9,6°. El test de regresión `test_bank_into_turn` comprueba ahora que la parte superior de la vela apunta hacia el centro en todo el círculo (parte k).

### 🛠️ Práctica

1. Abre `game/src/sim/demo_thermal_pilot.gd` y localiza `extends RefCounted`. No hay **ningún** `Node` ni `Camera`: es la señal de una simulación pura.
2. Abre `game/src/world/ghost_pilot_view.gd` y localiza `extends Node3D`. Es un nodo: forma parte de la escena.
3. Ejecuta el juego, pulsa **V** para seguir al piloto, y observa el viraje.
4. En `game/src/ui/debug_hud.gd`, la línea `var alt := pilot.position.y if pilot else 0.0` lee la simulación para mostrarla: ese es el sentido normal de la dependencia (la visualización lee la simulación, nunca al revés).
5. Ejecuta `tools/run_tests.sh` y localiza la línea «voile inclinée vers l'intérieur du virage sur tout le cercle»: es el test de regresión del retorno del cliente (parte k).

### ✏️ Ejercicio

**Observa el salto del techo sin su limitador.**

1. En `game/src/world/ghost_pilot_view.gd`, sustituye el umbral `50.0` por `1000.0`.
2. En `game/scenes/boot/main.gd`, sustituye `pilot.ceiling_alt = pilot.floor_alt + 900.0` por `pilot.ceiling_alt = pilot.floor_alt + 120.0`. El ciclo dura entonces unos 67 s (120 m a 1,8 m/s) en lugar de 500 s.
3. Ejecuta el juego, sigue al piloto con **V** y espera a que vuelva al suelo. Puedes notar, durante una imagen, al piloto a **media altura** entre el techo y el suelo: es la interpolación atravesando el vacío.
4. Vuelve a poner `50.0` en `ghost_pilot_view.gd` y `900.0` en `main.gd`.

**Segundo ejercicio: cambia el radio.** El viraje es el núcleo de la física anterior.

1. En `game/src/sim/demo_thermal_pilot.gd`, sustituye `var radius: float = 60.0` por `var radius: float = 30.0`.
2. Calcula la inclinación esperada: tan(φ) = 10² / (9,81 × 30) ≈ 0,340, luego φ ≈ **18,8°**. Verifica el cálculo antes de lanzar el test.
3. Ejecuta `tools/run_tests.sh`. El test «inclinaison physique…» **falla**: su línea muestra `FAIL` y el código de salida vale `1`. Es normal: el test fija el valor esperado para R = 60 m (margen de 8° a 12°). Cambiar el radio cambia la física, así que el test debe actualizarse para el nuevo radio. El primer control, «voile inclinée vers l'intérieur…», sigue pasando.
4. Deshaz el cambio (`60.0`) y vuelve a ejecutar las pruebas: deben volver a mostrar `8 test(s), 0 échec(s)`.

---

## e. Determinismo

### 🧠 Explicación

**Definición.** Un programa es **determinista** si, partiendo del mismo estado inicial y con las mismas entradas, produce siempre exactamente el mismo resultado. En una simulación de vuelo es esencial: queremos poder repetir un vuelo, comparar dos ejecuciones y, algún día, sincronizar jugadores por Internet.

**Lo que rompe el determinismo.**

| Origen | Ejemplo | Solución del proyecto |
|---|---|---|
| **Delta variable** | `position += velocidad * delta` donde `delta` depende de la imagen | Usar únicamente `dt` = `SimClock.DT` |
| **Aleatoriedad global** | `randf()`: semilla distinta en cada ejecución | `RandomNumberGenerator` con una `seed` fija |
| **Orden de ejecución** | dos scripts que se llaman en un orden distinto según la máquina | reloj único, emisión ordenada de los ticks |
| **Aritmética de coma flotante** | `(a + b) + c` ≠ `a + (b + c)` en el último bit | el mismo orden de operaciones en cada ejecución |

**La regla del proyecto** (ADR-005): el código de `src/sim/` es una clase pura, la aleatoriedad siempre usa semilla, y el delta de la imagen nunca entra en la simulación.

**El límite honesto.** En una misma máquina y un mismo navegador, el resultado es reproducible **bit a bit**. Entre plataformas (un Mac nativo y Chrome, por ejemplo), funciones como `sin` o `exp` pueden dar resultados que difieren en el último bit. Por eso las futuras repeticiones y fantasmas guardarán **entradas** e **instantáneas** periódicas para resincronizarse (ADR-005).

**¿Dónde está el determinismo en el código?**

- En `game/src/sim/demo_thermal_pilot.gd`, el paso solo usa `dt` (ver la parte d).
- En `game/src/world/terrain_generator.gd`, el bosque usa su propio generador con semilla:

```gdscript
var rng := RandomNumberGenerator.new()
rng.seed = seed + 7
```

- El terreno usa `FastNoiseLite` con semilla fija, así que la altitud en cada punto es la misma en cada ejecución.

**Prueba de determinismo.** La prueba `test_pilot_determinism` ejecuta 50 000 pasos de simulación con dos pilotos idénticos y compara sus huellas (`state_hash()`). Si el resultado difiere, la prueba falla.

### 🛠️ Práctica

1. Ejecuta `tools/run_tests.sh` y localiza las líneas «pilote : 50 000 pas → états identiques» y «terrain : même graine → mêmes altitudes».
2. Busca las fuentes de aleatoriedad en el código:

```bash
grep -rn "randf" game/src
```

Verás `rng.randf_range` y `rng.randf()`: son métodos **de un objeto** `RandomNumberGenerator` con semilla. Una función global `randf()` (sin `rng.`) sería un problema: no tiene semilla.

### ✏️ Ejercicio

**Haz fallar el determinismo a propósito, y luego deshaz el cambio.**

1. En `game/src/sim/demo_thermal_pilot.gd`, dentro de `step`, añade una línea antes del cálculo de `alt`: `climb_rate += randf() * 0.001`.
2. Ejecuta `tools/run_tests.sh`. La prueba «pilote : 50 000 pas → états identiques» debe **fallar**, porque cada piloto recibe un valor aleatorio distinto.
3. Explica en una frase por qué `randf()` (global, sin semilla) rompe el determinismo, mientras que `rng.randf()` de un `RandomNumberGenerator` con semilla no lo rompe.
4. Deshaz el cambio y vuelve a ejecutar las pruebas: deben pasar de nuevo.

---

## f. Generación procedural del terreno

### 🧠 Explicación

**Procedural** significa que el relieve no se dibuja a mano ni se carga desde un archivo: se **calcula** con una fórmula. Ventaja: no hay nada que descargar, el peso es mínimo, y una semilla basta para recrear exactamente la misma montaña. El Hito 1 sustituirá este módulo por datos reales (MDT), pero la función de altura seguirá siendo útil.

**El ruido: `FastNoiseLite`.** Godot proporciona un generador de ruido coherente: dos puntos cercanos tienen valores cercanos, y dos puntos lejanos no están correlacionados. Con algunos parámetros se obtienen colinas naturales.

- `frequency`: el tamaño de los motivos (valor pequeño = formas grandes).
- `fractal_octaves`: el número de capas de detalle superpuestas.
- `FRACTAL_RIDGED`: un ruido «en crestas» que produce cordilleras marcadas.

**La función `height_at`.** Extracto de `game/src/world/terrain_generator.gd`:

```gdscript
func height_at(x: float, z: float) -> float:
	var d := Vector2(x, z).length() / (size_m * 0.5)
	var massif := exp(-d * d * 2.2)                  # dôme central
	var ridge := (_ridges.get_noise_2d(x, z) + 1.0) * 0.5  # arêtes 0..1
	var detail := _detail.get_noise_2d(x, z)
	return 380.0 + 2100.0 * massif * (0.35 + 0.65 * ridge) + 90.0 * detail - 120.0 * (1.0 - massif)
```

Desglosada:

- `d` es la distancia al centro, normalizada: 0 en el centro, 1 en el punto medio de un borde.
- `massif = exp(-d² × 2,2)` vale 1 en el centro y decrece rápido: es la **cúpula** que hace una gran montaña en medio y un valle en el perímetro.
- `ridge` es el ruido de crestas llevado de −1..1 a 0..1.
- La altura final combina una base de 380 m, un macizo de 2100 m modulado por las crestas, un detalle de ±90 m, y una depresión de 120 m en la periferia (contribuye a que aparezca el lago).

Esta función es **pura**: solo depende de `(x, z)` y de la semilla. Por eso se puede llamar desde la física (conocer la altitud del suelo) sin leer la malla.

**Construir la malla: `build_mesh()`.** El terreno es una rejilla de `resolution × resolution` celdas (256 × 256 en el Hito 0), es decir, 257 × 257 vértices. Cada celda mide 8000 / 256 = 31,25 m de lado.

Pasos:

1. **Calcular las alturas** en la rejilla de vértices: `heights[j * n + i] = height_at(...)`. El arreglo está aplanado: el índice de un punto de la rejilla `(i, j)` es `j * n + i`.
2. **Colocar los vértices**: `Vector3(x, altura, z)`.
3. **Calcular las normales por diferencias centrales.** La normal de una superficie `y = h(x, z)` es proporcional a `(−∂h/∂x, 1, −∂h/∂z)`. La derivada se aproxima con la diferencia entre vecinos:

```gdscript
var hl := heights[j * n + maxi(i - 1, 0)]
var hr := heights[j * n + mini(i + 1, n - 1)]
var hd := heights[maxi(j - 1, 0) * n + i]
var hu := heights[mini(j + 1, n - 1) * n + i]
normals[k] = Vector3(hl - hr, 2.0 * step, hd - hu).normalized()
```

`maxi` y `mini` acotan los índices al borde de la rejilla. La derivada vale `(hr − hl) / (2 × step)`. Se multiplican las tres componentes por `2 × step` para eliminar el denominador: la componente vertical pasa a valer `2 × step`, y las otras dos pasan a ser `hl − hr` y `hd − hu`. Solo importa la dirección, así que el resultado se normaliza para obtener un vector de longitud 1.

4. **Construir los triángulos.** Cada celda cuadrada se divide en **dos triángulos**. Con `a` la esquina superior izquierda, `b` su vecino de la derecha, `c` el vecino de abajo y `d` la esquina diagonal:

```gdscript
indices[t] = a; indices[t + 1] = b; indices[t + 2] = c
indices[t + 3] = b; indices[t + 4] = d; indices[t + 5] = c
```

Lo que da:

```
a ───── b        triángulo 1: a, b, c
│     / │        triángulo 2: b, d, c
│   /   │
│ /     │
c ───── d
```

**El sentido de enrollamiento.** Godot considera que una cara está «de frente» cuando sus vértices se suceden en el sentido **horario** visto desde delante. Aquí, visto desde el cielo, la secuencia `a → b → c` gira en sentido horario: el terreno es visible desde arriba, y el descarte `cull_back` del shader conserva las caras deseadas.

> **Nota.** El comentario del código lo recuerda: «Ordre horaire vu du dessus = face avant chez Godot» (orden horario visto desde arriba = cara frontal en Godot). Si inviertes el orden de los índices, el terreno se vuelve invisible desde el cielo (¡pruébalo!).

**Las UV** (`uvs[k]`) dan coordenadas de 0 a 1 sobre la superficie. En el Hito 0 ninguna textura las usa, pero quedan preparadas para texturas futuras.

**Ensamblar la malla.** Se guardan los arreglos en `arrays` y después:

```gdscript
var mesh := ArrayMesh.new()
mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
```

Un `ArrayMesh` puede contener varias «superficies» (una por material). Aquí solo hay una.

### 🛠️ Práctica

1. En `game/scenes/boot/main.gd`, localiza `terrain.build_mesh()`.
2. Ejecuta el juego y observa la cúpula central y el lago. Pulsa **V**, luego aleja la cámara con la rueda.
3. Abre `game/src/world/terrain_generator.gd` y localiza `var resolution: int = 256`. Calcula el número de triángulos: 256 × 256 celdas × 2 triángulos = 131 072 triángulos para el terreno.

### ✏️ Ejercicio

**Cambia la semilla del terreno.**

1. En `game/src/world/terrain_generator.gd`, sustituye `var seed: int = 1337` por `var seed: int = 2024`.
2. Ejecuta el juego: el relieve cambia por completo, y el bosque también (usa `seed + 7`).
3. Ejecuta `tools/run_tests.sh`. Sorpresa: la prueba «cumbre central creíble» da siempre **2480 m**, sea cual sea la semilla. ¿Por qué? El ruido simplex vale exactamente 0 en el origen (0, 0), así que el ruido «ridged» vale siempre 1 (una cresta) y el ruido de detalle 0: `height_at(0, 0)` = 380 + 2100 × 1 = 2480 m. La cumbre central está garantizada; solo cambia el relieve alrededor.
4. Vuelve a poner 1337 para recuperar el relieve de referencia.

---

## g. El shader del terreno

### 🧠 Explicación

Un **shader** es un pequeño programa que se ejecuta en la tarjeta gráfica. Hay dos etapas principales:

- el **vertex shader** (`vertex()`): se ejecuta para cada **vértice** y puede modificar su posición o sus normales;
- el **fragment shader** (`fragment()`): se ejecuta para cada **píxel** y decide su color.

Las dos etapas se comunican mediante **varyings**: variables declaradas fuera de las funciones. El vertex shader las escribe; Godot las interpola entre vértices; el fragment shader las lee. En `game/shaders/terrain.gdshader`:

```glsl
varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
```

`VERTEX` y `NORMAL` son los datos del vértice, en el espacio del modelo. `MODEL_MATRIX` los transforma a coordenadas del mundo. El `1.0` (punto) y el `0.0` (dirección) indican si se aplica la traslación o no.

**La elección del color.** En `fragment()`:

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

Lectura capa por capa:

1. **`slope`**: la componente vertical de la normal (`world_normal.y`) vale 1 en un llano y 0 en una pared vertical. `1 − y` da, por tanto, 0 para el llano y 1 para la vertical.
2. **`mix(a, b, t)`**: mezcla lineal; vale `a` cuando `t = 0` y `b` cuando `t = 1`.
3. **`smoothstep(borde1, borde2, x)`**: devuelve 0 por debajo de `borde1`, 1 por encima de `borde2`, y una curva suave en forma de «S» entre ambos. Es lo que evita una frontera demasiado brusca entre pradera y pasto de altura.
4. **El ruido de valor** `vnoise`: un valor aleatorio por nodo de una rejilla, interpolado suavemente entre nodos (`u = f²(3 − 2f)`). Rompe la uniformidad sin cargar ninguna textura.

El color pasa así, sucesivamente, de la **pradera** (`valley_green`) al **pasto de altura** (`alpine_green`) según la altitud, luego a la **roca** en las pendientes pronunciadas, y por último a la **nieve** por encima de `snow_line` (2050 m), salvo en las paredes demasiado verticales.

Los `uniform` (`valley_green`, `snow_line`, etc.) son parámetros ajustables desde el código (`ShaderMaterial.set_shader_parameter`). Aquí conservan sus valores por defecto declarados en el shader.

### 🛠️ Práctica

1. Abre `game/shaders/terrain.gdshader` en el editor (doble clic en el sistema de archivos).
2. Localiza `source_color` en las declaraciones `uniform`: es una indicación que convierte el color del espacio sRGB al espacio lineal, lo que da colores más justos.
3. Ejecuta el juego y localiza la nieve en las cumbres.

### ✏️ Ejercicio

**Haz bajar la nieve.**

1. En `game/shaders/terrain.gdshader`, sustituye `uniform float snow_line = 2050.0;` por `uniform float snow_line = 1600.0;`.
2. Ejecuta el juego: la nieve debe bajar por las crestas. Comprueba que no cubre las paredes empinadas (el factor `1.0 - smoothstep(0.38, 0.55, slope)` la retira).
3. Vuelve a poner `2050.0`.

---

## h. El bosque en MultiMesh

### 🧠 Explicación

**El coste de un dibujo.** Cada vez que el procesador pide a la tarjeta gráfica que dibuje un objeto, hay un coste (una **llamada de dibujo**, *draw call*). Seis mil árboles en seis mil nodos `MeshInstance3D` supondrían seis mil llamadas: el navegador se ahogaría. Un **MultiMesh** contiene **una sola malla** y una lista de **transformaciones** (posición, rotación, tamaño). La tarjeta gráfica dibuja todas las instancias en **una sola llamada**.

**Colocación con semilla fija.** En `game/src/world/terrain_generator.gd`:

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

Esta técnica se llama **rechazo** (*rejection sampling*): se sortea un punto al azar, se conserva si cumple las reglas (altitud entre 420 y 1500 m, pendiente suave, sin claro), y si no, se sortea otro. `tries < count * 8` limita el número de intentos: si el mapa es demasiado restrictivo, nos detenemos en lugar de dar vueltas indefinidamente. El resultado puede contener **menos** árboles de los pedidos.

La prueba de pendiente compara la altitud en un punto con la que hay a 10 m en x y en z. La suma de ambas diferencias es una buena aproximación de la pendiente local.

**Puesta en escena.** En `game/scenes/boot/main.gd`:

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

El cono es un `CylinderMesh` de radio 0 en la cima y 4 m en la base, de 16 m de alto, centrado en su origen. El `+ 8.0` sube su base al nivel del suelo. Las sombras están desactivadas para el bosque: sería costoso de calcular y apenas se notaría.

### 🛠️ Práctica

1. En `main.gd`, localiza `terrain.forest_transforms(6000)` y `mmi.name = "Forest"`.
2. Ejecuta el juego y observa el bosque en las laderas entre 420 y 1500 m, fuera del lago.
3. Temporalmente, añade `print(transforms.size())` justo después de la línea `var transforms := ...`. Ejecuta el juego y lee el resultado en la salida del editor. Quita la línea después.

### ✏️ Ejercicio

**Haz el bosque más escaso en las pendientes.**

1. En `terrain_generator.gd`, cambia `if slope > 9.0:` por `if slope > 4.0:`.
2. Ejecuta el juego: los árboles solo crecen en las zonas llanas. Cuenta los árboles con el método de la parte de Práctica.
3. Vuelve a poner `9.0`.

---

## i. Entorno: cielo, neblina, luz

### 🧠 Explicación

El renderizado de una escena 3D depende del entorno: lo que se ve a lo lejos, el color del cielo y la luz del sol. En `game/scenes/boot/main.gd`, `_build_environment()` construye tres cosas.

**1. Un cielo procedural.** `ProceduralSkyMaterial` calcula el cielo a partir de cuatro colores (cenit, horizonte, horizonte del suelo, fondo del suelo). No hay ninguna imagen que cargar: el cielo es una fórmula. El `Sky` lo contiene, y `Environment.BG_SKY` lo usa como fondo. La luz ambiental (la luz «difusa» que llega de todas partes) también se toma del cielo: `ambient_light_source = AMBIENT_SOURCE_SKY`, con una energía de `0.25`.

**2. La neblina atmosférica.** Cuanto más lejos está un objeto, más se funde con el color del aire. Es una pista de profundidad muy potente, y una técnica poco costosa:

```gdscript
env.fog_enabled = true
env.fog_light_color = Color(0.62, 0.74, 0.88)
env.fog_density = 0.000035
env.fog_sky_affect = 0.0
```

La densidad `0.000035` es **muy baja**. Se redujo durante la primera prueba en el navegador: el valor inicial de `0.00012` descoloría la imagen. El relieve lejano perdía contraste y se fundía con la neblina. Es un caso típico: un valor que parece correcto sobre el papel debe **verificarse en pantalla**. `fog_sky_affect = 0.0` mantiene el cielo nítido.

La luz ambiental también se redujo: la imagen estaba «descolorida» y la luz difusa demasiado fuerte aplastaba los contrastes entre las caras soleadas y las caras en sombra. El valor actual es `ambient_light_energy = 0.25`.

**3. Tonemapping y sol.** El **tonemapping** convierte la luz calculada (que puede superar 1, es decir, «demasiado blanco») a lo que puede mostrar la pantalla. Godot ofrece ACES, una curva de referencia que preserva los colores saturados:

```gdscript
env.tonemap_mode = Environment.TONE_MAPPER_ACES
env.tonemap_exposure = 0.9
```

El sol es una `DirectionalLight3D`: una luz «en el infinito», paralela, como el sol real.

```gdscript
sun.rotation_degrees = Vector3(-38.0, -35.0, 0.0)
sun.light_energy = 1.15
sun.shadow_enabled = true
sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
sun.directional_shadow_max_distance = 2000.0
```

El ángulo de `-38°` da un sol bastante alto. `SHADOW_PARALLEL_2_SPLITS` divide las sombras en **dos cascadas**: un mapa muy nítido cerca de la cámara y un mapa más grueso a lo lejos. `directional_shadow_max_distance` limita las sombras a 2 km de la cámara: más allá costarían demasiado y no se verían. El tamaño del mapa de sombras (2048 px) se ajusta en `project.godot`, sección `[rendering]`.

**El lago.** Un plano de 60 km de lado, colocado a 300 m de altitud, cubre todo el horizonte. Como la neblina vuelve invisible el borde lejano, el macizo parece una isla. El color es oscuro y la rugosidad baja (`roughness = 0.25`) para sugerir un agua en calma.

### 🛠️ Práctica

1. Abre `main.gd` y localiza `_build_environment()`.
2. Ejecuta el juego, mira el fondo y luego acércate al horizonte: la neblina debe suavizar las crestas lejanas sin borrarlas.
3. Ejecuta el juego desde Safari y desde Chrome y compara los colores. Anota las diferencias que veas en pantalla.

### ✏️ Ejercicio

**Repite el error y corrígelo.**

1. En `main.gd`, vuelve a poner `env.fog_density = 0.00012`.
2. Ejecuta el juego y observa: el relieve lejano se vuelve gris y el contraste baja.
3. Vuelve a poner `0.000035`. Explica en dos frases por qué un valor «correcto sobre el papel» no basta, y por qué hay que verificar siempre en pantalla.

---

## j. HUD y traducción

### 🧠 Explicación

**Los textos nunca se escriben directamente en el código.** En lugar de escribir «Altitude», se escribe `tr("STAT_ALT")`. `tr()` busca la clave en los archivos de traducción según el idioma activo. Así, cambiar de idioma no requiere modificar el código (ADR-011).

**El archivo `game/i18n/strings.csv`** es una tabla: una línea por clave, una columna por idioma.

```csv
keys,fr,en,es
TITLE,Ch'Mickair,Ch'Mickair,Ch'Mickair
STAT_ALT,Altitude pilote,Pilot altitude,Altitud piloto
STAT_VARIO,Vario,Vario,Vario
PAUSED,PAUSE,PAUSED,PAUSA
```

Godot importa este CSV y produce los archivos `strings.fr.translation`, `strings.en.translation` y `strings.es.translation`. Son archivos **compilados** y están ignorados por Git: siempre se modifica el CSV. Añadir un idioma consiste en añadir una columna (ver el ejercicio).

**El autoload `Settings`** (`game/src/core/settings.gd`) gestiona el idioma:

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

- Al arrancar, el idioma viene del navegador (`OS.get_locale_language()` en la Web). Si no está en `LOCALES`, se toma el inglés.
- `cycle_locale()` pasa al idioma siguiente. El operador `%` (módulo) vuelve al primer idioma después del último.
- La señal `locale_changed` avisa a las interfaces. El HUD está suscrito a ella:

```gdscript
Settings.locale_changed.connect(func(_l: String) -> void: _refresh_text())
```

Así, los textos se recalculan en cada cambio, sin reiniciar el juego.

**Los diagnósticos** del HUD (`game/src/ui/debug_hud.gd`) combinan texto traducido y valores que cambian, usando el operador `%`:

```gdscript
_stats.text = "%s : %d   |   %s : %s   |   ..." % [
	tr("STAT_FPS"), Engine.get_frames_per_second(),
	...
]
```

### 🛠️ Práctica

1. Ejecuta el juego y pulsa **L**: el texto pasa del francés al inglés, luego al español, y vuelve al francés.
2. Abre `game/i18n/strings.csv` con un editor de texto (o una hoja de cálculo). Localiza la clave `HELP`: su valor contiene comas, por eso va entre comillas `"`.
3. Modifica el valor francés de `TITLE` (por ejemplo, añade «v0»), y después vuelve a Godot: el editor reimporta el CSV. Ejecuta el juego, comprueba el cambio y deshácelo.

### ✏️ Ejercicio

**Añade un cuarto idioma: el alemán.**

1. En `game/i18n/strings.csv`, añade una columna `de`: la cabecera pasa a ser `keys,fr,en,es,de`, y cada línea recibe un valor alemán en la última posición. Para empezar, traduce solo algunas claves, por ejemplo `PAUSED,PAUSE,PAUSED,PAUSA,PAUSIERT`. Una clave sin valor alemán recurre al idioma de respaldo, definido por `locale/fallback` en `project.godot` (el inglés).
2. En `game/src/core/settings.gd`, añade `"de"` a `LOCALES`: `["fr", "en", "es", "de"]`.
3. Reimporta el proyecto en el editor (ábrelo; Godot regenera los `.translation`). Comprueba que `project.godot` contiene la lista de traducciones: si `strings.de.translation` no aparece, añádelo a `locale/translations`.
4. Ejecuta el juego y pulsa **L**: debe aparecer el cuarto idioma. Si el idioma del navegador es el alemán, el juego arranca ahora en alemán, porque `Settings._ready()` acepta cualquier idioma presente en `LOCALES`.

Pregunta: ¿por qué no ha sido necesario modificar `debug_hud.gd`? (Pista: ¿qué hace `tr()` con el idioma activo, y qué hace `cycle_locale()`?)

---

## k. Pruebas automáticas sin ventana

### 🧠 Explicación

Una prueba automática verifica una regla **sin** intervención humana. Aquí, las reglas que nunca deben romperse están en `game/tests/test_runner.gd`.

**Un script que no es una escena.** La mayoría de los scripts de Godot extienden `Node`. La prueba extiende `SceneTree`: es la raíz de la ejecución, lo que permite escribir un programa que arranca y termina sin ventana.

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

- `_initialize()` se llama al arrancar el script;
- `quit(código)` cierra Godot y devuelve el código de salida: `0` para éxito, `1` para fallo. Es el código que lee un script de integración continua.

**La función `check`** cuenta las verificaciones:

```gdscript
func check(cond: bool, name: String) -> void:
	_count += 1
	if cond:
		print("  OK   ", name)
	else:
		_failures += 1
		printerr("  FAIL ", name)
```

`print` escribe en la salida estándar; `printerr` escribe en la salida de error. En la Terminal aparecen ambas, pero un fallo se reconoce por `FAIL`.

**Las cinco pruebas**, que contienen ocho verificaciones:

| Función | Lo que verifica |
|---|---|
| `test_fixed_step_independent_of_framerate` | 10 s simulados dan 1200 ticks a 30, 60, 144 y 47,3 IPS, y un estado idéntico |
| `test_spiral_of_death_guard` | un delta enorme nunca produce más de 12 ticks |
| `test_pilot_determinism` | dos pilotos idénticos tras 50 000 pasos tienen el mismo estado |
| `test_terrain_determinism` | misma semilla, mismas altitudes; cumbre central entre 1500 y 3500 m |
| `test_bank_into_turn` | la vela sigue inclinada hacia el centro en todo el círculo; inclinación física entre 8° y 12° (≈ 9,6° esperados) |

La prueba del paso fijo usa `SimClockScript.new()` y no el autoload `SimClock`: una prueba debe crear sus propios objetos, para no depender del estado del juego.

**Leer la salida.** Ejemplo de salida correcta:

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

Un fallo muestra `FAIL` seguido del nombre de la verificación. El nombre aporta el contexto: indica *lo que se esperaba*.

> **Nota.** Todas las pruebas están en `game/tests/test_runner.gd`; para añadir una, crea una función `test_...()` y llámala en `_initialize()`.

### 🛠️ Práctica

1. Ejecuta `tools/run_tests.sh`. Cuenta las líneas `OK`: deben ser ocho.
2. Comprueba el código de salida: `tools/run_tests.sh; echo "código: $?"` debe mostrar `código: 0`.
3. Lee el comando exacto en `tools/run_tests.sh`: usa `--headless` (sin ventana) y `--script res://tests/test_runner.gd`.

### ✏️ Ejercicio

**Añade una prueba.**

1. En `test_runner.gd`, escribe una función:

```gdscript
func test_tick_rate_constant() -> void:
	check(is_equal_approx(SimClockScript.DT, 1.0 / 120.0), "horloge : DT vaut 1/120 s")
```

2. Añade la llamada `test_tick_rate_constant()` en `_initialize()`, antes de la línea `print`.
3. Ejecuta `tools/run_tests.sh`: la salida debe mostrar `9 test(s), 0 échec(s)`.
4. Extra: haz fallar la prueba a propósito (cambia `120.0` por `60.0`), comprueba que aparece `FAIL` y que el código de salida es `1`, y luego deshaz el cambio.

---

## l. Exportación Web

### 🧠 Explicación

**El preajuste de exportación.** El archivo `game/export_presets.cfg` describe cómo fabricar la versión Web. Lo escribe el editor (**Proyecto → Exportar**), pero está versionado: todos exportan de la misma manera. Extracto:

```ini
[preset.0]

name="Web"
platform="Web"
runnable=true
export_filter="all_resources"
exclude_filter="tests/*"
export_path="../build/web/index.html"
```

- `exclude_filter="tests/*"`: las pruebas no se incluyen en el juego final.
- `export_path="../build/web/index.html"`: la ruta es **relativa a la carpeta `game/`**, así que la versión queda en `build/web/` en la raíz del repositorio.

**Sin hilos** (ADR-003):

```ini
[preset.0.options]

variant/thread_support=false
```

Los hilos (*threads*) del navegador (Web Workers) exigen cabeceras HTTP especiales, COOP y COEP. Muchos alojamientos gratuitos no las permiten, y Safari/iOS las gestionan mal. Sin hilos, el juego arranca **en cualquier parte**, desde cualquier alojamiento estático. El precio: todo funciona en un único núcleo. Por eso la simulación debe mantenerse ligera (ADR-009).

**Las cabeceras COOP/COEP** se envían de todos modos desde `tools/serve_web.py`, «listas por si algún día activamos los hilos». Hoy no son necesarias.

**El formato de la versión.** La exportación produce:

| Archivo | Función | Tamaño (Hito 0) |
|---|---|---|
| `index.html` | página que carga el motor | ~5 Ko |
| `index.js` | pegamento JavaScript de Godot | ~280 Ko |
| `index.wasm` | el motor Godot compilado en WebAssembly | ~39 Mo |
| `index.pck` | el proyecto: scripts, escenas, shader, traducciones | ~33 Ko |
| `index.*.worklet.js`, iconos | audio e iconos | algunos Ko |

**WebAssembly (wasm)** es un formato binario que los navegadores ejecutan a una velocidad próxima a la nativa. Se compila el Godot completo: por eso el `.wasm` pesa 39 Mo. El total ronda los **38 Mo** (ADR-009), y unos **10 Mo** comprimidos. Los alojamientos comprimen estos archivos (gzip o brotli): el orden de magnitud de 10 Mo comprimidos (ADR-009) es el que se observa en ellos. El servidor local `tools/serve_web.py`, en cambio, no comprime.

**¿Por qué un servidor y no `file://`?** El navegador rechaza cargar el `.wasm` y el `.pck` desde un archivo local, por seguridad. Un servidor HTTP es imprescindible, incluso para una prueba en local.

### 🛠️ Práctica

1. Ejecuta `tools/export_web.sh`. El script muestra el tamaño final de la carpeta.
2. Lista los archivos:

```bash
ls -lh build/web/
```

Debes encontrar la tabla anterior.

3. Ejecuta `python3 tools/serve_web.py` y abre http://localhost:8060.

### ✏️ Ejercicio

**Comprueba que las pruebas no se exportan.**

1. Ejecuta `tools/export_web.sh`.
2. Busca el nombre del archivo de pruebas en el paquete:

```bash
grep -c "test_runner" build/web/index.pck
```

El resultado esperado es `0`, porque el filtro `tests/*` excluye la carpeta. Si obtienes otra cosa, lee `export_presets.cfg` y explica por qué.

3. Compara con el modo debug: `tools/export_web.sh debug`. Anota el tamaño de `index.wasm` en ambos casos (la versión debug suele ser más grande) y explica la diferencia.

---

## m. Calidad adaptativa (retorno del cliente: 30 IPS)

### 🧠 Explicación

**El fill-rate.** El *fill-rate* (tasa de relleno) es el número de píxeles que la GPU puede colorear por segundo. El navegador renderiza la escena a la resolución física de la pantalla, no al tamaño que anuncia la página. Una pantalla Retina tiene el doble de píxeles por lado, así que **cuatro veces más** a igual superficie. A pantalla completa, el MacBook muestra 3456 × 2234, es decir, unos **7,7 millones de píxeles**, frente a unos 3,1 M en nuestras pruebas. La GPU tiene entonces más píxeles que colorear de los que su cadencia le permite: ahí está el cuello de botella, y la simulación no tiene nada que ver.

**¿Por qué 30 IPS y no 50?** El navegador presenta las imágenes sincronizándose con la pantalla (sincronización vertical activada, `window/vsync/vsync_mode=1` en `project.godot`). En una pantalla de 60 Hz, una imagen que tarda 16,6 ms se presenta a tiempo. Una imagen que tarda 17 ms pierde la sincronización y espera a la siguiente: solo sale a los 33 ms. Las cadencias estables son, pues, 60, 30, 20 y 15 IPS (60 dividido entre 1, 2, 3 y 4). No hay escalón a 50: un ligero retraso cuesta la mitad de la frecuencia.

**Los escalones.** El archivo `game/src/core/quality.gd` define siete niveles, del más bonito al más ligero. `scale` es la fracción de la resolución de visualización que se usa para la 3D: el HUD, en cambio, sigue a resolución completa. En el nivel más bajo, la 3D tiene cuatro veces menos píxeles (0,5 × 0,5).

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

**El algoritmo `_adapt()`.** Una vez por segundo, `_process` calcula los IPS medidos (tras 2 s de carga). En modo `AUTO`, es `_adapt()` quien decide:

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

- por debajo de **54 IPS** (0,9 × 60), se baja un escalón; por debajo de **36 IPS** (0,6 × 60), dos escalones;
- a partir de **58,2 IPS** (0,97 × 60), se cuentan los segundos «buenos»; tras **4 segundos** seguidos, se sube un escalón (`level - 1`);
- entre ambos valores no cambia nada: es una zona de confort que evita los vaivenes.

**El escalón prohibido.** Si acabamos de subir un escalón y los IPS caen en la medición siguiente, el escalón que acaba de fallar se guarda en `_best_allowed`: ya no se vuelve a subir hasta él. Sin esta regla, el juego oscilaría sin fin entre dos niveles. La tecla G pone ese límite a cero.

**El arranque.** En `_ready()`, `DisplayServer.screen_get_scale()` devuelve el factor de escala de la pantalla (normalmente 2 en una Retina). A partir de 1,5, el juego arranca en el nivel 3 (75 %); si no, en el nivel 1 (100 %, sin MSAA).

**La tecla G.** `main.gd` llama a `Quality.cycle_mode()` cuando se pulsa la acción `quality_cycle`. El ciclo es: auto → alta (nivel 0) → media (nivel 3) → baja (nivel 6) → auto.

**El diagnóstico del navegador.** En la Web, cada segundo, `quality.gd` escribe mediante `JavaScriptBridge.eval` en el atributo `data-chmickair` del `<body>` una cadena del tipo `fps=… level=… scale=… mode=…`. `mode` es el valor de la enumeración: 0 = auto, 1 = alta, 2 = media, 3 = baja. Se lee en la consola con `document.body.dataset.chmickair`.

### 🛠️ Práctica

1. Ejecuta `tools/export_web.sh`, después `python3 tools/serve_web.py`, y abre http://localhost:8060.
2. Abre la consola de Chrome (**⌥⌘J** en Mac).
3. Escribe `document.body.dataset.chmickair` y pulsa Intro. El valor se actualiza cada segundo.
4. Abre `game/src/core/quality.gd` y localiza `LEVELS` y `_adapt()`. El archivo es un autoload: su nombre `Quality` se declara en `project.godot`.

### ✏️ Ejercicio

**Compara la calidad automática con la calidad baja.**

1. Ejecuta el juego en el navegador, abre la consola y escribe `document.body.dataset.chmickair`. Anota `level` y `scale`.
2. Pulsa tres veces **G** (auto → alta → media → baja). En el segundo siguiente, la consola debe mostrar `level=6 scale=0.50 mode=3`.
3. Compara la nitidez del relieve lejano con la del HUD. El HUD debe seguir nítido: solo se reduce la 3D. Explica por qué en una frase.
4. Pulsa **G** una cuarta vez para volver a **auto**. El nivel sube solo si los IPS lo permiten, tras unos segundos.

---

---

## ✅ Resumen

Al terminar el Hito 0, sabes:

- organizar un repositorio Git con el proyecto Godot en `game/` y saber qué debe ignorarse;
- configurar un proyecto Godot: renderer Compatibility, autoloads, acciones de entrada, traducciones;
- hacer una **simulación de paso fijo** (120 Hz) con un acumulador y una interpolación de visualización;
- separar una **simulación pura** de su **visualización**, y explicar por qué;
- calcular la **inclinación de un viraje** (tan(φ) = V²/(g·R)) y comprobar su sentido con una prueba;
- garantizar el **determinismo**: sin delta en la simulación, aleatoriedad con semilla;
- generar un **terreno procedural** con `FastNoiseLite`, y construir un `ArrayMesh` con normales y triángulos;
- escribir un **shader** que colorea según altitud y pendiente;
- dibujar **6000 árboles en una sola llamada** con un MultiMesh;
- ajustar un **entorno** (cielo, neblina, tonemapping, sol) y verificar el render en pantalla;
- traducir la interfaz con `tr()` y un CSV;
- escribir y ejecutar **pruebas sin ventana**;
- exportar para el **navegador** sin hilos, y servir la versión en local.
- mantener una cadencia estable en pantalla Retina gracias a una **calidad adaptativa** (resolución 3D, fill-rate).

**Las decisiones tomadas** están registradas en [decisiones-tecnicas.md](decisiones-tecnicas.md) (ADR-001 a ADR-012). Si cambias una decisión, añade una nueva ADR que sustituya a la anterior: nunca se borra una decisión.

## ➡️ Próximo hito

**Hito 1 — Mundo y senderismo.** Pasamos del valle de demostración a una **región real de 24 × 24 km**, en teselas con carga progresiva (*streaming*) y LOD (ADR-006). El jugador caminará a pie, seguirá senderos señalizados, podrá cansarse según la pendiente y el peso de la mochila, y encontrará despegues en un mapa. El módulo `terrain_generator.gd` se sustituirá por un sistema de teselas, alimentado con alturas reales (Copernicus GLO-30) para los lugares reales, y con ruido procedural para los lugares ficticios.

**Criterio de validación del cliente** (pliego de condiciones, parte D): caminar del punto A al punto B.
