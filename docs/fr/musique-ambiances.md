# Musiques d'ambiance — « Ciel Bémol », « Vallée », « Volt », « Veridis Futura » et « Dale Tiempo al Tiempo » (v27)

Les quatre ambiances du jeu ont été composées avec le client dans [Strudel](https://strudel.cc/workshop/getting-started/)
(live-coding, TidalCycles pour le navigateur), puis transcrites en synthèse procédurale C#
(`Assets/Scripts/Sim/Audio/AmbienceMusic.cs`) : **aucun fichier audio, aucune dépendance**.
Une cinquième pièce, « Volt » (rythmique, voir § dédié), une sixième, « Veridis Futura »
(longue forme pour le multijoueur), validées par le client le 2026-12-09, et une septième,
« Dale Tiempo al Tiempo » (progressive house cinématique, 2026-12-10), attendent leur
transcription (« Dale » et « Veridis Futura » sont transcrites depuis le 2026-12-14, voir leurs §).

Règles de composition validées :

- au plus **trois à quatre éléments simultanés** (la densité était le problème des premières maquettes) ;
- **discrétion constante en vol** : aucune variation réactive au gameplay, la musique accompagne sans se faire remarquer ;
- filtres lents uniquement, aucune saturation ;
- deux mondes tonaux : **Si bémol mineur** (calme/menu) et **La mineur** (vol — les accords Am–F–C–G du thème du titre) ;
- chaque thème existe en **deux versions** : calme et « Montée » (même matière, pulsation douce en plus, nappe plus basse).

Les quatre ambiances sont des boucles de 16 mesures ; « Veridis Futura » (160 mesures) et
« Dale Tiempo al Tiempo » (84 mesures) sont des longues formes — voir leurs §. Tous les
événements sont écrits modulo la longueur de la boucle : la fin se raccorde au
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

## « Volt » — 124 BPM, La mineur (rythmique — speedfly, compétitions) ✅

> **Statut (2026-12-14) — ✅ transcrite, à écouter.** Piste `"volt"` jouable par `InGameMusic.SetTrack("volt")`, **rendue par blocs** dans
> `Sim/Audio/VoltMusic.cs` (même architecture que « Dale » ; flux commun `Game/Audio/BlockStreamer.cs`). Branchée par le routage :
> speedfly (Cometa) et manches de compétition → « volt » (plus de repli « vallee-montee »). **Mix** : 0,30 par défaut, **0,40 pendant une
> manche de compétition** (`MusicRouter.LevelFor`, rejoint en ≈ 2 s, retour à 0,30 à la fin). Choix : (1) 16 mesures (30,97 s) en
> **2 blocs de 8 mesures** (≈ 6 Mo stéréo), bloc suivant rendu en tâche de fond (≈ 0,5 s mesuré) ; (2) structure : intro 0-3 (épiano, nappe,
> arpège), basse + sub 4-7, beat 8-11 (kick, charleys, clap, texture, cliquetis dès 10), drop 12-15 (lead supersaw) ; (3) `sine.slow(32)`
> ramené à 16 mesures (les autres balayages gardent leur période) pour que la boucle se raccorde ; (4) nappe et lead = 5 dents de scie
> désaccordées de ±18 cents, kick à hauteur 120 → 40 Hz, basse en synthèse additive (passe-bas 180 Hz), épiano = fondamental + octave +
> partiel « tine » ; (5) échelles par famille : sub à 0,35 (ses fondamentales, 17 à 24 Hz, sont presque inaudibles), basse 0,6, kick 1,3.
> Mesures : crête 0,403, RMS 0,094, énergie intro 0,056 → montée 0,084 → beat 0,110 → drop 0,112. **À écouter en jeu** : équilibre
> kick/basse/nappe, longueur des queues (épiano à 0,95 de « room »), et si le niveau 0,40 en manche est bien « un cran au-dessus ».
> « Volt — Calme » : toujours reportée.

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

### Intégration (décisions actées le 2026-12-09)

- **✅ Nom** : « Volt » conservé.
- **P1 — Transcription C# (5ᵉ piste `"volt"` dans `AmbienceMusic.cs`)** — ~1–1,5 j :
  réutiliser la machinerie existante (rendu au premier besoin, cache, normalisation pic 0,45,
  événements modulo la boucle) et compléter les briques : kick techno 4 temps (`AddKick` actuel =
  temps 1 des Montées → version pitch-envelope 120→40 Hz), charleuses ouvertes/fermées et clap
  (synthèse bruit filtré, nouvelle brique), nappe supersaw (5–7 dents désaccordées, extension de
  `AddPad`), arpège triangle, basse sawtooth filtrée (variante de `AddBassBar`), mélodie épiano
  (= `AddThemeNote`), texture de bruit balayée (variante de `AddBreath`), lead supersaw (même
  brique que la nappe, une note à la fois). Le balayage de filtre `sine.slow` se traduit par un
  LFO lent sur la coupure (déjà le pattern des autres pistes).
- **P2 — ❓ reste ouverte** : une seconde version « Volt — Calme » (mêmes mesures, sans batterie
  ni clap — couches 6, 8, 9, 10, 12 retirées) pour l'utiliser en vol sans beat.
- **✅ Usages (chantier 6, appels `SetTrack`)** : menu → « ciel-bemol » ; vol tranquille →
  « vallee » ; cross/vitesse → « vallee-montee » ; **speedfly (descente-vitesse et slalom) et
  manches de compétition en ligne → « volt »**.
- **✅ Mix** : niveau discret conservé (0,30 par défaut, réglage « Musique en vol » inchangé) ;
  **un cran au-dessus (0,40) pendant les manches chronométrées** — acté par le client.
- **✅ Décision client du 2026-12-14 (« je n'entends pas les nouvelles musiques »)** : *rotation au menu* (une piste différente à
  chaque ouverture du menu pause : ciel-bemol, veridis, dale, volt ; `MusicRotation` dans `Sim/Audio/MusicRotation.cs`, rang mémorisé
  d'une session à l'autre ; en mode Automatique seulement) ; *musique allumée par défaut* à 0,50 (clé `cm.gmusic2`, l'ancienne
  clé `cm.gmusic` éteinte explicitement est respectée : `MusicChoice.MusicOn`) ; *choix de la piste* dans Réglages > Son
  (« Automatique » ou une des 6 pistes ; clé `cm.gmusictrack` ; `MusicContext.Forced` prime sur toutes les règles, changement
  immédiat sans délai). Aperçu : dans l'onglet Réglages, musique allumée, c'est `InGameMusic` qui joue la piste (le générique
  `TitleMusic` ne joue que musique éteinte ; `MusicPolicy.ForOptionsMusic(titre, réglages, musiqueAllumée)`, jamais relancé au
  changement de volume). *WebGL* : le bloc 0 d'une piste par blocs est encore rendu de façon synchrone sur le fil principal au
  premier `SetTrack` (≈ 0,6 s) ; non corrigé (le fil audio Web n'a pas de tâche de fond) — à surveiller à l'écoute.
- **P5 — Perf** : 12 couches × ≈ 1,5 M d'échantillons (31 s à 48 kHz) rendues une fois puis
  mises en cache comme les autres pistes (~quelques secondes au premier besoin) — acceptable ;
  si besoin, rendre la piste en arrière-plan au chargement du menu compétitions.

## « Veridis Futura » — 124 BPM, 160 mesures (longue forme — multijoueur) ✅ usage

> **Statut (2026-12-14) — ✅ transcrite, à écouter.** Piste `"veridis"` jouable par `InGameMusic.SetTrack("veridis")` (fondu croisé 2 s),
> ajoutée à `MusicTracks.Available` : le lobby multijoueur (`MusicContext.MultiLobby`) joue « veridis » au lieu du repli « ciel-bemol ».
> Le multijoueur n'est pas encore branché (l'indicateur de lobby est prêt). Moteur : `Sim/Audio/VeridisMusic.cs`, même architecture que
> « Volt » et « Dale » (rendu par blocs avec queues, bouclage 160 → 0, déterministe, sans allocation, limiteur tanh 0,45) ; flux
> `Game/Audio/VeridisStreamer.cs` (générique `BlockStreamer`). Choix : (1) **10 blocs de 16 mesures** (≈ 31 s, ≈ 11 Mo stéréo, deux en
> mémoire) et non 32 : 32 mesures coûtaient ≈ 1,2 s de CPU en moyenne, 1,6 s au drop (> budget 1,5 s) ; 16 mesures : ≈ 0,57 s en moyenne,
> 0,8 s au pire (machine chargée) ; (2) dix couches transcrites section par section (intro 0-31, build 32-63, break 64-79 et 80-95,
> drop 96-127, sortie 128-159) avec les gains, coupures et réverbs de la maquette ; (3) **chœur robotique** = synthèse additive à deux
> formants (voyelles a/o/e qui tournent par mesure), **basse french touch** = scie filtrée 2 pôles + saturation tanh (`distort`), nappe
> à 3 scies désaccordées par note (coût) ; (4) les balayages `sine.slow(4/8/16)` divisent 160 : filtre sans saut au raccord ;
> (5) niveaux mesurés : crête 0,426, RMS 0,100 (« dale » 0,105, « volt » 0,094) ; énergie par section : intro 0,028 · build 0,109 · break 1
> 0,059 · break 2 0,122 · drop 0,137 · sortie 0,095. Tests `sim-tests/VeridisMusicTests.cs` (catégorie `V34Veridis`). À écouter : le
> chœur (timbre), la basse du drop (saturation), la nappe (3 scies au lieu de 5).

Sixième pièce, validée par le client le 2026-12-09 (« pour le mode multijoueur »). Toujours en
La mineur sur **Am7 – Fmaj7 – C – G**, mais en **longue forme** : `arrange` déroule **5 blocs de
32 mesures** (intro → build → break 16+16 → drop → sortie), ≈ **5 min 10 s** au total. Nouveaux
caractères : basse **french touch** (sawtooth + `distort`), **chœur robotique** (`gm_voice_oohs`
avec voyelles), montées de filtre synchronisées aux blocs. La structure dynamique (calme →
montée → drop → résolution) épouse celle d'une manche en ligne : salle d'attente tranquille,
compte à rebours qui monte, manche tendue, fin qui retombe.

```javascript
setcpm(124/4)

// ====================================
// VERIDIS FUTURA
// 124 BPM - 160 MEASURES
// Am - F - C - G
// ====================================

// HARMONIC FOUNDATION
const harmony = chord("<Am7 Fmaj7 C G>")
  .dict("ireal")
  .voicing();

// INTRO / BUILD / BREAK / DROP

// 1. MAIN PIANO MELODY
$: arrange(
  [32, note("a4@4 c5@2 b4@2 a4@8")
    .s("gm_epiano1").lpf(650).room(.95)
    .delay(.7).gain(.25)],
  [32, note("a4@4 c5@2 b4@2 a4@8")
    .s("gm_epiano1").lpf(1400).room(.8)
    .delay(.5).gain(.3)],
  [16, note("a4@4 c5@2 b4@2 a4@8")
    .s("gm_epiano1").lpf(1200).room(1)
    .delay(.8).gain(.3)],
  [16, note("a4@4 c5@2 b4@2 a4@8")
    .s("gm_epiano1").room(.8).gain(.3)],
  [32, note("a4@4 c5@2 b4@2 a4@8")
    .s("gm_epiano1").room(.65).gain(.22)],
  [32, note("a4@4 c5@2 b4@2 a4@8")
    .s("gm_epiano1").lpf(900).room(.9).gain(.2)]
)

// 2. ANALOG SYNTH PAD
$: arrange(
  [32, harmony.s("supersaw")
    .lpf(450).room(1).gain(.12)],
  [32, harmony.s("supersaw")
    .lpf(sine.slow(16).range(500,1800))
    .room(.9).gain(.16)],
  [16, harmony.s("supersaw")
    .lpf(900).room(1).gain(.13)],
  [16, harmony.s("supersaw")
    .lpf(sine.slow(4).range(500,5000))
    .room(.8).gain(.2)],
  [32, harmony.s("supersaw")
    .lpf(sine.slow(8).range(1800,8000))
    .room(.65).gain(.24)],
  [32, harmony.s("supersaw")
    .lpf(1200).room(1).gain(.13)]
)

// 3. ROBOTIC CHOIR
$: arrange(
  [32, silence],
  [32, note("a3 ~ e4 ~")
    .s("gm_voice_oohs").vowel("a")
    .room(1).delay(.6).gain(.09)],
  [16, note("a3 ~ e4 ~")
    .s("gm_voice_oohs").vowel("<a o e>")
    .room(1).delay(.8).gain(.17)],
  [16, note("a3 e4 g4 ~")
    .s("gm_voice_oohs").vowel("<a e o>")
    .room(.9).gain(.2)],
  [32, note("<a3 e4 c4 g4>")
    .s("gm_voice_oohs").vowel("<a e o>")
    .room(.8).gain(.12)],
  [32, silence]
)

// 4. FRENCH TOUCH BASS
$: arrange(
  [32, silence],
  [32, note("<a2 f2 c3 g2> [~ e3] <a2 f2 c3 g2> [e2 ~]")
    .s("sawtooth").lpf(350)
    .gain(.3)],
  [16, silence],
  [16, note("<a2 f2 c3 g2>")
    .s("sawtooth").lpf(500).gain(.25)],
  [32, note("<a2 f2 c3 g2> [~ e3] <a2 f2 c3 g2> [e2 ~]")
    .s("sawtooth").lpf(1400)
    .distort(.2).gain(.4)],
  [32, note("<a2 f2 c3 g2>")
    .s("sawtooth").lpf(450).gain(.25)]
)

// 5. SUB BASS
$: arrange(
  [32, silence],
  [32, note("<a1 f1 c2 g1>")
    .s("sine").lpf(100).gain(.5)],
  [16, silence],
  [16, note("<a1 f1 c2 g1>")
    .s("sine").gain(.55)],
  [32, note("<a1 f1 c2 g1>")
    .s("sine").gain(.7)],
  [32, note("<a1 f1 c2 g1>")
    .s("sine").gain(.45)]
)

// 6. KICK
$: arrange(
  [32, silence],
  [32, s("bd*4").gain(.8)],
  [16, silence],
  [16, s("bd*4").gain(.85)],
  [32, s("bd*4").gain(1)],
  [32, s("bd*4").gain(.7)]
)

// 7. HI HATS
$: arrange(
  [32, silence],
  [32, s("hh*4").gain(.12)],
  [16, silence],
  [16, s("hh*8").gain(.2)],
  [32, s("hh*8").gain(.23)],
  [32, s("hh*4").gain(.12)]
)

// 8. FRENCH TOUCH PERCUSSION
$: arrange(
  [32, silence],
  [32, s("~ cp ~ cp").gain(.16)],
  [16, silence],
  [16, s("~ cp ~ cp").gain(.25)],
  [32, s("~ cp ~ cp").gain(.3)],
  [32, s("~ cp ~ cp").gain(.16)]
)

// 9. MELODIC ARPEGGIO
$: arrange(
  [32, silence],
  [32, note("a4 c5 e5 g5")
    .s("triangle").lpf(1200)
    .delay(.4).room(.7).gain(.12)],
  [16, silence],
  [16, note("a4 c5 e5 g5")
    .s("triangle").lpf(sine.slow(4).range(1000,6000))
    .delay(.5).gain(.17)],
  [32, note("a4 c5 e5 g5 e5 c5")
    .s("triangle").lpf(6000)
    .delay(.4).room(.7).gain(.2)],
  [32, silence]
)

// 10. DROP LEAD
$: arrange(
  [32, silence],
  [32, silence],
  [16, silence],
  [16, silence],
  [32, note("<a4 e5 c5 b4 a4 g4 e5 c5>")
    .s("supersaw")
    .lpf(sine.slow(8).range(1800,8000))
    .room(.7).delay(.3)
    .distort(.15).gain(.3)],
  [32, note("<a4 e5 c5 b4 a4 g4 e5 c5>")
    .s("supersaw")
    .lpf(2500).room(.8)
    .delay(.3).gain(.22)]
)
```

### Propositions d'intégration (non branchées)

- **P1 — Transcription C# (6ᵉ piste `"veridis"` dans `AmbienceMusic.cs`)** — ~1,5–2 j :
  mêmes briques que « Volt » (kick 4 temps, hats, clap, nappe supersaw, arpège triangle, lead,
  épiano) plus trois nouvelles : **chœur robotique** (forme d'onde voix filtrée avec morphing de
  voyelle — approximation : synthèse formant simple ou voix sawtooth + band-pass mobile),
  **basse french touch** (sawtooth + saturation douce `distort(.2)`, nouvelle brique de
  distorsion), et **arrangement long forme** (tableau de sections `[longueur, contenu]` :
  événements écrits par bloc avec gains/filtres propres, boucle globale de 160 mesures).
- **P2 — Usages (chantier 6)** : ✅ **acté (2026-12-10)** — **lobby multijoueur et salle
d'attente → "veridis"** (la forme longue habille l'attente, la montée coïncide avec le compte
à rebours) ; **manches multijoueur → "dale"** (décision client) ; compétitions en ligne →
"volt".
- **P3 — Perf (⚠️ à traiter, contrairement à Volt)** : 160 mesures ≈ 310 s à 48 kHz =
  ≈ 14,9 M d'échantillons par couche — **pas de rendu intégral par couche en mémoire**
  (≈ 600 Mo en float). Proposition : rendu **par blocs de 32 mesures** (≈ 12 Mo mono par bloc),
  lecture séquentielle avec rendu en tâche de fond du bloc suivant et libération du bloc passé ;
  pour les manches, boucle restreinte au bloc « drop » (32 mesures ≈ 62 s, ≈ 12 Mo). Les
  sections silencieuses d'une couche ne se rendent pas du tout.
- **P4 — Mix** : même politique que Volt — discret par défaut, 0,40 pendant les manches
  chronométrées (✅ acté).

## « Dale Tiempo al Tiempo » — 124 BPM, 84 mesures (progressive house cinématique) — usage ✅ manches multijoueur

> **Statut (2026-12-14) — ✅ transcrite, à écouter.** Piste `"dale"` jouable par `InGameMusic.SetTrack("dale")` (fondu croisé 2 s),
> **rendue par blocs** dans `Sim/Audio/DaleMusic.cs` (pas dans `AmbienceMusic.cs` : la piste est stéréo et ne boucle pas comme
> les autres). Le multijoueur n'est pas encore branché : aucune manche n'appelle `"dale"` pour l'instant (indicateur
> `ValleyBootstrap.MusicMultiRound`, prêt). Choix : (1) **7 blocs de 12 mesures** (≈ 23 s, ≈ 9 Mo stéréo), le bloc suivant rendu en tâche
> de fond (`Game/Audio/DaleStreamer.cs`, clip en flux, 2 blocs en mémoire, ≈ 0,6 s de calcul par bloc mesuré) ; (2) positions
> arrondies depuis le temps exact (124 BPM sans dérive, 84 mesures = 162,58 s) ; (3) chaque son porte sa queue (release, délais,
> « room ») et un bloc rend les 6 mesures précédentes : le rendu est **identique quel que soit le découpage** (testé) et la boucle
> 84 → 0 est continue ; (4) briques nouvelles : enveloppes attack/release sur les accords (2 à 6 mesures), **pan animé**
> `sine.slow(n).range(a,b)` sur mid bass, cliquetis et shakers (équi-puissance), shaker (bruit passe-haut) ; supersaw = 3 dents de scie
> désaccordées de ±12 cents ; `room` = grappe de 6 échos courts, `delay` = 3 répétitions à 3/4 de temps (≈ 363 ms) ; (5) limiteur
> doux (tanh, plafond 0,45) : jamais d'écrêtage. Mesures : crête 0,427, RMS 0,105, saut maximal entre deux échantillons 0,33
> (attaques de bruit des percussions). **À écouter en jeu** : équilibre des couches (échelles par famille dans `KindScale`),
> longueur des queues, niveau face aux autres pistes (le mix à 0,40 en manche est en place avec « Volt », à valider à l'écoute).

Septième pièce, validée par le client le 2026-12-10. Toujours en La mineur, sur
**Am7 – Fmaj7 – Cmaj7 – G6**, mais en **progressive house cinématique** à deux drops :
84 mesures ≈ **2 min 43 s** déroulées en 9 sections — intro 4 → build 12 → premier drop 16 →
breakdown 8 → fragments mélodiques 8 → pré-drop 4 → second drop 16 → outro 8 → atmosphère
finale 8. Douze couches dont **trois briques nouvelles** face aux autres pièces :

- **pan stéréo animé** (`.pan(sine.slow(n).range(.3,.7))`) sur la mid bass, le cliquetis et les shakers ;
- **enveloppes lentes attack/release** sur les accords (2 à 6 mesures) au lieu de nappes tenues ;
- **shaker** (`s("sh")`, bruit filtré) et **arpège « cristal »** en sine pure.

Le thème principal (triangle, motif « a4 c5 e5 g5 … ») est posé dès l'intro, revenu en
fragments au breakdown, varié au second drop — même logique d'identité mélodique que les
autres pièces.

```javascript
setcpm(124/4)

// ==========================================
// DALE TIEMPO AL TIEMPO — V7
// Progressive House / Cinematic Electronic
// 124 BPM — A minor — 84 cycles
//
// 0-4   Intro
// 4-16  Build-up
// 16-32 First drop
// 32-40 Breakdown
// 40-48 Melodic fragments
// 48-52 Pre-drop
// 52-68 Second drop
// 68-76 Outro
// 76-84 Final atmosphere
// ==========================================


// ==========================================
// 1. HARMONIE — SOCLE DU MORCEAU
// ==========================================

$: arrange(
  [4, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("triangle").lpf(700).attack(2).release(4).gain(.10)],

  [12, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("supersaw").lpf(1200).attack(2).release(4).gain(.14)],

  [16, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("supersaw").lpf(1800).attack(1).release(3).gain(.19)],

  [8, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("triangle").lpf(750).attack(3).release(5).gain(.09)],

  [8, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("triangle").lpf(1100).attack(2).release(4).gain(.12)],

  [4, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("supersaw").lpf(1700).attack(1).release(3).gain(.15)],

  [16, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("supersaw").lpf(2400).attack(1).release(3).gain(.23)],

  [8, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("triangle").lpf(1100).attack(3).release(5).gain(.11)],

  [8, chord("<Am7 Fmaj7 Cmaj7 G6>").voicing()
    .s("triangle").lpf(650).attack(4).release(6).gain(.08)]
)


// ==========================================
// 2. THEME PRINCIPAL — IDENTITE MELODIQUE
// ==========================================

$: arrange(

  // Intro : thème dès le départ
  [4, note("a4 c5 e5 g5 e5 d5 c5 e5")
    .slow(2)
    .s("triangle").lpf(2600)
    .delay(.25).room(.3).gain(.17)],

  // Build : thème original complet
  [12, note("a4 c5 e5 g5 e5 d5 c5 e5 g5 e5 d5 c5 b4 d5 g5 e5")
    .slow(4)
    .s("triangle").lpf(2800)
    .delay(.25).room(.3).gain(.19)],

  // Premier drop : thème affirmé
  [16, note("a4 c5 e5 g5 e5 d5 c5 e5 g5 e5 d5 c5 b4 d5 g5 e5")
    .slow(4)
    .s("triangle").lpf(3400)
    .delay(.22).room(.3).gain(.24)],

  // Breakdown : retrait du thème
  [8, silence],

  // Fragments : on reconnaît le thème
  [8, note("a4 ~ c5 ~ e5 ~ g5 ~ e5 ~ d5 ~ c5 ~ e5 ~")
    .slow(4)
    .s("triangle").lpf(2500)
    .delay(.35).room(.45).gain(.15)],

  // Préparation du retour
  [4, note("b4 d5 e5 g5")
    .slow(2)
    .s("triangle").lpf(3000)
    .delay(.3).room(.4).gain(.19)],

  // Second drop : retour + variation émotionnelle
  [16, note("a4 c5 e5 g5 a5 g5 e5 d5 c5 e5 g5 e5 d5 c5 b4 a4")
    .slow(4)
    .s("triangle").lpf(3800)
    .delay(.25).room(.35).gain(.27)],

  // Outro : retour au motif original
  [8, note("a4 c5 e5 g5 e5 d5 c5 e5")
    .slow(2)
    .s("triangle").lpf(2400)
    .delay(.4).room(.5).gain(.14)],

  [8, note("a4 ~ e5 ~ c5 ~ a4 ~")
    .slow(2)
    .s("triangle").lpf(1800)
    .delay(.5).room(.6).gain(.09)]
)


// ==========================================
// 3. MELODIE DE REPONSE — RESPIRATION
// ==========================================

$: arrange(
  [4, silence],
  [12, silence],

  [16, note("~ ~ e5 ~ g5 ~ e5 ~ d5 ~ c5 ~ b4 ~ d5 ~")
    .slow(4)
    .s("sine").lpf(3500).room(.4).gain(.065)],

  [8, note("e5 ~ ~ ~ g5 ~ ~ ~ e5 ~ ~ ~ d5 ~ ~ ~")
    .slow(4)
    .s("sine").lpf(3000).room(.5).gain(.055)],

  [8, note("~ ~ e5 ~ g5 ~ a5 ~ g5 ~ e5 ~ d5 ~ c5 ~")
    .slow(4)
    .s("sine").lpf(3600).room(.5).gain(.075)],

  [4, note("e5 ~ g5 ~")
    .slow(2)
    .s("sine").lpf(4000).room(.4).gain(.08)],

  [16, note("e5 ~ g5 ~ a5 ~ g5 ~ e5 ~ d5 ~ c5 ~ b4 ~")
    .slow(4)
    .s("sine").lpf(4200).delay(.3).room(.4).gain(.105)],

  [8, note("e5 ~ g5 ~ e5 ~ d5 ~")
    .slow(2)
    .s("sine").lpf(3000).room(.5).gain(.065)],

  [8, silence]
)


// ==========================================
// 4. COUCHE AIGUE — OUVERTURE EMOTIONNELLE
// ==========================================

$: arrange(
  [4, silence],
  [12, silence],
  [16, silence],
  [8, silence],
  [8, silence],
  [4, silence],

  [16, note("a5 ~ c6 ~ e6 ~ g6 ~ e6 ~ d6 ~ c6 ~ b5 ~")
    .slow(4)
    .s("sine").lpf(5200)
    .delay(.3).room(.5).gain(.07)],

  [8, note("a5 ~ e6 ~ c6 ~ a5 ~")
    .slow(2)
    .s("sine").lpf(4500)
    .delay(.4).room(.6).gain(.055)],

  [8, silence]
)


// ==========================================
// 5. SUB BASS — CENTRE
// ==========================================

$: arrange(
  [4, silence],

  [12, note("a1 ~ ~ ~ f1 ~ ~ ~ c2 ~ ~ ~ g1 ~ ~ ~")
    .s("sine").lpf(120).gain(.22)],

  [16, note("a1 ~ a1 ~ f1 ~ f1 ~ c2 ~ c2 ~ g1 ~ g1 ~")
    .s("sine").lpf(120).gain(.31)],

  [8, note("a1 ~ ~ ~ f1 ~ ~ ~ c2 ~ ~ ~ g1 ~ ~ ~")
    .s("sine").lpf(120).gain(.18)],

  [8, note("a1 ~ ~ ~ f1 ~ ~ ~ c2 ~ ~ ~ g1 ~ ~ ~")
    .s("sine").lpf(120).gain(.22)],

  [4, note("a1 ~ f1 ~")
    .s("sine").lpf(120).gain(.24)],

  [16, note("a1 ~ a1 ~ f1 ~ f1 ~ c2 ~ c2 ~ g1 ~ g1 ~")
    .s("sine").lpf(120).gain(.34)],

  [8, note("a1 ~ ~ ~ f1 ~ ~ ~ c2 ~ ~ ~ g1 ~ ~ ~")
    .s("sine").lpf(120).gain(.18)],

  [8, note("a1 ~ ~ ~ f1 ~ ~ ~ c2 ~ ~ ~ g1 ~ ~ ~")
    .s("sine").lpf(120).gain(.12)]
)


// ==========================================
// 6. MID BASS — REBOND + STEREO
// ==========================================

$: arrange(
  [4, silence],

  [12, note("a2 ~ a2 ~ f2 ~ f2 ~ c3 ~ c3 ~ g2 ~ g2 ~")
    .s("triangle").lpf(350).gain(.075)
    .pan(sine.slow(8).range(.35,.65))],

  [16, note("a2 ~ a2 a2 f2 ~ f2 ~ c3 ~ c3 c3 g2 ~ g2 ~")
    .s("triangle").lpf(450).gain(.12)
    .pan(sine.slow(6).range(.3,.7))],

  [8, silence],

  [8, note("a2 ~ a2 ~ f2 ~ f2 ~ c3 ~ c3 ~ g2 ~ g2 ~")
    .s("triangle").lpf(320).gain(.065)
    .pan(sine.slow(8).range(.4,.6))],

  [4, note("a2 ~ f2 ~ c3 ~ g2 ~")
    .s("triangle").lpf(400).gain(.08)
    .pan(sine.slow(4).range(.35,.65))],

  [16, note("a2 ~ a2 a2 f2 ~ f2 f2 c3 ~ c3 c3 g2 ~ g2 g2")
    .s("triangle").lpf(520).gain(.15)
    .pan(sine.slow(4).range(.3,.7))],

  [8, note("a2 ~ a2 ~ f2 ~ f2 ~ c3 ~ c3 ~ g2 ~ g2 ~")
    .s("triangle").lpf(350).gain(.075)
    .pan(sine.slow(8).range(.35,.65))],

  [8, silence]
)


// ==========================================
// 7. KICK — PROGRESSION DYNAMIQUE
// ==========================================

$: arrange(
  [4, s("bd ~ ~ ~").gain(.35)],

  [12, s("bd ~ ~ ~ bd ~ ~ ~").gain(.48)],

  [16, s("bd ~ ~ ~ bd ~ ~ ~").gain(.75)],

  [8, silence],

  [8, s("bd ~ ~ ~").gain(.35)],

  [4, s("bd ~ ~ ~").gain(.48)],

  [16, s("bd ~ ~ ~ bd ~ ~ ~").gain(.86)],

  [8, s("bd ~ ~ ~").gain(.35)],

  [8, silence]
)


// ==========================================
// 8. CLAP
// ==========================================

$: arrange(
  [4, silence],
  [12, s("~ cp ~ cp").gain(.14)],
  [16, s("~ cp ~ cp").gain(.26)],
  [8, silence],
  [8, s("~ cp ~ cp").gain(.10)],
  [4, s("~ cp ~ cp").gain(.16)],
  [16, s("~ cp ~ cp").gain(.31)],
  [8, s("~ cp ~ cp").gain(.12)],
  [8, silence]
)


// ==========================================
// 9. HI HATS
// ==========================================

$: arrange(
  [4, s("~ hh ~ hh").gain(.045)],
  [12, s("hh*4").gain(.075)],
  [16, s("hh*8").gain(.12)],
  [8, s("hh*4").gain(.045)],
  [8, s("hh*4").gain(.065)],
  [4, s("hh*8").gain(.08)],
  [16, s("hh*8").gain(.15)],
  [8, s("hh*4").gain(.06)],
  [8, silence]
)


// ==========================================
// 10. CRYSTAL ARPEGGIO
// ==========================================

$: arrange(
  [4, note("a5 ~ e5 ~")
    .s("sine").delay(.3).room(.5).gain(.045)],

  [12, note("a5 e5 c6 e5")
    .slow(2).s("sine").delay(.3).room(.5).gain(.06)],

  [16, note("a5 e5 c6 e5 g5 d5 b5 d5")
    .slow(2).s("sine").delay(.3).room(.5).gain(.085)],

  [8, note("a5 ~ e5 ~ c6 ~ e5 ~")
    .s("sine").delay(.4).room(.6).gain(.045)],

  [8, note("a5 ~ e5 ~ c6 ~ e5 ~")
    .s("sine").delay(.4).room(.6).gain(.06)],

  [4, note("e5 g5 a5 c6")
    .s("sine").delay(.3).room(.5).gain(.075)],

  [16, note("a5 e5 c6 e5 g5 d5 b5 d5")
    .slow(2).s("sine").delay(.25).room(.5).gain(.10)],

  [8, note("a5 ~ e5 ~ c6 ~ e5 ~")
    .s("sine").delay(.4).room(.6).gain(.055)],

  [8, note("a5 ~ e5 ~")
    .s("sine").delay(.5).room(.6).gain(.035)]
)


// ==========================================
// 11. CLIQUETIS — TEXTURE SENSORIELLE
// ==========================================

$: arrange(
  [4, silence],
  [12, silence],
  [16, silence],

  [8, s("~ rim ~ ~ rim ~ rim ~")
    .gain(.12).pan(sine.slow(3))],

  [8, s("~ rim ~ rim ~ ~ rim ~")
    .gain(.14).pan(sine.slow(2))],

  [4, s("~ rim ~ rim ~ ~ rim ~")
    .gain(.12).pan(sine.slow(2))],

  [16, s("~ rim ~ [rim rim] ~ rim ~ rim")
    .gain(.17).pan(sine.slow(3))],

  [8, s("~ rim ~ ~ rim ~ ~ ~")
    .gain(.075).pan(sine.slow(4))],

  [8, silence]
)


// ==========================================
// 12. TAPOTEMENTS — SHAKERS
// ==========================================

$: arrange(
  [4, silence],
  [12, silence],
  [16, silence],

  [8, s("~ sh ~ ~ sh ~ ~ sh")
    .gain(.065).pan(sine.slow(4))],

  [8, s("~ sh ~ sh ~ ~ sh ~")
    .gain(.085).pan(sine.slow(3))],

  [4, s("~ sh ~ sh ~ sh ~ sh")
    .gain(.10).pan(sine.slow(3))],

  [16, s("sh*8")
    .gain(".25 .5 .2 .4 .3 .6 .2 .4")
    .pan(sine.slow(5))],

  [8, s("~ sh ~ sh ~ ~ sh ~")
    .gain(.075).pan(sine.slow(4))],

  [8, silence]
)
```

### Propositions d'intégration (non branchées)

- **P1 — Transcription C# (7ᵉ piste `"dale"` dans `AmbienceMusic.cs`)** — ~1,5–2 j : briques de
  « Volt » (kick, clap, hats, nappe supersaw, arpège, lead, épiano) plus **trois nouvelles** :
  **enveloppes attack/release lentes** (extension de `AddPad` — montée/descente du gain sur
  plusieurs mesures), **pan stéréo animé** (nouvelle brique — LFO lent sur la balance, la
  machinerie actuelle rend en mono), **shaker** (bruit court passe-haut, variante des
  charleuses). Le `rim` existe déjà (`AddTick`, versions Vallée) ; l'arrangement long se code
  comme « Veridis » (tableau de sections `[longueur, contenu]`, boucle globale de 84 mesures,
  segments silencieux non rendus).
- **P2 — Usages ✅ (acté le 2026-12-10)** : la forme progressive (build → drop → breakdown →
  drop) épouse le déroulé d'une manche : **manches multijoueur → "dale"** (décision client,
  remplace la recommandation provisoire « volt »). Le lobby reste sur « veridis », les
  compétitions en ligne sur « volt ».
- **P3 — Perf (⚠️ même politique que « Veridis »)** : 84 mesures ≈ 163 s ≈ 7,8 M d'échantillons
  par couche (≈ 31 Mo en float) — **pas de rendu intégral** (≈ 375 Mo pour 12 couches) :
  rendu **par blocs** (16 mesures ≈ 6 Mo mono, rendu en tâche de fond du bloc suivant,
  libération du bloc passé) ; sections silencieuses non rendues.
- **P4 — Mix** : même politique que Volt/Veridis — discret par défaut, 0,40 pendant les
  manches chronométrées.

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
| `.pan(sine.slow(n))` (« Dale », « Veridis » non) | **brique nouvelle** — LFO lent sur la balance stéréo (la machinerie actuelle rend en mono) |
| `.attack(x).release(y)` sur accords (« Dale ») | **brique nouvelle** — enveloppe lente de gain sur plusieurs mesures (extension de `AddPad`) |
| `s("sh")` shaker (« Dale ») | **brique nouvelle** — bruit court passe-haut (variante des charleuses) |
| boucle infinie | 16 mesures, événements écrits modulo la boucle (`Put`) |

Lecture : `InGameMusic` (fondu croisé de 2 s entre deux `AudioSource`) ; `SetTrack("vallee")` par défaut.
