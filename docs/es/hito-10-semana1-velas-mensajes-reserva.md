# Hito 10 (semana 1) — Velas, mensajes, balance de vuelo y reserva

> **Objetivo del hito.** La semana 1 corrige lo que más molestaba en vuelo. Cada vela tiene su propio tope de freno: sin Mayús no se entra en pérdida por accidente, y Mayús sigue siendo el gesto voluntario. Los parakites Nanard ya no tienen orejas mortales, y la tienda explica qué talla elegir según el peso. Los mensajes en pantalla tienen una zona por función, y la seguridad va siempre primero. El vuelo libre por fin da monedas, gracias a un balance tras el aterrizaje. La reserva se rehace, el piloto gestiona las caídas tumbado y el amerizaje, y cuatro correcciones (mapa, música, desafío Vuelo Rasante) cierran la semana.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: lo que cambia para el jugador o el piloto, y por qué.
> - 🛠️ **Práctica**: dónde verlo en el juego, y las teclas.
> - ✏️ **Ejercicio**: un pequeño ensayo en el juego, con el resultado esperado.
>
> Las cifras vienen de `docs/CHANGELOG.md` (entradas del 13 de diciembre de 2026), del cuaderno de ramificación de las velas, de la guía de las velas, de la carta de mensajes, de las recompensas de vuelo libre y de los retornos de vuelo del 10 de diciembre. Cuando un punto no está cerrado, se indica en la parte *Límites conocidos*.
>
> Las teclas se dan para la disposición AZERTY, con las etiquetas que muestra el juego.

**Requisito previo:** haber seguido [hito-09-v33-valle-y-controles.md](hito-09-v33-valle-y-controles.md). Las pruebas se lanzan con `dotnet` desde la raíz del repositorio.

**Mapa del repositorio (archivos tocados por la semana 1):**

```
Chmickair/
├── docs/
│   ├── CHANGELOG.md                                  entradas del 13 de diciembre
│   ├── fr/cahier-branchage-voiles.md                 tope de freno, orejas, pantalla de compra
│   ├── fr/guide-des-voiles.md                        § 9: salir de una pérdida en parakite
│   ├── fr/ui-messages-charte.md                      zonas y prioridad de los mensajes
│   ├── fr/recompenses-vol-libre.md                   balance de vuelo, tramos, tope
│   └── fr/retours-de-vol-2026-12-10.md               reserva, estados del piloto, lago, lecciones
├── sim-tests/
│   ├── WingHandlingTests.cs, MessageChartTests.cs    velas E1-E5, zonas de los mensajes
│   ├── FlightBilanTests.cs, RescueTests.cs           balance de vuelo, reserva
│   └── PilotStateTests.cs                            estados del piloto
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Flight/                           WingStall, WingAdvice, RescueChute, Paraglider
    ├── Scripts/Sim/Hud/MessageZones.cs               zonas y arbitraje de los mensajes
    ├── Scripts/Sim/Items/FlightBilan.cs              acumuladores y tramos
    └── Scripts/Game/                                 pantalla de compra, balance, mapa, música
```

---

## a. Velas: tope de freno, orejas y pantalla de compra

### 🧠 Explicación

**El problema.** El freno del teclado llegaba hasta el 60 % de recorrido para todas las velas. Una Nanard Volta solo aguanta 41 cm de freno antes de entrar en pérdida: la tecla bastaba para hacerla entrar en pérdida sin que el piloto lo quisiera. Las orejas planteaban un problema parecido: en los parakites, plegaban tanta envergadura que la vela entraba en pérdida del todo, con una caída de 9 a 12 m/s.

**La regla.** Sin Mayús, el freno del teclado se limita al **90 % del freno de pérdida de la vela que llevas**. Así, la pérdida ya no llega por error con la vela que tienes. Mayús da el recorrido completo: la pérdida voluntaria sigue siendo posible. El tope sigue a la vela y a su talla, y se aplica también a los pilotos remotos y a las IA.

**Un solo lado.** Mantener un solo freno entra en pérdida mucho antes que los dos juntos en 44 fichas de 72. Un Piej Cross 5 en talla S entra en pérdida con un solo freno a 23 cm, frente a 64 cm con los dos. Por eso una tecla sola tiene su propio tope, más bajo.

**Las orejas.** En las seis Nanard y en Pivot y Vortex 3, la envergadura plegada se ha reducido. Las orejas solas y las orejas con acelerador ya no provocan pérdida. La caída queda entre 2,2 y 3,5 m/s en los parakites, y ronda los 2,6 m/s en las velas estándar, como antes.

**La pantalla de compra.** La tienda indica la talla que corresponde según el **peso total en vuelo (PTV)**:
- ✅ dentro del margen de PTV;
- ⚠️ en el límite del margen (a 5 kg);
- ❌ fuera del margen.

La ficha muestra la polar medida de la talla elegida (trimado, acelerado, finura, caída mínima), el freno de pérdida en centímetros y en porcentaje, el tope del teclado, tres líneas de carácter, el efecto de la talla frente a la talla M, y las advertencias permanentes. Comprar fuera del PTV sigue siendo posible, con una advertencia fuerte: hay que pulsar dos veces.

**Lo que no está hecho.** La sugerencia por uso y el desbloqueo por palmarés todavía no están conectados.

### 🛠️ Práctica

- **Frenos**: Q y D (o ← y →) para los frenos izquierdo y derecho. Mantener Q sin Mayús se detiene en el tope. Mayús mantenido con Q da el recorrido completo.
- **Ver la ficha**: abrir la tienda, elegir una vela y después la talla S, M o L. El estado PTV aparece junto a cada talla.
- **Compra fuera del PTV**: la compra pide una segunda pulsación tras la advertencia fuerte.

### ✏️ Ejercicio

En vuelo libre, a más de 150 m del suelo, equipa una Nanard Volta (talla M) y mantén Q **sin** Mayús durante 10 s.
- **Resultado esperado**: la vela no entra en pérdida y no aparece ningún mensaje de pérdida. El freno se queda muy por debajo de los 41 cm de la pérdida.
- Repite manteniendo Mayús con Q: la vela entra en pérdida y aparece el mensaje de pérdida.

---

## b. Parakites Nanard: salir de una pérdida

### 🧠 Explicación

Una Nanard tiene un recorrido de freno corto, de 40 a 56 cm según el modelo y la talla. Entra en pérdida pronto y rápido. Una vez en pérdida, se hunde a 3 o 5 m/s. Su perfil grueso la hace volver a volar en cuanto se suelta: morro hacia abajo (picado de 18 a 22°), recupera velocidad en menos de un segundo, y después sube por encima del piloto (rebote).

Antes de la corrección, las seis Nanard se quedaban en pérdida paracaidista estable, a más de 9 m/s, incluso tras 30 s. La causa: la fuerte resistencia de perfil la retenía. Un ligero desplazamiento de la fuerza de pérdida hacia delante (0,10 rad) le permite ahora recuperarse. La recuperación tarda unos 1 s en talla M, y la vela vuela con normalidad 15 s después.

### 🛠️ Práctica

1. **Soltar**: suelta Mayús y los dos frenos, de forma franca y a la vez. No los sueltes a medias.
2. **Dejar caer el morro**: la vela cae hacia delante. No frenes durante el picado, o volvería a entrar en pérdida.
3. **Amortiguar el rebote**: cuando la vela sube por encima de ti, frena un segundo al 30 % aproximadamente, y después suelta.

El detalle, con las cifras, está en `docs/es/guia-de-las-velas.md` § 8.

### ✏️ Ejercicio

Con una Nanard Sprint en talla M, a más de 150 m del suelo, haz que entre en pérdida (Mayús y los dos frenos), cuenta hasta dos y suelta todo.
- **Resultado esperado**: el morro cae, la vela sube y recupera el vuelo normal en unos 1 s, sin segunda pérdida. Anota también la altura perdida: debe ser poca.

---

## c. Mensajes en pantalla: una zona por función

### 🧠 Explicación

**El defecto.** Al plegar la vela, cuatro textos se disputaban la misma esquina: el progreso, la indicación de la vela en el suelo, la ayuda superior y las pastillas. Resultado en pantalla: «Pliegue de la Espacio mant», dos textos encima uno de otro y cortados. Prueba: `docs/fr/preuves/2026-12-09-ui-message-pliage-brut-centre.jpg`.

**La regla.** Cada mensaje tiene su zona, y hay una sola zona por función:
- la **seguridad** (cierre, pérdida, reserva abierta, orejas, caída rápida) va arriba y tiene prioridad sobre todo;
- los **eventos de vuelo** (aterrizaje, árbol, impacto, lección) tienen su zona arriba al centro;
- el **progreso** (desplegar, plegar, recoger) va solo abajo al centro;
- el **recogido** y el **consejo del monitor** tienen zona propia, y el consejo espera mientras hay un progreso.

Ningún texto se corta: ya no hay «…», y un mensaje largo agranda su marco en lugar de cortarse. Los textos están en las tres lenguas.

### 🛠️ Práctica

- **Plegar**: en el suelo, mantén Espacio. Aparece una sola línea de progreso abajo al centro. La tecla «Espacio mantenido: más rápido» va sola en la fila inferior, encima de los frenos.
- **Ayuda superior**: ya no repite desplegar y plegar.
- **Prioridad**: una alerta de seguridad (cierre, pérdida) sustituye a la ayuda y al consejo, nunca al revés.

### ✏️ Ejercicio

En el suelo, pliega la vela manteniendo Espacio.
- **Resultado esperado**: una sola línea de progreso abajo al centro, ninguna ayuda arriba y ningún texto superpuesto.
- Cuando el progreso se detenga, no debe quedar ningún otro texto arriba ni en el centro de la pantalla.

---

## d. Balance de vuelo libre: monedas por volar

### 🧠 Explicación

Antes, un vuelo libre no daba nada. Ahora, tras el aterrizaje, el amerizaje o la caída, aparece un **balance** que indica lo que ha dado el vuelo. Las medidas se toman durante el vuelo, paso a paso de simulación, y son deterministas. El balance sustituye a los antiguos pagos en vuelo (1 moneda por cada 5 km, 1 por cada 150 m de ganancia), que pagaban dos veces lo mismo. La recompensa por aterrizaje preciso (5 monedas, una vez por terreno) se mantiene.

El tope de 30 monedas por vuelo evita dar vueltas en bucle para ganar.

### 🛠️ Práctica

El balance aparece en el centro de la pantalla, tras el aterrizaje. Para cerrarlo, pulsa **Intro**, **Esc**, **B** o haz clic en «Continuar». Se cierra también al despegar de nuevo.

| Medida | Tramos | Monedas por tramo (1 / 2 / 3) |
|---|---|---|
| Altitud ganada | 250 / 750 / 1 500 m | 2 / 5 / 10 |
| Duración del vuelo | 5 / 15 / 30 min | 2 / 5 / 10 |
| Tiempo rozando el relieve (a menos de 15 m del suelo) | 30 s / 2 min / 5 min | 2 / 5 / 10 |
| Distancia recorrida | 2 / 5 / 10 km | 2 / 5 / 10 |
| Térmicas aprovechadas | 3 o más | +5 |

- Cada tramo solo se paga una vez por vuelo. Un vuelo excepcional puede acumular varios.
- **Tope: 30 monedas por vuelo.**
- **Caída**: solo pagan los tramos de altitud y de relieve. El balance lo indica.
- **Sin balance** por debajo de 30 s de vuelo, ni durante una lección, una misión o una competición.
- Aparece una insignia «¡Récord!» cuando una medida supera la mejor marca.

### ✏️ Ejercicio

Haz un vuelo libre de 6 minutos, sin relieve que rozar, con una ganancia total de 300 m, y aterriza.
- **Resultado esperado**: aparecen el tramo de 250 m (+2 monedas) y el tramo de 5 min (+2 monedas), es decir, **+4 monedas**. No se alcanza ningún otro tramo. Cierra el balance con Intro.

---

## e. Reserva, estados del piloto, lago y altura de las lecciones

### 🧠 Explicación

**La reserva.** El paracaídas de reserva se rehace para ser realista: la cúpula sale de la bolsa, la vela principal se desinfla y cae detrás del piloto, y luego el piloto se endereza y oscila un poco antes de estabilizarse. El control direccional es limitado. Si se relanza el vuelo mientras la reserva está abierta, esta se reinicia, y el recogido se rechaza con una explicación.

**Los estados del piloto.** Una caída lleva a una secuencia lógica: tumbado (al menos 2,5 s), se levanta, de pie, listo para inflar. No se puede inflar ni desplegar la vela mientras el piloto no esté de pie. Una vela posada en el agua devuelve al piloto a la orilla seca más cercana, 3 s después. El nado queda pospuesto.

**Las lecciones.** Una lección solo valida un paso si el piloto está suficientemente alto. Alturas mínimas: cierres provocados 100 m, figuras 70 m, orejas 80 m, reserva 30 m. Por debajo, el paso no se activa ni se valida, y el HUD indica «Sube primero…».

**El piloto.** El personaje se llama ahora **Jimena Julez** (antes Nell Varga); se ha quitado la edad de la ficha. Las partidas guardadas antiguas siguen siendo reconocidas.

### 🛠️ Práctica

- **Lanzar la reserva**: mantén **R**. El mensaje «Reserva lanzada» aparece desde el inicio de la pulsación. Suelta R tras el lanzamiento.
- **Estado**: «RESERVA LANZADA» y luego «APERTURA».
- **Recoger**: en el suelo, con una reserva posada. El mensaje explica si el recogido se rechaza.
- **Tumbado**: no se puede hacer nada durante al menos 2,5 s; después el piloto se levanta solo.
- **Lección**: si el HUD muestra «Sube primero…», sube hasta la altura indicada en la ficha («Altura requerida»).

### ✏️ Ejercicio

En vuelo, a más de 150 m del suelo, mantén R durante 1 s y suelta.
- **Resultado esperado**: aparece el mensaje «Reserva lanzada», la cúpula sale de la bolsa y luego aparece «APERTURA». La vela principal se desinfla en 2 a 3 s, y el piloto se endereza en 1 a 2 s.

---

## f. Correcciones: mapa, música y desafío Vuelo Rasante

### 🧠 Explicación

- **El mapa no seguía al piloto** en modo parapente, porque leía la posición del caminante, congelada durante el vuelo. El mapa y el minimapa siguen ahora al piloto, bajo la vela o a pie.
- **El volumen de la música** no funcionaba: una música apagada y luego encendida se quedaba muda. El control «Volumen de la música» actúa ahora también sobre la música de los Ajustes.
- **La doble música**: en los Ajustes (donde se cambia el idioma), la música ambiente ya no suena encima. El cambio de idioma no crea ningún segundo reproductor.
- **El desafío Vuelo Rasante** (nivel de speedfly 1) era imposible de completar. Ahora está probado que es factible: despegue a pie en unos 7 s, luego 200 m entre 3 y 30 m del suelo, y el nivel se supera en unos 65 s.

### 🛠️ Práctica

- **Mapa**: abre el mapa con M en vuelo. El punto «Tú» y las distancias se actualizan.
- **Volumen**: Ajustes, control «Volumen de la música».
- **Desafío**: menú de misiones, nivel de speedfly 1 (Vuelo Rasante), despegue a pie en el pasillo del speedfly.

### ✏️ Ejercicio

En vuelo, abre el mapa con M y haz un giro de 180°.
- **Resultado esperado**: el punto «Tú» gira con el piloto, y la distancia mostrada cambia.

---

## Pruebas del cliente

Cinco pruebas cortas, en este orden si es posible:

1. **Plegado con un solo mensaje.** En el suelo, pliega la vela manteniendo Espacio. *Debe ver*: una sola línea de progreso abajo al centro, ninguna ayuda arriba, ningún texto superpuesto ni cortado.
2. **Tienda con una vela fuera del PTV.** Abre la ficha de una vela cuyo PTV no coincide con el tuyo. *Debe ver*: el estado ❌ fuera del margen y una advertencia fuerte. La compra es posible tras una segunda pulsación, y nunca queda bloqueada.
3. **Balance tras un vuelo libre.** Haz un vuelo libre de más de 5 minutos, con más de 250 m de ganancia, y aterriza. *Debe ver*: el panel central con los tramos alcanzados y las monedas ganadas, que se cierra con Intro.
4. **Lanzar la reserva (R mantenido).** En vuelo, a más de 150 m, mantén R. *Debe ver*: «RESERVA LANZADA» y luego «APERTURA», la cúpula que sale, la vela principal que se desinfla. Ningún texto cortado.
5. **Nanard en pérdida y luego soltada.** Pon en pérdida una Nanard Mini (Mayús y los dos frenos), cuenta hasta dos y suelta todo. *Debe ver*: el morro que cae, la recuperación, un vuelo normal en menos de 5 s, sin segunda pérdida.

---

## Límites conocidos

- **Guía y visualizador (M4) todavía no actualizados.** El visualizador aplica aún el tope antiguo del 60 %, y la guía de las velas no describe todavía el tope por familia.
- **Pantalla de compra**: la sugerencia por uso y el desbloqueo por palmarés no están hechos. Las comprobaciones en pantalla (texto, tallas, 3 idiomas) quedan por hacer.
- **Parakites**: el objetivo de 4 a 6 m/s para las orejas no es sostenible de forma robusta. La caída conservada es de 2,2 a 3,5 m/s.
- **Reserva**: la reserva según el peso (`rescue_lite`) y el sonido del lanzamiento quedan pospuestos.
- **Móvil del piloto**: Fotos, Diario de vuelo y Opciones siguen por conectar.
- **Balance**: las térmicas se miden con el variómetro, sin vínculo todavía con la meteorología.
- **Lago**: el nado queda pospuesto; el piloto vuelve a la orilla.
- **Multijugador**: el tope de freno ya sigue la vela de los pilotos remotos (`pg.Spec`), pero la verificación escrita queda por hacer.
