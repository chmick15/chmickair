# Hito 3 — Aerología y meteorología

> **Objetivo del hito.** En el Hito 2, el aire está quieto: la vela vuela en el vacío, y el variómetro nunca indica otra cosa que la caída de la vela. Aquí, el aire se mueve. Sustituimos la atmósfera nula del Hito 2 por un **modelo aerológico**: un viento que se levanta con la altura, brisas de valle y de ladera, un relieve que hace subir o bajar el aire, un efecto venturi, foehn, turbulencia y, sobre todo, **térmicas** que elevan la vela. Los cúmulos, que marcan la cima de las térmicas, se convierten en referencias en el cielo. El modelo de vela no cambia: solo cambia la atmósfera.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el «por qué» y el «cómo», con los conceptos y las fórmulas.
> - 🛠️ **Práctica**: lo que escribes en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado verificable.
>
> Los fragmentos de código provienen del repositorio, con la ruta del archivo. Cuando una línea se añade o se simplifica para el curso, se indica: el archivo real no la contiene.

**Requisitos previos:** haber seguido [hito-02-fisica-parapente.md](hito-02-fisica-parapente.md). Al terminar este hito, `tools/run_tests.sh` debe mostrar `71 test(s), 0 échec(s)`: 50 verificaciones de los hitos anteriores y 21 verificaciones de aerología.

**Mapa del repositorio (actualizado en el Hito 3):**

```
chmickair/
├── docs/                          curso FR + ES, ADR, pliego de condiciones, CHANGELOG
└── game/                          EL proyecto Godot (res://)
    ├── scenes/game/game.gd        director de orquesta: reloj, sol, menú meteorológico, capturas
    ├── shaders/
    │   ├── cloud.gdshader         NUEVO: cúmulos (base plana, iluminación propia, bordes)
    │   ├── tree_leaf.gdshader     NUEVO: follaje que se mece con el viento
    │   └── terrain_region.gdshader   sombra de las nubes sobre el suelo
    ├── src/
    │   ├── sim/weather/           SIMULACIÓN PURA DE LA AEROLOGÍA
    │   │   ├── weather_preset.gd  las seis jornadas tipo
    │   │   ├── weather.gd         el viento en un punto, el sol, las nubes
    │   │   └── thermal_field.gd   disparadores, ciclos, columnas de térmica
    │   ├── sim/flight/paraglider.gd   acoplamiento: viento muestreado por panel
    │   ├── world/weather/         cloud_layer.gd (nubes, sombras), weather_props.gd (mangas, humos, árboles)
    │   └── ui/                    weather_bulletin.gd (boletín, tecla T), flight_hud.gd (asistente de térmica)
    ├── tests/test_weather.gd      21 verificaciones de aerología
    └── i18n/strings.csv           claves WX_ (preajustes) y BULLETIN_ (boletín)
```

---

## a. La aerología para pilotos

### 🧠 Explicación

Un piloto de vuelo libre no lee el tiempo como un meteorólogo. Busca tres cosas: **dónde sube el aire, dónde baja y hasta qué altura**. Unos pocos fenómenos cubren casi todo lo que hay que saber.

**De dónde viene la ascendencia.** El sol calienta el suelo de forma desigual. Un prado oscuro, una ladera orientada al sol, un campo desnudo o una carretera se calientan mucho más que un lago o un bosque denso. El aire en contacto con el suelo se calienta, se dilata y se vuelve **menos denso** que el aire que lo rodea. Como un corcho soltado en el agua, sube. Eso es una **térmica**: una burbuja de aire caliente que se separa del suelo y sube. Una vela que permanece en una térmica de 2 m/s sube a 2 m/s.

El vuelo libre distingue tres tipos de ascendencia:
- la **térmica**, burbuja o columna de aire caliente de unas decenas de metros de ancho;
- la **ascendencia dinámica** (o de ladera), cuando el viento choca con una cresta y el aire se ve obligado a subir por la pendiente;
- la **brisa de ladera**, cuando una vertiente soleada se calienta y hace subir el aire a lo largo de sí misma.

**Techo y base de los cúmulos.** Una térmica sube mientras sea más caliente que el aire que la rodea. Se detiene a una altura: el **techo** (en inglés «ceiling»). Si la térmica es húmeda, su vapor se condensa al llegar al nivel en que el aire se satura: es la **base de los cúmulos**. El cúmulo marca, pues, la cima visible de una térmica, y su base indica el techo de las térmicas **húmedas**. Un día «azul» no tiene nubes: sus térmicas son secas, suben igual de alto, pero se distinguen peor. En montaña, en verano, la base suele estar entre 1 500 y 3 000 m.

**Inversión.** Cuando una capa de aire caliente se sitúa encima de aire fresco (lo que ocurre por la mañana en el fondo de los valles o bajo un anticiclón), la temperatura **aumenta** con la altura en lugar de disminuir. Una térmica que llega a esa capa pierde su flotabilidad y se detiene: eso es una inversión, un **techo bajo** que bloquea la convección. El modelo no calcula la inversión: la representa mediante un techo fijado en el preajuste (parte c).

**Brisas.** El relieve no se calienta de manera uniforme. Por la tarde, el fondo del valle se calienta más que las cumbres, y el aire sube por el valle: es la **brisa de valle**, que se siente subir desde la llanura. Por la noche se invierte. En una vertiente, el aire calentado sube por la ladera: es la **brisa de ladera**, que da una ascendencia de unas decenas de metros sobre una vertiente soleada.

**Viento y relieve.** El viento que encuentra un relieve debe rodearlo o franquearlo.
- **De cara al viento**, la pendiente o la cresta obliga al aire a subir: es la **ascendencia dinámica**, útil para el piloto que vuela delante de la ladera.
- **A sotavento**, el aire desciende y gira: es el **rotor** (descendencia a sotavento), peligroso cerca del suelo.
- **En un collado**, el aire que pasa entre dos macizos se acelera: es el efecto **venturi**.

**Foehn.** Cuando un viento fuerte franquea una cadena montañosa, desciende por el lado de sotavento. Al bajar se calienta y se seca: es el **foehn**, un viento cálido y seco, con rotores y mucha turbulencia bajo las crestas. Suele formar nubes **lenticulares**, inmóviles sobre las crestas. Es una situación que hay que evitar: el preajuste «Foehn del sur» del juego lleva la misma advertencia.

### 🛠️ Práctica

1. Lee las seis jornadas tipo del juego, que describen estas situaciones: `sed -n 28,36p game/src/sim/weather/weather_preset.gd`. Cada línea de `_make` es un parámetro de boletín.
2. Lanza el juego (`tools/godot.sh --path game`) y pulsa **T**: el boletín retoma las nociones de esta parte (viento por altitud, brisa, techo, riesgos).

### ✏️ Ejercicio

Calcula el techo de la jornada de cross (`cross_day`) a las 12 h. La base de los cúmulos está a 2 900 m, y el techo es 600 m más bajo mientras la hora esté cerca de las 10 (parte c). El factor de subida a las 12 h vale 1 − smoothstep(10, 15, 12) = **0,648**. Resultado esperado: 2 900 − 600 × 0,648 = **2 511 m** aproximadamente.

---

## b. Un modelo analítico en lugar de una simulación de fluidos

### 🧠 Explicación

El cálculo más «exacto» sería simular el aire: resolver las ecuaciones del fluido sobre una rejilla 3D, con temperatura, humedad y relieve. Así trabajan los modelos meteorológicos profesionales, en superordenadores. Un navegador no puede hacerlo en tiempo real. Una región de 24 × 24 km, con una malla de 50 m y 40 niveles verticales, cuenta unos 480 × 480 × 40 ≈ **9 millones de celdas**, y cada celda tiene varias magnitudes que recalcular en cada paso de tiempo.

El proyecto elige, pues, un **modelo analítico**: el viento en un punto es una **fórmula** que suma efectos físicos simples (gradiente, brisas, relieve, térmicas, turbulencia), cada uno con su propia ecuación. Un punto cuesta unas decenas de operaciones. No hay estado que mantener de un instante a otro, salvo las térmicas (parte f), que a su vez se calculan a partir de la semilla.

Esta elección tiene tres consecuencias.

1. **Determinismo.** La misma combinación (preajuste, semilla, instante, posición) da siempre el mismo viento. Ninguna simulación depende del orden en que se hicieron los cálculos.
2. **Multijugador (Hito 7).** Dos jugadores que conocen el preajuste, la semilla y la hora tienen exactamente el mismo tiempo. Basta transmitir tres números, no una rejilla de millones de valores.
3. **Legibilidad y pruebas.** Cada efecto es una función identificable, que puede probarse por separado. `test_weather.gd` verifica por separado el gradiente, el venturi y el foehn.

El precio: el modelo no **calcula** la física, la **aproxima**. Los coeficientes (rugosidad del suelo, intensidad de las brisas, altura del techo) se eligen para que el resultado tenga el aspecto de un día real, igual que calibramos el modelo de vela con una ficha en el Hito 2. Esta decisión queda registrada en el ADR-021.

### 🛠️ Práctica

1. Lee la descripción del modelo al principio del archivo: `sed -n 1,19p game/src/sim/weather/weather.gd`. La lista numerada de estos ocho efectos es el índice de esta parte del curso.
2. Cuenta las evaluaciones: durante un vuelo, `paraglider.gd` llama a `wind_at()` diez veces por tick (8 paneles, el centro de la vela y el piloto), a 120 Hz. Eso son 1 200 evaluaciones por segundo.

### ✏️ Ejercicio

¿Cuántas evaluaciones de viento hace el juego durante un vuelo de 10 minutos? Cálculo: 1 200 × 600 = **720 000**. Compáralo con una rejilla de fluido de 480 × 480 × 40 celdas, recalculada 120 veces por segundo: son 9,2 millones × 120 ≈ 1 100 millones de celdas por segundo. La proporción con las 1 200 evaluaciones analíticas es de unas **920 000 veces** (orden de magnitud).

---

## c. Preajustes y ciclo diurno

### 🧠 Explicación

Una jornada de vuelo se resume en unos pocos números. El archivo `game/src/sim/weather/weather_preset.gd` los agrupa en la clase `WeatherPreset`. Un preajuste no es una simulación: es una **ficha de boletín**.

Los campos principales son:
- el **viento sinóptico**: `wind_dir_deg` (de dónde viene, 0 = norte, 90 = este), `wind_kmh_3000` (a 3 000 m), `wind_kmh_ground` (en el suelo, terreno despejado) y `veer_deg_per_km` (giro con la altura);
- la **convección**: `thermal_ms` (intensidad de las térmicas en el mejor momento del día), `thermal_density` (proporción de disparadores activos), `cloud_base_m` (base de los cúmulos a media tarde), `humid` (cúmulos o térmicas azules), `overdevelop` (tendencia a sobredesarrollarse al final del día);
- las **brisas y la estabilidad**: `valley_breeze_ms`, `turbulence`, `foehn`;
- `start_hour`, la hora de salida recomendada.

Los seis preajustes se crean en `WeatherPreset.all()`. Estos son los dos primeros:

```gdscript
	out.append(_make("blue_morning", 30.0, 12.0, 6.0, 8.0, 1.6, 0.8, 2300.0, false, 0.0, 2.5, 0.7, false, 10.0))
	out.append(_make("cross_day", 300.0, 15.0, 6.0, 10.0, 2.8, 1.0, 2900.0, true, 0.15, 3.0, 1.0, false, 11.0))
```

El **ciclo diurno** manda sobre casi todo lo demás. La función `hour()` da la hora de la jornada simulada: la hora de salida más el tiempo transcurrido (si la jornada evoluciona), acotada entre las 5 h y las 21 h.

```gdscript
func hour() -> float:
	var h := preset.start_hour + (time_s * day_speed / 3600.0 if dynamic else 0.0)
	return clampf(h, 5.0, 21.0)
```

Con `day_speed = 1`, un segundo de juego equivale a un segundo de jornada. De ahí se derivan tres funciones.

- **`sun_direction()`** da el vector unitario hacia el sol. El acimut gira linealmente de 90° (este, al amanecer) a 270° (oeste, al atardecer) entre las 6 h y las 20 h, así que vale 180° (sur) a las 13 h. La altura sigue `62° × sin(π × (h − 6) / 14)`, con un máximo de 62° a las 13 h y un mínimo de 1°:

```gdscript
	var az := deg_to_rad(90.0 + (hr - 6.0) / 14.0 * 180.0)
	var elev := deg_to_rad(maxf(62.0 * sin(PI * clampf((hr - 6.0) / 14.0, 0.0, 1.0)), 1.0))
```

- **`diurnal()`** es el factor de convección, entre 0 y 1. Vale 0 antes de las 9 h, 1 de las 13 h a las 16 h 30, y vuelve a 0 a las 19 h 30 (dos rampas `smoothstep`). Es el factor que «pone en marcha» la jornada.
- **`convection_top()`** da el techo. Vale la base de los cúmulos menos 600 m antes de las 10 h; sube durante la mañana y alcanza la base hacia las 15 h.

Para la jornada de cross (base a 2 900 m), el ciclo da:

| Hora | Factor diurno | Techo |
|---|---|---|
| 9 h | 0 | 2 300 m |
| 10 h | 0,16 | 2 300 m |
| 13 h | 1 | 2 689 m |
| 16 h | 1 | 2 900 m |
| 18 h | 0,5 | 2 900 m |
| 19 h 30 | 0 | 2 900 m |

La intensidad efectiva de las térmicas es `thermal_ms × diurnal()`, que devuelve `thermal_strength_now()`. Las térmicas solo se calculan si esa intensidad supera 0,2 m/s (parte f).

### 🛠️ Práctica

1. Muestra los seis preajustes: `sed -n 28,36p game/src/sim/weather/weather_preset.gd`.
2. Muestra el sol y el ciclo: `sed -n 62,91p game/src/sim/weather/weather.gd`.
3. En el juego, el menú (Esc) permite elegir un preajuste y una hora de salida. Prueba «Día de brisa» a las 10 h y luego a las 14 h: el boletín (T) cambia.

### ✏️ Ejercicio

1. ¿A qué hora `thermal_strength_now()` vale la mitad de `thermal_ms`? Respuesta: a las 11 h, porque `smoothstep(9, 13, h) = 0,5` para h = 11. Verifícalo con la tabla anterior.
2. Añade un preajuste «viento del sur» al final de `WeatherPreset.all()`, justo antes de `return out` (línea 36). Añade la siguiente línea después de la línea 35:

   ```gdscript
   	out.append(_make("south_wind", 180.0, 20.0, 8.0, 5.0, 2.0, 1.0, 2600.0, true, 0.0, 3.0, 1.0, false, 11.0))
   ```

   El preajuste va al final de la lista para no desplazar los índices ya guardados (`Settings.weather_index`). Hay que añadir también dos claves en `game/i18n/strings.csv`, `WX_SOUTH_WIND` y `WX_SOUTH_WIND_SUMMARY`, en fr, en y es: sin ellas, el menú muestra la clave en bruto. El menú recorre `WeatherPreset.all()`, así que el preajuste aparece solo. Resultado esperado: a 3 000 m, el boletín anuncia un viento «S» (sur), porque la dirección gira 10° entre 1 000 y 3 000 m, de 180° a 190°.

---

## d. El viento: gradiente, cizalladura, brisas, relieve, venturi, foehn

### 🧠 Explicación

El viento en un punto es una suma de efectos. La función `wind_at()` (`game/src/sim/weather/weather.gd`, líneas 136 a 183) los suma en este orden:

1. el viento libre, frenado cerca del suelo (gradiente);
2. la brisa de valle;
3. la brisa de ladera;
4. el efecto venturi, que multiplica el viento horizontal;
5. el relieve: ascendencia dinámica y rotor, que actúan sobre la componente vertical;
6. las térmicas y la descendencia;
7. la turbulencia y las ráfagas (parte e).

**Viento libre y cizalladura.** La función `free_wind(h)` da el viento lejos del suelo, a la altitud `h`. Su dirección gira con la altura: es la **cizalladura** direccional, regulada por `veer_deg_per_km`.

```gdscript
	var u_bl := lerpf(preset.wind_kmh_ground / 3.6 * 1.6, u3000, clampf((h - 1200.0) / 1800.0, 0.0, 1.0))
	var dir := deg_to_rad(preset.wind_dir_deg + preset.veer_deg_per_km * (h - 1000.0) / 1000.0)
	# Le vent VIENT de dir : il souffle vers dir + 180°.
	return Vector2(-sin(dir), cos(dir)) * u_bl
```

Tres puntos que recordar. El viento se toma como 1,6 veces el viento en el suelo por debajo de 1 200 m; luego su velocidad alcanza la de 3 000 m entre 1 200 y 3 000 m. La dirección de referencia es la del preajuste a 1 000 m, y gira `veer_deg_per_km` por kilómetro. Por último, el viento «viene de» la dirección indicada, así que el vector apunta al lado opuesto. Ejemplo: `post_frontal`, dirección 320° y cizalladura de 14° por km, da una dirección de 320° a 1 000 m y de 348° a 3 000 m.

*(Nota del curso: el comentario en francés del código original se conserva tal cual, por ser el texto real del archivo.)*

**Gradiente logarítmico.** Cerca del suelo, el viento se frena por la rugosidad (hierba, matorrales, árboles). El perfil de velocidad sigue la **ley logarítmica**:

> u(z) = u₁₀ · ln(z / z₀) / ln(10 / z₀)

donde u₁₀ es la velocidad a 10 m y z₀ = 0,3 m la **rugosidad** (constante `Z0`, línea 21). Es exactamente el cálculo de la línea 142: `near = u10 * log(maxf(agl, Z0 * 1.5) / Z0) / log(10.0 / Z0)`. El código toma el menor valor entre esta cifra y el viento libre: por encima de un centenar de metros, es el viento libre el que toma el relevo.

Ejemplo numérico con `post_frontal` (14 km/h en el suelo, luego u₁₀ = 3,9 m/s):

| Altura z | ln(z/z₀) / ln(10/z₀) | Velocidad u(z) |
|---|---|---|
| 2 m | 1,897 / 3,507 = 0,54 | 2,1 m/s (7,6 km/h) |
| 10 m | 1 | 3,9 m/s (14 km/h) |
| 30 m | 4,605 / 3,507 = 1,31 | 5,1 m/s (18,4 km/h) |

La proporción entre 2 m y 30 m vale 0,41: a 2 m el viento es algo más de dos veces y media más débil que a 30 m. Por eso un despegue al ras del suelo es «blando» y, a 30 m, la vela ya siente otro aire.

**Brisa de valle.** El relieve se **suaviza** primero: `_build_breeze_terrain()` (líneas 208 a 229) muestrea la altura cada 400 m (`BREEZE_GRID`) y sustituye cada punto por la media de sus vecinos en un cuadrado de 5 × 5 puntos (unos 2 km de lado). Solo queda la forma general de los valles. `_breeze_gradient()` da la dirección en la que sube ese relieve suavizado, como vector unitario, nulo en llano.

```gdscript
	var valley := breeze_dir * preset.valley_breeze_ms * day * (1.0 - smoothstep(300.0, 800.0, agl)) * (1.0 - smoothstep(1400.0, 2000.0, g_h))
```

El aire sube, pues, la pendiente general del valle. La brisa depende de `diurnal()`: nula por la mañana y máxima por la tarde. Es fuerte cerca del suelo, se apaga por encima de 800 m sobre el suelo y solo afecta a los fondos de valle (altitud inferior a 1 400 – 2 000 m). Con `cross_day`, la brisa alcanza 3 m/s, unos 11 km/h.

**Brisa de ladera.** Cada punto tiene una pendiente local, `_local_gradient()`, medida sobre 40 m. La normal de la pendiente es `(−gx, 1, −gz)`. El producto escalar con la dirección del sol da el **calentamiento** de la vertiente:

```gdscript
	var heat := maxf(normal.dot(sun), 0.0) * day
	var slope_flow := grad.normalized() * 1.2 * heat * exp(-agl / 60.0) if grad.length() > 0.05 else Vector2.ZERO
```

Cuanto más mira la pendiente al sol, más se calienta. El viento de ladera solo vive unas decenas de metros por encima de la vertiente (`exp(−agl / 60)`). El aire que sube la pendiente recibe además una pequeña componente vertical (`0,8 × |slope_flow| × |grad|`, línea 167).

**Ascendencia dinámica y rotor.** El viento horizontal se proyecta sobre la pendiente: `into_slope = horiz · grad`. Es positivo cuando el viento sube la pendiente, y negativo cuando la baja. La componente vertical resultante vale:

```gdscript
	var ridge_decay := exp(-agl / 180.0)
	var w := 0.7 * into_slope * ridge_decay
```

En palabras: `w = 0,7 × (viento · pendiente) × e^(−altura sobre el suelo / 180 m)`. De cara al viento, `w` es positivo: es la ascendencia dinámica. Ejemplo: un viento de 5,6 m/s (20 km/h) que golpea perpendicularmente una pendiente de 0,5 (unos 26°), a 30 m del suelo, da `w ≈ 0,7 × 2,8 × e^(−30/180) ≈ 1,7 m/s`. La ascendencia decrece en unos cientos de metros: a 540 m del suelo solo queda el 5 %.

A sotavento, `into_slope` es negativo y `w` también: es el **rotor**. Se refuerza con el foehn (`w *= 2.2`, línea 166), y la zona de sotavento aumenta la turbulencia (parte e).

**Venturi.** Cuando el relieve estrecha el viento, este se acelera. `_venturi()` (líneas 194 a 203) mira la altura del relieve a 700 m a cada lado del viento, perpendicularmente a su dirección. Si el relieve supera al punto en al menos 50 m por ambos lados, el viento horizontal se multiplica por `1 + 0,6 × min(1 ; muro / 500)`. El factor llega, pues, a **×1,6** en un corredor de al menos 500 m de altura. Por encima de la cresta más baja más 100 m, deja de aplicarse.

**Foehn.** El preajuste `foehn` = `true` cambia tres cosas: el rotor se multiplica por 2,2 (línea 166), la turbulencia por 1,6 (línea 178), y la convección queda ahogada (`thermal_ms = 0,6` en el preajuste). Se dibujan nubes lenticulares (parte i).

### 🛠️ Práctica

1. Localiza las líneas que calculan el gradiente logarítmico: `grep -n "log(" game/src/sim/weather/weather.gd`. Deberías ver las líneas 130 (flujo horizontal) y 142 (viento en un punto).
2. Lee los vientos libres por altitud: el boletín (T) muestra 3 000, 2 000 y 1 000 m (`weather_bulletin.gd`, líneas 58 a 60).
3. Lanza `tools/run_tests.sh`: la línea «gradient : vent à 2 m (…) < vent à 30 m (…)» muestra los dos valores medidos.

### ✏️ Ejercicio

En `weather.gd`, línea 21, cambia `Z0` de `0.3` a `0.03`. Es un suelo más liso, como una pista o una pradera rasa. Para z₀ = 0,03, la ley da `ln(2/0,03) / ln(10/0,03) = 0,72` y `ln(30/0,03) / ln(10/0,03) = 1,19`, es decir, una proporción entre 2 m y 30 m de **0,61**, frente a **0,41** con z₀ = 0,3. Relanza `tools/run_tests.sh`: la verificación «gradient» sigue en verde, porque la medida sigue por debajo de 0,8 veces el viento a 30 m. Lee los valores medidos en la línea OK: difieren un poco del cálculo puro, porque `wind_at()` añade la brisa de valle a las 11 h. Vuelve a poner `0.3` después.

---

## e. Turbulencia: ruido congelado, hipótesis de Taylor, ráfagas

### 🧠 Explicación

La turbulencia es la parte del viento que un promedio no resume: pequeños remolinos, ráfagas, bajadas repentinas. El modelo la produce con un **ruido** 3D (`FastNoiseLite`, simplex suavizado, frecuencia 1/35 m, 2 octavas). Un ruido es un campo aleatorio, pero continuo: su valor cambia suavemente de un punto a otro. Tres ruidos independientes dan las tres componentes (u, v, w), y un ruido 2D da las ráfagas lentas.

**La hipótesis de Taylor.** Para que un campo turbulento tenga sentido en el tiempo, se supone que está **congelado** y que es **arrastrado por el viento medio**. Lo que se siente en un punto, en el instante t, es lo que había en `p − U·t` al principio. El código lo escribe directamente:

```gdscript
	var drift_t := Vector3(horiz.x, 0.0, horiz.y) * time_s
	var q := p - drift_t
	var turb := Vector3(_noise_u.get_noise_3d(q.x, q.y, q.z), 0.6 * _noise_w.get_noise_3d(q.x, q.y, q.z), _noise_v.get_noise_3d(q.x, q.y, q.z)) * sigma * 1.8
```

El ruido se evalúa en `q = p − U·t`: un bache de aire está, pues, fijo en el sistema de referencia del viento, y pasa delante de la vela a la velocidad del viento. Así la turbulencia es **espacial**: un bache se atraviesa, no parpadea. La componente vertical se reduce (×0,6).

**Dónde es más fuerte.** La amplitud `sigma` (línea 176) es la suma de varios términos:

```gdscript
	var sigma := preset.turbulence * turbulence_scale * (0.10 + 0.08 * speed * exp(-agl / 300.0) + 1.2 * lee + 0.4 * th.y)
```

- un fondo de `0,10` en todas partes;
- un término que crece con la velocidad del viento y decrece con la altura: cerca del suelo, con viento fuerte, el aire está agitado;
- `lee`, el rotor: a sotavento de las crestas, la turbulencia es fuerte;
- `th.y`, el **borde de las térmicas**: allí el aire caliente se encuentra con el aire frío (el máximo está a un radio del centro, ver parte f).

Dos multiplicadores se añaden: `turbulence` (el preajuste, entre 0,3 para la calma y 2,6 para el foehn) y `turbulence_scale` (0,4 en modo accesible, en `game.gd`). El foehn multiplica todavía por 1,6 (línea 178).

**Ráfagas.** Una variación lenta de la velocidad horizontal, de ±15 % para una turbulencia normal, procede de un ruido 2D de frecuencia 1/400 m:

```gdscript
	var gust := 1.0 + 0.15 * preset.turbulence * turbulence_scale * _gust.get_noise_2d(q.x, q.z)
```

Las ráfagas son, pues, más largas que la turbulencia: unos cientos de metros. Hacen variar la velocidad sin cambiar la dirección.

### 🛠️ Práctica

1. Lee las líneas que calculan `sigma`, la turbulencia y las ráfagas: `sed -n 175,183p game/src/sim/weather/weather.gd`.
2. La prueba «turbulence» muestrea el aire cada 0,5 s: `tools/run_tests.sh` muestra «turbulence : l'air bouge dans le temps (écart … m/s)» y «calme plat bien plus calme que la traîne».

### ✏️ Ejercicio

Calcula la distancia recorrida por un bache de turbulencia durante un minuto, arrastrado por un viento de 5 m/s: 5 × 60 = **300 m**. Un bache de aire no se queda, pues, en el mismo sitio: pasa, y la vela lo atraviesa una vez. Por eso la turbulencia se parece a una sucesión de sacudidas, y no a una vibración continua.

Después, en `weather.gd`, línea 182, sustituye el coeficiente `0.15` por `0.30`. Las ráfagas se duplican. Con 20 km/h de viento, la velocidad oscilaba entre 17 y 23 km/h; ahora oscila entre 14 y 26 km/h. Relanza las pruebas y vuelve a poner `0.15`.

---

## f. Térmicas: disparadores, ciclo de vida, perfil, deriva

### 🧠 Explicación

La térmica es el fenómeno central del hito. La calcula `ThermalField` (`game/src/sim/weather/thermal_field.gd`), en tres tiempos: decidir dónde nacen, seguir su ciclo de vida y calcular su efecto sobre el aire.

**Los disparadores.** Una térmica nace donde el suelo se calienta bien. `_find_triggers()` (líneas 34 a 65) divide el relieve en celdas de 100 m, toma un punto al azar en cada celda y mide su **aptitud** con `soil_factor()`:

```gdscript
	return clampf(1.0 - 0.55 * forest + 0.25 * rock, 0.05, 1.2)
```

- un bosque denso se calienta menos (`forest` ∈ [0 ; 1], coeficiente −0,55);
- una pendiente empinada y rocosa se calienta mejor (`rock` = `smoothstep(0,35 ; 0,6 ; pendiente)`, coeficiente +0,25);
- el agua del lago y la nieve por encima de 2 850 m no se calientan en absoluto (aptitud nula).

Cada punto candidato recibe un peso `suelo × (0,5 + relieve)`: las pendientes y las crestas disparan mejor que el llano. El sorteo de los 170 disparadores (`MAX_TRIGGERS`) es **ponderado**:

```gdscript
	for k in MAX_TRIGGERS:
		var idx := mini(cumulative.bsearch(rng.randf() * total), candidates.size() - 1)
```

Los pesos acumulados forman una tabla creciente (`cumulative`). Un número sorteado entre 0 y el total cae en el segmento de un candidato, y la probabilidad de ser elegido es proporcional a su peso. `bsearch` encuentra ese segmento en log(n) comparaciones, en lugar de recorrer toda la tabla. El generador se inicializa con `seed * 7919 + 13`: misma semilla, mismos disparadores.

Cada disparador recibe además un **periodo** (900 a 1 800 s, es decir, 15 a 30 min) y una **fase** aleatorias.

**El ciclo de vida.** Cada disparador «respira». En cada ciclo, una burbuja se desprende, sube y luego se interrumpe. El ciclo número `c` empieza en `t_start = c × periodo − fase + 0,3 × periodo × U`, donde U es un sorteo entre 0 y 1. Durante una duración `vida = periodo × U(0,35 ; 0,7)`, la térmica sigue siendo una **columna** unida al suelo. Después se separa del suelo y pasa a ser una **burbuja desprendida**, que termina de subir. El código (líneas 110 a 115) da:

- la intensidad: `strength = w_day × heating × k`, con `w_day = thermal_ms × diurnal()`, `heating = suelo × (0,35 + 0,65 × max(normal · sol ; 0))` y `k` sorteado entre 0,6 y 1,3;
- la velocidad de ascenso: `rise = 0,8 × strength + 0,5` (m/s);
- la **cima**: `top(t) = min(base + rise × (t − t_start) ; techo)`;
- la **base**: `bottom(t) = base` mientras `t < t_start + vida`, y luego `bottom(t) = base + rise × (t − t_start − vida)`.

La columna ocupa, pues, el intervalo [base ; cima]. Durante la fase «columna», la base se queda pegada al suelo. Después, la base también sube: es la burbuja desprendida, que se vacía por arriba. Una térmica demasiado débil (`strength < 0,4`) o demasiado baja (base por encima de `techo − 150 m`) se descarta. Ejemplo: una intensidad de 2,4 m/s da un ascenso de 0,8 × 2,4 + 0,5 = **2,4 m/s**. Hacen falta entonces 1 500 / 2,4 ≈ **10 minutos** para ir de una base a 1 400 m hasta un techo a 2 900 m.

**Perfil vertical.** `vertical_at()` (líneas 142 a 171) calcula la velocidad vertical en el punto (x, h, z) a partir de las térmicas activas cercanas. El perfil vertical depende de `z = (h − base) / (techo − base)`, comprendido entre 0 y 1:

```gdscript
	var prof := (0.35 + pow(zs, 0.4)) * (1.0 - 0.85 * pow(zs, 3.0))
```

En el suelo, el factor vale 0,35: la térmica es débil al principio. Es máximo hacia la mitad de su altura (cerca de 1,0 para z entre 0,45 y 0,5) y se debilita hacia el techo (cerca de 0,2 en z = 1). Un cúmulo húmedo añade una ligera «aspiración» justo debajo de su base (`prof *= 1,2` por encima de z = 0,85).

**Perfil radial.** En el plano horizontal, la térmica es un **núcleo ascendente** rodeado de un **anillo descendente**:

```gdscript
	var rr := d / radius
	var core := 1.1 * exp(-2.0 * rr * rr)
	var ring := 0.22 * exp(-pow((rr - 1.6) / 0.5, 2.0))
	w += float(th["strength"]) * prof * ends * (core - ring)
```

El radio `radius = radius0 + 0,1 × (h − base)` crece con la altura (`radius0` se sortea entre 35 y 60 m). El neto `core − ring`, a la distancia rr, da:

| Distancia al centro rr | core | ring | neto |
|---|---|---|---|
| 0 | 1,10 | 0,00 | +1,10 |
| 0,5 | 0,67 | 0,00 | +0,67 |
| 1,0 | 0,15 | 0,05 | +0,10 |
| 1,6 | 0,01 | 0,22 | −0,21 |

El núcleo sube, el neto se anula hacia un radio y una décima, y el anillo desciende hacia 1,6 radios. Es el aire que vuelve a bajar alrededor de la térmica, la **descendencia local**. Un piloto que se aleja del núcleo cae, pues, en el anillo: por eso debe centrar la térmica (parte h).

**Deriva con el flujo real.** Una columna sube, y el viento la desplaza. Su posición a la altura h la da `center_at()`:

```gdscript
	var climb_time := (h - float(th["base"])) / float(th["rise"])
	return Vector2(th["x"], th["z"]) + (th["drift"] as Vector2) * maxf(climb_time, 0.0)
```

La deriva (`drift`) es el flujo horizontal a media altura, calculado en el momento de la actualización (línea 129) con `horizontal_flow()`. No es solo el viento meteorológico: es el viento libre, corregido por el gradiente, la brisa de valle y el venturi, es decir, el aire que atraviesa realmente la columna. Al principio, la columna solo derivaba con el viento meteorológico. Una prueba de vuelo mostró que el piloto salía de la columna mientras la seguía: a baja altura, la brisa de valle desviaba el aire real. La deriva se corrigió para seguir `horizontal_flow()`.

**Descendencia compensatoria.** El aire que sube en las térmicas tiene que bajar en algún sitio (conservación de la masa). Entre las columnas, el aire desciende suavemente, por encima de 30 m del suelo y por debajo del techo:

```gdscript
	if agl > 30.0 and p.y < convection_top():
		w -= 0.12 * thermal_strength_now()
```

Con una intensidad de 2,4 m/s, la descendencia media es de −0,3 m/s. Por eso solo se sube en las térmicas, y un vuelo al azar desciende.

**Determinismo por semilla.** Cada ciclo tiene su propio generador, inicializado por un **hash** de su semilla, su identificador y su número de ciclo:

```gdscript
	rng.seed = hash([seed, trig["id"], c])
```

El hash de una tabla da un entero estable: el ciclo `c` del disparador `id` tiene siempre la misma duración, la misma intensidad y la misma fase, sea cual sea el instante en que se calcule. No se almacena nada: se puede pedir el estado de las térmicas en t = 1 234 s sin haber simulado lo anterior. `update()` se llama dos veces por segundo (`step()` cada 0,5 s de tiempo simulado) y recalcula la lista de térmicas activas. Se examinan los ciclos `c` y `c − 1`, para que una burbuja todavía visible no desaparezca en la frontera de un ciclo.

Dos jugadores con la misma semilla y el mismo preajuste ven, pues, las mismas térmicas, en el mismo lugar y en el mismo momento. Es la base del multijugador (Hito 7).

### 🛠️ Práctica

1. Lee el cálculo de la aptitud del suelo: `sed -n 68,76p game/src/sim/weather/thermal_field.gd`.
2. Lee el ciclo de vida: `sed -n 107,118p game/src/sim/weather/thermal_field.gd`.
3. Lanza `tools/run_tests.sh`: la línea «thermiques : N actifs à 14 h, journée de cross» debe dar un N superior a 15. La prueba «même graine + même instant → même air» debe estar en verde.

### ✏️ Ejercicio

Calcula la intensidad de una térmica «media» de cross a las 14 h. Con `thermal_ms = 2,8`, `diurnal() = 1`, un suelo llano (`suelo = 1`), una vertiente cuya normal tiene un producto escalar de 0,8 con el sol, y `k = 1`: `heating = 1 × (0,35 + 0,65 × 0,8) = 0,87`, por tanto `strength = 2,8 × 0,87 = 2,4 m/s`. Su ascenso vale `0,8 × 2,4 + 0,5 = 2,4 m/s`. ¿Cuánto tiempo hace falta para ir de 1 400 m a 2 900 m? Resultado esperado: 1 500 / 2,4 ≈ **625 s**, unos 10 minutos.

---

## g. Acoplamiento con el vuelo: viento por panel, puesta en vuelo, salida

### 🧠 Explicación

En el Hito 2, la vela vivía en un aire inmóvil. Ahora, cada parte de la vela siente **su** viento. `_sample_wind()` (`game/src/sim/flight/paraglider.gd`, líneas 349 a 354) evalúa el viento una vez por tick, en diez puntos:

```gdscript
func _sample_wind() -> void:
	_wind.resize(PANELS + 2)
	for i in PANELS:
		_wind[i] = atmosphere.wind_at(to_world(canopy.to_world(panel_pos[i])), time_s)
	_wind[PANELS] = atmosphere.wind_at(to_world(canopy.position), time_s)
	_wind[PANELS + 1] = atmosphere.wind_at(to_world(pilot.position), time_s)
```

Los ocho paneles de la vela, su centro y el piloto. Después, `_apply_forces()` calcula para cada panel la velocidad relativa al aire: `w = _wind[i] − canopy.point_velocity(p_world)`. Esa velocidad tiene en cuenta la rotación de la vela (parte d del Hito 2). El viento se muestrea una vez por tick de 120 Hz y permanece constante durante los subpasos del solver: el aire cambia lentamente frente a 1/120 s, es una aproximación asumida.

**Por qué la térmica «empuja hacia fuera».** Una térmica no actúa de manera uniforme sobre la vela. Cuando el piloto da vueltas dentro de la térmica, la semiala interior, más cerca del núcleo, recibe un aire más ascendente que la semiala exterior. Entonces sustenta más, se eleva y abre el viraje: la térmica parece empujar al piloto hacia fuera. Es la sensación real de la térmica: desestabiliza, y el piloto tiene que sostener su viraje. Si la vela solo viese un viento medio, este fenómeno no existiría.

**Puesta en vuelo en equilibrio con la masa de aire.** `start_in_flight()` (líneas 264 a 283) coloca al piloto directamente en vuelo, a la velocidad de trimado:

```gdscript
	var air := atmosphere.wind_at(world_pos, time_s)
	pilot.velocity = fwd * speed + Vector3(0, -1.2, 0) + air
	canopy.velocity = pilot.velocity
```

La velocidad de trimado (10,5 m/s) y la caída (−1,2 m/s) son velocidades **respecto al aire**. Para obtener la velocidad en el mundo, hay que sumar la masa de aire, incluido el viento vertical. Ese es el término `+ air`. La versión del Hito 2 lo olvidaba: la vela arrancaba con una velocidad relativa al aire falsa, y sufría un transitorio de salida (pérdida o picado) sin relación con la física real. El término `+ air` se añadió en el Hito 3. La prueba «en térmica» arranca en equilibrio, igual que lo hace el juego.

### 🛠️ Práctica

1. Lee el muestreo del viento: `sed -n 349,354p game/src/sim/flight/paraglider.gd`.
2. Lee la puesta en vuelo: `sed -n 264,283p game/src/sim/flight/paraglider.gd`. Localiza el término `+ air`, en la línea 276.
3. Lanza `tools/run_tests.sh`: la línea «en thermique : enrouler 60 s fait monter de … m» debe estar en verde.

### ✏️ Ejercicio

Un piloto lanzado en una ascendencia de 2,5 m/s arranca con una velocidad vertical respecto al aire de −1,2 m/s, y una velocidad vertical respecto al suelo de −1,2 + 2,5 = **+1,3 m/s**. Si se quitara el término `+ air` de la línea 276, arrancaría con −1,2 m/s respecto al suelo, mientras el aire sube a 2,5 m/s: la vela quedaría **2,5 m/s** por detrás de su masa de aire y sufriría un transitorio. Verifícalo calculando la diferencia de velocidad que produce el término `+ air`.

---

## h. Técnica para dar vueltas: el centrado

### 🧠 Explicación

La prueba «en térmica» (`test_flight_in_thermal`, `game/tests/test_weather.gd`, líneas 189 a 206) debe demostrar que un piloto que da vueltas gana altura. Usa una función `_center()` (líneas 173 a 185), que imita el gesto de un piloto:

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

Veámoslo paso a paso.

- `off` es la posición del piloto respecto al **centro** de la columna a su altura, teniendo en cuenta la deriva (`center_at`).
- `d` es la distancia al centro.
- `radial` es la componente de la velocidad del piloto, **respecto al aire**, en la dirección que lo aleja del núcleo. Es positiva cuando la térmica lo empuja hacia fuera.
- `brake` es el freno derecho, del que depende el viraje a la derecha. Vale 0,36 de base, aumenta cuando se es empujado hacia fuera (`radial`) y cuando se está lejos (`d`), y se mantiene entre 0,18 y 0,6. El freno izquierdo se queda ligero (0,1), y el peso se mantiene en el centro (0,5).

El comentario de la prueba resume la regla: se **cierra** el viraje cuando uno se aleja del núcleo, y se **abre** cuando se está dentro del núcleo. Un piloto que cierra su viraje describe un círculo más pequeño, así que se queda dentro de la ascendencia.

**Relación con la técnica real.** Este gesto se llama **centrar la térmica**. Paul Reichmann lo describe en *Cross-Country Soaring* (vuelo a vela), y el método también vale en parapente: se cierra el viraje cuando uno está en el borde de la ascendencia, allí donde se debilita, para volver hacia el núcleo; se abre cuando se siente que se está en él, para no ser expulsado hacia fuera. La función `_center()` aplica esta regla con cifras. La prueba `test_flight_in_thermal` comprueba lo que la regla promete: **dar vueltas hace subir**.

### 🛠️ Práctica

1. Lee la función: `sed -n 173,185p game/tests/test_weather.gd`.
2. Lee el criterio: `sed -n 188,206p game/tests/test_weather.gd`. Hace girar al piloto 60 s en la térmica más fuerte, y luego el mismo viraje en aire en calma.
3. Lanza `tools/run_tests.sh`: anota la ganancia en metros que muestra la verificación «en thermique». La prueba exige más de 50 m.

### ✏️ Ejercicio

En `test_weather.gd`, línea 182, sustituye `0.006 * (d - 25.0)` por `0.0`. El piloto ya no cierra su viraje en función de su distancia al núcleo, solo según `radial`. Relanza `tools/run_tests.sh` y compara la ganancia que se muestra antes y después. Debes ver cambiar la ganancia: es la medida del efecto del cierre. Vuelve a poner después el término original.

---

## i. Nubes: de la columna al cúmulo

### 🧠 Explicación

**De la térmica al cúmulo.** Un cúmulo no es una forma colocada al azar: es una térmica que ha alcanzado su techo húmedo. `Weather.clouds()` (`game/src/sim/weather/weather.gd`, líneas 255 a 276) solo crea una nube si la térmica ha alcanzado la base, es decir, si su edad (`cloud_age`) es positiva. Tres magnitudes gobiernan la nube:

- la **edad**: `grow = clamp(edad / 240 s ; 0 ; 1)`. La nube crece durante cuatro minutos;
- el **final**: cuando la térmica se separa del suelo, `fade = 1 − fin / 360 s`. La nube se disipa en seis minutos;
- la **deriva**: una nube huérfana, cuya térmica está cortada, se va con el viento libre (`c += free_wind(base) × end_age`).

El radio vale `radius = (220 + 110 × intensidad) × (0,4 + 0,6 × grow) × (0,6 + 0,4 × fade)`. Su grosor vale `radius × (0,8 + 1,5 × late) × grow`, donde `late` aumenta al final de la tarde si la jornada sobredesarrolla. Todos los cúmulos de una jornada comparten la misma base, `convection_top()`, como en la realidad. Un preajuste `humid = false` (térmicas azules) no tiene ninguna nube.

**Representación en bocanadas.** `CloudLayer` (`game/src/world/weather/cloud_layer.gd`) representa cada nube con 9 a 14 esferas, las «bocanadas», dispuestas en cúpula sobre una base plana. Una bocanada se coloca a la distancia `d = √(aleatorio) × 0,75 × radio` del centro: la raíz cuadrada reparte las bocanadas uniformemente sobre el disco. Su tamaño disminuye hacia el borde, y su altura es mayor en el centro:

```gdscript
			var y := base + s * 0.6 + (1.0 - d / r) * th * rng.randf_range(0.3, 0.8)
```

Todas las bocanadas de todas las nubes van en **un único MultiMesh** (1 800 instancias como máximo), así que una sola llamada de dibujo para todo el cielo. La forma de cada nube se determina por su identificador: conserva la misma silueta durante toda su vida.

**El shader.** `game/shaders/cloud.gdshader` hace tres cosas:

- la **base es plana**: `VERTEX.y = max(VERTEX.y, base_h)` sube por debajo de la base los vértices que bajan demasiado;
- la **iluminación** es propia: el color mezcla un gris azulado (`shade_color`) y un blanco (`lit_color`) según `0,25 + 0,55 × sun + 0,45 × up`. El factor `sun` viene del lado orientado al sol, y `up` crece con la altura por encima de la base (400 m). La cima es, pues, blanca y la base sigue gris;
- los **bordes** son translúcidos: el alfa depende del ángulo entre la normal y la dirección de visión (`smoothstep(0 ; 0,45 ; rim)`), y de `puff_alpha`, que hace nacer y morir la nube suavemente.

**Lenticulares.** `lenticulars()` (líneas 280 a 291) crea cinco lentes inmóviles, a 4 200 – 5 200 m de altitud, desplazadas 3 km **a sotavento** de las crestas. `_build_lenticulars()` las convierte en esferas aplanadas (radio en x y z, 12 % del radio en altura). Solo existen si `foehn` es verdadero, y no se mueven: es el aire el que las atraviesa.

### 🛠️ Práctica

1. Lee la creación de las nubes: `sed -n 255,276p game/src/sim/weather/weather.gd`.
2. Cuenta las nubes en la prueba: `tools/run_tests.sh` muestra «nuages : N cumulus à 15 h, journée de cross». La prueba «tous à la base des cumulus» comprueba que la base es la de `convection_top()`.

### ✏️ Ejercicio

En `game/src/sim/weather/thermal_field.gd`, línea 16, pon `MAX_TRIGGERS` en **60** en lugar de 170. Relanza `tools/run_tests.sh` y anota N en «nuages : N cumulus à 15 h». El número de cúmulos baja: está ligado al número de disparadores activos, así que, aproximadamente, a un tercio del valor anterior (60 / 170 ≈ 0,35). La prueba sigue en verde mientras N sea superior a 3. Vuelve a poner 170 después.

---

## j. Sombras de las nubes

### 🧠 Explicación

La sombra de una nube es uno de los indicios más elocuentes en el suelo: una zona oscura que avanza es una térmica que se corta, o una masa de aire más fresca. El render no calcula una sombra por píxel, lo que sería costoso en un navegador. Pinta una **imagen de 512 × 512 píxeles vista desde arriba**, `shadow_img` (`cloud_layer.gd`, línea 19).

Cada nube es un disco oscuro, de intensidad `0,75 × alfa`, desplazado en sentido opuesto al sol, tanto más lejos cuanto más alta esté la nube:

```gdscript
	var drop := float(c["base"]) - 1000.0
	var off := Vector2(-sun.x, -sun.z) / maxf(sun.y, 0.2) * drop
```

El desplazamiento es el producto de la altura de la nube por la tangente de la elevación del sol: una geometría de rayos sencilla. El código toma 1 000 m como altitud del suelo, para simplificar: es una aproximación (ver los desvíos señalados al final del documento). Con un sol a 45° y una nube a 2 900 m, el desplazamiento vale 1 900 m en la dirección opuesta al sol.

Los discos se combinan con `max` (línea 129): dos sombras que se solapan no se vuelven más oscuras que la más oscura. La imagen se repinta cada 2 s (`_shadow_timer`, líneas 74 a 76), porque las nubes y el sol se mueven despacio.

**Lectura en el shader del terreno.** La imagen cubre todo el rectángulo de la región (`shadow_rect`, línea 52). El shader del terreno la lee convirtiendo la posición en el mundo en coordenadas de textura (`terrain_region.gdshader`, líneas 80 a 82):

```glsl
	vec2 suv = (world_pos.xz - shadow_rect.xy) / shadow_rect.z;
	float cs = (suv.x > 0.0 && suv.y > 0.0 && suv.x < 1.0 && suv.y < 1.0) ? texture(cloud_shadow, suv).r : 0.0;
	c *= 1.0 - 0.5 * cs;
```

La sombra no sume el suelo en la oscuridad: le quita la mitad del color (`0,5 × cs`). El sol directo queda tapado, pero la luz del cielo sigue, como en la realidad. Esta sombra es independiente de la sombra proyectada por el sol, que calcula la luz direccional de `game.gd`.

### 🛠️ Práctica

1. Lee el pintado de la sombra: `sed -n 110,130p game/src/world/weather/cloud_layer.gd`.
2. Localiza la lectura en el shader: `grep -n "cloud_shadow" game/shaders/terrain_region.gdshader`.
3. En el juego, la vista «5» de las capturas (parte n) muestra las sombras en el suelo vistas desde el cielo.

### ✏️ Ejercicio

El tamaño de un píxel de la imagen de sombra vale 24 000 m / 512 = **46,9 m**. Una nube de radio 400 m produce un disco de sombra cuyo radio, en píxeles, vale `400 × 0,9 / 46,9 ≈ 7,7` (el código usa el 90 % del radio). En `terrain_region.gdshader`, línea 82, sustituye `0.5 * cs` por `0.8 * cs`. Las sombras se vuelven claramente más contrastadas. Lanza el juego para verlo y vuelve a poner `0.5` después.

---

## k. Indicios visibles: mangas, humos, árboles

### 🧠 Explicación

Un piloto lee el viento sobre el terreno antes que las cifras. `WeatherProps` (`game/src/world/weather/weather_props.gd`) dibuja tres indicios a partir del **mismo** viento que usa la física, `weather.wind_at()`, actualizados cada 0,2 s.

**Mangas de viento.** Cada manga apunta hacia aguas abajo: su eje sigue el viento horizontal, con un suavizado (`lerp_angle(…, 0.3)`). Su **fuerza** vale `lift = clamp(velocidad / 7 ; 0 ; 1)`: a 7 m/s, unos 25 km/h, la manga está horizontal. Sus segmentos se enderezan cuando el viento arrecia, y ondean con `sin(tiempo × 0,012 + k) × lift`.

```gdscript
			var flap := 0.06 * sin(Time.get_ticks_msec() * 0.012 + k) * lift
```

**Humos de chimenea.** Son `CPUParticles3D`, 24 partículas por chimenea, que viven 14 s. La textura de cada bocanada es un degradado radial generado por código: ningún archivo de imagen. Las partículas suben (aire caliente), y luego la gravedad de las partículas se ajusta en cada fotograma según el viento:

```gdscript
		p.gravity = Vector3(w.x * 0.5, 0.25, w.z * 0.5)
```

Así, el humo sube ligeramente (0,25) y luego se tumba en la dirección del viento (×0,5). Su color parte de un gris claro y se desvanece hacia un gris más pálido, en la línea 40 del mismo archivo.

**Árboles.** El follaje de las coníferas se mece. El desplazamiento es proporcional al cuadrado de la altura (`k = y / 16`), a la velocidad del viento en el suelo y a las ráfagas. Cada árbol tiene su fase, derivada de su posición:

```glsl
	float sway = (0.03 * length(wind) + 0.02 * gust) * (1.0 + 0.5 * sin(TIME * 1.7 + phase));
	...
	VERTEX.xz += dir * sway * k * k * 4.0;
```

El viento en el suelo se muestrea en un único punto (`weather.wind_at()` en la posición (0 ; suelo + 10 m)) y se pasa al shader mediante un uniforme (`weather_props.gd`, líneas 92 a 95). Todos los árboles se mueven, pues, con el mismo viento: es una simplificación, registrada en los desvíos.

### 🛠️ Práctica

1. Lee la lógica de las mangas y los humos: `sed -n 84,95p game/src/world/weather/weather_props.gd`.
2. Localiza el color de los humos: `grep -n "set_color" game/src/world/weather/weather_props.gd`.

### ✏️ Ejercicio

En `weather_props.gd`, línea 40, sustituye `Color(0.75, 0.75, 0.78, 0.55)` por `Color(0.95, 0.55, 0.25, 0.55)`. El humo nace naranja y se desvanece hacia el gris pálido de la línea 41. Lanza el juego y mira las chimeneas del pueblo (vista en 1.ª o 3.ª persona; el humo se ve hasta 4 000 m). Vuelve a poner el color original después.

---

## l. Boletín meteorológico y asistente de térmica

### 🧠 Explicación

**El boletín (tecla T).** `WeatherBulletin` (`game/src/ui/weather_bulletin.gd`) resume la jornada como un informe de piloto: situación, viento por altitud, brisa, convección (intensidad, techo, base de los cúmulos, mejor franja), turbulencia, riesgos y despegues recomendados. Usa las **mismas funciones** que la física (`free_wind()`, `convection_top()`, `thermal_ms`), así que nunca contradice el vuelo.

El viento se da con `free_wind(altitud)` a 3 000, 2 000 y 1 000 m. Las direcciones se expresan en puntos cardinales con `_dir_name()`, según la convención meteorológica: el nombre indica **de dónde viene** el viento.

**Despegues recomendados.** `recommended_takeoffs()` (líneas 87 a 110) ordena los despegues con una regla sencilla:

- se calcula el viento libre a 1 500 m; si supera 2,5 m/s (unos 9 km/h), se privilegian las pendientes **de cara al viento**, con la puntuación `−cara · viento`;
- si no, se privilegian las pendientes **expuestas al sol**, con la puntuación `cara · sol`;
- se excluyen los despegues secretos, y se conservan los dos mejores cuya puntuación sea positiva. Si no hay ninguno, el boletín escribe «ninguno (quedarse en tierra)».

`cara` es la dirección hacia la que desciende la pendiente, deducida del rumbo del despegue (`heading_deg`). Un viento que llega de cara va en sentido contrario a `cara`, así que `−cara · viento` es positivo: esa es la definición de un despegue de cara al viento.

**Asistente de térmica (HUD).** `FlightHud` (`game/src/ui/flight_hud.gd`) guarda en memoria los últimos 30 segundos de vuelo: una posición cada 0,25 s, es decir, 120 puntos (líneas 128 a 135). El círculo del asistente, arriba a la derecha, muestra esos puntos **vistos desde arriba, centrados en el piloto, con el rumbo hacia arriba**, como XCTrack. Cada punto se colorea según el variómetro suavizado:

```gdscript
		var col := Color(0.3, 0.95, 0.4) if v > 0.2 else (Color(0.95, 0.4, 0.3) if v < -1.5 else Color(0.9, 0.9, 0.9, 0.6))
```

Verde por encima de +0,2 m/s, rojo por debajo de −1,5 m/s, gris entre ambos. Su radio crece con el valor absoluto del variómetro. El borde del círculo representa 80 m. Así se ve de un vistazo dónde se ha subido: la traza forma una columna de puntos verdes, y se distingue dónde está respecto a uno mismo.

La **flecha de viento** se calcula en la posición del piloto (`weather.wind_at(me)`). Apunta hacia donde sopla el viento, respecto al rumbo. El texto muestra la velocidad del viento y el techo (`convection_top()`).

### 🛠️ Práctica

1. Abre el boletín con **T** en el juego, y compara los despegues recomendados con las pendientes del preajuste.
2. Lee la regla de ordenación: `sed -n 87,110p game/src/ui/weather_bulletin.gd`.

### ✏️ Ejercicio

En `weather_bulletin.gd`, línea 90, sustituye el umbral `2.5` por `4.0`. Con el preajuste `cross_day`, el viento a 1 500 m vale unos 2,9 m/s (cálculo: 1,6 × 1,67 + 0,17 × (4,17 − 2,67) ≈ 2,9). Con el umbral de 2,5, la clasificación es «de cara al viento»; con 4,0, pasa a ser «al sol». Compruébalo abriendo el boletín: cambia la lista de despegues. Vuelve a poner `2.5` después.

---

## m. Menú meteorológico, cambio de jornada y sol

### 🧠 Explicación

**El menú.** En `game/src/ui/main_menu.gd` (líneas 124 a 142), la sección «Meteo del día» propone los seis preajustes (`WeatherPreset.all()`), la hora de salida (la lista `HOURS` de la línea 30, donde −1 significa «hora del preajuste»), la casilla «El día evoluciona», el botón del boletín y «Otro sorteo». Cada cambio llama a `_apply_weather()`:

```gdscript
func _apply_weather(new_seed: bool) -> void:
	var seed_ := Settings.weather_seed + (1 if new_seed else 0)
	Settings.set_weather(_wx.selected, HOURS[maxi(_wx_hour.selected, 0)], _wx_dynamic.button_pressed, seed_)
```

`Settings` (`game/src/core/settings.gd`, líneas 19 a 24) guarda el índice del preajuste (por defecto 1, el cross), la hora (−1 para la hora recomendada), la jornada evolutiva y la **semilla**. La semilla es el «sorteo» del día: fija las térmicas (parte f). «Otro sorteo» suma 1 a la semilla: el mismo preajuste, pero otras térmicas, otras nubes, otros detalles de turbulencia.

**Cambio de jornada.** `Settings.set_weather()` (líneas 74 a 79) emite la señal `weather_changed`. `game.gd` la recibe y llama a `_on_weather_changed()` (líneas 622 a 630). Esta función reconstruye el objeto `Weather` con `_make_weather()`, y lo pasa a todo lo que lo usa: la atmósfera de la vela (`paraglider.atmosphere`), las nubes, los indicios en el suelo, el boletín, el HUD y el sol. Solo existe un objeto meteorológico a la vez: no hay ninguna copia que sincronizar, solo referencias que actualizar.

```gdscript
func _make_weather() -> Weather:
	...
	var w := Weather.new(region, preset, Settings.weather_seed)
	w.dynamic = Settings.weather_dynamic
	w.turbulence_scale = 0.4 if Settings.accessible_flight else 1.0
	return w
```

El preajuste se recrea en cada llamada con `WeatherPreset.all()`. Cambiar su hora de salida no deja, pues, rastro en la siguiente.

**El sol.** `_update_sun()` (líneas 633 a 638) orienta la luz direccional según `sun_direction()`. Cuando el sol está bajo, `low = 1 − clamp(d.y / 0.5 ; 0 ; 1)` hace virar el color de la luz hacia el naranja y reduce su energía, de 1,15 a 0,7. La función se llama cada 2 s (`_process`, líneas 262 a 265). El sol sigue, pues, la hora de la jornada simulada, que avanza en tiempo real cuando «El día evoluciona» está marcado.

**El tick.** En cada tick de simulación, `_on_tick()` (líneas 246 a 256) llama a `weather.step(dt)`. `Weather.step()` solo actualiza las térmicas cada 0,5 s de tiempo simulado.

### 🛠️ Práctica

1. Abre el menú (Esc), cambia de preajuste y luego pulsa «Otro sorteo»: las nubes cambian, el preajuste sigue siendo el mismo.
2. Lee las funciones meteorológicas del juego: `sed -n 611,638p game/scenes/game/game.gd`.

### ✏️ Ejercicio

En `main_menu.gd`, línea 30, añade `18.0` al final de la lista `HOURS` (que queda `[-1.0, 10.0, 12.0, 14.0, 16.0, 18.0]`). Aparece una opción «18:00» en el menú. A las 18 h, el factor diurno vale 0,5 y el sol está bajo: su elevación vale 62 × sin(π × 12 / 14) ≈ **27°**. Lanza el juego, elige 18:00 y mira la luz del atardecer. Quita `18.0` después.

---

## n. Pruebas del Hito 3 y herramienta de capturas

### 🧠 Explicación

El hito añade **21 verificaciones** en `game/tests/test_weather.gd`. Las lanza `game/tests/test_runner.gd`, a continuación de las 50 del Hito 2. Cada verificación compara un valor medido con un objetivo, con una tolerancia. La siguiente tabla enumera las nueve pruebas y lo que demuestra cada verificación.

| Prueba | Verificaciones | Qué demuestran |
|---|---|---|
| `test_gradient` (1) | viento a 2 m inferior a 0,8 veces el viento a 30 m | el gradiente cerca del suelo |
| `test_diurnal` (2) | térmicas a las 10 h inferiores a la mitad de las de las 14 h; techo que sube | el ciclo diurno |
| `test_thermals_exist_and_deterministic` (4) | más de 15 térmicas activas a las 14 h; misma semilla, mismo aire; otra semilla, otra jornada; ningún disparador sobre el lago | los disparadores y el determinismo |
| `test_thermal_profile` (3) | núcleo superior a 1,5 m/s a media altura; descendencia a 1,6 radios; nada por encima del techo | el perfil vertical y radial |
| `test_ridge_lift` (2) | ascendencia superior a +1 m/s de cara a la pendiente; rotor inferior a −1 m/s detrás de la cresta | la ascendencia dinámica y el rotor |
| `test_venturi_and_foehn` (2) | venturi superior a ×1,25 en algún lugar; foehn con convección ahogada y lenticulares | el venturi y el foehn |
| `test_turbulence` (2) | el aire se mueve en el tiempo (variación superior a 0,5 m/s); la calma es más calmada que la cola de frente | la turbulencia y la hipótesis de Taylor |
| `test_clouds` (3) | más de 3 cúmulos a las 15 h; todos en la base de los cúmulos; ninguna nube en térmicas azules | las nubes |
| `test_flight_in_thermal` (2) | dar vueltas 60 s hace subir más de 50 m; el mismo viraje fuera de la térmica hace bajar más de 60 m | el acoplamiento con el vuelo, criterio del hito |

**El recuento.** 1 + 2 + 4 + 3 + 2 + 2 + 2 + 3 + 2 = **21**. Con las 50 verificaciones anteriores, `tools/run_tests.sh` muestra **71 test(s), 0 échec(s)**.

**La herramienta de capturas.** La opción `--shots` lanza `_run_shots()` (`game.gd`, líneas 551 a 602). La escena fija la jornada de cross a las 14 h 30, la semilla 3, y luego guarda estas imágenes:

- `w0_bulletin`: el boletín;
- `w1_village`: el pueblo, visto de lejos;
- `0_launch_ready` y `1_takeoff`: la vela extendida, y luego el despegue desde el Cumulus;
- `2_view_<n>`: las cuatro vistas de vuelo;
- `3_turn`: un viraje con el freno derecho;
- `4_collapse`: un colapso a la izquierda;
- `5_sky_overview`: una vista general del cielo, con los cúmulos y sus sombras.

La escena muestra también la media de imágenes por segundo en vuelo («SHOTS IPS moyen en vol»).

### 🛠️ Práctica

1. Lanza las pruebas: `tools/run_tests.sh`. Debes leer **71 test(s), 0 échec(s)**, con la línea de cabecera «Jalon 3 : aérologie et météo».
2. Haz las capturas, desde la raíz del repositorio:

   ```bash
   mkdir -p "$PWD/captures/hito3"
   tools/godot.sh --path game -- --shots="$PWD/captures/hito3"
   ```

   Como en el Hito 2, usa una ruta absoluta. El navegador integrado no permite juzgar el render ni los IPS: usa esta herramienta.

### ✏️ Ejercicio

Cuenta las verificaciones de la prueba: `grep -c "check.call" game/tests/test_weather.gd` debe mostrar **21**. Después, añade justo después de la línea 37 (en `test_gradient`) la línea siguiente:

```gdscript
	check.call(true, "ejercicio : verificación de control")
```

Relanza `tools/run_tests.sh`: debes leer **72 test(s), 0 échec(s)**. Quita la línea después y comprueba que vuelve a 71.

---

## ✅ Resumen

Al terminar el Hito 3, sabes:

- explicar de dónde viene la **ascendencia** (sol, suelo que se calienta, aire caliente más ligero), el **techo**, la **base de los cúmulos**, la **inversión**, las **brisas** de valle y de ladera, el **rotor**, el **venturi** y el **foehn**;
- justificar un **modelo analítico determinista** frente a una simulación de fluidos, y sus tres consecuencias (determinismo, multijugador, pruebas);
- describir un **preajuste**, el **ciclo diurno** (`hour()`, `sun_direction()`, `diurnal()`, `convection_top()`) y añadir una jornada tipo;
- calcular el **gradiente logarítmico** del viento y su proporción entre dos alturas, describir la **cizalladura**, la **brisa de valle** sobre relieve suavizado, la **ascendencia dinámica** y el **rotor**, y el muestreo del **venturi**;
- modelar la **turbulencia** como un ruido congelado arrastrado por el viento (**hipótesis de Taylor**), y las **ráfagas**;
- explicar los **disparadores** ponderados (`bsearch`), el **ciclo de vida** de una térmica (burbuja, columna, burbuja desprendida) en ecuaciones, su **perfil** vertical y radial, su **deriva** con el flujo real, la **descendencia** compensatoria y el **determinismo por semilla** (`hash`);
- muestrear el viento **por panel** una vez por tick, explicar por qué la térmica «empuja hacia fuera», y poner una vela **en equilibrio con la masa de aire**;
- describir el **centrado** de una térmica y relacionarlo con la técnica real;
- representar un **cúmulo** por su edad, su crecimiento y su disipación, dibujarlo en **bocanadas** dentro de un MultiMesh, y escribir un shader de **base plana**;
- pintar **sombras de nubes** en una imagen vista desde arriba, y leerlas en el shader del terreno;
- hacer visible el viento: mangas, humos, árboles que se mecen;
- producir un **boletín** y unos **despegues recomendados** a partir del mismo modelo que la física, y un **asistente de térmica** en el HUD;
- escribir **21 verificaciones** de aerología, entre ellas «dar vueltas hace subir», y producir capturas automáticas.

**Las decisiones tomadas** figuran en [decisiones-tecnicas.md](decisiones-tecnicas.md) (ADR-021 y ADR-022): el modelo aerológico, y después el render de la meteorología. Las correcciones están en [CHANGELOG.md](../CHANGELOG.md).

## ➡️ Próximo hito

**Hito 4 — Hike & Fly completo.** Hasta ahora, caminar y volar son dos modos sucesivos. En el Hito 4, la partida se convierte en un ciclo completo: caminar hasta un despegue, volar en el aire que acabamos de modelar, aterrizar y volver a pie. El modelo de viento y de térmicas no cambia; el tema pasan a ser las transiciones y el seguimiento de la jornada.

**Criterio de validación del cliente**: ver el pliego de condiciones, parte D.
