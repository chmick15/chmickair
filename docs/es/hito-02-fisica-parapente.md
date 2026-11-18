# Hito 2 — Física del parapente

> **Objetivo del hito.** En el Hito 1, el caminante anda; aquí, vuela. Desaparece el piloto fantasma: lo sustituimos por un **modelo de vuelo** (una vela y un piloto unidos por sus líneas) que reacciona a los frenos, al acelerador, a la silla y al aire. El modelo está **calibrado con la ficha de una vela real**, la Windastur Bio M. Sabe inflar la vela, despegar, aterrizar, plegarse y reabrirse. Se muestra con su variómetro sonoro y sus cuatro cámaras. El aire sigue en calma: las térmicas y el viento llegan en el Hito 3.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el «por qué» y el «cómo», con los conceptos y las fórmulas.
> - 🛠️ **Práctica**: lo que escribes en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado verificable.
>
> Los fragmentos de código provienen del repositorio, con la ruta del archivo. Cuando una línea se añade o se simplifica para el curso, se indica: el archivo real no la contiene.

**Requisitos previos:** haber seguido [hito-01-mundo-senderismo.md](hito-01-mundo-senderismo.md). Al terminar este hito, `tools/run_tests.sh` debe mostrar `50 test(s), 0 échec(s)`: 30 verificaciones de los hitos anteriores y 20 verificaciones de vuelo.

**Mapa del repositorio (actualizado en el Hito 2):**

```
chmickair/
├── CLAUDE.md                 reglas del proyecto
├── docs/                     cursos FR + ES, ADR, pliego de condiciones, CHANGELOG
├── tools/
│   ├── calibrate_flight.sh   NUEVO: muestra la polar simulada (calibrado)
│   └── …                     godot.sh, run_tests.sh, export_web.sh, bake_region.sh
└── game/                     EL proyecto Godot (res://)
    ├── scenes/game/game.gd   director de orquesta: a pie Y en vuelo (paso de uno a otro)
    ├── src/
    │   ├── core/             input_setup.gd (teclas de vuelo), settings.gd (incidentes, modo accesible, variómetro)
    │   ├── sim/flight/       SIMULACIÓN PURA DEL VUELO: rigid_body, atmosphere, wing_spec,
    │   │                     paraglider, flight_bench, incident_bench
    │   ├── world/
    │   │   ├── flight/       paraglider_view (render), flight_audio (variómetro), flight_controls (teclado, mando)
    │   │   └── follow_camera.gd   las 4 vistas de vuelo
    │   └── ui/flight_hud.gd  instrumentos de vuelo
    ├── tools/flight_calibrate.gd   banco de calibrado (sin ventana)
    └── tests/test_flight.gd        20 verificaciones de vuelo
```

---

## a. Lo que debe sentir un piloto

### 🧠 Explicación

Un parapente no «cae»: **desciende avanzando**. Todo el pilotaje gira en torno al equilibrio entre dos velocidades. Cuatro nociones bastan para leer una ficha de vela.

- **La polar** relaciona la **velocidad en el aire** (la velocidad respecto del viento, la que siente el piloto) con la **tasa de caída** (la velocidad vertical hacia abajo). A cada velocidad le corresponde una caída.
- **La tasa de caída** (en m/s) es la velocidad vertical del piloto, contada negativa cuando desciende. En el código, es el `vario`: `pilot.velocity.y`. Una caída de 1,1 m/s pierde 66 m por minuto.
- **La finura** (o planeo) es la relación entre la distancia horizontal recorrida y la altura perdida: `finura = velocidad sobre el suelo / tasa de caída`. Una finura de 9 significa que, sin viento, el piloto recorre 9 m por cada metro perdido: 1 500 m de altura dan 13,5 km.
- **La incidencia** (ángulo de ataque, anotada α) es el ángulo entre la cuerda del perfil (la línea que va del borde de ataque al borde de salida) y el viento relativo. Al frenar, la incidencia aumenta.
- **La carga alar** es la masa volante dividida por la superficie de la vela. La Windastur Bio M tiene una superficie plana de 23,5 m² y un peso total volante (PTV) anunciado de 75 a 95 kg. Su carga alar va, pues, de 75 / 23,5 = **3,2 kg/m²** a 95 / 23,5 = **4,0 kg/m²**. El modelo usa por defecto 81 kg de piloto y 3,9 kg de vela, es decir 84,9 kg, o sea **3,6 kg/m²**. Cuanto más sube la carga, más deprisa vuela la vela, y más deprisa cae.

La ficha de la Windastur Bio M, talla M, da los siguientes objetivos. El modelo los persigue (ver la parte h):

| Ajuste | Ficha del fabricante | Simulado (ADR-019) |
|---|---|---|
| Brazos arriba («trim») | 38 km/h, finura 9,0 | 38,8 km/h, caída 1,16 m/s, finura 9,2 |
| Frenos 35 % (caída mínima) | caída 1,1 m/s | 31,6 km/h, caída 1,02 m/s |
| Acelerador a fondo | 51 km/h | 52,4 km/h, caída 2,15 m/s, finura 6,7 |

El piloto **siente** estos tres estados: con los brazos arriba vuela a unos 39 km/h descendiendo unos 1,2 m/s; con el freno al 35 % desciende lo más despacio (más lento que con brazos arriba, pero avanza menos: es el ajuste del planeo lento); con el acelerador, vuela a 52 km/h y desciende el doble de rápido. Con el acelerador, la finura cae a 6,7: se va más deprisa, pero se pierde más altura por cada kilómetro.

### 🛠️ Práctica

1. Muestra los objetivos de la ficha con `sed -n 59,63p game/src/sim/flight/wing_spec.gd`. Lees `target_trim_kmh`, `target_top_kmh`, `target_min_sink` y `target_glide`.
2. Localiza `windastur_bio_m()` (línea 68): ahí es donde la vela recibe su identidad (`cells = 46`, `certification = "EN-B"`).
3. Lanza `tools/calibrate_flight.sh` (parte h): la primera línea muestra los objetivos de la vela.

### ✏️ Ejercicio

1. Calcula la carga alar para un PTV de 75 kg y luego de 95 kg, con una superficie de 23,5 m². Resultados esperados: **3,2 kg/m²** y **4,0 kg/m²**.
2. Desde 1 500 m de altitud, sin viento, con una finura de 9,2, ¿qué distancia horizontal se puede recorrer? Resultado esperado: **13,8 km** (1 500 × 9,2).

---

## b. Fuerzas sobre un perfil: sustentación, resistencia, atmósfera

### 🧠 Explicación

Una vela es un perfil de ala extendido. El aire actúa sobre ella con una sola fuerza, que se descompone en dos:

- la **sustentación** L, perpendicular al viento relativo, que sostiene al piloto;
- la **resistencia** D, en la dirección del viento relativo, que frena el sistema.

Ambas se calculan con la misma receta:

```
L = Cl · q · S          D = Cd · q · S          q = ½ · ρ · V²
```

- **q** es la **presión dinámica** (en pascales): la energía cinética del aire contra una superficie. A 38,8 km/h (10,8 m/s) al nivel del mar, `q = ½ · 1,225 · 10,8² ≈ 71 Pa`. Crece con el **cuadrado** de la velocidad: al doble de velocidad, la fuerza se multiplica por cuatro.
- **S** es la superficie de referencia (23,5 m² planos para la Windastur).
- **Cl** y **Cd** son los **coeficientes** sin unidad. Solo dependen de la forma del perfil y de la incidencia. Son los que se calibran.
- **ρ** es la densidad del aire, en kg/m³.

**Los coeficientes del perfil.** El archivo `game/src/sim/flight/wing_spec.gd` contiene los valores por defecto. Los ángulos están en radianes:

```gdscript
var cl_slope: float = 3.6        ## dCl/dα
var alpha_zero: float = -0.105  ## α de portance nulle (profil très cambré)
var alpha_stall: float = 0.29    ## Décrochage (≈ 16,6°)
var cd0: float = 0.013           ## Traînée de profil
var cd_induced: float = 0.045    ## k : Cd += k·Cl²
```

- **Sustentación lineal.** Antes de la pérdida, `Cl = 3,6 · (α − α₀)`. Cada grado de incidencia añade unos 0,063 de Cl (3,6 × π/180).
- **Incidencia de sustentación nula.** `alpha_zero` vale −0,105 rad, es decir −6°. Un perfil simétrico solo sustenta a 0° de incidencia; este todavía sustenta a −6°, porque su perfil está muy combado. Esa combadura es la razón por la que una vela vuela con poca incidencia, y por tanto deprisa.
- **Resistencia polar.** El código sigue la polar clásica `Cd = cd0 + k·Cl²`. La resistencia de perfil `cd0` (0,013) es fija; la resistencia inducida `k·Cl²` (0,045·Cl²) crece con la sustentación. Ejemplos: con Cl = 0,5, Cd = 0,013 + 0,045 × 0,25 = 0,024; con Cl = 1,0, Cd = 0,058. Estos dos términos se oponen, y por eso existe una velocidad de finura máxima.
- **Pérdida.** Por encima de `alpha_stall` (0,29 rad, unos 16,6°), el flujo se despega del extradós. La sustentación cae (25 % de pérdida, `stall_lift_drop`) y la resistencia se dispara (`cd_stall` = 0,45). El código no hace un escalón brusco, sino una transición exponencial:

```gdscript
		var k := 1.0 - exp(-(alpha - a_stall) / 0.07)
		cl = cl_max * (1.0 - spec.stall_lift_drop * k)
```

**La atmósfera estándar.** `game/src/sim/flight/atmosphere.gd` da la densidad del aire según la altitud, con el modelo de atmósfera tipo de la OACI:

```gdscript
static func air_density(altitude_m: float) -> float:
	return 1.225 * pow(maxf(1.0 - 2.2558e-5 * altitude_m, 0.1), 4.2559)
```

Es decir, ρ = 1,225 · (1 − 2,2558·10⁻⁵ · h)^4,2559.

**Ejemplo a 2 000 m.** `2,2558·10⁻⁵ × 2 000 = 0,0451`, así que `1 − 0,0451 = 0,9549`. Luego `0,9549^4,2559 = 0,822`, y `ρ = 1,225 × 0,822 ≈ 1,007 kg/m³`. El comentario del código indica 1,007; el cálculo exacto da 1,0065, la diferencia es de redondeo. Es **un 18 % menos** que al nivel del mar.

Consecuencia real: con la misma sustentación, la vela debe ir más deprisa en altitud, unos √(1,225 / 1,007) ≈ **10 %** más a 2 000 m. Por eso un piloto de altitud vuela más rápido «en el velocímetro» de lo que sugiere la ficha.

### 🛠️ Práctica

1. Comprueba la fórmula de la atmósfera en la Terminal: `python3 -c "print(1.225*(1-2.2558e-5*2000)**4.2559)"`. Debes leer aproximadamente **1,006** (el comentario del código dice 1,007).
2. Localiza los coeficientes: `grep -n "cl_slope\|alpha_zero\|alpha_stall\|cd0\|cd_induced" game/src/sim/flight/wing_spec.gd`.

### ✏️ Ejercicio

1. Calcula la densidad del aire a 3 000 m. Resultado esperado: **0,909 kg/m³**.
2. Sigue a 3 000 m, con el mismo coeficiente de sustentación: ¿qué velocidad en el aire hace falta para sostener el mismo peso que a 38,8 km/h al nivel del mar? Cálculo: 38,8 × √(1,225 / 0,909). Resultado esperado: **unos 45 km/h**.

---

## c. La elección del modelo: dos cuerpos rígidos, aire encerrado

### 🧠 Explicación

¿Por qué dos cuerpos y no uno? Una vela sola no se balancea como un parapente; un piloto solo no se comporta como una vela. Los fenómenos que hacen un parapente (la vela que pasa por detrás del piloto, el balanceo, los virajes) nacen del **acoplamiento** entre ambos:

- la **vela** pivota alrededor de sus puntos de anclaje, los mosquetones;
- el **piloto**, sentado en su silla, pesa 81 kg y arrastra aire;
- las **líneas** los unen, y solo pueden tirar: nunca empujan.

El modelo representa, pues, dos objetos. En `game/src/sim/flight/paraglider.gd`, son dos instancias de `SimRigidBody`: `canopy` para la vela y `pilot` para el piloto.

**El aire encerrado.** La vela contiene aire en sus cajones. Ese aire sigue a la vela cuando se mueve: tiene, pues, **inercia**, pero no **pesa**, porque está retenido por la tela. Hay que distinguir dos masas:

- la **masa inercial**: lo que se opone a la aceleración (`mass`);
- la **masa pesada**: lo que sufre la gravedad (`gravity_mass`).

El código las separa en la construcción de la vela:

```gdscript
	var air_volume := spec.flat_area * spec.mean_chord() * 0.13 * 0.65
	canopy.gravity_mass = spec.canopy_mass
	canopy.mass = spec.canopy_mass + 1.2 * air_volume + 2.5
```

Con la Windastur: la cuerda media vale 23,5 / 11 = 2,14 m, y el volumen de aire aproximado vale 23,5 × 2,14 × 0,13 × 0,65 ≈ **4,2 m³**. La masa de ese aire (1,2 kg/m³, cerca de la densidad al nivel del suelo) es de unos 5,1 kg, a los que se suma una cantidad fija de 2,5 kg para la tela y las líneas en movimiento. La masa inercial de la vela es, pues, de unos **11,5 kg**, frente a una masa pesada de **3,9 kg**. Esta relación explica las **caídas en cola** típicas: la vela, pesada por inercia, reacciona despacio a los movimientos del piloto, y sigue girando cuando él se detiene.

El piloto tiene una masa de 81 kg y una inercia de (11, 9, 8) kg·m² (línea 193 de `paraglider.gd`). Su resistencia se da con una superficie de 0,62 m² (`PILOT_CDA`), que incluye la silla y unos 300 m de líneas. Como la vela tiene 23,5 m², esa resistencia equivale a un coeficiente de 0,62 / 23,5 ≈ 0,026 sobre la vela: es del mismo orden que la resistencia de la propia vela. Por eso el piloto cuenta en la finura.

### 🛠️ Práctica

1. Lee la construcción de las masas: `sed -n 179,193p game/src/sim/flight/paraglider.gd`.
2. Calcula la masa inercial de la vela a partir de las líneas anteriores: 3,9 + 1,2 × 4,24 + 2,5 ≈ **11,5 kg**.

### ✏️ Ejercicio

En `paraglider.gd`, línea 183, sustituye `1.2 * air_volume` por `0.0`. La masa inercial baja a 6,4 kg. Lanza `tools/calibrate_flight.sh`. Los valores en régimen estable (velocidad, caída, finura) deben cambiar muy poco: en régimen establecido, la aceleración es nula, así que la inercia no interviene. Solo importa en los transitorios (virajes, cierres). Vuelve después a poner `1.2 * air_volume`.

---

## d. Cuerpos rígidos en 3D: posición, orientación, inercia

### 🧠 Explicación

Un cuerpo rígido tiene dos movimientos: **se desplaza** (su centro de masa) y **gira**. El archivo `game/src/sim/flight/rigid_body.gd` guarda el estado de cada cuerpo:

| Variable | Función | Unidad |
|---|---|---|
| `position` | centro de masa, en el sistema local de simulación | m |
| `orientation` | cuaternión: la orientación del cuerpo | sin unidad |
| `velocity` | velocidad del centro de masa | m/s |
| `angular_velocity` | velocidad de giro, en el sistema mundo | rad/s |
| `inertia` | momentos de inercia principales, en el sistema del cuerpo | kg·m² |

**El cuaternión.** Una rotación 3D podría escribirse con tres ángulos (guiñada, cabeceo, balanceo). Pero esos ángulos se bloquean entre sí (el «bloqueo de cardán») y su cálculo es costoso. Un cuaternión `(x, y, z, w)` de norma 1 codifica una rotación de ángulo θ alrededor de un eje unitario u: `w = cos(θ/2)` y `(x, y, z) = sin(θ/2) · u`. Se compone por producto, se normaliza fácilmente y nunca se bloquea.

**Actualizar la orientación.** Una velocidad angular ω, aplicada durante un paso pequeño h, hace girar el cuerpo un vector de rotación `ω · h`. La función `_rotate` aplica la derivada del cuaternión y luego normaliza para que el error de redondeo no lo haga crecer:

```gdscript
func _rotate(rot: Vector3) -> void:
	var dq := Quaternion(rot.x, rot.y, rot.z, 0.0) * orientation
	orientation = Quaternion(orientation.x + 0.5 * dq.x, orientation.y + 0.5 * dq.y,
			orientation.z + 0.5 * dq.z, orientation.w + 0.5 * dq.w).normalized()
```

El cuaternión de pequeña rotación `(rot, 0)`, multiplicado por la orientación actual, da la derivada de la orientación. Se suma la mitad de esa derivada y luego se normaliza.

**Inercia y ecuación de Euler.** Un cuerpo se resiste al giro según su **inercia** I. Un par τ hace variar la velocidad angular según la ecuación de Euler de los cuerpos rígidos:

```
I · ω̇ = τ − ω × (I · ω)
```

El término `ω × (I · ω)` es el efecto giroscópico. Solo aparece si las tres inercias son distintas. El código calcula todo en el **sistema del cuerpo**, donde I es diagonal, y luego vuelve al sistema mundo:

```gdscript
	var w_local := orientation.inverse() * angular_velocity
	var iw := Vector3(inertia.x * w_local.x, inertia.y * w_local.y, inertia.z * w_local.z)
	var t_local := orientation.inverse() * torque - w_local.cross(iw)
	w_local += Vector3(t_local.x / inertia.x, t_local.y / inertia.y, t_local.z / inertia.z) * h
	angular_velocity = orientation * w_local
```

**Par y punto de aplicación.** Una fuerza aplicada lejos del centro crea un par: `add_force_at(f, world_point)` añade `torque += (world_point − position) × f`. Así, la sustentación de un panel situado a la derecha hace rodar la vela hacia la izquierda.

**Velocidad de un punto.** La velocidad de cualquier punto del cuerpo vale `v + ω × r`, donde r es el brazo de palanca desde el centro de masa. Es esta velocidad la que ve cada panel de la vela (parte f):

```gdscript
func point_velocity(world_point: Vector3) -> Vector3:
	return velocity + angular_velocity.cross(world_point - position)
```

**La inercia de la vela.** No se elige al azar: `_build_geometry` la calcula como una suma sobre los 8 paneles, contribuyendo cada uno según su masa (proporcional a su superficie) y su posición. Un panel alejado del centro, como un borde del ala, pesa más en la inercia de guiñada y de balanceo que un panel central, porque su brazo de palanca es mayor.

**El origen flotante.** Las posiciones del modelo son relativas a un origen `origin_x`, `origin_y`, `origin_z`, almacenado en flotantes de 64 bits (el `float` de GDScript). En cuanto el piloto se aleja más de 0,5 m del origen en un eje, el código desplaza el origen hacia él y devuelve las posiciones locales cerca de cero:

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

`ORIGIN_RECENTER` vale 0,5 (`paraglider.gd`, línea 21). El control se hace en cada tick. Como el piloto avanza a unos 10 m/s, el recentrado se produce de media cada 5 o 6 ticks (0,5 / 10,8 s ≈ 0,046 s). La documentación del proyecto dice a veces «en cada paso»: es el orden de magnitud, pero el desplazamiento solo ocurre cuando se supera el umbral.

### 🛠️ Práctica

1. Lee la integración de un subpaso: `sed -n 56,69p game/src/sim/flight/rigid_body.gd`.
2. Localiza `point_velocity` y `add_force_at`: `grep -n "func " game/src/sim/flight/rigid_body.gd`.
3. Lee el cálculo de la inercia de la vela: `sed -n 184,190p game/src/sim/flight/paraglider.gd`.

### ✏️ Ejercicio

1. Un cuerpo gira a 1 rad/s alrededor de su eje de guiñada. ¿Qué ángulo recorre en un paso de 1/120 s? Resultado esperado: **1/120 rad, es decir 0,48°**.
2. Un punto está a 2 m del centro de masa, y el cuerpo gira a 0,5 rad/s, sin traslación. ¿Cuál es la velocidad de ese punto? Cálculo: ω × r = 0,5 × 2. Resultado esperado: **1,0 m/s**. Compruébalo con la fórmula de `point_velocity`.

---

## e. XPBD: integrar, corregir, deducir

### 🧠 Explicación

El modelo debe unir la vela al piloto con líneas **inextensibles**: una línea no se alarga, está tensa o destensada. Resolver esto con muelles da sistemas **rígidos**, que explotan en cuanto el paso de tiempo es demasiado grande. **XPBD** (*Extended Position-Based Dynamics*, Müller et al., 2020) evita el problema: no se calculan fuerzas de tensión, sino que se **corrigen directamente las posiciones** para respetar las restricciones.

Un subpaso de duración h se desarrolla en tres etapas:

1. **Integrar.** Aplicar las fuerzas (peso, aire) para predecir la posición y la orientación (`integrate`).
2. **Corregir.** Para cada línea demasiado larga, acercar ligeramente sus dos extremos, teniendo en cuenta la masa de cada cuerpo (`_solve_lines`). El suelo se trata del mismo modo (`_solve_ground`).
3. **Deducir.** La velocidad es la diferencia entre la posición corregida y la del inicio del paso, dividida por h (`update_velocities`). Ahí es donde la corrección de posición se convierte en velocidad.

```
  subpaso h :
  1. INTEGRAR   v ← v + (F / m)·h          x* ← x + v·h
  2. CORREGIR   x* ← x* + Δx               (líneas, suelo)
  3. DEDUCIR    v ← (x* − x_inicio) / h
```

El sistema completo, de arriba abajo:

```
                  VELA   cuerpo rígido, arco de 8 paneles
          ╭───────────────────────────────────────────────╮
          ╰─┬──┬──┬──────────────────────┬──┬──┬─────────╯
            │  │  │   6 líneas           │  │  │
            │  │  │   (3 por lado,       │  │  │   unilaterales:
            │  │  │    tiran, no         │  │  │   tiran, no
            ▼  ▼  ▼    empujan)          ▼  ▼  ▼   empujan
          ┌──────────────────────────────────────┐
          │   mosquetones (fijados al piloto)    │
          └───────────────────┬──────────────────┘
                              │  silla
          ┌───────────────────┴──────────────────┐
          │   PILOTO   cuerpo rígido, 81 kg      │
          └───────────────────┬──────────────────┘
                              │  pies
          ────────────────────┴────────────────────  suelo
```

**Restricción unilateral.** Una línea solo actúa si está tensa. En `_solve_lines`, la distancia `c` entre sus dos puntos de anclaje se compara con la longitud de reposo:

```gdscript
		var c := dist - length
		if c <= 0.0:
			continue  # suspente détendue : elle ne pousse pas
```

Si `c ≤ 0`, la línea está destensada y no se hace nada. Si `c > 0`, es demasiado larga y se corrige.

**Masa generalizada inversa.** Para corregir una posición en el punto r, en la dirección n, hay que saber cuánto se mueve realmente el cuerpo. Un cuerpo responde de dos maneras: por su traslación (1/m) y por su rotación (la masa «vista» en el punto r). El código suma ambas:

```gdscript
func generalized_inv_mass(r: Vector3, n: Vector3) -> float:
	var rn := r.cross(n)
	return 1.0 / mass + rn.dot(inv_inertia_world(rn))
```

**La corrección.** Para una línea tensa de `c`, la corrección es `Δλ = −c / (w + α̃)`, donde `w` es la suma de las masas generalizadas inversas de los dos extremos, y `α̃` la **complacencia** (compliance):

```gdscript
		var compliance := 2e-7 / (h * h)  # ~0,2 mm d'allongement par 1 000 N
		var dl := -c / (w + compliance)
```

La complacencia es una flexibilidad. `2·10⁻⁷ m/N` significa que una línea se alarga 0,2 mm bajo 1 000 N. Referida al paso h, se convierte en `α̃ = α / h²`. Para h = 1/600 s, se obtiene α̃ = 2·10⁻⁷ × 600² = **0,072**. La complacencia hace que la rigidez no dependa del número de subpasos: sin ella, la restricción sería perfectamente rígida, y el resultado dependería demasiado del paso de tiempo.

La tensión de una línea se deduce de la corrección: `tension += -dl / (h * h)`. Es la que alimenta el factor de carga mostrado en el HUD (`g_load`).

**El subpaso completo.** El modelo hace 5 subpasos por tick de 1/120 s, es decir **600 Hz**:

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

### 🛠️ Práctica

1. Lee el orden de las etapas de un subpaso: `sed -n 342,349p game/src/sim/flight/paraglider.gd`.
2. Lee la restricción unilateral y la corrección: `sed -n 498,511p game/src/sim/flight/paraglider.gd`.
3. Calcula la complacencia para un subpaso de 1/600 s: `python3 -c "h=1/600; print(2e-7/h**2)"`. Debes leer **0,072**.

### ✏️ Ejercicio

En `paraglider.gd`, línea 18, sustituye `const SUBSTEPS := 5` por `const SUBSTEPS := 1`. El paso del solucionador pasa de 600 Hz a 120 Hz. Lanza `tools/calibrate_flight.sh` y compara las columnas con la tabla de la parte h. Si las cifras cambian mucho, o si la vela oscila, es que las líneas son demasiado blandas para un paso tan grande: la prueba de que el número de subpasos importa. Vuelve después a `SUBSTEPS := 5`.

---

## f. La vela en arco y sus 8 paneles

### 🧠 Explicación

La vela real es un **arco**. Vista de frente, no es plana: sus bordes están hacia atrás y el centro, hacia delante. El fabricante da dos envergaduras:

- la **envergadura plana** `flat_span` = 11 m, la anchura de la vela desplegada;
- la **envergadura proyectada** `projected_span` = 8,8 m, la distancia entre los bordes vista desde arriba.

**Resolver el arco.** Un arco de círculo de longitud 11 m tiene un semiángulo φ (en radianes) y una relación entre envergadura proyectada y plana igual a `sin(φ)/φ`. Aquí, `sin(φ)/φ = 8,8 / 11 = 0,8`. No hay fórmula inversa sencilla: el código busca φ por el **método de Newton**, que parte de un valor y se corrige con la pendiente:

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

La función es `f(φ) = sin(φ)/φ − 0,8`, su derivada es `f'(φ) = (φ·cos φ − sin φ)/φ²`, y cada paso aplica `φ ← φ − f/f'`. Treinta iteraciones bastan de sobra. El resultado es **φ ≈ 1,131 rad (64,8°)**, de donde un radio de arco `R = 11 / (2 × 1,131) ≈ 4,86 m`.

**Los 8 paneles.** El arco se divide en 8 franjas de igual envergadura (`PANELS := 8`). Cada panel tiene una posición `eta` entre −1 (borde izquierdo) y +1 (borde derecho): `eta = −1 + (i + 0,5) · 2/8`. Su **cuerda** sigue una distribución casi elíptica, `c = √(1 − 0,82·η²)`, y después el código la escala para que la superficie total sea exactamente 23,5 m². En el centro (η = ±0,125), la cuerda vale unos **2,52 m**; en el borde (η = ±0,875), unos **1,55 m**. La superficie de un panel central vale 2,52 × 1,375 ≈ **3,47 m²**.

**La incidencia local de cada panel.** Cada panel recibe el viento relativo **en el punto donde se encuentra**. Ese viento combina la traslación de la vela, su rotación (velocidad angular por brazo de palanca) y el viento del aire (nulo en el Hito 2):

```gdscript
		var w := wind - canopy.point_velocity(p_world)
		var wp := w - s * w.dot(s)
		var alpha := atan2(wp.dot(n), -wp.dot(f))
```

- `w` es el viento relativo en el punto;
- `wp` le quita su componente a lo largo de la envergadura, porque el panel solo ve el flujo en el plano de su cuerda;
- `alpha` es el ángulo entre ese flujo y la cuerda.

**La dirección de la sustentación.** La sustentación es perpendicular al viento relativo, y la resistencia es paralela a él. El código construye la dirección de sustentación quitando a la normal `n` su componente en la dirección del viento:

```gdscript
		var lift_dir := (n - w_hat * n.dot(w_hat)).normalized()
		var q := 0.5 * rho * v * v
		var force := (lift_dir * cl + w_hat * cd) * q * panel_area[i]
```

Cada panel empuja, pues, en su propia dirección. La suma de las ocho fuerzas da la sustentación y la resistencia de la vela. Los virajes, el balanceo y la guiñada salen de esa suma, porque las ocho fuerzas nunca son idénticas: nada está programado «en viraje». Los bordes sustentan algo menos, por la pérdida de sustentación en la punta del ala (`tip_loss` = 0,20):

```gdscript
		var tip := 1.0 - spec.tip_loss * panel_eta[i] * panel_eta[i]
```

### 🛠️ Práctica

1. Comprueba la solución de Newton: `python3 -c "import math; p=1.1311; print(math.sin(p)/p)"`. Debes leer **0,80**.
2. Lee la resolución del arco: `sed -n 133,143p game/src/sim/flight/paraglider.gd`.
3. Lee el bucle de los paneles: `sed -n 360,393p game/src/sim/flight/paraglider.gd`.

### ✏️ Ejercicio

1. Haz una iteración de Newton a mano, partiendo de φ₀ = 1,0. Calcula `f(1) = sin(1)/1 − 0,8 = 0,0415`, luego `f'(1) = cos(1) − sin(1) = −0,301`. Resultado: φ₁ = 1 − 0,0415 / (−0,301) ≈ **1,138**. El valor exacto, 1,131, se alcanza en dos o tres iteraciones más.
2. Comprueba que la superficie total vale 23,5 m². Las cuerdas de los cuatro paneles de una mitad valen 2,52 m (η = ±0,125), 2,39 m (±0,375), 2,09 m (±0,625) y 1,55 m (±0,875). Cada panel tiene una superficie igual a su cuerda × 1,375 m (su envergadura). Suma: 2 × 1,375 × (2,52 + 2,39 + 2,09 + 1,55) = 2 × 1,375 × 8,55 ≈ **23,5 m²**.

---

## g. Frenos, acelerador, silla: la geometría que cambia

### 🧠 Explicación

El piloto actúa sobre la vela con tres mandos. Cada uno modifica la **geometría**: cambia las longitudes o los puntos de anclaje de las líneas, y no solo una fuerza.

- **Los frenos** tiran del borde de salida hacia abajo y hacia atrás. **Combaban** el perfil (`brake_camber` = 0,20 rad de incidencia de sustentación nula al 100 %) y **acortan** la parte trasera del suspentaje, lo que **encabrita** la vela (`brake_pitch` = 0,17 rad, unos 9,7°, al 100 %).
- **El acelerador** (bajo el pie) acorta las líneas delanteras y hace **picar** la vela: `speedbar_pitch` = 0,10 rad, unos 5,7°, a fondo. La vela vuela más deprisa, con menos incidencia.
- **La silla** desplaza al piloto ±20 cm lateralmente (`WEIGHT_SHIFT_M` = 0,20 m). El sistema se inclina en el viraje sin tocar los frenos.

**El calado recalculado.** Cuando cambia la geometría, las longitudes de las líneas también deben cambiar; si no, las líneas quedarían destensadas o tensas por error. El código recalcula, por tanto, en cada cambio de calado, la longitud exacta de cada línea:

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

Para cada línea, `ln[1]` es el punto de anclaje en la vela. `rest * ln[1]` es la posición de ese punto en la pose de reposo, con el calado pedido. La distancia a `ln[0]` (el mosquetón) es la longitud de reposo de la línea.

**La silla en el código.** La silla no desplaza una masa: desplaza los **puntos de anclaje** del piloto. El desplazamiento se aplica en `_solve_lines`:

```gdscript
	var shift := Vector3(-weight_shift * WEIGHT_SHIFT_M, 0.0, 0.0)
```

**El frenado asimétrico y el efecto lateral.** Un freno tirado solo frena el lado correspondiente. Los paneles de ese lado se combaban más, sustentan más, y la vela se empuja hacia ese lado. En un arco, ese lado también sustenta más lejos, y la vela gira (guiñada) y se inclina. El parámetro `brake_asym_lift` (4,5) amplifica ese efecto para un freno solo:

```gdscript
		var sym := minf(brake_left, brake_right) * _panel_brake_weight(i)
		var asym := brake - sym
		var camber := sym + asym * spec.brake_asym_lift
```

- `sym` es la parte común a los dos frenos: vale cero cuando solo se tira de un freno.
- `asym` es la parte propia de un freno solo.
- El factor `brake_asym_lift` = 4,5 es un parámetro **agrupado** (*lumpé*): reúne efectos reales (deformación de la tela, aire arrastrado) que no se modelan uno a uno (ver parte h).

El freno actúa sobre todo en la parte trasera del perfil, no en los bordes. El peso del freno por panel lo da `_panel_brake_weight`: cero en el centro (|η| < 0,1), uno en el borde, con una curva en `^0,7`:

```gdscript
	return pow(clampf((absf(panel_eta[i]) - 0.1) / 0.85, 0.0, 1.0), 0.7)
```

**Mandos con velocidad limitada.** Los frenos y el acelerador no siguen la orden al instante. La posición real se acerca a la orden a una velocidad limitada:

```gdscript
	brake_left = move_toward(brake_left, clampf(maxf(cmd_brake_left, _assist_brake), 0.0, 1.0), dt * BRAKE_RATE)
	brake_right = move_toward(brake_right, clampf(maxf(cmd_brake_right, _assist_brake), 0.0, 1.0), dt * BRAKE_RATE)
	speedbar = move_toward(speedbar, clampf(cmd_speedbar, 0.0, 1.0), dt * SPEEDBAR_RATE)
```

`BRAKE_RATE` = 2,5 recorridos por segundo: una mano recorre todo el recorrido del freno en 0,4 s. `SPEEDBAR_RATE` = 1,0: un pie empuja el acelerador en 1 s.

**El fallo que impuso este límite.** Antes de esta protección, un mando instantáneo «teletransportaba» el suspentaje: las longitudes de las líneas cambiaban de golpe, las restricciones no seguían, y la vela recibía un impulso geométrico. Una vela real no cambia de forma en un instante. El límite es, pues, a la vez físico y numérico (ADR-019).

### 🛠️ Práctica

1. Lee el calado recalculado: `sed -n 220,227p game/src/sim/flight/paraglider.gd`.
2. Localiza los límites de velocidad: `grep -n "BRAKE_RATE\|SPEEDBAR_RATE" game/src/sim/flight/paraglider.gd`.
3. En el juego, en vuelo, mantén pulsada la tecla Izquierda (o A en QWERTY): la barra «Freno I» del panel de vuelo sube en unos **1,3 s**. Es la rampa del teclado de `flight_controls.gd` (parte n) la que fija ese tiempo; el límite de 0,4 s del modelo solo se alcanza después.

### ✏️ Ejercicio

1. Calcula el tiempo que tardaría el freno en llegar al 100 % si el mando saltara directamente a 1: 1 / 2,5 = **0,4 s**.
2. Calcula el desplazamiento lateral de la silla a recorrido completo, con `WEIGHT_SHIFT_M` = 0,20 m: son **20 cm**. Cámbialo a `0.30` en `paraglider.gd` (línea 28), lanza `tools/calibrate_flight.sh` y observa la línea «virage sellette seule» (viraje solo con silla) del banco: la duración de la vuelta debe cambiar. Vuelve a `0.20`.

---

## h. El calibrado: la polar simulada frente a la ficha

### 🧠 Explicación

Un modelo solo es creíble si reproduce cifras medidas. Aquí la referencia es la **ficha del fabricante**: velocidad con brazos arriba, velocidad acelerada, caída mínima, finura. El banco de calibrado, `game/src/sim/flight/flight_bench.gd`, hace volar la vela en aire en calma, en régimen establecido: 40 s de puesta en régimen, luego una media sobre 15 s.

```gdscript
static func steady(spec: WingSpec, brake_l: float, brake_r: float, bar: float, settle_s: float = 40.0) -> Dictionary:
```

Los mandos se aplican progresivamente, en 2 s (`k = clampf(i / 240.0, 0.0, 1.0)`), como los daría un piloto real. Durante la medición, el banco registra la velocidad media en el aire, la caída media (`-pg.vario`), la finura (velocidad sobre el suelo dividida por la caída), la incidencia, el balanceo, el factor de carga y la presencia de pérdida.

**La tabla de calibrado** (ADR-019, salida de `tools/calibrate_flight.sh`):

| Ajuste | Simulado | Ficha |
|---|---|---|
| Brazos arriba | 38,8 km/h, caída 1,16 m/s, finura 9,2 | 38 km/h, finura 9,0 |
| Frenos 35 % (caída mínima) | 31,6 km/h, caída 1,02 m/s | caída 1,1 m/s |
| Acelerador a fondo | 52,4 km/h, caída 2,15 m/s, finura 6,7 | 51 km/h |
| Pérdida | hacia el 65 % de freno | — |
| Viraje, freno 30 % / 50 % | 360° en ~16 s / ~9 s | 12-18 s / 7-10 s |

Las diferencias son pequeñas: +0,8 km/h con brazos arriba, +1,4 km/h con el acelerador. Las tolerancias de la prueba son más amplias (parte o).

**Los parámetros «agrupados».** El modelo no describe uno a uno todos los efectos: la deformación de la tela, el aire arrastrado por los cajones, la resistencia de las líneas. Esos efectos se agrupan en unos pocos parámetros, documentados en `wing_spec.gd`: las amortiguaciones (`pitch_damping`, `yaw_damping`, `roll_damping`, 60 N·m por rad/s), la eficacia lateral de un freno solo (`brake_asym_lift`), el momento de salida de pérdida (`stall_recovery`) y la amortiguación pendular (`PENDULUM_DAMPING`, en `paraglider.gd`). No son trampas: sustituyen efectos reales que no tienen un modelo detallado.

**Los cuatro escollos encontrados.** Calibrar ha revelado cuatro problemas. Cada uno tiene su remedio en el código.

1. **Pérdida permanente por calado encabritado.** Una vela calada demasiado encabritada sigue en pérdida aunque se suelten los frenos: la parte central supera el umbral de incidencia, y nada la devuelve hacia delante. El remedio es un **calado en picado** de −0,035 rad (unos −2°), `trim_pitch`:

   ```gdscript
   var trim_pitch: float = -0.035    ## Calage voile / suspentes (rad, − = nez bas). Ce léger piqué
                                    ## fait « avancer » la voile seule : c'est lui qui la sort
                                    ## d'un décrochage parachutal quand on lève les mains.
   ```

2. **Oscilación numérica por la precisión de 32 bits.** Los `Vector3` de Godot son flotantes de 32 bits. Su precisión depende del tamaño del número: a 12 km del origen del mundo, el redondeo alcanza unos 1,4 mm. Ahora bien, la velocidad se calcula como una **diferencia de posiciones** dividida por h (1/600 s): un error de 1,4 mm se convierte en una velocidad parásita de 1,4 mm × 600 ≈ **0,8 m/s**. A 64 m del origen, el error es menor, pero el ADR-019 señala que bastaba todavía para mantener una falsa oscilación de cabeceo. El remedio es el **origen flotante**: las posiciones del modelo se mantienen cerca de cero, y el origen real se guarda en flotantes de 64 bits (`origin_x`, `origin_y`, `origin_z`). La parte d lo detalla.

3. **Virajes demasiado lentos.** Con el solo freno, la vela giraba demasiado despacio: 360° en 16 s al 30 %, en lugar de 12-18 s. El remedio es el **frenado asimétrico**: `brake_asym_lift` = 4,5 amplifica la parte del freno que no es compartida (parte g).

4. **Trampa de la pérdida paracaidal.** Una vela en pérdida sigue en pérdida mientras los brazos estén bajos, e incluso con los brazos arriba puede no volver a volar. Hacen falta, pues, dos elementos: el calado en picado de arriba, que empuja la vela hacia delante cuando se sueltan los frenos, y un **momento de salida** que depende del exceso de incidencia y de la fracción de brazos arriba:

   ```gdscript
   var m := -spec.stall_recovery * (a_c - spec.alpha_stall) * hands * qc * spec.flat_area * spec.root_chord
   ```

   `hands` vale 1 con los brazos arriba y 0 al 70 % de freno. El momento es, pues, nulo si se mantienen los frenos, y devuelve la vela hacia delante si se sueltan.

### 🛠️ Práctica

Lanza el banco, desde la raíz del repositorio:

```bash
tools/calibrate_flight.sh
```

El script importa primero los recursos de Godot en silencio, y luego lanza `game/tools/flight_calibrate.gd`. La salida contiene:

- una línea de cabecera con los objetivos de la ficha;
- diez líneas de polar, una por ajuste de freno y de acelerador, con velocidad, caída, finura, incidencia, balanceo y factor G. La mención **DÉCROCHÉ** (el banco muestra el texto en francés) señala una pérdida;
- la línea «virage sellette seule» (viraje solo con silla) y cuatro líneas «virage frein» (viraje con freno).

Compara la línea `0.00   0.00` (brazos arriba) con la tabla de arriba.

### ✏️ Ejercicio

1. Calcula la diferencia entre la velocidad simulada con brazos arriba (38,8 km/h) y la ficha (38 km/h), en porcentaje: (38,8 − 38) / 38 ≈ **+2,1 %**. Comprueba que la primera línea del banco da el mismo valor.
2. Calcula la velocidad sobre el suelo con brazos arriba a partir de la finura 9,2 y la caída 1,16 m/s: 9,2 × 1,16 ≈ 10,7 m/s, es decir **38,4 km/h**. Este valor debe ser cercano a la velocidad en el aire simulada, porque la vela está en aire en calma.

---

## i. Incidentes: plegadas, pérdida, salidas

### 🧠 Explicación

El modelo trata tres familias de incidentes: la **plegada** (*collapse*), la **pérdida** y los **procedimientos** que permiten salir de ellos. Todos los incidentes se pueden desactivar (parte n, ajustes).

**La plegada (*collapse*).** Una plegada se produce cuando baja la presión del aire bajo un cajón: el intradós se vacía y el cajón se pliega. El modelo pliega un panel cuando su **incidencia filtrada** baja de un umbral:

```gdscript
		var a_close := spec.collapse_alpha - 0.03 * absf(panel_eta[i])
```

`collapse_alpha` vale −0,06 rad, es decir −3,4°. La incidencia está **filtrada** durante unos 0,15 s (`panel_alpha_lp`): una plegada exige que el intradós se desinfle, lo que lleva un instante, así que un simple golpe de incidencia no basta. Los bordes, poco cargados, toleran algo más (−0,03 × |η| de margen adicional). Una vez superado el umbral, el cajón se pliega deprisa:

```gdscript
			if a_lp < a_close and v > 4.0:
				infl -= dt * 7.0  # l'intrados n'est plus sous pression : ça ferme vite
```

Con `dt * 7`, un cajón pasa de inflado completo al 8 % en unos 0,13 s.

**La propagación.** La tela es continua: un cajón plegado arrastra a sus vecinos. Un cajón no puede estar más inflado que su vecino en más de 0,45:

```gdscript
		if i > 0:
			lo = minf(lo, panel_inflation[i - 1] + 0.45)
```

El `+ 0,45` es un parámetro agrupado: fija la velocidad a la que una plegada pasa de un cajón al siguiente.

**La reapertura y el bombeo.** Cuando la incidencia vuelve por encima de `reinflate_alpha` (0 rad), el cajón se reinfla a `reinflate_rate` = 1,4 por segundo a 10 m/s, y más deprisa cuando se frena:

```gdscript
			infl += dt * spec.reinflate_rate * clampf(v / 10.0, 0.2, 1.5) * (1.0 + 1.5 * _panel_brake(i))
```

Frenar ayuda, pues, a reabrir: es el **bombeo**, la técnica real de reapertura, que consiste en tirar del freno del lado plegado para restablecer el flujo. El modelo reproduce el efecto, sin el detalle físico.

**Las orejas.** Con `big_ears` (tecla B), los bordes (|η| > 0,7) se fuerzan al 25 % de inflado. Es una plegada voluntaria que aumenta la resistencia y la caída: un descenso rápido y controlado.

**La pérdida.** Por encima de `alpha_stall`, el centro de presión retrocede. La vela quiere entonces volver hacia delante en cuanto se sueltan los frenos. El código añade un momento de salida, proporcional al exceso de incidencia, a la presión dinámica y a la fracción de brazos arriba (`hands`): con los brazos bajos, la pérdida se mantiene; con los brazos arriba, la vela sale sola. La vela se declara en pérdida (`stalled`) cuando al menos la mitad de sus paneles superan el umbral.

**Los modos.** Dos ajustes actúan sobre el modelo, en `game/scenes/game/game.gd` (`_apply_settings`):

```gdscript
		paraglider.incidents_enabled = Settings.incidents_enabled and not Settings.accessible_flight
```

- **Incidentes desactivados**: los cajones se quedan con inflado completo (`infl = 1.0`), y `provoke_collapse` no hace nada.
- **Modo accesible**: los incidentes están desactivados, y los frenos se limitan al 55 % (`flight_controls.gd`). El calibrado sitúa la pérdida hacia el 65 % de freno: el límite del 55 % evita, pues, la pérdida, sin quitar el viraje.

**Los procedimientos reales.** En caso de plegada, se **contrarresta**: se desplaza la silla hacia el lado abierto y se tira del freno del lado abierto, para que la vela gire y se enderece. En caso de pérdida, se **sueltan los frenos** y se espera a que la vela salga. Estos procedimientos funcionan en la simulación por una razón sencilla: el modelo calcula las mismas magnitudes que la realidad (incidencia local, frenos, desplazamiento del centro de gravedad). La silla desplaza los puntos de anclaje del piloto y hace bascular el sistema; el freno del lado abierto aumenta la sustentación de ese lado y devuelve la vela. No es un guion: es la física la que hace el trabajo.

### 🛠️ Práctica

1. En el juego, en vuelo, pulsa **X** (plegada izquierda) o **C** (plegada derecha). Aparece el mensaje «¡Plegada! Contra con la silla y el freno opuesto», y el indicador de estado del panel de vuelo muestra el porcentaje de plegada.
2. Lee el disparo de la plegada: `sed -n 543,560p game/src/sim/flight/paraglider.gd`.
3. Lee el ajuste de incidentes: `grep -n "incidents_enabled" game/scenes/game/game.gd game/src/core/settings.gd`.

### ✏️ Ejercicio

1. Calcula el umbral de plegada en grados en el centro (η = 0) y en el borde (|η| = 1): −0,06 rad da **−3,4°** en el centro; −0,09 rad (−0,06 − 0,03) da **−5,2°** en el borde.
2. En `wing_spec.gd`, línea 49, sustituye `collapse_alpha: float = -0.06` por `-0.03`. El umbral pasa a −1,7°: las plegadas llegan antes, en cuanto la incidencia baja de −1,7° en lugar de −3,4°. Lanza `tools/run_tests.sh` y observa las verificaciones de «plegada»: si alguna falla, el mensaje indica el porcentaje afectado. Vuelve después a −0,06.

---

## j. Despegue y aterrizaje

### 🧠 Explicación

**El inflado.** En el despegue, el piloto extiende la vela detrás de él y luego corre. El viento relativo creado por la carrera infla la vela. El modelo no simula la tela durante esta fase: describe el **ángulo de la vela** θ (0 cuando está apoyada detrás del piloto, π/2 cuando está encima de él) mediante una ecuación de segundo orden. El código la contiene en `_step_inflation`:

```gdscript
	var acc := 1.8 * q * (1.45 - th / 1.6) - 1.25 * cos(th) - 1.6 * inflation_rate - 3.5 * brake * maxf(inflation_rate, 0.0) - 1.0 * brake
	if run_input > 0.2 and th < 1.25:
		acc += 1.4 * run_input  # on tire sur les A
```

En notación matemática, con q = (velocidad relativa de la carrera)² / 25, f el frenado medio y c la carrera:

```
θ̈ = 1,8 · q · (1,45 − θ/1,6) − 1,25 · cos θ − 1,6 · θ̇ − 3,5 · f · max(θ̇, 0) − 1,0 · f + 1,4 · c
```

Cada término tiene un sentido físico. `1,8 · q` es la sustentación del viento relativo que levanta la vela, y `(1,45 − θ/1,6)` la reduce a medida que sube. `− 1,25 · cos θ` es la gravedad, que la retiene en el suelo. `− 1,6 · θ̇` es una amortiguación. Los términos en `f` son el freno, que frena la subida. El término `1,4 · c` representa la tracción sobre las líneas A cuando el piloto corre.

Si el piloto no frena, la vela sobrepasa la vertical y cae detrás de él: es el **sobrepaso en el inflado**. Por encima de 2 rad (115°), el despegue se anula (`ABORTED`) y aparece el mensaje «La vela te adelantó y se desplomó».

**La carrera y el piloto.** Durante el inflado, el piloto no es un cuerpo libre: avanza por el terreno a una velocidad impuesta, que depende del ángulo de la vela:

```gdscript
	var vmax := lerpf(2.2, 4.6, clampf(inflation_angle / 1.2, 0.0, 1.0)) * run_input
	var v := pilot.velocity.dot(fwd)
	v = move_toward(v, vmax, dt * (3.0 if vmax > v else 4.0))
```

La velocidad máxima sube de 2,2 a 4,6 m/s a medida que la vela se levanta. Cuando la vela sustenta, la tensión de las líneas disminuye y el piloto se aligera: es la **carrera que se aligera**, descrita más abajo.

**El paso de relevo a la física.** A 1,40 rad, es decir **80°**, la vela está encima del piloto y el modelo completo toma el relevo:

```gdscript
	elif inflation_angle > 1.40:  # 80° : voile au-dessus, la physique prend le relais
		_enter_ground_physics()
```

El comentario del código menciona 75°; el umbral efectivo es 1,40 rad, es decir 80°. Este curso toma el valor efectivo.

El paso es delicado. La vela debe llegar a la posición que espera el solucionador; si no, este la «recupera» de golpe, y la vela sale proyectada. El autor anotó un desfase de unos **4 cm** durante las pruebas (esta cifra no aparece en el código). La solución es **hacer pivotar la vela alrededor del eje de los mosquetones**: las longitudes de las líneas siguen siendo exactas durante la transición.

```gdscript
	var pivot := Vector3(0.0, 0.42, 0.0)
	canopy.orientation = yaw * back * rest.basis.get_rotation_quaternion()
	canopy.position = pilot.position + yaw * (pivot + back * (rest.origin - pivot))
```

La vela llega también con una velocidad de rotación; si no, «entraría en pérdida» de golpe. Se limita a 0,3 rad/s, y el piloto frena al llegar para detenerla.

**La carrera que se aligera.** Durante la carrera, la tensión de las líneas mide lo que la vela sostiene. Cuanto más sostiene, más ligero está el piloto, y más larga es su carrera:

```gdscript
		var unloading := clampf(_line_tension / weight, 0.0, 1.0)
		var target := (4.6 + 4.0 * unloading) * run_input
```

Cuando la vela sostiene todo el peso, `unloading` vale 1 y la velocidad objetivo sube a 8,6 m/s: el piloto acelera en la pendiente hasta despegar.

**La asistencia en tierra.** Durante la carrera, un «piloto virtual» vigila la vela. Si esta supera al piloto, frena; si no, la deja volar:

```gdscript
	_assist_brake = clampf((-rel.z - normal_ahead - 0.8) / 2.0, 0.0, 0.7)
```

La asistencia está activada por defecto (`launch_assist` = true en `paraglider.gd`). Está pensada como un futuro modo escuela: ningún ajuste de los menús la desactiva todavía.

**El rebote en el despegue.** Justo después del despegue, un contacto con el suelo devuelve al piloto a la carrera, sin fin de vuelo: si han pasado menos de 4 s desde el despegue y la velocidad vertical del impacto es inferior a 3 m/s, el estado vuelve a `GROUND`.

**El aterrizaje.** Durante el contacto, el modelo mide la mayor velocidad vertical (`touchdown_vz`) y la mayor velocidad horizontal (`touchdown_speed`):

```gdscript
			if touchdown_vz > 5.5:
				_set_state(State.CRASHED)
				event_text = "EVENT_CRASH"
			elif pilot.velocity.length() < 1.5 and _ground_timer > 0.6:
				_set_state(State.LANDED)
				var hard := touchdown_vz > 3.0 or touchdown_speed > 7.5
```

- por encima de **5,5 m/s** de velocidad vertical: **choque**;
- si no, si el piloto permanece detenido durante 0,6 s: **posado**;
- posado **duro** por encima de **3 m/s** verticales o de **7,5 m/s** (27 km/h) en el suelo.

El choque también se declara si un borde de la vela toca el relieve a más de 7 m/s.

**El redondeo (*flare*).** El redondeo es el gesto que frena la caída justo antes del suelo, frenando progresivamente. El modelo lo aplica automáticamente en la prueba de aterrizaje, con un frenado que crece a medida que se desciende: `b = clamp((3,0 − altura) / 2,6, 0, 0,85)`. En el juego, le toca al jugador hacerlo.

### 🛠️ Práctica

1. Lanza el juego, abre el menú (Esc) y elige un despegue en «Salir desde…». Pulsa **E**, y mantén **Arriba** (o **W**): la vela se levanta, corres, y aparece el mensaje «¡Vela sobre la cabeza — corre!».
2. Lee los umbrales del aterrizaje: `sed -n 605,621p game/src/sim/flight/paraglider.gd`.
3. Localiza el cálculo de la velocidad máxima de carrera: `grep -n "vmax" game/src/sim/flight/paraglider.gd`.

### ✏️ Ejercicio

1. Convierte 1,40 rad en grados: **80,2°**. Para que la física tome el relevo a 75°, como anuncia el comentario, hace falta un valor de 75 × π/180 ≈ **1,31 rad**.
2. En `paraglider.gd`, sustituye `inflation_angle > 1.40` por `inflation_angle > 1.31` (línea 671), y lanza `tools/run_tests.sh`: la prueba de despegue «gonflage + course, envol à … s» (inflado + carrera, despegue a … s) debe seguir pasando.
3. Calcula si un aterrizaje es duro: ¿una velocidad vertical de 3,5 m/s en el contacto supera el umbral? Sí: 3,5 > 3,0, el aterrizaje es **duro**.

---

## k. El render de la vela: malla, perfil, plegadas, líneas

### 🧠 Explicación

El render lee el estado de la simulación y **no calcula ninguna física**: `src/sim/` sigue siendo puro, y `src/world/` solo muestra (`game/src/world/flight/paraglider_view.gd`). Cuatro ideas bastan.

**1. Una malla reconstruida en cada imagen.** `_build_canopy()` vuelve a crear la superficie de la vela en cada imagen: 33 secciones a lo largo de la envergadura (`SPAN_STATIONS`), y en cada sección 22 vértices (2 caras × 11 puntos de perfil, `PROFILE_POINTS`). Son 33 × 22 = **726 vértices**, poca cosa para una GPU. La malla se pasa después a `ArrayMesh.add_surface_from_arrays`.

**2. Un perfil por sección.** Cada sección es un perfil de ala, desde su borde de ataque (`x = 0`) hasta su borde de salida (`x = 1`). El espesor y la combadura siguen fórmulas sencillas:

```gdscript
				var shape := 2.9 * sqrt(x) * (1.0 - x) * (1.0 - 0.3 * x)  # épaisseur du profil
				var camber := 0.06 * chord * sin(PI * x)
				var y := camber + (thick * shape * 0.5 if face == 0 else -thick * shape * 0.25)
				var z := (x - 0.5) * chord  # −z = avant
```

El extradós (cara 0) es más grueso que el intradós (cara 1). La cuerda `chord` sigue la distribución de la simulación: viene dada por `_chord_k` y la forma en `√(1 − 0,82·η²)`, la misma que en el modelo físico.

**3. Las plegadas y los frenos se leen en la geometría.** Una plegada repliega el borde de ataque del cajón bajo el ala. Los frenos bajan el borde de salida:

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

El borde de salida solo se mueve a partir del 70 % de la cuerda, y ese movimiento es cuadrático: la punta de la cuerda se hunde más que el inicio. La plegada también es progresiva: `collapse` vale 1 − inflado.

**4. Los colores.** `_build_colors()` pinta la vela: naranja en la mayor parte, puntas blancas (|η| > 0,78), banda central azul (|η| < 0,12), y un tono algo más oscuro en una sección de cada dos, para que se aprecien las costuras entre cajones.

**Las líneas.** Se dibujan con un `ImmediateMesh` en modo `PRIMITIVE_LINES`, reconstruido en cada imagen por `_draw_lines`. Cada lado tiene una línea que une el mosquetón con la parte superior del elevador, cuatro filas de cascadas (A, B, C, D) que se unen en el elevador, y una línea de freno que sale del borde de salida exterior hasta el mando. El render sigue siendo simplificado: reproduce la geometría lógica, no el detalle de fabricación.

**El piloto sentado o de pie.** La escena del piloto contiene dos grupos, `seated` (sentado en la silla, en vuelo) y `standing` (de pie, en el inflado y el aterrizaje). Su visibilidad sigue al estado:

```gdscript
	var flying := pg.state == Paraglider.State.FLYING
	seated.visible = flying
	standing.visible = not flying
```

**La interpolación entre dos ticks.** La simulación funciona a 120 Hz, la pantalla a 30, 60 o más. Para que el movimiento sea fluido, el render mezcla la posición del tick anterior y la del tick actual, con el coeficiente `SimClock.alpha`:

```gdscript
	var tp := _prev_pilot.interpolate_with(_cur_pilot, a)
	var tc := _prev_canopy.interpolate_with(_cur_canopy, a)
```

`before_tick()` memoriza el estado antes del tick, y `after_tick()` lee el estado después. Es el mismo mecanismo que en el Hito 0 (`SimClock`, ADR-004).

### 🛠️ Práctica

1. Localiza las constantes del render: `grep -n "SPAN_STATIONS\|PROFILE_POINTS" game/src/world/flight/paraglider_view.gd`.
2. Lee la asignación de colores: `sed -n 60,72p game/src/world/flight/paraglider_view.gd`.
3. Haz una captura de la vista de vuelo con la herramienta de capturas (parte o): puedes comparar la vela en vuelo y en el inflado.

### ✏️ Ejercicio

En `paraglider_view.gd`, línea 64, sustituye `Color(0.98, 0.42, 0.08)` (naranja) por `Color(0.2, 0.5, 0.9)` (azul). Lanza las capturas (parte o): la vela de las imágenes debe ser azul en sus zonas naranjas. Las puntas siguen blancas y la banda central sigue azul oscuro, porque esas reglas (líneas 65 a 68) no cambian.

---

## l. El sonido: variómetro, viento, una sinusoide tocada más o menos deprisa

### 🧠 Explicación

Todos los sonidos del vuelo están **fabricados por código**: no se descarga ningún archivo de audio. El truco cabe en una sola onda. Una sinusoide de exactamente 1 segundo (22 050 muestras) se repite sin clic, y se reproduce más o menos deprisa (`pitch_scale`) para dar todas las notas. Se enriquece con un armónico, para un timbre de pitido en lugar de un seno puro:

```gdscript
		s = 0.8 * s + 0.2 * sin(TAU * BASE_HZ * 2.0 * i / RATE)
```

La referencia es `BASE_HZ` = 440 Hz. Una nota de frecuencia `hz` se obtiene, pues, con `pitch_scale = hz / 440`. Una nota a 880 Hz se toca con `pitch_scale = 2`, es decir una octava más arriba.

**El variómetro.** `game/src/world/flight/flight_audio.gd` produce dos sonidos, según la velocidad vertical `v` medida durante 0,4 s (un variómetro real también suaviza su medición):

```gdscript
	_vario_f = lerpf(_vario_f, pg.vario, clampf(delta / 0.4, 0.0, 1.0))
```

- **Pitidos** (subida, `v > 0,1 m/s`): frecuencia `700 + 120 × v` Hz, es decir 940 Hz a 2 m/s. Cuanto más sube, más agudo y rápido es el pitido. La cadencia sigue el periodo `clampf(0.6 - 0.05 * v, 0.14, 0.6)` segundos; el pitido ocupa la primera mitad de cada periodo.
- **Alarma de caída** (`v < −2,5 m/s`): un tono continuo cuya altura baja cuando la caída se acentúa.

En aire en calma, el piloto casi siempre desciende: los pitidos solo se disparan raramente (al despegue, tras un rebote). La alarma suena en cuanto la caída supera 2,5 m/s: es el caso durante una pérdida (el test verifica una caída de más de 4 m/s). Las térmicas del Hito 3 harán cantar de verdad al variómetro.

**El viento relativo.** Un soplo de ruido blanco, filtrado dos veces por pasa bajos, hace de viento. Su volumen crece con la velocidad en el aire, a partir de 2 m/s:

```gdscript
	var loud := clampf((air - 2.0) / 14.0, 0.0, 1.0) + pg.collapsed_fraction * 0.6
	_wind.volume_db = linear_to_db(maxf(loud * volume * 0.5, 0.0005))
	_wind.pitch_scale = clampf(0.7 + air / 25.0, 0.6, 1.6)
```

La plegada también sube el volumen (`collapsed_fraction`). El ADR-020 habla de un chasquido de la tela: el código no hace un sonido aparte, solo añade volumen al viento durante una plegada.

**El ajuste.** El volumen del variómetro se regula en el menú (Esc), con el control «Volumen del variómetro» (`Settings.vario_volume`), que alimenta `flight_audio.volume`.

### 🛠️ Práctica

1. Lee la lógica del variómetro: `sed -n 56,68p game/src/world/flight/flight_audio.gd`.
2. Calcula las notas: a 2 m/s, `hz = 700 + 120 × 2 = 940` Hz, luego `pitch_scale = 940 / 440 ≈ 2,14`. A 0 m/s, no hay pitido.
3. Lee la síntesis de la onda: `sed -n 77,86p game/src/world/flight/flight_audio.gd`.

### ✏️ Ejercicio

En `flight_audio.gd`, línea 57, sustituye `700.0 + 120.0 * v` por `700.0 + 200.0 * v`. Calcula la nueva frecuencia a 2 m/s: **1 100 Hz**, es decir `pitch_scale = 2,5`, frente a 940 Hz antes. El aumento de frecuencia por m/s es mayor: una subida se distingue mejor de un vuelo en plano. Para oírlo, hace falta una subida, es decir una térmica (Hito 3), o un rebote al despegue.

---

## m. Las cámaras y el HUD de vuelo

### 🧠 Explicación

**Cuatro vistas de vuelo.** `game/src/world/follow_camera.gd` define el ciclo de vistas en vuelo. La tecla **V** pasa a la siguiente:

```gdscript
const FLIGHT_CYCLE: Array[Mode] = [Mode.THIRD, Mode.CHASE, Mode.FIRST, Mode.SPECTATOR]
```

- **3.ª persona**: la cámara orbita alrededor del piloto, a 16 m en el despegue (`camera.distance = 16.0`). El ratón o el stick derecho giran la cámara; la rueda cambia la distancia.
- **Persecución** (`CHASE`): la cámara se sitúa detrás de la trayectoria. La dirección de referencia es la velocidad del piloto, suavizada (`_chase_dir.slerp(...)` a 1,5 por segundo), para que la cámara no gire con cada ráfaga.
- **1.ª persona**: la cámara se sitúa en la silla, a `Vector3(0, 0.78, 0.05)` del piloto, y mira en el eje de su rumbo. En vuelo, el giro del ratón se convierte en un desplazamiento respecto a ese rumbo.
- **Espectador libre** (`SPECTATOR`): la cámara se separa del piloto. La rueda avanza 8 m por muesca, Re Pág y Av Pág suben y bajan a 25 m/s, y la cámara nunca baja del relieve.

Todas las vistas respetan la misma regla: nunca pasan bajo el terreno. El código comprueba la altura del suelo bajo la cámara y la sube hasta 0,6 m por encima:

```gdscript
func _place(pos: Vector3, look: Vector3) -> void:
	var ground := _ground(pos.x, pos.z) + 0.6
	if pos.y < ground:
		pos.y = ground
```

**El HUD de vuelo.** `game/src/ui/flight_hud.gd` retoma la disposición de las pantallas de vuelo libre (XCTrack):

- **a la derecha**, un variómetro grande (verde en subida, rojo por debajo de −2 m/s), una barra vertical de ±5 m/s, y después la altitud (sobre el mar), la altura sobre el piloto, las velocidades en el aire y sobre el suelo, la finura instantánea, el rumbo y el factor de carga G;
- **a la izquierda**, los indicadores de los frenos izquierdo y derecho, del acelerador, y el desplazamiento de la silla;
- **junto a los indicadores**, el estado de la vela: «Orejas», «Plegada N %» o «PÉRDIDA»;
- **arriba al centro**, los eventos (inflado, despegue, plegada, aterrizaje), que se desvanecen tras unos segundos;
- **abajo**, la ayuda de teclas, que se oculta con **H**.

La finura instantánea se calcula directamente a partir de la velocidad sobre el suelo y del variómetro:

```gdscript
	var glide := pg.ground_speed / maxf(-pg.vario, 0.05) if pg.vario < -0.05 else INF
```

Mientras el piloto no desciende (variómetro por encima de −0,05 m/s), la finura no está definida y el HUD muestra un guion.

### 🛠️ Práctica

1. Localiza el ciclo de vistas: `grep -n "FLIGHT_CYCLE" game/src/world/follow_camera.gd`.
2. En vuelo, pulsa **V**: el centro de la pantalla muestra el nombre de la vista («Vista persecución», «Vista 1ª persona», etc.).
3. Localiza la finura calculada: `grep -n "glide" game/src/ui/flight_hud.gd`.

### ✏️ Ejercicio

En `follow_camera.gd`, línea 104, sustituye `maxf(distance, 10.0)` por `maxf(distance, 25.0)`. En la vista de persecución, la cámara se sitúa entonces a al menos 25 m detrás del piloto, en lugar de 10 m. Compara las capturas de la vista 3 (persecución) antes y después.

---

## n. Mandos de teclado y mando, paso de paseo a vuelo

### 🧠 Explicación

**Las teclas de vuelo.** Se declaran en `game/src/core/input_setup.gd`, en el mismo lugar que las teclas de marcha del Hito 1:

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

Los frenos, el acelerador y la silla figuran en `PHYSICAL_ONLY`: solo cuenta su **posición física**. En un teclado AZERTY, la posición QWERTY de `A` lleva la letra **Q**, y la de `Q` lleva la letra **A**: la silla se maneja, pues, en las posiciones Q y E, que son A y E en AZERTY. El HUD muestra las letras del teclado del jugador (ADR-017).

**El teclado es progresivo.** No se tira del freno de golpe: mantener la tecla hace subir la orden, y soltarla la hace bajar. Las constantes están en `game/src/world/flight/flight_controls.gd`:

```gdscript
const PULL_RATE := 0.8      ## Course par seconde quand on tient la touche
const RELEASE_RATE := 2.2
```

Mantener la tecla 1,25 s lleva el freno al máximo (1 / 0,8). Soltarla lo devuelve a cero en 0,45 s. Estas órdenes pasan después por el límite de velocidad del modelo (parte g): dos rampas en cascada.

```gdscript
func _ramp(v: float, held: bool, delta: float) -> float:
	return move_toward(v, 1.0 if held else 0.0, delta * (PULL_RATE if held else RELEASE_RATE))
```

El acelerador del teclado sigue una rampa parecida: 0,7 por segundo para subir, 1,5 para bajar.

**Los gatillos.** Un gatillo mando da directamente la posición del freno. El código toma el máximo entre la tecla y el gatillo:

```gdscript
	var bl := maxf(_kb_left, Input.get_action_strength("brake_left_axis"))
```

**El modo accesible** limita los dos frenos al 55 %:

```gdscript
	if accessible:
		# Mode accessible : les freins s'arrêtent avant le décrochage.
		bl = minf(bl, 0.55)
		br = minf(br, 0.55)
```

**La silla** se lee en las teclas Q y E, o en el eje horizontal del stick izquierdo, según `pg.weight_shift`:

```gdscript
	pg.weight_shift = clampf(Input.get_action_strength("shift_right") - Input.get_action_strength("shift_left"), -1.0, 1.0)
```

**El mando.** Los botones se declaran en `PAD_BUTTONS`:

| Acción | Mando |
|---|---|
| Correr y inflar (en tierra) | stick izquierdo hacia arriba |
| Preparar el despegue (E) | botón X |
| Acelerador | gatillo derecho |
| Orejas grandes (B) | gatillo izquierdo |
| Frenos | gatillos |
| Silla | stick izquierdo, izquierda/derecha |
| Vista | pulsar el stick derecho |

**El paso paseo ↔ vuelo.** El juego tiene una sola escena (`game/scenes/game/game.gd`) que gestiona los dos modos. Un booleano, `flying`, decide quién recibe los ticks. Durante el paseo, el tick llama a `walker.step(dt)`. En vuelo, llama a `paraglider.step(dt)`:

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

**El despegue** (`_start_launch`, tecla E) pone el juego en modo vuelo: el caminante se oculta, aparece la vela y la cámara sigue al piloto. El rumbo del despegue se toma del despegue más cercano (a menos de 80 m) o, a falta de él, de la dirección de la cámara.

**El fin del vuelo** (`_end_flight`) llega de tres maneras: 4 s después de un aterrizaje o un choque; 3 s después de un sobrepaso de la vela (`ABORTED`), donde el mensaje propone E para reintentar, y pulsar E relanza el despegue; o en cuanto se elige un lugar en el menú. El caminante retoma entonces el lugar del piloto, con su rumbo.

### 🛠️ Práctica

1. Lee las teclas de vuelo: `sed -n 19,29p game/src/core/input_setup.gd`.
2. Lee las constantes de rampa: `sed -n 9,10p game/src/world/flight/flight_controls.gd`.
3. Comprueba la visualización AZERTY: en vuelo, la ayuda (H) debe leer «Q D» para los frenos en un teclado AZERTY, y «A D» en un QWERTY.

### ✏️ Ejercicio

En `flight_controls.gd`, línea 9, cambia `PULL_RATE` de 0,8 a 1,6. Un freno mantenido hasta el máximo tarda ahora 1 / 1,6 = **0,6 s**, en lugar de 1,25 s. Cronometra el tiempo que tarda en subir el indicador «Freno I» del panel de vuelo para comprobarlo. Vuelve a 0,8 después.

---

## o. Las pruebas del Hito 2 y la herramienta de capturas

### 🧠 Explicación

El hito añade **20 verificaciones** en `game/tests/test_flight.gd`. Se ejecutan desde `game/tests/test_runner.gd` junto con las otras 30. Cada verificación compara un valor medido con un objetivo, con una tolerancia. La tabla siguiente enumera las 20, por prueba, y lo que cada una demuestra.

| Prueba | Verificaciones | Lo que demuestran |
|---|---|---|
| `test_density` (1) | densidad del aire a 2 000 m = 1,007 ± 0,005 kg/m³ | la atmósfera estándar |
| `test_polar` (5) | velocidad con brazos arriba a ±2,5 km/h de 38; finura a ±0,8 de 9,0; velocidad acelerada a ±3 km/h de 51; caída al 35 % de freno inferior a la de brazos arriba y próxima a 1,1 (±0,2); caída acelerada entre 1,8 y 2,6 m/s | la polar coincide con la ficha |
| `test_turns` (3) | viraje con freno 30 %: 360° en 10 a 22 s; viraje con freno 50 %: 6 a 13 s con caída inferior a 5 m/s; solo silla: 360° en menos de 90 s | la reacción a los frenos y a la silla |
| `test_stall_and_recovery` (2) | frenos al 95 %: la vela entra en pérdida (caída por encima de 4 m/s); salida espontánea, con los brazos arriba, en menos de 6 s | la pérdida y su salida |
| `test_collapses` (4) | plegadas del 30, 50 y 70 %: rotación inferior a 360°, vuelo normal después (caída inferior a 2 m/s); incidentes desactivados: ninguna plegada posible | los incidentes y su desactivación |
| `test_launch` (2) | despegue (inflado + carrera) antes de 15 s; vuelo estable 30 s después, a más de 20 m del suelo | el inflado, la carrera, el despegue |
| `test_landing` (2) | sin redondeo: aterrizaje duro; con redondeo: aterrizaje suave (velocidad vertical inferior a 1,5 m/s) | el efecto del redondeo |
| `test_determinism` (1) | mismos mandos, mismo estado final | el determinismo (ADR-005) |

**El recuento.** 1 + 5 + 3 + 2 + 4 + 2 + 2 + 1 = **20**. Con las 30 verificaciones de los hitos anteriores, `tools/run_tests.sh` muestra **50 test(s), 0 échec(s)**.

**La herramienta de capturas.** Para juzgar el render hay que ver la vela. La opción `--shots` de `game.gd` (`_run_shots`) ejecuta una escena automática: teletransporta al caminante al despegue del Cumulus, lo hace despegar, registra una imagen de cada vista y luego muestra las cuatro vistas y dos situaciones (un viraje y una plegada). Cada imagen se guarda en PNG:

- `0_launch_ready`: vela extendida, antes del inflado;
- `1_takeoff`: tras el despegue;
- `2_view_0`, `2_view_3`, `2_view_1` y `2_view_4`: las cuatro vistas de vuelo, en el orden tercera persona, persecución, primera persona, espectador (los números son los de la enumeración `FollowCamera.Mode`);
- `3_turn`: viraje con el freno derecho;
- `4_collapse`: plegada a la izquierda.

La escena también muestra la media de imágenes por segundo en vuelo. El navegador integrado, limitado cuando no está en primer plano, no permite juzgar las imágenes ni los IPS: usa esta herramienta.

### 🛠️ Práctica

1. Lanza las pruebas: `tools/run_tests.sh`. Debes leer **50 test(s), 0 échec(s)**.
2. Lanza el banco de calibrado: `tools/calibrate_flight.sh` (parte h).
3. Haz las capturas, desde la raíz del repositorio:

   ```bash
   mkdir -p "$PWD/captures/jalon2"
   tools/godot.sh --path game -- --shots="$PWD/captures/jalon2"
   ```

   Usa una ruta absoluta, para evitar cualquier ambigüedad sobre el directorio de trabajo.

### ✏️ Ejercicio

En `game/tests/test_flight.gd`, línea 30, sustituye la tolerancia `< 2.5` por `< 0.5` en la verificación de la velocidad con brazos arriba. Lanza `tools/run_tests.sh`: una verificación más debe fallar, con el mensaje «polaire : vitesse bras hauts ...» (polar: velocidad con brazos arriba). Vuelve a `< 2.5` y comprueba que el total vuelve a 0 fallos.

---

## ✅ Resumen

Al terminar el Hito 2, sabes:

- leer una ficha de vela: **polar**, **finura**, **tasa de caída**, **incidencia**, **carga alar**;
- calcular la **sustentación** y la **resistencia** con la **presión dinámica** y los coeficientes **Cl** y **Cd**; explicar la **incidencia de sustentación nula** y la **pérdida**;
- calcular la densidad del aire con la fórmula de la atmósfera estándar, y deducir el efecto de la altitud sobre la velocidad;
- justificar **dos cuerpos rígidos** acoplados por líneas, y distinguir **masa inercial** y **masa pesada**;
- representar la orientación con un **cuaternión**, e integrar la **ecuación de Euler**;
- resolver una **restricción** con **XPBD** (integrar, corregir, deducir), con **masa generalizada inversa** y **restricción unilateral**;
- resolver un **arco** por el **método de Newton**, y calcular la incidencia local y la dirección de sustentación de cada uno de los **8 paneles**;
- relacionar frenos, acelerador y silla con la **geometría** de las líneas, y explicar el **límite de velocidad de los mandos**;
- calibrar un modelo con una ficha, reconocer los **parámetros agrupados**, y explicar los **escollos** resueltos, entre ellos el **origen flotante**;
- modelar las **plegadas**, su **propagación**, la **reapertura**, la **pérdida** y sus **procedimientos**;
- describir el **inflado** con una ecuación, el **paso a la física**, el **redondeo** y la medición del **impacto**;
- dibujar una vela deformable a partir de la simulación, con **interpolación** entre ticks;
- producir un **variómetro** y un **viento** sonoros por código, con una sola sinusoide tocada a distintas velocidades;
- organizar cuatro **cámaras** y un **HUD** de vuelo;
- conectar el teclado (teclas **físicas**, rampas, gatillos) con la simulación, y pasar del paseo al vuelo en una misma escena;
- escribir **20 verificaciones** de vuelo, y producir capturas automáticas.

**Las decisiones tomadas** están recogidas en [decisiones-tecnicas.md](decisiones-tecnicas.md) (ADR-019 y ADR-020): el modelo de vuelo, y después el cielo, los sonidos y las cámaras. Las correcciones están en [CHANGELOG.md](../CHANGELOG.md).

## ➡️ Próximo hito

**Hito 3 — Aerología y meteorología.** El piloto vuela en aire en calma; en el Hito 3, el aire se mueve. Sustituimos `Atmosphere.wind_at()`, hoy nulo, por una aerología real: gradiente de viento con la altitud, brisas de valle, efecto Venturi, Föhn, ráfagas y **térmicas** que elevan la vela. Entonces el variómetro empieza a cantar, y los cúmulos del cielo se convierten en referencias. El modelo de vela no cambia: solo cambia la atmósfera.

**Criterio de validación del cliente** (pliego de condiciones, parte D): **volar en térmicas realistas**. El Hito 2 debe validarse primero: volar diez minutos y sentir la vela.
