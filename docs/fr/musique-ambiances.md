# Musiques d'ambiance — « Ciel Bémol » et « Vallée » (v27)

Les quatre ambiances du jeu ont été composées avec le client dans [Strudel](https://strudel.cc/workshop/getting-started/)
(live-coding, TidalCycles pour le navigateur), puis transcrites en synthèse procédurale C#
(`Assets/Scripts/Sim/Audio/AmbienceMusic.cs`) : **aucun fichier audio, aucune dépendance**.

Règles de composition validées :

- au plus **trois à quatre éléments simultanés** (la densité était le problème des premières maquettes) ;
- **discrétion constante en vol** : aucune variation réactive au gameplay, la musique accompagne sans se faire remarquer ;
- filtres lents uniquement, aucune saturation ;
- deux mondes tonaux : **Si bémol mineur** (calme/menu) et **La mineur** (vol — les accords Am–F–C–G du thème du titre) ;
- chaque thème existe en **deux versions** : calme et « Montée » (même matière, pulsation douce en plus, nappe plus basse).

Les boucles font 16 mesures ; tous les événements sont écrits modulo la longueur de la boucle : la fin se raccorde au
début sans clic. Les maquettes Strudel ci-dessous servent de référence d'écoute et d'archive de composition.

## « Ciel Bémol » — 69 BPM, Si bémol mineur (menu, vol tranquille)

Demi-tempo de la référence Matrix (« Mona Lisa Overdrive », Juno Reactor). Piano électrique mélancolique, nappe,
basse, souffle du vent — pas de batterie.

```javascript
setcpm(69/4)

$: s("crackle").gain(.06)

$: cat(
  note("bb4@6 db5@2 f5@8"),
  note("ab4@6 c5@2 bb4@8")
).s("gm_epiano1").room(.8).delay(.4).delaytime(.375).delayfeedback(.3).gain(.55)

$: chord("<Bbm9 Gbmaj7 Dbmaj7 Gbm7>").dict("ireal").voicing()
  .s("supersaw").vowel("o")
  .lpf(sine.slow(16).range(500, 1000))
  .room(.9).gain(.22)

$: note("<bb1 gb1 db2 gb1>").s("sine").gain(.5)

$: s("noise").vowel("e").clip(.3).hpf(2000).gain(.05).slow(4)
```

## « Ciel Bémol — Montée » — 94 BPM

Même thème et même grille ; la nappe s'efface, une grosse caisse sourde pose le temps 1 et un arpège clairsemé
s'ajoute, très bas dans le mix.

```javascript
setcpm(94/4)

$: s("crackle").gain(.05)

$: s("bd ~ ~ ~").s("dr550_bd").gain(.30)

$: cat(
  note("bb4@6 db5@2 f5@8"),
  note("ab4@6 c5@2 bb4@8")
).s("gm_epiano1").room(.7).delay(.4).delaytime(.375).delayfeedback(.3).gain(.55)

$: chord("<Bbm9 Gbmaj7 Dbmaj7 Gbm7>").dict("ireal").voicing()
  .s("supersaw").vowel("o")
  .lpf(sine.slow(16).range(500, 1000))
  .room(.9).gain(.15)

$: note("<bb1 gb1 db2 gb1>").s("sine").gain(.5)

$: note("<[~ ~ ~ bb5] [~ ~ ~ gb5]>/2").s("triangle").gain(.18).room(.6)
```

## « Vallée » — 84 BPM, La mineur (vol)

Les accords du thème du titre (Am–F–C–G) ; thème chantant en quatre phrases, basse, et des claquements de rim
comme des pas du pilote. Discrétion totale en vol.

```javascript
setcpm(84/4)

$: cat(
  note("a4@4 c5@2 b4@2 a4@8"),
  note("e4@2 g4@2 a4@4 c5@8"),
  note("c5@2 b4@2 a4@2 g4@2 e4@8"),
  note("a4@4 ~@4 c5@2 b4@6")
).s("gm_epiano1").room(.7).delay(.4).delaytime(.375).delayfeedback(.3).gain(.55)

$: chord("<Am7 Fmaj7 C G>").dict("ireal").voicing()
  .s("supersaw").vowel("a")
  .lpf(sine.slow(16).range(600, 1200))
  .room(.8).gain(.25)

$: note("<a1 f1 c2 g1>").s("sine").gain(.55)

$: s("~ [rim rim]").vowel("e").gain(.20).delay(.25)
```

## « Vallée — Montée » — 104 BPM (cross, vitesse)

Même thème ; pulsation douce (temps 1 seulement), arpège une mesure sur deux, rim plus discret.

```javascript
setcpm(104/4)

$: s("bd ~ ~ ~").s("dr550_bd").gain(.32)

$: cat(
  note("a4@4 c5@2 b4@2 a4@8"),
  note("e4@2 g4@2 a4@4 c5@8"),
  note("c5@2 b4@2 a4@2 g4@2 e4@8"),
  note("a4@4 ~@4 c5@2 b4@6")
).s("gm_epiano1").room(.7).delay(.4).delaytime(.375).delayfeedback(.3).gain(.55)

$: chord("<Am7 Fmaj7 C G>").dict("ireal").voicing()
  .s("supersaw").vowel("a")
  .lpf(sine.slow(16).range(600, 1200))
  .room(.8).gain(.18)

$: note("<a1 f1 c2 g1>").s("sine").gain(.55)

$: note("<[~ ~ ~ e5] [~ ~ ~ c5]>/2").s("triangle").gain(.18).room(.6)

$: s("~ [rim rim]").vowel("e").gain(.15).delay(.25)
```

## Transcription C#

| Strudel | C# (`AmbienceMusic.cs`) |
|---|---|
| `setcpm(bpm/4)` | `BeatSamples(track) = round(48 000 · 60 / BPM)` |
| `chord(...).voicing()` | `ChordsBemol` / `ChordsVallee` + `AddPad` (deux voix désaccordées) |
| `note(...).s("gm_epiano1")` | `AddThemeNote` (sine + harmoniques douces, longue extinction) |
| `note(...).s("sine")` grave | `AddBassBar` (deux valeurs par mesure) |
| `s("bd ~ ~ ~")` | `AddKick` (versions Montée seulement, temps 1) |
| `s("~ [rim rim]")` | `AddTick` (versions Vallée) |
| `s("crackle")` / `s("noise")` lent | `AddBreath` (souffle, versions Ciel Bémol) |
| `.gain(...)` relatifs | amplitudes relatives puis normalisation au pic 0,45 |
| boucle infinie | 16 mesures, événements écrits modulo la boucle (`Put`) |

Lecture : `InGameMusic` (fondu croisé de 2 s entre deux `AudioSource`) ; `SetTrack("vallee")` par défaut.
