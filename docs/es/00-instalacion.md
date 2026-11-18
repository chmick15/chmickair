# Instalación y primeros pasos

> Este documento te explica cómo preparar tu Mac para trabajar en Ch'Mickair: instalar las herramientas de Unity, construir el juego, ejecutar las pruebas y la aplicación de Mac (parte A). La parte B describe el antiguo proyecto Godot, conservado como referencia. La primera vez se lee de principio a fin; después puedes volver a él como una ficha de referencia.

Los comandos se escriben en la **Terminal** de macOS, desde la raíz del repositorio (la carpeta que contiene `CLAUDE.md`, `game/`, `tools/`, `unity/` y `docs/`).

El proyecto tiene dos partes. La **parte A** instala el proyecto **actual**, en Unity 6 (ADR-027). La **parte B**, más abajo, describe el antiguo proyecto **Godot**, que se conserva como referencia: ya no es el punto de partida del desarrollo.

---

# Parte A: Unity 6 (proyecto actual)

> El curso del hito R explica la arquitectura (`hito-R-rediseno-unity.md`). Aquí solo instalamos lo necesario para lanzar el juego.

## A1. Las herramientas necesarias

| Herramienta | Versión | Para qué sirve |
|---|---|---|
| **Unity Hub** | la más reciente | Instalar y gestionar las versiones de Unity |
| **Unity Editor** | **6000.5.8f1** (versión exacta) | Editar, construir el juego, ejecutar las pruebas de Unity |
| Módulos **Mac Build Support (Mono)** y **WebGL Build Support** | la misma versión | Construir la aplicación de Mac; el módulo WebGL servirá para la versión Web (etapa R-E) |
| **SDK de .NET** | **10.0** (el equipo de referencia usa 10.0.302) | Pruebas de la simulación (`dotnet test`) |
| **Git** | reciente | Versionar el código |
| **Python 3** | cualquier versión 3 reciente | Scripts `tools/fetch_assets*.sh` (lectura de las API) |
| **curl**, **unzip** | incluidos en macOS | Descarga y descompresión de assets |

> **¿Por qué la versión exacta?** El archivo `unity/ChMickair/ProjectSettings/ProjectVersion.txt` fija `6000.5.8f1`, y `tools/unity_batch.sh` espera esa ruta de instalación. Otra versión puede recompilar el proyecto de forma distinta.

---

## A2. Instalar Unity Hub y Unity 6000.5.8f1

1. Descarga **Unity Hub** desde el sitio oficial de Unity e instálalo en `Aplicaciones`.
2. En Unity Hub, ve a **Installs** (Instalaciones) y luego a **Install Editor** (Instalar un editor). Elige la versión **6000.5.8f1**.
3. Marca los módulos **Mac Build Support (Mono)** y **WebGL Build Support**, y instala. Los nombres exactos pueden variar según la versión de Unity Hub.
4. Comprueba la ubicación, que es la que esperan las herramientas:
   ```bash
   ls /Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity
   ```
   Si Unity está en otro lugar, indica su ruta una sola vez:
   ```bash
   export UNITY="/ruta/a/Unity.app/Contents/MacOS/Unity"
   ```

---

## A3. Activar la licencia Personal

La licencia **Personal** es gratuita. Se activa en Unity Hub, con una cuenta de Unity: abre los ajustes de Unity Hub (icono de engranaje), la sección **Licenses** (Licencias) y añade la licencia **Personal**. Si el lanzamiento en línea de comandos muestra un error de licencia, aquí es donde se corrige.

---

## A4. Instalar el SDK de .NET 10

1. Descarga el **SDK de .NET 10.0** para macOS desde el sitio de Microsoft y ejecuta el instalador `.pkg`.
2. Comprueba la instalación:
   ```bash
   /usr/local/share/dotnet/dotnet --list-sdks
   ```
   Debes ver una línea `10.0.…` seguida de la ruta del SDK.

**Trampa conocida.** En el equipo de referencia, el comando `dotnet` **no** está en el `PATH`: `command -v dotnet` no devuelve nada. Los scripts usan, pues, la ruta completa `/usr/local/share/dotnet/dotnet` (variable `DOTNET` para cambiarla). Para escribir simplemente `dotnet`, añade esta línea a tu archivo `~/.zshrc` y abre una nueva Terminal:

```bash
export PATH="/usr/local/share/dotnet:$PATH"
```

Los ejemplos de este curso escriben `/usr/local/share/dotnet/dotnet`: funcionan en cualquier caso.

---

## A5. Descargar los assets de terceros

Las texturas, los modelos y los HDRI **no** están en el repositorio: se descargan con scripts. Todos son gratuitos (CC0 o MIT), y sus licencias están en `docs/CREDITS.md`. Lánzalos desde la raíz del repositorio:

```bash
cd ~/Documents/Chmickair
tools/fetch_assets.sh                 # materiales de suelo, HDRI del cielo
tools/fetch_assets_vegetation.sh      # rocas, arbustos, hierbas, texturas de árboles
tools/fetch_assets_buildings.sh       # texturas de los edificios
```

Los scripts son **idempotentes**: un archivo ya presente no se vuelve a descargar, así que puedes relanzarlos sin riesgo. Escriben en `unity/ChMickair/Assets/ThirdParty/`, carpeta ignorada por Git.

A continuación, **cuece el relieve fino** (6,25 m). El archivo `heights_hi.f32` está ignorado por Git (pesa 59 MB): tras clonar el repositorio hay que recrearlo.

```bash
tools/bake_terrain.sh
```

Cuenta con alrededor de un minuto. El script escribe `heights_hi.f32` y añade el bloque `hi` a `region.json`. La parte d del curso del hito R explica lo que hace el afinado.

---

## A6. Construir la escena

La escena `Assets/Scenes/Vallee.unity` se construye con cuatro comandos, en este orden. Cada uno lanza Unity en modo batch mediante `tools/unity_batch.sh`:

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ProjectSetup.Run
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ValleyBuilder.Build
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Vegetation.VegetationBuilder.Build
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageBuilder.Build
```

El primero configura el proyecto (render URP, copia de profundidad). El segundo construye el terreno a partir del relieve fino. El tercero coloca el bosque y la vegetación; el cuarto, los pueblos y el teleférico. Cada comando debe terminar con `[unity_batch] código de salida 0`. Las carpetas `Assets/Generated/` y `Assets/ThirdParty/` no están versionadas: hay que rehacer estos pasos tras un clon.

> Los mismos pasos están en el menú **Ch'Mickair** del editor (Configurer le projet, Construire la vallée, Végétation, Villages), en ese orden. Sus nombres están en francés en el código, y así aparecen en el editor.

---

## A7. Ejecutar las pruebas

**La simulación** (fuera de Unity, rápida):

```bash
/usr/local/share/dotnet/dotnet test sim-tests
/usr/local/share/dotnet/dotnet test sim-tests-flight
/usr/local/share/dotnet/dotnet test sim-tests-world
/usr/local/share/dotnet/dotnet test sim-tests-weather
```

Cada comando debe mostrar `échec : 0` (el texto aparece en francés en un Mac configurado en francés). Los «omitidos» son criterios no alcanzados, marcados con su desviación (curso del hito R, parte i).

**La capa Unity** (pruebas `AudioTests`, 12 comprobaciones):

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run
```

Los resultados se escriben en `unity/ChMickair/Library/chmickair_tests.txt`. El código de salida vale `0` si todo pasa.

> **Atención.** `tools/run_tests.sh` ejecuta las pruebas **Godot** (parte B); no prueba el proyecto Unity.

---

## A8. Construir la aplicación de Mac

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BuildMac.Build
```

La aplicación se escribe en `unity/ChMickair/Builds/Mac/ChMickair.app` (carpeta ignorada por Git). El diario muestra una línea `[Ch'Mickair] Build Mac : Succeeded, 0 erreur(s), …`, seguida de las advertencias de compilación, si las hay.

---

## A9. Lanzar la aplicación

Haz doble clic en `unity/ChMickair/Builds/Mac/ChMickair.app` desde el Finder, o escribe:

```bash
open unity/ChMickair/Builds/Mac/ChMickair.app
```

Si macOS bloquea la aplicación en el primer arranque, haz **clic derecho → Abrir** y confirma.

Algunas teclas para empezar:

| Tecla | Efecto |
|---|---|
| **Esc** | Menú del juego (los textos siguen el idioma elegido) |
| **E** | A pie: interactuar (hablar, despegar cerca de un despegue). En vuelo, Q y E mueven el arnés |
| **V** | Cambiar de vista (primera persona, persecución, tercera persona) |
| **I** | Mochila |
| **M** | Mapa |
| **N** | GPS-variómetro |
| **T** | Boletín meteorológico |

Para medir el parapente en el build, lanza la aplicación desde la Terminal con el indicador de medida:

```bash
unity/ChMickair/Builds/Mac/ChMickair.app/Contents/MacOS/ChMickair -batchmode -nographics -logFile /tmp/bench.log --bench-parapente
```

---

## A10. Abrir el proyecto en el editor

1. En Unity Hub, pestaña **Projects** (Proyectos), luego **Add** (Añadir). Selecciona la carpeta `unity/ChMickair` de tu repositorio.
2. Abre el proyecto con la versión **6000.5.8f1**.
3. En la ventana **Project**, abre `Assets/Scenes/Vallee.unity` y pulsa el botón **▶** (reproducir).

---

## A11. Solución de problemas de Unity

**«Unity occupé, j'attends mon tour…»** (Unity ocupado, espero mi turno). No es un error: `tools/unity_batch.sh` espera a que termine otra instancia de Unity. El cerrojo está en `/tmp/chmickair_unity.lock`. Si queda tras un fallo, el script lo retira solo cuando su proceso ya no existe.

**Errores de compilación C#.** El script los muestra al final (líneas `error CS…`). El diario completo se indica en la última línea (`journal : …`); ábrelo para leer el detalle.

**El terreno está plano o no aparece.** Falta `heights_hi.f32`: lanza `tools/bake_terrain.sh` (sección A5).

**La escena está vacía o incompleta.** Faltan los assets de terceros, o un paso de la sección A6 no se hizo en orden. Vuelve a lanzar los tres scripts `tools/fetch_assets*.sh` y luego los cuatro comandos de construcción.

**`dotnet: command not found`.** Usa la ruta completa (sección A4).

**No se oye nada.** Comprueba que no haya dos oyentes de audio en la escena: la prueba `AudioTests` lo verifica (sección A7).

---

# Parte B: histórico, el proyecto Godot (`game/`)

> Esta parte describe el antiguo proyecto, en **Godot 4.7.2** (GDScript, renderer Compatibility, exportación Web). Permanece en el repositorio como referencia de fórmulas y datos: `game/`, `tools/run_tests.sh`, `tools/export_web.sh`, `tools/serve_web.py`. Estas herramientas siguen funcionando, pero el desarrollo habitual se hace en `unity/`.

## 1. Las herramientas necesarias

| Herramienta | Versión | Para qué sirve |
|---|---|---|
| **Godot Engine** | **4.7.2 stable** (versión exacta) | Editar el juego, ejecutar las pruebas, exportar a la Web |
| **Export templates** de Godot | 4.7.2 (la misma versión) | Archivos necesarios para generar la versión Web |
| **Git** | reciente | Versionar el código |
| **Python 3** | cualquier versión 3 reciente | Servidor local (`tools/serve_web.py`) |
| **Chrome** y **Safari** | recientes | Probar el juego en el navegador |

> **¿Por qué la versión exacta?** El pliego de condiciones exige Godot 4.7.2 (parte A.3). Otro número puede producir diferencias de render o de exportación. Si actualizas Godot, es una decisión que debes anotar en `decisiones-tecnicas.md`.

---

## 2. Instalar Godot 4.7.2

1. Ve a **godotengine.org**, sección de descargas, y elige la versión **4.7.2 stable**.
2. Toma la edición **estándar** (no la versión «.NET»: el proyecto no usa C#, ver ADR-001).
3. Descomprime el archivo y coloca **`Godot.app`** en `~/Desktop/` (el escritorio). Es la ubicación que busca el script `tools/godot.sh`.
4. En el primer arranque, macOS puede bloquear la aplicación: haz clic derecho sobre `Godot.app` → **Abrir**, y confirma.

### Dónde busca Godot el script

El archivo `tools/godot.sh` prueba, en este orden:

1. la variable de entorno `GODOT`, si está definida;
2. `~/Desktop/Godot.app/Contents/MacOS/Godot`;
3. `/Applications/Godot.app/Contents/MacOS/Godot`;
4. un comando `godot` disponible en el `PATH`.

Si Godot está en otro lugar, indica su ruta una sola vez en tu shell (sustituye la ruta por la tuya):

```bash
export GODOT="/chemin/vers/Godot.app/Contents/MacOS/Godot"
```

Comprueba después que el script lo encuentra:

```bash
tools/godot.sh --version
```

Debes ver `4.7.2.stable.official...`. Si ves «Godot introuvable» (Godot no encontrado), repite el paso 3 o define la variable `GODOT`.

---

## 3. Instalar los export templates Web

Los **export templates** son los motores precompilados que Godot ensambla con tu juego para producir el archivo `.wasm` del navegador. Sin ellos, la exportación falla.

### Método A: desde el editor (recomendado)

1. Abre Godot 4.7.2 (aparece el gestor de proyectos).
2. Menú **Editor → Gestionar plantillas de exportación…**
3. Haz clic en **Descargar e instalar**. Godot descarga el archivo oficial y guarda los archivos en el lugar correcto.

### Método B: manualmente

1. Descarga el archivo **`Godot_v4.7.2-stable_export_templates.tpz`** desde la página oficial de Godot (la misma que usa el editor). Un `.tpz` es un simple archivo `.zip`: puedes descomprimirlo con el Finder.
2. Crea la carpeta de destino y copia en ella los archivos `web_*.zip` y `version.txt` del archivo:

```bash
mkdir -p ~/Library/Application\ Support/Godot/export_templates/4.7.2.stable/
# Copia aquí los archivos web_*.zip y version.txt extraídos del archivo
ls ~/Library/Application\ Support/Godot/export_templates/4.7.2.stable/
```

El archivo `version.txt` debe contener exactamente `4.7.2.stable`. El preajuste de exportación de Ch'Mickair **no** usa hilos (ADR-003): los archivos que se usan son `web_nothreads_release.zip` y `web_nothreads_debug.zip`. Copiarlos todos no causa ningún problema.

---

## 4. Instalar Git y Python 3

**Git.** Escribe `git --version`. Si no hay nada instalado, macOS te propone instalar las herramientas de línea de comandos: acepta. También puedes instalar la última versión desde git-scm.com.

**Python 3.** Escribe `python3 --version`. macOS a veces trae una versión antigua o ninguna: instala Python 3 desde python.org. El servidor local solo usa la biblioteca estándar, así que no hay dependencias que instalar con `pip`.

Para configurar tu identidad en Git (una sola vez):

```bash
git config --global user.name "Ton nom"
git config --global user.email "ton.email@example.com"
```

---

## 5. Abrir el proyecto en el editor

El proyecto Godot no está en la raíz del repositorio, sino en **`game/`** (ADR-008: Godot no debe importar la documentación ni las herramientas).

1. Abre Godot 4.7.2.
2. En el gestor de proyectos, haz clic en **Importar**.
3. Selecciona el archivo **`game/project.godot`**, haz clic en **Importar** y luego en **Editar**.

La primera apertura tarda unos segundos: Godot crea la carpeta `game/.godot/` (caché de importación, ignorada por Git) y compila las traducciones a partir de `game/i18n/strings.csv`.

En el editor, la escena principal es `scenes/game/game.tscn`. Pulsa **F5** para ejecutar el juego en una ventana. El renderer mostrado debe ser **Compatibility**.

---

## 5 bis. ¿Dónde está el proyecto?

El proyecto vive en **`Documents/Chmickair`**, en tu carpeta personal (`~/Documents/Chmickair`). Todos los comandos del curso se ejecutan **desde esa carpeta**:

```bash
cd ~/Documents/Chmickair
tools/export_web.sh          # exporta el juego a build/web/
python3 tools/serve_web.py   # servidor local en http://localhost:8060
```

Rutas como `tools/export_web.sh` son relativas a la raíz del repositorio. La Terminal debe estar, por tanto, dentro de `Chmickair`, y no en tu carpeta personal (`~`).

**Error típico: `no such file or directory: tools/export_web.sh`.** La Terminal se quedó en la carpeta personal. Escribe `cd ~/Documents/Chmickair`, comprueba con `pwd` que estás en `Chmickair` y vuelve a lanzar el comando.

**Error: `Address already in use`.** Ya hay un servidor en el puerto 8060, normalmente un `serve_web.py` lanzado antes. Detén el anterior con **Ctrl+C** en la Terminal donde se ejecuta, o lanza el nuevo en otro puerto: `python3 tools/serve_web.py 8061`.

---

## 6. Ejecutar las pruebas automáticas

Las pruebas comprueban las reglas que nunca deben romperse: el paso de tiempo fijo, el limitador de seguridad, el determinismo. Se ejecutan **sin ventana** (modo `--headless`).

```bash
tools/run_tests.sh
```

Salida esperada (las líneas exactas pueden variar ligeramente):

```
  OK    10 s simulées = 1200 ticks quel que soit le FPS [...]
  OK    même nombre de ticks → état identique bit-à-bit
  OK    garde-fou : max 12 ticks par frame (obtenu 12)
  OK    pilote : 50 000 pas → états identiques
  OK    terrain : même graine → mêmes altitudes
  OK    terrain : sommet central crédible (...)

6 test(s), 0 échec(s)
```

El código de salida del script vale `0` si todo pasa, y `1` en caso contrario. Es útil para un control automático: `tools/run_tests.sh && echo "todo bien"`.

---

## 7. Exportar el juego para el navegador

```bash
tools/export_web.sh
```

El script:

1. importa los recursos (`--import`);
2. lanza la exportación con el preajuste **«Web»** definido en `game/export_presets.cfg`;
3. escribe el resultado en **`build/web/`** (ignorada por Git) y muestra el tamaño.

Debes obtener una carpeta de unos **38 Mo**, que incluye el archivo `index.wasm` (unos 39 Mo sin comprimir) e `index.pck` (los recursos). En el servidor, el conjunto ocupa unos 10 Mo comprimido.

Para una versión de depuración, con mensajes de error detallados:

```bash
tools/export_web.sh debug
```

---

## 8. Servir el juego en local

```bash
python3 tools/serve_web.py
```

Después abre **http://localhost:8060** en tu navegador. Para detener el servidor, pulsa `Ctrl+C` en la Terminal.

El servidor:

- sirve `build/web/` con los tipos MIME correctos (`.wasm`, `.pck`);
- desactiva la caché (`Cache-Control: no-store`) para ver siempre la última exportación;
- añade las cabeceras COOP/COEP, que no son necesarias para nuestra exportación sin hilos, pero quedan listas si algún día activamos los hilos.

Se puede pasar otro puerto como argumento: `python3 tools/serve_web.py 8080`.

---

## 9. Probar en Chrome y Safari

1. Ejecuta `python3 tools/serve_web.py` y abre **http://localhost:8060** en **Chrome**.
2. Espera a que termine la carga: aparecen el valle, el lago y el bosque, y un piloto fantasma gira en espiral.
3. Comprueba el HUD: el **título**, la **ayuda** de los controles y los **diagnósticos** (tecla **H**: la ayuda y los diagnósticos cambian juntos): IPS, render `Compatibility`, simulación a **120 Hz**, número de tick, altitud y variómetro.
4. Repite la prueba en **Safari** con la misma dirección.

Controles que debes probar:

| Tecla / acción | Efecto |
|---|---|
| Arrastrar el ratón | Girar alrededor del relieve |
| Rueda | Acercar / alejar |
| **V** | Seguir al piloto fantasma (o volver a la vista libre) |
| **P** | Pausar la simulación (la cámara sigue moviéndose) |
| **L** | Cambiar de idioma (FR → EN → ES) |
| **H** | Mostrar / ocultar la ayuda y los diagnósticos (cambian juntos) |

> **Safari**: si necesitas la consola para depurar, activa el menú **Desarrollo** en **Safari → Ajustes → Avanzado**. Marca «Mostrar el menú Desarrollo en la barra de menús».

---

## 10. Despliegue (más adelante)

El despliegue **no** se hace en el Hito 0. Se hará en la primera publicación. La elección está registrada en **ADR-010** (`docs/es/decisiones-tecnicas.md`):

- **GitHub Pages no sirve** mientras el repositorio sea privado, porque requiere una suscripción de pago.
- Soluciones gratuitas recomendadas: **itch.io** (pensado para juegos Web, con página privada o borrador posible) y/o **Cloudflare Pages** (gratuito, compatible con un repositorio privado, compresión automática).
- Estos servicios piden una **cuenta a tu nombre**: la crea el cliente cuando se quiera publicar. Hasta entonces, las pruebas se hacen solo en local con `tools/serve_web.py`.

El principio es el mismo en todas partes: se publica el contenido de `build/web/` tal cual, sin modificarlo. Como la exportación no usa hilos (ADR-003), el alojamiento no necesita ninguna cabecera especial.

---

## 11. Solución de problemas

**Página en blanco, o el juego no arranca.**
Abre el juego **a través del servidor** (`http://localhost:8060`). No hagas doble clic nunca en `build/web/index.html`: el navegador lo abre como `file://` y la carga de `.wasm` y `.pck` falla. Abre la consola del navegador (Chrome: `Cmd+Option+J`) para leer el mensaje de error.

**«Export templates not found» o la exportación falla.**
Las plantillas no están en la versión correcta o en el lugar adecuado. Comprueba que `version.txt` contiene `4.7.2.stable` y que la carpeta se llama exactamente `4.7.2.stable` (sección 3).

**«Godot introuvable» al ejecutar un script.**
Define la variable `GODOT` (sección 2), o coloca `Godot.app` en `~/Desktop/`.

**Los cambios no aparecen en el navegador.**
Vuelve a exportar (`tools/export_web.sh`) y limpia la caché: en Chrome, `Cmd+Mayús+R`; en Safari, menú **Desarrollo → Vaciar cachés** (o `Cmd+Option+E`). El servidor ya envía `no-store`, pero una pestaña antigua puede conservar una copia.

**El puerto 8060 ya está en uso.**
Arranca el servidor en otro puerto: `python3 tools/serve_web.py 8061`.

**Las pruebas fallan después de una modificación.**
No cambies el valor de `SimClock.TICK_RATE` ni la lógica de `SimClock` sin entender la prueba afectada. Una prueba que falla es una alerta: lee el nombre de la prueba y el documento del hito que explica esa regla.

**Git quiere añadir archivos `.godot/` o `build/`.**
Estas carpetas están en `.gitignore`. Si aparecen en `git status`, comprueba que no has movido el archivo `.gitignore`.
