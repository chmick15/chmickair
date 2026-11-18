# Hito 7 (versión v15) — Aterrizaje, caída y despegue; cuerpo del piloto; gamas de velas; sitio de soaring; audio

> Versión española de [jalon-07-v15-atterrissage-soaring.md](../fr/jalon-07-v15-atterrissage-soaring.md). En caso de diferencia, prevalece la versión francesa.

> **Objetivo del hito.** La versión v15 responde a las observaciones del cliente sobre el suelo y el vuelo. El posado se convierte en una prueba real: aproximación final, umbrales de velocidad, choque con su motivo. El despegue se hace fiable en llano y en pendiente, y los consejos de fallo dicen qué hacer. El cuerpo del piloto se anima en 1.ª persona. La tienda ofrece una gama de velas coherente (diez modelos, tres tallas, nueve colores). Una duna de soaring, la « Cresta del Soaring », permite volar la pendiente. El sonido es procedural: variómetro, viento, pasos.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: el « por qué » y el « cómo », con los umbrales y las fórmulas.
> - 🛠️ **Práctica**: lo que escribes en la Terminal o en el editor, y lo que debes ver.
> - ✏️ **Ejercicio**: una modificación concreta, con un resultado verificable.
>
> Las cifras proceden de las fuentes del repositorio: `docs/CHANGELOG.md` (entradas v14 y v15), `docs/recherche/physique-reference.md` (§ 15.16 a 15.18 y § 17), `docs/recherche/gamme-voiles.md` y `docs/recherche/audio.md`. Cuando una cifra es una estimación o un límite, se indica.

**Requisitos:** haber seguido [hito-06-misiones-escuela.md](hito-06-misiones-escuela.md). Las suites de pruebas C# se lanzan con `dotnet` (ver la parte Práctica de la sección h).

**Mapa del repositorio (lo añadido y cambiado en la v15):**

```
Chmickair/
├── docs/recherche/gamme-voiles.md             gama, fichas públicas, banco de los diez modelos
├── docs/recherche/audio.md                    elección del variómetro, del viento y de los pasos
├── docs/recherche/physique-reference.md       § 15.16-15.18 (suelo, posado, despegue), § 17 (soaring)
├── sim-tests/
│   ├── LaunchLandingTests.cs                  posado, choque, despegue, nuevo despegue
│   ├── FlightGroundTests.cs, GroundRulesTests.cs   suelo, caída de la vela, energía en el suelo
│   ├── SoaringTests.cs                        vuelo a lo largo de la duna
│   ├── WingCatalogTests.cs, WingModelBenchTests.cs gamas y banco de los diez modelos
│   └── VarioAudioTests.cs                     ley del variómetro, viento, banco sonoro
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Flight/                    LÓGICA PURA
    │   ├── Paraglider.cs                      posado, choque, despegue (umbrales y constantes)
    │   ├── RecoveryGuide.cs                   pasos después de un choque
    │   └── WingRange.cs                       gama: modelos, tallas, colores
    ├── Scripts/Sim/World/SoaringDune.cs       duna de la Cresta del Soaring
    ├── Scripts/Sim/Audio/                     VarioLaw.cs, WindLaw.cs, Tone.cs
    ├── Scripts/Game/Paraglider/FirstPersonView.cs  vista en 1.ª persona (inclinación, campo)
    ├── Scripts/Game/Audio/                    reproducción: GameAudio, ProceduralTone, Synth
    └── Editor/Captures/                       BodyCaptures.cs, V15Captures.cs
```

---

## a. El posado: aproximación final, umbrales, redondeo

### 🧠 Explicación

El posado ya no es automático. Cuando los pies tocan el suelo, el juego mira la aproximación final y el contacto.

- **Aproximación final**: por debajo de 3 m (`ApproachHeightM`), vela abierta, el piloto se endereza. La aproximación se detecta en el último paso por debajo de 3 m si se cumplen tres condiciones: descenso ≤ 2,5 m/s (`FallVz`), deriva ≤ 2 m/s (`FallLateral`), velocidad sobre el suelo alineada con el rumbo ≤ 7 m/s (`FallAlignedSpeed`). El cierre de la vela también debe mantenerse ≤ 25 % (`ApproachMaxClosed`).
- **Posado**: contacto dentro de los límites y aproximación detectada → « Aterrizaje logrado », piloto de pie.
- **Choque**: contacto fuera de los límites, o sin aproximación detectada → piloto tumbado, con su motivo (`EVENT_FALL_*`: tocó demasiado rápido, demasiado fuerte en vertical, de lado, vela cerrada, sin aproximación).
- **Choque violento**: por encima de 5,5 m/s en vertical o de 12 m/s de deslizamiento (`EVENT_CRASH`).

El **redondeo** (el frenado justo antes del contacto) convierte la velocidad de la vela en resistencia. `Paraglider.FlareCdA` = 20 m² de resistencia a freno completo, aplicados mientras el piloto esté por debajo de `FlareHeightM` = 2,5 m. Fuera de esa zona, las polares a 1 000 m no cambian (§ 15.3 de la física).

Mediciones en aire en calma (§ 15.16): con redondeo progresivo, la velocidad sobre el suelo alineada baja a 4,7 m/s y la velocidad vertical en el contacto es de 1,7 m/s: el piloto se posa de pie. Sin redondeo: 10 m/s alineados, caída. **Límite conocido**: el objetivo del cliente (menos de 1 m/s en el contacto) no se alcanza, porque el modelo no tiene sustentación de redondeo.

El **nuevo despegue** después de un posado exige viento de cara de al menos 2 m/s, o una pendiente de al menos 4,6° en el centro de la vela (`LaunchAidAvailable`). Si no, la vela posada no se hincha, y el menú « En tierra » desactiva la línea y dice por qué.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~LaunchLandingTests"
```

Debes ver, al final de la salida, una línea `Réussi!` con `échec : 0`. Las pruebas del posado verifican: posado de pie y luego nuevo despegue, posado fallido y luego caída, despegue con buen viento sin mensaje de cierre.

### ✏️ Ejercicio

En `unity/ChMickair/Assets/Scripts/Sim/Flight/Paraglider.cs`, baja `FallVz` de 2,5 a 2,0 m/s. Vuelve a lanzar la prueba anterior. Anota qué pruebas fallan y por qué. Después devuelve el valor original: `docs/recherche/physique-reference.md` § 15.16 fija este umbral para el cliente.

---

## b. El choque y la recuperación: el orden de los pasos

### 🧠 Explicación

Después de un choque, el jugador debe hacer tres gestos en orden:

1. **Levantarse.** Posible en cuanto el piloto está inmóvil y la vela está caída (`CollapsedFraction` ≥ 85 %), aunque esté al revés.
2. **Poner la vela en orden.** Una vela al revés, o atravesada al viento, se endereza manteniendo un freno (A/D o S, recorrido ≥ 50 %) durante 3 s (`RightingS`). Soltar antes del final la deja en su posición de origen.
3. **Volver a despegar o guardar.** El nuevo despegue (`RelaunchFromLanded`) se rechaza mientras la vela no esté en orden. El guardado sigue siendo posible.

El menú **« En tierra »** (Tab o Y) agrupa estas acciones. La guía de pasos (`RecoveryGuide.cs`) muestra un solo panel a la vez: se oculta cuando el menú está abierto, e indica las teclas reales (`{k:w}`, `{k:a}`/`{k:d}`, `{k:e}`).

El choque no rebota: el cuerpo se desliza con una deceleración de 7 m/s² (`CrashDecel`) y luego se tumba en 1 s (`CrashLieS`). La vela cae por encima del piloto.

### 🛠️ Práctica

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~FlightGroundTests"
```

Las pruebas `CrashedPilotComesToRestWithinThreeSeconds` y `UpsideDownCanopyIsRightedByHoldingABrake` deben pasar. En el juego, después de un choque, abre el menú « En tierra » (Tab) y sigue los tres pasos.

### ✏️ Ejercicio

En `Paraglider.cs`, busca la constante `RightingS` (3 s) y ponla en 1,5 s. Vuelve a lanzar `FlightGroundTests`. ¿Cuál de las pruebas de puesta en orden falla? Explica por qué un freno mantenido más corto ya no basta para poner la vela en orden.

---

## c. El despegue: hinchado, carrera, consejos de fallo

### 🧠 Explicación

El despegue se juega en tres fases.

- **Hinchado.** El ángulo de inflado `InflationAngle` sube de 0 (vela en el suelo) a 1,40 rad (`OverheadAngle`, ≈ 80°, vela sobre la cabeza). Durante ese tiempo, la tracción de las A y la carrera del piloto dan velocidad aire a la vela. Un viento de cara acelera el hinchado.
- **Carrera y encabritado.** El piloto corre. En el cénit, la vela se sostiene si tiene suficiente velocidad aire. Las líneas tiran del piloto hacia atrás y lo encabritan unos 8°.
- **Despegue.** El piloto se eleva cuando la vela lo sostiene. La fase de despegue (`InTakeoff`) cubre el hinchado, la carrera y los primeros metros: el vuelo por debajo de 5 m durante 6 s (`TakeoffClimbM`, `TakeoffClimbS`).

Se corrigieron tres causas en la v15 (§ 15.17), por orden de efecto:

1. **Contacto de los pies.** El encabritado de 8° levantaba la suela delantera de 2 a 5 cm, cortando el empuje de carrera. La tolerancia de contacto pasa a 6 cm (`Paraglider.FootContactM`).
2. **Encabritado que dependía del momento de entrada en el suelo.** El encabritado estaba acotado por el ángulo en el que la vela pasa bajo el umbral de velocidad en el cénit, que dependía del viento. Ahora queda acotado por `OverheadAngle` (1,40 rad), independiente del viento.
3. **Velocidad de carrera.** Sin encabritado, la sustentación en el cénit sigue por debajo del peso con 9-10 m/s de aire. El despegue en llano con 3-5 m/s sigue, pues, rechazado: no es un error.

Resultados medidos (§ 15.17), en segundos, para una entrada estándar (carrera a fondo). **Llano**: despegue a 6,25 m/s (2,4 s), 6,5 m/s (2,2 s), 7 m/s (1,9 s), 8 m/s (1,7 s); fallo a 6 m/s y menos. El umbral está, pues, en 6,2 m/s. **Pendiente** (terreno que baja delante del piloto, viento de cara):

| pendiente \ viento (m/s) | 0 | 2 | 4 | 6 | 8 |
|---|---|---|---|---|---|
| 15° | 6,9 | 4,2 | 3,2 | 5,5 | 7,3 |
| 20° | 5,7 | 4,0 | 3,1 | 3,0 | 3,6 |
| 25° | 5,1 | 3,7 | 3,2 | 2,8 | 2,6 |

El umbral del juego en llano es `LaunchSite.FlatWindMs` = 7 m/s (margen de 0,8 m/s), y el mensaje `LAUNCH_FLAT` lo explica al jugador.

Cuando el despegue fracasa, se muestra un solo consejo, según la causa: deriva de más de 30° (de cara al viento), viento de cara de más de 10 m/s (demasiado fuerte), carrera demasiado corta (`LAUNCH_FAIL_RUN`: corre más tiempo), viento de cara de menos de 5 m/s (`LAUNCH_FAIL_WIND_WEAK`), o vela que pasó por delante (`EVENT_OVERSHOOT`: espera). El consejo no bloquea el hinchado: el jugador puede volver a intentarlo.

### 🛠️ Práctica

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~LaunchLandingTests"
dotnet test sim-tests-flight/FlightTests.csproj --filter "FullyQualifiedName~Takeoff"
```

El segundo comando lanza las pruebas de despegue de la física (`TakeoffCalmAirFromAlpages`, `TakeoffMatrixOnRealSlopesFliesWithAnyWindUpToEight`, `FlatTakeoffFliesFromAboutSixAndAQuarterToNine`). Verifican las medidas de la tabla anterior.

### ✏️ Ejercicio

En `Paraglider.cs`, pasa `FootContactM` de 0,06 a 0,02 m (la tolerancia antigua). Vuelve a lanzar `dotnet test sim-tests-flight/FlightTests.csproj --filter "FullyQualifiedName~Takeoff"`. Observa los despegues que fallan en pendiente de 25°: esa es la razón de la corrección de la v15. Vuelve a poner 0,06.

---

## d. El cuerpo del piloto en 1.ª persona

### 🧠 Explicación

El cuerpo se anima según la posición real de las manos, las piernas y la silla (`PilotState`, leído por `GliderSimAdapter`). En 1.ª persona, el jugador ve sus manos y sus líneas. La v15 ajusta la postura para que sean legibles:

- **Codos** bajos y separados (preferencia de codo 0,03 en vuelo);
- **puños** a la altura de la barbilla, delante de los elevadores, palmas hacia dentro, pulgares arriba, muñecas rectas;
- **freno 100 % a la izquierda**: la mano se queda a lo largo de la cadera;
- **cámara** inclinada 8° hacia abajo (`FirstPersonView.ViewTiltDownDeg`): los puños quedan en la parte baja del encuadre y el horizonte sigue visible.

Solo se conserva la vista **central**. Las vistas izquierda y derecha se han suprimido del menú; el ciclo de la tecla V en `ValleyBootstrap.cs` está pendiente de retirar (valores `CameraSide.Gauche/Droite` marcados como obsoletos).

La restricción que hay que verificar es el **despeje**: las líneas no deben atravesar el cuerpo. El banco `BodyCaptures` mide la distancia mínima líneas–cuerpo: 2,1 cm en el peor caso, por encima del umbral de 2 cm.

### 🛠️ Práctica

En el editor de Unity, abre el menú **Ch'Mickair ▸ Captures du corps (v14)**: escribe las imágenes del cuerpo. Las capturas de referencia de la v15 están en `docs/captures/jeu/v15_corps_*.png` (vuelo con brazos arriba, freno 100 % a la izquierda, vista central).

Para lanzar las capturas desde la línea de comandos:

```bash
tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.BodyCaptures.Run
```

### ✏️ Ejercicio

En `FirstPersonView.cs`, pasa `ViewTiltDownDeg` de 8 a 0. Vuelve a lanzar las capturas. Compara la imagen: ¿los puños salen del encuadre? Vuelve a poner 8° y explica por qué la inclinación hacia abajo mantiene el horizonte visible.

---

## e. Gamas de velas: cuatro marcas, diez modelos, nueve colores

### 🧠 Explicación

La gama (`WingRange.cs`, § 2 de `docs/recherche/gamme-voiles.md`) sustituye a la antigua vela única. Comprende cuatro marcas ficticias y diez modelos, desde el principiante hasta la acrobacia y el parakite:

| Marca | Modelos (clase) |
|---|---|
| Niko | Bio (EN-B), École 2 (EN-A), Tranquila 2 (EN-A) |
| Piej | Cross 5 (EN-C), Ruta 3 (EN-C), Vieja 4 (EN-D) |
| Nanard | Mini (parakite, fuera de EN), Soar (parakite, fuera de EN) |
| Ch'Mick | Acro (acrobacia, no homologada), Pivot (acrobacia, no homologada) |

Cada modelo existe en **tres tallas** (S, M, L) y **nueve colores**: tres colores propios, con su motivo (chevrones, bandas, damero, degradado, diagonales), y seis colores comunes. Es decir, 10 × 3 × 9 = **270 artículos**. Una vela se compra en su color: ya no hay recoloración en el Equipo.

Las tallas S y L están a ±8 % de superficie respecto de M. La Bios conserva sus tres tallas reales, siendo la S la vela de salida.

La **partida guardada** se migra: la Bios pasa a ser la Niko Bio S (color conservado), la École pasa a ser la Niko École 2 M, la Cross pasa a ser la Piej Cross 5 M, la Mini pasa a ser la Nanard Mini M. La salida (Niko Bio S de origen) sigue en posesión, gratis.

El **banco** (`WingModelBenchTests`) mide los diez modelos en talla M, a 1 000 m y 85 kg, aire en calma. Orden verificado: finura del parakite < École < Bios < Cross, con la acrobacia entre el parakite y la École; velocidad de trim École < Bios < Cross < acrobacia.

**Límites**: las fichas públicas no dan velocidad ni finura para los acróbatas ni para los parakites: esos valores son estimaciones de carga alar. La ficha de la Dune tiene un alargamiento incoherente con su superficie. La Cross, con 41,3 km/h de trim a 85 kg, queda por encima de las mediciones publicadas de las EN-C vecinas (la Cure 2 medida vale unos 37 km/h a 85 kg, por extrapolación): el cliente debe validar este ajuste.

### 🛠️ Práctica

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~WingCatalogTests|FullyQualifiedName~WingModelBenchTests"
```

Debes ver el catálogo (270 artículos), la migración de la partida guardada y las medidas del banco.

### ✏️ Ejercicio

En `WingRange.cs`, cambia el color común o el precio de un modelo, y vuelve a lanzar `WingCatalogTests`. Comprueba que el número de artículos sigue siendo 270; si cambia, explica por qué (10 × 3 × 9).

---

## f. El sitio de soaring: la Cresta del Soaring

### 🧠 Explicación

La duna es una cresta artificial colocada en el fondo del valle (`SoaringDune.cs`):

- **Forma**: cresta E–O de 1,2 km, 150 m por encima del fondo del valle, centro (4800 ; 150) en el marco de la simulación. Cara **norte** de 33°, cara **sur** (a sotavento) de 27°, cima plana de 60 m.
- **Viento**: preajuste « soaring » (`WeatherPreset`, índice 6): viento del norte, 22 km/h a ras de suelo, es decir unos 10 m/s sobre la cresta, sin térmicas ni cúmulos, a las 10 h. El texto que ve el jugador indica 20 km/h: ambas cifras deben armonizarse (ver *Límites*).
- **Sustentación de cresta**: el modelo de relieve (`Weather.WindAt`) da `w = 0,7 · (V · ∇h) · exp(−altura / L)`. El preajuste soaring toma `L = 260 m` (`RidgeDecayM`); los demás, 180 m. Medida en la cara: aproximadamente +2,4 a +2,8 m/s entre 20 y 100 m sobre el suelo, aproximadamente −2 m/s a sotavento.
- **Desbroce**: los árboles de la superficie de la duna más 30 m se retiran al leer la región (636 árboles). Los árboles fuera de la zona + 50 m son idénticos.

Para volar la cresta hay que **volar en cangrejo**: el rumbo debe desviarse de cara al viento; si no, el piloto deriva a sotavento y sale de la banda de ascendencia. Un rumbo alineado con la cresta pierde altitud.

Resultados en 3 minutos, solo frenos (`SoaringTests`): Niko Bio S **+56 m**, Nanard Mini M **+8 m**. Trimado a 600 m a sotavento: −68 m; a 2,5 km de la duna: −350 m. La Mini tiene, pues, un margen escaso y sale de la banda si no se mantiene el rumbo.

### 🛠️ Práctica

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~SoaringTests"
```

Para regenerar las capturas de la duna (despegue, vuelo sobre la cresta a 20, 40 y 60 s):

```bash
tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V15Captures.Run -captureDir docs/captures/jeu
```

Deben aparecer las imágenes `docs/captures/jeu/v15_soaring_1` a `_5`.

### ✏️ Ejercicio

En `WeatherPreset.cs`, dentro de `SoaringPreset()`, pasa `RidgeDecayM` de 260 a 180 m. Vuelve a lanzar `SoaringTests`. ¿Disminuye la ganancia de la Niko Bio S en 3 minutos? ¿Por qué una sustentación que se detiene más abajo aprovecha menos al vuelo de pendiente?

---

## g. Audio: variómetro, viento, pasos

### 🧠 Explicación

Todo el sonido es **procedural**: ningún archivo de audio externo (`docs/CREDITS.md`). La ley del variómetro es pura (`Sim/Audio/VarioLaw.cs`), probada fuera de Unity; la reproducción en tiempo real está en `Game/Audio/` (`ProceduralTone`, `Synth`, `SoundBank`).

**Variómetro** (los valores proceden de los manuales Flytec, descritos en `docs/recherche/audio.md`):

| Parámetro | Valor | Función |
|---|---|---|
| Suavizado | 0,4 s | filtro de primer orden, exacto cualquiera que sea el paso de imagen |
| Inicio / fin de los pitidos | +0,15 m/s / +0,10 m/s | histéresis: sin ir y venir en el umbral |
| Altura | 700 Hz + 120 Hz por m/s, limitada hacia 1 500 Hz (6,67 m/s) | 1 300 Hz a 5 m/s |
| Intervalo entre pitidos | 1,0 s − 0,14 s por m/s, mínimo 0,22 s | más junto en la subida |
| Duración de un pitido | 0,20 s − 0,02 s por m/s, mínimo 0,08 s | duración y silencio disminuyen juntos |
| Tono de caída | umbral −2,5 m/s (ajustable de −4 a −1,5) | 360 Hz en el umbral, −20 Hz por m/s adicional, acotada a 300-380 Hz |

Valores medidos en el banco: a +1 m/s, 11 pitidos en 10 s a 817 Hz; a +3 m/s, 17 pitidos a 1 059 Hz; a −3 m/s, un tono continuo a 350 Hz.

**Viento** (`WindLaw.cs`): volumen y brillo según la velocidad aire (silencio a 2 m/s, fuerza plena a 16 m/s), aleteo de la tela por encima de 9 m/s, chasquidos cuando la vela se repliega. **Pasos**: hierba, grava, nieve, y **roca** por encima de 30° de pendiente.

**Ajustes** (menú Ajustes, guardados): volumen general (100 %), variómetro (80 %), ambiente (100 %). Silencio durante los menús y las pausas.

### 🛠️ Práctica

```bash
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~VarioAudioTests"
```

El banco de estas pruebas escribe tres archivos `.wav` en la carpeta temporal y mide la cadencia y la altura sobre la señal. Puedes escucharlos para juzgar el ajuste.

### ✏️ Ejercicio

En `VarioLaw.cs`, pasa `BeepOnMs` de 0,15 a 0,20 m/s. Vuelve a lanzar `VarioAudioTests`. ¿Qué prueba falla? ¿Por qué el umbral de inicio y el de fin de los pitidos deben seguir separados (histéresis)?

---

## h. Pruebas y capturas

### 🧠 Explicación

Tres suites C# prueban la simulación fuera de Unity, además de las pruebas Unity en el editor:

- `sim-tests/`: posado, choque, suelo, soaring, gamas, audio;
- `sim-tests-flight/`: física del vuelo (criterios del § 12 de `physique-reference.md`);
- `sim-tests-missions/`: misiones y escuela (hito 6).

Un criterio no alcanzado se marca `[Ignore]` con la medida, en lugar de rebajarlo. Las pruebas ignoradas no son, pues, olvidos: son desviaciones documentadas.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj
dotnet test sim-tests-flight/FlightTests.csproj
dotnet test sim-tests-missions/SimTestsMissions.csproj
```

Cada suite debe terminar con `Réussi!` y `échec : 0`. Las pruebas ignoradas se cuentan aparte.

Las capturas se hacen en el editor de Unity (menús `Ch'Mickair ▸ …`) o en la línea de comandos con `tools/unity_batch.sh`. Las imágenes producidas están en `docs/captures/jeu/v15_*.png`.

### ✏️ Ejercicio

Lanza `dotnet test sim-tests-flight/FlightTests.csproj`. Cuenta las pruebas ignoradas. Abre `docs/recherche/physique-reference.md` § 15.18.4 y busca dos de ellas: ¿su medida es la misma que la de la tabla?

---

## Límites conocidos

- **Posado**: el contacto sigue en 1,7 m/s de vertical, en lugar de menos de 1 m/s pedido. El posado con viento de 12 m/s todavía arrastra al piloto a 9,4 m/s.
- **Caída de la vela**: 5,6 a 6,0 s, en lugar de 2 a 4 s. Las pruebas correspondientes están `[Ignore]`.
- **Despegue**: en llano, el vuelo despega desde 6,25 m/s de viento de cara (umbral medido 6,2 m/s, § 15.17). El juego lo indica a partir de 7 m/s (`LaunchSite.FlatWindMs`, mensaje `LAUNCH_FLAT`): margen de 0,8 m/s.
- **Soaring**: el sendero de acceso atraviesa la duna. El texto del jugador (20 km/h) y el preajuste (22 km/h) no coinciden.
- **Gamas**: las velocidades y finuras de los acróbatas y los parakites son estimaciones; la ficha de la Dune es incoherente en el alargamiento.
- **Audio**: los niveles y el aleteo no se han escuchado en el juego. El umbral del tono de caída no tiene cursor en el menú.
- **Cuerpo**: la vista izquierda y derecha todavía no se ha retirado del ciclo de la tecla V.
- **Suite de misiones**: en el momento de redactar, `sim-tests-missions` contiene pruebas de competición en curso (`CompetitionTests.cs`) que fallan; las pruebas de la escuela y de las misiones de este hito pasan. No hay que deducir de ello un problema de la v15.
