# Carta gráfica Ch'Mickair — paleta, tipografía, tokens

Bloque 1 de la identidad visual (`docs/fr/logo-brief.md`, 2026-12-15). **Una única fuente de verdad para la UI y el logo**:
`unity/ChMickair/Assets/Scripts/Sim/Hud/BrandPalette.cs` (C# puro, sin UnityEngine). `UiTheme` (kit), `MenuPalette`,
`ItemStatuses` y el futuro logo (bloque 2) leen sus valores; un color = **una línea**.

Pruebas: `sim-tests/BrandPaletteTests.cs` (contraste de 51 pares texto / fondo, paleta, degradados, cuadrícula, cifras tabulares) ·
lámina `docs/fr/preuves/2026-12-15-charte-graphique-planche.jpg` (generada por `python3 tools/branding/charte_board.py`, que
lee `BrandPalette.cs`: no copia los hex).

![Lámina de la carta](../fr/preuves/2026-12-15-charte-graphique-planche.jpg)

## 1. Explicación

### 1.1 La regla 60 / 30 / 10

| Parte | Familia | Colores | Dónde |
|---|---|---|---|
| **60 %** | Dominante: la **noche** azulada | Noche, Abismo, Velo de pantalla | Fondos, masas, paneles, páginas, velos a pantalla completa |
| **30 %** | Secundaria: la **pizarra de las crestas** | Cresta (± clara, oscura), Pizarra, Pestaña, Bruma | Tarjetas, botones corrientes, pestañas, la **vela** y las crestas del logo |
| **10 %** | Acento: el **oro** | Oro, Oro profundo, Oro apagado (± claro), Oro sobre claro | **Eventos** (moneda, logro, récord), **foco**, **detalles** (título de sección, pestaña elegida, interruptor encendido) |
| función | **Acción: teal** | Teal, Teal claro, Teal pulsado, Teal profundo | El **botón principal** (Empezar, Comprar, Equipar, Vamos…) |
| función | **Destructivo: ladrillo y rojo** | Ladrillo, Rojo, Rojo profundo, Rojo sobre claro | Salir, eliminar, vender, perder un vuelo |
| función | **Estados** | Éxito, Aviso, Peligro, Alerta, Objetivo (+ 2 fondos) | Estados y mensajes, nunca el decorado |

Degradados **suaves** permitidos (dos paradas cercanas de una misma familia, diferencia de luminancia ≤ 0,25, texto legible en las dos paradas,
probado): Noche (Abismo → Noche), Cresta (Cresta clara → Cresta, la «tarjeta iluminada»), Oro (Oro → Oro profundo), Teal (Teal claro → Teal),
Nieve (Nieve → Tecla).

### 1.2 Paleta con nombre

Ratios: contra **Noche** `#05080B` (fondo oscuro), contra **Nieve** `#F2F4F5` (fondo claro), y del texto puesto encima (Tinta / Blanco).
Umbral WCAG: **AA = 4,5:1**, **AAA = 7:1**. «(tono)»: valor dado a un botón UGUI, mostrado más oscuro (ver § 3.3).

| | Nombre | Hex | Familia | Uso | vs Noche | vs Nieve | Tinta / Blanco encima |
|---|---|---|---|---|---|---|---|
| ![](../fr/charte/pastilles/05080B.png) | **Noche** (Nuit) | `#05080B` | 60 % | fondo de los paneles (92 %) y del HUD (96 %) | 1,00 | 18,20 | 1,08 / 20,08 |
| ![](../fr/charte/pastilles/0E131A.png) | **Abismo** (Abysse) | `#0E131A` | 60 % | velo opaco, base de los degradados de fondo | 1,08 | 16,89 | 1,01 / 18,64 |
| ![](../fr/charte/pastilles/05080A.png) | **Velo de pantalla** (Voile d'écran) | `#05080A` | 60 % | velo a pantalla completa detrás del menú y del diálogo (88 %) | 1,00 | 18,20 | 1,09 / 20,08 |
| ![](../fr/charte/pastilles/33404A.png) | **Cresta** (Crête) | `#33404A` | 30 % | tarjeta en reposo, masa secundaria | 1,89 | 9,65 | 1,74 / 10,64 |
| ![](../fr/charte/pastilles/475761.png) | **Cresta clara** (Crête claire) | `#475761` | 30 % | tarjeta con el cursor encima | 2,68 | 6,79 | 2,47 / 7,49 |
| ![](../fr/charte/pastilles/1F262B.png) | **Cresta oscura** (Crête sombre) | `#1F262B` | 30 % | tarjeta pulsada, pista | 1,31 | 13,89 | 1,21 / 15,32 |
| ![](../fr/charte/pastilles/8CA1AB.png) | **Pizarra** (Ardoise) | `#8CA1AB` | 30 % | botón corriente (tono) | 7,46 | 2,44 | 6,88 / 2,69 |
| ![](../fr/charte/pastilles/ADBFC7.png) | **Pizarra clara** (Ardoise claire) | `#ADBFC7` | 30 % | botón corriente con el cursor encima (tono) | 10,57 | 1,72 | 9,74 / 1,90 |
| ![](../fr/charte/pastilles/4C5C63.png) | **Pizarra pulsada** (Ardoise pressée) | `#4C5C63` | 30 % | botón corriente pulsado (tono) | 2,89 | 6,31 | 2,66 / 6,96 |
| ![](../fr/charte/pastilles/6B808A.png) | **Pestaña** (Onglet) | `#6B808A` | 30 % | pestaña no elegida (tono) | 4,86 | 3,75 | 4,48 / 4,13 |
| ![](../fr/charte/pastilles/C7D6E0.png) | **Bruma** (Brume) | `#C7D6E0` | 30 % | velo del logo sobre oscuro, tono neutro | 13,50 | 1,35 | 12,45 / 1,49 |
| ![](../fr/charte/pastilles/FFDB73.png) | **Oro** (Or) | `#FFDB73` | 10 % | evento, título de sección, foco | 14,94 | 1,22 | 13,78 / 1,34 |
| ![](../fr/charte/pastilles/E6B842.png) | **Oro profundo** (Or profond) | `#E6B842` | 10 % | interruptor encendido, plano dorado | 10,80 | 1,68 | 9,96 / 1,86 |
| ![](../fr/charte/pastilles/9E7A24.png) | **Oro apagado** (Or sourd) | `#9E7A24` | 10 % | pestaña o línea elegidas (texto tinta) | 5,03 | 3,62 | 4,64 / 3,99 |
| ![](../fr/charte/pastilles/B89438.png) | **Oro apagado claro** (Or sourd clair) | `#B89438` | 10 % | pestaña elegida con el cursor encima | 7,01 | 2,60 | 6,46 / 2,86 |
| ![](../fr/charte/pastilles/7A5A0E.png) | **Oro sobre claro** (Or sur clair) | `#7A5A0E` | 10 % | texto dorado sobre fondo claro | 3,15 | 5,77 | 2,91 / 6,37 |
| ![](../fr/charte/pastilles/2BB8A8.png) | **Teal** | `#2BB8A8` | acción | botón principal (texto tinta) | 8,15 | 2,23 | **7,51** / 2,46 |
| ![](../fr/charte/pastilles/5FD6C8.png) | **Teal claro** | `#5FD6C8` | acción | botón principal con el cursor encima | 11,41 | 1,59 | 10,52 / 1,76 |
| ![](../fr/charte/pastilles/1E9A8C.png) | **Teal pulsado** | `#1E9A8C` | acción | botón principal pulsado | 5,79 | 3,14 | 5,34 / 3,47 |
| ![](../fr/charte/pastilles/0B6E64.png) | **Teal profundo** | `#0B6E64` | acción | acción o logo sobre fondo claro | 3,28 | 5,55 | 3,02 / 6,12 |
| ![](../fr/charte/pastilles/9E4D47.png) | **Ladrillo** (Brique) | `#9E4D47` | destructivo | botón destructivo en reposo (tono) | 3,45 | 5,28 | 3,18 / 5,82 |
| ![](../fr/charte/pastilles/C7332E.png) | **Rojo** (Rouge) | `#C7332E` | destructivo | botón destructivo con el cursor encima | 3,77 | 4,83 | 3,47 / 5,33 |
| ![](../fr/charte/pastilles/731A1A.png) | **Rojo profundo** (Rouge profond) | `#731A1A` | destructivo | botón destructivo pulsado | 1,81 | 10,06 | 1,67 / 11,10 |
| ![](../fr/charte/pastilles/B3261E.png) | **Rojo sobre claro** (Rouge sur clair) | `#B3261E` | destructivo | texto destructivo sobre fondo claro | 3,07 | 5,92 | 2,83 / 6,54 |
| ![](../fr/charte/pastilles/FFFFFF.png) | **Blanco** (Blanc) | `#FFFFFF` | neutro | texto: 95 % principal, 80 % secundario, 68 % atenuado, 45 % desactivado; filetes 12-14 % | 20,08 | 1,10 | 18,51 / 1,00 |
| ![](../fr/charte/pastilles/121412.png) | **Tinta** (Encre) | `#121412` | neutro | texto sobre oro, teal y fondos claros | 1,08 | 16,78 | 1,00 / 18,51 |
| ![](../fr/charte/pastilles/46525C.png) | **Tinta suave** (Encre douce) | `#46525C` | neutro | texto secundario sobre fondo claro | 2,51 | 7,26 | 2,31 / 8,01 |
| ![](../fr/charte/pastilles/F2F4F5.png) | **Nieve** (Neige) | `#F2F4F5` | claro | fondo claro (logo claro, documentos) | 18,20 | 1,00 | 16,78 / 1,10 |
| ![](../fr/charte/pastilles/DBE0E3.png) | **Tecla** (Touche) | `#DBE0E3` | claro | tecla de teclado, globo de ayuda claro | 15,09 | 1,21 | 13,91 / 1,33 |
| ![](../fr/charte/pastilles/99FFB3.png) | **Éxito** (Succès) | `#99FFB3` | estado | logro, buen estado, diagnóstico | 16,55 | 1,10 | 15,26 / 1,21 |
| ![](../fr/charte/pastilles/FFBF73.png) | **Aviso** (Avertissement) | `#FFBF73` | estado | atención, recordatorio | 12,38 | 1,47 | 11,42 / 1,62 |
| ![](../fr/charte/pastilles/FF8C80.png) | **Peligro** (Danger) | `#FF8C80` | estado | fallo, peligro | 8,91 | 2,04 | 8,21 / 2,25 |
| ![](../fr/charte/pastilles/FF8C61.png) | **Alerta** (Alerte) | `#FF8C61` | estado | alerta del HUD (caída, viento fuerte) | 8,77 | 2,07 | 8,09 / 2,29 |
| ![](../fr/charte/pastilles/8CE5FF.png) | **Objetivo** (Objectif) | `#8CE5FF` | estado | objetivo de misión, lección | 14,12 | 1,29 | 13,02 / 1,42 |
| ![](../fr/charte/pastilles/260A07.png) | **Fondo de alerta** (Fond d'alerte) | `#260A07` | estado | fondo de un mensaje de alerta (96 %) | 1,08 | 16,86 | 1,00 / 18,60 |
| ![](../fr/charte/pastilles/08202A.png) | **Fondo de objetivo** (Fond d'objectif) | `#08202A` | estado | fondo de un mensaje de objetivo (96 %) | 1,20 | 15,22 | 1,10 / 16,80 |

Los **nueve colores de estado de lista** (`ItemStatuses`: por hacer, en curso, hecho, reintentar, bloqueado, nuevo, recomendado, equipado,
poseído) siguen siendo los del lote V33-LISIBILITE (seguros en protanopía, deuteranopía y tritanopía; ≥ 4,5:1 sobre tarjeta, escena negra o
blanca, con simulación de daltonismo): `ItemStatusTests` y `BrandPaletteTests.Etats_distincts_et_lisibles_dans_la_charte`
pasan con los fondos de la carta. «Equipado» = el Oro de la carta.

### 1.3 Contrastes probados (pares reales, `BrandPaletteTests`)

Los fondos son translúcidos: el contraste se calcula sobre el fondo **real**, compuesto en espacio lineal (como Unity) encima de
escenas **límite**: negra, **gris medio** `#808080` (valle soleado, luminancia 0,22) y **blanca** (nieve a pantalla completa).
Menú = velo de pantalla 88 % + panel Noche 92 %; tarjeta = menú + Cresta 96 %; HUD = Noche 96 %. Botones: color **mostrado**
(imagen × tono de estado, § 3.3). Ratio = el más bajo de las escenas exigidas.

| Par (fondo oscuro) | Exigido | Ratio |
|---|---|---|
| Texto principal 95 % / menú | AAA | 16,17 |
| Texto secundario 80 % / menú | AAA | 13,78 |
| Texto atenuado 68 % / menú | AA | 11,86 |
| Oro (título, valor) / menú | AAA | 12,63 |
| Teal (enlace de acción) / menú | AA | 6,89 |
| Bruma / menú | AAA | 11,41 |
| Éxito · Aviso · Peligro / menú | AAA | 13,99 · 10,47 · 7,53 |
| Texto principal · atenuado · Oro / tarjeta | AA | 10,31 · 7,67 · 8,04 |
| Tinta / botón principal teal: reposo · encima · pulsado | AAA · AAA · AA | 7,51 · 8,84 · 6,32 |
| Tinta / foco oro (mostrado) | AAA | 10,99 |
| Tinta / pestaña elegida: reposo · encima | AA | 4,64 · 5,46 |
| Texto principal / botón corriente: reposo · encima | AA | 6,01 · 4,53 |
| Texto principal / pestaña: reposo · encima | AA | 10,82 · 8,86 |
| Texto principal / destructivo: reposo · encima | AA | 12,66 · 10,73 |
| **HUD** valor blanco · oro · éxito · objetivo · texto atenuado (todas las escenas) | **AAA** | 10,87 · 8,48 · 9,39 · 8,01 · 12,06* |
| **HUD** aviso · peligro (escena ≤ gris medio) | **AAA** | 10,64 · 7,65 |
| **HUD** aviso · peligro (nieve a pantalla completa) | AA | 7,02 · 5,05 |
| **Mensaje** de alerta, texto alerta (escena ≤ gris medio / nieve) | **AAA** / AA | 7,08 / 4,77 |
| **Mensaje** de alerta · de objetivo, texto blanco | **AAA** | 10,42 · 9,83 |
| **Mensaje** de objetivo, texto objetivo | **AAA** | 7,24 |

\* texto atenuado: AAA hasta el gris medio, 8,06 (AA… e incluso AAA) sobre la nieve.

| Par (fondo claro) | Exigido | Ratio |
|---|---|---|
| Tinta / Nieve | AAA | 16,78 |
| Tinta suave / Nieve | AAA | 7,26 |
| Cresta / Nieve | AAA | 9,65 |
| Teal profundo / Nieve | AA | 5,55 |
| Oro sobre claro / Nieve | AA | 5,77 |
| Rojo sobre claro / Nieve | AA | 5,92 |
| Tinta / Tecla · Bruma · Oro · Teal | AAA | 13,91 · 12,45 · 13,78 · 7,51 |
| Tinta / Oro profundo | AA | 9,96 |
| Blanco / Teal profundo | AA | 6,12 |

**Límite físico, asumido**: un texto rojo o anaranjado no puede alcanzar 7:1 sobre un fondo translúcido puesto sobre la nieve
blanca (haría falta un fondo opaco al 98,5 %). Decisión: fondo del HUD al **96 %** (`HudAlpha`): AAA hasta una escena gris medio
(el caso habitual: valle, bosque, cielo), **AA garantizado** sobre la nieve, más la sombra proyectada del texto (`TextShadow`).

## 2. Tipografía: Sora

| | |
|---|---|
| Fuente | **Sora** (The Sora Project Authors, 2019), github.com/sora-xor/sora-font, versión 2.000 (`fonts/ttf/`) |
| Licencia | **SIL Open Font License 1.1**: texto completo en `unity/ChMickair/Assets/Fonts/Sora/OFL.txt`; ningún nombre reservado |
| Grosores (2) | **Regular** (texto, valores) y **Bold** (títulos, botones, logo): `Sora-Regular.ttf`, `Sora-Bold.ttf` |
| TMP Font Assets | `Assets/Fonts/Sora/Resources/Sora UI SDF.asset` y `Sora Bold UI SDF.asset`: SDF, muestreo 90, margen 9, atlas 2048 **dinámico**, multi-atlas, precargados con los 220 caracteres del juego (strings.csv fr/en/es + literales C#) |
| Negrita real | `Sora Bold UI SDF` = grosor 700 de `Sora UI SDF`: `<b>` y `FontStyles.Bold` usan la negrita real (ya no negrita falsa); misma sombra (`UiKit.AddShadow`) |
| Respaldo | **LiberationSans UI SDF** (52 glifos ausentes en Sora: flechas ←↑→↓↔, griego Δ α…, ●○■▲▼, ≈≠∞√, ─│); no falta nada más que antes |
| Por defecto | `UiKit.Font` carga Sora primero; **TMP Settings** → fuente por defecto = Sora (todo texto TMP fuera del kit) |
| Regenerar | `tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.TmpSetup.CreateSoraFont` |

Escala (sin cambios, `UiTheme.Size`): Display 34 · Title 26 · Heading 21 · Body 18 · Caption 18, × `MenuScale` 1,25 en los menús,
× ajuste «Tamaño del texto» 100 / 125 / 150 %. Sora es **~10 % más ancha** que Liberation Sans (medido sobre una frase tipo) y tiene un
interlineado más alto: el kit absorbe la diferencia (reducción automática de los textos `Shrinkable`, salto de línea, zonas desplazables);
única corrección necesaria: el valor de los selectores (`UiKit.Picker`) queda en una línea reducida (hasta 78 %) si cabe; si no, pasa a
dos líneas (`UiKit.Shrinkable(t, 0.78f, oneLine: true)`, `UiKit.Refit`), en lugar de desbordar sobre la flecha («Todos los niveles ▼»,
tienda, español). Capturas: `../fr/preuves/2026-12-15-charte-sora-boutique-es.jpg`, `../fr/preuves/2026-12-15-charte-sora-reglages-150.jpg`.

**Cifras tabulares**: Sora tiene la función OpenType `tnum` (glifos `zero.tf`… a 676/1000 em), pero TextMesh Pro
no aplica las sustituciones GSUB. Mismo resultado obtenido con la etiqueta TMP `<mspace=0.676em>` en cada secuencia de cifras:
`Sim/Hud/TabularDigits.Wrap` (puro, probado, idempotente, respeta las etiquetas), aplicada al variómetro (`VarioInstrument`), a los
indicadores (`FlightGauges`), a los valores del GPS (`GpsDevice`) y a `UiKit.Num`. No hace falta fuente monoespaciada de respaldo.

## 3. Tokens (un valor = una línea)

Valores en `Sim/Hud/BrandPalette.cs` (`BrandPalette`, `BrandTokens`), expuestos al kit por `Game/UI/Kit/UiTheme.cs`.

| Token | Valor | `UiTheme` |
|---|---|---|
| Espaciados (cuadrícula de 8) | 8 / 16 / 32 | `Space.Tight` / `Default` / `Section` |
| Radio único | **12 px** (botones, tarjetas, paneles, pastillas) | `Radius` (= `RadiusControl` = `RadiusPanel`); sprite `UiKit.Rounded` |
| Barra de acento | 4 px | `AccentBar` |
| Contorno de foco | 3 px, blanco 95 % | `FocusWidth` (`UiKit.FocusFrame`) |
| Contorno de un mensaje del HUD | 2 px | `OutlineWidth` (`PlayHud`) |
| Sombra del texto | desplazamiento 0,6, dilatación 0,4, negro 75 % | `TextShadow`, `TextShadowOffset`, `TextShadowDilate` |
| Sombra de un panel (bloque 3) | desplazamiento 8, desenfoque 16, negro 35 % | `PanelShadowOffset`, `PanelShadowBlur` |
| Placa bajo un texto sobre la escena | negro 62 %, márgenes 8 × 4 | `Backing`, `BackingPadX`, `BackingPadY` |
| Objetivo mínimo | 40 px | `TargetMin` |
| Opacidades | panel 92 %, HUD 96 %, velo 88 %, tarjeta 96 % | `Panel`, `HudFill`, `Scrim`, `CardIdle` |
| Cifras tabulares | 0,676 em | `BrandTokens.TabularEm` |

Colores del kit (`UiTheme`): `Panel`, `PanelSolid` (Abismo), `Scrim`, `HudFill`, `PanelEdge`, `Rule`, `Inset`, `Track`,
`Text{Primary,Secondary,Muted,Disabled}`, `Ink`, `Accent`, `AccentDeep`, `Focus`, `Action` (teal), `Tone{Info,Success,Alert,Objective,Neutral}`,
`AlertFill`, `ObjectiveFill`, `Surface*`, `Card*`, `KeyCap`, `Primary*` (teal), `Danger*`, `Ghost*`, `TabOn*`, `TabOff*`, `State*`.
Los antiguos colores de `UiKit` (`Gold`, `Soft`, `Muted`, `Cyan`, `Warm`, `PanelColor`, `FocusFill`, `Primary*`, `Danger*`,
`InsetFill`, `LineColor`, `SwitchOn`, `BackingColor`) se han convertido en **alias** de estos tokens.

### 3.3 Trampa: el color de un botón se multiplica

`UiKit.Tint` aplica el mismo tono sobre la imagen y sobre el estado «reposo»: Unity los **multiplica** en lineal, así que el color se muestra
«al cuadrado». Para mostrar exactamente un color de la carta (botón principal teal, pestaña elegida oro apagado), pasar por
`UiTheme.ForTint` (raíz cuadrada). `BrandPalette.Shown(image, tinte)` reproduce este cálculo: los ratios de los botones de arriba son
los de la pantalla.

## 4. Usos permitidos y prohibidos

**Permitido**
- Fondo, masas: Noche / Abismo (60 %). Tarjetas, botones corrientes, pestañas, velo y crestas del logo: familia Cresta / Pizarra / Bruma (30 %).
- **Oro**: un evento (moneda ganada, logro, récord, novedad), el foco de teclado o mando, un título de sección, la pestaña o línea elegidas, un interruptor encendido, un valor importante (precio).
- **Teal**: **un** botón principal por pantalla o por ficha, texto **tinta**.
- **Ladrillo → rojo**: acción que sale, destruye, vende o hace perder un vuelo; texto blanco.
- Estados: texto, icono, barra o fondo de mensaje, **siempre** con un icono o una etiqueta.
- Degradados suaves de la lista del § 1.1 (dos paradas de una misma familia).

**Prohibido**
- ❌ El oro en un botón de acción (el oro nunca es «haz clic aquí»); ❌ el teal para un evento o una decoración.
- ❌ El rojo para otra cosa que un destructivo o un estado de peligro/alerta; ❌ un color de estado como decoración.
- ❌ Más de un botón principal teal por pantalla; ❌ más de un acento oro «fuerte» (plano) por zona.
- ❌ Un texto blanco sobre Oro, Teal, Bruma, Nieve o Tecla (contraste < 2,5); ❌ el Oro, el Teal o la Bruma como texto sobre fondo claro (usar Oro sobre claro, Teal profundo, Tinta suave).
- ❌ Un texto por debajo de 4,5:1; ❌ un texto del HUD sin fondo `HudFill` (o placa `Backing`) ni sombra; ❌ un fondo HUD por debajo del 96 % para un mensaje de alerta.
- ❌ Un color como único portador de información (daltonismo); ❌ un color escrito a mano en una pantalla (`new Color(…)`, `<color=#…>`): pasar por `UiTheme`.
- ❌ Un degradado entre dos familias (oro → teal, noche → rojo…); ❌ un degradado sobre el que el texto baja de su nivel.
- ❌ Un tercer grosor, otra fuente (fuera del respaldo LiberationSans automático), cursiva o negrita falsa.
- ❌ Un radio distinto de 12 px, un espaciado fuera de 8 / 16 / 32 (salvo bordes finos de 1 a 4 px).

## 5. Práctica

```csharp
using ChMickair.Game.UI.Kit;
// Botón principal: teal, texto tinta, todo lo demás viene del kit.
var go = Widgets.Button(parent, Loc.Get("SHOP_BUY"), Role.Primary, TL, TL, pos, size, Buy, TextSize.Body);
// Título de sección: oro (detalle), cuerpo: blanco 80 %.
Widgets.Text(parent, "Titre", Loc.Get("MENU_SOUND"), TextSize.Heading, TL, TL, pos, size, TextAlignmentOptions.Left, UiTheme.Accent);
// Valor de instrumento: cifras tabulares.
UiKit.SetText(label, TabularDigits.Wrap(UiKit.Dec(vz, 1) + " m/s"));
// Texto enriquecido coloreado: nunca un hex escrito a mano.
string ok = "<color=" + BrandPalette.ToHex(BrandPalette.Success) + ">" + txt + "</color>";
```

## 6. Ejercicio

1. Añade a `BrandPalette.Pairs()` el par «Texto secundario / tarjeta» (blanco 80 % sobre `CardBg`, AA) y ejecuta
   `dotnet test sim-tests --filter BrandPaletteTests`. ¿Qué ratio obtienes?
2. Cambia `HudAlpha` a 0,92 y vuelve a ejecutar las pruebas: ¿qué pares fallan, y por qué (§ 1.3)? Vuelve a poner 0,96.
3. Elige el color de un botón «Vender» en la tienda, y luego el de una insignia «+12 monedas»: justifícalo con el § 4.

## 7. Sustituido en este bloque / dejado para el bloque 3

**Sustituido** (sin cambiar la maquetación): `UiTheme` lee `BrandPalette`; alias de `UiKit` (oro único `#FFDB73` en lugar de dos oros vecinos, cian = Objetivo, cálido = Alerta, panel = Noche, botón principal verde → **teal**, destructivo = ladrillo de la carta);
`MainMenu`/`MissionsMenu` `PanelBase` → `PanelSolid`; velos de pantalla de `MainMenu`, `MainMenu.Dialogs`, `TitleScreen` → `Scrim`;
`PlayHud` (tinte y fondos de alerta/objetivo → tokens al 96 %, recordatorio PTV → `StateWarning`, contorno → `OutlineWidth`) ; `MissionHud`
(éxito, peligro, medida) ; `MissionController` (puerta validada) ; `BulletinText` (hex del título y de los riesgos leídos en la carta) ;
sombra de texto, foco, radio, placa `Backed` → tokens.

**Dejado para el bloque 3 (rediseño de componentes)**: valores que conectar a los tokens al rediseñar:
- `UiKit.ButtonIdle/High/Press` (botón corriente casi negro en pantalla una vez multiplicado), `SwitchOff`, `CardFill`, `disabledColor` de `Tint` (el botón principal desactivado se vuelve un teal oscuro bajo la tinta: «Equipar» en gris, poco legible).
- `RegionMap` (57 colores de mapa: POI, relieve, trazados), `MapScreen` (fondo 97 %, cursor, escala), `MissionScene` (puertas, objetivos), `VarioInstrument` (pantalla LCD del instrumento), `FlightGauges` (pistas y anillos al 50 %: AA no garantizado sobre la nieve), `GpsDevice` (bueno / malo / subida), `GearPreview`, `VirtualKeyboard`, `PilotCreation`, `TitleScreen` (columna), `MainMenu.Dialogs`, `ShopWindow` (≈ 20 `Color.white`), `PlayHud.Messages` / `.Vol` / `.Marche` (fondos de burbujas, pistas), `MissionHud.Todo` (dos grises «por hacer» distintos).
- Tamaños de fuente literales (16, 17, 15, 24, 20…) en `GpsDevice`, `VirtualKeyboard`, `PlayHud*`, `MissionHud`, `ApproachPanel` → `UiTheme.Size`; márgenes y separaciones literales fuera de la cuadrícula (gap 3, 4, 5, 6; márgenes 10, 14, 18, 36) → `Space`.
- Inventario completo (archivo:línea): informe del subagente del 2026-12-15, resumido en `docs/CHANGELOG.md`.

## 8. Para el bloque 2 (logo)

- **Fondo oscuro**: Noche `#05080B` (o degradado Abismo → Noche); silueta del piloto y arnés en **Bruma** `#C7D6E0` o Blanco;
  vela (30 %) en **Cresta** `#33404A` / Pizarra `#8CA1AB`; **un detalle oro** `#FFDB73` (10 %: ribete de la vela, visera);
  nombre «Ch'Mickair» en **Sora Bold** blanco; eslogan «SABÍA QUE VOLARÍA» en **Sora Regular**, versales espaciadas, Bruma.
- **Fondo claro**: Nieve `#F2F4F5`; silueta Tinta `#121412`, vela Cresta, detalle **Oro sobre claro** `#7A5A0E` (o Oro profundo `#E6B842` en plano ≥ 3:1 solo para una forma, nunca un texto), eslogan Tinta suave `#46525C`.
- **Monocromo**: Tinta sobre Nieve / Blanco sobre Noche. **Acento invertido**: fondo Teal profundo `#0B6E64`, silueta Blanco, detalle Oro.
- Teal `#2BB8A8`: reservado a la acción; no en el logo (salvo la variante «acento invertido», sobre Teal profundo).
- Una sola fuente: leer los hex en `BrandPalette.cs` (el script de la lámina muestra cómo); la fuente: `unity/ChMickair/Assets/Fonts/Sora/`.
