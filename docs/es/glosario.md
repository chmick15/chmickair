# Glosario

> Los términos están ordenados alfabéticamente. Los términos de programación y de vuelo libre aparecen mezclados, como en el resto de la documentación.

**A\*.** Algoritmo de búsqueda de caminos: explora una rejilla privilegiando las celdas que parecen cercanas a la llegada, con un coste por celda. El proyecto lo usa (`AStarGrid2D`) para trazar los senderos durante la cocción. Ver la parte d de [hito-01-mundo-senderismo.md](hito-01-mundo-senderismo.md).

**Acelerador.** Barra de pie que acorta las líneas delanteras y hace picar la vela para que avance más deprisa. Ver la parte g.

**Acumulador.** Variable que guarda el tiempo real aún no simulado. Sirve para ejecutar el número correcto de ticks de paso fijo; el resto se usa para la interpolación. Ver `SimClock` en [hito-00-fundamentos.md](hito-00-fundamentos.md).

**ADR (Architecture Decision Record).** Documento breve que registra una decisión técnica: el contexto, la decisión y sus consecuencias. Los ADR del proyecto están en [decisiones-tecnicas.md](decisiones-tecnicas.md). Una decisión nunca se borra: un ADR nuevo la sustituye.

**Alabeo / inclinación (bank).** Ángulo de balanceo de una vela o de un piloto en un viraje, medido desde la vertical. En viraje estable, tan(φ) = V²/(g·R); el proyecto lo calcula en `DemoThermalPilot.bank_angle()` (unos 9,6° para V = 10 m/s y R = 60 m). Ver la parte d del curso.

**Ascendencia dinámica.** Ascendencia que se produce cuando el viento sube una pendiente o una cresta. Disminuye con la altura sobre el relieve. Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Asistente de térmica.** Vista desde arriba de la traza de los últimos 30 segundos de vuelo, centrada en el piloto, con el rumbo hacia arriba y coloreada según el variómetro: verde para la ascendencia, rojo para el descenso. Ver la parte l de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Autoload.** Nodo o script que se crea automáticamente al arrancar el juego y es accesible desde cualquier parte por su nombre (aquí `SimClock` y `Settings`). Se declara en la sección `[autoload]` de `project.godot`.

**Base de los cúmulos.** Altitud a la que se condensa el vapor de una térmica húmeda: es la base plana de la nube. En el juego, todos los cúmulos de una jornada comparten la misma base, `convection_top()`. Ver las partes c e i de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**BASE jump.** Salto desde un punto fijo (edificio, antena, acantilado, puente) con paracaídas. Es una de las dos disciplinas del juego, junto con el parapente.

**Brisa de ladera.** Viento ascendente que sube una vertiente soleada, en unas decenas de metros. Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Brisa de valle.** Viento que sube el valle por la tarde, por el calentamiento del fondo; se invierte de noche. En el juego, el relieve se suaviza a lo largo de unos 2 km. Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**CanvasLayer (capas).** Nodo que dibuja una interfaz por encima de la escena, con un número de capa: cuanto mayor es, más arriba se muestra. Ver la parte m del [Hito 4](hito-04-hike-and-fly.md).

**Carga alar.** Relación entre la masa total del piloto y del equipo y la superficie de la vela, normalmente expresada en kg/m². Influye en la velocidad, en la velocidad de caída y en la reacción de la vela a las solicitaciones.

**Centrar (una térmica).** Volar en círculos dentro de una térmica para ganar altura. En el juego, el piloto fantasma del Hito 0 hace exactamente eso.

**Chaikin (suavizado de).** Método que redondea una línea quebrada: en cada pasada, cada segmento se sustituye por dos puntos, situados a un cuarto y a tres cuartos de su longitud. Dos pasadas bastan para que un sendero parezca natural. Ver la parte d del [Hito 1](hito-01-mundo-senderismo.md).

**Ciclo diurno.** Evolución de la jornada a lo largo de las horas: posición del sol, intensidad de las térmicas, techo. Ver la parte c de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Cizalladura.** Variación del viento con la altura, en velocidad y sobre todo en dirección. En el juego, la dirección gira `veer_deg_per_km` por kilómetro. Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Cl y Cd.** Coeficientes sin unidad de la sustentación (Cl) y la resistencia (Cd) de un perfil. Dependen solo de la forma del perfil y de la incidencia: son los que se calibran. Ver la parte b.

**Cocción (baking).** Cálculo hecho una sola vez, fuera de línea, cuyo resultado se escribe en disco para que el juego lo lea al arrancar: altitudes, lugares, senderos y mapa. Comando: `tools/bake_region.sh`. Ver la parte c del [Hito 1](hito-01-mundo-senderismo.md).

**COOP / COEP.** Cabeceras HTTP (*Cross-Origin-Opener-Policy* y *Cross-Origin-Embedder-Policy*) que los navegadores exigen para usar hilos de WebAssembly. Nuestra exportación no usa hilos ([ADR-003](decisiones-tecnicas.md)): hoy no son necesarias, pero `tools/serve_web.py` ya las envía.

**Crampones.** Material que permite caminar sobre la nieve y el hielo, por encima de la línea de nieve. Ver la parte h del [Hito 4](hito-04-hike-and-fly.md).

**Cuaternión.** Número de cuatro componentes (x, y, z, w) de norma 1 que codifica una rotación 3D sin el bloqueo de los ángulos de cardán. Ver la parte d.

**Determinismo.** Propiedad de un programa que produce siempre el mismo resultado a partir del mismo estado y de las mismas entradas. Es necesario para repetir un vuelo y para la red. Ver ADR-005.

**DIN 33466.** Norma alemana de tiempo de marcha, adoptada por los clubes alpinos para sus paneles: 4 km/h en llano, 300 m/h de subida y 500 m/h de bajada. El tiempo es el mayor de los dos tiempos parciales más la mitad del menor. Ver la parte i del [Hito 1](hito-01-mundo-senderismo.md).

**Disparador (térmica).** Punto del relieve donde nace una térmica: pendiente expuesta al sol, roca, campo. El bosque y el agua disparan poco o nada. Los disparadores se sortean al cargar, con un peso que depende de la aptitud del suelo. Ver la parte f de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**DT / tick.** Un *tick* es un paso de simulación. `DT` es su duración, aquí `1/120 s` (unos 8,33 ms). Todo lo que es físico avanza por ticks de duración constante, nunca al ritmo de la pantalla.

**Enrollar (una térmica).** Véase **Centrar (una térmica)**.

**Export template (plantilla de exportación).** Conjunto de archivos precompilados por Godot para una plataforma (aquí la Web). La exportación los ensambla con el proyecto para producir la versión final. Versión necesaria: 4.7.2.

**Falda (skirt).** Franja vertical añadida bajo el borde de una tesela de terreno para ocultar las grietas entre dos teselas con niveles de detalle distintos. Ver la parte f del [Hito 1](hito-01-mundo-senderismo.md).

**Fill-rate.** Tasa de relleno de la GPU: número de píxeles que puede colorear por segundo. Con una pantalla de muchos píxeles, el fill-rate se convierte en el cuello de botella; ver la parte m del curso y el [ADR-009](decisiones-tecnicas.md).

**Foehn.** Viento fuerte que franquea una cadena montañosa y desciende por el lado de sotavento: cálido, seco y muy turbulento. Forma nubes lenticulares y rotores violentos: es una situación que hay que evitar. Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Función de Tobler.** Fórmula de velocidad de senderismo, establecida a partir de mediciones: `v = 6 · exp(−3,5 · |S + 0,05|)` km/h, donde `S` es la pendiente en el sentido de la marcha. Da unos 5 km/h en llano. Ver la parte k del [Hito 1](hito-01-mundo-senderismo.md).

**Gradiente de viento.** Aumento de la velocidad del viento con la altura, cerca del suelo, por la rugosidad. Sigue una ley logarítmica: `u(z) = u₁₀ · ln(z/z₀) / ln(10/z₀)`. Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Guardado.** Escritura de la progresión en un archivo JSON (`user://progress.json`), hecha en cada cambio del inventario y cada 20 segundos. Ver la parte d del [Hito 4](hito-04-hike-and-fly.md).

**Hike & Fly.** Disciplina que combina senderismo y vuelo libre: se camina hasta un punto alto y después se despega en parapente para bajar. Ver el [Hito 4](hito-04-hike-and-fly.md): el bucle completo.

**Hipótesis de Taylor.** Hipótesis según la cual una turbulencia está congelada y es arrastrada por el viento medio: lo que se siente en un punto y en un instante es lo que había aguas arriba un instante antes. Ver la parte e de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Incidencia (ángulo de ataque).** Ángulo (α) entre la cuerda de un perfil, es decir la línea que va del borde de ataque al borde de salida, y el viento relativo. Al frenar, aumenta. Ver la parte b.

**Interpolación.** Cálculo de un valor intermedio entre dos valores conocidos. Aquí, la visualización coloca al piloto entre su estado del último tick y su estado del tick siguiente, según `alpha`. El movimiento sigue siendo fluido aunque la pantalla sea más rápida que la simulación.

**Inventario.** La mochila del piloto y su progresión: monedas, material, objetos y banderas de misión. Tiene dos modos, ilimitado o limitado a 16 kg. Ver la parte c del [Hito 4](hito-04-hike-and-fly.md).

**Inversión.** Capa en la que la temperatura aumenta con la altura en lugar de disminuir. Bloquea las térmicas e impone un techo bajo. Ver la parte a de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Label3D.** Nodo de Godot que muestra un texto en el mundo 3D. Puede orientarse hacia la cámara (*billboard*) y mantener un tamaño fijo en pantalla (`fixed_size`). Se usa para los nombres de los lugares y los postes indicadores. Ver las partes i y j del [Hito 1](hito-01-mundo-senderismo.md).

**Lenticular.** Nube con forma de lente, inmóvil sobre las crestas, producida por el foehn. Ver la parte i de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Línea de nieve.** Altitud (2 700 m, constante `SNOW_LINE`) por encima de la cual el suelo está nevado: sin crampones, el excursionista ya no puede subir. Ver la parte h del [Hito 4](hito-04-hike-and-fly.md).

**LOD (Level of Detail).** Nivel de detalle: se usa una malla más simple para los objetos lejanos, para ahorrar triángulos. Previsto para el terreno en el Hito 1 ([ADR-006](decisiones-tecnicas.md)).

**Máscara de bosque.** Rejilla de densidad (de 0 a 255) que indica dónde hay bosque. Se guarda en `forest.u8`; la leen el shader del suelo y la colocación de los árboles, así que ambos coinciden. Ver las partes g y h del [Hito 1](hito-01-mundo-senderismo.md).

**MDT / DEM / Heightfield.** Modelo digital del terreno (*Digital Elevation Model*): una rejilla de alturas que describe el relieve real. El proyecto usará el MDT Copernicus GLO-30 (30 m de resolución) para los sitios reales. La clase `Heightfield` (`game/src/sim/heightfield.gd`) lee esta rejilla, sea cual sea su origen. Ver la parte e del [Hito 1](hito-01-mundo-senderismo.md).

**Misión (quest).** Encargo que da un personaje, seguido con una bandera de tres estados (no iniciada, activa, terminada). Ver la parte g del [Hito 4](hito-04-hike-and-fly.md).

**MultiMesh.** Recurso de Godot que dibuja muchas instancias de una misma malla en una sola llamada de dibujo, con una transformación por instancia. Se usa para el bosque.

**Objeto de colección.** Recuerdo único, encontrado una sola vez y guardado en el cuaderno (tecla I). El juego tiene doce, con la insignia de las tres cumbres. Ver la parte e del [Hito 4](hito-04-hike-and-fly.md).

**Objeto utilitario.** Cantimplora, barrita, cordino, batería: se consume o se usa, y reaparece 15 minutos de tiempo de juego después de haberlo recogido. Ver la parte e del [Hito 4](hito-04-hike-and-fly.md).

**Orejas.** Plegado voluntario de las puntas de la vela, que aumenta la resistencia y la caída para un descenso rápido. Tecla B. Ver la parte i.

**Origen flotante.** Técnica que mantiene las posiciones de la simulación cerca de cero desplazando el origen (almacenado en flotantes de 64 bits) hacia el piloto. Evita el error de redondeo de los flotantes de 32 bits. Ver la parte d.

**Pérdida (entrada en pérdida).** Momento en que el flujo se despega del extradós, cuando la incidencia supera un umbral: la sustentación se derrumba y la resistencia se dispara. Ver la parte i.

**Pestañas (TabContainer).** Contenedor de interfaz que muestra una página por pestaña, como el menú principal (Salir, Meteo, Pilotaje, Ajustes). Ver la parte m del [Hito 4](hito-04-hike-and-fly.md).

**Physical keycode.** Código de una tecla según su **posición** física en el teclado, y no según la letra impresa. La tecla W está arriba a la izquierda tanto en QWERTY como en AZERTY, donde lleva la letra Z. Los desplazamientos la usan. Ver la parte n del [Hito 1](hito-01-mundo-senderismo.md).

**Pilón.** Soporte que mantiene el cable del teleférico por encima del relieve. Los pilones son regulares y luego se añaden allí donde el cable pasaría demasiado cerca del suelo. Ver la parte i del [Hito 4](hito-04-hike-and-fly.md).

**Planeo (fineza).** Relación entre la distancia horizontal recorrida y la altura perdida: velocidad sobre el suelo dividida por la tasa de caída. Un planeo de 9 da 9 km por cada 1 000 m de altura, en aire en calma. Ver la parte a.

**Plantilla de exportación.** Véase **Export template**.

**Plegada (cierre).** Repliegue de un cajón de la vela cuando cae la presión del aire que lo infla (*collapse*). Puede provocarse (teclas X y C) o sufrirse. Ver la parte i.

**PNJ (personaje no jugador).** Personaje del valle con el que se habla con la tecla E: Lucie, Marcel, Anna. Ver la parte g del [Hito 4](hito-04-hike-and-fly.md).

**Polar.** Curva que indica la velocidad de descenso de una vela en función de su velocidad en el aire. Permite elegir la velocidad de vuelo más eficaz. Ver la parte h de [hito-02-fisica-parapente.md](hito-02-fisica-parapente.md).

**Presión dinámica.** Energía cinética del aire por unidad de volumen, anotada q = ½ρV², en pascales. Multiplica la superficie y los coeficientes para dar la sustentación y la resistencia. Ver la parte b.

**Redondeo (flare).** Gesto que frena progresivamente justo antes del contacto con el suelo, para posar la vela suavemente. Ver la parte j.

**Renderer.** Módulo de Godot que transforma la escena en imagen. El proyecto usa **Compatibility** (WebGL 2) en todas partes ([ADR-002](decisiones-tecnicas.md)).

**Resolución 3D / `scaling_3d_scale`.** Proporción de la resolución de visualización usada para dibujar la escena 3D (1.0 = resolución completa). La interfaz 2D sigue a resolución completa. El valor lo fija `Quality` (`src/core/quality.gd`); ver la parte m del curso.

**Restricción unilateral.** Restricción que actúa en un solo sentido: una línea tira cuando está tensa, pero nunca empuja. Ver la parte e.

**Rotor.** Descendencia de aire que cae a sotavento de un relieve, con torbellinos. Peligroso cerca del suelo. Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Shader.** Programa escrito en un lenguaje parecido a GLSL y ejecutado en la tarjeta gráfica. Tiene una etapa por vértice (`vertex`) y una etapa por píxel (`fragment`). Ejemplo: `shaders/terrain.gdshader`.

**Silla.** Arnés que une el cuerpo del piloto a las líneas. Por extensión, su desplazamiento lateral, que inclina el sistema en los virajes. Ver la parte g.

**Smoothstep.** Función que pasa suavemente de 0 a 1 entre dos límites, con una curva en forma de «S». Sirve para mezclar dos colores sin una frontera brusca.

**Streaming (carga progresiva).** Carga bajo demanda: solo se mantienen en memoria las teselas del terreno cercanas al jugador, y las demás se cargan a medida que se necesitan. Previsto para el Hito 1.

**Tasa de caída.** Velocidad vertical del piloto, contada negativa cuando desciende. El código la llama `vario`. Una caída de 1,1 m/s pierde 66 m por minuto. Ver la parte a.

**Techo (de térmica).** Altitud máxima a la que sube una térmica. Por encima, se dispersa y hay que encontrar otra. En el juego, el piloto fantasma vuelve al suelo al alcanzar el techo. En el Hito 3, lo da `convection_top()` (parte c de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md)).

**Teleférico.** Telecabina entre Saint-Aile y el Cumulus, que se desbloquea con el forfait. Ver la parte i del [Hito 4](hito-04-hike-and-fly.md).

**Térmica.** Masa de aire caliente que asciende. El parapentista gana altura en ella girando en su interior (se dice «centrar» o «enrollar» la térmica). En el Hito 3 se modela: ver la parte f de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**Tonemapping.** Conversión de una luz calculada, que puede superar la luminosidad máxima de la pantalla, a una imagen mostrable. El proyecto usa la curva ACES.

**user://.** Carpeta reservada a un juego para escribir sus datos. En macOS está en Application Support; en el navegador, se guarda en IndexedDB, propio de cada dirección. Ver la parte d del [Hito 4](hito-04-hike-and-fly.md).

**Variómetro (vario).** Instrumento que indica la velocidad vertical de la vela, normalmente con un pitido en la subida. En el HUD, la línea «Vario» muestra la velocidad de ascenso en metros por segundo.

**Venturi.** Aceleración del viento cuando pasa entre dos relieves que lo estrechan (collado, valle estrecho). Ver la parte d de [hito-03-aerologia-meteo.md](hito-03-aerologia-meteo.md).

**WebGL 2.** Interfaz de programación gráfica para navegadores, basada en OpenGL ES 3.0. Es el único renderizado disponible para la exportación Web de Godot 4: el renderer Compatibility lo utiliza.

**wasm (WebAssembly).** Formato binario portable que los navegadores ejecutan a una velocidad próxima a la nativa. El motor Godot exportado para la Web es un archivo `index.wasm` de unos 39 Mo.

**XPBD.** *Extended Position-Based Dynamics*: método de integración que corrige directamente las posiciones para respetar las restricciones, en lugar de calcular fuerzas de recuperación. Sigue siendo estable con líneas casi inextensibles. Ver la parte e.

**Z-fighting.** Parpadeo que aparece cuando dos superficies están casi en el mismo sitio: la GPU no sabe cuál está delante y alterna de una imagen a otra. Los senderos se desplazan ligeramente hacia la cámara para evitarlo. Ver la parte i del [Hito 1](hito-01-mundo-senderismo.md).
