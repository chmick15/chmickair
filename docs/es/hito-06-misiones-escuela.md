# Hito 6 — Misiones y escuela

> **Objetivo del hito.** Hasta aquí, el jugador vuela como quiere, sin meta. Este hito añade dos modos de juego: la **escuela**, doce lecciones guiadas en orden (pre-vuelo, inflado, despegue, giros, orejas, térmica, primer gran vuelo, aproximación, examen del título de piloto, cierres), y las **misiones** (alcanzar una distancia, pasar balizas en orden, posarse en el centro de un objetivo, ganar altura en una térmica). Una lección superada da una **título** (« Despegue », « Cross », « SIV »); las títulos abren las misiones. Todo está escrito como un **marco reutilizable**: una tarea de vuelo lee el parapente en cada paso de simulación, lo pilote el jugador o, más adelante, una IA de competición.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el « por qué » y el « cómo », con los conceptos y el código.
> - 🛠️ **Práctica**: lo que escribes en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado verificable.
>
> Los fragmentos de código vienen del repositorio, con la ruta del archivo. Cuando un fragmento está acortado, se indica con `…`.

**Requisitos:** haber seguido [hito-R-rediseno-unity.md](../fr/jalon-R-refonte-unity.md) (versión francesa). Las suites `sim-tests` y `sim-tests-missions` deben terminar con `Réussi! … échec : 0`.

**Mapa del repositorio (novedades del Hito 6):**

```
Chmickair/
├── sim-tests-missions/                    NUEVO: pruebas de misiones y escuela (fuera de Unity)
│   ├── MissionTests.cs                    balizas, distancia, ganancia, posado, catálogo, progresión
│   ├── LessonScenarioTests.cs             nueve lecciones jugadas por un piloto guionizado
│   └── ScenarioAir.cs                     aire de prueba: viento y columna ascendente
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Missions/              LÓGICA PURA (sin UnityEngine)
    │   ├── FlightTask.cs                  IFlightTask, TaskRules, Hold (condición mantenida)
    │   ├── Tasks.cs                       GateCourse, GatesTask, DistanceTask, GainTask, PrecisionTask
    │   ├── Lessons.cs                     LessonTask, LessonStep, LessonDef, LessonCatalog (9 lecciones)
    │   ├── MissionCatalog.cs              MissionDef, las 10 misiones, construcción desde la región
    │   └── MissionProgress.cs             títulos, lecciones, mejores puntuaciones (en progress.json)
    ├── Scripts/Game/Missions/             PANTALLA Y JUEGO (UnityEngine)
    │   ├── MissionController.cs           inicio, meteo impuesta, resultado, monedas ; MissionText
    │   ├── MissionHud.cs                  panel de misión, panel de pasos, banda de resultado
    │   ├── MissionScene.cs                balizas cilíndricas, objetivo, repères del mapa
    │   └── MissionsMenu.cs                pestaña « Misiones » del menú principal
    ├── Scripts/Game/World/ValleyBootstrap.cs   conexiones (sin tarea sin vuelo, meteo impuesta)
    ├── Scripts/Game/UI/MainMenu.cs             sexta pestaña
    ├── Editor/Captures/MissionCaptures.cs      banco de capturas del hito
    └── StreamingAssets/i18n/strings.csv        claves MS_*, LS_*, LIC_* (FR, EN, ES)
```

---

## a. Una tarea de vuelo: un marco común

### 🧠 Explicación

Una misión y una lección hacen lo mismo: **mirar el vuelo y decir si el objetivo se cumple o se pierde**. Por eso implementan la misma interfaz, `IFlightTask`, con cuatro miembros: su estado (`Running`, `Succeeded`, `Failed`), la clave de texto de la consigna actual, la razón de un fallo, un avance de 0 a 1 para la barra, y un método `Update(Paraglider pg, float dt)` llamado en cada paso de simulación (120 Hz).

```csharp
// unity/ChMickair/Assets/Scripts/Sim/Missions/FlightTask.cs
public interface IFlightTask
{
    TaskStatus Status { get; }
    string ObjectiveKey { get; }     // clave Loc de la consigna (vacía cuando termina)
    string FailKey { get; }          // razón del fallo
    float Progress { get; }          // 0..1
    void Update(Paraglider pg, float dt);
}
```

Tres reglas simplifican la escritura de las tareas. `TaskRules.Ended(pg)` es verdadero en cuanto la vela se posa, cae, queda en un árbol o se abandona. `Hold` comprueba que una condición se mantiene durante un tiempo dado (« vuela 10 s estable ») y vuelve a cero en cuanto deja de cumplirse. Por último, `TaskRules.WrapDeg` lleva una diferencia de rumbo al intervalo (−180°, 180°], para acumular un giro sin equivocarse al cruzar el norte.

La tarea **lee** la simulación. Solo modifica el parapente en un caso: una lección de cierre provoca el cierre al entrar en su paso, como lo haría un monitor. Lo demás queda en `Paraglider`, que no ha cambiado.

El marco es C# puro (`System.Numerics`, sin `UnityEngine`): se prueba fuera de Unity, como el resto de `Sim/`.

### 🛠️ Práctica

Abre `unity/ChMickair/Assets/Scripts/Sim/Missions/FlightTask.cs` y localiza los cuatro miembros de `IFlightTask`. Compara con `Tasks.cs`: cada clase responde `Succeeded` o `Failed` y rellena `FailKey`.

### ✏️ Ejercicio

Añade una tarea `ConstantTask` que se supera al cabo de 30 s de vuelo sin freno (`Hold` sobre `TaskRules.Flying(pg) && pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f`). Escribe una prueba en `sim-tests-missions/MissionTests.cs` que la ejecute en aire en calma y compruebe `Succeeded`.

---

## b. Los cuatro tipos de misión

### 🧠 Explicación

**Distancia** (`DistanceTask`): alcanzar X metros **en línea recta** desde el punto de despegue, en vuelo. La distancia se mide horizontalmente entre el piloto y el despegue, y solo cuenta la mayor distancia alcanzada. Si la vela se posa antes, la misión falla.

**Balizas** (`GatesTask`, `GateCourse`): pasar **cilindros** verticales, en orden, como en competición. Cada baliza tiene un centro (x, z) y un radio (400 m en las misiones del juego). Solo cuenta una baliza a la vez, la siguiente: una baliza pasada antes de su turno no vale nada.

```csharp
// Sim/Missions/Tasks.cs
public bool Update(float x, float z)
{
    if (Completed) return false;
    var g = _gates[Passed];
    if (TaskRules.Horizontal(x, z, g.X, g.Z) > g.RadiusM) return false;
    Passed++;
    return true;
}
```

La puntuación de un recorrido de balizas es el **tiempo** de vuelo desde el primer vuelo: cuanto menor, mejor. Las demás misiones usan « cuanto más alto, mejor ».

**Posado de precisión** (`PrecisionTask`): la vela posada (estado `Landed`) a menos de 35 m del objetivo es un éxito. Los puntos valen 100 en el centro y bajan a 0 a 50 m (`PrecisionTask.Points`). Un posado más lejos es un fallo, igual que una caída.

**Ganancia de altitud** (`GainTask`): acumular X metros de subida **mientras el variómetro es positivo**. Una bajada no cuenta: solo se gana en el aire que sube.

Cada misión tiene una **recompensa** en monedas, que se paga solo en la primera superación (`MissionProgress.Record`), para que no se pueda hacer fortuna repitiendo la misma misión. Desde la v17, durante una misión o una competición, las monedas de vuelo (distancia, ganancia en térmica, aterrizaje preciso) ya no caen (`RegionRewards.Suspended`): véase « Actualización v17 ».

### 🛠️ Práctica

Lanza las pruebas de lógica pura:

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test
```

Debes ver `Réussi! - échec : 0, réussite : 27`. Las pruebas `GateCountsOnlyTheNextGateInOrder` y `PrecisionScoreFallsFromHundredAtTheCentreToZeroAtFiftyMetres` muestran las dos reglas más delicadas.

### ✏️ Ejercicio

Reduce el radio de las balizas de 400 m a 150 m en `MissionCatalog.GateRadiusM`. Vuelve a lanzar las pruebas: `GatesTaskTimesTheCourseFromTakeOff` debe seguir superándose (la baliza está en el despegue). Explica por qué una baliza demasiado pequeña hace la misión más difícil de superar, y qué tamaño elegirías para un recorrido de 5 km.

---

## c. Las misiones sobre la región real

### 🧠 Explicación

Las misiones **no contienen coordenadas escritas a mano**. `MissionDef` solo da identificadores de lugares (`deco_alpages`, `atterro_saint_aile`, `pic_cumulus`…) que se leen en `region.json`. `MissionCatalog.Build(def, region)` convierte esos identificadores en posiciones al lanzar la misión.

¿Por qué esta elección? Si el generador de región mueve un despegue, las misiones lo siguen. Y las pruebas verifican la coherencia: `EveryMissionPointExistsInTheRegionWithTheRightType` comprueba que cada despegue es de tipo `takeoff` y cada posado de tipo `landing`, y que la distancia pedida no sale del mapa.

Las diez misiones:

| Misión | Tipo | Salida | Objetivo | Título | Monedas |
|---|---|---|---|---|---|
| Tres kilómetros desde los Alpages | distancia 3 km | Alpages | — | Despegue | 5 |
| Posado de precisión en Saint-Aile | posado | Alpages | Saint-Aile | Despegue | 8 |
| Posado de precisión en el Lago | posado | Brisa | Lago | Despegue | 8 |
| Seis kilómetros del Cumulus | distancia 6 km | Cumulus | — | Cross | 12 |
| Balizas del Cumulus | balizas | Cumulus | Aterrizaje de Saint-Aile, Saint-Aile | Cross | 15 |
| Balizas de los Alpages | balizas | Alpages | Saint-Aile, Aterrizaje de Saint-Aile | Cross | 15 |
| 200 m en el Cumulus | ganancia | Cumulus | — | Cross | 12 |
| 150 m en la Brisa | ganancia | Brisa | — | Cross | 10 |
| Ocho kilómetros del Venturi | distancia 8 km | Venturi | — | SIV | 20 |
| Balizas de la Brisa | balizas | Brisa | Aterrizaje del Lago, Port-Thermique | SIV | 25 |

Cada misión impone un **preajuste de meteo** existente (`WeatherPreset`, por ejemplo `cross_day` para las térmicas y `valley_breeze` para la brisa de valle). La meteo queda fija durante la misión y es reproducible gracias a una semilla fija.

### 🛠️ Práctica

En `sim-tests-missions`, la prueba `MissionTargetsAreInsideTheMapAndReachable` comprueba que la distancia pedida es alcanzable desde el despegue. Abre `MissionCatalog.cs` y localiza la misión `dist_venturi_8`: ¿qué despegue, qué distancia, qué título?

### ✏️ Ejercicio

Añade una undécima misión, « Posado en el Lago desde los Alpages », siguiendo el modelo de `precision_port`, con el despegue de los Alpages. Comprueba que `EveryMissionPointExistsInTheRegionWithTheRightType` se supera.

---

## d. Las lecciones: pasos y condiciones verificadas por la simulación

### 🧠 Explicación

Una lección es una sucesión de **pasos**. Cada paso tiene una consigna (una clave de texto con las teclas reales, por ejemplo « Freno izquierdo {k:a} ») y una **condición de éxito**: una función que recibe el parapente y el paso de tiempo, y devuelve verdadero cuando el paso está hecho. Cuando todos los pasos están hechos, la lección se supera. Un paso fatal (estrellarse, árbol, posado antes del final) la hace fallar, con su razón.

```csharp
// Sim/Missions/Lessons.cs: giro de 90° con el freno izquierdo
steps.Add(TurnStep("LS_VIRAGES_LEFT", -1, 90f, false));

static LessonStep TurnStep(string key, int side, float deg, bool shift)
{
    float prev = 0f, acc = 0f;
    ...
    Done = (pg, dt) =>
    {
        float d = TaskRules.WrapDeg(pg.HeadingDeg - prev);
        prev = pg.HeadingDeg;
        bool ok = shift ? (pg.BrakeLeft < 0.05f && pg.BrakeRight < 0.05f && pg.WeightShift * side > 0.5f)
                        : (side < 0 ? pg.BrakeLeft : pg.BrakeRight) > 0.15f;
        if (ok && d * side > 0f) acc += Math.Abs(d);
        return acc >= deg;
    },
}
```

Las doce lecciones, en orden (cada una exige que la anterior esté superada, salvo indicación) — cursus v17:

1. **Pre-vuelo y viento**: extender la vela, mantenerla de cara al viento (± 30°) durante 2 s. En el suelo, en la pendiente-escuela.
2. **Inflado y contención**: inflar la vela sobre la cabeza, de espaldas al viento, y retenerla 4 s. El giro bajo la vela no está modelado: en el suelo, girar la vela hace despegar al piloto.
3. **Despegue**: correr hasta 5 m, y luego volar 10 s recto y estable.
4. **Giros con frenos**: 90° a la izquierda, luego 90° a la derecha.
5. **Giros con el arnés**: 40° a la izquierda, luego 40° a la derecha, sin freno.
6. **Orejas y acelerador**: mantener las orejas 3 s, luego el acelerador 3 s.
7. **Térmica**: variómetro positivo durante 3 s, luego 30 m de ganancia (Alpages, preajuste térmico).
8. **Primer gran vuelo**: despegue de la pendiente-escuela, vuelo estable 20 s hacia el aterrizaje del Soaring, y luego posarse de pie a **menos de 30 m** de la marca. Concede el **Título inicial** (título « despegue »).
9. **Aproximación y posado**: bajar por debajo de 15 m, redondear y posarse de pie.
10. **Título de piloto (examen)**: despegue de los Alpages, **150 m** de ganancia en térmica, y luego posarse de pie a **menos de 25 m** de la marca de Saint-Aile. Requisitos: giros, arnés, térmica, aproximación, y **3 vuelos** (contador de la progresión). Concede el **Título de piloto** (título « cross »).
11. **Cierre asimétrico**: se provoca un cierre a la izquierda, se contrabraquea, la vela se reabre, se vuela recto 5 s.
12. **Cierre frontal**: un cierre delante, no se frena, la vela se reabre, se vuela recto 5 s. Concede la **Cualificación SIV** (título « siv »).

Los cierres son **provocados por la lección** al entrar en su paso, con `ProvokeCollapse` o `ProvokeFrontalCollapse`. Se reabren solos si los mandos no se mueven. Como exigen que los incidentes estén activados, la lección los **activa durante el paso** y restablece el ajuste del jugador al final (`MissionController`).

Las condiciones se **verifican en la simulación**, no con un tiempo transcurrido: el rumbo girado de verdad, el arnés inclinado de verdad, el cierre visto de verdad y luego reabierto.

### 🛠️ Práctica

El archivo `sim-tests-missions/LessonScenarioTests.cs` juega las nueve lecciones. Un piloto guionizado pulsa los mismos mandos que el teclado (freno, arnés, orejas, acelerador) y la lección debe terminar en `Succeeded`. Lanza:

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --logger "console;verbosity=detailed" --filter "FullyQualifiedName~LessonScenario"
```

Cada lección escribe su desarrollo: el paso actual, el estado del parapente, los frenos, el arnés, el variómetro.

### ✏️ Ejercicio

Endurece la lección de giros: sube el umbral del paso 3 de 90° a 120°, vuelve a lanzar las pruebas de escenario y anota el tiempo de éxito. En `TurnsWithBrakesAreMadeBothWays`, el piloto mantiene el freno al 50 %: comprueba que sigue superándolo. Explica por qué un umbral demasiado alto puede hacer imposible la lección sin entrar en pérdida.

---

## e. Progresión: títulos, lecciones y mejores puntuaciones

### 🧠 Explicación

La progresión se guarda en `Inventory.Flags`, el diccionario libre que ya escribe la partida `progress.json`. No hace falta ningún archivo nuevo: `MissionProgress` lee y escribe una entrada `missions`, con las subentradas `lessons`, `licences`, `done`, `best`, `tries` y `paid`.

```csharp
// Sim/Missions/MissionProgress.cs
public void Record(MissionDef m, bool success, double score, out bool firstPay)
{
    firstPay = false;
    _tries[m.Id] = (double)(Tries(m.Id) + 1);
    if (!success) return;
    _done[m.Id] = true;
    if (Better(m.LowerIsBetter, score, Best(m.Id))) _best[m.Id] = score;
    if (!_paid.ContainsKey(m.Id)) { _paid[m.Id] = true; firstPay = true; }
}
```

Las reglas de desbloqueo son sencillas: una lección está abierta si es la primera o si la anterior está superada; una misión está abierta si su título está adquirida. La mejor puntuación conserva el tiempo más bajo para las balizas, y el más alto en los demás casos.

Como el resto de los datos del jugador, la progresión sobrevive al reinicio: `ProgressSurvivesASaveAndLoad` escribe el diccionario con `JsonWriter`, lo vuelve a leer con `MiniJson` y recupera los mismos éxitos.

### 🛠️ Práctica

En la prueba `ProgressSurvivesASaveAndLoad`, localiza la llamada a `JsonWriter.Write`. El archivo `progress.json` del jugador contiene así un bloque `missions` legible a simple vista, junto a las monedas y las velas.

### ✏️ Ejercicio

Añade una título « Variómetro » concedida por la lección 6 (térmica) y una misión que la pida. Escribe una prueba que compruebe que está bloqueada antes de la lección y abierta después de `GrantLicence`.

---

## f. El juego: inicio a pie, meteo impuesta, resultado

### 🧠 Explicación

`MissionController` conecta la lógica con el juego. Lanzar una misión o una lección sigue siempre la misma secuencia:

1. se detiene la tarea anterior (sin mensaje);
2. la tarea se construye desde el catálogo;
3. la meteo del preajuste se **impone**: `ValleyBootstrap.SetWeatherOverride` sustituye la meteo de los ajustes, y `ClearWeatherOverride` la restablece al final;
4. el jugador **es dejado a pie** en el despegue (`TeleportTo`), o, para el posado de la lección 7, en vuelo a 60 m sobre el terreno (`StartFlightForBench`).

Durante la tarea, `ValleyBootstrap.OnTick` llama a `Missions.OnFlightStep` en cada paso de vuelo. Cuando la tarea termina, `Settle` registra el resultado: mejor puntuación, monedas (una sola vez), título y mensaje. Recoger la vela (volver a pie) abandona una tarea que sigue en curso.

El resultado queda en pantalla hasta que se recoge la vela. Las monedas pasan por el mismo contador que las demás recompensas de vuelo (`PlayerInventory.Shared.Add("coin", …)`).

### 🛠️ Práctica

En `ValleyBootstrap.cs`, busca `Missions`: encontrarás el controlador creado en `EnsureInit`, la llamada en `OnTick`, el retorno a pie (`OnPacked`) y la meteo impuesta. Lanza una misión desde el menú, posa la vela y comprueba que la meteo vuelve a la de los ajustes al detenerla.

### ✏️ Ejercicio

Haz que una misión pague **en cada superación** en lugar de una sola vez, a mitad de precio. Modifica `Settle` y explica el efecto en la economía del juego (¿podría un jugador ganar monedas repitiendo la misma misión?).

---

## g. Pantalla: menú, paneles, balizas 3D y mapa

### 🧠 Explicación

**La pestaña « Misiones »** (`MissionsMenu`) es la sexta pestaña del menú principal. A la izquierda, la lista de la escuela y después de las misiones, cada una con su estado (superada, por hacer, bloqueada). A la derecha, la ficha: consigna, salida, meteo, título, recompensa, mejor puntuación, intentos y el botón **Comenzar**. Solo se puede empezar a pie; **Detener** para la tarea en curso.

**El panel de misión** (`MissionHud`) muestra el nombre, el objetivo, el valor (« Baliza 2 de 3 », « Distancia: 2,4 / 3,0 km ») y una barra. **El panel de lección** muestra la consigna actual en grande, con las teclas reales, y una barra por paso: verde si está hecho, dorado si está en curso, gris si falta. Los dos paneles se colocan a la derecha a pie y a la izquierda en vuelo, porque los instrumentos del vuelo ocupan la derecha de la pantalla.

**Las balizas en 3D** (`MissionScene`) son cilindros translúcidos de 320 m de alto y del radio de la baliza. La baliza siguiente es cian, las pasadas son verde pálido. El posado de precisión muestra un disco dorado de 35 m sobre el objetivo. Los repères del mapa y del GPS van numerados.

Todos los textos pasan por `Loc` (`strings.csv`, FR, EN, ES). Los números usan la coma en francés (`MissionText.F`).

### 🛠️ Práctica

Abre `docs/captures/missions/`: contiene las diez imágenes del hito, producidas por el banco (ver la sección h). `missions_menu_ecole.png` muestra la pestaña; `missions_balises_vol.png` muestra el cilindro cian de la primera baliza; `missions_lecon_virages.png` muestra la consigna de una lección en vuelo.

### ✏️ Ejercicio

Cambia el color de la baliza siguiente (`GateNext` en `MissionScene.cs`) a un naranja vivo. Vuelve a lanzar el banco de capturas y compara `missions_balises_vol.png` antes y después.

---

## h. Pruebas y capturas

### 🧠 Explicación

Tres niveles de verificación:

- **La lógica pura** (`sim-tests-missions/MissionTests.cs`): el orden de las balizas, el radio, la puntuación del posado, la ganancia en ascendencia, la progresión, la sauvegarda JSON y el catálogo contra la región real.
- **Las lecciones jugadas** (`LessonScenarioTests.cs`): un piloto guionizado juega cada una de las nueve lecciones en el modelo de vuelo real. Una lección solo puede superarse si la simulación confirma la condición. Estas pruebas encontraron dos defectos reales durante la puesta a punto: la lección de inflado debía mantenerse **en el suelo** (si no, el piloto despegaba), y el piloto debía seguir corriendo hasta 5 m (si no, la vela entraba en pérdida).
- **Las capturas** (`Editor/Captures/MissionCaptures.cs`): una ejecución con GPU produce diez imágenes. Mostraron tres defectos de pantalla (panel de misión bajo el variómetro, indicación de la pestaña demasiado larga, banda de resultado que tapaba el panel de lección), corregidos después.

### 🛠️ Práctica

```bash
# 1. Lógica y lecciones (fuera de Unity)
cd sim-tests-missions && /usr/local/share/dotnet/dotnet test

# 2. Compilación Unity (sin ventana)
cd ~/Documents/Chmickair && tools/unity_batch.sh --nographics

# 3. Capturas (con GPU, sin --nographics)
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.MissionCaptures.Run \
    -captureDir "$PWD/unity/ChMickair/Captures/missions"
```

El registro de Unity se muestra al final; un `error CS` indica un error de compilación.

### ✏️ Ejercicio

Añade una captura de la lección 8 (cierre asimétrico) en el momento en que se provoca el cierre: abre la lección, pasa al paso 3 con `Frames(boot, …)` y llama a `Shot`. Comprueba que aparece la consigna « Cierre a la izquierda ».

---

## Actualización v17: bienvenida, moniteur, cursus y factibilidad

### 🧠 Explicación

**Bienvenida en el primer inicio** (sin partida guardada, `PlayerInventory.FirstLaunch`): mensaje que invita a ver a Julien en la escuela, marca GPS y mapa puestos sobre el monitor, y tiempo en calma (preajuste `calm`, que luego se recuerda). La propuesta inicial es la lección 1 (`School.FirstOffer`), que `MissionProgress` fija cuando la partida guardada no tiene versión.

**El monitor solo en la escuela**: solo propone seguir cuando vamos a pie y al alcance de su voz (`School.ComesToSuggest`). En la pestaña Desafíos › Misiones las lecciones siguen listadas, pero «Empezar» no lanza la lección: coloca la marca en la escuela y muestra «Julien te espera en la escuela» (`MissionController.SendToSchool`).

**Propuesta conservada** (punto 1.8): empezar una lección ya no borra la propuesta del monitor. Si se abandona, sigue; solo se reemplaza al terminar la lección.

**Factibilidad de las misiones** (`Sim/Missions/MissionFeasibility.cs`): sobre el relieve real, la finura requerida (distancia / pérdida de altura útil, margen de 50 m) se compara con la de la vela de salida (9,2). Sin ascendencia: finura requerida ≤ vela y ninguna subida. Con térmicas: finura ≤ 1,3 × vela y subida ≤ 300 m. Se corrigieron tres recorridos de balizas: los del Cumulus ya no pasan por el Pic (3 090 m, más alto que el despegue), los de los Alpages ya no van al Mont Venturi (2 805 m) y los de la Brisa ya no van a la Dent de la Brise (2 360 m). El viento no se tiene en cuenta: es una estimación.

**Marcas**: una misión de distancia traza un círculo de puntos alrededor del despegue (mapa y GPS, « Círculo de 3 km alrededor del despegue »); una misión de ganancia muestra la altitud objetivo (despegue + ganancia).

**Recompensas (reglas v17)**: las monedas de vuelo siguen `FlightRewardMeter`: una moneda por cada 5 km recorridos, una moneda por cada 150 m de ganancia por encima del récord del vuelo (no se vuelve a pagar una térmica ya cobrada), tope de 20 monedas por vuelo, y un bono de aterrizaje preciso de 5 monedas a menos de 10 m del centro de un terreno oficial, una sola vez por terreno. Durante una misión o una competición, `RegionRewards` ya no paga esas monedas: la misión paga su propia recompensa, una sola vez. Las lecciones tampoco pagan monedas de vuelo.

**Títulos**: Título inicial (lección 8), Título de piloto (examen, lección 10), Cualificación SIV (lección 12). El título que exige la Precisión (`decollage`) incluye un aterrizaje. Las partidas v16 conservan sus lecciones y títulos con su fecha; un título de piloto ya obtenido cuenta 3 vuelos.

### 🛠️ Práctica

```bash
cd sim-tests-missions && /usr/local/share/dotnet/dotnet test --logger "console;verbosity=detailed" --filter "FullyQualifiedName~MissionFeasibility"
```

Capturas (bienvenida, propuesta inicial, lista y círculo): `docs/captures/missions/v17_*.png`; banco: `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.SchoolCaptures.RunV17`.

### ✏️ Ejercicio

Vuelve a poner las balizas antiguas de los Alpages (`saint_aile`, `mont_venturi`) en `MissionCatalog.cs` y vuelve a lanzar `MissionFeasibilityTests`. ¿Qué dicen la subida y la altura de llegada? Busca otra baliza que haga la misión factible sin preajuste térmico.

## Actualización v18: monedas desde la escuela, objetivos visibles, mando

### 🧠 Explicación
- **Monedas desde la escuela**: cada lección paga 2 o 3 monedas en su **primera** superación; cada título añade su bonus **una sola vez**: título inicial +10 (primer vuelo), título de piloto +20 (examen), cualificación SIV +30 (`School.PassReward`). El sonido de moneda suena solo si se ganan monedas. El cursus completo da 90 monedas.
- **Un vuelo cuenta al aterrizar**: todo vuelo que acaba en aterrizaje (vela posada, `Paraglider.State.Landed`) cuenta una vez: libre, lección, misión o competición. Caída, árbol o abandono no cuentan.
- **Bloqueo explícito** (`School.BlockOf`): primero la lección anterior, luego las lecciones exigidas, luego los vuelos. La ficha muestra la condición real: «Supera antes la lección N: …» o «Título: 3 vuelos (2/3)».
- **Tienda**: bajo un artículo no comprado y demasiado caro, «Te faltan N monedas».
- **Pestaña Desafíos › Misiones**: línea «Próximo objetivo» y línea «Para ganar monedas: …».
- **Mando**: Select solo abre el mapa (M); Select + cruceta ← / → / ↓ / ↑ = GPS (N), boletín (T), mochila (I), interfaz (H); Select + Y / X = avance rápido de competición (F / G); Select + LB / RB = cierres (X / C). Mantener Select silencia las acciones vecinas. Las ayudas muestran las etiquetas del mando cuando es el último periférico usado.

### 🛠️ Práctica
- Pruebas: `sim-tests-missions/SchoolRewardTests.cs`.
- Capturas: `docs/captures/missions/v18_lecon_verrouillee.png` y `v18_onglet_missions_objectif.png` (comando `MissionCaptures.RunV18`, con GPU).

### ✏️ Ejercicio
Suma las monedas de la escuela (12 lecciones, 3 títulos): **90 monedas**.

Límites v18: una lección superada antes de v18 no paga de forma retroactiva.

## Actualización v28: cinco lecciones de pilotaje tras el triángulo

La escuela tiene ahora **veintitrés lecciones** (índice 0 a 22). Las lecciones 19 a 23 son de pilotaje, añadidas tras el triángulo (lección 18) y desbloqueadas en orden como las demás. Cada una paga 4 o 5 monedas en la primera superación, sin título. Su objetivo lo mide la simulación, como en las anteriores.

19. **Descenso rápido** (`descente`): salida en vuelo, 180 m sobre el aterrizaje del Soaring, aire en calma. Orejas 3 s hasta caer más de 2 m/s, orejas sueltas 1 s, espiral con frenada (360°, freno derecho al menos 30 %, bajo 40 m: fallo «demasiado bajo»), y salida limpia (vuelo recto y estable 4 s por encima de 40 m).
20. **Centrado de la térmica** (`centrage`): mismo despegue y misma hora que la lección 7 (Alpages, 14 h). Localizar la ascendencia (variómetro > 0,5 m/s durante 3 s), una vuelta completa con freno firme, y luego 25 m de ganancia dentro de la ascendencia.
21. **Paso de la manga** (`manche`): desde la Cresta del Soaring, pasar a **menos de 60 m** de la manga del Soaring **y por debajo de 40 m del suelo**. Las orejas sirven para llegar bajo. La lección termina al pasar; un aterrizaje antes falla («demasiado lejos»).
22. **Viento fuerte: mantenerse en el sitio** (`vent`): desde la Cresta, preajuste «post_frontal» (viento del noroeste, turbulento). Permanecer a menos de 150 m del despegue durante 30 s, sin entrar en pérdida ni plegar la vela, frenando de cara al viento.
23. **Hundimiento de la mañana** (`plouf`): desde el despegue de los Alpages, preajuste «blue_morning». Acelerador pisado 3 s para atravesar el aire que desciende, y luego 1,5 km en línea recta sin bajar de 30 m del suelo una vez subido por encima (fallo «demasiado bajo»).

**Factibilidad (medida en el relieve real).** `MissionFeasibility` verifica la finura requerida (`LessonReachTests`): la manga (5,6 frente a 8,2 de la vela), y el hundimiento (1,5 km, 3,3 desde los Alpages). Desde la escuela de los Prados la finura requerida es 19,6: inviable, de ahí el despegue de los Alpages. El centrado es una ganancia de altura, cubierta por `LessonLiftTests` (4 lecciones de ganancia, antes 3). El viento fuerte no se valida con una estimación de finura: se verifica solo con la simulación.

**¿Por qué no hay aterrizaje de precisión («top landing»)?** Una primera versión (aterrizar a 10 m de la manga, desde la Cresta) se retiró: desde la Cresta hay que perder 106 m en 315 m, pendiente de 0,34. Las orejas dan 0,29 (finura 3,5), y la espiral sin orejas solo baja 1,3 m/s. Un piloto guiado no cumple los 10 m. La lección «manga» conserva el trabajo de aproximación, sin el aterrizaje preciso.

**Pruebas.** `V28LessonTests`, `LessonScenarioTests` (cinco pilotos guionizados), `LessonReachTests` / `LessonLiftTests`, y `sim-tests/V28LessonTextTests` (nombres, briefs y textos de cada paso en fr, en, es).

## Actualización v30: recorrido de pilotaje en tres niveles

> **Por qué.** La petición del cliente pedía más lecciones distintas: pilotaje básico, normal y avanzado. Doce lecciones (índices 23 a 34) se añaden tras la plouf; los índices de las lecciones existentes no cambian, así que las partidas guardadas siguen siendo válidas.

### 🧠 Explicación

El cursus sigue siendo una cadena de índices: cada lección se abre cuando la anterior está superada, así que un nivel se abre cuando el anterior está terminado. El campo `LessonDef.Tier` (`basique`, `normal`, `avance`) solo agrupa la pantalla de la escuela (`HikeFlySchool.ShowLessons`): un título por nivel delante de su primera lección.

- **Básico** (24 a 27): vuelo recto con manos arriba (rumbo mantenido a 10°), giros suaves de 90° y luego 180° al rumbo previsto (freno 60 por ciento como máximo), control de velocidad con los frenos (30 a 60 por ciento), aproximación en U y aterrizaje en una zona de 40 m.
- **Normal** (28 a 31): un ocho alrededor del punto de aterrizaje del Soaring, cabeceo (acelerador a fondo 2 s, soltado, caída frontal amortiguada a 6° de tolerancia), acelerador y rumbo mantenido, aproximación en S y aterrizaje a 40 m.
- **Avanzado** (32 a 35): giros comprometidos de 270° (freno 40 por ciento como mínimo, fallo si la caída supera 5 m/s), wing-over suave con el arnés (dos balanceos de 45°), plegada asimétrica simulada con rumbo mantenido a 15°, aproximación corta por debajo de 20 m y aterrizaje en 25 m.

Las comprobaciones son las de las demás lecciones (pasos, `Fatal`, `Aim`, monedas; ninguna licencia). Para que `LessonLiftTests` mantenga su recuento de cuatro lecciones de ganancia, ningún paso nuevo termina en `_GAIN` ni `_FIND`.

**Cambios durante el trabajo (a tener en cuenta).**
- El ocho cuenta un solo punto: el aterrizaje del Soaring, se pasa, se aleja 150 m, y se vuelve a pasar por su cilindro. Dos puntos no son viables: la Cresta está más alta que el aterrizaje, y volver a ella exige una subida que `MissionFeasibility` rechaza (finura requerida infinita, 50 m por recuperar, incluso con térmicas). **La petición del cliente habla de «dos repères»: queda por decidir.**
- La aproximación en U y la corta empiezan de cara al lado opuesto del aterrizaje: una lección que parte del mismo punto de llegada no puede hacer un medio giro útil.
- El aterrizaje de la aproximación corta se probó con viento de 2 m/s. Con el preajuste «post_frontal» (6 m/s), la deriva lleva al piloto de 100 a 300 m: **la lección 35 no la supera un piloto guionizado con ese viento; validar en juego**.
- El cabeceo lo provoca el jugador (acelerador a fondo y soltado): el modelo no tiene un evento de «caída» provocado. La lección comprueba el retorno al cabeceo de referencia, no la causa.
- La plegada asimétrica (lección 34) se solapa con las lecciones SIV del modelo (`siv_asym`): se conserva como pilotaje, pero hay que deduplicarla con las etapas SIV de la continuación.

### 🛠️ Práctica

Pruebas de las lecciones (en `sim-tests-missions`):

```bash
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~V30"
```

Debes ver las doce lecciones jugadas (`LessonScenarioTests`, `V30*`), la estructura de los niveles (`V30LessonTests`), y, en `sim-tests`, `V30LessonTextTests` (nombres numerados del 24. al 35., títulos de nivel, textos de los pasos en fr, en, es).

En la escuela, los tres títulos «Pilotaje básico», «Pilotaje normal», «Pilotaje avanzado» separan las lecciones, y la siguiente sigue bloqueada hasta superar la anterior.

### ✏️ Ejercicio

Cambia `HuitOutM` de 150 m a 300 m en `LessonCatalog` y vuelve a ejecutar `V30NormalFigureOfEightPassesTheMarkerGoesOutAndComesBack`. Indica si el piloto guionizado sigue superándola y explica por qué una distancia mayor hace más difícil mantener la lección en una ascendencia débil.

## Actualización v33: fallar una lección, Repetir o Salir (lote V33-ECOLE-FLUX)

> **Por qué.** Comentario del cliente: «revisar la lógica de cuando un piloto falla una lección: repetir, o que el cartel de fallo desaparezca; los pasos para recoger la vela y volver a extenderla; y el estilo de los textos para que quepan en los elementos».

### 🧠 Explicación

Una lección, un nivel de curso o un desafío es un **intento**. Su final sigue ahora una sola regla, escrita en `Sim/Missions/AttemptFlow.cs` (lógica pura, probada fuera de Unity):

1. **El cartel de resultado** (centro, arriba) aparece al final del intento y **siempre desaparece**: cuando se abre la ventana de resultado (nunca uno encima de otro), con Esc o B, a los 8 s como máximo (`ResultBanner.AutoHideS`), al empezar otro intento o al irse a otro sitio. Antes se quedaba mientras la vela no estuviera recogida, y volvía tras «Más tarde».
2. **Un fallo abre una ventana** 3 s después (`AttemptFlow.WindowDelayS`; enseguida tras Esc o B): la causa, la pregunta «¿Repetir …?» y dos botones, **Repetir** (foco por defecto) y **Salir**. En una lección es la ventana del monitor (con su consejo); en un nivel de curso («Nivel fallido») o un desafío («Desafío fallido»), la misma ventana con su título. Antes, un curso o un desafío fallido solo tenía un mensaje.
3. **Repetir** (botón, Intro, A, o tecla L / clic del stick izquierdo) devuelve al piloto a la salida del intento: vela en su estado de salida (en la mochila, extendida o en el aire), meteo y hora del intento, **energía de la primera salida** (`AttemptMemory`: ni recarga gratis ni cansancio acumulado), pasos, cartel y balizas a cero. Un desafío vuelve a pasar por la pantalla de carga y sale desde donde esté el piloto (antes el teletransporte se negaba con la vela extendida y el desafío no se repetía).
4. **Salir** (botón, Esc, B, o cerrar la ventana) cierra el intento: sin cartel, sin balizas, meteo libre. El piloto se queda donde está, en juego libre. En una lección, el monitor mantiene su propuesta de repetir.
5. **Vela recogida durante el intento**: el intento se interrumpe («Intento interrumpido (vela recogida). L: repetir») y L lo relanza. Salir hacia otro sitio (otra lección, otro curso) lo olvida.

Una ventana de resultado de un intento anterior se cierra cuando empieza uno nuevo (`MissionController.AttemptReset`); un resultado que no puede abrirse (menú, mochila, diálogo) espera en lugar de perderse.

**Mensajes duplicados quitados**: «Lección fallida: estrellado: repite la lección. El monitor te propondrá repetirla al llegar al suelo» repetía el cartel y la ventana; «Nivel fallido: …» y «Misión fallida: …» también. La ventana dice «Lección fallida: estrellado» (solo la causa) y luego la pregunta.

**Vela en el suelo** (sin cambios, comprobado): E extiende, Espacio recoge (mantenido: más rápido), X con mando, I solo abre la mochila. La guía «Vela que recolocar» espera a que el cartel desaparezca (un solo panel a la vez).

**Textos**: la lista de las 36 lecciones está en una zona con desplazamiento (salía de la pantalla por arriba, con el nombre del monitor y los títulos de nivel, que quedaban reducidos a nada); textos largos de los botones de la escuela reducidos hasta el 80 % (`UiKit.Shrinkable`); a pie, el panel de lección (lista previa al vuelo) está a la izquierda de la columna minimapa / GPS (bajaba sobre el GPS) y su lista pasa de 14 a 16 px.

### 🛠️ Práctica

Pruebas puras (en `sim-tests-missions`):

```bash
dotnet test sim-tests-missions --filter "FullyQualifiedName~V33EcoleFlux"
```

Prueba en juego, con gráficos y dispositivos virtuales (cerrojo compartido `/tmp/chmickair_unity.lock`, sin `-quit`): `Assets/Editor/Captures/V33EcoleFluxPlayTest.cs`. Juega fallo → Repetir ×4 (L, clic, A, LS), fallo → Salir (Esc, B, clic), Esc sobre el cartel, menú durante el cartel, salida hacia otro sitio durante el cartel, curso y desafío fallidos, vela recogida durante una lección, y luego la vela en el suelo (extender, recoger, mochila, inflar, despegar, aterrizar, recoger con mando, tras un fallo, vela Rufus); mide los textos de las pantallas en fr, en, es a 1280 × 720 y 1920 × 1080. Registro y capturas: `unity/ChMickair/Captures/v33_ecole/`.

### ✏️ Ejercicio

Pon `ResultBanner.AutoHideS` a 2 s y vuelve a lanzar `BannerDisappearsOnDismissTimeoutAndClear`. Luego explica por qué el plazo del cartel debe ser más largo que `AttemptFlow.WindowDelayS`: ¿qué vería el jugador entre la desaparición del cartel y la apertura de la ventana?

## Actualización v33: Repetir mientras se levanta, apagar la vela, consejo al repetir (lote V33-RETRY-POSE)

> **Por qué.** Comentario del cliente: «si el piloto se estrella y pulso Repetir cuando aún no se ha levantado del todo, al despegar conserva la última postura que tenía en el suelo, el despegue no va y la vela se estira; además el texto que dice que despegues es enorme». Y dos peticiones: decir que hay que **apagar la vela** antes de proponer recogerla, y dar un **consejo concreto** al empezar un intento repetido.

### 🧠 Explicación

**Cada salida parte de un piloto nuevo.** La recolocación (Repetir, «Ir a…», lanzadera, telesilla, refugio, desafío) pasa por `Paraglider.PackAway` y luego `SpreadNow`, `BeginSpreading` o `StartInFlight`. Esas funciones dejaban la vela y las líneas como nuevas, pero no el estado del choque: fracción tumbada (`LyingFraction`), postura del piloto, cierre de la vela, temporizadores del levantarse, velocidades de la vela. La vista seguía viendo «medio tumbado»: inclinaba el cuerpo (hasta 45° en la salida, más de 100° durante la carrera) y le enganchaba la vela, que se estiraba. Ahora `ClearGroundPose` lo pone todo a cero en cada salida, y la vista solo tumba el cuerpo durante un choque (`GliderSimAdapter.ReadPose`).

**Textos al tamaño del tema.** La consigna del panel de lección («Corre (Z mantenido) hasta despegar…») tenía su tamaño fijado a mano (19 px, 28,5 al 150 %) y, en modo parapente en el suelo, el panel quedaba bajo el minimapa (texto cortado). Pasa al tamaño Texto del tema (18) mediante el kit, y el panel se coloca a la derecha del minimapa mientras se muestra. La línea de mensajes pasa al tamaño Título de sección (21 en lugar de 22 / 24). Las pastillas de aviso siguen en una línea al 125 y 150 % (desaparecían: `UiKit.OneLine`).

**Apagar la vela antes de recogerla** (`WingGroundPrompt`): vela subiendo o sobre la cabeza: «Z: correr y despegar · S+Mayús: apagar la vela»; tras aterrizar, vela aún en el aire: «S+Mayús: apaga la vela antes de recogerla»; vela en el suelo: «Z: volver a despegar · Espacio: recoger la vela». Con mando, «LT+RT» (ficha `{c:killWing|…}`).

**Consejo al repetir** (`RetryAdvice`): al empezar un intento repetido tras un fallo, un cartel «CONSEJO» da dos frases: la **causa** (estrellado, árbol, aterrizaje demasiado pronto, fuera del blanco, demasiado bajo, espiral, despegue equivocado, vela recogida; el consejo del monitor de la ventana de fallo cuando existe) y luego el **ejercicio** (inflado, despegue, pilotaje, térmica, aproximación, plegados, acro, ladera, speedfly, cross, precisión, hike & fly). Dura 9 s, Esc o B lo cierran, y se coloca por encima de los avisos de la vela.

### 🛠️ Práctica

```bash
dotnet test sim-tests --filter "FullyQualifiedName~V33RetryPose"
dotnet test sim-tests-missions --filter "FullyQualifiedName~V33RetryAdvice"
```

Prueba en juego (gráficos, teclado virtual, cerrojo compartido, sin `-quit`): `Assets/Editor/Captures/V33RetryPosePlayTest.cs` (`-retryLesson pente`, `-retryPrefix avant|apres`). Choque → Repetir al principio, a la mitad y al final del levantarse, tres veces cada uno → piloto de pie, vela sin estirar, despegue; luego apagar la vela tras aterrizar, vela recogida durante el intento, tamaños de texto 125 y 150 %. Registro y capturas: `unity/ChMickair/Captures/v33_retry/`.

### ✏️ Ejercicio

En `V33RetryPoseTests`, quita la llamada `ClearGroundPose(true)` de `PrepareLaunch` y vuelve a lanzar las pruebas: ¿cuáles fallan y qué vería el jugador en cada caso? Después añade un tema «Torno» a `RetryTopic` y comprueba que `EveryLessonStageAndChallengeHasAnAdviceForEveryCause` te obliga a escribir sus tres traducciones.

## Límites conocidos

- **Competiciones contra IA: fuera de este marco**: las mangas contra pilotos virtuales existen (hito 6, continuación, `docs/es/hito-06-competiciones.md`) y también se lanzan desde la pestaña Desafíos › Misiones, pero no son misiones de la escuela: no dan título de escuela, y sus monedas siguen sus propias reglas (puesto, primer pago).
- **Balizas sin control de altitud**: un cilindro se atraviesa a cualquier altura, como en la versión simplificada del juego.
- **Posado fallido de la lección 7**: la lección se detiene en la caída; la recuperación completa (levantarse, volver a poner la vela, reemprender el vuelo) sigue en el menú « Au sol » del hito 4 y no es una lección aparte.
- **Capturas de posado logrado**: el banco muestra un posado fallido (384 m del objetivo, con el viento). El posado logrado está cubierto por `PrecisionTaskScoresALandingNearTheTargetAndFailsOneFarAway`.
- **Giro bajo la vela no modelado**: en el suelo, girar la vela hace despegar al piloto; el inflado queda de espaldas al viento, contenido 4 s.
- **Factibilidad sin viento**: la estimación ignora el viento. El primer gran vuelo y el examen no los juega un piloto guionizado (solo el pre-vuelo y el inflado).
- **«3 vuelos» del examen**: contador de la progresión (aterrizajes de lecciones y misiones), no un control durante el examen.
