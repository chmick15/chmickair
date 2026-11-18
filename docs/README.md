# Ch'Mickair — Documentation / Documentación

Ch'Mickair est un simulateur de vol libre orienté **Hike & Fly** (parapente), écrit avec **Godot 4.7.2** en **GDScript** et exporté pour le **navigateur** (Chrome, Safari, puis iPhone). Le jeu est gratuit, son budget est de 0 €, et la priorité absolue est une physique et une météo crédibles.

Ch'Mickair es un simulador de vuelo libre orientado a **Hike & Fly** (parapente), desarrollado con **Godot 4.7.2** en **GDScript** y exportado para el **navegador** (Chrome, Safari, después iPhone). El juego es gratuito, su presupuesto es de 0 €, y la prioridad absoluta es una física y una meteorología creíbles.

---

## Français

Cette documentation est un **cours de programmation** : en la suivant, tu dois pouvoir reproduire le jeu de zéro.

| Document | Contenu |
|---|---|
| [Installation](fr/00-installation.md) | Godot, templates d'export, Git, Python, ouvrir le projet, tests, export, serveur local, déploiement, dépannage |
| [Jalon 0 — Fondations](fr/jalon-00-fondations.md) | Le cours du premier jalon : pas de temps fixe, simulation pure, terrain procédural, shader, MultiMesh, traduction, tests, export Web |
| [Jalon 1 — Monde & rando](fr/jalon-01-monde-rando.md) | Le cours du deuxième jalon : générateur de relief, cuisson de la région, sentiers A\*, terrain en tuiles et LOD, marche avec fatigue, carte, menu, tests, banc d'essai |
| [Jalon 2 — Physique du parapente](fr/jalon-02-physique-parapente.md) | Le cours du troisième jalon : modèle de vol (polaire, finesse, charge alaire), forces sur un profil et atmosphère, corps rigides, XPBD, voile en arc à 8 panneaux, freins et accélérateur, étalonnage sur la fiche, incidents, décollage et atterrissage, rendu, vario sonore, caméras, tests et captures |
| [Jalon 3 — Aérologie et météo](fr/jalon-03-aerologie-meteo.md) | Le cours du quatrième jalon : pourquoi l'air monte, vent et relief, modèle analytique, préréglages et cycle diurne, gradient, brises, Venturi, fœhn, turbulence de Taylor, thermiques (déclencheurs, cycle de vie, profil, dérive), couplage au vol, cumulus et ombres, indices au sol, bulletin et assistant de thermique, tests et captures |
| [Jalon 4 — Hike & Fly complet](fr/jalon-04-hike-and-fly.md) | Le cours du cinquième jalon : la boucle complète marche → vol → marche, objets et inventaire, sauvegarde, personnages et quête, matériel et ligne de neige, téléphérique, récompenses, carte, détails au sol, retours client du Jalon 3, tests et captures |
| [Jalon R — Refonte Unity](fr/jalon-R-refonte-unity.md) | Le cours de la refonte Unity (ADR-027) : passage du prototype Godot au projet Unity 6, simulation pure en C#, tests hors Unity, rendu, interface et menus |
| [Jalon 6 — Missions et école](fr/jalon-06-missions-ecole.md) | Le cours du sixième jalon : leçons de l'école, licences, dix missions, cadre de tâche de vol réutilisable, progression, menu Missions, tests et captures |
| [Jalon 7 (v15) — Posé, décollage, soaring, audio](fr/jalon-07-v15-atterrissage-soaring.md) | Le cours de la version v15 : posé et crash, relevé, décollage, corps du pilote en 1re personne, gammes de voiles, Crête du Soaring, audio procédural, tests et captures |
| [Glossaire](fr/glossaire.md) | Définitions des termes techniques et de vol libre |
| [Décisions techniques (ADR)](fr/decisions-techniques.md) | Pourquoi le projet est fait comme ça (ADR-001 à ADR-023) |
| [Cahier des charges](cahier-des-charges.md) | Le document de référence du client (ce qui doit exister, par jalon) |
| [Journal des modifications](CHANGELOG.md) | Historique des jalons et des corrections |
| [Crédits](CREDITS.md) | Sources et licences des éléments utilisés |

**Le projet** vit désormais dans `Documents/Chmickair`. Pour le lancer depuis le Terminal :

```bash
cd ~/Documents/Chmickair
tools/export_web.sh          # exporte le jeu dans build/web/
python3 tools/serve_web.py   # sert le jeu sur http://localhost:8060
```

Le détail, avec les erreurs les plus fréquentes, est dans [00-installation.md](fr/00-installation.md) (section 5 bis).

**Organisation de la documentation**

- **Un document par jalon** (`jalon-00-…`, `jalon-01-…`, etc.), en français dans `docs/fr/` et en espagnol dans `docs/es/`. Les deux versions ont le même contenu et la même structure.
- **Trois blocs par notion** : 🧠 **Explication** (le « pourquoi » et le « comment », avec des schémas), 🛠️ **Pratique** (ce que tu tapes ou cliques, et ce que tu dois voir), ✏️ **Exercice** (une modification concrète et vérifiable).
- **Le CHANGELOG** (`CHANGELOG.md`) trace chaque correction : quand une erreur est corrigée, le document concerné est mis à jour directement et une ligne est ajoutée au journal.
- **Le code cité** dans les cours est celui du dépôt, avec le chemin du fichier. Si le code change, le cours doit changer avec lui.

---

## Español

Esta documentación es un **curso de programación**: siguiéndolo, debes poder reproducir el juego desde cero.

| Documento | Contenido |
|---|---|
| [Instalación](es/00-instalacion.md) | Godot, plantillas de exportación, Git, Python, abrir el proyecto, pruebas, exportación, servidor local, despliegue, solución de problemas |
| [Hito 0 — Fundamentos](es/hito-00-fundamentos.md) | El curso del primer hito: paso de tiempo fijo, simulación pura, terreno procedural, shader, MultiMesh, traducción, pruebas, exportación Web |
| [Hito 1 — Mundo y senderismo](es/hito-01-mundo-senderismo.md) | El curso del segundo hito: generación del relieve, cocción de la región, senderos A\*, terreno en teselas y LOD, marcha con fatiga, mapa, menú, pruebas, banco de pruebas |
| [Hito 2 — Física del parapente](es/hito-02-fisica-parapente.md) | El curso del tercer hito: modelo de vuelo (polar, planeo, carga alar), fuerzas sobre un perfil y atmósfera, cuerpos rígidos, XPBD, vela en arco de 8 paneles, frenos y acelerador, calibrado con la ficha, incidentes, despegue y aterrizaje, render, variómetro sonoro, cámaras, pruebas y capturas |
| [Hito 3 — Aerología y meteorología](es/hito-03-aerologia-meteo.md) | El curso del cuarto hito: por qué sube el aire, viento y relieve, modelo analítico, preajustes y ciclo diurno, gradiente, brisas, venturi, foehn, turbulencia de Taylor, térmicas (disparadores, ciclo de vida, perfil, deriva), acoplamiento con el vuelo, cúmulos y sombras, indicios en el suelo, boletín y asistente de térmica, pruebas y capturas |
| [Hito 4 — Hike & Fly completo](es/hito-04-hike-and-fly.md) | El curso del quinto hito: el bucle completo caminar → vuelo → caminar, objetos e inventario, guardado, personajes y misión, material y línea de nieve, teleférico, recompensas, mapa, detalles en el suelo, comentarios del cliente sobre el Hito 3, pruebas y capturas |
| [Hito R — Rediseño Unity](es/hito-R-rediseno-unity.md) | El curso del rediseño Unity (ADR-027): paso del prototipo Godot al proyecto Unity 6, simulación pura en C#, pruebas fuera de Unity, render, interfaz y menús |
| [Hito 6 — Misiones y escuela](es/hito-06-misiones-escuela.md) | El curso del sexto hito: lecciones de la escuela, licencias, diez misiones, marco de tarea de vuelo reutilizable, progresión, menú Misiones, pruebas y capturas |
| [Hito 7 (v15) — Aterrizaje, despegue, soaring, audio](es/hito-07-v15-aterrizaje-soaring.md) | El curso de la versión v15: posado y choque, recuperación, despegue, cuerpo del piloto en 1.ª persona, gamas de velas, Cresta del Soaring, audio procedural, pruebas y capturas |
| [Glosario](es/glosario.md) | Definiciones de los términos técnicos y de vuelo libre |
| [Decisiones técnicas (ADR)](es/decisiones-tecnicas.md) | Por qué el proyecto está hecho así (ADR-001 a ADR-023) |
| [Pliego de condiciones](cahier-des-charges.md) | Documento de referencia del cliente (qué debe existir, por hito) |
| [Registro de cambios](CHANGELOG.md) | Historial de hitos y correcciones |
| [Créditos](CREDITS.md) | Fuentes y licencias de los elementos utilizados |

**El proyecto** vive ahora en `Documents/Chmickair`. Para lanzarlo desde la Terminal:

```bash
cd ~/Documents/Chmickair
tools/export_web.sh          # exporta el juego a build/web/
python3 tools/serve_web.py   # sirve el juego en http://localhost:8060
```

Los detalles, con los errores más frecuentes, están en [00-instalacion.md](es/00-instalacion.md) (sección 5 bis).

**Organización de la documentación**

- **Un documento por hito** (`hito-00-…`, `hito-01-…`, etc.), en español en `docs/es/` y en francés en `docs/fr/`. Ambas versiones tienen el mismo contenido y la misma estructura.
- **Tres bloques por noción**: 🧠 **Explicación** (el «por qué» y el «cómo», con esquemas), 🛠️ **Práctica** (lo que escribes o pulsas, y lo que debes ver), ✏️ **Ejercicio** (una modificación concreta y verificable).
- **El registro de cambios** (`CHANGELOG.md`) registra cada corrección: cuando se corrige un error, el documento afectado se actualiza directamente y se añade una línea al registro.
- **El código citado** en los cursos es el del repositorio, con la ruta del archivo. Si el código cambia, el curso debe cambiar con él.
