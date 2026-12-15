# Charte graphique Ch'Mickair — palette, typographie, tokens

Bloc 1 de l'identité visuelle (`docs/fr/logo-brief.md`, 2026-12-15). **Une seule source de vérité pour l'UI ET le logo** :
`unity/ChMickair/Assets/Scripts/Sim/Hud/BrandPalette.cs` (C# pur, sans UnityEngine). `UiTheme` (kit), `MenuPalette`,
`ItemStatuses` et le futur logo (bloc 2) en lisent les valeurs ; une couleur = **une ligne**.

Preuves : `sim-tests/BrandPaletteTests.cs` (contraste de 51 paires texte / fond, palette, dégradés, grille, chiffres tabulaires) ·
planche `docs/fr/preuves/2026-12-15-charte-graphique-planche.jpg` (générée par `python3 tools/branding/charte_board.py`, qui
lit `BrandPalette.cs` : pas de copie des hex).

![Planche de la charte](preuves/2026-12-15-charte-graphique-planche.jpg)

## 1. Explication

### 1.1 La règle 60 / 30 / 10

| Part | Famille | Couleurs | Où |
|---|---|---|---|
| **60 %** | Dominante : la **nuit** bleutée | Nuit, Abysse, Voile d'écran | Fonds, masses, panneaux, pages, voiles plein écran |
| **30 %** | Secondaire : l'**ardoise des crêtes** | Crête (± claire, sombre), Ardoise, Onglet, Brume | Cartes, boutons courants, onglets, la **voile** et les crêtes du logo |
| **10 %** | Accent : l'**or** | Or, Or profond, Or sourd (± clair), Or sur clair | **Événements** (pièce, réussite, record), **focus**, **détails** (titre de section, onglet choisi, interrupteur allumé) |
| rôle | **Action : teal** | Teal, Teal clair, Teal pressé, Teal profond | Le **bouton principal** (Commencer, Acheter, Équiper, Y aller…) |
| rôle | **Destructif : brique et rouge** | Brique, Rouge, Rouge profond, Rouge sur clair | Quitter, supprimer, vendre, perdre un vol |
| rôle | **États** | Succès, Avertissement, Danger, Alerte, Objectif (+ 2 fonds) | États et messages, jamais le décor |

Dégradés **doux** autorisés (deux arrêts proches d'une même famille, écart de luminance ≤ 0,25, texte lisible sur les deux arrêts,
testé) : Nuit (Abysse → Nuit), Crête (Crête claire → Crête, la « carte éclairée »), Or (Or → Or profond), Teal (Teal clair → Teal),
Neige (Neige → Touche).

### 1.2 Palette nommée

Ratios : contre **Nuit** `#05080B` (fond sombre), contre **Neige** `#F2F4F5` (fond clair), et du texte posé dessus (Encre / Blanc).
Seuil WCAG : **AA = 4,5:1**, **AAA = 7:1**. « (teinte) » : valeur donnée à un bouton UGUI, affichée plus sombre (voir § 3.3).

| | Nom | Hex | Famille | Usage | vs Nuit | vs Neige | Encre / Blanc dessus |
|---|---|---|---|---|---|---|---|
| ![](charte/pastilles/05080B.png) | **Nuit** | `#05080B` | 60 % | fond des panneaux (92 %) et du HUD (96 %) | 1,00 | 18,20 | 1,08 / 20,08 |
| ![](charte/pastilles/0E131A.png) | **Abysse** | `#0E131A` | 60 % | volet opaque, bas des dégradés de fond | 1,08 | 16,89 | 1,01 / 18,64 |
| ![](charte/pastilles/05080A.png) | **Voile d'écran** | `#05080A` | 60 % | voile plein écran derrière menu et dialogue (88 %) | 1,00 | 18,20 | 1,09 / 20,08 |
| ![](charte/pastilles/33404A.png) | **Crête** | `#33404A` | 30 % | carte au repos, masse secondaire | 1,89 | 9,65 | 1,74 / 10,64 |
| ![](charte/pastilles/475761.png) | **Crête claire** | `#475761` | 30 % | carte survolée | 2,68 | 6,79 | 2,47 / 7,49 |
| ![](charte/pastilles/1F262B.png) | **Crête sombre** | `#1F262B` | 30 % | carte pressée, piste | 1,31 | 13,89 | 1,21 / 15,32 |
| ![](charte/pastilles/8CA1AB.png) | **Ardoise** | `#8CA1AB` | 30 % | bouton courant (teinte) | 7,46 | 2,44 | 6,88 / 2,69 |
| ![](charte/pastilles/ADBFC7.png) | **Ardoise claire** | `#ADBFC7` | 30 % | bouton courant survolé (teinte) | 10,57 | 1,72 | 9,74 / 1,90 |
| ![](charte/pastilles/4C5C63.png) | **Ardoise pressée** | `#4C5C63` | 30 % | bouton courant pressé (teinte) | 2,89 | 6,31 | 2,66 / 6,96 |
| ![](charte/pastilles/6B808A.png) | **Onglet** | `#6B808A` | 30 % | onglet non choisi (teinte) | 4,86 | 3,75 | 4,48 / 4,13 |
| ![](charte/pastilles/C7D6E0.png) | **Brume** | `#C7D6E0` | 30 % | voile du logo sur sombre, ton neutre | 13,50 | 1,35 | 12,45 / 1,49 |
| ![](charte/pastilles/FFDB73.png) | **Or** | `#FFDB73` | 10 % | événement, titre de section, focus | 14,94 | 1,22 | 13,78 / 1,34 |
| ![](charte/pastilles/E6B842.png) | **Or profond** | `#E6B842` | 10 % | interrupteur allumé, aplat doré | 10,80 | 1,68 | 9,96 / 1,86 |
| ![](charte/pastilles/9E7A24.png) | **Or sourd** | `#9E7A24` | 10 % | onglet ou ligne choisis (texte encre) | 5,03 | 3,62 | 4,64 / 3,99 |
| ![](charte/pastilles/B89438.png) | **Or sourd clair** | `#B89438` | 10 % | onglet choisi survolé | 7,01 | 2,60 | 6,46 / 2,86 |
| ![](charte/pastilles/7A5A0E.png) | **Or sur clair** | `#7A5A0E` | 10 % | texte doré sur fond clair | 3,15 | 5,77 | 2,91 / 6,37 |
| ![](charte/pastilles/2BB8A8.png) | **Teal** | `#2BB8A8` | action | bouton principal (texte encre) | 8,15 | 2,23 | **7,51** / 2,46 |
| ![](charte/pastilles/5FD6C8.png) | **Teal clair** | `#5FD6C8` | action | bouton principal survolé | 11,41 | 1,59 | 10,52 / 1,76 |
| ![](charte/pastilles/1E9A8C.png) | **Teal pressé** | `#1E9A8C` | action | bouton principal pressé | 5,79 | 3,14 | 5,34 / 3,47 |
| ![](charte/pastilles/0B6E64.png) | **Teal profond** | `#0B6E64` | action | action ou logo sur fond clair | 3,28 | 5,55 | 3,02 / 6,12 |
| ![](charte/pastilles/9E4D47.png) | **Brique** | `#9E4D47` | destructif | bouton destructif au repos (teinte) | 3,45 | 5,28 | 3,18 / 5,82 |
| ![](charte/pastilles/C7332E.png) | **Rouge** | `#C7332E` | destructif | bouton destructif survolé | 3,77 | 4,83 | 3,47 / 5,33 |
| ![](charte/pastilles/731A1A.png) | **Rouge profond** | `#731A1A` | destructif | bouton destructif pressé | 1,81 | 10,06 | 1,67 / 11,10 |
| ![](charte/pastilles/B3261E.png) | **Rouge sur clair** | `#B3261E` | destructif | texte destructif sur fond clair | 3,07 | 5,92 | 2,83 / 6,54 |
| ![](charte/pastilles/FFFFFF.png) | **Blanc** | `#FFFFFF` | neutre | texte : 95 % principal, 80 % secondaire, 68 % atténué, 45 % désactivé ; filets 12-14 % | 20,08 | 1,10 | 18,51 / 1,00 |
| ![](charte/pastilles/121412.png) | **Encre** | `#121412` | neutre | texte sur or, teal et fonds clairs | 1,08 | 16,78 | 1,00 / 18,51 |
| ![](charte/pastilles/46525C.png) | **Encre douce** | `#46525C` | neutre | texte secondaire sur fond clair | 2,51 | 7,26 | 2,31 / 8,01 |
| ![](charte/pastilles/F2F4F5.png) | **Neige** | `#F2F4F5` | clair | fond clair (logo clair, documents) | 18,20 | 1,00 | 16,78 / 1,10 |
| ![](charte/pastilles/DBE0E3.png) | **Touche** | `#DBE0E3` | clair | touche de clavier, infobulle claire | 15,09 | 1,21 | 13,91 / 1,33 |
| ![](charte/pastilles/99FFB3.png) | **Succès** | `#99FFB3` | état | réussite, bon état, diagnostic | 16,55 | 1,10 | 15,26 / 1,21 |
| ![](charte/pastilles/FFBF73.png) | **Avertissement** | `#FFBF73` | état | attention, rappel | 12,38 | 1,47 | 11,42 / 1,62 |
| ![](charte/pastilles/FF8C80.png) | **Danger** | `#FF8C80` | état | échec, danger | 8,91 | 2,04 | 8,21 / 2,25 |
| ![](charte/pastilles/FF8C61.png) | **Alerte** | `#FF8C61` | état | alerte du HUD (chute, vent fort) | 8,77 | 2,07 | 8,09 / 2,29 |
| ![](charte/pastilles/8CE5FF.png) | **Objectif** | `#8CE5FF` | état | objectif de mission, leçon | 14,12 | 1,29 | 13,02 / 1,42 |
| ![](charte/pastilles/260A07.png) | **Fond d'alerte** | `#260A07` | état | fond d'un message d'alerte (96 %) | 1,08 | 16,86 | 1,00 / 18,60 |
| ![](charte/pastilles/08202A.png) | **Fond d'objectif** | `#08202A` | état | fond d'un message d'objectif (96 %) | 1,20 | 15,22 | 1,10 / 16,80 |

Les **neuf couleurs d'état de liste** (`ItemStatuses` : à faire, en cours, fait, à retenter, verrouillé, nouveau, conseillé, équipé,
possédé) restent celles du lot V33-LISIBILITE (sûres en protanopie, deutéranopie, tritanopie ; ≥ 4,5:1 sur carte, scène noire ou
blanche, avec simulation de daltonisme) : `ItemStatusTests` et `BrandPaletteTests.Etats_distincts_et_lisibles_dans_la_charte`
passent avec les fonds de la charte. « Équipé » = l'Or de la charte.

### 1.3 Contrastes prouvés (paires réelles, `BrandPaletteTests`)

Les fonds sont translucides : le contraste est calculé sur le fond **réel**, composé en espace linéaire (comme Unity) au-dessus de
scènes **bornes** : noire, **gris moyen** `#808080` (vallée ensoleillée, luminance 0,22) et **blanche** (neige plein cadre).
Menu = voile d'écran 88 % + panneau Nuit 92 % ; carte = menu + Crête 96 % ; HUD = Nuit 96 %. Boutons : couleur **affichée**
(image × teinte d'état, § 3.3). Ratio = le plus faible des scènes exigées.

| Paire (fond sombre) | Exigé | Ratio |
|---|---|---|
| Texte principal 95 % / menu | AAA | 16,17 |
| Texte secondaire 80 % / menu | AAA | 13,78 |
| Texte atténué 68 % / menu | AA | 11,86 |
| Or (titre, valeur) / menu | AAA | 12,63 |
| Teal (lien d'action) / menu | AA | 6,89 |
| Brume / menu | AAA | 11,41 |
| Succès · Avertissement · Danger / menu | AAA | 13,99 · 10,47 · 7,53 |
| Texte principal · atténué · Or / carte | AA | 10,31 · 7,67 · 8,04 |
| Encre / bouton principal teal : repos · survol · pressé | AAA · AAA · AA | 7,51 · 8,84 · 6,32 |
| Encre / focus or (affiché) | AAA | 10,99 |
| Encre / onglet choisi : repos · survol | AA | 4,64 · 5,46 |
| Texte principal / bouton courant : repos · survol | AA | 6,01 · 4,53 |
| Texte principal / onglet : repos · survol | AA | 10,82 · 8,86 |
| Texte principal / destructif : repos · survol | AA | 12,66 · 10,73 |
| **HUD** valeur blanche · or · succès · objectif · texte atténué (toutes scènes) | **AAA** | 10,87 · 8,48 · 9,39 · 8,01 · 12,06* |
| **HUD** avertissement · danger (scène ≤ gris moyen) | **AAA** | 10,64 · 7,65 |
| **HUD** avertissement · danger (neige plein cadre) | AA | 7,02 · 5,05 |
| **Message** d'alerte, texte alerte (scène ≤ gris moyen / neige) | **AAA** / AA | 7,08 / 4,77 |
| **Message** d'alerte · d'objectif, texte blanc | **AAA** | 10,42 · 9,83 |
| **Message** d'objectif, texte objectif | **AAA** | 7,24 |

\* texte atténué : AAA jusqu'au gris moyen, 8,06 (AA… et même AAA) sur la neige.

| Paire (fond clair) | Exigé | Ratio |
|---|---|---|
| Encre / Neige | AAA | 16,78 |
| Encre douce / Neige | AAA | 7,26 |
| Crête / Neige | AAA | 9,65 |
| Teal profond / Neige | AA | 5,55 |
| Or sur clair / Neige | AA | 5,77 |
| Rouge sur clair / Neige | AA | 5,92 |
| Encre / Touche · Brume · Or · Teal | AAA | 13,91 · 12,45 · 13,78 · 7,51 |
| Encre / Or profond | AA | 9,96 |
| Blanc / Teal profond | AA | 6,12 |

**Limite physique, assumée** : un texte rouge ou orangé ne peut pas atteindre 7:1 sur un fond translucide posé sur la neige
blanche (il faudrait un fond opaque à 98,5 %). Décision : fond du HUD à **96 %** (`HudAlpha`) — AAA jusqu'à une scène gris moyen
(le cas courant : vallée, forêt, ciel), **AA garanti** sur la neige, plus l'ombre portée du texte (`TextShadow`).

## 2. Typographie : Sora

| | |
|---|---|
| Police | **Sora** (The Sora Project Authors, 2019), github.com/sora-xor/sora-font, version 2.000 (`fonts/ttf/`) |
| Licence | **SIL Open Font License 1.1** — texte complet `unity/ChMickair/Assets/Fonts/Sora/OFL.txt` ; aucun nom réservé |
| Graisses (2) | **Regular** (texte, valeurs) et **Bold** (titres, boutons, logo) : `Sora-Regular.ttf`, `Sora-Bold.ttf` |
| TMP Font Assets | `Assets/Fonts/Sora/Resources/Sora UI SDF.asset` et `Sora Bold UI SDF.asset` : SDF, échantillonnage 90, marge 9, atlas 2048 **dynamique**, multi-atlas, pré-remplis des 220 caractères du jeu (strings.csv fr/en/es + littéraux C#) |
| Vrai gras | `Sora Bold UI SDF` = graisse 700 de `Sora UI SDF` : `<b>` et `FontStyles.Bold` prennent le vrai gras (plus de faux gras) ; même ombre (`UiKit.AddShadow`) |
| Repli | **LiberationSans UI SDF** (52 glyphes absents de Sora : flèches ←↑→↓↔, grec Δ α…, ●○■▲▼, ≈≠∞√, ─│) ; rien ne manque de plus qu'avant |
| Par défaut | `UiKit.Font` charge Sora en premier ; **TMP Settings** → police par défaut = Sora (tout texte TMP hors kit) |
| Régénérer | `tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.TmpSetup.CreateSoraFont` |

Échelle (inchangée, `UiTheme.Size`) : Display 34 · Title 26 · Heading 21 · Body 18 · Caption 18, × `MenuScale` 1,25 dans les menus,
× réglage « Taille du texte » 100 / 125 / 150 %. Sora est **~10 % plus large** que Liberation Sans (mesuré sur une phrase type) et a
un interlignage plus haut : le kit absorbe la différence (réduction automatique des textes `Shrinkable`, retour à la ligne, zones
défilantes) ; seule correction nécessaire : la valeur des sélecteurs (`UiKit.Picker`) reste sur une ligne réduite (jusqu'à 78 %) si elle y tient,
sinon passe sur deux lignes (`UiKit.Shrinkable(t, 0.78f, oneLine: true)`, `UiKit.Refit`), au lieu de déborder sur la flèche
(« Todos los niveles ▼ », boutique, espagnol). Captures : `preuves/2026-12-15-charte-sora-boutique-es.jpg`,
`preuves/2026-12-15-charte-sora-reglages-150.jpg`.

**Chiffres tabulaires** : Sora a la fonctionnalité OpenType `tnum` (glyphes `zero.tf`… à 676/1000 em) mais TextMesh Pro
n'applique pas les substitutions GSUB. Même rendu obtenu avec la balise TMP `<mspace=0.676em>` sur chaque suite de chiffres :
`Sim/Hud/TabularDigits.Wrap` (pur, testé, idempotent, respecte les balises), appliquée au vario (`VarioInstrument`), aux jauges
(`FlightGauges`), aux valeurs du GPS (`GpsDevice`) et à `UiKit.Num`. Pas de police monospace de repli nécessaire.

## 3. Tokens (une valeur = une ligne)

Valeurs dans `Sim/Hud/BrandPalette.cs` (`BrandPalette`, `BrandTokens`), exposées au kit par `Game/UI/Kit/UiTheme.cs`.

| Token | Valeur | `UiTheme` |
|---|---|---|
| Espacements (grille de 8) | 8 / 16 / 32 | `Space.Tight` / `Default` / `Section` |
| Rayon unique | **12 px** (boutons, cartes, panneaux, pastilles) | `Radius` (= `RadiusControl` = `RadiusPanel`) ; sprite `UiKit.Rounded` |
| Barre d'accent | 4 px | `AccentBar` |
| Contour de focus | 3 px, blanc 95 % | `FocusWidth` (`UiKit.FocusFrame`) |
| Contour d'un message du HUD | 2 px | `OutlineWidth` (`PlayHud`) |
| Ombre du texte | décalage 0,6, dilatation 0,4, noir 75 % | `TextShadow`, `TextShadowOffset`, `TextShadowDilate` |
| Ombre d'un panneau (bloc 3) | décalage 8, flou 16, noir 35 % | `PanelShadowOffset`, `PanelShadowBlur` |
| Plaque sous un texte sur la scène | noir 62 %, marges 8 × 4 | `Backing`, `BackingPadX`, `BackingPadY` |
| Cible minimale | 40 px | `TargetMin` |
| Opacités | panneau 92 %, HUD 96 %, voile 88 %, carte 96 % | `Panel`, `HudFill`, `Scrim`, `CardIdle` |
| Chiffres tabulaires | 0,676 em | `BrandTokens.TabularEm` |

Couleurs du kit (`UiTheme`) : `Panel`, `PanelSolid` (Abysse), `Scrim`, `HudFill`, `PanelEdge`, `Rule`, `Inset`, `Track`,
`Text{Primary,Secondary,Muted,Disabled}`, `Ink`, `Accent`, `AccentDeep`, `Focus`, `Action` (teal), `Tone{Info,Success,Alert,Objective,Neutral}`,
`AlertFill`, `ObjectiveFill`, `Surface*`, `Card*`, `KeyCap`, `Primary*` (teal), `Danger*`, `Ghost*`, `TabOn*`, `TabOff*`, `State*`.
Les anciennes couleurs de `UiKit` (`Gold`, `Soft`, `Muted`, `Cyan`, `Warm`, `PanelColor`, `FocusFill`, `Primary*`, `Danger*`,
`InsetFill`, `LineColor`, `SwitchOn`, `BackingColor`) sont devenues des **alias** de ces tokens.

### 3.3 Piège : la couleur d'un bouton est multipliée

`UiKit.Tint` met la même teinte sur l'image et sur l'état « repos » : Unity les **multiplie** en linéaire, la couleur s'affiche « au
carré ». Pour afficher exactement une couleur de la charte (bouton principal teal, onglet choisi or sourd), passer par
`UiTheme.ForTint` (racine carrée). `BrandPalette.Shown(image, teinte)` reproduit ce calcul : les ratios des boutons ci-dessus sont
ceux de l'écran.

## 4. Usages permis et interdits

**Permis**
- Fond, masses : Nuit / Abysse (60 %). Cartes, boutons courants, onglets, voile et crêtes du logo : famille Crête / Ardoise / Brume (30 %).
- **Or** : un événement (pièce gagnée, réussite, record, nouveau), le focus clavier/manette, un titre de section, l'onglet ou la ligne choisis, un interrupteur allumé, une valeur importante (prix).
- **Teal** : **un** bouton principal par écran ou par fiche, texte **encre**.
- **Brique → rouge** : action qui quitte, détruit, vend ou fait perdre un vol ; texte blanc.
- États : texte, icône, barre ou fond de message — **toujours** avec une icône ou un libellé.
- Dégradés doux de la liste § 1.1 (deux arrêts d'une même famille).

**Interdits**
- ❌ L'or sur un bouton d'action (l'or n'est jamais « clique ici ») ; ❌ le teal pour un événement ou une décoration.
- ❌ Le rouge pour autre chose qu'un destructif ou un état danger/alerte ; ❌ une couleur d'état en décor.
- ❌ Plus d'un bouton principal teal par écran ; ❌ plus d'un accent or « fort » (aplat) par zone.
- ❌ Un texte blanc sur Or, Teal, Brume, Neige ou Touche (contraste < 2,5) ; ❌ l'Or, le Teal ou la Brume comme texte sur fond clair (utiliser Or sur clair, Teal profond, Encre douce).
- ❌ Un texte sous 4,5:1 ; ❌ un texte du HUD sans fond `HudFill` (ou plaque `Backing`) ni ombre ; ❌ un fond HUD sous 96 % pour un message d'alerte.
- ❌ Une couleur seule pour porter une information (daltonisme) ; ❌ une couleur écrite en dur dans un écran (`new Color(…)`, `<color=#…>`) : passer par `UiTheme`.
- ❌ Un dégradé entre deux familles (or → teal, nuit → rouge…) ; ❌ un dégradé sur lequel le texte passe sous son niveau.
- ❌ Une 3e graisse, une autre police (hors repli LiberationSans automatique), de l'italique ou du faux gras.
- ❌ Un rayon autre que 12 px, un espacement hors 8 / 16 / 32 (sauf bordures fines 1 à 4 px).

## 5. Pratique

```csharp
using ChMickair.Game.UI.Kit;
// Bouton principal : teal, texte encre, tout le reste vient du kit.
var go = Widgets.Button(parent, Loc.Get("SHOP_BUY"), Role.Primary, TL, TL, pos, size, Buy, TextSize.Body);
// Titre de section : or (détail), corps : blanc 80 %.
Widgets.Text(parent, "Titre", Loc.Get("MENU_SOUND"), TextSize.Heading, TL, TL, pos, size, TextAlignmentOptions.Left, UiTheme.Accent);
// Valeur d'instrument : chiffres tabulaires.
UiKit.SetText(label, TabularDigits.Wrap(UiKit.Dec(vz, 1) + " m/s"));
// Texte riche coloré : jamais un hex en dur.
string ok = "<color=" + BrandPalette.ToHex(BrandPalette.Success) + ">" + txt + "</color>";
```

## 6. Exercice

1. Ajoute à `BrandPalette.Pairs()` la paire « Texte secondaire / carte » (blanc 80 % sur `CardBg`, AA) et lance
   `dotnet test sim-tests --filter BrandPaletteTests`. Quel ratio obtiens-tu ?
2. Change `HudAlpha` à 0,92 et relance les tests : quelles paires tombent, et pourquoi (§ 1.3) ? Remets 0,96.
3. Choisis la couleur d'un bouton « Vendre » dans la boutique, puis d'un badge « +12 pièces » : justifie avec § 4.

## 7. Remplacé dans ce bloc / laissé au bloc 3

**Remplacé** (sans changement de mise en page) : `UiTheme` lit `BrandPalette` ; alias `UiKit` (or unique `#FFDB73` au lieu de deux ors
voisins, cyan = Objectif, chaud = Alerte, panneau = Nuit, bouton principal vert → **teal**, destructif = brique de la charte) ;
`MainMenu`/`MissionsMenu` `PanelBase` → `PanelSolid` ; voiles d'écran de `MainMenu`, `MainMenu.Dialogs`, `TitleScreen` → `Scrim` ;
`PlayHud` (teinte et fonds d'alerte/objectif → tokens à 96 %, rappel PTV → `StateWarning`, contour → `OutlineWidth`) ; `MissionHud`
(succès, danger, mesure) ; `MissionController` (porte validée) ; `BulletinText` (hex du titre et des risques lus dans la charte) ;
ombre de texte, focus, rayon, plaque `Backed` → tokens.

**Laissé au bloc 3 (refonte des composants)** — valeurs à brancher sur les tokens en redessinant :
- ~~`UiKit.ButtonIdle/High/Press`, `SwitchOff`, `CardFill`, `disabledColor`~~ : traités au bloc 3 (§ 11).
- ~~`RegionMap`, `MapScreen`, `VarioInstrument`, `FlightGauges`, `GpsDevice`, `MainMenu.Dialogs`, `ShopWindow`, champ de `PilotCreation`~~ : traités aux lots 2 et 3 du bloc 3 (§ 11). Reste : `MissionScene` (portes, cibles), `GearPreview`, `VirtualKeyboard`, `TitleScreen` (colonne), `PlayHud.Messages` / `.Vol` / `.Marche` (fonds de bulles, pistes), `MissionHud.Todo` (deux gris « à faire » différents).
- Tailles de police littérales (16, 17, 15, 24, 20…) dans `GpsDevice`, `VirtualKeyboard`, `PlayHud*`, `MissionHud`, `ApproachPanel` → `UiTheme.Size` ; marges et écarts littéraux hors grille (gap 3, 4, 5, 6 ; marges 10, 14, 18, 36) → `Space`.
- Inventaire complet (fichier:ligne) : rapport du sous-agent du 2026-12-15, résumé dans `docs/CHANGELOG.md`.

## 8. Pour le bloc 2 (logo)

- **Fond sombre** : Nuit `#05080B` (ou dégradé Abysse → Nuit) ; silhouette du pilote et sellette en **Brume** `#C7D6E0` ou Blanc ;
  voile (30 %) en **Crête** `#33404A` / Ardoise `#8CA1AB` ; **un détail or** `#FFDB73` (10 % : liseré de la voile, visière) ;
  nom « Ch'Mickair » en **Sora Bold** blanc ; slogan « SABÍA QUE VOLARÍA » en **Sora Regular**, petites capitales espacées, Brume.
- **Fond clair** : Neige `#F2F4F5` ; silhouette Encre `#121412`, voile Crête, détail **Or sur clair** `#7A5A0E` (ou Or profond `#E6B842` en aplat ≥ 3:1 seulement pour une forme, jamais un texte), slogan Encre douce `#46525C`.
- **Monochrome** : Encre sur Neige / Blanc sur Nuit. **Accent inversé** : fond Teal profond `#0B6E64`, silhouette Blanc, détail Or.
- Teal `#2BB8A8` : réservé à l'action — pas dans le logo (sauf variante « accent inversé », sur Teal profond).
- Une seule source : lire les hex dans `BrandPalette.cs` (le script de la planche montre comment) ; la police : `unity/ChMickair/Assets/Fonts/Sora/`.

## 9. Logo (bloc 2, 2026-12-15)

Généré par une commande : `python3 tools/branding/generate_branding.py` (`--proofs` : planches de preuve). Couleurs lues dans
`BrandPalette.cs`, texte en Sora **converti en tracés** (aucune police requise pour afficher les SVG). Fichiers dans `branding/`.

**Symbole** : pilote de **dos**, flat géométrique — casque intégral (coque ronde, nuque basse, bande centrale détachée par deux
fentes = le détail or), buste en V aux épaules larges, bras levés aux commandes le long des élévateurs, **sellette** séparée du
buste par la fente de la ventrale ; voile **basse et large** (largeur ≈ 3 × hauteur, stabilos compris) à caissons et stabilos, suspentes en **deux V**
vers deux élévateurs. Ce qui le distingue d'un parachute : arc aplati et non dôme, caissons, stabilos, deux faisceaux de suspentes.
Proposition retenue « P2 portrait » parmi 3 (`docs/fr/preuves/2026-12-15-logo-propositions.jpg`) : pilote au premier plan, seule
à garder casque + bande or + arc lisibles à 32 px.

| Fichier | Usage |
|---|---|
| `logo-sombre.svg` (**maître**) | horizontal, fond Abysse → Nuit : symbole à gauche, « Ch'Mickair » Sora Bold Blanc, « SABÍA QUE VOLARÍA » Sora Regular espacé (0,26 em) Brume, aligné sur la largeur du nom |
| `logo-clair.svg` | fond Neige : pilote Encre, voile Crête, détail Or sur clair, slogan Encre douce |
| `logo-mono-encre.svg` / `logo-mono-blanc.svg` | une seule encre (Encre sur Neige / Blanc sur Nuit) ; le détail devient une fente |
| `logo-inverse.svg` | accent inversé : fond Teal profond, silhouette Blanc, détail Or (seul endroit où le teal entre dans le logo) |
| `logo-empile-sombre.svg` | symbole au-dessus du nom (formats carrés : pochette itch) |
| `symbole.svg`, `symbole-compact.svg` | symbole seul ; **compacte** = 5 caissons, 1 suspente épaisse par côté, casque plus grand : icônes, favicon, Unity |
| PNG | `icone-32/64/128/512.png`, `logo-sombre-1200.png`, `logo-clair-1200.png`, `itch-cover-630x500.png`, `github-social-1280x640.png`, `splash-1600x900.png`, `splash-21x9-2520x1080.png` ; `Assets/Branding/icon.png` (1024) + `PlayerIcon.icns` |

**Zone de protection** : 0,3 × la hauteur du symbole sur chaque côté (≈ le diamètre du casque) — déjà incluse dans les SVG.
Écart symbole → nom : 0,16 × la hauteur du symbole.

**Tailles minimales** : compacte 16 px (favicon), conseillée ≥ 32 px ; horizontale 64 px de haut (zone comprise), slogan lisible
dès 96 px — en dessous, la compacte. Preuve : `docs/fr/preuves/2026-12-15-logo-lisibilite.jpg`.

**Contrastes** (`2026-12-15-logo-contrastes.jpg`, calcul WCAG) : texte ≥ 4,5:1, formes ≥ 3:1 — Blanc/Nuit 20,08, Brume/Nuit 13,50,
Ardoise/Nuit 7,46 (Abysse 6,92), Or/Nuit 14,94 ; Encre/Neige 16,78, Crête/Neige 9,65, Encre douce/Neige 7,26, Or sur clair/Neige
5,77 ; Blanc/Teal profond 6,12, Or/Teal profond 4,56. L'or touche le FOND grâce aux fentes (Or/Brume = 1,1 seulement : ne jamais
coller la bande or à la coque).

**Interdits** : déformer (étirer, incliner), recolorer hors de ces variantes, teal ailleurs que dans la variante inversée, plus d'un
détail or, ombres / contours / dégradés ajoutés sur le symbole, poser la version sombre sur fond clair (ou l'inverse), poser le logo
sur une photo chargée sans voile Nuit (≥ 60 %), réécrire le nom dans une autre police, traduire le slogan, retirer les fentes du
casque, remplacer l'arc par un dôme (parachute), descendre sous les tailles minimales.

**Branchements faits (bloc 4)** : titre (logo horizontal transparent `branding/logo-sombre-transparent-1200.png`, 560 px de large en 1920 × 1080,
sur le montage), chargement (logo 520 px + montage + voile Nuit), en-tête du menu pause (72 px de haut, ≥ 64 px zone comprise), splash Unity
(symbole du jeu 2 s, puis logo Unity obligatoire en Personal ; `BrandSplashSetup`). Le montage (`Assets/Branding/Resources/Branding/montage-*.jpg`)
se régénère par `BrandMontageCaptures.Run` ; le logo transparent par `generate_branding.py`. Bouton principal = teal (`Role.Primary`),
l'or reste l'événement et le focus. **Non fait** : favicon du lecteur WebGL (aucun gabarit `Assets/WebGLTemplates` ; à créer avec
`icone-32.png` / `symbole-compact.svg` si l'export Web Unity est repris) ; icône Godot historique `game/icon.svg` (inchangée).

## 10. Menus (bloc 5, 2026-12-15)

Les six onglets du menu pause (Aller à, Défis, Équipement, Météo, Pilotage, Réglages) gardent leur structure, leur navigation chaînée et leurs
densités ; ils sont passés aux tokens de la charte (plus aucune couleur littérale visible : pied = `TextSecondary`, rangées d'équipement =
`GhostHigh` / `GhostPress`).

**Vignettes d'onglets** (`Sim/Hud/TabVignettes.cs`, rastérisées par `Game/UI/Kit/TabVignetteArt.cs`) : pictogrammes vectoriels dessinés par le code
(aucun fichier image, rien à créditer), dans la famille du symbole du logo — voile basse, pilote, **un seul détail or** (jamais un aplat : ≤ 15 % de la
surface, testé). Posées sur une pastille Nuit de 28 px à gauche du libellé : lisibles onglet choisi (or sourd) ou non (ardoise), formes ≥ 3:1 sur la pastille.

| Onglet | Vignette | Détail or |
|---|---|---|
| Aller à | montagne (deux crêtes, calotte neigeuse) | le soleil |
| Défis | trophée | l'étoile de la coupe |
| Équipement | voile à caissons, suspentes en V, pilote | le liseré du bord d'attaque |
| Météo | nuage devant un soleil | le soleil |
| Pilotage | cadran d'instrument | l'aiguille |
| Réglages | trois curseurs | la poignée en cours |

**Équipement** : chaque ligne montre la **vignette 3D de l'article dans son coloris** (`GearThumbs`, celle de la boutique), 40 px à 100 % (36 px de
ligne, 28 px de vignette à 125 / 150 %) au lieu d'un carré de couleur de 22 px ; la couleur de l'article tient la place le temps du rendu. Le cache
est vidé quand l'équipement change. Corrections de lisibilité 125 / 150 % : vues et nom de l'article sur une seule ligne, badge « Équipé » sans
recouvrement, fiche non rognée, légende d'aperçu sans l'envergure (déjà dans la fiche).

**Aide du pied contextuelle** : une ligne par onglet (touches utiles à cet onglet), une seule ligne, version courte à 125 / 150 % — voir `ui-navigation.md` § 6.

Preuves : `preuves/2026-12-15-menus-{aller,defis,equipement,meteo,pilotage,reglages}.jpg` (FR, 100 %). Tests : `sim-tests/MenuBlock5Tests.cs`.

## 11. Composants (bloc 3, 2026-12-15)

Tout passe par la fabrique `UiKit` / `Kit.Widgets` : aucun écran n'a été réécrit à la main.

| Composant | Repos | Survol / focus | Pressé | Désactivé |
|---|---|---|---|---|
| Bouton courant | ardoise (`SurfaceIdle`, affichée ≈ `#4C5C63`) + dégradé doux | `SurfaceHigh` ; focus clavier = or + cadre blanc 3 px | `SurfacePress` | fond `DisabledFill` `#38434B`, libellé Brume 85 % |
| Bouton principal | teal (texte encre, plat) | `TealHigh` | `TealPress` | idem (plus de teal sombre sous encre) |
| Carte de liste | `CardIdle` + dégradé | `CardHigh` | `CardPress` | idem |
| Interrupteur | piste `SwitchOff` `#566872` / or | focus de la ligne | | |
| Curseur | piste `Track`, niveau or, poignée blanche | cadre de focus | | |
| Barre de défilement | piste blanc 10 %, poignée Brume 75 % | | | |
| Champ de texte | fond noir 42 % | cadre de focus (comme un bouton) | | |

**Dégradés** : aucun sprite ni texture ; `UiKit.SoftGradientFx` (effet de maillage) assombrit le BAS d'un fond sombre de 16 % (`BrandPalette.GradientBottom`
0,84). Le haut reste la valeur de la charte : les contrastes prouvés valent donc au plus clair. **Interdit** : dégradé sur un fond clair ou texte
encre (focus or, onglet choisi, bouton principal restent à plat : leur 4,6:1 ne doit pas baisser) ; dégradé hors du haut vers le bas ; animation (aucune
n'est ajoutée : la réduction des animations n'a rien à couvrir). `UiKit.Soften(graphic)` l'ajoute avant `FocusFrame` (le contour de focus ne le reçoit pas).

**Désactivé lisible** (`UiKit.DisabledStyle`) : fond et libellé posés tels quels (et non une teinte multipliée). Changer `interactable` d'un bouton du kit
passe par `UiKit.SetInteractable` (appliqué tout de suite, y compris en capture d'éditeur) ; le groupe d'une fenêtre ne l'éteint pas (les dialogues ouverts
gardent leurs boutons). `UiKit.ButtonIdle/High/Press` = valeurs À L'ÉCRAN, pour les fonds posés tels quels (clavier virtuel).

Mesures : paires ajoutées à `BrandPaletteTests` (texte désactivé / fond désactivé AA ; interrupteur éteint 1,5:1 / carte, bouton / piste 3:1 ; dégradé 0,8 à 0,9).

### 11.1 Lots 2 et 3 : dialogues, champs, instruments, carte (2026-12-15)

Valeurs dans `Sim/Hud/InstrumentPalette.cs` (pur, testé), conversion en `Color` dans `Game/UI/Kit/InstrumentTheme.cs`.

- **Dialogues** (`MainMenu.DialogPanel`) : « carte éclairée » (fond `CardIdle` opaque, dégradé doux), titre or + filet, **petite vignette** de 32 px en haut à droite
  (`TabVignetteArt`, même famille que les onglets : Quitter = montagne, Sauvegarde / Affichage / Question = curseurs, Glossaire = cadran, En ligne = trophée),
  le titre se raccourcit pour ne jamais passer dessous. Boutons : principal teal, destructif brique, courant ardoise (rôles du kit, inchangés). Paires « Dialogue : … / carte ».
- **Champ de texte** (`Widgets.FieldSkin`) : contour fin 1 px Brume 45 % + fond Nuit 80 % (dans le champ lui-même : aucune mise en page ni masquage à surveiller) ;
  texte AAA, indice AA (paires « Champ »). Cadre de focus inchangé.
- **Jauges du HUD** (`FlightGauges`) : plaque = fond HUD **96 %** (au lieu de noir à 50 %) : AA prouvé sur la neige (paires « HUD : … »). Niveau = Objectif, accélérateur = Or,
  texte = `TextPrimary` / `TextMuted` / `StateWarning`, piste blanc 20 % (décor : la valeur est écrite en chiffres).
- **GPS** : plaque 96 %, bon / mauvais / montée = `StateSuccess` / `StateDanger` / `Accent` (l'information reste aussi écrite : texte, signe), libellés `TextSecondary`.
  Corrigé au passage : les libellés des champs (FINESSE AIR…) avaient disparu depuis Sora (cadre de 20 px ramené à 16 par la grille de 8, trop bas pour la ligne de la police) ; cadre de 24 px.
- **Vario LCD** (`VarioInstrument`) : garde son look d'écran. **Exception documentée** : le verre `#BDC4B8` (gris-vert de LCD réel) est le seul neutre hors charte ; encre = `Ink`,
  descente = `RedDeep` (6,2:1), coque = `RidgeLow`, liseré = `Night`. Paires « Vario LCD ».
- **Boutique** : les 20 `Color.white` des fiches → `TextPrimary` ; silhouette de repli → Brume atténuée. (Les teintes des coloris d'articles sont des données de produit, pas des couleurs d'interface.)
- **Carte M** (`MapScreen`, `RegionMap`) : fond Nuit 97 %, curseur et repère = Objectif, échelle et marques = `TextPrimary` / blanc, sélection = anneau et texte Or,
  halos sombres = Nuit 60 %, trace du vol montée / descente = Succès / Danger, câble = Rouge. **Exceptions cartographiques** (restent spécifiques, la forme de l'icône et la légende portent aussi le sens) :
  le relief (eau, prairie, roche, neige), le fond de vue (`0,12 0,14 0,12`) et les teintes catégorielles des repères (`MapColors` : pilote, personnage, maison, école, arrêt, hameau, village, atterrissage, sommet, décollage, pièce spéciale, thermique),
  qui doivent rester distinctes entre elles et du terrain.
- Mesures : paires ajoutées à `BrandPaletteTests` (`Composants_bloc3_lots2_3_paires_lisibles`, 19 paires).

**Reste** : tailles de police et marges littérales (§ 7) ; `MissionScene`, `GearPreview`, `VirtualKeyboard`, `PlayHud.Messages / .Vol / .Marche`, `MissionHud.Todo` ;
`HudOverlapCheck` « Stats × VentBoussole » à 125 / 150 % (HUD de jeu, constaté avant le bloc 5).
