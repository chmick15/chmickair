# Hito R — Rediseño en Unity

> **Objetivo del hito.** Los hitos 0 a 4 produjeron un juego completo en **Godot**: un valle, un parapente que vuela, una meteorología que hace volar, un bucle Hike & Fly. El cliente validó ese juego y luego pidió más: un render ultrarrealista, una física impecable, una vista en primera persona excepcional (ADR-027). Este hito cuenta el **rediseño**: se reutiliza lo que funciona, se reconstruye en **Unity 6** con el pipeline **URP** y se establece una arquitectura en la que la simulación ya no depende del motor. El juego Godot (`game/`) sigue siendo la referencia para las fórmulas y los datos.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el «por qué» y el «cómo», con los conceptos y el código.
> - 🛠️ **Práctica**: lo que escribes en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación o un cálculo concreto, con un resultado verificable.
>
> Los fragmentos de código vienen del repositorio, con la ruta del archivo. Cuando un fragmento está acortado, se indica con `…`. Las cifras citadas (número de pruebas, tamaños, medidas) son las del repositorio en la fecha de redacción; pueden cambiar.

**Requisitos previos:** haber leído [hito-04-hike-and-fly.md](hito-04-hike-and-fly.md) para el bucle de juego, e instalado Unity siguiendo [00-instalacion.md](00-instalacion.md), parte A.

**Mapa del repositorio (hito R):**

```
Chmickair/                                  (Documents/Chmickair)
├── CLAUDE.md                               reglas del proyecto (método, comandos)
├── docs/                                   cursos FR + ES, ADR, CHANGELOG, CREDITS
│   ├── fr/decisions-techniques.md          ADR-027 a ADR-029 (el hito R)
│   ├── recherche/                          física de referencia, capturas de Ridge & Thermal
│   └── captures/                           imágenes de control (relieve, vegetación, parapente…)
├── game/                                   HISTÓRICO: el proyecto Godot (referencia de fórmulas)
├── sim-tests/                              pruebas NUnit de la simulación, FUERA de Unity
├── sim-tests-flight/  sim-tests-world/     las mismas pruebas, separadas por subconjuntos
├── sim-tests-weather/
├── tools/
│   ├── unity_batch.sh                      lanza Unity en línea de comandos, una instancia a la vez
│   ├── bake_terrain.sh  terrain_bake/      cuece el relieve fino (6,25 m)
│   ├── fetch_assets*.sh                    descarga texturas y modelos CC0
│   └── calibrate_flight.sh …               herramientas de ajuste del antiguo proyecto Godot (históricas)
└── unity/ChMickair/                        EL PROYECTO UNITY 6000.5.8f1 (URP)
    ├── ProjectSettings/                    versión del editor, ajustes del proyecto
    ├── Packages/manifest.json              paquetes: URP, Burst, Mathematics, Input System…
    └── Assets/
        ├── Scripts/Sim/                    SIMULACIÓN PURA (C#, sin referencias a Unity)
        │   ├── Core/   Flight/   Weather/   World/   Items/
        ├── Scripts/Game/                   CAPA DE JUEGO (lee la simulación y la muestra)
        │   ├── World/ValleyBootstrap.cs    punto de entrada de la escena «Vallee»
        │   ├── Paraglider/                 vela, piloto, vela blanda, vista en primera persona
        │   ├── Sky/  Audio/  UI/  Play/    cielo, sonidos, interfaz, controles y HUD
        │   ├── HikeFly/                    objetos, PNJ, lanzadera, teleférico
        │   └── Conv.cs                     paso del sistema de la simulación al de Unity
        ├── Scripts/Vegetation/ForestStreamer.cs   dibuja el bosque procedural
        ├── Editor/                         herramientas del editor (construcción, capturas, build)
        ├── Editor/Vegetation/  Editor/Captures/
        ├── Tests/Editor/                   pruebas de Unity (AudioTests)
        ├── Scenes/Vallee.unity             la escena del juego
        ├── StreamingAssets/Regions/vallee_mickair/   relieve cocido, bosque, senderos, lugares
        ├── Resources/Audio/                mezclador de audio
        ├── ThirdParty/                     assets de terceros (no versionados, descargados por script)
        └── Generated/                      terreno, vegetación, pueblos (no versionados, construidos)
```

---

## a. Por qué Unity y el pipeline URP

### 🧠 Explicación

Godot 4.7 es un buen motor, y el juego Godot funcionaba en el navegador. ¿Por qué cambiar? El cliente fijó tres exigencias que superan lo que la versión Godot podía hacer (ADR-027):

1. **Un render cercano a la referencia Ridge & Thermal**: sombras lejanas, nubes volumétricas, vegetación densa, materiales de suelo fotográficos. El renderer de Godot «Compatibility» (ADR-002) era una elección impuesta por la Web, y limitaba la calidad.
2. **Una física verificada con datos reales**: el modelo de vela debe compararse con fichas técnicas y medidas publicadas (documento `docs/recherche/physique-reference.md`).
3. **Una vista en primera persona excepcional**: manos, vela blanda, suspensiones que siguen la tela. Eso exige cálculo en paralelo y un render fino.

**¿Por qué Unity 6 y URP?** El pipeline de render es la parte de Unity que dibuja la imagen. Hay tres pipelines: el **Built-in** (antiguo), el **URP** (Universal Render Pipeline, ligero y versátil) y el **HDRP** (alta definición, para plataformas potentes). El HDRP no se exporta a WebGL; el URP sí se exporta a la aplicación de Mac y a WebGL. Por eso el proyecto eligió el **URP** (versión 17.5.0 del paquete, en `unity/ChMickair/Packages/manifest.json`).

Tres paquetes se encargan del trabajo pesado:

- **Burst** compila el código de cálculo a código máquina muy rápido (la tela de la vela blanda, `WingJobs.cs`);
- **Mathematics** aporta los vectores y matrices adaptados a Burst;
- **Input System** lee el teclado, el ratón y el mando.

El proyecto vive en `unity/ChMickair/`, versión **6000.5.8f1** (archivo `ProjectSettings/ProjectVersion.txt`). Licencia: Unity **Personal**, gratuita (ADR-027).

### 🛠️ Práctica

1. Lee la versión del editor:
   ```bash
   cat unity/ChMickair/ProjectSettings/ProjectVersion.txt
   ```
   Debes ver `m_EditorVersion: 6000.5.8f1`.
2. Localiza los paquetes clave:
   ```bash
   grep -n "universal\|burst\|mathematics\|inputsystem" unity/ChMickair/Packages/manifest.json
   ```
   Debes ver `com.unity.render-pipelines.universal` en `17.5.0`, `com.unity.burst` en `1.8.30` y `com.unity.mathematics` en `1.4.0`.

### ✏️ Ejercicio

Los ajustes del URP se fijan en dos archivos: `unity/ChMickair/Assets/Settings/ChMickair_URP.asset` y `ChMickair_Renderer.asset`. Encuentra la línea que fija el número de cascadas de sombra. Comando: `grep -n "shadowCascadeCount" unity/ChMickair/Assets/Editor/ProjectSetup.cs`. **Resultado esperado:** una línea `urp.shadowCascadeCount = 4;`. El ajuste viene, pues, del script de configuración (`ProjectSetup.Run`, parte q), no de una modificación manual del editor: el proyecto se reconstruye idéntico.

---

## b. Dos capas: la simulación pura y el juego

### 🧠 Explicación

Es la decisión de arquitectura más importante del hito. El proyecto se divide en **dos capas**:

- **La simulación** (`unity/ChMickair/Assets/Scripts/Sim/`) calcula el estado del mundo: el viento, las térmicas, la vela, el senderista, los objetos. Está escrita en C# puro, con `System.Numerics` en lugar del `Vector3` de Unity. Su archivo de ensamblado (`Sim/ChMickair.Sim.asmdef`) contiene `"noEngineReferences": true`: Unity **se niega** a compilarla si referencia algún elemento del motor. Resultado: **cero** líneas `UnityEngine` en `Sim/` (se puede comprobar, práctica 1).
- **La capa Game** (`unity/ChMickair/Assets/Scripts/Game/`) lee el estado de la simulación y lo muestra: cámaras, modelos 3D, sonido, interfaz. No inventa ninguna física; transmite los comandos del jugador a la simulación.

**¿Por qué separar?**

1. **Probar fuera de Unity.** La simulación se compila con el SDK de .NET, sin abrir el editor. `dotnet test` ejecuta unas 170 pruebas en menos de un minuto. Una prueba que falla se ve de inmediato.
2. **Determinismo.** La simulación avanza con paso fijo de **1/120 s** (`SimClock.TickRate = 120`, archivo `Sim/Core/SimClock.cs`), independientemente de la imagen mostrada. Mismas entradas, mismos resultados, en cualquier máquina. Las pruebas lo verifican.
3. **Cambiar de motor o de render sin tocar la física.** La versión Godot demostró que física y visualización se mezclan rápido. Aquí, la frontera está escrita en el código.

Cuatro proyectos de pruebas compilan subconjuntos de `Sim/`. Cada uno es un `.csproj` que incluye los archivos por ruta relativa:

| Proyecto | Compila | Pruebas (redacción) |
|---|---|---|
| `sim-tests/SimTests.csproj` | toda la simulación (`Sim/**`) | 171: 138 superadas, 33 omitidas |
| `sim-tests-flight/FlightTests.csproj` | núcleo, relieve, `Sim/Flight` | 106: 73 superadas, 33 omitidas |
| `sim-tests-world/WorldTests.csproj` | núcleo, `Sim/World`, `Sim/Items` | 69 superadas |
| `sim-tests-weather/WeatherTests.csproj` | aerología | 11 superadas |

Las «omitidas» son criterios **no alcanzados**, marcados `[Ignore]` con su desviación medida. Nunca se rebaja un objetivo para hacer pasar una prueba (parte i).

La capa Game tiene sus propias pruebas: `unity/ChMickair/Assets/Tests/Editor/AudioTests.cs` (12 pruebas, ejecutadas dentro de Unity).

### 🛠️ Práctica

1. Comprueba que la simulación no depende de Unity:
   ```bash
   grep -rl "UnityEngine" unity/ChMickair/Assets/Scripts/Sim | wc -l
   ```
   Debes ver `0`.
2. Ejecuta las pruebas de la simulación completa. El SDK está instalado en `/usr/local/share/dotnet`; si `dotnet` no está en tu `PATH`, usa la ruta completa:
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests
   ```
   La última línea debe parecerse a `Réussi!  - échec : 0, réussite : 138, ignorée(s) : 33, total : 171` (el resultado aparece en francés porque la máquina está en francés). Los números pueden cambiar a medida que avanza el proyecto; lo esencial es **`échec : 0`**.

### ✏️ Ejercicio

Abre `unity/ChMickair/Assets/Scripts/Sim/Core/SimClock.cs` y localiza la constante `TickRate`. Calcula la duración de un tick (`DT = 1 / TickRate`). **Resultado esperado:** `0,00833… s`, es decir, 8,33 ms. Luego calcula cuántos ticks cubren 10 segundos: **1 200**. Es la misma cifra que la prueba de determinismo de Godot (hito 0).

---

## c. El sistema de referencia: pasar de la simulación a Unity (`Conv.cs`)

### 🧠 Explicación

La simulación se escribió para Godot, y Godot usa **mano derecha**: x hacia la derecha, y hacia arriba, y **−z hacia delante** (el norte). Unity usa **mano izquierda**: +z hacia delante. Si no se hace nada, todo el valle se vería como un espejo.

La solución cabe en una regla: **un espejo sobre el eje z**. Un punto de la simulación `(x, y, z)` pasa a `(x, y, −z)` en Unity. El archivo `Game/Conv.cs` contiene estas conversiones:

```csharp
public static class Conv
{
    public static Vector3 ToUnity(SN.Vector3 v) => new Vector3(v.X, v.Y, -v.Z);
    public static SN.Vector3 ToSim(Vector3 v) => new SN.Vector3(v.x, v.y, -v.z);
    public static Quaternion ToUnity(SN.Quaternion q) => new Quaternion(-q.X, -q.Y, q.Z, q.W);
    public static SN.Quaternion ToSim(Quaternion q) => new SN.Quaternion(-q.x, -q.y, q.z, q.w);
    public static Vector3 ToUnityXZ(SN.Vector2 xz, float y) => new Vector3(xz.X, y, -xz.Y);
    public static Quaternion Heading(float headingRad) => Quaternion.Euler(0f, headingRad * Mathf.Rad2Deg, 0f);
}
```

Dos detalles que conviene retener:

- **Una rotación no es un vector.** Para un espejo, la rotación se transforma como `R' = M·R·M`. Para un cuaternión, eso da `(−x, −y, z, w)`: es la línea de `ToUnity(SN.Quaternion)`.
- **El rumbo.** La simulación cuenta el rumbo en radianes, `0` para el norte y `π/2` para el este. `Conv.Heading` lo convierte en una rotación alrededor del eje vertical. El norte de la simulación (−z) se convierte así en el **+z** de Unity: «rumbo 0 = +z», como indica el comentario de cabecera del archivo.

### 🛠️ Práctica

1. Localiza las llamadas a `Conv` en el juego:
   ```bash
   grep -rl "Conv\." unity/ChMickair/Assets/Scripts | wc -l
   ```
   Obtienes `10`: los objetos que se colocan en el mundo pasan por este archivo.
2. Verifica el sentido del rumbo: `grep -n "Heading" unity/ChMickair/Assets/Scripts/Game/Conv.cs`.

### ✏️ Ejercicio

Un punto de la simulación está en `(x = 120, y = 800, z = −300)`, es decir, **300 m al norte** del origen. ¿Dónde está en Unity? **Resultado esperado:** `(120, 800, 300)`. Está, pues, en +300 sobre z: **+z es efectivamente el norte** en Unity. Compruébalo con `ToUnity`: `new Vector3(v.X, v.Y, -v.Z)` con `Z = −300` da `+300`.

---

## d. El relieve: cocido a 25 m, afinado a 6,25 m

### 🧠 Explicación

El relieve es la **verdad compartida** del juego (ADR-027, ADR-029): la marcha, el vuelo, los despegues, las colisiones y el render leen la **misma rejilla**. Si el render mostrara una cresta que no existe en la simulación, el piloto «volaría» en el vacío.

La historia del relieve tiene tres etapas.

1. **La cocción fuera de línea (hito 1).** El valle ficticio, «Valle del Mickair», mide 24 × 24 km. Su relieve de partida es una rejilla de **961 × 961 puntos**, es decir, un paso de **25 m** (24 000 / 960). El archivo `heights.f32` pesa 3,7 MB (961² × 4 bytes). Está versionado.
2. **El afinado a 6,25 m (ADR-029).** El relieve de 25 m es demasiado liso: la referencia pide crestas, barrancos y paredes. El programa `Sim/World/TerrainRefiner.cs` produce una rejilla de **3 841 × 3 841 puntos**, es decir, un paso de **6,25 m** (24 000 / 3 840). Procede en cuatro pasadas deterministas:
   - un sobremuestreo **bicúbico** (curvas de Catmull-Rom) que pasa por los puntos originales;
   - un **detalle «ridged»** (crestas), estirado en el sentido de la pendiente y más fuerte en altitud;
   - una **erosión**: térmica (las laderas demasiado empinadas se desmoronan) y luego hidráulica (6 millones de gotas que excavan los barrancos);
   - unas **restricciones**: el lago, los pueblos y los senderos siguen siendo transitables, los despegues conservan su pendiente, los aterrizajes siguen planos.
3. **La cocción y la carga.** El programa `tools/terrain_bake/` (un pequeño proyecto .NET) se invoca con `tools/bake_terrain.sh`. Escribe `heights_hi.f32` (59 MB, números de coma flotante de 32 bits) y añade un bloque `"hi"` en `region.json`. Al arrancar, `RegionData.Load` lo lee si existe.

Por el lado de la simulación, `RegionData.Hf` es el relieve fino, usado en todas partes. `RegionData.Coarse` conserva el relieve de 25 m: es la fuente del afinado, la rejilla del bosque (`forest.u8`) y la de la meteorología.

Por el lado del render, `Editor/ValleyBuilder.cs` construye **5 × 5 teselas** de Terrain de Unity de 4 800 m, cada una con 1 025 puntos (un punto cada 4,69 m). Cada punto de Unity se toma **exactamente** del relieve fino de la simulación (`Heightfield.HeightAt`). Las capas de suelo (roca, pedrera, pradera, nieve) se pintan según la pendiente, la curvatura y la altitud.

Las coordenadas siguen en flotantes de 32 bits: a 6 u 8 km del origen, un flotante solo tiene una precisión de unos 0,5 a 1 mm. Es un límite que hay que tener presente (parte m).

### 🛠️ Práctica

1. Comprueba el tamaño del relieve fino:
   ```bash
   ls -l unity/ChMickair/Assets/StreamingAssets/Regions/vallee_mickair/heights_hi.f32
   ```
   Debes ver unos `59013124` bytes. Este archivo está **ignorado por Git** (es muy grande y se regenera): tras clonar el repositorio, hay que cocerlo.
2. Repite la cocción (alrededor de un minuto en 8 núcleos):
   ```bash
   tools/bake_terrain.sh
   ```
   El script escribe el bloque `hi` de `region.json`, con la duración de la cocción. Opciones de diagnóstico útiles: `--no-erode`, `--no-detail`, `--png <archivo>` (imagen de sombreado para control).

### ✏️ Ejercicio

Verifica los tres números del relieve. (a) El paso de la rejilla fina es `24 000 m / 3 840 intervalos`: **6,25 m**. (b) El paso de la rejilla de 25 m es `24 000 / 960`: **25 m**. (c) El paso de las teselas de Unity es `4 800 m / 1 024 intervalos`: **4,69 m** (1 025 puntos por lado). Mide después la diferencia de tamaño: 3 841² × 4 = 59 013 124 bytes, frente a 961² × 4 = 3 694 084 bytes: la rejilla fina **pesa unas 16 veces más** (3 841² / 961² ≈ 16). ¿Por qué 16 y no 4? Porque la rejilla tiene 4 veces más puntos **en cada dirección**: 4 × 4 = **16** veces más puntos en total.

---

## e. Construir la escena: ValleyBuilder, VegetationBuilder, VillageBuilder

### 🧠 Explicación

La escena `unity/ChMickair/Assets/Scenes/Vallee.unity` casi no contiene nada hecho a mano. Se **construye con herramientas del editor**, scripts C# que se ejecutan dentro de Unity y crean los objetos. Esta elección tiene dos ventajas: la escena es reproducible (se reconstruye idéntica) y se versiona como código en lugar de como clics.

Los tres constructores se encadenan en este orden:

```
ProjectSetup.Run          configura el proyecto (URP, render, copia de profundidad)
   │
ValleyBuilder.Build       terreno 5 × 5 teselas, capas de suelo, lago, sol, bruma
   │
VegetationBuilder.Build   coloca el bosque (ForestStreamer), la hierba, las flores y las rocas
   │
VillageBuilder.Build      pueblos, chalés, iglesia, teleférico, mobiliario, PNJ
```

Cada constructor es una clase estática con un método `Build()`, declarada en `unity/ChMickair/Assets/Editor/`:

| Clase | Archivo | Entrada de menú |
|---|---|---|
| `ProjectSetup.Run` | `Editor/ProjectSetup.cs` | Ch'Mickair › Configurer le projet (configurar el proyecto) |
| `ValleyBuilder.Build` | `Editor/ValleyBuilder.cs` | Ch'Mickair › Construire la vallée (construir el valle) |
| `VegetationBuilder.Build` | `Editor/Vegetation/VegetationBuilder.cs` | Ch'Mickair › Végétation (vegetación) |
| `VillageBuilder.Build` | `Editor/VillageBuilder.cs` | Ch'Mickair › Villages (pueblos) |

Las entradas de menú están escritas en francés en el código: así aparecen en el editor, y así se buscan en el repositorio.

El **runtime** (el juego en sí) solo construye lo que debe moverse o reaccionar. `Scripts/Game/World/ValleyBootstrap.cs` es el punto de entrada de la escena: carga la región, crea la simulación (reloj, senderista, meteorología, parapente) y después elige la cámara y la interfaz. Su comentario de cabecera describe el bucle de juego: menú, controles, pasos de simulación, visuales, interfaz.

¿Por qué no hacerlo todo en tiempo de ejecución? Un terreno de 24 km construido en cada arranque tardaría mucho, y el editor permite ver el resultado y corregirlo antes de la compilación.

### 🛠️ Práctica

1. Abre el proyecto en Unity (parte A de la instalación) y ejecuta el menú **Ch'Mickair › Construire la vallée**. Espera a que termine cada paso (la duración depende de la máquina) y luego ejecuta los menús **Ch'Mickair › Végétation** y **Ch'Mickair › Villages**, en ese orden.
2. En línea de comandos, cada paso se lanza con `tools/unity_batch.sh`:
   ```bash
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ProjectSetup.Run
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ValleyBuilder.Build
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Vegetation.VegetationBuilder.Build
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageBuilder.Build
   ```
   Cada comando termina con `[unity_batch] código de salida 0`. La carpeta `Assets/Generated/` (terrenos, capas, pueblos) la crean estos pasos: no está versionada.

### ✏️ Ejercicio

Cuenta los menús de construcción: `grep -rn "MenuItem(\"Ch'Mickair" unity/ChMickair/Assets/Editor | wc -l`. **Resultado esperado:** `6`. Luego explica por qué `ValleyBuilder` debe ir antes que `VegetationBuilder`: la vegetación se coloca «sobre la escena Vallee.unity ya construida», como indica su comentario de cabecera.

---

## f. Disposición del mundo y colisiones en la simulación

### 🧠 Explicación

El cliente fijó una exigencia sencilla: **«imposible atravesar objetos»**, tanto a pie como en vuelo (ADR-028). En la versión Godot, la posición de los chalés, los árboles y los postes del teleférico se calculaba en el código de **visualización**. La simulación no los conocía y, por tanto, no podía evitarlos.

La regla del hito R: **la simulación decide dónde están los objetos.** `Sim/World/WorldLayout.cs` calcula la disposición una sola vez, de forma determinista (semillas fijas, como el `FNV-1a` del identificador de un pueblo). Produce las casas, iglesias, refugios, teleféricos, paradas de lanzadera, mangas de viento, paneles y balizas. El render de Unity lee esas listas; no las recalcula.

Las colisiones se basan en `Sim/World/ObstacleField.cs`, que implementa la interfaz `IObstacles`. Cada objeto se sustituye por una **forma convexa simple y exacta**:

- **prisma**: un polígono extruido y girado (una caja, un tejado a dos aguas);
- **sólido de revolución**: un perfil convexo girado alrededor de la vertical (tronco, copa, poste, persona);
- **cápsula**: una línea engrosada (cable, montante).

Las formas se guardan en una **rejilla de 16 m** (formato CSR, sin asignaciones). La prueba de colisión es `Overlap` (¿está un punto dentro de una forma?) y el barrido `SweepSphere` avanza a lo largo de un desplazamiento sin «efecto túnel». Un senderista se representa con dos esferas de 0,3 m (a 0,75 m y a 1,35 m del suelo): se pasa por encima de los obstáculos de menos de 0,45 m.

Tres palabras para lo que sigue: **lo que sabe la simulación, lo muestra el render**. El mismo árbol está en el mismo sitio para el senderista y para el ojo.

### 🛠️ Práctica

1. Localiza las reglas de colocación: `grep -n "AcceptTree\|sentier\|Trail" unity/ChMickair/Assets/Scripts/Sim/World/WorldLayout.cs | head`. Debes ver las reglas de «nada sobre un sendero».
2. Ejecuta las pruebas de disposición y colisiones:
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~LayoutTests"
   ```
   Todas deben superarse (`échec : 0`).

### ✏️ Ejercicio

La caché del bosque guarda las celdas vecinas de una consulta, con un alcance igual al radio más 7,25 m. Para una esfera de 0,3 m, el alcance es 0,3 + 7,25 = **7,55 m**. Una celda de 16 m tiene 8 m de semilado. Si la esfera está en el centro de su celda, el alcance queda dentro de esa celda: **una** celda basta. Si está cerca de un borde, el alcance desborda hacia las vecinas: como mucho **cuatro** celdas (dos en x, dos en z). **Resultado esperado:** entre una y cuatro celdas, según la posición de la esfera.

---

## g. El bosque procedural: definido, no almacenado

### 🧠 Explicación

Un bosque alpino tiene **entre 300 y 600 árboles por hectárea**. En 576 km², eso son millones de árboles. La versión intermedia almacenaba 17 639 árboles en una lista: daba puntos dispersos sobre tierra parda, no un bosque (ADR-028, revisión).

La solución: **el árbol no se almacena, se define**. `Sim/World/ForestField.cs` divide el mundo en **celdas de 16 m**. Cada celda contiene **4 × 4 emplazamientos de 4 m**, es decir, 16 emplazamientos. Para cada emplazamiento, un sorteo determinista (hash de la celda y del emplazamiento, semilla `4242`) decide:

- si hay un árbol (la densidad depende del mapa de bosque, la altitud, la pendiente y los claros generados con ruido);
- su posición exacta dentro del emplazamiento;
- su especie (frondosas por debajo de 1 250 m, abetos, alerces, pinos cembro más arriba);
- su tamaño y su rotación.

La densidad máxima es de **0,06 árboles por m²** (unos 600 por hectárea). Una celda de 16 m (256 m²) contiene, pues, como mucho unos quince. Las exclusiones (senderos, edificios, zonas libres) se aplican al generar la celda: `WorldLayout.AcceptTree`.

**El render** es `Scripts/Vegetation/ForestStreamer.cs`. No crea un objeto por árbol: dibuja los árboles por **instanciación en GPU** (`Graphics.RenderMeshInstanced`, 1 023 instancias por llamada). Tres niveles de detalle: tronco y follaje completo hasta 170 m (con sombras), follaje aligerado hasta 420 m, siluetas hasta 1 100 m. Las listas se reconstruyen por bloques de 64 m, a medida que se mueve la cámara.

Límite asumido: más allá de 1,1 km, el bosque ya no se dibuja; se lee por el color del suelo, pintado oscuro bajo la cubierta densa.

### 🛠️ Práctica

1. Comprueba que los Terrain no contienen árboles: `grep -n "AUCUN arbre" unity/ChMickair/Assets/Editor/Vegetation/VegetationBuilder.cs`. Debes ver la línea que lo indica.
2. Ejecuta las pruebas de densidad y determinismo:
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~LayoutTests"
   ```

### ✏️ Ejercicio

Calcula el número de emplazamientos por celda: 4 × 4 = **16**. Luego el número máximo de árboles por celda: 0,06 árboles/m² × 256 m² = **15,36**, es decir, como mucho 15 árboles. Por último, la hectárea: 0,06 × 10 000 = **600 árboles por hectárea**, el techo que indica la documentación. Explica por qué **no almacenar** los árboles ahorra memoria: basta con conocer la semilla y las reglas.

---

## h. El modelo de vuelo: la Windtech Bios S y sus criterios cuantificados

### 🧠 Explicación

El modelo de vuelo (`Sim/Flight/`) es el corazón del parapente. Retoma el modelo **v2** descrito en el capítulo «Modelo de vuelo v2» de `docs/recherche/physique-reference.md`, portado a C#, con una vela de 49 celdas modelada con **suspensiones y nervios** (XPBD, avanzado por el reloj de 1/120 s).

El modelo está **calibrado con una vela real**, la **Windtech Bios S**. Su geometría procede de la ficha del fabricante y se lee en `Sim/Flight/WingSpec.cs`:

```csharp
public static WingSpec BiosS() => Bios("S", 25.33f, 22.02f, 11.55f, 9.32f, 2.72f, 6.92f, 239f, 4.2f, 75f, 95f);
```

Los argumentos son la superficie desplegada (25,33 m²), la superficie proyectada (22,02 m²), la envergadura desplegada (11,55 m), la envergadura proyectada (9,32 m), la cuerda en la raíz (2,72 m), la longitud de suspensión desde los mosquetones (6,92 m), la longitud total de suspensiones (239 m), la masa de la vela (4,2 kg) y el rango de peso total volando (75 a 95 kg). El comentario del archivo indica la **fuente** de cada valor, con una etiqueta:

| Etiqueta | Significado |
|---|---|
| `[C]` | ficha del fabricante |
| `[M]` | medida publicada |
| `[N]` | norma EN 926-2 (certificación) |
| `[T]` | teoría (física) |
| `[E]` | estimación dentro de un rango físico conocido |

**Los criterios de aceptación.** El documento `docs/recherche/physique-reference.md` (§ 12) enumera criterios cuantificados. Cada uno es una prueba, nombrada por su identificador y su fuente. `sim-tests/FlightCriteriaTests.cs` los implementa:

- **P**: polar y prestaciones (velocidad de trimado, velocidad máxima, velocidad mínima, caída mínima, finura, recorrido de freno);
- **V**: virajes (tasa de giro, factor de carga, caída en viraje, espirales);
- **D**: dinámica (periodo corto, péndulo de cabeceo, balanceo, elevadores traseros, robustez de los mandos);
- **I**: incidentes (entrada en pérdida, paracaídas, plegados, «B» que entra en pérdida, tendencia a la espiral);
- **L**: despegue y penetración en obstáculos;
- **A**: aerología avanzada (perfil de viento, térmica de Allen, turbulencia de Dryden);
- **N**: numérico (independencia del paso de tiempo, invariancia galileana, origen flotante, determinismo, balance de energía).

Un ejemplo, el criterio de caída mínima (`P4_MinSink`, fuente `[M]`): calcula la polar de frenos (de 0 a 80 cm en pasos de 2,5 cm), toma la caída más pequeña sin entrar en pérdida y debe obtener alrededor de **1,02 m/s** (medida publicada en la Hook 3, vela de referencia del documento). La prueba está en el código, y se lee como un texto.

Condiciones por defecto: Bios S, piloto de 85 kg, aire en calma, 1 000 m (atmósfera estándar), velocidades verdaderas, 40 s de estabilización, promedio sobre 15 s.

### 🛠️ Práctica

1. Localiza la geometría de la vela en el código:
   ```bash
   grep -n "BiosS()" unity/ChMickair/Assets/Scripts/Sim/Flight/WingSpec.cs
   ```
2. Ejecuta los criterios de vuelo:
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~FlightCriteriaTests"
   ```
   El resumen debe dar `échec : 0`. Los criterios no alcanzados quedan **omitidos** (`ignorée(s)`), con su desviación escrita en el atributo `[Ignore("…")]`.

### ✏️ Ejercicio

Calcula la **superficie proyectada**, a partir de la superficie desplegada: 22,02 / 25,33 = **0,87** (87 %). La proporción la da la ficha del fabricante: vista desde arriba, el arco de la vela es más corto que la vela desplegada. Luego calcula la **carga alar** con el peso mínimo: 75 kg / 25,33 m² = **2,96 kg/m²**. Explica por qué una vela más cargada vuela más rápido: la velocidad de trimado crece con la raíz cuadrada de la carga alar.

---

## i. Lo alcanzado y lo pendiente

### 🧠 Explicación

Un hito no se juzga por el color de sus imágenes. El criterio de validación es **la física medida**, y el repositorio da cifras. El principio: un criterio **no alcanzado** nunca se debilita. Permanece como `[Ignore]` con la medida exacta, para que se sepa lo que falta.

**Alcanzado** (pruebas que se superan):

- la polar y las velocidades (P1 a P13);
- las fórmulas de viraje y de factor de carga (V1 a V4, V8);
- el péndulo de cabeceo y el recorrido de freno (D2, D3, D6);
- la entrada en pérdida completa (I1), el paracaídas (I2), el plegado asimétrico al 50 % (I3), el plegado frontal (I6), la tendencia a la espiral (I9) y los incidentes desactivados (I10);
- los dos criterios de despegue (L1, L4);
- lo numérico (N2 a N5).

**Pendiente** (pruebas `[Ignore]`, cifras del código en la fecha de redacción):

| Criterio | Desviación medida | Objetivo |
|---|---|---|
| V5 espiral: factor de carga | 5,53 G | ≤ 5,5 G |
| V6 salida de espiral | 1 596° | < 720° |
| V7 espiral suave | no obtenida (360° en 33 s) | espiral suave a 3-5 m/s |
| D1 periodo corto, amortiguamiento | ζ = 0,12 | 0,2 a 0,6 |
| D4 amortiguamiento en balanceo | picos de balanceo no decrecientes | decrecimiento |
| D5 elevadores traseros | 180° en 28,2 s | < 20 s |
| I4 gran plegado acelerado | caída máxima 2,4 m/s | 15 a 24 m/s |
| I5 plegado mantenido | margen de freno 11 % | vuelo recto posible |
| I7 orejas + acelerador | 3,11 m/s | 3,5 a 4,5 m/s |
| I8 entrada en pérdida por B | caída de 33°; salida 3,6 s | ≤ 30°; < 3 s |
| N1 independencia del paso de tiempo | −3,3 % con 1/240 s | diferencia pequeña |
| A1 a A7 aerología avanzada | no implementado | perfil log., Allen, Dryden… |

El viraje con freno al 30 % es un caso aparte: las pruebas anuncian unos **34 s** para una vuelta completa, frente a un objetivo de **15 a 20 s** en `FlightTests.cs` (el otro comentario indica «10 a 22 s»). Los dos objetivos no están armonizados; es un punto por resolver.

**Lo que queda fuera de la física**, pero dentro del hito:

- no hay **aerodinámica sobre la tela** de la vela blanda (no se hincha con el viento solo);
- no hay **autocolisión** de la tela (un pliegue puede atravesar otro);
- los **reinicios de despegue contra el viento** no están alcanzados (CHANGELOG, § 15.14);
- un **plegado** es solo un paquete apoyado en el suelo, no una funda.

### 🛠️ Práctica

1. Cuenta los criterios omitidos en la simulación:
   ```bash
   grep -c "\[Ignore" sim-tests/FlightCriteriaTests.cs
   ```
   Obtienes `20`, pero dos líneas son comentarios que citan la palabra: **18** criterios realmente omitidos.
2. Lee la desviación de un criterio, por ejemplo la independencia del paso de tiempo: `grep -n "N1_TimeStepIndependence" -B1 sim-tests/FlightCriteriaTests.cs`.

### ✏️ Ejercicio

El criterio **D5** exige menos de 20 s para girar 180° con los elevadores traseros. La medida es de 28,2 s. Calcula la desviación: (28,2 − 20) / 20 = **41 %** de más. Luego calcula la velocidad de giro necesaria: 180° / 20 s = **9° por segundo** como mínimo. Conclusión: la física debe girar **un 41 % más rápido**. No rebajes el objetivo: la cabecera de `sim-tests/FlightCriteriaTests.cs` fija la regla, un criterio no alcanzado nunca se debilita.

---

## j. El estado del piloto: extendido, vuelo, posado, plegado, reinicio

### 🧠 Explicación

El parapente no es solo una vela que vuela. Está el **ciclo completo**: se extiende la vela, se hincha, se vuela, se aterriza, se pliega y se regresa a pie. La simulación modela este ciclo como una **máquina de estados** (`Sim/Flight/Paraglider.cs`):

```csharp
public enum State { Inflating, Ground, Flying, Landed, Crashed, Aborted, InTree, Settling }
public enum WingStowage { Spread, Folding, Packed, Spreading }
```

- `Inflating`: hinchado en el suelo; `Ground`: pies en el suelo, vela portante; `Flying`: en vuelo;
- `Settling`: pies en el suelo, la vela cae tras el contacto (no se permite plegar);
- `Landed`: posado, vela tendida, plegado permitido (física congelada);
- `Crashed`, `Aborted`, `InTree`: los finales de vuelo fallidos.

El **estado de la vela** (`WingStowage`) va de `Spreading` (se despliega) a `Spread` (vela extendida), luego `Folding` (se pliega) y `Packed` (en la mochila). Un detalle importante: **el piloto se estrella, la vela no**. Una vela que toca el suelo se posa, luego se desploma en 2 a 4 segundos (`Settling`); el reinicio se hace corriendo, en una pendiente de unos 15°, con la velocidad respecto al aire conservada.

La **posición** del piloto no es un detalle. Durante el extendido, la simulación mantiene al piloto en su antiguo punto. La cámara debe, por tanto, apuntar a la vela donde realmente está: `ValleyBootstrap` ancla la cámara al suelo durante el extendido y el plegado (parte l).

### 🛠️ Práctica

1. Lee los estados en el código:
   ```bash
   grep -n "public enum State\|public enum WingStowage" unity/ChMickair/Assets/Scripts/Sim/Flight/Paraglider.cs
   ```
2. Ejecuta las pruebas del suelo y del posado:
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~FlightGroundTests"
   ```

### ✏️ Ejercicio

Cuenta los estados de la máquina: hay **8** en `State` y **4** en `WingStowage`. Un parapente en vuelo está, por tanto, en **un** estado de cada lista a la vez: por ejemplo `(Flying, Spread)`. Explica por qué `Settling` y `Landed` son distintos: en el primero, la física sigue activa (la vela cae); en el segundo, está congelada y el plegado está permitido.

---

## k. La vela blanda: la tela que se pliega y cae

### 🧠 Explicación

La vela de la simulación es un **modelo de nervios**, no una tela. Para el render y la sensación de vuelo, el hito añade una **vela blanda** (`Game/Paraglider/SoftCanopy.cs`): una tela de **500 puntos**, modelada como masas y resortes mediante el método XPBD (la misma familia que la simulación).

- La **forma de la simulación** es el objetivo de la tela: la tela tiende hacia ella.
- La **rigidez** depende de la presión de cada nervio: hinchada, la vela es rígida; cerrada, es floja.
- La tela **se pliega, se arruga, cae** por la gravedad, **se apoya en el relieve** (`GroundWorld`, nunca bajo el suelo) y **se vuelve a hinchar**.
- Las **suspensiones** (`LineRig.cs`) siguen a la tela: tendidas forman una cadeneta; tensas se mantienen rectas.

El cálculo pesado lo hace **Burst** (`Game/Paraglider/WingJobs.cs`): `WingPointsJob` calcula los vértices, `DisplaceJob` desplaza la tela por interpolación bilineal entre cuatro puntos vecinos. Burst está ahí para que este cálculo quepa en el presupuesto de una imagen.

Las medidas del proyecto, hechas sobre el build del jugador (`ParagliderBench`): **1,41 ms** por imagen en vuelo (objetivo ≤ 1,5 ms), **1,74 ms** durante el extendido y el plegado (objetivo ≤ 1,8 ms). Antes de la optimización, el extendido tomaba 7,4 ms en el editor.

Límites conocidos: sin aerodinámica sobre la tela, sin autocolisión, obstáculos probados solo por debajo de 3 m del suelo.

### 🛠️ Práctica

1. Ejecuta la medida de rendimiento del parapente en el build del jugador (tras el paso Mac, parte q):
   ```bash
   unity/ChMickair/Builds/Mac/ChMickair.app/Contents/MacOS/ChMickair -batchmode -nographics -logFile /tmp/bench.log --bench-parapente
   ```
   El diario muestra los tiempos medios. El indicador `--bench-parapente` se lee en `Game/Paraglider/ParagliderBench.cs`.
2. Localiza los trabajos de Burst: `grep -n "struct .*Job" unity/ChMickair/Assets/Scripts/Game/Paraglider/WingJobs.cs`.

### ✏️ Ejercicio

El presupuesto de una imagen a 60 IPS es de **1 000 / 60 = 16,7 ms**. La vela blanda tarda 1,41 ms en vuelo: ocupa el **8,4 %** del presupuesto. Calcula la misma proporción para el extendido (1,74 ms): **10,4 %**. Explica por qué se mide en el **build del jugador** y no en el editor: el editor añade sus propios costes (herramientas, comprobaciones), así que solo la medida del build del jugador dice lo que cuesta el juego.

---

## l. Cámaras y vista en primera persona

### 🧠 Explicación

Hay varias cámaras, y las **elige el código**, no se colocan a mano en la escena. `ValleyBootstrap.SetupCamera` crea la cámara del juego, le añade un `AudioListener` (parte n) y la sitúa según el modo:

- **Persecución**: detrás del piloto, a 15 m y 7 m de altura durante el extendido;
- **Tercera persona**: a pie, la cámara vuelve suavemente detrás del senderista tras un segundo sin movimiento del ratón (τ 0,6 s);
- **Primera persona**: `Game/Paraglider/FirstPersonView.cs` coloca la cámara en los ojos del piloto, ligada al arnés.

La vista en primera persona tiene sus propios ajustes. El campo de visión **horizontal** es de **105°** por defecto (ajustable de 75° a 120°). La cámara retrocede **26 cm** respecto a los ojos, para que los elevadores se vean en V a cada lado y las manos sujetas bajo las poleas aparezcan en la parte inferior del encuadre. El código convierte el campo horizontal en vertical:

```csharp
_cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(HorizontalFov, Mathf.Max(0.1f, _cam.aspect));
```

El casco del piloto se oculta en esta vista; si no, la cámara vería el interior de la carcasa. El código lo comprueba **en cada imagen**, porque la cabeza del piloto puede cambiar (vela creada en el despegue).

Las manos se apoyan en los mandos de freno, bajo la polea C (`PilotRig.cs`). Su recorrido real (0 a 80 cm) viene de la simulación. Límite: el brazo (0,57 m) no puede sujetar el mando más arriba de unos 0,78 m.

### 🛠️ Práctica

1. Localiza el campo de visión: `grep -n "HorizontalFov" unity/ChMickair/Assets/Scripts/Game/Paraglider/FirstPersonView.cs | head -3`.
2. En la aplicación, pulsa **V** para cambiar de vista (consulta el menú de ayuda) y observa las manos en primera persona.

### ✏️ Ejercicio

Calcula el campo vertical correspondiente a un campo horizontal de 105° para una pantalla 16:9. Fórmula: `tan(v/2) = tan(h/2) / aspecto`. Con `tan(52,5°) = 1,303` y `aspecto = 1,778`: `tan(v/2) = 0,733`, así que `v/2 ≈ 36,3°`, es decir, **≈ 72,5°** en vertical. Es la cifra que da el comentario de `FirstPersonView.cs` («≈ 72° vertical en 16:9»).

---

## m. Interfaz: variómetro e-ink, TextMesh Pro, lienzo en superposición

### 🧠 Explicación

La interfaz planteó un problema concreto, y su causa es instructiva: **el texto temblaba**. En cada imagen, las letras se desplazaban entre 1 y 15 píxeles, aun estando quietas. Además, las letras «faltaban» en las capturas («pèces», «Selette»).

La causa está en la **precisión de los flotantes** (entrada del CHANGELOG «Interfaz: los textos se mueven»). El lienzo de la interfaz estaba en modo **«Screen Space – Camera»**: se colocaba a 0,1 m delante de la cámara del juego. Pero esa cámara está a **6 u 8 km** del origen del mundo. A esa distancia, un flotante de 32 bits solo tiene una precisión de unos **0,5 a 1 mm**. El lienzo heredaba, pues, esa imprecisión, y las posiciones saltaban de una imagen a otra.

**La corrección**: el HUD pasa a **«Screen Space – Overlay»**. Un lienzo en superposición ya no depende de la cámara: se dibuja directamente en la pantalla, en píxeles, sin pasar por la posición del mundo. El código lo configura en `Game/Play/PlayHud.cs`:

```csharp
canvas.renderMode = RenderMode.ScreenSpaceOverlay;
```

Las capturas del editor hacen lo contrario (`Editor/Captures/HudCapture.cs`): ponen el lienzo en «Screen Space – Camera» sobre una cámara colocada **en el origen**, para dibujarlo bien en las imágenes.

**TextMesh Pro** sustituye a los antiguos textos uGUI (que perdían letras con la fuente LegacyRuntime). El paquete TMP aporta una fuente SDF, nítida a cualquier tamaño. El atlas de la fuente se rellena previamente con los 178 caracteres de la interfaz (`Editor/Ui/TmpSetup.cs`). Las cifras van en **ancho fijo** (`<mspace>`), para que el variómetro no «baile».

**El variómetro «e-ink»** (`Game/UI/VarioInstrument.cs`) retoma el espíritu de la pantalla de la referencia del cliente: carcasa oscura, pantalla gris claro, cifra de variómetro con flecha, histograma de los últimos 30 segundos, ALT, AGL y GS. Los valores se actualizan **5 veces por segundo**, con un suavizado de 0,4 s.

### 🛠️ Práctica

1. Comprueba que el HUD está en superposición:
   ```bash
   grep -rn "ScreenSpaceOverlay" unity/ChMickair/Assets/Scripts/Game | cut -c1-160
   ```
   Debes ver `PlayHud.cs` y `HikeFlyUi.cs`.
2. Comprueba la estabilidad de los textos con la captura dedicada: `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.TextStabilityCapture.Run -captureDir <carpeta>` (el script mide los desplazamientos sobre 30 imágenes).

### ✏️ Ejercicio

Calcula la precisión de un flotante de 32 bits a 6 km del origen: un flotante tiene 23 bits de mantisa, así que su precisión relativa es de unos 2⁻²³ ≈ 1,2 × 10⁻⁷. A 6 000 m: 6 000 × 1,2 × 10⁻⁷ = **0,7 mm**, lo que corresponde al valor citado (0,5 a 1 mm). Un lienzo colocado a 0,1 m de la cámara ve ese error bajo un ángulo de 0,7 mm / 0,1 m = 0,007 rad, es decir, **0,4°**. En una pantalla de 1 600 px que cubre 60°, 1° equivale a unos 27 px: el error produce un salto de unos **11 px**. Es la causa del temblor medido (1 a 15 px).

---

## n. El sonido: por qué el juego era silencioso

### 🧠 Explicación

El sonido no funcionaba, y la causa es una regla de Unity: **sin `AudioListener`, no se emite ningún sonido**. La escena `Vallee.unity` no tiene cámara; la cámara la crea el código. Por tanto, no tenía `AudioListener`, y todos los sonidos (variómetro, viento, pasos, interfaz) quedaban mudos.

La corrección está en `ValleyBootstrap.SetupCamera`:

```csharp
if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
```

Y `Game/Audio/GameAudio.cs` garantiza la presencia de un único `AudioListener` en cada imagen: es una red de seguridad.

Los sonidos se **generan por código** (`Synth.cs`, `SoundBank.cs`), sin archivos de audio. El variómetro sigue una ley (`VarioLaw.cs`): pitidos de 700 Hz en llano, frecuencia que sube 120 Hz por m/s, cadencia de 0,6 s a 0,14 s, silencio entre −2,5 y +0,1 m/s, tono grave continuo por debajo de −2,5 m/s. El mezclador `Resources/Audio/ChMickairMixer.mixer` tiene cuatro grupos: **Vario**, **Ambiente**, **Efectos**, **Interfaz**. El ajuste «Volumen del variómetro» solo controla el grupo Vario.

Las **12 pruebas** de `Tests/Editor/AudioTests.cs` verifican la amplitud, la frecuencia, la ley del variómetro, los grupos del mezclador y la unicidad del `AudioListener`.

Límite: el sonido real no se escuchó en el equipo de redacción. Las pruebas verifican números, no el oído.

### 🛠️ Práctica

1. Comprueba que la cámara tiene un escuchador: `grep -rn "AudioListener" unity/ChMickair/Assets/Scripts/Game | cut -c1-170`.
2. Ejecuta las pruebas de Unity en línea de comandos: `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run`. Los resultados se escriben en `unity/ChMickair/Library/chmickair_tests.txt`, y el código de salida vale `0` si todo pasa.

### ✏️ Ejercicio

Calcula la frecuencia del variómetro a **+3 m/s**: 700 Hz + 120 × 3 = **1 060 Hz**. Luego calcula el intervalo entre dos pitidos a **+3 m/s**, sabiendo que la cadencia va de 0,6 s (subida débil) a 0,14 s (subida fuerte): debes encontrar un intervalo comprendido entre 0,14 s y 0,6 s; con una subida fuerte, el pitido es más rápido, cerca de la cadencia máxima de 0,14 s. Explica por qué este cálculo no puede sustituirse por un archivo de audio en bucle: el variómetro debe seguir la velocidad vertical real, que cambia en cada tick.

---

## o. Hike & Fly: objetos, personajes, lanzadera, teleférico

### 🧠 Explicación

El hito 4 tenía un bucle completo (marcha, vuelo, regreso). El hito R lo lleva a Unity (ADR-023 a ADR-026 para la lógica). La **lógica** permanece en la simulación; el componente `Game/HikeFly/HikeFlyGame.cs` solo la conecta con la marcha, las ventanas y los visuales.

Cuatro subsistemas:

- **Objetos**: `Sim/Items/ItemCatalog.cs` describe cada objeto mediante datos (familia, peso, precio, efecto), `Inventory.cs` gestiona la mochila (peso, equipo, consumibles), `WorldItems.cs` coloca los objetos en el mundo. El catálogo es un diccionario de datos, no una clase por objeto: añadir un objeto es añadir una línea.
- **Personajes**: `Sim/World/Npcs.cs` contiene a Lucie (tienda y abono del teleférico), Marcel (misión de la campana) y Anna (refugio). Cada interacción propone **opciones** (texto y acción), y la acción modifica el inventario. `NpcFigures.cs` y `NpcAnchor.cs` los colocan en el mundo, en el suelo y en el refugio que les corresponde.
- **Lanzadera**: `Sim/World/Shuttle.cs` circula por la red de senderos entre pueblos, aldeas y aterrizajes, y devuelve a los pilotos que han aterrizado. La furgoneta (`HikeFlyMinibus.cs`) queda suspendida sobre el relieve: cada buje se apoya en el suelo que tiene debajo (error medido: 1 mm). Velocidad: más lenta en subida, y aún más lenta en las curvas (`Walker.VehicleTarget`).
- **Lanzadera a demanda (v29)**: una sola furgoneta, aparcada en Saint-Aile al arrancar, circula por los senderos. Si esperas en una parada, sale del lugar donde está aparcada y va a buscarte (`Sim/World/ShuttleBus.cs`; sin estado que guardar: al cargar vuelve a Saint-Aile). En la parada se muestra «El minibús llega en …» o «está en la parada» (horarios sencillos). El trayecto va acelerado ×4 por defecto; R alterna ×1, ×4, ×16 y Entrada llega de inmediato. Durante el trayecto la cámara queda fuera y sigue a la furgoneta (`ValleyBootstrap.UpdateCamera`, `IHikeExtension.VehicleView`); una línea «Minibús a … · quedan …» sustituye al indicador a pie, sin viento ni veredicto de despegue.
- **Teleférico visto desde fuera (v29)**: dentro de la cabina, la cámara queda fuera y sigue la cabina a lo largo del cable (ya no la pared roja). La línea del trayecto indica el destino y el tiempo restante.
- **Teleférico**: `Sim/World/CableCar.cs` es un **bucle**: la subida y la bajada son las dos mitades de un mismo anillo. Todas las cabinas giran a la misma velocidad, así que ninguna adelanta a otra. La cabina del jugador es una de las cabinas del anillo (`CableCar.Ring`).

**Guardado.** El progreso (monedas, mochila, equipo, colección, banderas) se escribe en `progress.json`, en la carpeta `Application.persistentDataPath` de Unity. El nombre de la empresa y del producto es «Ch'Mickair».

**Los lugares.** `Sim/World/Hamlets.cs` sitúa los caseríos cerca de los despegues y de las estaciones. Cada uno tiene una fuente (una cantimplora gratuita que se regenera) y una parada de lanzadera.

### 🛠️ Práctica

1. Localiza la enumeración de familias de objetos en el catálogo C#:
   ```bash
   grep -n "enum ItemKind" unity/ChMickair/Assets/Scripts/Sim/Items/ItemCatalog.cs
   ```
   Debes ver `enum ItemKind { Utility, Collection, Coin, Gear }`: las cuatro familias del hito 4, portadas a C#.
2. Ejecuta las pruebas de objetos y lanzadera:
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests-world
   ```
   El resumen debe dar `échec : 0`, con 69 superadas.

### ✏️ Ejercicio

El teleférico es un atajo de unos 1 360 m de desnivel. Las cabinas están separadas unos **200 m** en el anillo, cuya longitud es 2 × `Length`. Calcula cuántas cabinas contendría un anillo de 2 × 3 000 m: **6 000 / 200 = 30** cabinas. Explica por qué acelerar el trayecto acelera todo el bucle a la vez, y por qué ninguna cabina puede alcanzar a otra.

---

## p. Cielo y nubes: el error de profundidad del URP

### 🧠 Explicación

El cielo lo controla la meteorología de la simulación (`Game/Sky/SkyRig.cs`): skybox, nubes volumétricas, sol, ambiente, bruma, posprocesado. `SkySystem.cs` instala el cielo en la escena sin modificarla. Las nubes (`Clouds.shader`) leen un ruido 3D repetible calculado en cuanto hace falta (`CloudNoise.cs`), sin archivo externo. Los shaders viven en carpetas `Resources` (`Game/Sky/Resources/`): sin esa carpeta no se incluyen en la compilación (es lo que hizo desaparecer el cielo en una versión anterior).

**El error.** Las nubes se dibujaban **por encima** de los edificios y las montañas, cuando debían pasar **detrás**. Causa: las nubes son objetos **transparentes**. Para saber si están detrás del relieve, leen la **profundidad** de la escena. Pero el URP copiaba esa profundidad **después de los transparentes**: durante su render, la copia estaba vacía, así que las nubes pasaban por todas partes.

**La corrección** (commit `18137ca`): copiar la profundidad **después de los opacos**. El ajuste está en el renderer del URP, y `ProjectSetup.Run` lo fija para que el proyecto lo reproduzca:

```csharp
rd.copyDepthMode = CopyDepthMode.AfterOpaques;
```

El archivo `Assets/Settings/ChMickair_Renderer.asset` contiene el valor correspondiente.

Moraleja: un ajuste que **no está en el código** se pierde. Aquí se puso en el script de configuración, así que sobrevive a una reconstrucción del proyecto.

### 🛠️ Práctica

1. Comprueba el ajuste en el archivo de asset:
   ```bash
   grep -n "m_CopyDepthMode" unity/ChMickair/Assets/Settings/ChMickair_Renderer.asset
   ```
   Debes ver `m_CopyDepthMode: 0`. El valor `0` corresponde a `AfterOpaques` en el URP; el valor `1` (`AfterTransparents`) era el del error.
2. Compara la imagen antes y después de la corrección en `docs/captures/jeu/`: `fix_nuages_batiment.png` y `fix_nuages_montagne.png`.

### ✏️ Ejercicio

En el URP, la copia de profundidad puede hacerse después de los opacos (`AfterOpaques`) o después de los transparentes (`AfterTransparents`). Explica en una frase por qué las nubes necesitan la primera. **Respuesta esperada:** las nubes son transparentes, se dibujan después de los opacos; deben leer una profundidad ya copiada en ese momento. Con `AfterTransparents`, la copia llega demasiado tarde y la profundidad está vacía durante su render: es el error.

---

## q. Herramientas: lanzar Unity, capturar, construir, descargar

### 🧠 Explicación

El proyecto tiene varias herramientas. Todas tienen la misma forma: una **clase estática** con un método `Run()` o `Build()`, que Unity invoca desde la línea de comandos.

**Lanzar Unity: `tools/unity_batch.sh`.** Unity solo puede abrirse una vez a la vez sobre un proyecto. Varios agentes o scripts pueden, por tanto, entrar en conflicto. El script toma un **cerrojo** (una carpeta `/tmp/chmickair_unity.lock`): espera su turno y libera el cerrojo al final, incluso si hay error (`trap`). Lanza Unity en modo batch (`-batchmode -quit`), escribe el diario completo en `$UNITY_LOG` (por defecto en `/tmp`) y muestra después los errores de compilación y las líneas `[Ch'Mickair]`.

```bash
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity}"
```

**Capturas.** Las capturas son métodos `Run()` que colocan la cámara, toman imágenes y las escriben en una carpeta indicada con el argumento `-captureDir`. Ejemplos: `UiCaptures`, `ValleyCaptures`, `VillageCaptures`, `ParagliderCaptures`, `SoftCanopyCaptures`, `HikeFlyCaptures`. Están en `Editor/Captures/` y `Editor/Vegetation/`.

**Construir el juego para Mac: `BuildMac`.** `Editor/BuildMac.cs` compila `Assets/Scenes/Vallee.unity` para macOS, en `unity/ChMickair/Builds/Mac/ChMickair.app` (ignorado por Git). Muestra el resultado y cada advertencia de compilación.

**Descargar los assets: `tools/fetch_assets*.sh`.** Tres scripts descargan texturas y modelos **CC0** en `Assets/ThirdParty/`:

| Script | Contenido |
|---|---|
| `tools/fetch_assets.sh` | materiales de suelo (Poly Haven, ambientCG), HDRI del cielo |
| `tools/fetch_assets_vegetation.sh` | rocas, arbustos, helechos, hierbas, flores, texturas de árboles |
| `tools/fetch_assets_buildings.sh` | texturas de los edificios (chalés, iglesia, estaciones, postes) |

Los scripts son **idempotentes**: un archivo ya presente no se vuelve a descargar. La carpeta `ThirdParty/` no está versionada.

**Créditos.** Cada asset tiene su fuente y su licencia en `docs/CREDITS.md`, sección «Unity — assets de terceros». Regla del proyecto: solo assets gratuitos, con su licencia anotada.

### 🛠️ Práctica

1. Ejecuta las pruebas de Unity para ver la salida estándar: `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run`. La salida final muestra `[unity_batch] código de salida 0 — journal : …`.
2. Localiza la construcción de Mac: `grep -n "BuildTarget\|locationPathName" unity/ChMickair/Assets/Editor/BuildMac.cs`.
3. Revisa los créditos: `grep -n "^## \|^### " docs/CREDITS.md | tail -8`.

### ✏️ Ejercicio

El script `unity_batch.sh` espera a que termine otra instancia de Unity antes de arrancar. Explica por qué lee un `pid` dentro del cerrojo: si el proceso que tiene el cerrojo ha muerto (su `pid` no responde a `kill -0`), el cerrojo es **huérfano** y se elimina. Respuesta esperada: sin esta comprobación, un fallo dejaría el cerrojo para siempre, y ningún lanzamiento de Unity volvería a pasar.

---

## r. Balance y continuación

### 🧠 Explicación

El hito R no está terminado. El plan del ADR-027 lo divide en etapas:

- **R-A**: relieve, cielo, luz, marcha y colisiones (hecho: relieve fino, bosque, pueblos);
- **R-B**: parapente, modelo 3D, física con datos reales, vista en primera persona, plegado (en gran parte hecho; queda la lista del capítulo i);
- **R-C**: meteorología, nubes, térmicas (en curso: el cielo ya está conectado a la meteorología de la simulación; lo demás está por rehacer);
- **R-D**: objetos, personajes, pueblos, lanzadera, teleférico (en gran parte hecho; pendiente de validación por el cliente);
- **R-E**: **versión Web** (no empezada: hace falta un build WebGL y probarlo en el navegador, con su presupuesto de rendimiento).

El hito se valida como los demás: el juego funciona, las pruebas se superan, la documentación está al día y el cliente da su acuerdo tras una demostración. Este curso prepara el terreno: explica la arquitectura, las cifras y las herramientas, para que un principiante motivado pueda reconstruir el proyecto.

### 🛠️ Práctica

1. Vuelve a ejecutar la batería completa para comprobar el estado del repositorio: las cuatro órdenes `dotnet test` (parte b), y luego `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run`.
2. Relee el diario de cambios para ver el detalle por cada comentario del cliente: `docs/CHANGELOG.md`, entradas fechadas el 13 de noviembre de 2026 («Refonte Unity, en cours», y después los comentarios del cliente).

### ✏️ Ejercicio

Quieres añadir un nuevo modo de vuelo: un **paracaídas** (BASE jump) que frene la caída. Indica en qué carpeta pones (a) la física, (b) la escena, (c) las pruebas. **Respuesta esperada:** (a) `unity/ChMickair/Assets/Scripts/Sim/Flight/` (sin referencias a Unity); (b) `Scripts/Game/Paraglider/` o una nueva carpeta de `Scripts/Game/`, que lee el estado y lo muestra; (c) `sim-tests-flight/` o `sim-tests/`, con un criterio `[Ignore]` mientras la medida no esté alcanzada.
