<p align="center"><img src="screenshots/00_icone.png" width="128" alt="Ch'Mickair"></p>

# Ch'Mickair — Hike & Fly

**English** · [Français](README.fr.md) · [Español](README.es.md)

A free paragliding "Hike & Fly" simulator: hike up to the take-off, lay out your wing, inflate, launch and climb in thermals above a fictional alpine valley. Progress from flight school to licences, missions and competitions.

![Title screen](screenshots/01_titre.png)

## Features
- **Hike, ride, fly**: trails, bike, shuttle and cable car, then free flight over a large valley.
- **Learn**: flight school (inflation to thermalling), licences, challenges and competitions against AI pilots.
- **Gear up**: 12 wings in 4 ranges explained by class and level; harnesses, reserve, clothing and accessories you can try on before buying.
- **Earn coins**: on trails (they come back), special coins, trips on foot or by bike, and time spent walking, cycling or flying.
- **Music**: optional light lo-fi soundtrack in game.
- **Accessible**: keyboard, gamepad and mouse; text size 100–150 %; French, English, Spanish.

![In flight](screenshots/02_vol.png)
![Bike](screenshots/03_velo.png)
![Coins](screenshots/04_pieces.png)
![Flight HUD](screenshots/05_hud.png)

## Download
Mac and Windows: **https://chmick.itch.io/chmickair**
The game is free and unsigned: the first launch shows a security warning. See [INSTALLATION.txt](INSTALLATION.txt) (Mac: System Settings → Privacy & Security → *Open Anyway*; Windows: *More info* → *Run anyway*).

## Controls (keyboard)
| On foot | In flight |
|---|---|
| WASD / arrows: walk, Shift: run | A / D: brakes, S: both, W: speed bar |
| E: lay out the wing and take off | Q / E: weight shift, B: big ears |
| K: bike, M: map, Esc: menu | V: view, N: GPS, M: map, H: interface |

## Development
- Unity 6000.5.8f1 (URP), project in `unity/ChMickair/`.
- Pure C# flight simulation (`Assets/Scripts/Sim/`, no UnityEngine), tested outside Unity with `dotnet test`.
- Procedural or free assets only (see `docs/CREDITS.md`).

## Known limits
Flight physics still being refined (spiral too steep on two small wings, 50 % turn slightly slow).

## License
Code under GPL-3.0-or-later (see [LICENSE](LICENSE)). Assets: see `docs/CREDITS.md`.

## Contributing
Open the project in Unity 6000.5.8f1, read `CLAUDE.md` and `docs/cahier-des-charges.md`, run the tests (`dotnet test sim-tests`, `sim-tests-world`, `sim-tests-flight`, `sim-tests-weather`, `sim-tests-missions`), and record every change in `docs/CHANGELOG.md`. Pull requests welcome.
