# Hito 8 (versión v32) — Acabados: desafíos, interfaz, competiciones, paisaje, personaje, física

> Versión española de [jalon-08-v32-finitions.md](../fr/jalon-08-v32-finitions.md). En caso de diferencia, prevalece la versión francesa.

> **Objetivo del hito.** La versión v32 termina lo que quedaba abierto tras la v31. Tres desafíos de cumbre y cuatro desafíos de foto dan un objetivo a la excursión y al vuelo libre, con una marca en el suelo para volver a encontrar cada despegue. La interfaz pasa al estilo oscuro del kit en la brújula, la pantalla de título y el mapa; el boletín meteorológico anuncia ahora las rachas. Las competiciones ganan fluidez y sus pantallas de final de manga se corrigen. El bosque lejano ya no muestra bloques pálidos. El personaje Nell Varga y la vela Rufus se retocan. En física, el giro con el 50 % de freno y el posado sobre la cresta se corrigen; la espiral sigue siendo el punto abierto.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: qué cambia para el jugador o el piloto, y por qué.
> - 🛠️ **Práctica**: dónde verlo en el juego, las teclas y los comandos que lanzar.
> - ✏️ **Ejercicio**: una pequeña cosa que hacer en el juego o en el código, con un resultado verificable.
>
> Las cifras proceden de `docs/CHANGELOG.md` (entradas v32), de la guía de interfaz (`docs/es/guia-ui.md`, sección « Lote V32-UI ») y de `docs/es/fisica-referencia.md` (§ 6.2, § 15.22 y § 15.24). Cuando un punto no está decidido, se indica en la parte *Límites conocidos*.

**Requisitos:** haber seguido [hito-07-v15-aterrizaje-soaring.md](hito-07-v15-aterrizaje-soaring.md). Las pruebas se lanzan con `dotnet` desde la raíz del repositorio.

**Mapa del repositorio (archivos tocados por la v32):**

```
Chmickair/
├── docs/
│   ├── CHANGELOG.md                              entradas v32
│   ├── fr/ui-guide.md, es/guia-ui.md             sección « Lote V32-UI »
│   └── es/fisica-referencia.md                   § 6.2, § 15.22, § 15.24
├── sim-tests/
│   ├── FlightTests.cs                            giro con freno al 50 %, espiral (ignorada)
│   └── V32BulletinGustTests.cs                   rachas del boletín
├── sim-tests-missions/
│   ├── V32ChallengeTests.cs                      desafíos de cumbre y de foto
│   ├── StageTests.cs, HoverPilot.cs              posado sobre la cresta (sor_4)
│   └── (filtro Competition)                      finales de manga y clasificaciones
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Missions/Challenges.cs        lógica pura de los desafíos
    ├── Scripts/Sim/Weather/WeatherBulletin.cs    rachas
    ├── Scripts/Game/HikeFly/HikeChallenges.cs, TakeoffMarkers.cs   desafíos y marca
    ├── Scripts/Game/Missions/ChallengeRows.cs    pestaña Desafíos › Misiones
    ├── Scripts/Game/UI/FlightGauges.cs           brújula de vuelo
    ├── Scripts/Game/Competition/                 CompetitionController, CompetitionHud
    ├── Scripts/Game/Paraglider/                  PilotRig (rostro, pelo), WingMeshBuilder (Rufus)
    ├── Scripts/Game/Shop/, Scripts/Game/UI/      color de la tienda, tarjetas y pantallas
    └── Editor/Vegetation/VegetationPrefabs.cs    siluetas de los árboles lejanos
```

---

## a. Desafíos de cumbre, desafíos de foto y marca de despegue

### 🧠 Explicación

**Tres cumbres**, de la más baja a la más alta:

| Cumbre | Altitud | Piezas | Radio de validación |
|---|---|---|---|
| Dent de la Brise | 2 360 m | 10 | 60 m |
| Mont Venturi | 2 805 m | 18 | 45 m |
| Pic du Cumulus | 3 090 m | 30 | 35 m |

Una cumbre se valida a pie, o en vuelo a poca altura: hay que quedarse dentro del radio alrededor del punto más alto, y no pasar la franja de altura sobre la cumbre. Esa franja se estrecha para las cumbres más altas. No hay cronómetro. La ficha indica una **salida recomendada** (el despegue más cercano caminando) y una duración a pie: unas 6,6 h para la Dent de la Brise y 4,4 h para las otras dos, acelerable en el juego. Un éxito da sus piezas una sola vez.

**Cuatro desafíos de foto**: el pueblo de Saint-Aile, el lago (« Aterrizaje del Lago »), la estación baja del teleférico y el Pic du Cumulus. La **tecla O** abre la cámara, a pie y en vuelo. El encuadre se valida por dos criterios: la distancia al lugar buscado, y la diferencia entre el encuadre y la mirada del jugador. Cada desafío de foto da de 6 a 12 piezas, una sola vez. No hay prueba de oclusión por el relieve: un objeto escondido tras una cresta puede contar. Es un límite conocido (ver el final del hito).

**Marca de despegue a pie**: un anillo naranja se coloca en el suelo, justo en el punto de cada despegue visible. Se adapta al relieve. Los despegues secretos no tienen marca. La manga de viento existente se mantiene.

Los desafíos se agrupan en la pestaña **Desafíos › Misiones**, en una sección « Cumbres y fotos » que muestra para cada uno si está hecho o pendiente, la recompensa y un consejo. El progreso es un simple indicador en el guardado existente: no hace falta ninguna migración.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V32ChallengeTests"
```

Deben pasar las nueve pruebas de `V32ChallengeTests`: resultado `Réussi!` y `échec : 0`.

En el juego: abre **Desafíos › Misiones** y busca la sección « Cumbres y fotos ». Para una foto, pulsa **O** (a pie o en vuelo) cuando el lugar pedido esté en el encuadre. La marca es el anillo naranja en el suelo, en el despegue visible más cercano.

### ✏️ Ejercicio

Abre la sección « Cumbres y fotos » y lee el consejo de salida de la Dent de la Brise. Ve al despegue visible indicado, localiza el anillo naranja y comprueba que está exactamente sobre el punto de despegue. Repite con un despegue secreto: comprueba que no tiene anillo.

---

## b. Interfaz: brújula, pantalla de título, mapa, rachas, tecla O

### 🧠 Explicación

**Brújula de vuelo.** La brújula es ahora un panel oscuro del kit común. El rumbo aparece en oro dentro de una banda con título, cuya etiqueta ya no flota. El anillo y las graduaciones son sobrios, y la **N** está en oro, para encontrar el norte de un vistazo.

**Diálogos de la pantalla de título** (salir, empezar de nuevo, ajustes, créditos). Están en un marco con título dorado, que se vuelve a leer en cada cambio de idioma. Los botones tienen un papel: « Salir » y « Sí, archivar » van en estilo *peligro*. El diálogo « Tu piloto » conserva su panel.

**Mapa.** Para no saturarlo, los nombres aparecen según el zoom:
- con ×1, solo los despegues, los pueblos, los aterrizajes (nombre corto) y la estación llevan nombre; los personajes se ven con un punto;
- con ×2, aparecen las casas y los caseríos;
- con ×3, aparecen las paradas de lanzadera y las cumbres.

Un mismo nombre se escribe una sola vez: el teleférico no repite su nombre.

**Rachas.** Cada línea de la pestaña **Meteo** muestra ahora el viento medio y las rachas, por ejemplo « Viento 15 km/h, rachas 25 km/h ». Las tarjetas de viento del boletín, en vuelo, tienen una línea « rachas ». Las rachas se calculan a partir del viento medio y de la mayor oscilación de turbulencia alrededor de los despegues.

Dato que conviene conocer: con tiempo calmado o estándar, las rachas siguen siendo modestas. Una jornada de cross añade alrededor de +1 km/h, un frente unos +3 km/h y un foehn unos +15 km/h. No es un error: la simulación añade poca turbulencia cuando hace calma.

**Tecla O.** La tecla O aparece en la ayuda a pie, en la ayuda de vuelo (**F1**) y en la pestaña **Pilotaje** del menú. También aparece en las indicaciones de la parte inferior de la pantalla a pie (« O: cámara »). Todavía no hay tecla de mando para la foto (ver *Límites conocidos*).

**Corrección técnica.** Los anillos de la interfaz (frenos, cuadrante G, contornos de colores) a veces aparecían como un disco lleno y gris tras un cambio de escena. La caché de los anillos se reconstruye cuando el sprite ha desaparecido: los anillos recuperan su forma.

### 🛠️ Práctica

- **Brújula**: en vuelo, mira la brújula del HUD. La **N** debe estar en oro.
- **Pantalla de título**: desde el título, abre « Salir » para ver el diálogo y luego cancela. Comprueba que el título del diálogo sigue en dorado si cambias el idioma en los ajustes.
- **Mapa**: abre el mapa y amplía con los controles del mapa. Los nombres y los iconos cambian en los niveles ×1, ×2 y ×3.
- **Rachas**: abre el menú, pestaña **Meteo**. Cada línea indica el viento y las rachas.
- **Tecla O**: abre la ayuda de vuelo (**F1**) y busca la línea de la tecla O. También debe figurar en la pestaña **Pilotaje**.

Prueba: `V32BulletinGustTests` verifica el cálculo de las rachas.

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V32BulletinGustTests"
```

### ✏️ Ejercicio

En el mapa, con ×1, cuenta los nombres visibles. Pasa a ×2 y luego a ×3: anota las casas, los caseríos y, después, las paradas de lanzadera que aparecen. En la pestaña Meteo, anota el viento y las rachas en tres líneas distintas; la diferencia debe ser mayor cuando el viento es fuerte.

---

## c. Competiciones: fluidez y pantallas de final de manga

### 🧠 Explicación

**Fluidez.** Durante una carrera, el piloto se colocaba dos veces por imagen: una pose para leer los mosquetones y luego la pose real. Los mosquetones dependen solo de la pose; ahora se usa la pose anterior, con una diferencia de unos milímetros. Hay una sola pose por imagen. El tiempo de cálculo del piloto pasa de 4,0 a 2,1 ms por imagen.

En el banco, con calma, la media pasa de 62 a 72 IPS a 78 a 84 IPS (p95 ≈ 16 ms). Con la máquina cargada, de 52 a 55 IPS a 59 a 67 IPS. Los 45 IPS observados en el cliente solo se reproducen bajo carga. La tela (≈ 2,9 ms), las líneas (≈ 1,5 ms) y el piloto (≈ 2,1 ms) siguen siendo los costes principales. Un tercer nivel de detalle para las velas de la IA (de 80 a 300 m) se descartó: no daba una mejora medible y cambiaba lo que se ve.

**Finales de manga.**
- Un jugador fuera de carrera tiene ahora el puesto « — » y el resultado « fuera de carrera », sin piezas. Antes la casilla estaba vacía, pero las piezas eran las del último puesto.
- Tras un accidente, la clasificación final muestra « ¡Enganchado en un árbol! ».
- En francés, el punto se sustituía por una coma en « fijado, »: ahora solo el punto entre dos cifras es coma decimal.
- La clasificación a pie se mueve arriba a la izquierda: tapaba el mensaje de salida y el mapa.

**Texto corregido.** El mensaje « ¡Nuevo récord de la competición! » se mostraba para un récord personal. El francés y el español dicen ahora « récord personal ».

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~Competition"
```

El filtro `Competition` debe dar 53 pruebas superadas, sin fallos.

Para medir el rendimiento, lanza el banco de competición desde el jugador compilado:

```
<app>/Contents/MacOS/ChMickair -screen-width 1600 -screen-height 900 --bench-jeu=competition
```

La medida se escribe en el diario, con la línea « BancJeu competition ».

En el juego: lanza la carrera hike & fly « Subida a la cresta del Soaring » y abandona a pie. El mensaje de salida debe seguir legible, y la clasificación a pie debe estar arriba a la izquierda.

### ✏️ Ejercicio

En una carrera, llega o abandona, y luego lee la pantalla de final. Un jugador fuera de carrera debe mostrar « — » y « fuera de carrera ». Comprueba que la clasificación no tapa el mensaje de salida.

---

## d. Bosque lejano

### 🧠 Explicación

A lo lejos, el bosque mostraba **bloques pálidos** que se tomaban por edificios. La causa eran los árboles lejanos. Más allá de la franja media, cada árbol es un « billboard » (un plano que lleva la silueta del árbol). Su silueta se había calculado con una cámara en el momento de la fabricación. El render daba un color gris plano (alfa 80 %), es decir, un rectángulo pálido por árbol. Los pueblos y el terreno no tenían nada que ver: ocultarlos no cambiaba nada; quitar el streamer del bosque sí eliminaba los bloques.

La corrección calcula la silueta en el procesador, por proyección ortográfica del tronco y del follaje LOD0, con el tono medio del atlas. El encuadre, la malla y los materiales no cambian. Tampoco el coste de render, con menos píxeles cubiertos.

**Límites.** Los tejados y las paredes de los chalets a 2 km siguen viéndose como puntos oscuros en el bosque: es normal a esa distancia. Los tejados no se han retocado (pizarra, chapa, madera), y la mezcla de texturas lejanas de los edificios no se ha ajustado. Los IPS no se han medido para este lote.

### 🛠️ Práctica

En el juego, sube a un punto alto a las 14 h y mira el bosque a 500 m y después a 2 km. Los bloques pálidos ya no deben aparecer entre los árboles. Para una comparación antes/después, el editor de Unity tiene una herramienta de capturas del lote de pueblos; no conviene fiarse de la memoria del render anterior.

Para medir los IPS en el pueblo, lanza el banco del jugador:

```
<app>/Contents/MacOS/ChMickair -screen-width 1600 -screen-height 900 --bench-jeu=village
```

### ✏️ Ejercicio

A las 14 h, desde un punto alto, mira el bosque a 500 m y luego a 2 km. Anota cuántos rectángulos pálidos ves. Después, mira un chalet a 2 km: debe parecerse a un punto oscuro, no a una mancha clara.

---

## e. Nell Varga y vela Rufus: homenaje original

### 🧠 Explicación

El personaje especial **Nell Varga** y la **vela Rufus** se retocan. Todo el dibujo está hecho para el proyecto: el homenaje es original.

**Rostro.** La cabeza es una sola piel de normales suaves, obtenida deformando una cabeza lisa: cortes de anchura, luego relieves locales (arcadas, órbitas, pómulos, nariz fina con punta levantada, mentón). Ya no se añaden esferas. Los ojos almendrados están alojados en la órbita, con línea de pestañas; los labios tienen forma de arco de Cupido; el cuello es más fino. El mismo método sirve para el hombre, con rasgos más marcados.

**Pelo largo** (mujer y Nell). Una cáscara continua sigue el cráneo y cae hasta la mitad de la espalda. Pasa por encima del respaldo de la silla; sin respaldo, queda pegada a la espalda. En vuelo, la melena se pliega hacia atrás. Nell tiene además flequillo.

**Casco abierto de Nell.** Carcasa gruesa y redondeada, borde limpio, pequeña visera, rejillas de ventilación. La barbuquejo sigue ahora la mandíbula, en todos los cascos.

**Silla de Nell.** Conserva el color del equipo del jugador; solo el cinturón es marrón. Sigue la cintura, con sus bolsillos y su emisor.

**Articulaciones.** Brazos, muslos y espinillas tienen extremos redondeados; desaparecieron las bolas de rodilla, codo y hombro.

**Vela Rufus.** Librea rosa carne, borde de ataque y estabilizadores más marcados, bandas negra y oliva, cajones de borde de salida beige, costuras y refuerzos. El rótulo « RUFUS » va en el extradós y plano en los dos estabilizadores: ya no ondula. El pequeño topo-rata está redibujado (contorno nítido, sombreado, patas con dedos, incisivos marfil); una versión simplificada está en el intradós.

**Color de la tienda.** El personaje especial tiene ahora el mismo color rosa que la vela en vuelo, tanto en las vistas previas como en la tienda.

**Presupuesto de triángulos** (postura de vuelo): Nell 40 310, mujer 35 070, hombre 32 346, silla de competición 30 490.

### 🛠️ Práctica

Abre la **tienda** y busca el personaje Nell Varga y la vela Rufus. El rosa de la vista previa debe corresponder al de la vela en vuelo. Para ver el rostro de cerca, quédate en la vista previa del personaje en lugar de en un vuelo lejano.

El presupuesto de triángulos se mide con el banco de postura `V32PilotCaptures`, en el editor de Unity.

### ✏️ Ejercicio

Compara el rosa del personaje en la tienda con el de la vela en vuelo: deben ser idénticos. Después, comprueba que la barbuquejo del casco abierto de Nell sigue la mandíbula cuando el personaje gira la cabeza.

---

## f. Física de vuelo: giro con freno al 50 % y posado sobre la cresta

### 🧠 Explicación

**Giro con el 50 % de freno sostenido.** El objetivo era de 7 a 10 s, sin fuente: se descartó. Se sustituye por **10 a 13 s, con una inclinación de 25 a 35°** para un solo freno (§ 6.2 de la física: 30° corresponden a 10,5 a 12 s). Medida: 12,2 s, 28,7°. La prueba `OneSideBrake50TurnsTight` vuelve a estar activa. El 360° apoyado en la silla (6 a 10 s) sigue abierto.

**Posado sobre la cresta** (paso « sor_4 »). El piloto guionizado se mantenía en el sitio con 50–60 % de freno hasta el suelo. Ahora toma una verdadera final: por debajo de 15 m, sin orejas ni acelerador, con 15 % de freno como máximo. El piloto se posa de pie a 7 m del despegue. La prueba marcada como `[Ignore]` se reactiva.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~OneSideBrake50TurnsTight"
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~StageTests"
```

La primera prueba debe pasar con una duración entre 10 y 13 s. La segunda verifica el posado del paso de cresta.

En el juego: sobre la Cresta del Soaring, haz un giro con un freno sostenido al 50 % y anota el tiempo de una vuelta. Para el posado, acércate a la cresta sin orejas y aterriza de pie.

### ✏️ Ejercicio

En `sim-tests/FlightTests.cs`, busca `OneSideBrake50TurnsTight` y lee el intervalo esperado. Cámbialo temporalmente a 7 a 10 s, vuelve a lanzar la prueba y anota el resultado. Después vuelve a poner 10 a 13 s: el valor original es la referencia.

---

## g. Lección 35: aproximación corta con viento fuerte

### 🧠 Explicación

La lección 35 (nivel avanzado, « Aproximación corta con viento fuerte ») tiene una salida a 45 m, un viento fuerte del noroeste y un objetivo: bajar deprisa hacia el punto de posado, pasar por debajo de 20 m y posarse de pie en la zona de 25 m.

**Qué cambia en la v32.** La lección no se modifica, pero ahora se verifica con viento fuerte: un piloto automático, que se mantiene en el sitio cara al viento, la supera con 9 m/s (posado a 5 m del objetivo) y con 6 m/s (posado a 21 m, para un límite de 25 m).

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~Lesson"
```

Este filtro cubre las pruebas de las lecciones de la escuela (escenarios, alcance, ascendencia y textos).

En el juego: en la escuela, abre la lección 35 (el nivel avanzado se desbloquea tras las anteriores) y repítela hasta el posado.

### ✏️ Ejercicio

Lanza la lección 35 y anota a qué altura pasas por debajo de 20 m. Posa, y mira si estás en la zona de 25 m. Repite una vez con un viento algo menos fuerte, si el juego lo permite, y compara el descenso.

---

## h. Espiral: lo que sigue abierto

### 🧠 Explicación

La espiral no se corrige en la v32. El diagnóstico es el siguiente:

- Hasta 8,5 s, la espiral es creíble: 2,9 G y 16 m/s de caída.
- Después, el radio del piloto disminuye, la rotación aumenta, y la vela pasa al otro lado del eje de la espiral. Entonces vuela de lado (deslizamiento de 14 a 60°), luego se cierra y entra en pérdida (a 12,4 s, 7,2 G como máximo).

**Causa.** La masa aparente se aplica a la aceleración en el marco del mundo. La vela recibe, por tanto, 34 a 45 kg de inercia centrípeta, en lugar de unos 1 kg. Este error es el que hoy estabiliza los giros. Se probó la formulación correcta (la de Kirchhoff): la espiral se vuelve estable, pero a 6,7 G, y se rompen 16 pruebas de vuelo. Se descartó para esta pasada. El detalle está en `docs/es/fisica-referencia.md`, § 15.24.

En la práctica para el jugador: una espiral mantenida más allá de 8 s no es fiable en el juego, y la vela puede cerrarse de lado.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj
```

El resultado cuenta aparte las pruebas ignoradas. La espiral figura entre las pruebas ignoradas de `FlightTests.cs`, con su medida en el mensaje.

En el juego, haz una espiral con freno al 50 % y la silla del lado del freno, y observa la vela después de 8 s.

### ✏️ Ejercicio

Abre `docs/es/fisica-referencia.md` en el § 15.24 y encuentra la cifra de 34 a 45 kg. Explica en una frase por qué un error puede estabilizar los giros, mientras que la formulación correcta da una espiral estable pero demasiado cargada.

---

## Límites conocidos

- **Espiral**: la espiral iniciada sigue entrando en pérdida. Queda por prever el rediseño de la masa aparente; la formulación de Kirchhoff, probada, se descartó (6,7 G, 16 pruebas rotas).
- **360° apoyado en la silla** (6 a 10 s): sigue abierto.
- **Amortiguación**: los criterios D1 y D4 siguen ignorados (§ 15.22 de la física).
- **Rachas**: modestas con tiempo estándar (unos +1 km/h en una jornada de cross, +3 km/h con un frente, +15 km/h con un foehn).
- **Chalets lejanos**: sin retoque. Los tejados (pizarra, chapa, madera) y la mezcla de texturas lejanas siguen pendientes.
- **Rostro de cerca**: los detalles finos (iris, labios, cejas) necesitan una verificación de cerca, que aún no se ha hecho.
- **Pantalla de final tras un accidente**: sin captura. El jugador sigue en vuelo después de recoger la vela a 3 m, porque eso produce una ascendencia, no un posado.
- **Tecla O**: no hay tecla de mando para la foto.
- **Desafíos de foto**: el encuadre no prueba la oclusión por el relieve.
- **Rendimiento en el pueblo**: IPS no medidos para este lote. Verificar con `--bench-jeu=village`.
- **Lección 35**: validada por un piloto automático con 6 y 9 m/s de viento (posado a 21 m y 5 m del objetivo); con 6 m/s, el margen es pequeño.
