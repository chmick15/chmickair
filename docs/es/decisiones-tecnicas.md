# Decisiones técnicas (ADR)

> Cada decisión importante se registra aquí en forma de **ADR** (*Architecture Decision Record*): el contexto, la decisión y sus consecuencias. Una decisión nunca se borra: si cambia, se añade un nuevo ADR que la sustituye («Sustituida por ADR-0xx»).
>
> Estado: Hito 4 — 12/11/2026.

---

## ADR-001 — Motor y lenguaje: Godot 4.7.2 + GDScript

**Contexto.** Motor impuesto: Godot 4.7.2. Hay que elegir el lenguaje de script. El juego debe exportarse al navegador.

**Decisión.** **GDScript** para todo el código.

**Por qué.**
- **C# no se exporta a la Web** en Godot 4 (limitación conocida del motor). Queda descartado.
- Las **GDExtension (C++/Rust)** funcionan en la Web solo con las plantillas «dlink», más pesadas y frágiles (Safari). Dejamos esa puerta abierta para más adelante, únicamente si un cálculo preciso (p. ej. la vela) resulta demasiado lento.
- GDScript está integrado, itera rápido y es legible para una documentación en forma de curso.

**Consecuencias.** El código debe ser económico en cálculo (sin asignaciones dentro de los bucles críticos, `PackedArray`, tipado estático en todas partes: el tipado acelera GDScript).

---

## ADR-002 — Renderizado: renderer «Compatibility» (WebGL 2) en todas partes

**Contexto.** Godot 4 tiene tres renderers: Forward+, Mobile y Compatibility. En la Web, **solo existe Compatibility (WebGL 2)**. Tu Mac usa Forward+ por defecto en el editor.

**Decisión.** El proyecto usa **Compatibility en todas las plataformas**, incluido el editor.

**Por qué.** Lo que ves en el editor del Mac es exactamente lo que verán los jugadores en Chrome, Safari y, más adelante, en el iPhone. Sin sorpresas al exportar.

**Consecuencias.** No hay SDFGI, SSAO, niebla volumétrica ni sombras muy avanzadas. El realismo vendrá de **shaders a medida** (terreno, cielo, nubes, agua), de una buena dirección de la luz y de la neblina atmosférica. Esto también garantiza la fluidez.

---

## ADR-003 — Exportación Web sin hilos

**Decisión.** Exportación Web **de un solo hilo** (`variant/thread_support=false`).

**Por qué.** La versión con múltiples hilos exige cabeceras HTTP especiales (COOP/COEP) que muchos alojamientos gratuitos no permiten, y da problemas en Safari/iOS. Sin hilos, el juego se ejecuta **en cualquier parte**, incluso desde itch.io o un alojamiento estático gratuito.

**Consecuencias.** Todo funciona en un único núcleo: hay que mantener la simulación ligera (ver ADR-009). Se reevaluará en el Hito 8.

---

## ADR-004 — Simulación de paso fijo a 120 Hz, separada de la visualización

**Contexto.** La física debe ser independiente de la frecuencia de imágenes (requisito B.6).

**Decisión.** Un reloj propio, `SimClock` (autoload, `src/core/sim_clock.gd`):
- la simulación avanza por ticks de **exactamente 1/120 s**, con un acumulador (método «Fix Your Timestep!»);
- la visualización corre a la velocidad de la pantalla e **interpola** entre los dos últimos estados (`SimClock.alpha`);
- protección: **12 ticks máximo por imagen** (si no, el juego se «congela» cuando el ordenador va lento);
- pausa y cámara lenta/rápida (`time_scale`) previstas para las repeticiones y el modo escuela.

**¿Por qué 120 Hz?** Una vela de parapente tiene movimientos pendulares (~1 Hz) y de cabeceo rápidos (3–5 Hz); 120 Hz da un margen cómodo para una integración estable, a un coste reducido.

**¿Por qué no `_physics_process` de Godot?** Queremos controlar nosotros el tiempo (pausa, repetición, sincronización en red) y **no depender del motor físico** de Godot para el vuelo. El motor físico de Godot servirá solo para las colisiones del personaje a pie.

**Verificado por las pruebas:** 10 s de juego a 30, 60, 144 o 47,3 IPS dan el mismo número de ticks y un estado idéntico bit a bit.

---

## ADR-005 — Determinismo

**Decisión.**
- Código de simulación en `src/sim/`: **clases puras** (`RefCounted`), sin nodos, sin renderizado y sin leer entradas directamente.
- Aleatoriedad **siempre con semilla** (`RandomNumberGenerator` con `seed`), nunca `randf()` global.
- Nunca el delta de imagen dentro de la simulación, solo `SimClock.DT`.

**Límite honesto.** En una misma plataforma, el resultado es reproducible bit a bit. Entre plataformas (navegador frente a Mac nativo), las funciones matemáticas (`sin`, `exp`…) pueden diferir en el último bit. Por eso las repeticiones/fantasmas (después de la v1) guardarán las **entradas + una instantánea del estado cada pocos segundos** para resincronizarse. El multijugador (Hito 7) seguirá la misma lógica.

---

## ADR-006 — Terreno: MDT real + procedural, en teselas con carga progresiva

**Decisión.**
- **Lugares reales** (Annecy, Gijón…): relieve procedente del **Copernicus DEM GLO-30** (30 m de resolución, gratuito, de uso libre con atribución: mejor que el SRTM histórico). Bosques, lagos, carreteras y ciudades desde **OpenStreetMap** (licencia ODbL, con atribución).
- **Lugares ficticios**: relieve **procedural** (ruido `FastNoiseLite` con semilla fija), como el valle del Hito 0.
- Una **herramienta Python fuera de línea** (`tools/`) convertirá estos datos en **teselas de altura de 16 bits**; el juego solo lee ese formato, sea real o ficticio.
- En el juego: terreno dividido en **teselas**, **LOD por distancia** (menos triángulos al fondo), **carga progresiva** (solo se carga lo que rodea al jugador) y detalle procedural añadido en el renderizado.

**Tamaño de una región: 24 × 24 km** (576 km²).
- Suficiente para un cross real (triángulo de 50–70 km, o ida y vuelta por el valle).
- Una región = ~800 × 800 puntos de altitud a 30 m ≈ 1,3 Mo: muy ligera para el navegador y para el futuro móvil.
- Precisión: las coordenadas 3D de Godot son de 32 bits; a 12 km del origen, la precisión sigue siendo ~1 mm, así que no hay temblor. Más allá, está previsto un **recentrado del origen** (*floating origin*).
- Las montañas más allá de la región se muestran como un «decorado de horizonte» muy simplificado.

**Hito 0**: una única malla procedural de 8 × 8 km (256 × 256 celdas) para validar el renderizado. El sistema de teselas llega en el Hito 1.

---

## ADR-007 — Assets: gratuitos CC0, procedural primero

**Decisión.**
- **Procedural como prioridad** (terreno, cielo, árboles sencillos, vela): nada que descargar, peso mínimo.
- Si no, solo assets **CC0**: Kenney, Quaternius, Poly Haven, ambientCG, sonidos CC0 (Freesound filtrado por CC0).
- Formatos: modelos **glTF (.glb)**, sonidos **OGG**, texturas ≤ 1024 px, compresión GPU activada para escritorio **y** móvil (ETC2/ASTC).
- Cada asset importado se registra en `docs/CREDITS.md` (fuente + licencia), incluso si es CC0.

---

## ADR-008 — Organización del repositorio

```
chmickair/
├── game/                  ← el proyecto Godot (res://)
│   ├── project.godot
│   ├── export_presets.cfg ← preajuste de exportación «Web»
│   ├── scenes/            ← escenas (.tscn) y sus scripts
│   ├── src/
│   │   ├── core/          ← reloj de simulación, ajustes (autoloads)
│   │   ├── sim/           ← simulación PURA: vuelo, meteorología… (sin nodos)
│   │   ├── world/         ← terreno, visuales, cámaras
│   │   └── ui/            ← interfaces, HUD
│   ├── shaders/
│   ├── i18n/              ← traducciones (strings.csv: fr, en, es)
│   ├── assets/            ← modelos, sonidos, texturas (CC0)
│   └── tests/             ← pruebas automáticas sin ventana
├── tools/                 ← scripts: exportación Web, servidor local, pruebas
├── docs/                  ← documentación FR + ES (curso)
└── build/                 ← exportaciones (ignorado por Git)
```

**Regla de oro:** `src/sim/` nunca depende de la escena. Así, la física y la meteorología son **comprobables**, **deterministas** y **reutilizables** por la red y las repeticiones.

El proyecto Godot está en `game/` (y no en la raíz) para que Godot no importe la documentación ni las herramientas.

---

## ADR-009 — Objetivos de rendimiento

| Objetivo | Meta |
|---|---|
| MacBook M1 Pro, Chrome/Safari | **60 IPS** estables (120 si la pantalla lo permite), calidad «alta» |
| Simulación (física + meteorología) | **≤ 3 ms por imagen** (presupuesto vigilado desde el Hito 2) |
| iPhone Safari (Hito 9) | 30–60 IPS con calidad adaptativa |
| Descarga | hoy **38 Mo** (unos 10 Mo comprimidos en el servidor) |

**Retorno del cliente J0: 30 IPS en la pantalla Retina del MacBook.** Una pantalla Retina a pantalla completa hace que el navegador renderice unos 7,7 millones de píxeles (3456 × 2234), frente a 3,1 M en nuestras pruebas. La GPU se satura y, como el navegador se sincroniza con la pantalla, una imagen apenas demasiado lenta cae de 60 a 30 IPS. Respuesta aplicada:
- **Calidad adaptativa automática** (autoload `Quality`, `src/core/quality.gd`): la 3D se renderiza a una fracción de la resolución (100 % → 50 %, por escalones) y el HUD sigue nítido. Cada segundo, si los IPS < 54, se baja un escalón (dos por debajo de 36); si se mantienen ≥ 58,2 durante 4 s, se sube un escalón. Si una subida hace caer los IPS, ese escalón queda prohibido (sin oscilación).
- Arranque al 75 % en pantallas de alta densidad, 100 % en otro caso.
- MSAA ×2 solo en el escalón más alto; sombras del sol: 2 cascadas hasta 2 km, mapa de sombras de 2048 px.
- Tecla **Q**: auto / alta / media / baja. Diagnóstico en el navegador: atributo `data-chmickair` del `<body>`.

Medios: resolución 3D adaptativa, LOD, MultiMesh para la vegetación (un bosque = 1 sola llamada de dibujo), sombras limitadas en distancia, ajustes gráficos completos (Hito 8). Vía posterior: compilar una plantilla Web ligera (sin los módulos innecesarios) para reducir la descarga.

---

## ADR-010 — Alojamiento gratuito (por cerrar en el primer despliegue)

- **GitHub Pages no sirve** mientras el repositorio sea privado (hace falta una suscripción de pago).
- Recomendación: **itch.io** (pensado para juegos Web, con página privada o borrador posible) y/o **Cloudflare Pages** (gratuito, funciona con un repositorio privado, compresión automática).
- Estos servicios piden una cuenta a tu nombre: **tú** la crearás cuando queramos publicar; mientras tanto, probamos en local (`tools/serve_web.py`).
- Multijugador: la elección se documenta en el Hito 7 (vía principal: WebRTC entre pares + servidor de señalización gratuito).

---

## ADR-011 — Idiomas

- Interfaz: sistema de traducción de Godot, archivo `game/i18n/strings.csv` con una columna por idioma (`fr`, `en`, `es`). Añadir un idioma = añadir una columna.
- Idioma detectado automáticamente desde el navegador; tecla **L** para cambiarlo.
- Documentación: francés + español.

---

## ADR-012 — Método de documentación

- Un documento por hito, en **FR** (`docs/fr/`) y **ES** (`docs/es/`), siempre en tres bloques: **Explicación → Práctica → Ejercicio**.
- Redactado por un **subagente dedicado** (modelo ligero) al final de cada hito, y revisado por la sesión principal.
- Correcciones: el documento afectado se **actualiza directamente** (siempre refleja el estado real del código) **y** se añade una línea a `docs/CHANGELOG.md` (trazabilidad).

---

## ADR-013 — Primera región: ficticia y procedural (Hito 1)

**Decisión.** La primera región jugable es el **Valle del Mickair**, ficticio, generado por `game/src/world/gen/region_generator.gd` (semilla fija), y no un sitio real.

**Por qué.** No hay datos que descargar ni licencias que gestionar para validar toda la cadena (relieve → senderos → marcha → mapa); control total del relieve para que sea jugable (lago, pueblos en el fondo, despegues orientados hacia el valle). El formato de datos es **el mismo** que el previsto para los sitios reales (ADR-006): conectar Annecy o Gijón equivale a producir los mismos archivos a partir del MDT Copernicus.

**Región.** 24 × 24 km, malla de 25 m (961 × 961 puntos), fondo de valle de 450 a 680 m, cumbres de hasta 3 090 m, lago a 452 m, 2 pueblos, 2 aterrizajes, 3 cumbres, 6 despegues de los que 2 son secretos, 10 senderos señalizados (≈ 51 km).

---

## ADR-014 — «Cocción» de las regiones fuera de línea

**Decisión.** Una herramienta (`tools/bake_region.sh` → `game/tools/bake_region.gd`, sin ventana) calcula una vez por todas y escribe en `game/data/regions/<id>/`:

| Archivo | Contenido |
|---|---|
| `heights.f32` | altitudes, 961² flotantes de 32 bits (3,7 Mo) |
| `far.f32` | relieve lejano ±48 km, malla de 400 m |
| `forest.u8` | densidad de bosque de 0 a 255 por punto (claros, pasillos de senderos) |
| `region.json` | metadatos, lugares (anclados al relieve), senderos (puntos cada 20 m) |
| `map.webp` | mapa sombreado (fondo del mapa en juego) |

- Lugares «anclados»: cumbre = punto más alto cercano; despegue = pendiente de 17-32° orientada hacia el valle, lo más cerca posible de la altitud prevista; pueblo a orillas del lago = orilla plana.
- Senderos trazados por **A\*** (`AStarGrid2D`, malla de 50 m) con un coste que crece con el cuadrado de la pendiente → rodean, suben en zigzag; luego suavizado de Chaikin y remuestreo.
- El juego solo lee estos archivos: región cargada en unos 0,5 s en Mac.
- Un test verifica que los archivos cocidos coinciden con el generador (si no: volver a cocer).

---

## ADR-015 — Terreno en teselas con LOD + faldones

- 15 × 15 teselas de 64 celdas (1,6 km). LOD 0 a 4 (25 m → 400 m) según la distancia a la cámara (umbrales 2,4 / 4,8 / 9 / 15 km), teniendo en cuenta la altura de vuelo. Como máximo 3 teselas se reconstruyen por imagen.
- **Faldones** verticales bajo los bordes de las teselas: ocultan las grietas entre LOD distintos, sin cálculos complicados.
- En LOD 0, la malla coincide exactamente con `Heightfield.height_at()` (mismo corte de las celdas en triángulos): los pies tocan el suelo.
- Relieve lejano en una sola malla; bosque en un MultiMesh por tesela, oculto a partir de 7 km.
- Medición nativa (banco de pruebas `-- --bench`, panorámica desde el Despegue del Cumulus, calidad máxima): **145 IPS** (techo de la pantalla), ~220 000 triángulos de terreno.

---

## ADR-016 — Modelo de marcha

- **Velocidad: función de Tobler** `v = 6·exp(−3,5·|pendiente + 0,05|)` km/h (5 km/h en llano, ~1,8 km/h al 17°); ×0,75 fuera de sendero; ×1,8 corriendo; multiplicador de modo: realista ×1, rápido ×3, exprés ×8.
- **Pendiente > 45°**: infranqueable subiendo fuera de sendero (los senderos señalizados siempre son transitables).
- **Fatiga (opcional)**: reserva de energía; ~1 800 m de D+ con una mochila de 8 kg para vaciarla; más deprisa corriendo o con una mochila pesada; se recarga parado en ~8 min; por debajo del 30 %, la velocidad baja hasta ×0,45.
- **Tiempos de los paneles**: norma DIN 33466 (4 km/h, 300 m/h de subida, 500 m/h de bajada), como en los clubes alpinos. Más prudente que Tobler: es normal, los paneles cuentan con margen.
- Caminante = simulación pura a 120 Hz (`src/sim/walker.gd`), probada: A → B Saint-Aile → Despegue de los Alpages alcanzado en 1 h 35 simuladas.

---

## ADR-017 — Teclas: posición física para caminar, letra para el resto

- Desplazamientos por la **posición física** de las teclas: W A S D en QWERTY = Z Q S D en AZERTY, sin ajustes.
- Otras acciones (M mapa, F sendero, V vista, G calidad…): **letra impresa Y posición física**, porque algunos navegadores o herramientas solo envían una de las dos.
- La ayuda en pantalla muestra las letras del teclado del jugador (`DisplayServer.keyboard_get_label_from_physical`).
- La tecla de calidad pasa de **Q a G** (Q sirve para caminar en AZERTY).
- Mando: stick izquierdo para caminar, stick derecho para mirar, A para correr, Y para seguir un sendero, Start para el menú, Select para el mapa.

---

## ADR-018 — Dirección artística objetivo: el nivel visual de Ridge & Thermal

**Contexto.** Validación del Hito 1: el cliente confirma que todo funciona y pide que los gráficos se mejoren después «al estilo de Ridge & Thermal». El escenario actual (colores calculados, primitivas) es solo una base: aún no corresponde al realismo estilizado buscado.

**Decisión.** Ridge & Thermal pasa a ser la **referencia visual** del proyecto: relieve fotorrealista visto desde el cielo, luz y atmósfera creíbles, cielo y cúmulos convincentes, vela detallada. La mejora se hace **progresivamente**: cada hito aporta la parte visual de su tema, siempre dentro de las restricciones del proyecto (navegador WebGL 2, 0 €, fluido en M1 y luego iPhone).

| Cuándo | Mejora visual prevista |
|---|---|
| Hito 2 (vuelo) | Vela 3D detallada (cajones, líneas, deformación según la aerodinámica), piloto y silla; cielo con dispersión atmosférica (color según el sol, bruma azulada lejana) |
| Hito 3 (meteo) | Cúmulos volumétricos «ligeros» (impostores iluminados, sombras en el suelo), humos, banderolas, vegetación animada |
| Hitos 4-5 | Suelo texturizado: mezcla de texturas CC0 (hierba, roca, pedrera, nieve) según pendiente y altitud, detalle cercano (hierba, rocas); árboles en impostores más realistas; **ortofotos libres** para los sitios reales (IGN BD ORTHO en Francia, PNOA en España, Sentinel-2 sin nubes en otros lugares) |
| Hito 8 (pulido) | Agua con reflejos, luz de final de tarde, halo (glow), ajustes gráficos completos de «bajo» a «ultra» |

**Límite honesto.** El navegador (WebGL 2, renderer Compatibility) no permite todos los efectos de un juego nativo (sin iluminación global ni niebla volumétrica del motor). El resultado buscado pasa por shaders a medida y «trucos» clásicos de videojuego (impostores, texturas precalculadas, bruma calculada). Objetivo: la misma sensación vista desde el cielo, no una copia píxel a píxel. El estilo seguirá siendo **original**: nos inspiramos en el nivel de calidad, no reproducimos sus recursos.

**Validación.** Cada mejora visual se mostrará al cliente con una captura antes / después.

---

## ADR-019 — Modelo de vuelo del parapente (Hito 2)

**Decisión: dos cuerpos rígidos + suspentaje, integrados en XPBD.**

- **Vela**: cuerpo rígido de 3,9 kg *pesados* pero ~11,5 kg *inerciales* (el aire encerrado en los cajones se mueve con ella sin pesar: es lo que produce las caídas típicas). Arco de círculo reconstruido a partir de la envergadura a plano (11 m) y la proyectada (8,8 m); 8 paneles, cada uno con su propia incidencia calculada sobre la velocidad local (traslación + rotación + viento). Balanceo, guiñada, virajes, pérdida asimétrica y barrenas **emergen** de ese cálculo.
- **Piloto**: cuerpo rígido de 81 kg, resistencia de 0,62 m² (piloto + silla + ~300 m de líneas), desplazamiento lateral de la silla de ±20 cm.
- **Suspentaje**: 6 restricciones de distancia **unilaterales** (una línea tira, no empuja): en cierre frontal, el piloto cae realmente bajo la vela. Longitudes recalculadas **exactamente** para cada reglaje (acelerador, frenos); si no, la geometría sería incoherente.
- **Integración XPBD** (Müller et al., 2020): 5 subpasos por tick (600 Hz), estable incluso con líneas casi inextensibles.
- **Origen flotante recentrado en cada paso**: imprescindible. Los Vector3 de Godot son de 32 bits; a 64 m del origen, el redondeo bastaba para mantener un falso cabeceo (descubierto en el calibrado).
- **Comandos con velocidad limitada**: frenos 2,5 recorridos/s (mano), acelerador 1 recorrido/s (pie). Un comando instantáneo «teletransportaba» el suspentaje.

**Calibrado (Windastur Bio M, EN-B ligera)** — `tools/calibrate_flight.sh`:

| Ajuste | Simulado | Ficha |
|---|---|---|
| Brazos arriba | 38,8 km/h, caída 1,16 m/s, finura 9,2 | 38 km/h, finura 9,0 |
| Frenos 35 % (caída mínima) | 31,6 km/h, 1,02 m/s | 1,1 m/s |
| Acelerador a fondo | 52,4 km/h, 2,15 m/s, finura 6,7 | 51 km/h |
| Pérdida | ~65 % de freno | — |
| Viraje freno 30 % / 50 % | 360° en ~16 s / ~9 s | 12-18 s / 7-10 s |

Parámetros «agrupados» asumidos y documentados en `wing_spec.gd`: amortiguamientos, eficacia lateral de un freno solo (`brake_asym_lift`), momento de salida de pérdida, amortiguamiento pendular (`PENDULUM_DAMPING`). Representan efectos reales (deformación del tejido, aire arrastrado, resistencia de las líneas) que no se modelan uno a uno.

**Incidentes** (desactivables): cierre de un panel cuando su incidencia (filtrada durante 0,15 s) baja de −3,4°, propagación a los vecinos, reapertura más rápida frenando (bombeo). Verificado: cierre al 30/50/70 % → viraje de 20-130° y vuelta al vuelo; pérdida mantenida → salida espontánea en 3,4 s con las manos arriba. Los verdaderos **procedimientos** funcionan porque actúan sobre las mismas magnitudes físicas.

**Despegue**: inflado simplificado (ángulo de la vela 0 → 80°, momento aerodinámico frente a la gravedad, sobrepaso si no se frena), luego física completa durante la carrera; el piloto se aligera a medida que la vela sustenta. Una **asistencia en tierra** (desactivable más adelante, modo escuela) frena si la vela supera al piloto. **Aterrizaje**: impacto vertical y velocidad sobre el suelo medidos; duro por encima de 3 m/s o 27 km/h, choque por encima de 5,5 m/s.

**Límites conocidos (a tratar en los hitos siguientes)**: todavía no se modelan en detalle la corbata ni el torsión; la barrena plana existe pero es poco realista; velocidad de pérdida algo alta (~29 km/h en lugar de ~24).

---

## ADR-020 — Cielo, sonidos y cámaras del vuelo

- **Cielo**: el cielo «físico» de Godot (PhysicalSkyMaterial) se muestra **negro** con el renderer Compatibility (WebGL): conservamos el cielo procedural ajustado a mano (cénit azul profundo, horizonte lechoso, halo del sol) + neblina con difusión solar (`fog_sun_scatter`) para la perspectiva aérea.
- **Sonidos generados por código** (ningún archivo): una sinusoide de 1 s en bucle, reproducida más o menos rápido, da todas las notas del **variómetro** (pitidos de 700 Hz + 120 Hz por m/s, cadencia creciente, umbral de +0,1 m/s, alarma grave por debajo de −2,5 m/s); un ruido filtrado da el **viento relativo** (volumen ∝ velocidad del aire, + chasquido del tejido al cerrarse).
- **Cámaras**: en 3.ª persona (órbita), persecución (sigue la trayectoria suavizada), 1.ª persona (en la silla), espectador libre (rueda para avanzar): tecla V.
- Herramienta de desarrollo: `tools/godot.sh --path game -- --shots=<carpeta>` graba capturas de cada vista en vuelo (el navegador integrado, limitado cuando no está en primer plano, no permite juzgar el render ni los IPS).

---

## ADR-021 — Modelo aerológico (Hito 3)

**Decisión: un campo de viento analítico y determinista**, función pura de (preajuste, semilla, tiempo, posición) — sin simulación de fluidos (demasiado costosa en el navegador). Es también lo que hace que el tiempo sea **compartible en multijugador** (Hito 7): basta transmitir el preajuste, la semilla y la hora.

El viento en un punto = suma de componentes físicas (`src/sim/weather/weather.gd`):

| Componente | Modelo |
|---|---|
| Viento meteorológico | dirección + velocidad a 3 000 m; giro con la altura (cizalladura) |
| Gradiente | ley logarítmica u(z) = u₁₀·ln(z/z₀)/ln(10/z₀), rugosidad z₀ = 0,3 m |
| Brisa de valle | sube la pendiente del relieve suavizado a 2 km, por la tarde, bajo 800 m sobre el suelo |
| Brisa de ladera | sube las vertientes soleadas, unas decenas de metros |
| Ascendencia dinámica / rotor | w = 0,7 · (viento · pendiente) · e^(−suelo/180 m) |
| Venturi | ×1,6 máx. cuando el relieve estrecha el viento a ambos lados (±700 m) |
| Foehn | rotores ×2,2, turbulencia ×1,6, lenticulares |
| Turbulencia | ruido 3D congelado arrastrado por el viento (hipótesis de Taylor), más fuerte cerca del suelo, a sotavento y en el borde de las térmicas; ráfagas lentas ±15 % |

**Térmicas** (`thermal_field.gd`): ~170 disparadores sorteados al cargar, ponderados por la aptitud del suelo para calentarse (pendiente al sol, roca, campos; pocos en bosque, ninguno en agua ni nieve). Cada disparador tiene un ciclo de 15-30 min: **burbuja** que sube, **columna** alimentada, y luego **burbuja desprendida** que termina de subir. Perfil: núcleo gaussiano (4 m/s en el núcleo para un día de «2,8 m/s») + anillo descendente; débil cerca del suelo, máximo hacia la mitad de la altura, nulo por encima del techo; ligera aspiración bajo el cúmulo. Cada columna **deriva con el flujo real** (viento + brisas) que atraviesa — corregido tras una prueba en la que el piloto «salía» de una columna que solo derivaba con el viento meteorológico. Descendencia general entre las térmicas (conservación de la masa).

**Ciclo diurno**: sol (acimut y altura según la hora), fuerza de las térmicas nula antes de las 9 h, máxima de 13 h a 16 h; techo que sube 600 m entre las 10 h y las 15 h; la luz del sol sigue la hora y enrojece por la tarde. Opción «el día evoluciona» o hora fija.

**Preajustes**: mañana azul, día de cross, cielo de tras-frente, día de brisa, foehn del sur, calma total.

**Acoplamiento con el vuelo**: el viento se muestrea **una vez por tick** en 10 puntos (8 paneles, centro, piloto): cada semiala siente su propio aire, de ahí la «térmica que empuja hacia fuera», muy real (la semiala interior sustenta más y abre el viraje). Coste: ~1 200 evaluaciones/s.

**Verificado por pruebas**: gradiente, ciclo diurno, determinismo, perfil de las térmicas, sustentación con viento y rotor a sotavento, venturi, foehn, turbulencia, nubes, y «enrollar una térmica hace subir» (+59 m en 60 s con un piloto que recentra, frente a −102 m para el mismo viraje en aire en calma).

**Ajustes de realismo hechos durante el calibrado**: anillo descendente reducido a ~−0,8 m/s; turbulencia de fondo reducida (si no, colapsos demasiado frecuentes para una EN-B en un día «normal»); puesta en vuelo en equilibrio con la masa de aire (incluido el viento vertical).

---

## ADR-022 — Renderizado de la meteorología

- **Cúmulos**: 9-14 bocanadas (esferas de baja resolución) por nube, base plana (el shader aplana bajo la base), iluminación propia (cima blanca del lado del sol, base gris); todas las nubes = **un MultiMesh** (1 llamada de dibujo). Nacen cuando su térmica alcanza el techo, crecen, se disipan tras el corte de la térmica y se van con el viento.
- **Sombras de las nubes**: imagen de 512² vista desde arriba, repintada cada 2 s (desplazada según el sol), leída por el shader del terreno — sin cálculo costoso por píxel.
- **Lenticulares** (foehn): lentes aplanadas e inmóviles.
- **Indicios en el suelo**: mangas de viento orientadas y infladas según el viento real (y que ondean), humos de chimenea (partículas CPU, textura radial generada) tumbados por el viento, árboles que se mecen (shader del follaje).
- **Boletín** (tecla T o menú): viento por altitud, brisa, térmicas, techo, nubes, turbulencia, riesgos, despegues recomendados. Solo se recomienda un despegue que se puede hacer con el **viento al nivel del suelo** del lugar (viento a 2 m, brisas del punto incluidas, mismos umbrales que el despegue); de cara al viento si lo hay, si no al sol de la tarde. Con föhn: ningún despegue recomendado, «Vuelo desaconsejado: foehn» (v17). Al despegar (E) con föhn se pide confirmación («¿Despegar igualmente?», segunda pulsación en 8 s): desaconsejado, no prohibido.
- **HUD**: asistente de térmica (traza de los últimos 30 s coloreada por el variómetro, rumbo arriba, como XCTrack), flecha y fuerza del viento, techo.
- Modo accesible: turbulencia ×0,4.

---

## ADR-023 — Bucle Hike & Fly, objetos y progresión (Hito 4)

- **Objetos** (`src/sim/items/`) en tres familias (pliego B.3): **utilitarios** que reaparecen 15 min después de haberlos recogido (cantimplora +40 % de energía, barrita +20 %, cordino, batería); **colección** única (11 recuerdos escondidos cerca de lugares notables, a menudo fuera de sendero, más la insignia de las tres cumbres); **monedas** (una cada ~600 m de sendero, +3 en la primera visita a una cumbre, +2 por cada despegue secreto descubierto, +2 por cada aterrizaje preciso a menos de 40 m de la manga de viento).
- **Material** que cambia realmente el juego: zapatillas (fuera de sendero ×0,85 en lugar de ×0,75), bastones (−15 % de fatiga en subida), **crampones** (imprescindibles por encima de 2 700 m: sin ellos, la nieve bloquea, incluido el sendero de la Cumbre del Cumulus), arnés ligero (−2 kg), forfait del teleférico.
- **Mochila**: modo simple (ilimitado) o limitado a 16 kg con el material de vuelo incluido (8,5 kg de base); el peso real de la mochila alimenta la fatiga del Hito 1.
- **Personajes** (`src/sim/npc/npcs.gd`): Lucie (Mickair Shop, Saint-Aile: tienda), Marcel (pastor, alpage: misión de la campana → 10 monedas + mapa de térmicas + despegue secreto revelado), Anna (refugio de la Brisa: batería → 4 monedas, cordino → revela La Cornisa). Lógica pura (opciones → acciones → mensajes), probada.
- **Teleférico** Saint-Aile → Cumulus (5,7 km, 1 360 m de D+, 8 m/s, ~12 min, ×6 con Mayús): pilones cada 700 m, más pilones añadidos automáticamente allí donde un tramo pasaría a menos de 25 m del relieve. Se desbloquea con el forfait.
- **Tecla E contextual**: hablar (personaje a < 4 m), tomar el teleférico (estación a < 6 m), si no, extender la vela. Aviso mostrado en pantalla.
- **Guardado automático** (adelanto del Hito 8): JSON en `user://progress.json` (en el navegador: almacenamiento del sitio, IndexedDB), cada 20 s y en cada cambio de inventario. Exportación/importación de archivo: Hito 8.
- **Visual** (ADR-018): hierba (matas de 3 brizas) y piedras alrededor de la cámara, regeneradas cada 20 m, solo cerca del suelo; objetos que giran y flotan con un ligero brillo.
- **Prueba de extremo a extremo**: un Hike & Fly completo simulado — subida a pie de Saint-Aile al despegue de los Alpages (D+ 601 m), inflado, vuelo con un piloto automático sencillo, aterrizaje a ~70 m del campo de Saint-Aile, regreso a pie al pueblo.


---

## ADR-024 — Pantalla GPS-vario y comentarios del Hito 4

- **GPS-vario** (`src/ui/gps_device.gd`, tecla N, zoom + / −): mapa orientado al rumbo, senderos, ruta, lugares, traza coloreada por el vario, seis campos a pie / en vuelo. Sustituye el panel de instrumentos del HUD de vuelo.
- **Refugios de los personajes** sobre el rellano más cercano, con zócalo de piedra.
- **Sonidos de interfaz** generados por código (`UiSounds`).
- **Modo prueba** (Ajustes): +50 monedas y el mapa de térmicas.

---

## ADR-025 — Aldeas, minibús de los pilotos, material automático (comentarios H4)

- **Problema**: todo salía de Saint-Aile; llegar a un despegue a pie era demasiado largo para una sesión de juego.
- **Aldeas** (`src/sim/hamlets.gd`): 4 grupos de chalets a ~200 m de los despegues, sobre el rellano más cercano, con fuente (cantimplora que reaparece) y parada de minibús.
- **Minibús** (`src/sim/shuttle.gd`): une Saint-Aile, Port-Thermique, los dos aterrizajes y las aldeas por la red de senderos (A*), velocidad constante, **sin fatiga**; 2 monedas el trayecto. Tiempo acelerado (60 m/s, ×3 con Mayús). Reutiliza el seguimiento de ruta del senderista (`Walker.vehicle_speed`).
- **Material automático**: bastones al subir con más del 12 % de pendiente, crampones a menos de 40 m del límite de la nieve. Mensaje al ponerlos; consejo de compra cuando faltan.


---

## ADR-026 — Trayectos acelerados / saltados, objetos detallados fusionados (MeshKit)

- **Trayectos**: R alterna ×1, ×4, ×16 (teleférico, minibús, ruta a pie); Intro = llegada inmediata. A pie, `Walker.skip_route()` recorre los puntos restantes y cuenta distancia, D+/D−, fatiga y duración (Tobler): solo se salta la espera. El tiempo de juego avanza (reaparición de objetos). Se detiene antes de la nieve sin crampones. La meteo no avanza (simplificación).
- **MeshKit** (`src/world/mesh_kit.gd`): une cajas, cilindros, prismas y vigas en una sola malla con colores de vértice: un chalet, un pilón de celosía o el minibús = una sola llamada de dibujo. Chalets en MultiMesh (3 variantes).
- **Telecabina**: dos cables separados 3 m (`CableCar.LINE_GAP`), una cabina cada 260 m, cabina del jugador orientada según el cable.


---

## ADR-027 — Migración a Unity 6 (URP), rediseño realista

- **Decisión del cliente** (2026-11-12) tras validar el Hito 4: rehacer todo en Unity para un render ultrarrealista (referencia Ridge & Thermal), una física impecable y una vista en primera persona excepcional.
- **Motor**: Unity 6000.5.8f1, **URP** (único pipeline que exporta a nativo Mac/PC y a Web). Licencia Unity Personal (gratuita).
- **Arquitectura**: simulación **pura y determinista** en C# sin dependencia del motor (`System.Numerics`, ensamblado `ChMickair.Sim`), paso fijo 120 Hz, compilable y testeable **fuera de Unity** con el SDK .NET (`sim-tests/`, NUnit).
- **Plan** (hito R «Rediseño Unity»): R-A terreno, cielo, luz, marcha + colisiones; R-B parapente (modelo 3D, física verificada con datos reales, vista en 1.ª persona, plegado); R-C meteo, nubes, térmicas; R-D objetos, personajes, pueblos, minibús, teleférico; R-E versión Web. Luego Hitos 5 a 9.

## ADR-029 — Relieve fino de 6,25 m: refinado erosionado compartido por simulación y render (resumen)

- **Decisión**: `Sim/World/TerrainRefiner.cs` (C# puro, determinista) genera a partir del relieve de 25 m una rejilla de 3841² puntos a 6,25 m (misma extensión, 24 × 24 km): sobremuestreo bicúbico, detalle fractal ridged orientado por la línea de máxima pendiente, erosión térmica (talud 42°, Jacobi) e hidráulica (6 millones de gotas), y restricciones: lago intacto (bajo 452 + 8 m), fondos de pueblos y aterrizajes aplanados, pendiente de despegues conservada (±2°), senderos transitables (banda de 8 m) y personajes a 5 m o más de un sendero.
- **Simulación**: `RegionData.Hf` es el relieve fino para caminar, volar, despegues y colisiones; `RegionData.Coarse` (25 m) sigue siendo la base del bosque y la meteorología. Se corrige un desbordamiento de índice en `Heightfield.HeightAt` al borde de la mapa (N = 3841, float32).
- **Render**: terreno de Unity de 5 × 5 teselas de 4 800 m (1025² puntos, 4,69 m), seis capas (se añade grava de desprendimiento); roca gris en paredes y crestas, grava en conos y barrancos, pradera en los hondos, nieve sobre 2 650 m.
- **Pruebas**: `sim-tests/TerrainTests.cs` (8 pruebas: determinismo, lago intacto, despegues, aterrizajes, senderos, carga < 10 s). Todas las pruebas existentes pasan; se ajustan dos aserciones de rejilla y el rango de velocidad aire del despegue en calma (20–30 km/h). Detalles, medidas y límites en la versión francesa.
- **Mediciones**: vista de aldea 8,0 ms (≈ 125 IPS); vista aérea 7,3 ms (≈ 137 IPS); cumbre 3,5 ms (≈ 286 IPS).

## ADR-030 — Modelo del salto BASE, separado del parapente (Hito 5) (resumen)

**Estado: Abandonado (decisión del cliente del 14/11/2026).** El salto BASE se retira del juego, que pasa a ser 100 % parapente. El modelo, su código (`Sim/Base/`, `Game/Base/`), sus pruebas, sus capturas y su curso (hito 5) se retiran del repositorio; el capítulo 16 de `docs/recherche/physique-reference.md` queda archivado. El texto siguiente se conserva como traza de la decisión y de sus medidas.

- **Contexto**: el hito 5 pide caída libre realista (arrastre según la posición), apertura realista (extracción, inflado, impacto), incidentes desactivables e impactos configurables. La vela BASE (7 celdas, 35-45 km/h, 4-5 m/s) no comparte modelo con el parapente del capítulo 15.
- **Decisión**: modelo **separado** en `unity/ChMickair/Assets/Scripts/Sim/Base/` (espacio de nombres `ChMickair.Sim.Base`): `BaseAerodynamics`, `BaseJumper` (estados `OnEdge`, `Freefall`, `Deploying`, `Canopy`, `Landed`, `Crashed`), `BaseCanopy` (vela de punto-masa dinámica: fuerzas sobre la velocidad del aire, masa aparente, retardo de cabeceo, pérdida de sustentación), `BaseCanopySpec`, `BaseSettings`. No se modifica ni se referencia `Sim/Flight/`.
- **Tiempo y determinismo**: paso fijo `SimClock.DT` (120 Hz); aleatoriedad solo mediante `Rng` con semilla; los incidentes se sortean en la extracción.
- **Resultados**: `sim-tests/BaseJumpTests.cs`, 29 pruebas, ninguna ignorada. Velocidades límite 193 y 291 km/h; tracking de 148 km/h; apertura completa a 1,8 s con choque de 3,4 g a 55 m/s y pérdida de altura de 79 m (banda real 60-90 m); arrondi bien dosado: 1,98 m/s vertical y 3,92 m/s horizontal; saltos de 150 m y de 40 m con saco en mano, posados a 1,9 y 1,6 m/s verticales.
- **Decisiones del coordinador aplicadas**: banda de pérdida de altura 60-90 m (la cifra de 30-60 m era demasiado baja) y arrondi dinámico con masa aparente, retardo de cabeceo y pérdida de sustentación en lugar de un cálculo en equilibrio.
- **Desviaciones restantes**: a 12 m la vela no remonta en el modelo (el posado es duro, 3,7 m/s, pero no se reproduce la remontada seguida de pérdida de sustentación); CL máximo de frenado de 1,9, por encima de 1,4-1,6; márgenes del arrondi estrechos (0,02 m/s vertical, 0,08 m/s horizontal).
- **Claves i18n propuestas** (sin tocar `game/i18n/strings.csv`): `EVENT_BASE_EXIT`, `EVENT_BASE_PC_OUT`, `EVENT_BASE_PC_HESITATION`, `EVENT_BASE_OPEN`, `EVENT_BASE_OPEN_HARD`, `EVENT_BASE_OFF_HEADING`, `EVENT_BASE_LINE_TWIST`, `EVENT_BASE_UNWOUND`, `EVENT_BASE_TENSION_KNOT`, `EVENT_BASE_CELL_CLOSURE`, `EVENT_BASE_SPIN`, `EVENT_BASE_ALTITUDE` (%d m), `EVENT_BASE_SOFT_LANDING`, `EVENT_BASE_HARD_LANDING`, `EVENT_BASE_OBJECT_STRIKE`, `EVENT_BASE_CRASH`, `EVENT_BASE_INJURED`, `EVENT_BASE_RESPAWN`. Textos FR/EN/ES en `docs/fr/decisions-techniques.md`, ADR-030.
- **Límites**: vela de punto-masa (sin suspentado ni péndulo completo); rotación reducida a rumbo y velocidad de giro; coordenadas flotantes de 32 bits.

## ADR-031 — 2.ª región «Acantilados del Mickair»: abandonada

**Estado: Abandonada (decisión del cliente del 15/11/2026).** El cliente pide una sola región: todos los lugares (despegues, aterrizajes, personajes, estaciones del teleférico, minibuses) están en el Valle del Mickair, accesibles a pie, en minibús y en teleférico. Se retiran del repositorio: la escena `Scenes/Falaises.unity`, `StreamingAssets/Regions/falaises_mickair/`, `Editor/Falaises/`, `Editor/Captures/FalaisesCaptures.cs`, `tools/bake_falaises.sh`, `tools/terrain_bake/FalaisesGenerator.cs`, `Sim/World/Structures.cs`, `sim-tests-world/FalaisesTests.cs`, el mostrador `Game/Shop/ShopStand.cs`, el selector «Región» del menú Salidas, el minibús «A los Acantilados», la pantalla de carga y el cambio de escena (`Game/World/RegionTravel.cs`, sustituido por `Game/World/PlayerInventory.cs`) y las capturas `docs/captures/falaises/`. La mochila y las monedas siguen compartidas (mismo `progress.json`).

**Consecuencias.** `ValleyBootstrap` solo conoce una región (`RegionDirName`). Las monedas recogidas a pie siguen en el Hike &amp; Fly; `RegionRewards` solo gestiona las recompensas de vuelo. El relief del Valle no cambia, salvo las estaciones (ADR-032).

**No hecho.** El sitio de soaring de cresta (despegue de cara al viento en una cresta empinada del Valle) no se añade: requiere analizar el relief existente y probar los despegues, sin recocer todo el relieve. Pendiente de decisión.

## ADR-032 — Una sola región, marcha sin caída, mapa legible, estaciones llanas

**Contexto.** Decisiones del cliente del 15/11/2026, tras abandonar la 2.ª región (ADR-031).

**Decisiones y puesta en práctica.**
- **Sin vacío.** El caminante (`Sim/World/Walker.cs`) no da un paso hacia una pendiente de más de 45° (subida o bajada, medida a 0,3 m en el sentido del paso y en el propio paso) ni hacia un suelo más de 2 m más bajo (`WalkBlock.Drop`, «Hay un vacío…»). Entonces resbala a lo largo del borde (`Walker.Slide`: dirección girada de 15° en 15°, hasta 90°). El seguimiento de itinerario (senderos acondicionados, minibús, teleférico) no se ve afectado. Pruebas: `sim-tests-world/WalkerCliffTests.cs`; `sim-tests/WorldTests.WalkerBlockedBySteepWall` (actualizada).
- **Mapa.** La flecha del piloto es más grande, con contorno blanco. Los personajes tienen icono y nombre en negrita; las casas (Lucie, Marcel), la tienda de Théo y el refugio de Anna llevan su nombre, la estación «Gare du téléphérique» y las paradas «Arrêt de navette : …». Las etiquetas se colocan por prioridad, a la derecha o a la izquierda del marcador, sin superponerse. Una leyenda (abajo a la derecha del mapa) explica cada forma (`Game/UI/MapScreen.cs`, `Game/UI/RegionMap.cs`, `MapColors`).
- **Carteles en el mundo.** Rótulos en el balcón de los refugios (`Editor/VillageBuilder.cs`, `HutSign`): «BOUTIQUE DE THÉO · VOL LIBRE», «MAISON DE LUCIE», «MAISON DE MARCEL», «REFUGE DE LA BRISE». Estación de llegada: rótulo «TÉLÉPHÉRIQUE · SORTIE : CUMULUS» en lugar de «ENTRÉE», flechas en el suelo hacia la rampa de salida (`CableCarModel.Station(lod, arrival)`).
- **Estaciones llanas.** El relieve se allana alrededor de cada estación (`Sim/World/StationFlatten.cs`): meseta a la cota del suelo bajo la estación en un radio de 28 m, con transición hasta 60 m. Solo cambian las celdas a menos de 60 m: `tools/bake_terrain.sh --stations-only` sobre el relieve fino existente, y el paso se aplica también en cada cocción completa (`TerrainBake`). `CableCar.StationSites` da las posiciones, independientes del relieve. Prueba: `sim-tests-world/CableStationTests.StationGroundIsLevelAroundBothStations`.
- **Escena.** El Valle se reconstruye (`Construir la vallée`, luego `Villages`, luego `Végétation`); la escena ya no tiene el campo `regionId`.

**Límites.** Los rótulos del mundo están en francés (como el panel de la estación): se cuecen en la escena, no en `strings.csv`. Las pendientes de 28 a 60 m superan 45° en algunos puntos de la ladera del Cumulus (la pared natural ya es empinada allí).

**Archivos.** `Sim/World/Walker.cs`, `Sim/World/StationFlatten.cs`, `Sim/World/CableCar.cs`, `Sim/World/Npcs.cs`, `Sim/World/TerrainRefiner.cs`; `Game/World/ValleyBootstrap.cs`, `Game/World/PlayerInventory.cs`, `Game/World/RegionRewards.cs`, `Game/UI/MainMenu.cs`, `Game/UI/MapScreen.cs`, `Game/UI/RegionMap.cs`, `Game/HikeFly/HikeFlyGame.cs`, `Game/World/Buildings/CableCarModel.cs`, `Editor/VillageBuilder.cs`, `Editor/Captures/V14Captures.cs`; `tools/terrain_bake/Program.cs`.

## ADR-033 — Preajustes gráficos y rendimiento (v20)

**Contexto.** Análisis v19 (recursos gráficos, validados por el cliente): sombras a 1 500 m en 4 cascadas, doble antialiasing (MSAA ×4 y SMAA), copia opaca innecesaria, cámara de vista previa sin tipo (el bosque se reconstruía durante una vista previa), 343 balizas como objetos separados, rocas de detalle de 2 500 triángulos y ningún ajuste de calidad real.

**Decisiones.**
- **Cinco preajustes** (Ajustes › Preajuste gráfico): Auto, Bajo, Medio, Alto, Ultra. Tabla `GameSettings.Presets`:

| Ajuste | Bajo | Medio | Alto | Ultra |
|---|---|---|---|---|
| Escala de renderizado | 50 % | 75 % | 100 % | 100 % |
| Sombras (distancia, cascadas, resolución) | 250 m, 2, 1 024 px | 450 m, 2, 2 048 px | 700 m, 3, 2 048 px | 1 000 m, 4, 4 096 px |
| Antialiasing | ninguno | SMAA | SMAA | MSAA ×4 |
| Bosque (bandas cercana / media / lejana) | 90 / 220 / 600 m, sin sombras | 130 / 320 / 850 m | 170 / 420 / 1 100 m | 220 / 520 / 1 400 m |
| Nubes | bajas | medias | altas | ultra (64 pasos) |
| Bloom | no | sí | sí | sí |

  Alto retoma los valores por defecto del proyecto (sombras a 700 m en 3 cascadas).
- **Auto** se resuelve al arrancar según la memoria de la tarjeta gráfica (`SystemInfo.graphicsMemorySize`): menos de 2 GB → Bajo; menos de 4 GB → Medio; si no, Alto. Ultra nunca se elige automáticamente. La calidad automática dinámica (v19) se conserva: solo en Auto multiplica la escala de renderizado (0,7 a 1).
- **Un único antialiasing**: SMAA en la cámara en Medio y Alto, MSAA ×4 en Ultra, ninguno en Bajo. La copia opaca (`RequireOpaqueTexture`) queda desactivada: ningún shader del proyecto lee `_CameraOpaqueTexture` (comprobado en shaders, `.shadergraph` y código).
- **Sombras de los terrenos**: solo las teselas a menos de «distancia de sombra + 200 m» proyectan sombras (`ValleyBootstrap.UpdateTerrainShadows`, cada 0,5 s). El relieve lejano ya no se vuelve a dibujar en las cascadas.
- **Bosque y vistas previas**: `ForestStreamer.SetRanges` aplica distancias y sombras de los árboles cercanos según el preajuste. La cámara de vista previa 3D es de tipo `CameraType.Preview` (`GearPreview`): el bosque ya no se reconstruye durante una vista previa (medida: 1 reconstrucción en 3 vistas previas con cámara de tipo Game, 0 con Preview).
- **Cielo**: el mapa de nubes se recalcula cada 0,5 s (2 Hz, antes 4 Hz). El bloom se desactiva en Bajo (entonces ya no hay deslumbramiento del sol).
- **Ajustes separados** (diálogo «Pantalla…», junto al preajuste): tamaño de ventana (1600 × 900 por defecto, 1280 × 720, 1920 × 1080, 2560 × 1440), pantalla completa (ventana a pantalla completa con la resolución del monitor), VSync (activado por defecto), límite de imágenes (ilimitado, 30, 60, 120; sin efecto con VSync). La ventana solo cambia tras una elección del jugador.
- **Balizas del sendero**: una sola malla combinada (`VillageBuilder.BuildWaymarks`) en lugar de 343 objetos con collider. Se eliminan los colliders: el proyecto no hace consultas físicas; las colisiones vienen de la simulación.
- **Rocas de detalle**: 300 triángulos como máximo (124 y 278 tras la simplificación, frente a 27 830 y 123 976 de origen; `VegetationDetails`).
- **Capas del terreno: se conservan seis.** Pasar a cuatro obligaría a fusionar el pasto de altura, la nieve o los canchales: una pérdida visible. No se hizo; retomar si el coste del terreno se vuelve crítico.
- **Escena**: reconstruida en orden completo (ProjectSetup, ValleyBuilder, VegetationBuilder, VillageBuilder). Objetos con nombre: 754 en lugar de 1 096, porque las 343 balizas son ahora un solo objeto «Balises» (1 096 − 343 + 1 = 754); el resto de la escena no cambia.

**Mediciones** (banco del build `--bench-jeu=…`, `--bench-preset=…`; Mac Apple M1 Pro, ventana 1 600 × 900, VSync desactivado, promedio de 3 s; una medición por punto):

| Imagen media | v19 (aproximado) | Bajo | Medio | Alto | Ultra |
|---|---|---|---|---|---|
| Pueblo (a pie) | 6,13 ms | 5,47 ms | 5,75 ms | 5,99 ms | 6,50 ms |
| Despegue (vela extendida) | 6,44 ms | 5,67 ms | 6,03 ms | 6,39 ms | 6,93 ms |
| Vuelo (1.ª persona, 300 m) | 8,44 ms | 7,70 ms | 7,93 ms | 8,28 ms | 8,84 ms |

- Bajo gana entre 9 y 12 %; Alto, entre 1 y 2 %; Ultra cuesta entre 5 y 8 % más que la v19 aproximada. Auto eligió Alto en esta máquina (10 922 MB informados).
- En el pueblo la imagen depende sobre todo de la CPU (≈ 4,4 ms de simulación e interfaz, sea cual sea el preajuste): a pie, el preajuste casi no cambia nada.
- Coste por sistema en vuelo, Alto: terreno 0,2 ms; bosque 0,7 ms; cielo y nubes 0,2 ms; pueblos ≈ 0; vela ≈ 3,9 ms (CPU, medido por el banco); interfaz ≈ 2,2 ms. Los dos últimos no forman parte de v20: queda como observación.
- Tamaño del build Mac: 589,5 MB → 590,1 MB (+0,09 %, incluida la escena de título añadida por otra vía).

**Límites.**
- El «antes» es aproximado. El build v19 no ejecutaba el banco: arranca en la pantalla de carga, donde el banco fallaba al iniciar. `--bench-preset=v19` reproduce los ajustes v19 (sombras a 1 500 m en 4 cascadas, MSAA ×4 y SMAA, bosque a 1 100 m con sombras, cielo en calidad alta, bloom, escala 100 %, sombras de todos los terrenos). No reproduce las rocas de 2 500 triángulos ni las 343 balizas: la ganancia real de la escena queda subestimada o mal aislada.
- Una medición por punto, sin repetición: diferencias de unas décimas de milisegundo no son significativas.
- Probado solo en Mac con Apple silicon. Mac Intel y PC modestos no probados; los umbrales de Auto (2 y 4 GB) están por validar.
- El banco del build carga ahora el Valle desde la pantalla de título.

**Archivos.** `Game/UI/GameSettings.cs` (preajustes, ajustes de pantalla, `ApplyPipeline`, `ApplyDisplay`), `Game/UI/MainMenu.cs` (tarjeta «Preajuste gráfico», diálogo «Pantalla»), `Game/World/ValleyBootstrap.cs` (`ApplyGraphics`, sombras de terrenos), `Game/Sky/SkySystem.cs`, `Game/Sky/SkyRig.cs` (calidad Ultra, bloom), `Vegetation/ForestStreamer.cs`, `Game/UI/GearPreview.cs` (cámara Preview), `Editor/ProjectSetup.cs`, `Editor/VillageBuilder.cs`, `Editor/Vegetation/VegetationDetails.cs`, `Bench/JeuBench.cs`; `StreamingAssets/i18n/strings.csv` (GFX_*, QUALITY_*); capturas `docs/captures/jeu/v20_graphismes_*.png`.


## ADR-034 — Piloto (sexo y nombre), minimapa a pie, bicicleta «bicicleta» (v22)

**Contexto.** Petición del cliente v22: un piloto elegido al empezar partida (Hombre o Mujer, nombre de 16 caracteres), un minimapa a pie y una bicicleta oculta (huevo de pascua) que se desbloquea escribiendo «bicicleta».

**Decisiones.**
- **Progresión.** El piloto es una clave opcional `pilot` (`name`, `sex` «m» / «f») de `progress.json`. La versión de la partida sigue siendo **3** (`Inventory.ToDict`): una partida sin esa clave da «Pilote» y Hombre (`PilotProfile`). El desbloqueo de la bici es la marca `bicicleta` de `Flags`, guardada con la progresión.
- **Apariencia.** «Hombre» conserva el modelo actual (ningún cambio para las partidas existentes). «Mujer»: cintura más fina, pecho, mandíbula más fina, labios marcados, pelo más largo (`PilotRig.Sex`, reconstruido en sitio como las formas de ropa). Los textos no cambian según el sexo: no hay concordancias que hacer en FR y ES.
- **Partida nueva.** «Nueva partida» o «Empezar de nuevo» abre la pantalla «Tu piloto»; el archivado («Empezar de nuevo») solo ocurre al pulsar «Empezar». «Volver» no cambia nada. El nombre también se modifica en Ajustes (campo de texto, `PilotCreation.MakeNameField`).
- **Nombres en los diálogos.** Las frases de Lucie, Marcel, Anna y Julien llevan la marca `{pilote}`, sustituida por el nombre (`HikeFlyGame.Text`).
- **Huevo de pascua.** `SecretTyping` (puro, con pruebas): secuencia sin distinguir mayúsculas; un carácter que no es letra (espacio, cifra) corta la secuencia. Las letras solo se leen fuera de menús y campos de texto. El mensaje tiene prioridad de «evento» (no queda detrás de otro aviso).
- **Bicicleta (`Sim/World/Bicycle.cs`).** Por carretera o sendero llano: 18 km/h; en subida × e^(−2,2·pendiente); en bajada +15 % como máximo; fuera del sendero × 0,6. Por encima del 15 % de pendiente la bici se empuja a mano (velocidad de a pie). El bloqueo del terreno (45°, agua, nieve, árboles) sigue siendo el de `Walker`. Pedalear gasta la mitad de energía por metro que caminar. No hay bici en la lanzadera, en la plataforma del teleférico ni en vuelo (`CheckMount`).
- **Controles.** Subir o bajar: K (teclado) o Select + B (mando). Ninguna de estas teclas estaba ocupada. La bici queda junto al excursionista cuando está parada o empujada.
- **Minimapa.** Cuadrado de 210 px en la esquina superior derecha, bajo la línea de estado: no tapa las estadísticas (arriba a la izquierda), los mensajes (centro arriba) ni el GPS (abajo a la derecha). Mismo dibujo que el mapa y el GPS (`RegionMapView`). Orientado según la mirada (cámara), o norte arriba (ajuste). Zoom: AvPág / RePág (cuatro escalas, de 3 a 24 m por píxel). Ocultar: J y el ajuste «Minimapa a pie». Visible a pie y en el suelo antes del despegue; oculto en vuelo, en un menú o en una ventana. Se actualiza 10 veces por segundo.

**Límites.** La bici no tiene radios (a esta escala bastan el buje y la llanta); el torso inclinado sobre la bici es una aproximación (la pelvis se apoya en el sillín, sin IK de espalda). La mujer no tiene un modelo de caderas propio. El minimapa no tiene tecla propia en el mando (solo el ajuste).

**Archivos.** `Sim/World/Bicycle.cs`, `Sim/World/Walker.cs` (`Riding`, `Pushing`), `Sim/Items/PilotProfile.cs`, `Sim/Items/Inventory.cs` (piloto, marca, versión 3 conservada), `Sim/Items/SaveFile.cs` (`PilotName` del resumen); `Game/Play/BikeView.cs`, `Game/Play/HikerView.cs` (postura de ciclista), `Game/Play/MiniMap.cs`, `Game/Play/PlayHud.cs`, `Game/Play/PlayInput.cs` (K, Select + B, letras escritas); `Game/UI/PilotCreation.cs`, `Game/UI/TitleScreen.cs`, `Game/UI/MainMenu.cs` (Ajustes), `Game/UI/GameSettings.cs` (`cm.minimap`, `cm.minimap_north`), `Game/Paraglider/PilotRig.cs` (`Sex`), `Game/Shop/GearLook.cs`, `Game/HikeFly/HikeFlyGame.cs`, `Game/HikeFly/HikeFlyDialog.cs`, `Game/HikeFly/HikeFlySchool.cs`; `StreamingAssets/i18n/strings.csv`; pruebas `sim-tests/V22Tests.cs`; capturas `docs/captures/menu/v22_pilote_*.png`, `docs/captures/jeu/v22_*.png`.


## ADR-035 — Energía que se recupera, hora que avanza (v29)

Comentarios del cliente: la energía baja pero nunca sube en vuelo ni en calma; el tiempo no se nota pasar.

- **Una sola reserva de energía** (`Walker.Energy`, 0 a 1) para el senderista y el piloto en vuelo. Reglas puras en `Sim/Core/EnergyRules.cs`.
- **Recuperación**: parado (~8 min de 0 a 100 %, como antes); andar despacio sin subir (velocidad < 0,7 m/s, ~20 min); vuelo tranquilo con los mandos en neutro desde hace 3 s (~10 min). Con el vuelo activo la energía baja según la actividad de los mandos (~1 h a actividad plena). La carrera de despegue cuesta. Cantimplora y barrita (mochila) siguen devolviendo su energía.
- **Efectos progresivos por debajo del 30 %**: marcha y subida más lentas (la subida pesa más); por debajo del 15 % no se puede correr; en vuelo, los mandos (frenos, acelerador, arnés, elevadores) responden con un retraso de hasta ×0,6 y los frenos llegan al 75 % de fuerza. Sin muerte ni bloqueo: basta una pausa o un bocado.
- **Pantalla**: la barra de energía indica «baja», «sube» o «estable» (tendencia suavizada en ~2 s). Por debajo del umbral, un mensaje aconseja descansar o comer; en vuelo, avisa de que la vela responde peor.
- **Hora** (`Weather.Hour()`): avanza según la velocidad del tiempo (`GameSettings.ClockMults`: detenido, ×1, ×10, ×30, ×60; por defecto ×1). El reloj tiene su propio contador (`_clockS`): cambiar la velocidad no hace saltar la hora. Viento, térmicas, luz del sol y boletín siguen la hora.
- **Fin del día**: a las 21 h el día vuelve a empezar a las 5 h del día siguiente (`Sim/Weather/WorldClock.cs`); un mensaje lo indica. Decisión menor: la noche no se juega, y por la tarde las térmicas ya se apagan hacia las 19 h 30.
- **Guardado**: la hora se anota cada segundo en los indicadores de progreso (`clock`) y se retoma al arrancar, salvo que se elija una hora de inicio en los ajustes. La velocidad del tiempo está en las preferencias del juego. La energía no se guarda (como antes).
- **Pruebas**: misiones, lecciones y competiciones mantienen su hora fija (`SetWeatherOverride`): no se mueven. Las pruebas de viabilidad de las lecciones de ganancia pasan.
- **Sentado**: el senderista no tiene postura sentada; parado hace de ello (un banco interactivo sería una continuación).

**Archivos.** `Sim/Core/EnergyRules.cs`, `Sim/Weather/WorldClock.cs`, `Sim/Weather/Weather.cs`, `Sim/World/Walker.cs`, `Sim/Flight/Paraglider.cs` (`PilotEnergy`, `CommandActivity`); `Game/UI/GameSettings.cs`, `Game/UI/MainMenu.cs` (Meteo: velocidad del tiempo), `Game/World/ValleyBootstrap.cs`, `Game/Play/PlayHud.cs` (barra, tendencia, consejos, hora); `StreamingAssets/i18n/strings.csv`; pruebas `sim-tests/V29EnergyTests.cs`, `sim-tests/V29ClockTests.cs`.

## ADR-036 — Bus mágico con el código «bus_magique» (v30)

Petición del cliente: si escribo el código «bus_magique» puedo conducir el bus; para despegar en parapente tengo que estar fuera del bus; si creo uno nuevo, el anterior desaparece.

- **Código**: `SecretCodes.BusCode` («bus_magique», normalizado como los demás códigos) devuelve `SecretCodeResult.Bus`. Es repetible: cada vez que se escribe, el bus se sustituye por uno nuevo, colocado a 3,5 m del jugador (`MagicBus.SummonSpot`). Solo existe un bus.
- **Conducción** (`Sim/World/MagicBus.cs`, puro): 50 km/h por camino, unos 18 km/h fuera del camino; la pendiente frena como en la lanzadera (`ShuttleProfile.SlopeFactor`) y hace rodar al parar en pendientes fuertes; giro como de bicicleta, con curvatura limitada por 6 m/s² de aceleración lateral (hay que frenar para girar cerrado); marcha atrás a 3 m/s como máximo.
- **Obstáculos**: `Walker.Collide` (el cuerpo del caminante, radio 0,3 m). El tamaño del bus no se tiene en cuenta: aproximación. El bus no es obstáculo para el caminante.
- **Mandos**: K (o Select + B) sube a menos de 5 m y baja parado. Al volante: adelante y atrás (acelerador y freno), izquierda y derecha (teclado, stick izquierdo). K y no E: E despega y habla. Decisión menor, a señalar.
- **Despegue**: al volante, E no despega («Baja del bus para despegar»). Las reglas están en `MagicBusRules`.
- **Integración** (`Game/HikeFly/HikeFlyGame.cs`): al volante, el bus sustituye al paseo (`HikeTick` → `DriveMagicBus`). El excursionista se oculta, la cámara de vehículo sigue al bus (`VehicleView`), las monedas de caminar no se cuentan (`CountRewards`) y el trayecto cuenta como transporte. Un teletransporte durante la conducción hace bajar al jugador, y el bus se queda en su sitio.
- **Visual**: el microbús procedural (`HikeFlyMinibus`, parámetro `magic`): carrocería lila, franja dorada, banda violeta «MAGIQUE».
- **Guardado**: marca `magic_bus` (posición, rumbo, región), como la bici (`MagicBusRecord`). Al volante, el bus se guarda en su sitio.
- **Pruebas**: `sim-tests-world/MagicBusTests.cs` (conducción, pendiente, colisión, giro, reglas de K, guardado, código repetible).
- **Archivos**: `Sim/World/MagicBus.cs`, `Sim/World/Bicycle.cs` (`SecretCodeResult.Bus`), `Sim/Items/SecretCodes.cs`, `Game/HikeFly/HikeFlyGame.cs`, `Game/HikeFly/HikeFlyMinibus.cs`, `Game/HikeFly/IHikeExtension.cs`, `Game/World/ValleyBootstrap.cs` (invitación de despegue, recompensas), `Game/UI/MainMenu.cs`, `StreamingAssets/i18n/strings.csv`.

## ADR-036 (continuación) — Lote V33-BUS: velocidad, turbo y puerta del bus mágico (v33)

Peticiones del cliente: «si pulso Mayús tengo que acelerar en bus mágico; tiene que ir más rápido; una puerta está rara».

- **Velocidad** (`Sim/World/MagicBus.cs`): aceleración a fondo subida de 2,2 a 3 m/s², que disminuye al acercarse a la velocidad permitida (`1 − (v/vmax)²`). Medido en captura: 43 km/h a los 8 s (trazado anterior: 31 km/h a los 6 s), y después 47 km/h en crucero tras soltar. Fuera de camino: 40 % del crucero (≈ 20 km/h, antes 18 km/h). Las pendientes siguen contando como antes (`ShuttleProfile.SlopeFactor`).
- **Turbo**: Mayús mantenida en teclado, botón «correr» (A) en el mando (`PlayInput.Run`, ya existente; `PlayInput.cs` no cambia). Tope +40 % (≈ 70 km/h en camino; 66 km/h medidos a los 8 s). Sube en 1,5 s y baja en 0,6 s (`MagicBus.Boost`), solo con gas. Paso: `MagicBus.Drive(…, turbo)` ← `HikeFlyGame._busTurbo`.
- **Subida de pendientes**: una pendiente del 35 % se mantiene (más de 20 m ganados en 20 s); la del 45 % sigue subiendo. Captura con turbo: +5,2 m en 8 s.
- **Ayuda y HUD**: `V33B_BUS_HELP` (teclado y mando, `{kb:}`/`{pad:}`) sustituye al mensaje de subida; el HUD muestra `TURBO` junto a la velocidad (`V33B_BUS_TURBO`).
- **Puerta** (`Game/HikeFly/HikeFlyMinibus.cs`, común al bus mágico y al microbús): **causa**: `MeshKit.Box` toma semidimensiones, y la puerta se había escrito con dimensiones completas. Medía el doble (3,6 m de alto, por encima del techo y bajo la carrocería) y era plana, así que flotaba en las esquinas redondeadas de la carrocería. **Corrección**: el panel se apoya en la superficie exterior de la carrocería (`ShellHalfWidth`, `DoorPoint`): z de 0,95 a 1,75 m, y de 0,62 a 2,32 m, con cristal en la parte alta (submalla `glass`), bisagra delantera y apertura de 75° hacia fuera. Las ventanillas laterales, trasera y delantera no cambian.
- **Límite conocido**: las bandas de la nariz presentan una ligera dentellado delantero-derecho; viene de la topología de la malla de la carrocería y no se corrige (una malla más fina no lo cambia).
- **Límite conocido**: a 70 km/h en camino, el radio mínimo de giro es de 64 m (aceleración lateral 6 m/s²); en una curva cerrada el bus se sale del camino, hay que frenar.
- **Pruebas**: `sim-tests-world/MagicBusTests.cs` (+7: velocidad de crucero en 8 s, fuera de camino ≈ 20 km/h, turbo progresivo que exige gas, turbo ≈ 70 km/h y caída, turbo contra un muro, subida al 35 % y al 45 %, turbo más rápido en subida).
- **Capturas**: `unity/ChMickair/Captures/v33_bus/` — puerta (`p1`–`p6` cerrada: derecha, puerta delantera derecha, izquierda, delante, detrás, tres cuartos; `q1`–`q4` abierta; `r`/`s` microbús cerrado/abierto); conducción (`c1` normal 8 s, `c2` turbo 8 s, `c3` turbo 11 s, `c4` suelto, `*_cote` vista lateral); pendiente (`d1`). Herramienta: `Assets/Editor/Captures/V33BusCaptures.cs` (escenarios `Portes`, `Conduite`).
- **Archivos**: `Sim/World/MagicBus.cs`, `Game/HikeFly/HikeFlyGame.cs`, `Game/HikeFly/HikeFlyMinibus.cs`, `StreamingAssets/i18n/strings.csv` (`V33B_*`), `sim-tests-world/MagicBusTests.cs`.

## ADR-037 — Microbús visible al llamarlo, en ruta y a la llegada; bus mágico conducible (v33)

Comentarios del cliente: «no veo el trayecto ni la llegada del microbús»; el bus mágico debe conducirse con teclado, ratón y mando.

- **Causa (microbús)**: llamado desde Granges, el microbús estaba a 3,2 km y la espera duraba 6 min 26 s a ritmo ×1 por defecto. La cámara seguía al jugador, que nunca veía el microbús. A bordo, el paso era inmediato y la puerta no se abría.
- **Aproximación**: la espera se acelera al menos a ×4 (`HikeFlyGame.DepartShuttle`). Durante la espera, la cámara sigue al microbús desde su salida hasta su estacionamiento (`VehicleView`), como en el trayecto.
- **Estacionamiento**: el microbús se aparca 4,5 m antes del andén (`ShuttleBus.ParkBackM`), no encima. Su puerta delantera está a 3,2 m delante de su centro (`ShuttleBus.DoorPos`): el jugador ya no queda bajo la carrocería.
- **Puerta**: se abre en el andén (`HikeFlyMinibus.DoorOpen`, 1,2 s); luego el jugador sube tras 2,5 s reales. El trayecto parte del estacionamiento (el jugador va en el centro de la carrocería) y termina en el estacionamiento de llegada; el jugador baja por la puerta delantera.
- **Decisión**: la cámara sigue al microbús durante la aproximación en lugar de girar hacia él desde el jugador. Un microbús a 3 km no se ve desde el andén; la vista desde el vehículo lo muestra rodar hasta la parada.
- **Bus mágico (colisión)**: la carrocería se prueba en 12 puntos (delante, centro, detrás; izquierda, centro, derecha) en lugar de uno (`HikeFlyGame.BusMove`). Un paso que, al girar, pondría la carrocería sobre un obstáculo se anula (`MagicBus.Revert`). Un paso de menos de 2 cm pasa si la llegada está libre (si no, un paso minúsculo en contacto bloqueaba el bus). Al aparecer y al bajar, el lugar debe estar libre para toda la carrocería, con 30 cm de margen (`HikeFlyGame.BusFits`).
- **Mandos (verificados en captura)**: teclado (W/S o flechas para acelerar y frenar, A/D para girar, K para subir y bajar). Mando: stick izquierdo, Select + B para K. El ratón no conduce el bus: orienta la cámara. Los tres usan las mismas banderas (`PlayInput.Move`, `BikePressed`).
- **Límites conocidos**: a 50 km/h por el sendero, una curva cerrada saca al bus de la ruta (aceleración lateral limitada a 6 m/s²): hay que frenar; no hay guiado automático. El bus no es un obstáculo para el caminante.
- **Pruebas**: `sim-tests-world/ShuttleBusTests.cs` (+5), `sim-tests-world/MagicBusTests.cs` (+1).
- **Capturas**: `unity/ChMickair/Captures/v33_navette/`.
- **Archivos**: `Sim/World/ShuttleBus.cs`, `Sim/World/MagicBus.cs`, `Game/HikeFly/HikeFlyGame.cs`, `Game/HikeFly/HikeFlyMinibus.cs`, `Editor/Captures/V33NavetteCaptures.cs`.

## ADR-038 — Refugio del Cumulus y dos telesillas, servicios pagados en monedas (v33)

Decisión del cliente: «telesilla y refugio, con desayuno y noche a pagar en monedas», para acercar los desafíos del Mont Venturi y del Pic du Cumulus, que seguían a 4 h 20 y 4 h 23 a pie (ADR-037 y auditoría V33-SOMMETS).

- **Dos telesillas, no una**: Venturi y Cumulus están a 16 km; una sola línea no puede servir a ambos. Las líneas son `CableCar` parametrizados con `LiftSpec` (estaciones, velocidad 2,3 m/s, precio, horario); `LiftNetwork` las gestiona junto al teleférico, con una línea activa a la vez (`Sim/World/Lifts.cs`).
- **Altitud de la estación alta del Cumulus**: 2 660 m, no 2 400 m. A 2 400 m, la marcha hasta la cima es de 2 h 17 (Naismith, ×1,3): el objetivo ≤ 2 h no se cumple. El Venturi se queda en 2 476 m (74 min).
- **Precio y horario**: 3 monedas por trayecto, abierto de 8 h a 17 h 30. El teleférico conserva su abono y está siempre abierto.
- **Refugio**: lugar secreto `refuge_cumulus` (2 689 m, a 117 m de la estación alta del Cumulus, a 98 min de la cima), descubierto al acercarse. Guarda en el PNJ `gardien`. Noche a 6 monedas (de 17 h a 21 h): energía al máximo, a las 7 h de la mañana, guardado. Desayuno a 3 monedas (de 7 h a 11 h, una vez por mañana): +35 % de energía.
- **Reglas puras**: `Sim/World/Refuge.cs` (`RefugeRules`). El juego aplica la energía, el reloj (`WorldClock.Record`, `Weather.SetClockHour`) y el guardado. Sin monedas, rechazo educado y nada cambia.
- **Reutilización**: cabinas → asientos en `HikeFlyCableCabins` (`HikeFlyLiftViews` para todas las líneas); estaciones con `CableCarModel.Station(chair)`; pilones y cables de `WorldLayout` ya genéricos.
- **Consecuencia técnica**: la constante `CableCar.Speed` pasa a `CableCar.CableSpeed` y la velocidad es un dato de la línea; `WorldLayout` recibe los telesillas (por defecto los de `ChairliftCatalog`), y el edificio del guarda es el refugio.
- **Pruebas**: `sim-tests-world/V33RefugeTests.cs` (18). Suites: `sim-tests-world` 279 de 279, `sim-tests-missions` 229 de 229.
- **Límites**: precios escritos en los textos; Naismith y no Tobler; sin movimiento continuo de los asientos (el bucle se detiene con cada pasajero, como el teleférico).
- **Asiento y postura sentada (V33-SIEGE)**: asiento calado (0,6 m por plaza, cojines finos, bastidor tubular, suspensión central por encima de las cabezas, barra abatible con reposapiés, LOD de lejos; 372 / 468 triángulos para 2 / 4 plazas) en `ChairliftModel`; postura «sentado en un asiento» añadida a `PilotRig` (`ApplySeatedPose`), mochila sobre las rodillas, conectada con `CableCar.SeatedFraction` (se sienta al embarcar, se levanta al llegar); lanzadera y bus mágico no afectados (el excursionista está oculto en ellos).
- **Archivos**: `Sim/World/Lifts.cs`, `Sim/World/Refuge.cs`, `Sim/World/CableCar.cs`, `Sim/World/WorldLayout.cs`, `Sim/World/Npcs.cs`, `Sim/Missions/Challenges.cs`, `Game/HikeFly/HikeFlyGame.cs`, `Game/HikeFly/HikeFlyCableCabins.cs`, `Game/World/ValleyBootstrap.cs`, `Game/World/Buildings/RefugeModel.cs`, `Game/World/Buildings/CableCarModel.cs`, `Editor/VillageBuilder.cs`, `Editor/Captures/V33RefugeCaptures.cs`, `region.json` (`refuge_cumulus`), `strings.csv` (`V33R_*`).

## ADR-039 — La silla cuando no se vuela: llevada de pie, mochila de transporte, silla-mochila (v33)

Comentario del cliente: «cuando el piloto no vuela, solo se ve su mochila, no se ve la espalda de su silla». Regla de representación (lote V33-SELLETTE-SOL):

- **Vela fuera en el suelo** (extendida, inflado, carrera, aterrizaje, de rodillas al extender y plegar): el piloto lleva su silla, y la lleva **de pie como en la realidad**: el respaldo (protección dorsal) sigue en la espalda, el asiento (carcasa, tabla, airbag) **cuelga detrás de las nalgas** (`PilotRig.HangDeg` 78°, `HangOffset`), la cola de la silla de competición cuelga detrás de las piernas (tumbada hacia atrás de rodillas) y la de competición también muestra su respaldo de pie. Antes, el asiento seguía horizontal (tabla hacia delante, carcasa en bola bajo las nalgas). En vuelo no cambia nada (imagen idéntica píxel a píxel).
- **A pie, vela plegada**: la silla no se lleva puesta, está **en la mochila** o **es la mochila**:
  - silla **ligera reversible**: la mochila ES la silla dada la vuelta: su tela acolchada y su color, la solapa de acento, sus tirantes (de su color) y sus perneras cerradas sobre la espalda, sus dos mosquetones arriba;
  - sillas **clásicas** (escuela, airbag, cocoon, competición): **mochila de transporte a juego** (≈ 90 L: vela, silla, reserva) del color de la silla, solapa y fondo oscuros, correas de compresión, cinturón; la silla se reconoce por una señal: cremallera de acento (escuela), cúpula de airbag con borde de acento, carenado del cocoon enrollado encima, cola de competición atada a la espalda, punta hacia abajo.
  - Elegido en lugar de «silla puesta + bolsa de vela»: es lo que hacen los pilotos de hike & fly (silla clásica dentro de la mochila) y se lee mejor de espaldas (una sola silueta, del color de la silla). Desaparece la mochila verde genérica.
- **Transiciones**: extender (E): al principio (Stow > 0,94) la silla clásica sigue en la mochila, a la espalda; la mochila baja al suelo (Stow 1 → 0,88) y se queda tumbada junto al piloto, en su sitio del mundo, mientras extiende de rodillas; la silla aparece una vez dejada la mochila; al final (Stow < 0,06) la mochila vacía se guarda en el bolsillo dorsal (se encoge detrás del respaldo). Plegar (Espacio): al revés, y el excursionista recupera su mochila. Silla ligera: sin mochila en el suelo (ella es la mochila). Aterrizaje: silla llevada de pie. Telesilla: mochila sobre las rodillas, tirantes guardados (`SyncSeated`); lanzadera y bus: excursionista oculto.
- **Accesorios**: GPS, reserva y cantimplora siguen al asiento colgante (marco `AccessoiresAssise`), GPS y cantimplora desplazados a sus costados; asa de la reserva y radio sin cambios. A pie, cintas y mosquetones de la silla ocultos (en la mochila). De rodillas, cintas, mosquetones y elevadores bajan con la pelvis (se quedaban a la altura de la cabeza).
- **Triángulos** (piezas activas): excursionista 25 600 (escuela) a 26 000 (competición), Mujer con reserva, GPS, radio, cantimplora y vario 29 800, Nell (airbag) 34 280 (antes: 28 800, 35 500, 39 300); piloto de pie 29 300 a 30 200, Mujer equipada 36 760 (sin cambio), Nell 40 900; competición de pie +1 740 (respaldo mostrado). Mochila en el suelo: pieza activa solo al extender y plegar.
- **Archivos**: `Game/Paraglider/PilotRig.cs` (asiento, cola, espalda y pelvis en piezas separadas; `PlaceWornHarness`, `PlaceGroundBag`, `CarryBagKit`, `CarryStrapsKit`), `Game/Play/HikerView.cs` (mochila y tirantes según la silla, rehechos al cambiar de equipo; bastones y crampones sobre la mochila), `Editor/Captures/V33SelletteSolCaptures.cs` (capturas `Captures/v33_sellette_sol/`, antes / después).
- **Límites**: el paso mochila ↔ silla al extender es un fundido de posición (sin manos que saquen la silla); la silla clásica aparece de golpe (Stow 0,94); el cocoon de pie no muestra su delantal; crampones sobre la espalda de la mochila (tapan parte de las perneras de la ligera).
