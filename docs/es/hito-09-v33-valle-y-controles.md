# Hito 9 (versión v33) — Valle y controles: speedfly, desafíos, cumbres, lanzadera, personajes, teclado, interfaz

> Versión española de [jalon-09-v33-vallee-et-commandes.md](../fr/jalon-09-v33-vallee-et-commandes.md). En caso de diferencia, prevalece la versión francesa.

> **Objetivo del hito.** La versión v33 hace el valle más coherente y los controles más completos. El pasillo del speedfly deja el llano por una pendiente real y empinada, y la Cometa se convierte en una vela de speed. Los desafíos se revisan uno a uno: un sobrevuelo se hace a 30 m por encima de la cumbre, y el hike & fly de Chusín termina en una baliza real. Las tres cumbres se unen por aparcamientos al final de la carretera, telesillas y un refugio. La lanzadera se ve desde su llamada hasta su llegada, y el bus mágico se conduce. El casco integral NPB se rehace, los personajes ganan una marca de misión y los controles se amplían: F e Y separados, mirada con el teclado, foto con el mando, rueda para los frenos, el acelerador y el zoom, teclado en pantalla para el mando. La interfaz se alinea en una rejilla de 8 px. Quedan puntos abiertos, entre ellos la espiral y el margen del nivel 4 del speedfly.

> **Cómo leer este curso.** Cada noción se divide en tres bloques:
> - 🧠 **Explicación**: qué cambia para el jugador o el piloto, y por qué.
> - 🛠️ **Práctica**: dónde verlo en el juego, las teclas de teclado y de mando, y los comandos que lanzar.
> - ✏️ **Ejercicio**: una pequeña cosa que hacer en el juego o en el código, con un resultado verificable.
>
> Las cifras proceden de `docs/CHANGELOG.md` (entradas v33), de los análisis `docs/fr/audit-defis-v33.md` y `docs/fr/audit-pnj-commandes-v33.md` (solo en francés), y del curso de los stages (`docs/es/cursos-siv-speedfly-soaring.md`). Cuando un punto no está decidido, se indica en la parte *Límites conocidos*.
>
> Las teclas se dan para la disposición AZERTY, con las etiquetas que muestra el juego. Para el mando, los nombres Select, Start, LB, RB, LT, RT y RS designan los botones tal como los muestra el juego.

**Requisitos:** haber seguido [hito-08-v32-acabados.md](hito-08-v32-acabados.md). Las pruebas se lanzan con `dotnet` desde la raíz del repositorio.

**Mapa del repositorio (archivos tocados por la v33):**

```
Chmickair/
├── docs/
│   ├── CHANGELOG.md                                 entradas v33
│   ├── fr/audit-defis-v33.md                        viabilidad de los desafíos, cumbres, refugio
│   ├── fr/audit-pnj-commandes-v33.md                personajes y controles (sección 6)
│   └── es/cursos-siv-speedfly-soaring.md            pasillo del speedfly, Cometa
├── sim-tests/
│   ├── V33SpeedflyCorridorTests.cs                  pasillo y piloto guionizado del speedfly
│   ├── V33CommandesTests.cs, V33K2KeyboardTests.cs  dosificación, mirada, teclado en pantalla
│   └── UiGridTests.cs                               rejilla de 8 px
├── sim-tests-missions/
│   ├── V33DefisTests.cs, V33SommetsTests.cs         desafíos, cumbres, curso largo
├── sim-tests-world/
│   ├── V33RefugeTests.cs                            telesillas y refugio
│   ├── V33NpcTests.cs                               personajes y fusiones
│   ├── V33SommetsWorldTests.cs                      aparcamientos en la lanzadera
│   ├── ShuttleBusTests.cs, MagicBusTests.cs         lanzadera y bus mágico
│   └── MagicBusFootprintTests.cs                    huella del bus
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/                                 lógica pura (desafíos, telesillas, entrada, rejilla)
    └── Scripts/Game/                                lanzadera, casco, personajes, teclado en pantalla
```

---

## a. Pasillo del speedfly y Cometa como vela de speed real

### 🧠 Explicación

**El problema.** El pasillo del speedfly estaba sobre un llano: 12° de pendiente media, 22,4° en el despegue, y de 5 a 10° más allá de 500 m. El bosque bloqueaba la línea entre 75 y 500 m. El stage, por tanto, no se parecía a una pendiente empinada.

**La decisión.** En lugar de modificar el terreno, el pasillo se traslada a una pendiente empinada que ya existe. Un estudio de toda la región retuvo tres candidatos:
- **Brise**, elegido: 27,1° en 1 075 m, 551 m de desnivel, pradera, aterrizaje a 5 o 7°, cerca del caserío y de la parada de lanzadera de la Brise;
- Venturi: 27,5°, pero con un bosque denso que cortar (unos 2 500 árboles);
- Cross: 29°, pero aterrizaje a 13° y lejos de todo.

**El nuevo lugar.** El **Pasillo del Speedfly** está a 2 012 m, con un área de despegue a 27°. Un sendero de acceso de 2,7 km (desnivel de 521 m) lo une al despegue de la Brise. El antiguo lugar pasa a llamarse **Balcón de los Prados**: Chus, su desafío de precisión, la carrera de los Prados, el guante de Gaspard y las piezas se quedan ahí. El slalom no cambia: balizas a 260, 520 y 780 m, ±90 m. El aterrizaje está a 1 075 m, en la pradera.

**El pasillo despejado.** Una franja sin árboles de ±60 m va de −40 a 1 135 m. Cada baliza tiene un claro, y el aterrizaje tiene uno de 40 m. Solo se quita el bosque: el relieve y los edificios no se mueven.

**La Cometa 1 se convierte en vela de speed.** Se recalibra para comportarse como una vela de speed, y no como una vela de escuela:

| Dato | Antes | Después |
|---|---|---|
| Superficie | 12,7 m² | 11,5 m² |
| Pendiente de sustentación (ClSlope) | 3,3 | 3,0 |
| Resistencia base (Cd0) | 0,020 | 0,050 |
| Calaje | 0,02 rad | −0,03 rad |
| Recorrido del acelerador | 14 cm | 18 cm |
| Velocidad de trim | 49,3 km/h | 54,2 km/h |
| Velocidad acelerada | 68,3 km/h | 73,1 km/h |
| Finura | 6,28 | 4,43 |
| Caída mínima | 1,93 m/s | 2,7 m/s |

El freno corto (0,45) no cambia. Un giro mantenido al 30 % de freno dura 18,5 s, con 3,8 m/s de caída. Las orejas solas ya no producen un descenso paracaidista. Las orejas con el acelerador dan una finura de 2,0.

**El piloto guionizado de descenso.** Con la antigua Cometa se posaba a 69 m del punto, con 100 m de altura media. Con la Cometa recalibrada y una final rehecha (cara al punto, orejas + acelerador por encima de 8 m, enderezada a 3 m), vuela a **41 m** de altura media en la parte empinada (mínimo 16 m) y se posa de pie a **9 m del punto previsto**. El slalom se sigue cumpliendo.

**El nivel 4 se alcanza, con poco margen.** El objetivo del aterrizaje está a 30 m. Desde la salida normal, el piloto se posa a 9 m; desde otras cuatro salidas (desplazadas, más altas, otras meteos), a 19, 20, 21 y 28 m. La toma de terreno en S en la final se probó y se descartó: con las orejas, hace que la vela entre en espiral cerca del suelo.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V33SpeedflyCorridorTests"
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~WingCatalogTests"
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V25WingsTests"
```

El primer filtro debe pasar entero: franja sin árboles, espacio libre hasta el aterrizaje, claros, pendiente real, acceso, slalom y descenso.

En el juego, abre el stage de speedfly en la escuela y elige el nivel 4. Despega del **Pasillo del Speedfly** (acceso por el sendero desde el despegue de la Brise) y sigue la guía hacia el punto previsto, a 1 075 m aguas abajo.

| Acción | Teclado (AZERTY) | Mando |
|---|---|---|
| Acelerador | Z o flecha arriba | RB |
| Frenos asimétricos | Q (izquierda), D (derecha) | LT (izquierda), RT (derecha) |
| Freno simétrico | S | LT + RT |
| Orejas (mantenidas) | B | LB |
| Silla | A (izquierda), E (derecha) | palanca izquierda, izquierda y derecha |
| Plegar la vela | Espacio | X |

En el nivel 4, el acelerador se mantiene en vuelo, a 12 m del suelo como mínimo, antes del aterrizaje.

### ✏️ Ejercicio

Lanza el filtro `V33SpeedflyCorridorTests` y cuenta las pruebas superadas: todas deben pasar. Después, en el juego, abre el nivel 4 del speedfly y baja hasta el aterrizaje. Anota la distancia entre tu aterrizaje y el punto previsto. Si te posas a menos de 30 m, superas el nivel; si no, vuelve a intentarlo saliendo antes de tus virajes, cara al punto.

---

## b. Viabilidad de los desafíos: sobrevuelos, Chusín, Odile, campana, curso largo

### 🧠 Explicación

El análisis de viabilidad (lote V33-DEFIS) revisó cada desafío según tres criterios:
- **la marcha**: estimación de Naismith, igual que la que ve el jugador (× 1,3 para un sendero);
- **el vuelo**: una ascendencia está disponible si el viento vertical supera la caída de la vela de escuela (1,15 m/s) dentro del radio y a la altura pedidos, hora a hora de 10 h a 17 h; el umbral retenido es un tercio de los instantes;
- **la finura**: la finura necesaria para un recorrido, comparada con la de cada vela.

**Sobrevuelos de Elena y Sylvain.** La altura mínima por encima de la cumbre pasa de 60 m a **30 m**. El radio de 150 m no era el límite: lo era la altura. En el Mont Venturi, en día de cross, la ascendencia llegaba a 60 m por encima de la cumbre solo el 2 % de los instantes: Sylvain era, por tanto, inviable en un día típico. A 30 m, está presente el 75 % de los instantes desde el mediodía. El sobrevuelo de Elena, en el Pic du Cumulus, pasa de «ajustado» a «viable». Los valles sin viento (valley_breeze) no tienen ascendencia en la cumbre: son días que conviene evitar. El texto de Sylvain dice ahora «sal hacia el mediodía o después».

**Hike & fly de Chusín.** La baliza de llegada, en el aterrizaje del Soaring, tenía 400 m de radio: contenía ya el despegue, a 315 m. El desafío se validaba en el primer paso en vuelo. La baliza pasa a 60 m. El vuelo sigue siendo corto (unos 255 m); una llegada más lejos, en el aterrizaje de Saint-Aile, queda para más adelante.

**Élias y Adan.** Élias aguanta diez minutos en vuelo: la ascendencia a 300 m del suelo está presente el 88 % de los instantes, a partir de las 11 h. Adan, con su ida y vuelta de 6,6 km, necesita una finura de 5,4: la vela cross (9,4) tiene un margen del 42 %.

**Curso largo.** La llegada pasa del pueblo de Saint-Aile al aterrizaje de Saint-Aile: 11,0 km en lugar de 11,9 km. La finura necesaria pasa de 8,8 a 8,1 (salida desde el despegue) y de 7,0 a 6,4 (salida real en el aire). Prado (8,9) pasa sin ascendencia, con un margen del 9 %. Randa (8,0) pasa con térmicas. Cross (9,4) pasa sin ascendencia, con un margen del 16 %. Tres IA con Prado terminan en 15 minutos, con un límite de 50.

**Cadena de Nieves y Odile.** Odile está en el aterrizaje de los Prados, a 68 m. La cadena Nieves → Odile → Nieves dura 84 minutos, frente a 2 h 30 antes.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V33DefisTests"
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V33SommetsTests"
```

Las pruebas de los dos filtros deben pasar.

En el juego, con teclado o con mando, ve a ver a Elena (en el Cumulus) y a Sylvain (en el Venturi) y lee su petición: la altura pedida es de 30 m por encima de la cumbre. La pestaña **Desafíos › Misiones** muestra los desafíos en curso. Para el hike & fly de Chusín, la llegada es una baliza de 60 m en el aterrizaje del Soaring.

### ✏️ Ejercicio

Pide a Sylvain antes del mediodía, y luego después de las 13 h. Lee el consejo sobre la hora («hacia el mediodía o después») y comprueba que coincide con la ascendencia que observas en el Mont Venturi. Después, vuelve a leer su petición: la altura pedida debe ser de 30 m.

---

## c. Cumbres: aparcamientos, telesillas, refugio del Cumulus

### 🧠 Explicación

**Tres aparcamientos al final de la carretera.** Cada desafío de cumbre tiene ahora su salida al final de una carretera, en un terreno poco inclinado (losa de 12 × 7 m, desnivel inferior a 1,2 m). La parada de lanzadera se coloca sobre la losa.

| Cumbre | Aparcamiento | Altitud | Marcha | Objetivo |
|---|---|---|---|---|
| Dent de la Brise | Aparcamiento del Col de la Dent, al final de una pista nueva de 36 m | 2 160 m | **47 min** | ≤ 1 h 15: conseguido |
| Mont Venturi | Aparcamiento del Camino del Venturi, final del camino | 1 708 m | 4 h 20 | ≤ 1 h 30: no conseguido |
| Pic du Cumulus | Aparcamiento de la Travesía del Cumulus, final del alpage | 2 050 m | 4 h 23 | ≤ 2 h: no conseguido |

Ninguna carretera sube por encima de 2 000 m en la zona de las dos últimas cumbres. Se rechazaron dos aparcamientos más altos, porque están en senderos de cresta, sin carretera. Para el Venturi y el Cumulus, la subida desde la carretera es demasiado larga a pie: por eso existen las telesillas.

**Dos telesillas.** El Venturi y el Cumulus están a 16 km uno de otro, así que hay dos líneas:

| Telesilla | Estación inferior | Estación superior | Marcha de la superior a la cumbre |
|---|---|---|---|
| Venturi (4 plazas) | 1 705 m, a 40 m del aparcamiento | 2 476 m, en la cresta | **74 min** (objetivo ≤ 1 h 30: conseguido) |
| Cumulus (2 plazas) | 2 058 m, a 55 m del aparcamiento | 2 660 m | **105 min** (objetivo entre 45 min y 2 h: conseguido) |

Las dos líneas suben a 2,3 m/s, y la subida dura unos 15 o 16 minutos. Cada viaje cuesta 3 piezas. Las telesillas están abiertas de 8 h a 17 h 30. Fuera de horario o sin piezas, la estación lo indica. El teleférico sigue con tarifa fija y siempre abierto. La estación superior del Cumulus no está a 2 400 m, como sugería el pliego: a 2 400 m, la marcha sería de 2 h 17, por encima del objetivo. Por eso la superior se ha subido a 2 660 m (decisión ADR-038).

**El refugio del Cumulus.** Está a 2 689 m, a 117 m de la estación superior del Cumulus. Es un lugar secreto: se descubre al acercarse, y después en «Ir a…» y en el mapa. Tiene terraza, un piso de madera, un tejado de pizarra y un guarda, Aurèle.
- **Noche** (6 piezas, de 17 h a 21 h): la energía se llena, son las 7 h a la mañana siguiente, y la partida se guarda. El refugio pasa a ser el punto de reanudación cercano.
- **Desayuno** (3 piezas, de 7 h a 11 h, una vez por mañana): +35 % de energía, con un máximo del 100 %.
- **Rechazos**: piezas insuficientes, fuera de horario, desayuno ya tomado. En estos casos no se cobra nada y no cambia nada.

Desde el refugio hasta la cumbre del Cumulus, la marcha dura 98 minutos. Los consejos de las dos cumbres mencionan ahora la telesilla, las duraciones y el refugio.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~V33RefugeTests"
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~V33SommetsWorldTests"
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V32ChallengeTests"
```

En el juego, acércate a la estación inferior del Venturi. La indicación de la estación muestra la tecla: **E** en teclado y **A** en mando, como en las paradas de lanzadera. Una vez sentado, **Intro** en teclado o el botón que aparece en pantalla en mando salta el trayecto. En el refugio, el diálogo del guarda ofrece la noche (6 piezas, desde las 17 h) o el desayuno (3 piezas, de 7 h a 11 h) según la hora, con **E** o **A**.

### ✏️ Ejercicio

Cuenta el precio de una subida al Venturi o al Cumulus: 3 piezas por viaje. Después, pasadas las 17 h 30, intenta subir: la estación debe rechazarte sin quitarte piezas.

---

## d. Lanzadera visible y bus mágico conducible

### 🧠 Explicación

**La llamada a la lanzadera.** Desde Granges, la lanzadera estaba a 3,2 km, y la espera duraba 6 min 26 a ritmo ×1 por defecto. La cámara seguía al jugador, que nunca veía la furgoneta. Ahora el tiempo pasa a ×4 como mínimo durante la espera, y en la aproximación la cámara sigue a la furgoneta.

**El muelle.** La furgoneta se aparca a 4,5 m antes del muelle, y no encima. Su puerta delantera se abre en 1,2 s, y el jugador sube 2,5 s reales después de abrirse, en lugar de subir de inmediato.

**El trayecto y la llegada.** El trayecto parte del aparcamiento de salida y termina en el aparcamiento de llegada. El jugador baja por la puerta delantera. El trayecto en sí (cámara, furgoneta, HUD) sigue siendo el de la v29. Se comprobó una llegada a Port-Thermique: 282 s de trayecto a ×4, furgoneta aparcada en la parada, estado «puedes subir». El HUD del trayecto, que se salía sobre la línea de la energía, muestra ahora la velocidad y «×4» en una sola línea.

**El bus mágico: colisión.** La caja se prueba en doce puntos: delante, en el centro y detrás; a la izquierda, en el centro y a la derecha. El punto central solo dejaba pasar un obstáculo justo delante. Un paso que, al girar, pondría la caja sobre un obstáculo se anula. Un paso mínimo en el contacto (menos de 2 mm) ya no bloquea el bus.

**El bus mágico: aparición y arranque.** El espacio debe estar libre para toda la caja, con 30 cm de margen. Antes, el bus podía aparecer pegado al refugio o a un árbol, y quedarse atascado. El bloqueo al arrancar en una pendiente tenía una causa precisa: a 4,5 km del centro del mapa, las coordenadas se guardan con un paso de unos 0,5 mm. Un paso de 0,15 mm se redondeaba a cero, se tomaba por un contacto, y la velocidad se ponía a cero. El umbral de contacto es ahora de 2 mm.

**Conducción comprobada.** Subir, acelerar por el sendero (31 km/h a los 6 s), girar a la derecha y a la izquierda, frenar hasta parar, subir una pendiente (4,7 m/s), dar marcha atrás, parar en la pendiente y bajar.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~ShuttleBusTests"
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~MagicBus"
```

En el juego, llama a la lanzadera desde Granges y observa cómo se acerca la furgoneta. En teclado, pulsa **E** en la parada; en mando, **A**. Durante la aproximación, la cámara sigue a la furgoneta. Cuando se abra la puerta, sube después de la pausa de 2,5 s.

Para el bus mágico, sube y baja con **K** en teclado, o con **Select + B** en mando. Conduce con **ZQSD** en teclado, o con la palanca izquierda en mando. Para probar una pendiente, sube una rampa y para dentro de ella.

### ✏️ Ejercicio

Desde Granges, llama a la lanzadera y anota la duración de la espera que aparece: debe ser mucho más corta que los 6 min 26 de la versión anterior a ×1, porque el tiempo pasa a ×4 como mínimo. Después, con el bus mágico, avanza hacia un obstáculo justo delante: el bus debe parar antes del contacto, sin quedarse atascado.

---

## e. Casco integral NPB Pass Pro rehecho

### 🧠 Explicación

**Una nueva geometría.** El casco integral es una pieza aparte, hija de la cabeza, de 3 778 triángulos (el presupuesto es de 4 000: no hacen falta niveles de detalle). Incluye:
- una carcasa lisa, baja y alargada, con cola trasera;
- una barbilla fina, proyectada, con arista central;
- una gran abertura de los ojos y una visera corta;
- un ribete negro en todos los bordes, y un acolchado interior oscuro;
- inserciones de ventilación: frente, parte superior, parte trasera, mejillas, y barbilla con barretas.

La carcasa es satinada y toma los colores del equipo del jugador. El antiguo integral, hecho de elipsoides con visera de espejo y botones de pivote, desaparece. El casco de cuenco y el casco abierto de Nell no cambian.

**El logotipo NPB.** Se leía al revés en un lado. Ahora se lee desde los dos lados.

**El ajuste.** En los personajes Hombre, Mujer y Nell, el casco no atraviesa ni la cara ni el pelo. La melena larga sale por debajo del borde trasero, a pie y en vuelo. Nell lleva el integral cuando lo tiene equipado (antes llevaba siempre el casco abierto), y su flequillo queda aplastado bajo la carcasa. Con el integral, las gafas de sol se colocan sobre la nariz.

**La forma.** Está inspirada, pero no se ha copiado nada: la sección «Créditos» se actualiza en consecuencia.

### 🛠️ Práctica

Abre la **tienda** y elige el casco NPB Pass Pro. En teclado, muévete con las flechas y **Intro**; en mando, con la palanca y **A**. Para girar la vista previa, usa el teclado numérico (8, 2, 4, 6) o Alt + flechas en teclado; en mando, la palanca derecha. Un vuelo muestra el casco de lejos: debe verse nítido, sin atravesar el pelo.

No hay una prueba automática dedicada. La comprobación se hizo con capturas y con el presupuesto de triángulos.

### ✏️ Ejercicio

En la vista previa, gira el casco y compara el logotipo NPB de los dos lados: debe leerse desde ambos. Después, equipa a Nell con el integral y comprueba que su flequillo pasa bajo la carcasa.

---

## f. Personajes: marca de misión, fusiones, Gaspard

### 🧠 Explicación

**La marca «misión por hacer».** Un rombo dorado aparece encima de los personajes que tienen una misión o un desafío que aceptar, o una entrega que hacer. Es visible hasta 150 m, y oculto más allá. También aparece en el mapa, como un anillo dorado alrededor del punto del personaje. La leyenda indica «Personaje (oro: misión por hacer)». La marca se actualiza cada 0,5 s.

**Las fusiones.** No se elimina ningún contenido, y las marcas de guardado se conservan.
- **Elena y Sylvain**: Sylvain se retira del valle. Su sobrevuelo del Venturi queda en manos de Elena, que tiene dos recibimientos según las fotos ya hechas.
- **Lucie y Bruno**: el alquiler de bastones pasa a Lucie (marca `poles_rent`). Bruno pasa a ser consejero de despegue: su texto trata del cobra (teclas P, E, A y D).
- **Ramón y Flavie**: Ramón da los consejos del lago y de los vientos del collado. Flavie pasa a ser socorrista del lago: la reserva es de 30 m como mínimo, y hay que recoger el equipo tras un aterrizaje.

**Gaspard.** La recompensa por el guante amarillo es un par de guantes de cuero, que se regalan y se encuentran en la tienda. Si el jugador ya los tiene, la recompensa es de 10 piezas.

**Las duraciones.** Odile está en el aterrizaje de los Prados, a 68 m. La campana de Marcel está a 800 m de la Cresta del Lago, en el sendero del Balcón oculto: 49 minutos de marcha desde la parada de lanzadera del caserío de la Cresta, frente a 7,4 h antes. El Balcón en sí no se mueve.

**Los diálogos.** Lucie, Marcel, Gaspard, Bruno, Elena, Flavie y Hélène tienen recibimientos propios. Los 26 textos nuevos existen en francés, inglés y español.

**Límite.** La marca dorada del mapa se parece al anillo de los despegues. Está por revisar en el juego.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~V33NpcTests"
```

En el juego, acércate a un personaje a menos de 150 m: aparece el rombo dorado. Abre el mapa con **M** en teclado, o con **Select** en mando: el anillo dorado rodea el punto del mismo personaje. Para hablar, acércate a menos de 4 m y pulsa **E** en teclado, o **A** en mando.

### ✏️ Ejercicio

Ve a Marcel y anota el lugar donde aparece el rombo dorado; después aléjate más de 150 m: debe desaparecer. Luego, en el mapa, compara el anillo dorado con el anillo de un despegue: di en una frase cuál se lee mejor.

---

## g. Controles: F e Y, mirada con el teclado, foto con el mando, ruedas, teclado en pantalla

### 🧠 Explicación

**F e Y.** F vuelve a centrar la cámara en todas partes. El avance rápido hasta el final de la manga pasa a **Y** (en mando, Select + Y, como antes). G, que lleva a la aproximación, no cambia. En competición, la carrera lee los controles con el mismo lector que el resto del juego, y no con una tecla fija en el código; los textos de ayuda se actualizan.

**Mirada con el teclado.** El teclado numérico (8, 2, 4, 6) y Alt + flechas, para los portátiles, giran la cabeza. Funciona a pie, en vuelo, en seguimiento y en primera persona. Mientras Alt está pulsado, las flechas ya no mueven (andar, frenos, acelerador). La vista previa de la tienda también gira con el teclado.

**Foto con el mando.** La foto se hace con Select + Start (O en teclado). Start solo sigue abriendo el menú.

**Dosificación con el teclado.** Tres ruedas:
- **rueda** en vuelo: límite del freno S, por pasos de 10 %, de 20 a 100 % (60 % por defecto, como antes);
- **Alt + rueda**: límite del acelerador (100 % por defecto);
- **Ctrl + rueda**: zoom de la cámara en vuelo. A pie y en seguimiento, la rueda hace zoom como antes.

La rampa progresiva ya existía y sigue igual. En mando no hay rueda: los límites conservan su valor por defecto, y los mandos de los frenos (LT y RT) y del acelerador (RB) no cambian.

**Plegar y abrir la mochila.** I solo abre la mochila. Plegar la vela se hace con Espacio en teclado (X en mando, sin cambios).

**Sensibilidad de la palanca derecha.** Un control deslizante en Ajustes, junto a la sensibilidad del ratón. Se aplica a la palanca derecha y a la mirada con el teclado; el ratón conserva su propio ajuste.

**Recordatorios según el dispositivo.** La línea de teclas del diálogo de los personajes se adapta al dispositivo usado. La vista previa de la tienda muestra teclas o «palanca derecha». La ayuda solo da las teclas del dispositivo activo: palabras como «teclado numérico», «Alt», «Ctrl», «rueda», «Esc» o «mando» no aparecen en la ayuda de otro dispositivo.

**AZERTY.** Las teclas mostradas son las de la disposición real: Q y D para los frenos, A y E para la silla. Una línea lo indica en la ayuda de los controles.

**Teclado en pantalla para el mando.** Aparece cuando un campo de texto tiene el foco y el mando es el último dispositivo usado. Ofrece AZERTY, QWERTY o QWERTY con ñ según el idioma, los acentos habituales, las cifras, el guion bajo, Mayús, Espacio, Borrar, Cancelar y Validar. La cruceta o la palanca eligen una tecla, **A** la pulsa, **B** cancela, **Start** valida. Se puede usar con el ratón. Las teclas del teclado real lo cierran. Mientras está abierto, el mando ya no controla el juego, y Start no cierra el menú. El teclado en pantalla tiene un panel opaco y un velo oscuro, para que el menú no se lea a través de las teclas.

**Zoom con la rueda en vista orbital.** El zoom a pie, en vista orbital, pasa de unos 0,01 m por clic (invisible) a unos 10 % por clic.

**Cambiar de dispositivo.** Pasar del teclado al mando ya no reconstruye la interfaz: solo se actualizan los textos que dependen de ello.

**Pendiente**: los acentos fuera de la tercera fila del teclado en pantalla, y el reasignado de teclas.

### 🛠️ Práctica

| Acción | Teclado (AZERTY) | Mando |
|---|---|---|
| Volver a centrar la cámara | F | Select + clic en la palanca derecha (RS) |
| Avance rápido hasta el final | Y | Select + Y |
| Ir hasta la aproximación | G | Select + X |
| Mirar | teclado numérico 8, 2, 4, 6, o Alt + flechas | palanca derecha |
| Hacer una foto | O | Select + Start |
| Abrir el mapa | M | Select |
| Abrir la mochila | I | Select + ↓ |
| Plegar la vela | Espacio | X |
| Ayuda de teclas | F1 | Select + ↑ |
| Límite del freno S | rueda | (sin rueda) |
| Límite del acelerador | Alt + rueda | (sin rueda) |
| Zoom en vuelo | Ctrl + rueda | (sin rueda) |

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V33CommandesTests"
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V33K"
```

Los dos filtros deben pasar. En el juego, abre el teclado en pantalla: basta con abrir un campo de texto (un nombre, un código) usando el mando. El teclado debe aparecer, y Start debe validar.

### ✏️ Ejercicio

En vuelo, gira la rueda y cuenta los pasos del límite del freno S: de 20 a 100 %, de 10 % en 10 %, con 60 % por defecto. Después, en Ajustes, ajusta la sensibilidad de la palanca derecha y mira alrededor con el teclado numérico y con la palanca: la velocidad debe seguir el ajuste. Por último, con el mando, abre el teclado en pantalla y escribe una palabra: Start debe validar, y B debe cancelar.

---

## h. Espaciado de la interfaz: rejilla de 8 px

### 🧠 Explicación

**La escala.** Los espaciados son ahora de 8, 16 y 32 px (finos, por defecto y entre secciones). La función de margen devuelve el margen según el tamaño del texto (8, 16 o 32). Los valores intermedios antiguos se eliminan y se sustituyen en los kits y las pantallas.

**El lienzo de referencia.** Pasa de 1600 × 900 a 1600 × 896 (múltiplo de 8), en los trece lienzos y raíces de pantalla.

**La colocación en la rejilla.** Un borde se redondea al paso de 8 px al colocarse. Hay nuevas funciones que mueven, redimensionan y alinean un árbol entero en la rejilla; se llaman al abrir la tienda, la lanzadera, la escuela, los diálogos, el mapa, los menús, el título, el HUD, la competición y las misiones.

**La legibilidad.** La leyenda pasa de 14 a 18 px de referencia (14,4 px reales a 1280 × 720). Los títulos del mapa y los subtítulos de lista se reducen si hace falta, sin bajar de un mínimo legible.

**Los contrastes.**
- Una tarjeta de lista en reposo es oscura: la leyenda pasa de 2,2:1 a 9,1:1.
- La tarjeta elegida tiene tinta oscura (4,65:1).
- Las pestañas toman el color de la tinta cuando están elegidas. Su texto puede reducirse hasta el 72 %.
- Las indicaciones del vehículo (subida y lanzadera) son legibles.

**El control.** Una herramienta de auditoría del editor de Unity cuenta los bordes fuera de la rejilla y los espacios fuera de escala. Se puede mostrar una trama de 8 px, y se hacen capturas con y sin trama, a 1280 × 720 y a 1920 × 1080.

**Las medidas.** En 25 pantallas a 1280 × 720, con el mismo verificador: los bordes fuera de la rejilla pasan de 6 678 a 1 582, y los espacios fuera de escala de 1 167 a 298.

**Las notas del coordinador.** Las páginas de los menús se reducen a 352 px, y su parte inferior queda a 16 px por encima del pie. La lista «Ir a…» empieza a 96 px. Las tarjetas de la tienda miden 248 px en una cuadrícula de 528 px. La frase de bienvenida de la tienda está a 8 px del título y a 16 px de las pestañas. La ficha de las misiones mide 384 px. Las columnas de dimensionado automático (lanzadera, diálogo, escuela) se ajustan a la rejilla.

### 🛠️ Práctica

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~UiGridTests"
```

En el juego, abre la tienda y luego la lanzadera: las tarjetas y las columnas deben alinearse en una trama de 8 px. En teclado, muévete con las flechas y **Intro**; en mando, con la palanca y **A**. Las pantallas se recorren igual en ambos casos.

### ✏️ Ejercicio

Abre la tienda en el editor, a 1280 × 720, y lanza la herramienta de auditoría del espaciado. Cuenta los bordes fuera de la rejilla que indica sobre la tienda. Compara con la medida anterior (6 678 bordes fuera de la rejilla en 25 pantallas): la diferencia debe ser grande, como muestran las medidas de arriba.

---

## Límites conocidos

- **Espiral**: la espiral iniciada sigue entrando en pérdida. La masa aparente aún debe rehacerse; la formulación de Kirchhoff, probada, se descartó (6,7 G, 16 pruebas rotas). Detalle en `docs/es/fisica-referencia.md`, § 15.24.
- **Speedfly, nivel 4**: el margen es pequeño. El piloto guionizado se posa entre 9 y 28 m del punto, con un objetivo de 30 m; soltar las orejas demasiado cerca del suelo hace variar el aterrizaje unos 20 m.
- **Espaciado, restos**: la ficha de la tienda, la lanzadera, el HUD a pie, el mapa y los ajustes conservan alturas fijadas por el dimensionado automático, y quedan espacios fuera de escala en los menús Misiones y Ajustes.
- **Letrero de la estación de la telesilla**: un letrero de la estación inferior del Venturi apareció oscuro en una captura. No confirmado: por verificar.
- **Vista lejana de la telesilla**: poco legible en pantalla. Por revisar en el juego.
- **Marchas**: estimadas con Naismith, como las muestra el juego. La marcha real no se ha medido con un caminante guionizado. Desde los aparcamientos del Venturi y del Cumulus, la marcha sigue siendo de 4 h 20 y 4 h 23: son las telesillas las que la reducen a 74 min y 105 min desde su estación superior.
- **Telesillas**: el bucle se detiene con cada pasajero, como el teleférico. Es realista para un paso a la vez, no para una cola.
- **Precios**: escritos a mano en los textos del guarda y de las estaciones.
- **Desayuno**: solo da energía, sin bonificación durante la mañana.
- **Chusín**: el vuelo sigue siendo corto (unos 255 m). Queda pendiente una llegada más lejana.
- **Fotos**: el encuadre no comprueba la oclusión por el relieve: un objeto escondido tras una cresta puede contar.
- **Marca de misión**: su forma en el mapa se parece al anillo de los despegues. Por revisar en el juego.
- **Reasignado de teclas** y acentos fuera de la tercera fila del teclado en pantalla: pendientes.
