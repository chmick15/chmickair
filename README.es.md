<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="branding/logo-sombre-1200.png"><img src="branding/logo-clair-1200.png" width="520" alt="Ch'Mickair — SABÍA QUE VOLARÍA"></picture></p>

# Ch'Mickair — Hike & Fly

[English](README.md) · [Français](README.fr.md) · **Español**

Simulador gratuito de parapente «Hike & Fly»: camina hasta el despegue, extiende tu vela, ínflala, despega y gira en las térmicas sobre un valle alpino ficticio. Progresa desde la escuela hasta los títulos, misiones y competiciones.

![Pantalla de inicio](screenshots/01_titre.png)

## Qué se hace
- **Caminar, pedalear, volar**: senderos, bici, minibús y teleférico, y vuelo libre sobre un gran valle.
- **Aprender**: escuela de vuelo (del inflado a la térmica), títulos, retos y competiciones contra pilotos IA.
- **Equiparse**: 20 velas en 4 gamas explicadas por clase y nivel; arneses, paracaídas de reserva, ropa y accesorios para probar antes de comprar.
- **Ganar monedas**: en los senderos (vuelven a aparecer), monedas especiales y recompensas por trayectos a pie o en bici.
- **Música**: música lo-fi opcional en el juego (en Ajustes).
- **Accesible**: teclado, mando y ratón; texto del 100 al 150 %; francés, inglés y español.

![En vuelo](screenshots/02_vol.png)
![Bici](screenshots/03_velo.png)
![Monedas](screenshots/04_pieces.png)
![Instrumentos de vuelo](screenshots/05_hud.png)

## Descargar
Mac y Windows: **https://chmick.itch.io/chmickair**
El juego es gratuito y no está firmado: el primer arranque muestra un aviso. Ver [INSTALLATION.txt](INSTALLATION.txt) (Mac: menú Apple → Ajustes del Sistema → Privacidad y seguridad → *Abrir igualmente*; Windows: *Más información* → *Ejecutar de todas formas*).

## Controles (teclado)
| A pie | En vuelo |
|---|---|
| WASD / flechas: caminar, Mayús: correr | A / D: frenos, S: ambos, W: acelerador |
| E: extender la vela y despegar | Q / E: arnés, B: orejas |
| K: bici, M: mapa, Esc: menú | V: vista, N: GPS, M: mapa, H: interfaz |

## Desarrollo
- Unity 6000.5.8f1 (URP), proyecto en `unity/ChMickair/`.
- Simulación de vuelo en C# puro (`Assets/Scripts/Sim/`, sin UnityEngine), probada fuera de Unity con `dotnet test`.
- Solo assets procedurales o gratuitos (ver `docs/CREDITS.md`).

## Límites conocidos
La física de vuelo sigue mejorando — el estado actual y las medidas del banco de pruebas están anotados en `docs/CHANGELOG.md`.

## Prensa & identidad visual
Textos de página y tienda: [`docs/fr/fiche-itch.md`](docs/fr/fiche-itch.md) (FR) y [`docs/en/itch-page.md`](docs/en/itch-page.md) (EN). Logo (SVG maestro + 4 variantes + icono compacto), portada itch (630 × 500), vista previa social (1280 × 640) y pantallas de inicio generados por código en [`branding/`](branding/) (`tools/branding/generate_branding.py`, fuente Sora, colores de la carta gráfica) — la lista de publicación está en `docs/fr/promotion-plan.md`.

## Licencia
Código bajo GPL-3.0 o posterior (ver [LICENSE](LICENSE)). Assets: ver `docs/CREDITS.md`.

## Contribuir
Abre el proyecto en Unity 6000.5.8f1, lee `CLAUDE.md` y `docs/cahier-des-charges.md`, ejecuta las pruebas (`dotnet test sim-tests`, `sim-tests-world`, `sim-tests-flight`, `sim-tests-weather`, `sim-tests-missions`) y anota cada cambio en `docs/CHANGELOG.md`. Las pull requests son bienvenidas.
