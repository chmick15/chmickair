# Guía de la interfaz (UI/UX) — Ch'Mickair

Estado: **lote final entregado**: lotes 0 a 10 entregados, estado por lote en «Estado final por lote» (§ 8). Fase 1: **fase 1 entregada** (auditoría, kit común, pantalla piloto) ; **lote 0 entregado** (división de `PlayHud` y `MainMenu` en archivos parciales, kit con el estilo elegido, menú principal reaplicado) ; **lote 1 entregado** (HUD de vuelo «esencial + detalles a petición», mensajes, competición, misión ; §§ 4 y 5). Lotes 2 a 10 según el § 8.
Capturas: `unity/ChMickair/Captures/ui_avant/` (antes del rediseño), `ui_apres/` (estado actual), `ui_kit/` (galería del kit), `ui_base_lot0/` (estado justo antes de la división). Carpetas ignoradas por git.

## 1. Estilo elegido por el cliente: «oscuro depurado»

Decisión del cliente (coordinación, lote 0):
- **Paneles oscuros translúcidos** (`UiTheme.Panel`, 92 % de opacidad), filete blanco discreto, título arriba cuando lo hay.
- **Un único acento dorado** (`UiTheme.Accent`): títulos de panel y de sección, pestaña elegida (fondo dorado sobrio + subrayado), foco de teclado y de mando.
- **Textos más grandes**: Body 18, Heading 21, Title 26, Display 34, Caption 18 (mínimo).
- **Iconos junto a las etiquetas**: pestañas, lugares, tarjetas, mandos. Conjunto de iconos procedural (`Kit/Icons.cs`).
- **Listas en tarjetas con miniaturas**: fondo pizarra, miniatura a la izquierda, título y subtítulo, valor a la derecha, foco dorado.
- **Legible sobre montaña y cielo**: panel opaco al 92 %, sombra de texto ligera (`UiKit.AddShadow`), texto principal al 95 %, texto atenuado nunca por debajo del 68 %.

## 2. Principios

1. **Una información, un lugar.** Cada dato tiene un solo sitio en pantalla (§ 4). Un panel que repite otra información se elimina o se pliega.
2. **Nada tapa el centro de la pantalla en vuelo.** El personaje, la vela y el horizonte quedan libres. Los mensajes pasan por una única línea superior (§ 5).
3. **Un solo lenguaje visual.** Colores, tamaños y botones salen de `UiTheme`; una pantalla nunca escribe un color o un tamaño fijo.
4. **Mando primero, ratón después.** Todo elemento es alcanzable con teclado y mando; el marco dorado de foco solo aparece con teclado o mando (`UiKit.KeyboardNav`).
5. **Legible en 1280 × 720.** El texto más pequeño se queda en 18 px de referencia (14,4 px reales, lote V33).

## 3. El kit común

Carpeta: `unity/ChMickair/Assets/Scripts/Game/UI/Kit/` (espacio de nombres `ChMickair.Game.UI.Kit`).

| Elemento | Función | Archivo |
|---|---|---|
| `UiTheme` | Paleta, cinco tamaños de texto, espaciados, radios, roles de botón, tonos | `UiTheme.cs` |
| `Widgets.Panel(…, accent, title)` | Panel oscuro, filete, barra de acento (alerta, objetivo), título dorado y filete de acento | `Widgets.cs` |
| `Widgets.Card` | Tarjeta: título coloreado + texto | `Widgets.cs` |
| `Widgets.Text` / `Paragraph` / `Heading` | Textos con el tamaño y color de su rol | `Widgets.cs` |
| `Widgets.Button` / `Style` | Botón por rol (Normal, Primary, Danger, Ghost); foco dorado de UiKit | `Widgets.cs` |
| `Widgets.ToggleStyle` | Estado «elegido»: pestaña o fila en acento dorado; no elegido en pizarra discreta | `Widgets.cs` |
| `Widgets.ListRow` | Fila de lista simple con selección | `Widgets.cs` |
| `Widgets.ListCard(…)` | **Tarjeta de lista**: miniatura, título, subtítulo, valor a la derecha | `Widgets.cs` |
| `Widgets.Icon(…, IconKind, color, …)` | Icono colocado dentro de un elemento | `Widgets.cs` |
| `Widgets.FollowFocus(button, icon)` | El icono pasa a tinta oscura cuando el elemento tiene el foco | `Widgets.cs` |
| `Icons` / `IconKind` | 26 iconos procedurales: despegue, aterrizaje, cima, pueblo, PNJ, tienda, escuela, tiempo, viento, mapa, mochila (con hueco), ajustes, trofeo, moneda, candado, flecha, marca «lograda», teleférico, parada de lanzadera, marcador, reloj, energía, sendero, velocidad, arnés, ropa | `Icons.cs` |
| `Widgets.GaugeBar` | Barra horizontal teñida según el tono (`Set(v, Tone)`) | `Widgets.cs` |
| `Widgets.Badge` | Distintivo de estado (NUEVO, LOGRADO, CAÍDA…) | `Widgets.cs` |
| `KeyHint` | Indicación «tecla + acción»: tecla clara en teclado, botón dorado en mando | `Widgets.cs` |

El kit se apoya en `UiKit` (botones, foco, campos): un botón del kit tiene la misma navegación que un botón existente; solo cambia su aspecto. `UiKit` sigue en su sitio para las pantallas no migradas.

### Tamaños (`UiTheme.Size`)
| Rol | Tamaño (px ref.) | Uso |
|---|---|---|
| Display | 34 | Nombre del juego, título principal |
| Title | 26 | Título de ventana o de página |
| Heading | 21 | Título de panel o de sección |
| Body | 18 | Texto corriente, botones, tarjetas de lista |
| Caption | 14 | Subtítulo, leyenda, distintivo, pie (mínimo) |

El ajuste «Tamaño del texto» (100, 125, 150 %) se aplica a todos estos tamaños (`UiTheme.Fs`).

### Colores (`UiTheme`)
- **Panel**: `Panel` (92 %), filete `PanelEdge`.
- **Acento**: `Accent` / `Focus` (dorado); pestaña o tarjeta elegida: `TabOn` (dorado sobrio) + subrayado `Gold`.
- **Pestaña no elegida**: `TabOff` (pizarra discreta, visible).
- **Tarjetas y botones**: `SurfaceIdle` (pizarra), `PrimaryIdle` (verde montaña), `DangerIdle` (ladrillo), `GhostIdle` (casi transparente).
- **Tonos**: Info dorado, Success verde, Alert anaranjado (`AlertFill`), Objective cian (`ObjectiveFill`), Neutral gris azulado. Son los colores de `MessageStyles` (`Sim/Hud/MessageQueue.cs`).

Atención: los colores se aplican en espacio lineal y el resultado se ve más oscuro que el valor escrito. **Validar cada color en una captura** (píxel). Medidas: fondo de botón del menú antes del rediseño (2, 14, 3), después (74, 98, 111).

### Decisiones técnicas (fase 1 y lote 0)
- Referencia de maquetación: **1600 × 896** (lote V33: altura múltiplo de 8, véase «Espaciado» más abajo).
- Tres claves añadidas a `strings.csv`: `KIT_ACT_LAUNCH`, `KIT_ACT_MENU`, `KIT_ACT_MAP`.
- Iconos dibujados en código: ninguna imagen importada, así que ninguna licencia que seguir. El icono de «mochila» (Equipamiento) es una primera versión a revisar en la fase 2 (se lee mal en tamaño pequeño).

### Espaciado: escala 8 / 16 / 32 (lote V33, 2026-12-07)

Regla del cliente: todo espaciado es múltiplo de 8 px, sobre una sola escala, y solo hay tres valores por pantalla.

- **Marco**: lienzo de referencia **1600 × 896** (`UiTheme.RefSize`, `UiGrid.RefWidth/RefHeight`). La altura pasa de 900 a 896 (= 8 × 112) para que el centro (448) y la parte inferior caigan en la cuadrícula. Los 13 lienzos y raíces de pantalla usan este tamaño.
- **Escala**: `UiTheme.Space.Tight` = 8 (entre una etiqueta y su campo, entre elementos de un mismo grupo), `UiTheme.Space.Default` = 16 (entre grupos vecinos, márgenes internos), `UiTheme.Space.Section` = 32 (entre secciones). Las antiguas constantes `Space1` a `Space5` (4, 8, 12, 16, 24) se eliminan.
- **Relleno según el tamaño del texto**: `UiTheme.Pad(TextSize)` da 8 para Caption y Body, 16 para Heading, 32 para Title y Display.
- **Colocación en la cuadrícula**: `UiKit.Place` redondea los bordes absolutos de cada elemento al paso de 8 (`UiGrid.SnapSpan`), en el marco de referencia, sea cual sea el padre. Un elemento centrado tiene un tamaño múltiplo de 16. `UiKit.Move` y `UiKit.Resize` sustituyen las escrituras directas de `anchoredPosition` y `sizeDelta`. `UiKit.SnapTree(raíz)` recoloca todo un árbol, padres primero, al abrir una pantalla (tienda, lanzadera, escuela, boletín, mapa, título, menú, diálogos).
- **Leyenda**: Caption pasa de 14 a 18 (tamaño del texto). A 1280 × 720 mide 14,4 px reales, frente a 11,2: es el mínimo de legibilidad pedido. Los títulos de la carta y los subtítulos de lista se reducen (`Shrinkable`, hasta el 80 %) para no desbordarse.
- **Excepciones justificadas**: filetes y bordes de 4 px como máximo (sin redondear); fondos estirados sobre todo su padre (bordes de la pantalla); graduaciones del variómetro y de la brújula (dibujadas geométricamente); elementos girados o escalados (decorado); con el ajuste mixto 0,5 del `CanvasScaler`, un borde anclado a la esquina del lienzo real puede quedar a 2 px de la referencia.

**Control** (`unity/ChMickair/Assets/Editor/Espacement/`):
- `V33SpacingAudit`: recorre los lienzos activos, lista los bordes fuera de la cuadrícula (izquierda, derecha, abajo, arriba) y las separaciones entre hermanos fuera de 8 / 16 / 32 (separaciones de hasta 128 px). El informe se escribe junto a las capturas.
- `V33GridOverlay`: trama de 8 px (trazos finos cada 8 px, trazos dorados cada 32 px), centrada en la referencia; solo activa durante las capturas.
- Capturas: `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33EspacementCaptures.Run -captureTag avant|apres` (con gráficos). Salida: `unity/ChMickair/Captures/v33_espacement/` (cada pantalla, con y sin cuadrícula, a 1280 × 720 y 1920 × 1080, más `rapport_<etiqueta>.txt`).
- Pruebas: `sim-tests/UiGridTests.cs` (6 pruebas: redondeo, tamaño centrado, segmento, escala, relleno).

**Resultados del verificador** (25 pantallas, 1280 × 720):

| Medida | Antes | Después |
|---|---|---|
| Bordes fuera de la cuadrícula (suma de 25 pantallas, 1280 × 720) | 6 678 | 1 582 |
| Separaciones fuera de 8/16/32 | 1 167 | 298 |

Base idéntica: «antes» = último commit (663ab62) medido con la versión actual del verificador (informe: `Captures/v33_base/rapport_avant.txt`).

**Pendiente** (el verificador lo lista por ruta de objeto): alturas de paneles y filas fijadas por `ContentSizeFitter` después de la pasada (lanzadera: 154 bordes; tienda, ficha del artículo: 295; HUD a pie, bloque Excursión: 289; mapa, fichas: 95); separaciones fuera de escala en el menú Misiones (87) y en Ajustes (47), que hay que llevar a 8, 16 o 32; contrastes y textos en inglés y español no revisados uno a uno.

## 4. Qué mostrar y dónde

### En vuelo: lo esencial por defecto, detalles a petición (decisión del cliente)

Por defecto, la pantalla solo muestra lo esencial:
| Zona | Contenido por defecto |
|---|---|
| Arriba-derecha | **Variómetro** con subida y bajada, **altitud**, **velocidad** (suelo y aire) |
| Abajo-derecha (o abajo-izquierda) | **Viento y rumbo** en un solo instrumento |
| Arriba-izquierda | **Objetivo de misión** en una línea (o nada) |
| Abajo-centro (discreto) | Acelerador y arnés, en pequeño |

Aparecen **cuando sirven**, o a petición con **H**:
- mapa GPS (cuando se pide, o cuando hay un punto marcado);
- frenos izquierdo y derecho (al frenar o con H);
- acelerador (durante la aceleración o con H);
- factor G (cuando supera 1,5 G o con H).

La **ayuda de teclado** se pliega en una línea: **«F1: teclas»**; el detalle se abre a petición (F1).

Reglas de la pantalla de vuelo:
- Nada tapa el centro (personaje, vela).
- Un instrumento nunca aparece dos veces (el GPS 3D y el mapa GPS no dan la misma información a la vez).
- El bloque de misión ocupa una sola línea; el paso detallado está en el menú.

**Lote 1 entregado (HUD de vuelo)**, archivos: `Play/PlayHud.Vol.cs`, `Play/PlayHud.Messages.cs`, `Play/HudOverlapCheck.cs`, `UI/FlightGauges.cs`, `UI/VarioInstrument.cs`, `UI/GpsDevice.cs`, `Competition/CompetitionHud.cs`, `Missions/MissionHud.cs`, `Sim/Hud/HudLayout.cs` (+ `sim-tests/LayoutTests.cs`, clase `HudFlightRevealTests`).
- **Tecla H, tres estados** en este orden: **esencial** (por defecto), **completo**, **oculto** (`HudModes`: valores 0, 1, 2 de `GameSettings.HudMode`). Los números han cambiado de sentido: 0 ya no es «completa». El menú de Ajustes debe mostrar las etiquetas `UI1_HUD_*` (lo advierte el lote 4).
- **Esencial**: variómetro (instrumento principal), viento y rumbo en una sola brújula (marca dorada en el anillo, velocidad abajo del bloque), objetivo de misión en una línea. Los frenos aparecen por encima del 10 %; el acelerador y el arnés cuando se usan; el cuadrante G por encima de 1,5 G; el mapa GPS a petición (N) o al acercarse a una baliza (1,5 km) o al aterrizaje (120 m).
- Cada instrumento a petición aparece de inmediato, permanece 3 s tras acabar su umbral y luego se apaga con un desvanecimiento de 0,5 s (`RevealTimer`, `FlightReveal`).
- **Completo**: todo queda visible, ayuda completa incluida. **Oculto**: variómetro, brújula, indicadores, GPS y ayuda ocultos; la alerta de caída y el estado de la vela permanecen.
- **Ayuda**: píldora «F1 : teclas» abajo a la izquierda; F1 abre la línea completa de teclas.
- **GPS**: sin hora (está en el variómetro) ni viento (está en la brújula); en vuelo, finura aire, finura suelo y velocidad suelo. Se retira la etiqueta «GPS 3D» del variómetro.
- **Mensajes**: en vuelo, el aviso de objeto va en una columna abajo a la izquierda, sobre la píldora; la línea de mensajes sigue siendo una zona alta, nunca delante del piloto.
- **Competición**: clasificación compacta en vuelo (tres líneas, arriba a la izquierda, bajo los mensajes), plegable con − / +.
- **Misión y lección en vuelo**: una línea (título · valor); la consigna de lección sin lista de comprobación (la lista se queda en tierra).

### A pie (caminata)
Entregado (lote 2): un solo bloque «excursión» abajo a la izquierda (lugar, altitud, desnivel, tiempo, distancia, velocidad, sendero, energía y tendencia, trayecto); viento y rumbo en una misma esfera, veredicto de despegue en una línea bajo la esfera (anemómetro llevado); indicaciones del suelo (despegar, cobra…) como píldoras «tecla: acción» abajo al centro, una o dos a la vez. Detalle: § 8, lotes 2 y 9.

### Menús y pantallas
- Una pantalla = un panel del kit (`Widgets.Panel`, con título) + un pie (ayuda de teclas + botones a la derecha).
- Pestañas: icono + etiqueta; elegida = dorado sobrio y subrayado; no elegida = pizarra discreta.
- Listas: tarjetas (`ListCard`): miniatura, nombre, altitud o valor; selección y foco dorados.
- Tres columnas como máximo (tienda, mochila); dos en el resto. En 1280 × 720, una columna si el texto no cabe.

## 5. Mensajes y superposiciones

Una sola cola (`MessageQueue`), tres estilos: información (dorado), alerta (anaranjado), objetivo (cian).
- Un mensaje de alerta (caída, árbol, fallo) interrumpe a los demás; se mantiene al menos 6 s.
- La indicación de tecla («E: despegar») va en el centro inferior, a 130 px del borde inferior como máximo; no se superpone ni al aviso de objeto ni al consejo.
- El aviso de objeto: en vuelo, columna abajo a la izquierda (lote 1); a pie, a la derecha del centro inferior, no sobre el personaje.
- El consejo del monitor es una tarjeta abajo-izquierda (tono Info).
- En vuelo, como máximo un aviso y un mensaje visibles a la vez.

## 6. Navegación

- **Teclado**: flechas e Intro; Esc cierra la ventana superior.
- **Mando**: cruceta para navegar, A para validar, B para cerrar, LB/RB para cambiar de pestaña.
- **Foco**: marco blanco y fondo dorado (`UiKit.FocusFrame`, `UiTheme.Focus`), visible solo si `UiKit.KeyboardNav` es verdadero. Los iconos de tarjetas y pestañas pasan a tinta oscura con el foco (`FollowFocus`).
- **Indicaciones**: formato «tecla: acción»; las teclas las lee `Loc.KeyLabel` (teclado) o `Loc.PadLabel` (mando).
- **Textos**: nunca fijos en el código; `strings.csv` (fr, en, es), claves `UPPER_SNAKE`.

## 7. Práctica: usar el kit

```csharp
using ChMickair.Game.UI.Kit;

// Panel con título, tarjeta de lista con miniatura, pestaña elegida
var panel = Widgets.Panel(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                          new Vector2(900f, 600f), null, Loc.Get("MY_TITLE"));
var card = Widgets.ListCard(panel.transform, "Despegue de los Alpages", "1250 m de alt.", null, IconKind.Takeoff, UiKit.Cyan,
                            false, UiKit.TopLeft, UiKit.TopLeft, new Vector2(24f, -70f), new Vector2(480f, 52f), () => Choose());
Widgets.ToggleStyle(tabButton, isCurrent);

// Barra al 60 %, teñida de alerta
var gauge = Widgets.GaugeBar(root, "Frenos", UiKit.TopLeft, UiKit.TopLeft, new Vector2(20f, -20f), new Vector2(300f, 16f));
gauge.Set(0.6f, Tone.Alert);

// Indicación «E: despegar» (tecla según el periférico)
KeyHint.Create(root, "Despegar", 'e', "KIT_ACT_LAUNCH", UiKit.TopLeft, UiKit.TopLeft, new Vector2(20f, -200f), 260f);
```

Un color o un tamaño que no esté en `UiTheme`: añadirlo a `UiTheme` con su uso, no en la pantalla.

## 8. Plan de fase 2 (por lotes)

### Lote 0 — entregado: división (sin cambio de comportamiento)
Verificado: compilación sin «error CS»; píxeles de las pantallas del menú idénticos al estado anterior (diferencia de un nivel de color); pruebas `Localization`, `Layout`, `Hud` en verde (40/40).

`PlayHud` (clase parcial, `Game/Play/`):
| Archivo | Contenido | Líneas |
|---|---|---|
| `PlayHud.cs` | Campos, constructor, `Build`, `RegisterBlocks`, `Rebuild`, menús (`OpenMenu`, `ToggleMenu`, `BackPressed`, `ShowMap`, `CloseOverlays`), `Refresh`, `HandleKeys`, `LayoutZones`, `RefreshWindDial`, `TrackEnergyAdvice`, `ClockText`, `HudOverlapCount`, `EnsureEventSystem` | 653 |
| `PlayHud.Messages.cs` | `BuildPickups`, `BuildAdvice`, `Pickup`, `Advice`, `RefreshPickupsAndAdvice`, `PickupColor`, `Message`, `ClearMessages`, `ApplyMessageStyle`, `PlaceMessage` | 173 |
| `PlayHud.Marche.cs` | `BuildHike`, `RefreshHike`, `KnownSites`, `RefreshGuide`, `SetTripPanel`, `SetWindPanel`, `RefreshWalkCompass`, `BuildBulletin`, `ShowBulletin`, `OpenBulletin`, `CloseBulletin`, `RefreshBulletin` | 236 |
| `PlayHud.Vol.cs` | `BuildRecovery`, `RefreshRecovery`, `BuildProgress`, `RefreshProgress`, `RefreshFlight`, `RefreshSinkBanner`, `RefreshPtvHud`, `RefreshFlightHelp`, `WithLessonRestart`, `RefreshFpCollapse`, `HudModeKey`, `HelpLayout`, `RefreshTech`, `GliderHelp` | 325 |

`MainMenu` (clase parcial, `Game/UI/`):
| Archivo | Contenido | Líneas |
|---|---|---|
| `MainMenu.cs` | Armazón: campos, constructor, `Build`, cabecera y pie, `Btn`, `Card`, `Heading`, `Place`, `PageArea`, `ScrollZone`, `ConfigureScroll`, `Open`, `Close`, `SetTab`, `Refresh`, `Tick`, `UpdateNav`, `Back`, `CancelQuitConfirm`, `TabIcons` | 653 |
| `MainMenu.Sites.cs` | Pestaña «Ir a…»: `BuildSites`, `RebuildSites`, `BuildGroup` (tarjetas), `SplitLabel`, `SiteIcon`, `SiteCardH`, `TypeColor`, `VillageRows`, `HamletRows`, `SchoolSite`, `HallRows`, `PoiRows`, `BuildWelcome`, `RefreshWelcome`, `GoToSchool`, `RefreshResumeRow`, tipo `SiteRow` | 304 |
| `MainMenu.Missions.cs` | Propiedad `Missions` (el contenido de Desafíos está en `Missions/MissionsMenu.cs`) | 26 |
| `MainMenu.Gear.cs` | Pestaña Equipamiento: `BuildGear`, `RefreshGear`, `SetGearCat`, `LayoutGearCats`, `ToggleGearUnder`, `SlotsOfCat`, `SlotOf`, `AddItem`, `SelectGear`, `EquipItem`, `Persist`, `Note`, etc. | 428 |
| `MainMenu.Weather.cs` | Pestaña Tiempo: `BuildWeather`, `ApplyWeather`, `RefreshBulletin`, `Percent` | 81 |
| `MainMenu.Flight.cs` | Pestaña Pilotaje: `BuildFlight`, `ControlsView`, `ControlCard`, `LayoutControls` | 115 |
| `MainMenu.Settings.cs` | Pestaña Ajustes: `BuildSettings`, tarjetas secreta y especial, `CommitPilotName`, `OptionsMusic` | 321 |
| `MainMenu.Dialogs.cs` | Diálogos: confirmación, guardado, pantalla, pregunta, glosario (`BuildSave`, `BuildDisplay`, `BuildAsk`, `BuildGlossary`, etc.) | 579 |

### Lotes 3, 4 y 8 — entregados (menú y Desafíos)
- **Ir a…**: cada lugar es una tarjeta (icono, nombre, altitud). Grupo **Personajes** (Teo, Lucie, Marcel…, en su posición). Los secretos no descubiertos son tarjetas bloqueadas (candado). Títulos de grupo como título de sección.
- **Tiempo**: grupo «Ajustes del cielo» (etiqueta a la izquierda, opción a la derecha); el boletín va en un panel con título, desplazable.
- **Pilotaje**: grupos «Ayudas de vuelo» y «Sonido» en líneas claras (deslizador: valor en la línea de la etiqueta); los controles van en un panel desplazable.
- **Ajustes**: grupos Juego, Sonido, Pantalla, Mapa, Piloto, Código secreto, Personajes especiales (este último solo tras el código). Diálogos (salir, guardado, pantalla, pregunta, glosario): paneles del kit centrados, botones por función.
- **Desafíos**: subpestañas a todo el ancho con icono (Escuela, Misiones, Stages, Competiciones). Lecciones agrupadas por nivel del recorrido, en tarjetas: icono de escuela, recompensa con moneda, candado si está bloqueada, distintivo «Superada». Ficha a la derecha, 390 px: su barra de desplazamiento queda dentro del panel. «Mis títulos» a todo el ancho.
- **Escuela** (monitor, PNJ): panel del kit, nombre como título dorado, opciones como botones del kit.
- **Balance de competición**: `CompetitionController.StandingsRows()` aporta la tabla (puesto, nombre, resultado, monedas). La pantalla está en `Competition/CompetitionHud.cs` (lote 1).
- **Navegación**: el orden del foco sigue ahora las columnas (Ajustes: juego y sonido, luego pantalla y mapa, piloto, código). Teclas y pestañas no cambian.
- **Interfaz en vuelo** (Ajustes): etiquetas `UI1_HUD_ESSENTIAL / COMPLETE / MASKED` (por defecto: esencial), con la ayuda «H cambia el modo en vuelo» (`UI3_HUD_HINT`). El refresco del menú (`MainMenu.Refresh`) debe llamar a `RefreshHudPicker()`.

### Lotes 6 y 7 — entregados: tienda, equipamiento, mochila (v31)
- **Tienda** (`Shop/ShopWindow.cs`): tres zonas. Arriba, pestañas con icono (Velas, Arneses y reserva, Ropa, Marcha, Accesorios, Vender). Centro izquierda, la rejilla de tarjetas (dos columnas): miniatura 3D, nombre, nivel en insignia (Básico, Intermedio, Avanzado, Experto: tonos neutro, cian, dorado, naranja, nunca verde), precio con moneda o «● Poseído». Centro, la vista 3D y sus vistas. A la derecha, la ficha con desplazamiento: efectos en claro, nivel requerido (`UI6_SHOP_REQUIRED`), nivel del piloto, aviso (`UI6_SHOP_ABOVE`) si el artículo está por encima; en una vela, talla, colores y características. «Comprar», «Equipar» y «Vender» quedan fijos en la parte inferior de la ficha.
- **Equipamiento del menú** (`UI/MainMenu.Gear.cs`): cada artículo de la lista es una tarjeta con su miniatura de color; la tarjeta elegida toma el acento dorado; «Equipar» es un botón primario del kit.
- **Mochila** (`HikeFly/HikeFlyBag.cs`): tres zonas con el estilo del kit. La ficha del objeto solo existe si hay un objeto elegido: sin él, la columna desaparece y la mochila ocupa su sitio (sin columna vacía). Rejilla de casillas (4 columnas con ficha, 6 sin ella) y vitrina «Colección» (7 o 10 por fila). Equipamiento en casillas de color, «Equipado» como etiqueta, elección en dorado.
- **Casillas blancas de la mochila**: error real, no de captura. La elección era un anillo blanco grueso (`UiKit.Swatch`, 10 % del radio) estirado sobre toda la casilla. Las casillas se rehacen de tamaño fijo, sin anillo.
- **Icono «mochila ligera»** (`HikeFly/BagIcons.cs`, `BagIcon.Pack`): redibujado (tapa maciza, bolsillo vaciado, tirantes, asa), legible a 24 px.
- **Navegación**: mismas teclas y mismo orden de foco (pestañas izquierda-derecha, tarjetas en dos columnas, luego ficha y equipamiento). Sin cambio de comportamiento.

Capturas: `unity/ChMickair/Captures/ui_apres/` (`ui_boutique`, `ui_menu_gear`, `ui_sac_ouvert_pied`, 1280 × 720 y 1920 × 1080).
Pruebas: `dotnet test sim-tests` con filtro Shop|Bag|Clothing|Localization|V30Gear: 117 correctas, 0 fallos.
Pendiente: el icono `IconKind.Bag` del kit (`Kit/Icons.cs`, pestaña del menú) conserva el dibujo anterior; hacerlo si el cliente quiere el mismo icono en todas partes. Aún no hay pictogramas propios para arneses y ropa (el kit no los tiene).

### Lotes en paralelo (archivos disjuntos)
Un lote solo modifica sus archivos. Archivos compartidos (solo el lote 0 o el integrador): `UiKit.cs`, `UiTheme.cs`, `Widgets.cs`, `Icons.cs`, `Loc.cs`, `HikeFlyGame.cs`, `HikeFlyUi.cs`, `MainMenu.cs` (armazón). `strings.csv`: líneas añadidas al final, con prefijo por lote; fusión por el integrador. Cada lote entrega sus capturas `ui_avant` / `ui_apres` con su propia clase `Editor/Captures/V31<Lote>Captures.cs`.

| Lote | Pantalla | Archivos | Prioridad |
|---|---|---|---|
| 1 | HUD de vuelo según la decisión del cliente (§ 4), mensajes, competición, misión | `Play/PlayHud.Vol.cs`, `Play/PlayHud.Messages.cs`, `Play/HudOverlapCheck.cs`, `UI/FlightGauges.cs`, `UI/VarioInstrument.cs`, `UI/GpsDevice.cs`, `Competition/CompetitionHud.cs`, `Missions/MissionHud.cs`, `Sim/Hud/HudLayout.cs` (+ `sim-tests/LayoutTests.cs`) | P1 |
| 2 | HUD a pie, anemómetro, boletín meteorológico | `Play/PlayHud.Marche.cs`, `Play/ApproachPanel.cs`, `Play/GroundActions.cs`, `UI/WindDialView.cs`, `UI/WalkCompass.cs`, `UI/RadioBanner.cs`, `UI/BulletinText.cs` | P1 |
| 3 | Menú: Pilotaje, Tiempo, Ir a… (tarjetas, iconos) | `UI/MainMenu.Sites.cs` (tarjetas ya puestas, por afinar), `UI/MainMenu.Weather.cs`, `UI/MainMenu.Flight.cs` | P1 |
| 4 | Menú: Ajustes, Pantalla, Guardado, Glosario | `UI/MainMenu.Settings.cs`, `UI/MainMenu.Dialogs.cs`, `UI/GameSettings.cs` | P2 |
| 5 | Mapa a pantalla completa | `UI/MapScreen.cs`, `UI/RegionMap.cs` | P2 |
| 6 | Equipamiento y tienda | `UI/MainMenu.Gear.cs`, `UI/GearPreview.cs`, `Shop/ShopWindow.cs`, `Shop/GearThumbs.cs`, `Shop/GearLook.cs`, `Shop/ShopSign.cs` | P2 |
| 7 | Mochila y cuaderno | `HikeFly/HikeFlyBag.cs`, `HikeFly/BagIcons.cs`, `HikeFly/HikeFlyItemViews.cs` | P2 |
| 8 | Desafíos: escuela, lecciones, misiones, competiciones, resultados de manga | `UI/MainMenu.Missions.cs`, `Missions/MissionsMenu.cs`, `Missions/MissionScene.cs`, `HikeFly/HikeFlySchool.cs`, `HikeFly/HikeFlyDialog.cs`, `Competition/CompetitionController.cs` (solo balance) | P1 (pestaña Desafíos) |
| 9 | Lanzadera a demanda | `HikeFly/HikeFlyShuttleMenu.cs` | P3 |
| 10 | Título, carga, creación del piloto | `UI/TitleScreen.cs`, `UI/LoadingScreen.cs`, `UI/LoadingVeil.cs`, `UI/PilotCreation.cs`, `UI/SaveFlash.cs` | P3 |

### Lotes 2 y 9 — entregados (HUD a pie, boletín, lanzadera)
Archivos: `Play/PlayHud.Marche.cs`, `Play/ApproachPanel.cs`, `Play/GroundActions.cs`, `UI/WindDialView.cs`, `UI/WalkCompass.cs`, `UI/RadioBanner.cs`, `UI/BulletinText.cs`, `HikeFly/HikeFlyShuttleMenu.cs`.
- **Bloque de excursión** (abajo a la izquierda, sobre la esfera de viento): nombre del lugar con icono de montaña, casillas altitud, desnivel, tiempo de marcha, distancia, velocidad y sendero (iconos donde el kit los tiene), energía con su tendencia, trayecto en la última línea. Ya no hay título arriba a la izquierda.
- **Viento y rumbo**: una sola esfera (`WindDialView`), el mismo estilo que en vuelo; a pie el norte va arriba y «RUMBO 045°» es una línea de la esfera (`WalkCompass`).
- **Veredicto de despegue**: una línea de color bajo la esfera, cuando el anemómetro va llevado. Las rachas siguen en el inventario.
- **Indicaciones del suelo**: una o dos píldoras «tecla: acción» abajo al centro, nunca sobre el piloto (`GroundInvite`). El componente es local: el `KeyHint` del kit muestra una acción con clave de texto fija, mientras que la indicación viene de la frase del juego. Mismo aspecto (tecla clara, dorado con mando).
- **Menú «En tierra»** (Tab): tarjetas del kit, motivo de una opción imposible bajo la línea; navegación sin cambios.
- **Aproximación**: panel del kit, mismos colores y formas (● ▲ ■).
- **Boletín (T)**: tarjetas. Resumen; cuatro casillas de viento (3000, 2000, 1000 m y en el suelo) con dirección y velocidad; brisa; convección; turbulencia; riesgos en alerta; luego un veredicto por despegue (icono, insignia «Recomendado», «Practicable» o «No aconsejado», y el motivo). Las rachas no las aporta `WeatherBulletin`: hay que añadirlas en la simulación.
- **Lanzadera**: una tarjeta por parada (icono de pueblo, nombre, altitud, distancia en línea recta, precio, tiempo de trayecto estimado «≈ N min»).
- **Radio**: fondo y texto del kit (tamaño «Texto», cian).
- **Pictogramas ausentes en el kit**: reloj (tiempo de marcha), energía, sendero, velocidad: solo texto por ahora. Previsto en `Kit/Icons.cs` (lote final).

### Lotes 5 y 10 — entregados (mapa; título, carga, creación del piloto)
Archivos: `UI/MapScreen.cs`, `UI/RegionMap.cs`, `UI/TitleScreen.cs`, `UI/LoadingVeil.cs`, `UI/PilotCreation.cs`, `UI/SaveFlash.cs` (`UI/LoadingScreen.cs`: solo lógica, nada que cambiar).
- **Mapa**: mapa al 65 % del ancho (1040 × 860 px de referencia, a la izquierda) y una sola columna de 500 px a la derecha: ficha del elemento elegido arriba (icono, nombre, tipo, distancia, detalle, acciones «Ir allí», «Seguir el sendero», «Poner el punto»), filtros en 12 botones con icono (dorado = visible) con «Todo» y «Nada» y el nombre del botón elegido, lista «Elementos, por distancia» en tarjetas compactas (icono del tipo, nombre, distancia), Cerrar y la ayuda plegada abajo («H: Ayuda de los controles»; H, Start o un clic la despliegan).
- **Etiquetas**: prioridad elemento elegido > despegues > pueblos > personajes y puntos > cumbres (`RegionMapView.Prio*`). Una etiqueta que tocaría otra más prioritaria no se dibuja; crece del 100 al 120 % con el zoom; las cumbres solo aparecen desde el zoom 2.
- **Navegación**: sin cambios; en la leyenda, ← → también pasan de un botón a otro.
- **Título**: «Jugar» (primario) sin progreso, «Continuar» (primario) con progreso; los demás botones son normales; salir en ladrillo; logo a 3,6 veces el tamaño Display; subtítulo al tamaño Título, filete dorado.
- **Carga**: fondo liso, título a 1,5 veces el tamaño Display, panel del kit con la etapa, barra `GaugeBar` (tono de información) y el consejo con un icono (Escuela).
- **Creación del piloto**: panel del kit (fondo oscuro translúcido), título dorado, sexo en estado «elegido» (`ToggleStyle`), «Empezar» primario.
- **Aviso de guardado**: fondo de panel del kit, punto verde, texto de cuerpo.

Pictogramas ausentes en el kit: estación del teleférico, parada de minibús, punto puesto y otros puntos. El mapa los muestra con la forma del punto (cuadrado o disco) en su color. Previsto para el lote final en `Kit/Icons.cs`.

### Estado final por lote (lote final)

Capturas: `unity/ChMickair/Captures/ui_apres/` (1280 × 720 y 1920 × 1080). Revisión visual hecha en las 22 pantallas.

| Lote | Estado | Capturas | Pendiente |
|---|---|---|---|
| 0 División y kit | entregado | `menu_sites` | ninguno |
| 1 HUD de vuelo | entregado: lo esencial por defecto, «F1: teclas» | `hud_vol_complet`, `hud_vol_messages_objectif` | corregido: el panel de misión se ensancha en vuelo, la distancia queda entera |
| 2 HUD a pie | entregado, iconos de reloj, energía, sendero, velocidad | `hud_pied_gps_repere`, `hud_pied_messages` | ninguno |
| 3 Menú: armazón, Ir a…, Pilotaje, Tiempo | entregado | `menu_sites`, `menu_flight`, `menu_weather` | ninguno (textos largos en zona con desplazamiento) |
| 4 Ajustes | entregado | `menu_settings` | lista cortada abajo (desplazamiento) |
| 5 Mapa | entregado: leyenda con pictogramas (teleférico, parada de lanzadera, marcador) | `carte` | corregido: el piloto se reserva antes de colocar los nombres; margen de 3 px; los marcadores conservan sus formas (dibujo por primitivas, sin sprite) |
| 6 Equipamiento y tienda | entregado: pestañas de arnés y ropa con iconos | `boutique`, `menu_gear` | corregido: distintivos con fondo oscuro (`boutique`) |
| 7 Mochila | entregado; ficha corregida (filas vacías, cierre inesperado) | `sac_ouvert_pied`, `sac_fiche_objet` | corregido: nombres en dos líneas, distintivo «Equipado» con fondo oscuro; botones de la ficha lado a lado (`sac_fiche_objet`); icono de mochila a validar en juego |
| 8 Desafíos | entregado: la píldora «Lograda» pasa a ser una marca | `menu_missions` | ninguno visible; el borde superior de la lista pasa bajo «Elige una lección» |
| 9 Lanzadera | entregado | `navette_arret` | ninguno |
| 10 Título, carga, piloto | entregado | `titre`, `chargement_epreuve`, `ecole_liste` | «Más tarde» sin fondo en el diálogo del monitor (`ecole_liste`), corregido; «Au revoir» sigue discreto (rol Ghost, a propósito) |

**No capturadas: fin de manga (piloto posado fuera de la carrera) y fin de competición.** El inicio de una competición se rechaza en las escenas de captura: el piloto sigue en vuelo y el teletransporte al despegue se rechaza («Aterriza primero: «Ir a…» se hace a pie»). La herramienta existente `CompetitionCaptures` muestra hoy el mismo rechazo. La última captura válida es `unity/ChMickair/Captures/competitions/v16_compet_fin_resultat.png` (16/11). **Regresión por investigar** antes de rehacer estas capturas.

Decisiones del lote final:
- `WalkCompass` se conserva: `PlayHud` todavía lo llama (`Build`, `Block`, `Set`). Se retira cuando el rumbo a pie se integre directamente en el cuadrante de viento.
- Tecla H del mando: etiqueta «Start» (el mapa se abre con Start).
- Iconos: 26 en total (se añaden marca, teleférico, parada de lanzadera, marcador, reloj, energía, sendero, velocidad, arnés, ropa; mochila rediseñada con hueco, como `BagIcons.Pack`).
- `HikeFlyBag`: protección contra filas vacías (cierre inesperado al abrir una ficha, detectado en las capturas).

### Lote final: integración (un solo agente)
Fusión de `strings.csv`, `docs/CHANGELOG.md`, capturas `ui_apres` completas (1280 × 720 y 1920 × 1080, FR y ES), `dotnet test` completo, actualización de esta guía («fase 2 entregada»).

### Criterios de aceptación (todos los lotes)
- Ningún tamaño ni color fijo fuera de `UiTheme`.
- Compilación sin «error CS». Pruebas de simulación (`Localization`, `Layout`, `Hud`) en verde.
- Navegación por teclado y mando sin cambios (mismas teclas, mismo orden de foco).
- Ningún elemento tapa al personaje en vuelo (captura `hud_vol_complet`).
- Textos en los tres idiomas.

### Lote V32-UI — acabados del rediseño (v32)

Se corrigen cuatro puntos que seguían con el estilo antiguo. **Brújula de vuelo**: panel oscuro del kit, rumbo en dorado dentro de una franja con título (sin etiqueta flotante), anillo y graduaciones sobrios, N en dorado. **Diálogos de la pantalla de título** (salir, empezar de nuevo, ajustes, créditos): panel del kit, título dorado que se vuelve a leer al cambiar de idioma, botones por función (Peligro para «Salir» y «Sí, archivar»). **Mapa**: con zoom ×1, solo los despegues, pueblos, aterrizajes (nombre corto, sin «· manga de viento») y la estación tienen nombre; los personajes (con su chincheta siempre visible), casas y caseríos aparecen desde ×2, y las paradas de lanzadera y las cumbres desde ×3; un mismo nombre se escribe una sola vez (teleférico). **Tecla O** (cámara): añadida a la ayuda a pie, a la ayuda de vuelo (F1) y a la pestaña Pilotaje. **Anillos del kit**: `UiKit.RingOf` rehace su sprite cuando Unity lo destruye (cambio de escena); antes, los indicadores de freno y el cuadrante G se veían como discos llenos. **Boletín**: la pestaña Meteo indica «Viento 15 km/h, rachas 25 km/h» en cada línea; las tarjetas de viento del boletín en vuelo tienen una línea «rachas» bajo la velocidad. Las rachas son el viento medio de la línea más la mayor turbulencia que la simulación da alrededor de los despegues (`WeatherBulletin.GustKmh`, pruebas `V32BulletinGustTests`). Cuidado: una capa blanca translúcida se compone en espacio lineal y se ve mucho más clara que su opacidad (un blanco al 30 % ≈ gris medio); para un filete discreto, usar una opacidad baja. Capturas: `unity/ChMickair/Captures/v32_ui/`.

## 9. Auditoría de la fase 1 (top 10)

Relevada en `ui_avant` y en el código. Estado en el lote 0 entre corchetes.

| # | Problema | Dónde | Prioridad |
|---|---|---|---|
| 1 | Mensajes, consejo, aviso y tecla apilados en el centro en vuelo | `PlayHud.cs` (`_message`, `_pickupBox`, `_adviceBox`, tecla) | P1 [lote 1] |
| 2 | HUD de vuelo sobrecargado (de siete a nueve bloques), GPS 3D y mapa GPS redundantes | `PlayHud.cs`, `GpsDevice.cs`, `FlightGauges.cs` | P1 [lote 1] |
| 3 | Franja de ayuda de teclado arriba, dos líneas de 16 px | `PlayHud.cs` (`_help`) | P1 [lote 1] |
| 4 | Botones de menú casi negros, listas de texto | `MainMenu.cs` (`Btn`), `UiKit.ButtonIdle` | P1 [piloto y lote 0: corregido en la armazón y en «Ir a…»] |
| 5 | Desbordes a 1280 × 720 en la pestaña Desafíos | `MainMenu.Missions.cs`, `Missions/MissionsMenu.cs` | P1 [lote 8] |
| 6 | Estilos incoherentes entre pantallas | todas | P1 [estilo elegido, a aplicar por lote] |
| 7 | Mapa: tres columnas densas, etiquetas que se solapan | `MapScreen.cs`, `RegionMap.cs` | P2 [lote 5] |
| 8 | Unos 20 tamaños de texto distintos | conjunto | P2 [tamaños del kit, a retomar por lote] |
| 9 | Tienda: texto cortado, tres columnas, gamas en verde saturado | `Shop/ShopWindow.cs` | P2 [lote 6] |
| 10 | Mochila: columnas vacías, cuadrícula «?», casillas de equipo vacías | `HikeFly/HikeFlyBag.cs` | P2 [lote 7] |

No capturadas: fin de manga (balance), carga de partida guardada, lanzadera (capturar en los lotes 8 y 9).

## 10. Líneas de changelog propuestas

- UI: kit común (`UiTheme`, `Widgets`, `KeyHint`, iconos `Icons`) en `Game/UI/Kit/`, con el estilo «oscuro depurado».
- UI: menú principal (armazón e «Ir a…»): tarjetas de lugares con iconos, pestañas con acento dorado, textos más grandes; navegación sin cambios.
- Código: `PlayHud` y `MainMenu` divididos en archivos parciales (sin cambio de comportamiento).
- Auditoría UI: capturas previas al rediseño y plan de fase 2 por lotes (`docs/es/guia-ui.md`).

## 11. Comandos v33 (lote V33-COMMANDES, 2026-12-07)

Fuente: `docs/fr/audit-pnj-commandes-v33.md`, top 10 (puntos 1 a 4, 6, 8 y 10). Las etiquetas siguen la distribución real del teclado: en AZERTY, los frenos son Q y D, el arnés A y E (tokens `{k:x}` de `ControlLabels.cs`).

### Lista de comandos tras v33

| Acción | Teclado | Mando |
|---|---|---|
| Recentrar la cámara (en todas partes) | **F** | Select + stick derecho |
| Avance rápido hasta el final (competición) | **Y** (antes: F) | Select + Y |
| Hasta la aproximación final (precisión) | G | Select + X |
| Cámara de fotos (desafíos fotográficos) | O | **Select + Start** (nuevo) |
| Mirar | ratón; **teclado numérico 8 2 4 6**; **Alt + flechas** (portátiles) | stick derecho |
| Recoger la vela | Espacio (**I ya no recoge**) | X mantenido, en tierra |
| Mochila | I | Select + ↓ |
| Freno simétrico (S) | S; **rueda** en vuelo = tope por pasos de 10 % (20 a 100 %, 60 % por defecto) | LT + RT |
| Acelerador | Z o Arriba; **Alt + rueda** = tope (100 % por defecto) | RB |
| Zoom de cámara en vuelo | **Ctrl + rueda** (la rueda sola regula la dosificación) | rueda |
| Vista previa de la tienda | arrastrar, **teclado numérico 8 2 4 6** o Alt + flechas; rueda = zoom | stick derecho |

El zoom a pie y en modo persecución conserva la rueda. En vuelo, la rueda regula el freno S: cada muesca cambia el tope en 10 % y se muestra en pantalla.

### Ajustes (grupo «juego»)

- **Sensibilidad del stick derecho** (0,5 a 2, 1 por defecto): junto a la sensibilidad del ratón. Regula la mirada con el stick derecho y con el teclado de mirada; el ratón conserva la suya.
- **Freno S con teclado (tope)** y **Acelerador con teclado (tope)**: mismos valores que la rueda, por pasos de 10 %. El valor por defecto (60 % para el freno, 100 % para el acelerador) es el de antes de v33.

### Recordatorios según el dispositivo

- El diálogo de un personaje muestra su línea de teclas: «↑↓: elegir · Intro: validar · Esc: adiós» con teclado, «stick izquierdo: elegir · A: validar · B: adiós» con mando. Se actualiza al cambiar de dispositivo.
- La vista previa de la tienda indica «Arrastrar o teclado numérico 8 2 4 6» con teclado, «stick derecho» con mando.
- Los demás avisos (lanzadera, bus mágico, interfaz de vuelo) ya usaban los tokens `{k:}` y `{c:}` que siguen al último dispositivo usado: no han cambiado.

### Decisiones y aplazamientos

- **Teclado en pantalla para escribir con el mando** (punto 7 del top 10): no tratado en este lote.
- La reasignación de teclas sigue sin existir (punto 7 de la auditoría, fuera del top 10).
- La escritura de texto con el mando sigue siendo con la cruceta y la letra, sin teclado en pantalla.

### Capturas

`unity/ChMickair/Captures/v33_commandes/`: ayuda de comandos en vuelo, teclado AZERTY (`aide_commandes_vol_clavier.png`) frente a mando (`aide_commandes_vol_manette.png`), y grupo juego de los Ajustes con los nuevos controles (`reglages_stick_clavier.png`, `reglages_stick_manette.png`). Herramienta: `Editor/Captures/V33CommandesCaptures.cs`.

## 12. Teclado en pantalla y ayuda por dispositivo (lote V33-COMMANDES-2, 2026-12-07)

### Teclado en pantalla (mando)

Cuando un campo de texto tiene el foco (nombre del piloto, código secreto) y el último dispositivo usado es el mando, aparece un teclado en la parte inferior de la pantalla (arriba si el campo está en la mitad inferior). Sigue el estilo del kit: panel oscuro **opaco** sobre un velo que oscurece la pantalla (v33-3: el menú ya no se lee a través de las teclas; un clic en el velo termina la escritura sin tocar el menú), cursor dorado, Aceptar en verde.

- **Distribución**: AZERTY en francés, QWERTY en inglés, QWERTY con ñ en español. Acentos habituales en la tercera fila (é è ç ï ô; á é í ó ú en español). Cifras, «_» y «-». Fila de órdenes: Mayús, Espacio, Borrar, Cancelar, Aceptar.
- **Mando**: cruceta o stick = mover (repetición) · **A** = escribir · **B** = borrar · **X** = mayúsculas · **Start** = aceptar.
- **Ratón**: clic en una tecla; clic fuera del teclado = fin de la escritura.
- **Cancelar** restablece el texto anterior a la apertura. **Aceptar** equivale a la tecla Intro del campo.
- Al usar una tecla del teclado o hacer clic fuera, el teclado en pantalla se cierra y el campo conserva el foco.
- Con el teclado abierto, el mando no controla el juego (A, B, X y Start escriben); Esc conserva su efecto.
- Código: `Sim/Hud/VirtualKeyboard.cs`, `Game/UI/VirtualKeyboard.cs`, `Game/UI/KitInputField.cs`.

### Ayuda de comandos por dispositivo

- Cada línea de ayuda muestra solo las teclas (teclado) o solo los botones (mando), con las etiquetas `{kb:…}` y `{pad:…}`.
- Líneas corregidas: tarjetas «A pie», «En tierra», «En vuelo», «Menús» (cruceta/stick, A, B), pie de menú, aviso de la tienda, `GA_HINT`, `PREVIEW_HINT`, `MINIMAP_*`.
- **Interfaz**: en el mando, H es **Select + ↑** (no Start).
- **Mapa**: solo las líneas del dispositivo activo (mando, o teclado y ratón).
- Cambiar de dispositivo vuelve a leer los textos del menú abierto sin reconstruir la interfaz.

### Prueba en juego simulada

`Assets/Editor/Captures/V33K2PlayTest.cs` lanza la escena Vallée en reproducción con gráficos y dispositivos virtuales. Registro: `unity/ChMickair/Captures/v33_commandes3/journal.txt`; capturas `01`…`08`. Si una verificación falla, la sonda `Editor/Captures/V33InputProbe.cs` (en `InputSystem.onAfterUpdate`) añade el estado de los botones en cada actualización, el teclado en pantalla, el campo con foco y el menú.

**Última pasada (lote V33-COMMANDES-3): 44 OK, 0 FALLOS.** Causas de los 32 fallos anteriores:

| Fallo | Causa | Corrección |
|---|---|---|
| B, X, cruceta, Start, clics y validaciones con el teclado abierto | **Juego**: B es la acción «Cancelar» del módulo de interfaz; `TMP_InputField.OnCancel` cerraba la escritura antes de que el teclado leyera B; el B siguiente cerraba el menú. | `KitInputField.OnCancel` ignora Cancelar mientras el teclado en pantalla tiene el campo (Esc del teclado real conserva su efecto). |
| Start (Aceptar) podía abrir o cerrar el menú | **Juego** (orden de los `Update` no fijo). | `VirtualKeyboard.Busy` silencia el mando en `PlayInputReader` y en la pantalla de título durante el cierre. |
| Rueda a pie (zoom) | **Juego**: la vista orbital restaba 0,01 m por paso; el Input System da ±1 por paso (no ±120). | Zoom proporcional, ~10 % por paso, a pie y en vuelo. |
| Alt + rueda (acelerador) | **Arnés**: el acelerador está al 100 % por defecto, el paso hacia arriba quedaba limitado. | Primer paso hacia abajo (100 → 90 %). |
| Ctrl + rueda (zoom en vuelo) | **Arnés**: la vista de persecución usa un factor (`_camZoom`), no la distancia orbital. | La prueba compara el zoom de todas las vistas. |
| Teclado reabierto justo después de Cancelar | **Arnés**: A se ignora 0,25 s tras un cierre; 10 imágenes en batch duran menos. | Espera de 0,4 s antes de reabrir. |

### Decisiones y aplazamientos

- Acentos fuera de la cuadrícula salvo en la tercera fila; el resto se escribe con el teclado real.
- La reasignación de teclas sigue sin existir.

## 13. Escuela: final de intento, vela en el suelo, textos (lote V33-ECOLE-FLUX, 2026-12-07)

- **Un solo panel a la vez**: el cartel de resultado (centro, arriba) desaparece al abrirse la ventana de resultado, con Esc o B, a los 8 s como máximo, o al empezar otro intento. La guía «Vela que recolocar» espera a que haya desaparecido.
- **Ventana de fallo** (lección, nivel de curso, desafío): título (monitor, «Nivel fallido» o «Desafío fallido»), causa, pregunta, recordatorio de teclas (`V33E_RESULT_KEYS`: «L: repetir · Esc: salir», «LS … B» con mando), luego **Repetir** (botón principal, foco por defecto) y **Salir** (botón discreto).
- **Indicaciones de la vela en el suelo** (pastillas abajo en el centro, el mismo componente que a pie): extendiendo, vela lista («Z: inflar y despegar · Espacio: recoger la vela»), aterrizado («Z: volver a despegar · Espacio: recoger la vela»), recogiendo («Espacio mantenido: más rápido»). Con mando: stick izquierdo ↑ y X. Se callan bajo un menú, una ventana, el menú «En tierra» o la guía «Vela que recolocar».
- **Lista de lecciones**: zona con desplazamiento de 432 px (36 lecciones), títulos de nivel con altura reservada (40 px), textos reducidos hasta el 80 % (`UiKit.Shrinkable`), desplazamiento que sigue el foco de teclado y mando.
- **Panel de lección a pie**: a la izquierda de la columna minimapa / GPS (x = −248, y = −184), en lugar de debajo (la lista previa al vuelo bajaba sobre el GPS); lista en 16 px.
- **`GridFit`**: la altura redondeada al paso de 8 parte de la altura natural del hijo en cada imagen. Antes se quedaba pegada a la mayor altura vista: una ventana reabierta en una vista más corta guardaba 100 a 200 px vacíos.
- **Cambio de dispositivo**: la escuela solo recalcula su texto (nombres de teclas); reconstruir los botones bajo el puntero hacía perder el primer clic tras usar el mando.
- **Comprobación**: `Editor/Captures/V33EcoleFluxPlayTest.cs` mide cada texto de los paneles (cortado, más ancho o más alto que su marco, fuera de su botón) en fr, en, es a 1280 × 720 y 1920 × 1080. Capturas: `Captures/v33_ecole/<idioma>_<ancho>_C*.png`.

## 14. Estados y colores (lote V33-LISIBILITE, 2026-12-07)

Petición del cliente: «revisar la interfaz de todos los menús: el estilo, la lectura, la legibilidad y la comprensión de los elementos según sus colores, sobre todo en Desafíos: lo hecho y lo pendiente». Añadido: rehacer la mochila (categorías, estado, peso, comparación, vista 3D).

### Un único juego de estados para todo el juego

Fuente: `Sim/Hud/ItemStatus.cs` (`ItemStatus`, `ItemStatuses`, puro, probado fuera de Unity); el kit lee `UiTheme.Status`, `UiTheme.StatusIcon`, `UiTheme.StatusLabel`. **Un estado = un color Y un icono Y una etiqueta**: el color nunca va solo.

| Estado | Color (sRGB) | Icono (`IconKind`) | Etiqueta fr / en / es | Contraste sobre tarjeta (escena negra / blanca) | Peor caso daltónico |
|---|---|---|---|---|---|
| Por hacer / disponible | ámbar (1,00; 0,82; 0,34) | `Todo` (círculo vacío) | À faire / To do / Por hacer | 7,5 / 7,3 | 6,6 |
| En curso | azul cielo (0,42; 0,74; 1,00) | `Play` (triángulo) | En cours / In progress / En curso | 5,3 / 5,2 | 4,9 |
| Hecho | menta clara (0,62; 0,95; 0,72) | `Check` (marca) | Réussi / Done / Hecho | 8,2 / 8,0 | 7,8 |
| Fallado (reintentar) | coral claro (1,00; 0,64; 0,46) | `Retry` (flecha circular) | À retenter / Try again / Por reintentar | 5,6 / 5,4 | 4,6 |
| Bloqueado (+ condición) | gris (0,66; 0,68; 0,71) | `Padlock` (candado) | Bloqueado · <condición> | 4,8 / 4,7 | 4,6 |
| Nuevo | rosa (1,00; 0,60; 0,88) | `Star` (estrella) | Nouveau / New / Nuevo | 5,6 / 5,5 | 4,8 |
| Recomendado | turquesa (0,30; 0,90; 0,86) | `Flag` (banderín) | Conseillé / Recommended / Recomendado | 7,0 / 6,8 | 6,5 |
| Equipado | oro lleno (acento), texto tinta | `Clothing` (puesto) | Équipé / Equipped / Equipado | tinta sobre oro 13,8 | 13,0 |
| En tu poder (guardado, en la mochila) | blanco roto (0,90; 0,92; 0,95) | `Bag` (mochila) | En tu poder, Guardado, En la mochila, En casa | 9,1 / 8,8 | 8,6 |

- **Tonos**: hecho y por hacer se oponen en el eje amarillo–azul verdoso y por luminancia, nunca verde contra rojo. Los cinco estados de una lista quedan a ΔE ≥ 20 entre sí en protanopía, deuteranopía y tritanopía (`ItemStatusTests`). Nuevo y recomendado se confunden en deuteranopía: el icono y la etiqueta los separan.
- **Fondo real**: tarjeta `CardIdle` (0,20; 0,25; 0,29; 96 %) sobre el panel (92 %) sobre la escena, **compuestos en espacio lineal** (`ItemStatuses.CardOver`). Simulación: Machado 2009, severidad 1, en lineal (`ItemStatuses.Simulate`, misma matriz que `tools/cvd_simulate.py`).
- **Pastilla de estado** (`Widgets.StatusChip`), **tarjeta de estado** (`Widgets.StatusCard`: barra e icono del estado, línea «Por reintentar · 2 intentos», «Bloqueado · tras la lección 6») y **título de grupo con contador** (`Widgets.GroupHeader`, «3 / 7 hechos»).

### Trampa: color de un botón multiplicado dos veces

`UiKit.Tint` pone el mismo color en la imagen del botón y en el tinte del estado: Unity los **multiplica** (en lineal). Una tarjeta `CardIdle` salía casi negra (medido 0, 1, 1) y una tarjeta elegida `TabOn` salía marrón (tinta sobre marrón: 2:1). `UiTheme.ForTint(color deseado)` da la raíz cuadrada en lineal; lo usa `Widgets.CardTint` (tarjetas del kit, tarjetas y categorías de la mochila).

### Orden de lectura y contadores

`ItemStatuses.ReadingOrder`: en cada grupo, **por hacer** (recomendado, por reintentar, por hacer), **en curso**, **bloqueado** y luego **hechos**, plegados tras «Ver los hechos (n)». Se conserva el orden original dentro de cada familia (la escuela sigue su orden).

### Pantallas

- **Desafíos**: subpestañas con contador («Escuela 5/35»); lecciones, misiones (fallada: «Por reintentar · n intentos»), **nuevo grupo Personajes** (misiones de los PNJ, `Sim/Hud/QuestLog.cs`), **Cumbres y fotos** en tarjetas de información, stages, competiciones. Recompensa visible para lo que queda. Objetivo siguiente: banderín turquesa «recomendado».
- **Error corregido**: un velo gris translúcido cubría la lista de Desafíos (el borde del panel «Cómo ganar monedas» quedaba visible con el panel cerrado).
- **Ir a…**: «1 / 2 encontrados» en los grupos con lugares secretos; secreto por encontrar: tarjeta bloqueada; secreto encontrado: pastilla «Secreto hallado». Tarjetas desactivadas legibles.
- **Tienda**: estado de cada tarjeta en pastilla: «Equipado 1/4», «En tu poder 1/4», «Activo», «Faltan 8»; si no, el precio.
- **Mapa**: filtros en dos filas, marca en cada categoría visible; leyenda del anillo de misión.
- **Ajustes**: «Sí» / «No» escrito junto al interruptor. **Título**: el idioma elegido lleva una marca.

### Mochila (petición del cliente)

Categorías con su número; tarjetas (color, icono, nombre, estado, peso); carga total y resumen («Sillas: 3 · 1,9 kg llevados»); **vista 3D** como en la tienda (girar: arrastrar, teclado numérico 4 6 8 2, stick derecho; zoom: rueda, + / −, gatillos LT / RT); «Probar en el piloto» mantiene el artículo en la vista hasta «Equipar»; **comparación con lo que llevas** (vela: planeo, velocidades, tasa de caída, peso, clase EN; silla: peso, resistencia, protección, nivel), flecha ↑ ↓ **y** palabra («mejor», «peor», «más exigente»).

### Verificación

- Pruebas: `sim-tests/ItemStatusTests.cs` (15).
- Capturas: `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33LisibiliteCaptures.Run -captureTag avant|apres [-captureLang en|es]`; partida de prueba creada en el script (no toca la del jugador). Salida: `unity/ChMickair/Captures/v33_lisibilite/`. Daltonismo: `python3 tools/cvd_simulate.py <carpeta> --only apres_`.

### Pendiente

Lista de Desafíos corta (tres tarjetas visibles); los demás botones del juego conservan la doble multiplicación de color; boletín y HUD (`PlayHud`) sin cambios (otro lote en curso).

**Retoques**: Desafíos: lista de 232 px con el objetivo siguiente arriba, títulos y líneas de estado a tamaño constante en dos líneas si hace falta, textos de la ficha a su ancho, «Mis títulos» a la izquierda. Mochila: marcos con el fondo `Panel` del kit, ficha hasta 16 px de los botones. Consejo de vela: la vela puesta fuera de la tienda (Rufus) cuenta.
