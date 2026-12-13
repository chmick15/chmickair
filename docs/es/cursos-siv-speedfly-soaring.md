# Cursos: SIV, speedfly y soaring de ladera

> **Objetivo.** Tres cursos por niveles, fuera del programa de la escuela: el **SIV** sobre el lago (con paracaídas de reserva), el **speedfly** en el Corredor del Speedfly, y el **soaring de ladera** en la Cresta del Lago, a la orilla del lago. Cada nivel es un ejercicio con un objetivo escrito, una meteorología fijada, un éxito comprobado y unas monedas a la primera superación. El nivel siguiente se abre al superar el anterior. Las licencias y la progresión de la escuela no cambian.

> **Cómo leer este documento.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el «porqué» y el «cómo», con los conceptos y el código.
> - 🛠️ **Práctica**: lo que haces en el juego o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado comprobable.

**Requisitos previos:** haber leído [jalon-06-missions-ecole.md](../fr/jalon-06-missions-ecole.md) (la tarea de vuelo, `LessonTask`, los pasos).

**Mapa de archivos (añadidos de la v30-D):**

```
Chmickair/
├── sim-tests-missions/StageTests.cs            NUEVO: estructura, progresión, viabilidad, escenario del paracaídas, textos
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Missions/Stages.cs          NUEVO: niveles, lugares, referencias, pasos, progresión, consejo de equipo
    ├── Scripts/Game/Missions/MissionController.cs   StartExercise, SettleExercise (resultado, monedas, reserva prestada)
    ├── Scripts/Game/Missions/MissionsMenu.cs   cuarta subpestaña «Stages», ficha, «Equipar la recomendación»
    ├── Scripts/Game/Missions/MissionHud.cs     título del resultado de un nivel de curso
    ├── Scripts/Game/Play/PlayHud.cs            conexión del lanzamiento de un nivel
    └── StreamingAssets/i18n/strings.csv        claves ST_* (FR, EN, ES)
```

`Lessons.cs` no se modifica: los pasos de los cursos reutilizan los tipos `LessonStep`, `LessonTask` y `LessonAim`, y copian sus pequeños auxiliares (`TurnStep`, `GainStep`, `PathStep`, `GateStep`, `LandingStep`, `CollapseStep`, `RecoverStep`).

---

## a. Un curso, niveles

### 🧠 Explicación

Un **nivel** (`StageExercise`) es una tarea de vuelo como una lección: un lugar, una meteorología, un despegue en tierra o en vuelo, pasos (`LessonStep`) ejecutados por `LessonTask`. Un nivel no se consulta en el programa: tiene su propio rango (`Level`, de 1 a 7, 4 o 5), sus monedas y sus reglas (incidentes activados para los cierres, reserva prestada).

El catálogo (`StageCatalog.All()`) contiene los dieciséis niveles, curso a curso, en orden:

| Curso | Lugar | Salida | Meteorología | Niveles |
|---|---|---|---|---|
| SIV sobre el lago | orilla del lago (rumbo al agua) | en vuelo, 150 m | `blue_morning` | 7 |
| Speedfly | Corredor del Speedfly (`deco_couloir_speedfly`) | en tierra | `blue_morning` | 4 |
| Soaring de ladera | Cresta del Lago (`deco_crete_lac`) | en tierra | `soaring` (nivel 5: `post_frontal`) | 5 |

La progresión está en `StageProgress`: guarda los niveles superados (`passed`) y los ya pagados (`paid`) bajo la clave `stages` de los «flags» del inventario. Un nivel está abierto si es el primero de su curso, si está superado, o si lo está el anterior. Las monedas se pagan una sola vez por nivel.

```csharp
// unity/ChMickair/Assets/Scripts/Sim/Missions/Stages.cs
public bool Unlocked(StageExercise e)
{
    if (e == null) return false;
    if (Passed(e.Id) || e.Level <= 1) return true;
    var prev = StageCatalog.Previous(e);
    return prev == null || Passed(prev.Id);
}
```

El menú «Desafíos» tiene una cuarta subpestaña, **Stages** (`MissionsMenu`). Un grupo por curso, y luego los niveles: verde si está superado, dorado si falta, gris si está bloqueado. El botón **Comenzar** solo funciona a pie, como en un desafío. El lanzamiento pasa por `ExerciseRequested` (PlayHud), así que un nivel empieza en el sitio, sin pasar por el monitor.

### 🛠️ Práctica

1. Abre el menú (Esc), luego **Desafíos**, y después **Stages**. Verás tres grupos y dieciséis niveles; solo el primer nivel de cada curso está abierto.
2. Pulsa «1. Orejas»: la ficha da el lugar, la meteorología, el número de niveles superados y las monedas.
3. Supera el nivel, vuelve, y el siguiente estará abierto; el mensaje anuncia «Nivel siguiente abierto».

Comprobación automática: `tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.ProjectSetup.Run` (0 «error CS») y `dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~StageTests"` (11 pruebas).

### ✏️ Ejercicio

Haz que el primer nivel del speedfly se abra **después** de superar el primer nivel del SIV. Modifica `StageProgress.Unlocked` para ese caso (un curso que exige otro) y escribe la prueba que lo verifica en `StageTests.cs`. Di qué pasa con la regla «un nivel por curso».

---

## b. SIV sobre el lago, con paracaídas de reserva

### 🧠 Explicación

El SIV se entrena sobre el agua del lago, con un **paracaídas de reserva prestado por el monitor** durante todo el curso (`NeedsRescue`). La vela del piloto no se cambia: al parar, vuelve la reserva de origen, o su ausencia (`MissionController.Stop`).

La salida es una **orilla**: un punto fijo a 455,5 m de altitud, a 50 m del agua, con el rumbo puesto hacia el lago (rumbo 0). No se coloca al piloto sobre el agua: el caminante se teletransporta a la tierra, y luego la vela arranca a 150 m sobre ese punto (`StartFlightForBench`). El relieve real lo confirma (`SivStartsFromTheLakeShoreFacingTheWater`).

| Nivel | Pasos (éxito) | Monedas |
|---|---|---|
| 1. Orejas | orejas sostenidas 3 s (caída > 2 m/s), soltadas 1 s, vuelo recto 4 s | 2 |
| 2. Cierre asimétrico | vuelo estable 5 s, cierre a la izquierda provocado, reapertura, contra-asiento (freno derecho 2 s), recuperación 5 s | 3 |
| 3. Pérdida frontal simulada | vuelo estable 5 s, cierre frontal provocado, recuperación 5 s | 3 |
| 4. Wing-over | dos wing-overs de 180°, izquierda y luego derecha, sin bajar de 40 m | 3 |
| 5. Espiral con frenada | espiral de 360° con freno (30 % como mínimo), salida limpia 4 s por encima de 40 m | 4 |
| 6. Cabeceo y balanceo | acelerador 2 s, soltado 2 s, arnés a la izquierda 2 s, a la derecha 2 s | 4 |
| 7. Lanzamiento del paracaídas de reserva | reserva abierta a 30 m del suelo como mínimo (mantener `{k:r}` 1 s) | 5 |

Los cierres usan `ProvokeCollapse` y `ProvokeFrontalCollapse`, que solo actúan si los incidentes están activados (`NeedsIncidents`, niveles 2 y 3). La reserva se lee con `RescueChute.Open`: una reserva abierta no cuenta como fin de vuelo (`TaskRules.Ended` no la ve).

```csharp
// Stages.cs: nivel 7, superado en cuanto la reserva está abierta
steps.Add(new LessonStep { TextKey = "ST_SIV7_DEPLOY", Done = (pg, dt) => pg.Rescue.Open || pg.Rescue.Used });
```

### 🛠️ Práctica

1. Ve a la orilla del lago (en el mapa: Aterrizaje del Lago, y la orilla al oeste). Lanza el nivel 1 desde el menú: te dejan en el aire a 150 m, de cara al lago.
2. En el nivel 2, el cierre se provoca al entrar en el paso; deja que la vela se reabra y luego tira del freno del lado abierto.
3. En el nivel 7, mantén `{k:r}` un segundo: la reserva se abre y el nivel queda superado.

Prueba con escenario: `SivReserveLevelIsPassedWhenTheReserveIsOpen` (reserva desplegada a 150 m, nivel superado).

### ✏️ Ejercicio

Añade un paso «contra-asiento a la derecha» en el nivel 2, simétrico al de la izquierda (un segundo cierre, lado derecho). Comprueba que `Build` no da el mismo paso dos veces y que el nivel 2 sigue siendo superable en `SivLevelsWithCollapsesRunWithTheIncidentsOn`.

---

## c. Speedfly en el Corredor del Speedfly

### 🧠 Explicación

El **Corredor del Speedfly** (`deco_couloir_speedfly`) es una pendiente empinada de verdad, encima de la aldea de la Brisa (lote V33-SPEEDFLY-2). El despegue está a 2 012 m, en un hombro a 27°; la línea de pendiente baja hacia el norte (rumbo 6°). En 1 075 m en línea recta pierde 551 m: **27,1° de media**. Por tramos de 50 m, la pendiente va de 14° a 51° (un resalte corto hacia 250 m); 16 tramos de 18 tienen 20° o más. El aterrizaje está en el **rellano de abajo**, a 1 461 m (pendiente local de 5 a 7°). Toda la ladera es prado: ningún árbol en una banda de ±60 m, ningún edificio, y el teleférico está a más de 10 km.

**Por qué se ha trasladado.** El antiguo corredor (`deco_speedfly`, encima de los Prados) solo tenía 12° de pendiente media (212 m en 1 000 m): eso no es speedfly. Se buscó en el relieve existente (sin modificarlo) una línea de 25 a 40° en 600 a 1 200 m, con un aterrizaje llano y acceso a pie. Tres candidatos:

| Candidato | Pendiente media | Tramos de 50 m | Desnivel | Aterrizaje | Árboles que quitar | Acceso |
|---|---|---|---|---|---|---|
| **Brisa** (elegido) | 27,1° en 1 075 m | 14 a 51° | 551 m | rellano 5-7° | ninguno | sendero de 2,7 km desde el despegue de la Brisa (parada de lanzadera de la aldea) |
| Venturi (8 650, 5 760) | 27,5° en 1 080 m | 14 a 39° | 562 m | rellano en el bosque | ~2 500 (bosque denso) | 600 m fuera de sendero, luego sendero del Venturi |
| Cross (−4 200, −5 950) | 29,0° en 1 150 m | 13 a 37° | 637 m | 13-14° (no llano) | ~1 600 | 750 m fuera de sendero, sin aldea |

El antiguo lugar sigue siendo un despegue, renombrado **Balcón de los Prados**: Chus sigue allí, con su desafío de precisión hacia los Prados, y la carrera de los Prados sale de allí. Ya no tiene banda sin árboles ni balizas.

**Acceso.** El sendero `acces_couloir_speedfly` (2,7 km, D+ 521 m) sale del despegue de la Brisa, bordea el corredor a más de 75 m de la línea y sube en zigzag hasta el despegue. Se puede andar en todo su recorrido (pendiente del terreno por debajo de 45°).

**Recomendación de equipo, antes del curso.** El menú muestra una línea «Equipo recomendado» en cada nivel de speedfly: una vela pequeña y rápida (**Cometa 1**, o en su defecto la **Mini**), un **arnés ligero** y un **casco integral**. Para cada artículo, el texto dice «lo tienes» o «por comprar». Si posees un artículo recomendado que no llevas puesto, aparece el botón **Equipar la recomendación** (solo a pie; la vela cambia solo recogida, como en la tienda). Sin el material, el botón no aparece y la ficha lo indica.

| Nivel | Pasos (éxito) | Monedas |
|---|---|---|
| 1. Vuelo rasante siguiendo la ladera | salida, y luego 200 m en línea recta entre 3 y 30 m del suelo | 2 |
| 2. Slalom entre balizas | tres balizas (cilindros de 55 m), a 260, 520 y 780 m sobre la línea de pendiente, desplazadas 90 m alternativamente | 3 |
| 3. Carving cerca del relieve | dos virajes de 180° con freno (30 % como mínimo), sin bajar de 6 m (fallo «demasiado bajo» por debajo) | 3 |
| 4. Aterrizaje rápido | acelerador pisado 2 s a 12 m del suelo como mínimo, luego aterrizaje a 30 m del punto marcado, 1 075 m aguas abajo | 4 |

**Viabilidad.** La dificultad ya no es llegar sino **bajar lo suficiente**. La ladera tiene una finura de 1,9 (1 075 m para 551 m). Desde el lote V33-SPEEDWING, la Cometa 1 es una verdadera vela de speedfly (banco en aire en calma, 85 kg: finura 4,4 en trim, 54 km/h; 73 km/h acelerada, finura 2,9; **2,0 con orejas + acelerador**, 6,6 m/s de caída). Sigue planeando más que la ladera: las orejas con el acelerador, y los virajes en S, la hacen bajar al ritmo del relieve. Las orejas solas ya no la ponen en parachutaje (finura 2,4). Cuidado: más del 30 % de freno de un lado, o 0,8 de arnés, la hacen entrar en barrena; orejas + mucho arnés también.

**Piloto guiado (pruebas `ScriptedSpeedflyPilotFliesTheWholeCorridorAndLandsOnTheSpot` y `…FromOtherStarts`).** Salida en vuelo 54 m después del despegue, a 20 m del suelo. Técnica: manos arriba al salir del despegue; luego altura buscada de 18 m: acelerador, orejas + acelerador, virajes en S suaves con el arnés cuando va demasiado alto; alas niveladas por debajo de 12 m. En la final (últimos 150 m): de cara al punto, desvío lateral corregido, arnés guiado por la inclinación (sin balanceo). El piloto compara el aterrizaje previsto en vuelo limpio (6 m recorridos por metro de altura en el rellano, más 30 m de recogida) con la distancia al punto. Demasiado largo: orejas + acelerador por encima de 8 m, acelerador dosificado y luego un poco de freno más abajo. Recogida a 3 m (más arriba si la caída es fuerte), guiada por el variómetro. Resultado: nunca por debajo de **16 m** del suelo en la parte empinada (media **41 m**), aterrizaje de pie a **9 m del punto** (nivel 4 superado). Con otras cuatro salidas (desplazadas, más altas, otras meteos), aterriza a 19-28 m del punto. El slalom (nivel 2) también pasa.

**Límite conocido.** El margen es pequeño: una salida aterriza a 28 m para 30 m pedidos. Se probaron los virajes en S en la final (toma de tierra en S): con orejas, hacen entrar la vela en barrena cerca del suelo; sin orejas, no pierden bastante. Por eso el piloto los hace en el corredor, no en la final. En el resalte de 45-50°, el piloto sigue pasando a 60-80 m del suelo (allí la ladera es dos veces más empinada que la finura con orejas + acelerador).

### 🛠️ Práctica

1. Abre la ficha «1. Vuelo rasante»: la línea «Equipo recomendado» dice lo que tienes. Si tienes la Cometa, el botón «Equipar la recomendación» aparece a pie.
2. Despega y mantente entre 3 y 30 m del suelo durante 200 m: el contador de la consigna avanza.
3. En el nivel 4, el acelerador debe pisarse en vuelo, a 12 m del suelo como mínimo, antes del aterrizaje. El guiado lleva al punto marcado, a 1 075 m. ¿Demasiado alto encima del rellano? Orejas + acelerador en línea recta, y suéltalas antes de 8 m para que la vela se estabilice antes de la recogida.

Prueba: `SpeedflySlalomGatesAlternateAcrossTheFallLine` (balizas en orden, alternadas) y la viabilidad del aterrizaje indicada arriba.

### ✏️ Ejercicio

Lanza la prueba `TheCorridorIsARealSpeedflySlope` y lee la pendiente de cada tramo en la salida. Luego, en el piloto guiado (`DescentPilot`), pasa `TargetAglM` de 18 a 30 m: ¿cambia la altura media en el corredor? ¿Y el punto de aterrizaje? Explica por qué con la finura 2,1 de orejas + acelerador.

---

## d. Soaring de ladera en la Cresta del Lago

### 🧠 Explicación

La **Cresta del Lago** (`deco_crete_lac`, 704,6 m, pendiente de 17,9° hacia el norte-noroeste) domina el lago: el agua empieza a 1,2 km al pie de la pendiente. No es una costa marina (no hay en el valle): es la **orilla del lago**. El preajuste `soaring` (viento del norte) da una corriente ascendente de ladera casi permanente (`LiftShare` en 1,00 en un radio de 1,5 km). El nivel 5 pasa al preajuste `post_frontal` (viento fuerte del noroeste, 28 km/h).

La **banda** del nivel 1 se define respecto a la línea de la cresta: delante de la cresta (0 a 250 m), a 400 m como máximo a cada lado, entre 10 y 200 m del suelo. Se exigen 60 s **seguidos**: `Hold` vuelve a cero si la condición se rompe.

| Nivel | Pasos (éxito) | Monedas |
|---|---|---|
| 1. Mantener la banda | 60 s seguidos en la banda, entre 10 y 200 m | 3 |
| 2. Ocho frente a la ladera | cuatro medias vueltas de 180° alternadas, sin bajar de 15 m | 3 |
| 3. Ganar altura | 20 m ganados en la corriente ascendente (variómetro positivo) | 4 |
| 4. Aterrizaje en la cresta | vela en el suelo y de pie a 40 m del despegue como máximo | 5 |
| 5. Viento fuerte con acelerador | acelerador 3 s a 15 m del suelo como mínimo, luego 30 s quieto a menos de 150 m | 4 |

**Aterrizaje en la cresta (nivel 4): no comprobado.** El aterrizaje se hace en el punto de salida, subiendo la ladera desde la banda; el relieve y la corriente lo hacen plausible, pero ningún piloto con escenario lo ha recorrido. Se entrega tal cual, a validar en el juego antes de darlo por hecho.

### 🛠️ Práctica

1. Lanza el nivel 1: el guiado y el panel de pasos indican la consigna. Mantente delante de la cresta 60 s sin salir de la banda (si sales, el contador vuelve a cero).
2. En el nivel 3, el desnivel solo cuenta en la corriente ascendente: una subida perdida no cuenta, y la barra de pasos avanza al final del paso.
3. En el nivel 5, la vela está sometida al viento fuerte: mantén el acelerador 3 s y luego quédate quieto.

Prueba: `SoaringCrestHasRidgeLiftOnMostOfTheTimeWithTheSoaringPreset` (corriente de cresta por encima de 1/3 de los instantes).

### ✏️ Ejercicio

Ensancha la banda del nivel 1 a 600 m a cada lado (`BandWidthM`). Vuelve a ejecutar la prueba de corriente y explica por qué no cambia: qué mide `LiftShare` y qué no mide (la posición del piloto).

---

## e. Lo comprobado y lo pendiente

### 🧠 Explicación

Tres niveles de prueba, por ejercicio:
- **Estructura** (todos los niveles): rangos, preajustes conocidos, monedas entre 2 y 5, pasos construidos, textos en fr, en y es.
- **Viabilidad en el relieve real**: finura del aterrizaje speedfly, corriente de la cresta, salida en la orilla frente al agua.
- **Escenario con piloto guiado**: solo el nivel 7 del SIV (la reserva) se recorre de principio a fin con un piloto guiado.

Los demás pasos (orejas, cierres, virajes, ganancia, viento) usan los mismos tipos de pasos que las lecciones ya recorridas por un piloto guiado (`LessonScenarioTests`), pero aquí no se vuelven a recorrer en el relieve real. El aterrizaje en la cresta (soaring, nivel 4) no está comprobado.

### 🛠️ Práctica

Ejecuta `tools/unity_batch.sh` y después la suite `StageTests` para ver los dieciséis niveles construidos y las tres medidas de viabilidad que imprimen las pruebas.

### ✏️ Ejercicio

Escribe un escenario con piloto guiado para el nivel 4 del soaring (aterrizaje en la cresta): un piloto que sube la banda y luego aterriza en el punto de salida. Si la finura o la corriente no bastan, cambia el nivel (radio, preajuste) y anota qué cambiaste.

---

## Cambios, para el CHANGELOG (a revisar)

- **Stages**: tres cursos por niveles (SIV sobre el lago con reserva, speedfly en el Corredor del Speedfly, soaring en la Cresta del Lago), dieciséis niveles, monedas a la primera superación, nivel siguiente abierto. Pestaña «Stages» en Desafíos. Pruebas `StageTests`.
- **Speedfly**: recomendación de equipo (Cometa 1 o Mini, arnés ligero, casco integral), botón «Equipar la recomendación» si se posee el material.
