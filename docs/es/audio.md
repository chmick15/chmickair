# Audio: variómetro, viento, pasos (elección y fuentes)

> Versión española de [docs/recherche/audio.md](../recherche/audio.md). En caso de diferencia, prevalece la versión francesa.

Objeto: justificar las frecuencias, las cadencias y los umbrales del sonido. Todo el sonido es **procedural** (ningún archivo de audio externo, ver `docs/CREDITS.md`). El código: `Sim/Audio/` (ley pura, probada por `sim-tests/VarioAudioTests.cs`), `Game/Audio/` (restitución en Unity: `GameAudio`, `ProceduralTone`, `Synth`, `SoundBank`).

## 1. Lo que hacen los variómetros reales (referencias)

| Punto | Lo que dicen los manuales | Fuente |
|---|---|---|
| Umbral del pitido | ajustable de 0 a 0,2 m/s (de 0 a 20 cm/s en el 6015; de 0 a 40 ft/min en el 5020) | Flytec 6015 GPS; Flytec 5020 |
| Altura base | de 600 a 1 400 Hz según el ajuste | Flytec 6015 GPS |
| Altura con la subida | crece aproximadamente de forma lineal con la velocidad de subida | Flytec 6000; Flytec 6005 (variómetro acústico) |
| Pendiente de altura | ajuste « Audio Pitch » de 3 a 11 m/s; con el ajuste 5, la cadencia máxima se alcanza a 5 m/s | Flytec 6000 |
| Cadencia | « pitch modification » (1 débil a 5 fuerte) acorta el intervalo por m/s de subida | Flytec 6015 GPS |
| Tono de caída | un sonido continuo grave señala el descenso | práctica habitual; pliego de condiciones (cliente) |

Fuentes (manuales públicos, consultados el 16/11/2026):
- Flytec 6000: http://download.naviter.com/flytec/archive/Flytec6000_EN_28-04-10.pdf
- Flytec 6005, variómetro acústico: https://www.manualslib.com/manual/731562/Flytec-6005.html?page=13
- Flytec 6015 GPS: https://downloads.naviter.com/flytec/archive/Flytec6015_EN_29-06-2011.pdf
- Flytec 5020 GPS: https://manualzz.com/doc/60440648/flytec-5020-user-manual

Los manuales no dan una fórmula única de « intervalo en función de la subida »: la cadencia elegida es una decisión documentada más abajo, no una copia. La información anterior procede de resúmenes de investigación de los manuales, no de una lectura página por página: hay que verificarla en los PDF antes de citar una página.

## 2. Ley elegida (`Sim/Audio/VarioLaw.cs`)

| Parámetro | Valor | Motivo |
|---|---|---|
| Suavizado de la velocidad vertical | 0,4 s (filtro de primer orden, exacto cualquiera que sea el paso) | petición del cliente (0,3 a 0,5 s); el filtro no depende de la cadencia de imágenes |
| Inicio de los pitidos | ≥ +0,15 m/s | dentro del rango de los manuales (0,1 a 0,2) |
| Fin de los pitidos | < +0,10 m/s (histéresis) | evita el ir y venir alrededor del umbral |
| Altura | 700 Hz + 120 Hz por m/s, limitada a ≈ 1 500 Hz (6,67 m/s) | base dentro del rango 600–1 400 Hz; 1 300 Hz a 5 m/s |
| Intervalo entre inicios de pitido | 1,0 s − 0,14 s por m/s, mínimo 0,22 s | más junto con la subida; meseta a subida fuerte |
| Duración de un pitido | 0,20 s − 0,02 s por m/s, mínimo 0,08 s | duración y silencio disminuyen juntos |
| Tono de caída | umbral −2,5 m/s (ajustable de −4 a −1,5), histéresis 0,2 m/s | petición del cliente (−2,5 m/s) |
| Altura de la caída | 360 Hz en el umbral, −20 Hz por m/s de caída adicional, limitada a 300–380 Hz | petición del cliente (300–400 Hz, grave) |

Valores de control (banco, señal medida en los .wav, 44,1 kHz):

| Perfil | Pitidos en 10 s | Intervalo | Altura medida | Observación |
|---|---|---|---|---|
| subida +1 m/s | 11 | 0,87 s | 817 Hz | ley: 0,86 s, 820 Hz |
| subida +3 m/s | 17 | 0,58 s | 1 059 Hz | ley: 0,58 s, 1 060 Hz; duración 0,17 s medida (0,14 s de ley + fundidos de 8 y 15 ms, ventanas de 10 ms) |
| descenso −3 m/s | 0 | — | 350 Hz continuo | ley: 350 Hz; tono sin interrupción |

## 3. Viento, pasos, hinchado

- **Viento relativo** (`WindLaw`): volumen según la velocidad del aire (silencio a 2 m/s, fuerza plena a 16 m/s, +0,6 si la vela se repliega); brillo (corte del paso bajo de 350 a 3 500 Hz) y altura que suben con la velocidad; aleteo de la tela (modulación de volumen de 0 a 40 % por encima de 9 m/s, dos batidos a 4,7 y 7,3 Hz, no periódicos). Estos valores son elecciones de ajuste, no medidas; hay que escucharlos en juego antes de fijarlos.
- **Soplo ambiental**: viento libre de la meteorología (`Weather.FreeWind`) y altitud (900 a 2 200 m).
- **Pasos**: hierba (sordo), grava y sendero (crujido), nieve (apagado), **roca** (pendiente local por encima de 30°, chasquido seco y un pequeño tac a 1 100 Hz).
- **Espacialización**: viento, hinchado y chasquidos sobre el piloto o la vela (3.ª persona, distancia de 20 m a 400 m, logarítmica); en 1.ª persona, el viento llega al oído con una ganancia de +25 % y una presencia mayor.

## 4. Ajustes (GameSettings, PlayerPrefs)

- Volumen general (`cm.master`, 100 % por defecto): `AudioListener.volume`.
- Variómetro (`cm.vario`, 80 % por defecto): grupo « Vario ». Umbral del tono de caída (`cm.sinkalarm`, −2,5 m/s): ajustable en código y guardado; todavía no hay cursor en el menú.
- Ambiente (`cm.ambience`, 100 % = nivel original): grupo « Ambiente ».
- Menú Ajustes: cursores « Volumen general » y « Ambiente » (abajo a la derecha).
- Silencio durante los menús y las pausas (`Clock.Paused`); la prueba del variómetro sigue audible.

## 5. Límites

- No hay prueba de oído en este lote: los niveles relativos y el aleteo son elecciones que hay que validar en juego.
- El pitido es un oscilador en tiempo real (`Tone`), no un clip: su duración sigue la ley exactamente.
- El umbral de caída todavía no tiene cursor en el menú (ajuste en código).
- La roca se basa en la pendiente medida por la simulación en ±1,5 m: una pendiente muy corta puede pasar desapercibida.
