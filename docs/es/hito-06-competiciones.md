# Hito 6 (continuación) — Competiciones contra IA

> **Objetivo del hito.** El jugador puede competir contra cinco pilotos virtuales. Dos formatos: la **carrera** (pasar balizas en orden, gana el primero en llegar) y la **precisión** (aterrizar en el centro de un objetivo, gana el más cercano). El hito 16 añade cinco competiciones más (sección f), hasta siete, y un edificio con su organizadora para inscribirse. Las IA vuelan con la **física completa** del jugador mientras estén a menos de 500 m de él (misma vela, mismos mandos), y con una **polar simplificada** (vela cinemática) más allá (sección b). Su controlador solo tiene los mandos de un piloto (frenos, arnés, acelerador). El nivel (principiante, confirmado, experto) ajusta sus reglajes, nunca la física.

> **Cómo leer este curso.** Cada noción tiene tres bloques:
> - 🧠 **Explicación**: el «por qué» y el «cómo», con los conceptos y el código.
> - 🛠️ **Práctica**: lo que escribes en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: un cambio concreto con un resultado verificable.

**Requisito:** [hito-06-misiones-escuela.md](hito-06-misiones-escuela.md) (el marco `IFlightTask`, las balizas, la título «Cross»).

**Mapa del repositorio (añadidos):**

```
Chmickair/
├── sim-tests-missions/CompetitionTests.cs    pruebas: piloto IA, LOD, carrera, precisión, progresión
│   PolarTests.cs                             calibrado de la polar frente a la física completa
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Competition/              LÓGICA PURA (sin UnityEngine)
    │   ├── AiPilot.cs · PolarFlight.cs · Competitor.cs
    │   ├── CompetitionCatalog.cs · CompetitionRun.cs · CompetitionProgress.cs
    ├── Scripts/Game/Competition/             VISUALIZACIÓN Y JUEGO (UnityEngine)
    │   ├── CompetitionController.cs · CompetitorViews.cs · CompetitionHud.cs
    └── Editor/Captures/CompetitionCaptures.cs  banco de capturas
```

---

## a. El piloto virtual: los mandos de un piloto

### 🧠 Explicación

El piloto virtual (`AiPilot.Decide`) recibe lo que ve un piloto: posición, rumbo, variómetro, altura y punto objetivo. Responde con cuatro órdenes: **giro** (freno de un solo lado, para el enrollado), **sellete** (giro suave, sin freno), **frenos a dos manos** y **acelerador**. Son las mismas entradas que el teclado.

- **Tránsito**: rumbo a la siguiente baliza. Se enrolla cuando el variómetro suavizado supera un umbral de entrada y sale por debajo de un umbral más bajo (histéresis). El acelerador solo se usa en línea recta y con altura de sobra.
- **Aproximación**: apunta al punto, desciende con **medios frenos proporcionales** a la altura de más y redondea a 3 m del suelo con la ley de frenos ya probada.
- **Niveles**: umbrales de variómetro, freno de enrollado, error de puntería, margen de planeo (`AiLevels.Of`).

**Enrollado en térmica.** La IA se enrolla cuando el variómetro suavizado sube; **sondea** el aire a 25 m a derecha e izquierda (campo de viento real de la meteorología) para recentrar el giro, y sale al bajar la térmica o al **techo** fijado (300 m sobre la salida en carrera). Medido: en una térmica real (preajuste cross, 13 h) un experto gana unos 90 m en 4 min.

**Espiral de aproximación.** Si está demasiado alto para la finura máxima, la IA espirala en el sitio a 0,3 de freno, con el sentido fijado, hasta que la finura vuelve a ser alcanzable. La espiral a 0,5 entra en picado al cabo de un minuto. El **sentido de giro queda fijado** al entrar en térmica o en espiral: cambiarlo a mitad del giro hace picar la vela.

### 🛠️ Práctica

En `unity/ChMickair/Assets/Scripts/Sim/Competition/AiPilot.cs` busca `Transit` y `Landing`. Ejecuta las pruebas del piloto:

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionTests.AiTurns|FullyQualifiedName~CompetitionTests.AiCircles|FullyQualifiedName~ApproachBrakes"
```

### ✏️ Ejercicio

Pon el umbral de entrada del nivel «Confirmado» en 0,3 m/s en `AiLevels.Of`. Vuelve a lanzar `AiCirclesWhileTheVarioClimbsAndLeavesWhenItWeakens`: debe seguir pasando. Explica por qué un umbral demasiado bajo hace que las IA se enrollen con viento débil y cuánto cuesta en tiempo de carrera.

---

## b. Cuando la física es demasiado costosa: la polar

### 🧠 Explicación

Una vela completa cuesta unos **100 µs por paso de simulación** (medido en Release). Para 5 IA a 120 Hz, eso ya supera un milisegundo por imagen en un ordenador de sobremesa, y más en el navegador. La elección, como pide el cuaderno de cargas:

- **A menos de 500 m del jugador**: física completa (`Paraglider`, las mismas velas).
- **Más lejos**: **polar simplificada** (`PolarFlight`): velocidad aire, seno parabólico alrededor del trim, rumbo a 48°/s × freno de giro, y viento y térmicas reales del preajuste. Los obstáculos (árboles) no se simulan para una IA lejana.

El paso de un modelo a otro conserva posición, rumbo y velocidad (`Competitor.EnterFull` / `LeaveFull`). Calibrado frente a la física completa:

| Medida | Física completa | Polar |
|---|---|---|
| Seno en trim | 1,21 m/s | 1,20 m/s |
| Seno con acelerador 0,8 | 1,87 m/s | 1,84 m/s |
| Giro con freno 0,5 | 25,1 °/s | 24,0 °/s |

### 🛠️ Práctica

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~PolarTests" --logger "console;verbosity=normal"
```

### ✏️ Ejercicio

Cambia `Competitor.FullRadiusM` a 1 000 m y mide el tiempo de la suite de carreras antes y después. Explica por qué la ganancia solo viene de las IA lejanas.

---

## c. Carrera y precisión: dos manches, un mismo motor

### 🧠 Explicación

`CompetitionRun` gestiona una manche. Cada concursante (incluido el jugador) tiene un avance en las balizas (`GateCourse`) o una distancia al punto de aterrizaje.

- **Salida común en el aire**: 5 s de cuenta atrás con las IA quietas; las balizas solo cuentan después de la salida.
- **Carrera**: gana quien cruza primero la última baliza. Quien aterriza antes de llegar queda fuera.
- **Precisión**: todos aterrizan y se clasifican por la distancia al centro. Una caída queda fuera.

| Competición | Salida | Recorrido | Título | Tiempo |
|---|---|---|---|---|
| Carrera de los Alpages | Despegue de los Alpages, +600 m | Baliza del Soaring, luego Saint-Aile (5,7 km) | Cross | Mañana azul |
| Precisión en Saint-Aile | Cresta del Soaring, +120 m | Aterrizaje de Saint-Aile | Despegue | Calma |

**Resultados medidos** (región real, 5 IA): carrera con física completa, principiantes 379–441 s, confirmados 354–387 s, expertos 322–377 s (4 de 5 llegan). Precisión en polar: aterrizajes a 4–7 m del centro en aire en calma (experto y principiante, 3 semillas).

### 🛠️ Práctica

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionTests.CountdownFreezes|FullyQualifiedName~CompetitionTests.RaceAi|FullyQualifiedName~CompetitionTests.CompetitionOnTheRealRegion|FullyQualifiedName~CompetitionTests.ExpertsInFullPhysics" --logger "console;verbosity=normal"
```

### ✏️ Ejercicio

En `CompetitionCatalog.All`, haz que la carrera pase solo por `"atterro_soaring"` (una baliza) en lugar de dos. Vuelve a lanzar `CompetitionOnTheRealRegion…`: debe pasar, con un tiempo menor. Explica por qué una carrera de una baliza es más fácil de terminar para una IA.

---

## d. Progresión: premios y mejor puesto

### 🧠 Explicación

Los premios siguen el puesto (`CompetitionCatalog.PrizeTable`: 30, 20, 12, 8, 5, 3 para los seis primeros). `CompetitionProgress.Record` solo paga la **diferencia** con el mejor puesto anterior, para que repetir una manche ya clasificada no dé dinero. Los resultados se guardan en `Inventory.Flags` (clave `competitions`), en `progress.json`.

### 🛠️ Práctica

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~PrizesPayOnlyAnImprovement"
```

### ✏️ Ejercicio

Haz que cada puesto pague siempre el premio completo. Vuelve a lanzar `PrizesPayOnlyAnImprovementOfRank`: debe fallar. Explica por qué la regla de la mejora protege la economía del juego.

---

## e. El juego: salida, clasificación, resultado

### 🧠 Explicación

`CompetitionController` lanza la manche desde la pestaña «Misiones» (sección Competiciones, con selector de nivel de las IA). La salida sigue la secuencia de las misiones: a pie en el despegue, meteorología impuesta y, después, el parapente se coloca **en vuelo** en el punto de salida (`ValleyBootstrap.StartFlightAt`). Recoger la vela o teletransportarse abandona la manche sin premio. El resultado se muestra ocho segundos y el menú «En el suelo» espera a que termine: un solo panel a la vez.

Las IA cercanas tienen la **vela completa** (`ParagliderView`); las demás, un **marcador** (una placa del color de su vela, orientada por el rumbo). La clasificación en directo (`CompetitionHud`) muestra puesto, nombre, estado y valor.

### 🛠️ Práctica

Abre el menú (Tab), pestaña **Misiones**, baja a la sección **Competiciones**. Elige el nivel de las IA con el botón de la parte inferior de la ficha (cambia: principiante, confirmado, experto). Empieza la competición a pie.

Para capturas sin jugar:

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.CompetitionCaptures.Run -captureDir "$PWD/unity/ChMickair/Captures/competitions"
```

### ✏️ Ejercicio

En `CompetitorViews.Update`, baja el umbral de vela completa de `Competitor.FullRadiusM` a 150 m. Lanza el banco: las velas de las IA desaparecen durante la carrera y quedan los marcadores. Explica qué percibe el jugador y por qué la distancia a la que ya no se distingue una vela es un criterio de diseño.

---

## f. Hito 16: edificio, siete competiciones, precisión en serie, guiado y fin de prueba

### 🧠 Explicación

**El edificio y la organizadora.** El refugio de la organizadora Hélène (`Npcs.Organiser`) es el edificio de las competiciones: `WorldLayout.HallScale` (×1,5) en Saint-Aile, a 60 m del pueblo, sobre un terreno llano comprobado (desnivel < 1,5 m bajo la huella, fuera de los senderos, sin solapes). Su rótulo está en tres idiomas (`VillageBuilder.HutSign`). Aparece en el mapa y el GPS (marca de la casa, etiqueta «Competiciones · Vuelo libre») y en «Ir a…» (grupo Competiciones, `MainMenu.HallRows`).

**La inscripción.** En la conversación con Hélène: la lista de pruebas (`CompetitionInfo.List`), el palmarés (`CompetitionInfo.Palmares`) y una inscripción por prueba (`comp_reg:<id>`). Una inscripción exige la título de la prueba, existe de una en una y se consume en la salida (`CompetitionProgress.Consume`).

**Las siete competiciones** (`CompetitionCatalog.All`), dos formatos de origen (carrera, precisión) y cinco añadidos en el hito 16: carrera de los Alpages (carrera, título Cross), precisión en Saint-Aile (precisión, Decollage), carrera larga del Cumulus (carrera de tres balizas, unos 11 km, Siv, ×2), velocidad desde la Brisa (carrera cronometrada en descenso, Cross), distancia libre (la mayor distancia en línea recta desde el Cumulus, Cross, ×2), precisión en serie (tres mangas desde la Cresta del Soaring hasta Saint-Aile, Cross, ×2, el total puntúa) y duración en el soaring (tiempo en el aire con alas Nanard, Decollage).

**Precisión reforzada.** El objetivo (`MissionScene`) tiene círculos concéntricos cada 2,5 m hasta 10 m y un punto central de 10 cm. La puntuación se lee en centímetros bajo el metro y en metros por encima (`CompetitionHud.Score`). La tabla de puntuaciones es la clasificación en directo: cada aterrizaje entra con su distancia.

**Fin de la prueba.** Cuando el jugador aterriza, su marca queda fijada (`CompetitionController.NotePlayerEnded`). Las IA terminan. La clasificación final es entonces definitiva: puesto, marca, monedas y récord.

**Avance rápido.** `CompetitionRun.Skip` avanza con pasos fijos (los mismos pasos y el mismo tiempo que en tiempo real): el resultado no depende del reparto en imágenes (prueba `FastForwardGivesTheSameResultAsRealTimeSteps`). F lleva a las IA hasta el final de la manga; G (precisión) hasta la aproximación final, cuando todas están a menos de 400 m. Solo se puede usar cuando el jugador ya no vuela.

**Guiado.** Arriba de la pantalla (`GateGuide`): una flecha respecto al rumbo, el número de baliza, la distancia y el desnivel; debajo, la altitud a la que hay que llegar con la finura actual y si es alcanzable. Una baliza validada suena y muestra un aviso. El GPS apunta a la misma baliza. Las balizas tienen tres colores: validada, siguiente (cian) y meta (oro).

**Límite medido: la física completa de las IA de precisión.** El aterrizaje con física completa no es fiable con el pelotón: a 250 m del objetivo, las alas del pelotón caen en vertical (`EVENT_FALL_VERTICAL`); con el ala niko_bio, cuatro de cinco aterrizan a 11–18 m. Ninguna ley de flare probada hace aterrizar a todas. Las IA de precisión siguen en polar y se muestran con su marcador. Ver límites.

### 🛠️ Práctica

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionFormatsTests"
cd ../sim-tests-world
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionHallTests"
cd ..
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageBuilder.Build
```

### ✏️ Ejercicio

En `CompetitionController.ApproachM`, cambia 400 m por 1 000 m. Vuelve a lanzar una precisión (p. ej. «Precisión en serie») y pulsa G tras tu aterrizaje. Explica por qué la avance rápida se detiene antes y qué ves menos de las IA al llegar.

---

## Actualización v18: intentos, niveles, dispersión

### 🧠 Explicación
- **Inscripción = 3 intentos.** Una salida consume uno; una manga abandonada antes del aterrizaje lo devuelve (`CompetitionProgress.Refund`). La organizadora ya conocida permite **renovar** desde la pestaña Desafíos › Misiones («Inscribirse (3 intentos)»).
- **Una semilla por intento** (`CompetitionCatalog.AttemptSeed`): meteorología y pilotos IA cambian de un intento a otro y son reproducibles para un número dado.
- **Niveles**: principiante ×1, confirmado ×1,5, experto ×2 en monedas. **Récords separados por nivel** (`CompetitionProgress.LevelKey`).
- **Dispersión de aterrizajes** (`AiPilot`): el error de puntería se mantiene hasta 8 m del suelo (antes se borraba desde 65 m hasta 5 m), y la zona muerta de rumbo de aproximación pasa de 4° fijos a una tolerancia lateral de 1,5 m. Dispersión anunciada: ±25 m, ±10 m, ±3 m. Medidas: principiante 12,0 m de media (antes 11,6), confirmado 5,2 m (antes 6,0), experto 4,4 m (antes 6,0). El suelo de ~4 m del experto viene del resto de la aproximación.

### 🛠️ Práctica
Pruebas: `sim-tests-missions/CompetitionAttemptsTests.cs`. Capturas: `docs/captures/missions/v18_competition_expert.png`, `v18_competition_debutant.png`, `v18_competition_renouvellement.png`.

### ✏️ Ejercicio
Un experto mejora su 3.º puesto (24 monedas: 12 × 2) a primero (60 monedas: 30 × 2): recibe 36 monedas más.


Límites v18: los récords v17 cuentan para el nivel principiante; la dispersión medida de los expertos sigue en torno a 4 m.

## Límites conocidos

- **Precisión: las IA se quedan en polar.** En física completa, a 250 m del objetivo, el aterrizaje falla con la mayoría de las alas del pelotón (caída vertical, «EVENT_FALL_VERTICAL»): la aproximación baja más rápido de lo que prevé la polar. Ninguna ley de redondeo probada las resuelve todas (sección f). Consecuencia: las IA en polar (precisión y carrera lejana) se muestran con ala y piloto cinemáticos (`KinematicWing`: inclinación tan φ = V·ω/g, flare visual, el piloto se levanta, el ala cae), ajustados a su trayectoria; su aterrizaje se calcula en polar.
- **Búsqueda de ascendencia solo local.** La IA sondea el aire a 25 m para recentrar su giro, pero no busca térmicas fuera de su alcance.
- **Salida en el aire, no en el despegue.** 600 m para la carrera, 120 m para la precisión.
- **Obstáculos y polar.** Los árboles no afectan a las IA lejanas.
- **Sin incidentes para las IA.** Solo el jugador conserva sus reglajes.
