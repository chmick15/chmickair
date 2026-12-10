# Musiques d'ambiance — « Ciel Bémol », « Vallée » et « Volt » (v27)

Les quatre ambiances du jeu ont été composées avec le client dans [Strudel](https://strudel.cc/workshop/getting-started/)
(live-coding, TidalCycles pour le navigateur), puis transcrites en synthèse procédurale C#
(`Assets/Scripts/Sim/Audio/AmbienceMusic.cs`) : **aucun fichier audio, aucune dépendance**.
Une cinquième pièce, « Volt » (rythmique, voir § dédié), validée par le client le 2026-12-09,
attend sa transcription.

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

## « Volt » — 124 BPM, La mineur (rythmique — speedfly, compétitions) ❓ usages à cadrer

Nouvelle pièce validée par le client le 2026-12-09 (« musique qui me plaît énormément »).
C'est une **mélodic techno** : une nouvelle famille, plus énergique que les quatre ambiances —
elle s'affranchit de la règle « trois à quatre éléments » (faite pour la discrétion en vol) au
profit d'un groove complet, réservé à des moments choisis. Même progression que « Vallée »
(**Am7 – Fmaj7 – C – G**, les accords du thème du titre) : les fondus croisés de 2 s entre pistes
restent cohérents tonellement.

Structure de la boucle (16 mesures, ≈ 31 s) : mélodie lointaine + nappe + arpège (intro) →
basse roulante + sub → beat complet (kick 4 temps, hats, clap) → texture de bruit montante →
lead de drop. Douze couches écrites modulo la boucle.

```javascript
setcpm(124/4)

// 1. DISTANT MELODY
$: note("a4@4 c5@2 b4@2 a4@8")
  .s("gm_epiano1")
  .lpf(sine.slow(32).range(250,1800))
  .room(.95)
  .delay(.7)
  .delaytime(.75)
  .delayfeedback(.55)
  .gain(.28)

// 2. ATMOSPHERIC PAD
$: chord("<Am7 Fmaj7 C G>")
  .dict("ireal")
  .voicing()
  .s("supersaw")
  .lpf(sine.slow(32).range(250,2200))
  .room(.95)
  .delay(.4)
  .gain(.16)

// 3. MELODIC ARPEGGIO
$: note("<a4 c5 e5 g5 e5 c5>")
  .s("triangle")
  .lpf(sine.slow(16).range(500,5000))
  .delay(.5)
  .delaytime(.375)
  .delayfeedback(.45)
  .room(.8)
  .gain(.16)

// 4. DEEP ROLLING BASS
$: note("<a1 a1 a1 a1 f1 f1 f1 f1 c2 c2 c2 c2 g1 g1 g1 g1>")
  .s("sawtooth")
  .lpf(180)
  .gain(.4)

// 5. SUB
$: note("<a0 f0 c1 g0>")
  .s("sine")
  .lpf(90)
  .gain(.55)

// 6. TECHNO KICK
$: s("bd*4")
  .lpf(120)
  .gain(.9)

// 7. CLOSED HATS
$: s("hh*8")
  .gain(.16)
  .lpf(10000)

// 8. OPEN HATS
$: s("~ oh ~ oh")
  .gain(.18)
  .room(.4)

// 9. CLAP
$: s("~ cp ~ cp")
  .room(.5)
  .gain(.22)

// 10. BUILD-UP PERCUSSION
$: s("~ [rim rim] ~ [rim rim]")
  .delay(.25)
  .gain(.2)

// 11. RISING NOISE-LIKE TEXTURE
$: s("white")
  .lpf(sine.slow(8).range(300,9000))
  .hpf(3000)
  .gain(.06)
  .room(.8)

// 12. DROP LEAD
$: note("<a4 e5 c5 b4 a4 g4 e5 c5>")
  .s("supersaw")
  .lpf(sine.slow(8).range(1200,9000))
  .room(.8)
  .delay(.3)
  .delayfeedback(.3)
  .gain(.3)
```

### Propositions d'intégration (à valider, non branchées)

- **P1 — Transcription C# (5ᵉ piste `"volt"` dans `AmbienceMusic.cs`)** — ~1–1,5 j :
  réutiliser la machinerie existante (rendu au premier besoin, cache, normalisation pic 0,45,
  événements modulo la boucle) et compléter les briques : kick techno 4 temps (`AddKick` actuel =
  temps 1 des Montées → version pitch-envelope 120→40 Hz), charleuses ouvertes/fermées et clap
  (synthèse bruit filtré, nouvelle brique), nappe supersaw (5–7 dents désaccordées, extension de
  `AddPad`), arpège triangle, basse sawtooth filtrée (variante de `AddBassBar`), mélodie épiano
  (= `AddThemeNote`), texture de bruit balayée (variante de `AddBreath`), lead supersaw (même
  brique que la nappe, une note à la fois). Le balayage de filtre `sine.slow` se traduit par un
  LFO lent sur la coupure (déjà le pattern des autres pistes).
- **P2 — Une seconde version comme les autres thèmes** : « Volt — Calme » (mêmes mesures,
  sans batterie ni clap — couches 6, 8, 9, 10, 12 retirées) pour pouvoir l'utiliser en vol sans
  beat, ou l'amener progressivement avant une manche. ❓ à confirmer.
- **P3 — Usages proposés (chantier 6, appels `SetTrack`)** : menu → « ciel-bemol » ; vol
  tranquille → « vallee » ; cross/vitesse → « vallee-montee » ; **speedfly (descente-vitesse et
  slalom) et manches de compétition en ligne → « volt »** — l'énergie colle aux disciplines où
  la performance est chronométrée. Alternatives possibles : écran d'accueil des compétitions,
  ou menu principal. ❓ à cadrer.
- **P4 — Mix** : niveau discret conservé (0,30 par défaut, réglage « Musique en vol » inchangé) ;
  option d'un cran au-dessus (0,40) pendant les manches chronométrées seulement. ❓ optionnel.
- **P5 — Perf** : 12 couches × ≈ 1,5 M d'échantillons (31 s à 48 kHz) rendues une fois puis
  mises en cache comme les autres pistes (~quelques secondes au premier besoin) — acceptable ;
  si besoin, rendre la piste en arrière-plan au chargement du menu compétitions.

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
