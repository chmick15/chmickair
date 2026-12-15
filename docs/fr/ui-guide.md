# Guide de l'interface (UI/UX) — Ch'Mickair

Statut : **lot final livré** : lots 0 à 10 livrés, statut par lot au § « Statut final par lot » (§ 8). Phase 1 : **phase 1 livrée** (audit, kit commun, écran pilote) ; **lot 0 livré** (découpage de `PlayHud` et `MainMenu` en fichiers partiels, kit au style choisi, menu principal réappliqué) ; **lot 1 livré** (HUD de vol « essentiel + détails à la demande », messages, compétition, mission ; § 4 et § 5). Lots 2 à 10 selon le § 8.
Captures : `unity/ChMickair/Captures/ui_avant/` (avant refonte), `ui_apres/` (état actuel), `ui_kit/` (galerie du kit), `ui_base_lot0/` (état juste avant le découpage). Dossiers ignorés par git.

## 1. Style choisi par le client : « sombre épuré »

Décision du client (coordination, lot 0) :
- **Panneaux sombres translucides** (`UiTheme.Panel`, 92 % d'opacité), filet blanc discret, titre en tête quand il y en a un.
- **Un seul accent doré** (`UiTheme.Accent`) : titres de panneau et de section, onglet choisi (fond doré sourd + soulignement), focus clavier et manette.
- **Textes plus grands** : Body 18, Heading 21, Title 26, Display 34, Caption 18 (minimum).
- **Icônes à côté des libellés** : onglets, lieux, cartes, commandes. Jeu d'icônes procédural (`Kit/Icons.cs`).
- **Listes en cartes avec vignettes** : fond ardoise, vignette à gauche, titre et sous-titre, valeur à droite, focus doré.
- **Lisible sur la montagne et le ciel** : panneau opaque à 92 %, ombre de texte légère (`UiKit.AddShadow`), texte principal à 95 %, texte atténué jamais en dessous de 68 %.

## 2. Principes

1. **Une information, un endroit.** Chaque donnée a un seul lieu à l'écran (§ 4). Un panneau qui répète une autre information est supprimé ou replié.
2. **Rien ne couvre le centre de l'écran en vol.** Le personnage, la voile et l'horizon restent dégagés. Les messages passent par une seule ligne haute (§ 5).
3. **Un seul langage visuel.** Couleurs, tailles et boutons viennent de `UiTheme` ; un écran n'écrit jamais une couleur ou une taille en dur.
4. **Manette d'abord, souris ensuite.** Tout élément est atteignable au clavier et à la manette ; le cadre doré de focus n'apparaît qu'au clavier ou à la manette (`UiKit.KeyboardNav`).
5. **Lisible en 1280 × 720.** Le texte le plus petit reste à 18 px de référence (14,4 px réels, lot V33).

## 3. Le kit commun

Dossier : `unity/ChMickair/Assets/Scripts/Game/UI/Kit/` (namespace `ChMickair.Game.UI.Kit`).

| Élément | Rôle | Fichier |
|---|---|---|
| `UiTheme` | Palette, cinq tailles de texte, espacements, rayons, rôles de bouton, tons | `UiTheme.cs` |
| `Widgets.Panel(…, accent, title)` | Panneau sombre, filet, barre d'accent (alerte, objectif), titre doré et filet d'accent | `Widgets.cs` |
| `Widgets.Card` | Carte : titre coloré + texte | `Widgets.cs` |
| `Widgets.Text` / `Paragraph` / `Heading` | Textes à la taille et à la couleur du rôle | `Widgets.cs` |
| `Widgets.Button` / `Style` | Bouton par rôle (Normal, Primary, Danger, Ghost) ; focus doré d'UiKit | `Widgets.cs` |
| `Widgets.ToggleStyle` | État « choisi » : onglet ou ligne en accent doré ; non choisi en ardoise discret | `Widgets.cs` |
| `Widgets.ListRow` | Ligne de liste simple avec sélection | `Widgets.cs` |
| `Widgets.ListCard(…)` | **Carte de liste** : vignette, titre, sous-titre, valeur à droite | `Widgets.cs` |
| `Widgets.Icon(…, IconKind, color, …)` | Icône posée dans un élément | `Widgets.cs` |
| `Widgets.FollowFocus(button, icon)` | L'icône passe en encre sombre quand l'élément a le focus | `Widgets.cs` |
| `Icons` / `IconKind` | 26 icônes procédurales : décollage, atterrissage, sommet, village, PNJ, boutique, école, météo, vent, carte, sac (à dos, évidé), réglages, trophée, pièce, cadenas, flèche, coche « réussie », téléphérique, arrêt de navette, repère, horloge, énergie, sentier, vitesse, sellette, vêtement | `Icons.cs` |
| `Widgets.GaugeBar` | Jauge horizontale teintée selon le ton (`Set(v, Tone)`) | `Widgets.cs` |
| `Widgets.Badge` | Pastille d'état (NOUVEAU, ATTEINT, CHUTE…) | `Widgets.cs` |
| `KeyHint` | Indication « touche + action » : touche claire au clavier, pastille dorée à la manette | `Widgets.cs` |

Le kit s'appuie sur `UiKit` (boutons, focus, champs) : un bouton du kit a la même navigation qu'un bouton existant ; seul son habillage change. `UiKit` reste en place pour les écrans non migrés.

### Tailles (`UiTheme.Size`)
| Rôle | Taille (px réf.) | Usage |
|---|---|---|
| Display | 34 | Nom du jeu, titre principal |
| Title | 26 | Titre de fenêtre ou de page |
| Heading | 21 | Titre de panneau ou de section |
| Body | 18 | Texte courant, boutons, cartes de liste |
| Caption | 14 | Sous-titre, légende, distintif, pied (minimum) |

Le réglage « Taille du texte » (100, 125, 150 %) s'applique à toutes ces tailles (`UiTheme.Fs`).

### Couleurs (`UiTheme`)
- **Panneau** : `Panel` (92 %), filet `PanelEdge`.
- **Accent** : `Accent` / `Focus` (doré) ; onglet ou carte choisi : `TabOn` (doré sourd) + soulignement `Gold`.
- **Onglet non choisi** : `TabOff` (ardoise discret, visible).
- **Cartes et boutons** : `SurfaceIdle` (ardoise), `PrimaryIdle` (**or**, depuis le 14/12/2026 : plus de vert de montagne), `DangerIdle` (brique), `GhostIdle` (quasi transparent). La règle 60 / 30 / 10 est au § 15.
- **Tons** : Info doré, Success vert, Alert orangé (`AlertFill`), Objective cyan (`ObjectiveFill`), Neutral gris-bleu. Ce sont les couleurs de `MessageStyles` (`Sim/Hud/MessageQueue.cs`).

Attention : les couleurs sont appliquées en espace linéaire et le rendu est plus sombre que la valeur écrite. **Valider chaque couleur sur une capture** (pixel). Mesures : fond de bouton du menu avant refonte (2, 14, 3), après (74, 98, 111).

### Décisions techniques (phase 1 et lot 0)
- Repère de mise en page : **1600 × 896** (lot V33 : hauteur multiple de 8, voir « Espacement » ci-dessous).
- Trois clés ajoutées à `strings.csv` : `KIT_ACT_LAUNCH`, `KIT_ACT_MENU`, `KIT_ACT_MAP`.
- Icônes dessinées en code : aucune image importée, donc aucune licence à suivre. L'icône « sac » (Équipement) est une première version à revoir en phase 2 (elle se lit mal en petit).

### Espacement : échelle 8 / 16 / 32 (lot V33, 2026-12-07)

Règle du client : tout espacement est un multiple de 8 px, sur une seule échelle, et il n'y a que trois valeurs par écran.

- **Repère** : canevas de référence **1600 × 896** (`UiTheme.RefSize`, `UiGrid.RefWidth/RefHeight`). La hauteur passe de 900 à 896 (= 8 × 112) pour que le centre (448) et le bas tombent sur la grille. Les 13 canevas et racines d'écran utilisent cette taille.
- **Échelle** : `UiTheme.Space.Tight` = 8 (entre un libellé et son champ, entre éléments d'un même groupe), `UiTheme.Space.Default` = 16 (entre groupes voisins, marges internes), `UiTheme.Space.Section` = 32 (entre sections). Les anciennes constantes `Space1` à `Space5` (4, 8, 12, 16, 24) sont supprimées.
- **Padding selon la taille du texte** : `UiTheme.Pad(TextSize)` donne 8 pour Caption et Body, 16 pour Heading, 32 pour Title et Display.
- **Pose sur la grille** : `UiKit.Place` arrondit les bords absolus de chaque élément au pas de 8 (`UiGrid.SnapSpan`), dans le repère de référence, quel que soit le parent. Un élément centré a une taille multiple de 16. `UiKit.Move` et `UiKit.Resize` remplacent les écritures directes de `anchoredPosition` et `sizeDelta`. `UiKit.SnapTree(racine)` repose tout un arbre, parents d'abord, à l'ouverture d'un écran (boutique, navette, école, bulletin, carte, titre, menu, dialogues).
- **Légende** : Caption passe de 14 à 18 (la taille du texte). À 1280 × 720 elle fait 14,4 px réels, au lieu de 11,2 : c'est le minimum de lisibilité demandé. Les titres de carte et les sous-titres de liste se réduisent (`Shrinkable`, jusqu'à 80 %) pour ne pas déborder.
- **Exceptions justifiées** : filets et bordures de 4 px au plus (non arrondis) ; fonds étirés sur tout leur parent (bords de l'écran) ; graduations du vario et de la boussole (dessinées géométriquement) ; éléments tournés ou mis à l'échelle (décor) ; avec le réglage 0,5 du `CanvasScaler`, un bord ancré au coin du canevas réel peut être à 2 px près de la référence.

**Contrôle** (`unity/ChMickair/Assets/Editor/Espacement/`) :
- `V33SpacingAudit` : parcourt les canevas actifs, liste les bords hors grille (gauche, droite, bas, haut) et les écarts entre frères hors de 8 / 16 / 32 (écarts jusqu'à 128 px). Le rapport est écrit à côté des captures.
- `V33GridOverlay` : trame de 8 px (traits fins tous les 8 px, traits or tous les 32 px), centrée sur la référence ; activée seulement pendant les captures.
- Captures : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33EspacementCaptures.Run -captureTag avant|apres` (avec graphismes). Sortie : `unity/ChMickair/Captures/v33_espacement/` (chaque écran, avec et sans grille, à 1280 × 720 et 1920 × 1080, plus `rapport_<étiquette>.txt`).
- Tests : `sim-tests/UiGridTests.cs` (6 tests : arrondi, taille centrée, segment, échelle, padding).

**Résultats du vérificateur** (25 écrans, 1280 × 720) :

| Mesure | Avant | Après |
|---|---|---|
| Bords hors grille (cumul sur les 25 écrans, 1280 × 720) | 6 678 | 1 582 |
| Écarts hors échelle 8/16/32 | 1 167 | 298 |

Base identique : « avant » = dernier commit (663ab62) mesuré avec la version actuelle du vérificateur (rapport : `Captures/v33_base/rapport_avant.txt`).

**Restant à traiter** (le vérificateur les liste par chemin d'objet) : hauteurs de panneaux et de lignes fixées par `ContentSizeFitter` après la passe (navette : 154 bords ; boutique, fiche de l'article : 295 ; HUD à pied, bloc Randonnée : 289 ; carte, fiches : 95) ; écarts hors échelle dans le menu Missions (87) et les Réglages (47), à ramener à 8, 16 ou 32 ; contrastes et textes en espagnol et en anglais non relevés un à un.

## 4. Quoi afficher où

### En vol : essentiel par défaut, détails à la demande (décision du client)

Par défaut, l'écran ne montre que l'essentiel :
| Zone | Contenu par défaut |
|---|---|
| Haut-droite | **Vario** avec montée et chute, **altitude**, **vitesse** (sol et air) |
| Bas-droite (ou bas-gauche) | **Vent et cap** en un seul instrument |
| Haut-gauche | **Objectif de mission** en une ligne (ou rien) |
| Bas-centre (discret) | Accélérateur et sellette, en petit |

Apparaissent **quand ils servent**, ou à la demande avec **H** :
- carte GPS (quand on la demande, ou quand un repère est posé) ;
- freins gauche et droit (au moment d'un freinage ou sur H) ;
- accélérateur (pendant l'accélération ou sur H) ;
- facteur G (quand il dépasse 1,5 G ou sur H).

L'**aide clavier** est repliée en une ligne : **« F1 : touches »** ; le détail s'ouvre à la demande (F1).

Règles de l'écran de vol :
- Rien ne couvre le centre (personnage, voile).
- Un instrument n'apparaît jamais deux fois (le GPS 3D et la carte GPS ne donnent pas la même information à la fois).
- Le bloc de mission reste en une seule ligne ; l'étape détaillée est dans le menu.

**Lot 1 livré (HUD de vol)**, fichiers : `Play/PlayHud.Vol.cs`, `Play/PlayHud.Messages.cs`, `Play/HudOverlapCheck.cs`, `UI/FlightGauges.cs`, `UI/VarioInstrument.cs`, `UI/GpsDevice.cs`, `Competition/CompetitionHud.cs`, `Missions/MissionHud.cs`, `Sim/Hud/HudLayout.cs` (+ `sim-tests/LayoutTests.cs`, classe `HudFlightRevealTests`).
- **Touche H, trois états** dans cet ordre : **essentiel** (défaut), **complet**, **masqué** (`HudModes` : valeurs 0, 1, 2 de `GameSettings.HudMode`). Les nombres ont changé de sens : 0 n'est plus « complète ». Le menu Réglages doit afficher les libellés `UI1_HUD_*` (lot 4 à prévenir).
- **Essentiel** : vario (instrument principal), vent et cap sur un seul compas (repère doré sur l'anneau, vitesse en bas du bloc), objectif de mission en une ligne. Les freins apparaissent au-delà de 10 % ; l'accélérateur et la sellette quand on les utilise ; le cadran G au-delà de 1,5 G ; la carte GPS sur demande (N) ou à l'approche d'une balise (1,5 km) ou du posé (120 m).
- Chaque instrument à la demande apparaît tout de suite, reste 3 s après la fin de son seuil, puis s'éteint en fondu de 0,5 s (`RevealTimer`, `FlightReveal`).
- **Complet** : tout reste affiché, aide complète comprise. **Masqué** : vario, compas, jauges, GPS et aide cachés ; l'alerte de chute et l'état de la voile restent.
- **Aide** : pastille « F1 : touches » en bas à gauche ; F1 ouvre la ligne complète des touches.
- **GPS** : plus d'heure (elle est au vario) ni de vent (au compas) ; en vol, finesse air, finesse sol et vitesse sol. Le libellé « GPS 3D » du vario est retiré.
- **Messages** : en vol, le toast d'objet est dans une colonne en bas à gauche, au-dessus de la pastille ; la ligne de messages reste une zone haute, jamais devant le pilote.
- **Compétition** : classement compact en vol (trois lignes, haut à gauche, sous les messages), repliable avec − / +.
- **Mission et leçon en vol** : une ligne (titre · valeur) pour une mission. **Leçon (chantier 1b, décision client du 2026-12-09)** : la consigne et sa mesure en direct (« 18/30 m »), les deux objectifs suivants et le compte des validés ; la liste complète des objectifs (`[x]` / `>` / `[ ]`) reste à pied, avant le départ. Panneau haut gauche, hauteur calculée, infobulle sous le panneau.

### À pied (marche)
Livré (lot 2) : un seul bloc « randonnée » en bas à gauche (lieu, altitude, dénivelé, temps, distance, vitesse, sentier, énergie et tendance, trajet) ; vent et cap dans un même cadran, verdict de décollage en une ligne sous le cadran (anémomètre emporté) ; invites du sol (décoller, cobra…) en pastilles « touche : action » en bas au centre, une ou deux à la fois. Détail : § 8, lots 2 et 9.

### Menus et écrans
- Un écran = un panneau du kit (`Widgets.Panel`, avec titre) + un pied (aide des touches + boutons à droite).
- Onglets : icône + libellé ; choisi = doré sourd et soulignement ; non choisi = ardoise discret.
- Listes : cartes (`ListCard`) : vignette, nom, altitude ou valeur ; sélection et focus dorés.
- Trois colonnes au plus (boutique, sac) ; deux ailleurs. En 1280 × 720, une colonne si le texte dépasse.

## 5. Messages et superpositions

Une seule file (`MessageQueue`), trois styles : information (doré), alerte (orangé), objectif (cyan).
- Un message d'alerte (chute, arbre, échec) interrompt les autres ; il reste au moins 6 s.
- L'invite de touche (« E : décoller ») est au bas-centre, à 130 px du bas au plus ; elle ne se superpose ni au toast d'objet ni au conseil.
- Le toast d'objet : en vol, colonne en bas à gauche (lot 1) ; à pied, à droite du centre bas, pas au centre du personnage.
- Le conseil du moniteur est une carte en bas à gauche (ton Info).
- En vol, un toast et un message visibles à la fois au plus.

**Charte des messages (2026-12-13)** : une seule zone par rôle, priorité Sécurité > Événement > Progression > Ramassage > Conseil > Touches, jamais de texte brut, tronqué ou superposé. Zones, priorités, inventaire et tests : `docs/fr/ui-messages-charte.md` (code `Sim/Hud/MessageZones.cs`). La progression du pliage est seule au centre bas, la touche « Espace maintenu : plus vite » seule dans la rangée du bas.

## 6. Navigation

- **Clavier** : flèches et Entrée ; Échap ferme la fenêtre la plus haute.
- **Manette** : croix pour naviguer, A pour valider, B pour fermer, LB/RB pour changer d'onglet.
- **Focus** : cadre blanc et fond doré (`UiKit.FocusFrame`, `UiTheme.Focus`), visible seulement si `UiKit.KeyboardNav` est vrai. Les icônes des cartes et onglets passent en encre sombre au focus (`FollowFocus`).
- **Indications** : format « touche : action » ; touches lues par `Loc.KeyLabel` (clavier) ou `Loc.PadLabel` (manette).
- **Libellés** : jamais codés en dur ; `strings.csv` (fr, en, es), clés `UPPER_SNAKE`.

## 7. Pratique : utiliser le kit

```csharp
using ChMickair.Game.UI.Kit;

// Panneau titré, carte de liste avec vignette, onglet choisi
var panel = Widgets.Panel(root, "Panneau", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                          new Vector2(900f, 600f), null, Loc.Get("MY_TITLE"));
var card = Widgets.ListCard(panel.transform, "Décollage des Alpages", "1250 m d'alt.", null, IconKind.Takeoff, UiKit.Cyan,
                            false, UiKit.TopLeft, UiKit.TopLeft, new Vector2(24f, -70f), new Vector2(480f, 52f), () => Choose());
Widgets.ToggleStyle(tabButton, isCurrent);

// Barre au 60 %, teintée d'alerte
var gauge = Widgets.GaugeBar(root, "Freins", UiKit.TopLeft, UiKit.TopLeft, new Vector2(20f, -20f), new Vector2(300f, 16f));
gauge.Set(0.6f, Tone.Alert);

// Indication « E : décoller » (touche selon le périphérique)
KeyHint.Create(root, "Decoller", 'e', "KIT_ACT_LAUNCH", UiKit.TopLeft, UiKit.TopLeft, new Vector2(20f, -200f), 260f);
```

Une couleur ou une taille absente de `UiTheme` s'ajoute à `UiTheme` avec son usage, pas dans l'écran.

## 8. Plan de phase 2 (par lots)

### Lot 0 — livré : découpage (aucun changement de comportement)
Vérifié : compilation sans « error CS » ; pixels des écrans menu identiques à l'état précédent (écart d'un niveau de couleur) ; tests `Localization`, `Layout`, `Hud` verts (40/40).

`PlayHud` (classe partielle, `Game/Play/`) :
| Fichier | Contenu | Lignes |
|---|---|---|
| `PlayHud.cs` | Champs, constructeur, `Build`, `RegisterBlocks`, `Rebuild`, menus (`OpenMenu`, `ToggleMenu`, `BackPressed`, `ShowMap`, `CloseOverlays`), `Refresh`, `HandleKeys`, `LayoutZones`, `RefreshWindDial`, `TrackEnergyAdvice`, `ClockText`, `HudOverlapCount`, `EnsureEventSystem` | 653 |
| `PlayHud.Messages.cs` | `BuildPickups`, `BuildAdvice`, `Pickup`, `Advice`, `RefreshPickupsAndAdvice`, `PickupColor`, `Message`, `ClearMessages`, `ApplyMessageStyle`, `PlaceMessage` | 173 |
| `PlayHud.Marche.cs` | `BuildHike`, `RefreshHike`, `KnownSites`, `RefreshGuide`, `SetTripPanel`, `SetWindPanel`, `RefreshWalkCompass`, `BuildBulletin`, `ShowBulletin`, `OpenBulletin`, `CloseBulletin`, `RefreshBulletin` | 236 |
| `PlayHud.Vol.cs` | `BuildRecovery`, `RefreshRecovery`, `BuildProgress`, `RefreshProgress`, `RefreshFlight`, `RefreshSinkBanner`, `RefreshPtvHud`, `RefreshFlightHelp`, `WithLessonRestart`, `RefreshFpCollapse`, `HudModeKey`, `HelpLayout`, `RefreshTech`, `GliderHelp` | 325 |

`MainMenu` (classe partielle, `Game/UI/`) :
| Fichier | Contenu | Lignes |
|---|---|---|
| `MainMenu.cs` | Coque : champs, constructeur, `Build`, en-tête et pied, `Btn`, `Card`, `Heading`, `Place`, `PageArea`, `ScrollZone`, `ConfigureScroll`, `Open`, `Close`, `SetTab`, `Refresh`, `Tick`, `UpdateNav`, `Back`, `CancelQuitConfirm`, `TabIcons` | 653 |
| `MainMenu.Sites.cs` | Onglet « Aller à… » : `BuildSites`, `RebuildSites`, `BuildGroup` (cartes), `SplitLabel`, `SiteIcon`, `SiteCardH`, `TypeColor`, `VillageRows`, `HamletRows`, `SchoolSite`, `HallRows`, `PoiRows`, `BuildWelcome`, `RefreshWelcome`, `GoToSchool`, `RefreshResumeRow`, type `SiteRow` | 304 |
| `MainMenu.Missions.cs` | Propriété `Missions` (le contenu Défis est dans `Missions/MissionsMenu.cs`) | 26 |
| `MainMenu.Gear.cs` | Onglet Équipement : `BuildGear`, `RefreshGear`, `SetGearCat`, `LayoutGearCats`, `ToggleGearUnder`, `SlotsOfCat`, `SlotOf`, `AddItem`, `SelectGear`, `EquipItem`, `Persist`, `Note`, etc. | 428 |
| `MainMenu.Weather.cs` | Onglet Météo : `BuildWeather`, `ApplyWeather`, `RefreshBulletin`, `Percent` | 81 |
| `MainMenu.Flight.cs` | Onglet Pilotage : `BuildFlight`, `ControlsView`, `ControlCard`, `LayoutControls` | 115 |
| `MainMenu.Settings.cs` | Onglet Réglages : `BuildSettings`, cartes secrète et spéciale, `CommitPilotName`, `OptionsMusic` | 321 |
| `MainMenu.Dialogs.cs` | Dialogues : confirmation, sauvegarde, affichage, question, glossaire (`BuildSave`, `BuildDisplay`, `BuildAsk`, `BuildGlossary`, etc.) | 579 |

### Lots 3, 4 et 8 — livrés (menu et Défis)
- **Aller à…** : chaque lieu est une carte (icône, nom, altitude). Groupe **Personnages** (Théo, Lucie, Marcel…, à leur position). Les secrets non découverts sont des cartes verrouillées (cadenas). Titres de groupe en titre de section.
- **Météo** : groupe « Réglages du ciel » (libellé à gauche, choix à droite) ; le bulletin est dans un panneau titré, défilant.
- **Pilotage** : groupes « Aides au vol » et « Son » en lignes claires (curseur : valeur sur la ligne du libellé) ; les commandes sont dans un panneau défilant.
- **Réglages** : groupes Jeu, Son, Affichage, Carte, Pilote, Code secret, Personnages spéciaux (ce dernier seulement après le code). Dialogues (quitter, sauvegarde, affichage, question, glossaire) : panneaux du kit centrés, boutons par rôle.
- **Défis** : sous-onglets pleine largeur avec icône (École, Missions, Stages, Compétitions). Leçons groupées par niveau du parcours, en cartes : icône école, récompense avec pièce, cadenas si verrouillée, pastille « Réussie ». Fiche à droite, 390 px : sa barre de défilement reste dans le panneau. « Mes brevets » pleine largeur.
- **École** (moniteur, PNJ) : panneau du kit, nom en titre doré, options en boutons du kit.
- **Bilan de compétition** : `CompetitionController.StandingsRows()` fournit le tableau (rang, nom, résultat, pièces). L'écran lui-même est dans `Competition/CompetitionHud.cs` (lot 1).
- **Navigation** : l'ordre du focus suit désormais les colonnes (Réglages : jeu et son, puis affichage et carte, pilote, code). Les touches et les onglets ne changent pas.
- **Interface en vol** (Réglages) : libellés `UI1_HUD_ESSENTIAL / COMPLETE / MASKED` (défaut : essentiel), avec l'aide « H change le mode en vol » (`UI3_HUD_HINT`). Le rafraîchissement du menu (`MainMenu.Refresh`) doit appeler `RefreshHudPicker()`.

### Lots 6 et 7 — livrés : boutique, équipement, sac (v31)
- **Boutique** (`Shop/ShopWindow.cs`) : trois zones. En haut, des onglets à icône (Voiles, Sellettes et secours, Vêtements, Marche, Accessoires, Vendre). Au centre gauche, la grille de cartes (deux colonnes) : vignette 3D, nom, niveau en badge (Basique, Intermédiaire, Avancé, Expert : teintes neutre, cyan, doré, orangé, jamais de vert), prix avec pièce ou « ● Possédé ». Au centre, l'aperçu 3D et ses vues. À droite, la fiche défilante : effets en clair, niveau requis (`UI6_SHOP_REQUIRED`), niveau du pilote, avertissement (`UI6_SHOP_ABOVE`) si l'article est au-dessus, pour une voile la taille, les coloris et les caractéristiques. « Acheter », « Équiper » et « Vendre » restent fixes en bas de la fiche.
- **Équipement du menu** (`UI/MainMenu.Gear.cs`) : chaque article de la liste est une carte avec sa vignette de coloris ; la carte choisie prend l'accent doré ; « S'équiper » est un bouton primaire du kit.
- **Sac** (`HikeFly/HikeFlyBag.cs`) : trois zones au style du kit. La fiche de l'objet n'existe que si un objet est choisi : sans lui, la colonne disparaît et le sac prend la place (plus de colonne vide). Grille de cases (4 colonnes avec fiche, 6 sans) et vitrine « Collection » (7 ou 10 par rangée). Équipement en tuiles de coloris, « Équipé » en étiquette, choix en doré.
- **Tuiles blanches du sac** : bug réel, pas de capture. Le choix était un anneau blanc épais (`UiKit.Swatch`, 10 % du rayon) étiré sur toute la tuile. Les tuiles sont refaites à taille fixe, sans anneau.
- **Icône « sac léger »** (`HikeFly/BagIcons.cs`, `BagIcon.Pack`) : redessinée (rabat massif, poche évidée, bretelles, anse), lisible à 24 px.
- **Navigation** : mêmes touches et même ordre de focus (onglets gauche-droite, cartes en deux colonnes, puis fiche et équipement). Aucun changement de comportement.

Captures : `unity/ChMickair/Captures/ui_apres/` (`ui_boutique`, `ui_menu_gear`, `ui_sac_ouvert_pied`, 1280 × 720 et 1920 × 1080).
Tests : `dotnet test sim-tests` filtre Shop|Bag|Clothing|Localization|V30Gear : 117 réussis, 0 échec.
Reste : l'icône `IconKind.Bag` du kit (`Kit/Icons.cs`, onglet du menu) garde l'ancien dessin ; à faire si le client veut le même sac partout. Pas encore de pictogrammes dédiés pour les sellettes et les vêtements (le kit n'en a pas).

### Lots parallèles (fichiers disjoints)
Un lot ne modifie que ses fichiers. Fichiers partagés (lot 0 ou intégrateur seulement) : `UiKit.cs`, `UiTheme.cs`, `Widgets.cs`, `Icons.cs`, `Loc.cs`, `HikeFlyGame.cs`, `HikeFlyUi.cs`, `MainMenu.cs` (coque). `strings.csv` : lignes ajoutées en fin de fichier, préfixe par lot, fusion par l'intégrateur. Chaque lot livre ses captures `ui_avant` / `ui_apres` avec sa propre classe `Editor/Captures/V31<Lot>Captures.cs`.

| Lot | Écran | Fichiers touchés | Priorité |
|---|---|---|---|
| 1 | HUD de vol selon la décision du client (§ 4), messages, compétition, mission | `Play/PlayHud.Vol.cs`, `Play/PlayHud.Messages.cs`, `Play/HudOverlapCheck.cs`, `UI/FlightGauges.cs`, `UI/VarioInstrument.cs`, `UI/GpsDevice.cs`, `Competition/CompetitionHud.cs`, `Missions/MissionHud.cs`, `Sim/Hud/HudLayout.cs` (+ `sim-tests/LayoutTests.cs`) | P1 |
| 2 | HUD à pied, anémomètre, bulletin météo | `Play/PlayHud.Marche.cs`, `Play/ApproachPanel.cs`, `Play/GroundActions.cs`, `UI/WindDialView.cs`, `UI/WalkCompass.cs`, `UI/RadioBanner.cs`, `UI/BulletinText.cs` | P1 |
| 3 | Menu : Pilotage, Météo, Aller à… (cartes, icônes) | `UI/MainMenu.Sites.cs` (cartes déjà posées, à affiner), `UI/MainMenu.Weather.cs`, `UI/MainMenu.Flight.cs` | P1 |
| 4 | Menu : Réglages, Affichage, Sauvegarde, Glossaire | `UI/MainMenu.Settings.cs`, `UI/MainMenu.Dialogs.cs`, `UI/GameSettings.cs` | P2 |
| 5 | Carte plein écran | `UI/MapScreen.cs`, `UI/RegionMap.cs` | P2 |
| 6 | Équipement et boutique | `UI/MainMenu.Gear.cs`, `UI/GearPreview.cs`, `Shop/ShopWindow.cs`, `Shop/GearThumbs.cs`, `Shop/GearLook.cs`, `Shop/ShopSign.cs` | P2 |
| 7 | Sac et carnet | `HikeFly/HikeFlyBag.cs`, `HikeFly/BagIcons.cs`, `HikeFly/HikeFlyItemViews.cs` | P2 |
| 8 | Défis : école, leçons, missions, compétitions, résultats de manche | `UI/MainMenu.Missions.cs`, `Missions/MissionsMenu.cs`, `Missions/MissionScene.cs`, `HikeFly/HikeFlySchool.cs`, `HikeFly/HikeFlyDialog.cs`, `Competition/CompetitionController.cs` (bilan seulement) | P1 (onglet Défis) |
| 9 | Navette à la demande | `HikeFly/HikeFlyShuttleMenu.cs` | P3 |
| 10 | Titre, chargement, création du pilote | `UI/TitleScreen.cs`, `UI/LoadingScreen.cs`, `UI/LoadingVeil.cs`, `UI/PilotCreation.cs`, `UI/SaveFlash.cs` | P3 |

### Lots 2 et 9 — livrés (HUD à pied, bulletin, navette)
Fichiers : `Play/PlayHud.Marche.cs`, `Play/ApproachPanel.cs`, `Play/GroundActions.cs`, `UI/WindDialView.cs`, `UI/WalkCompass.cs`, `UI/RadioBanner.cs`, `UI/BulletinText.cs`, `HikeFly/HikeFlyShuttleMenu.cs`.
- **Bloc randonnée** (bas à gauche, au-dessus du cadran de vent) : nom du lieu avec icône montagne, cases altitude, dénivelé, temps de marche, distance, vitesse et sentier (icônes là où le kit en a), énergie avec sa tendance, trajet en dernière ligne. Plus de titre en haut à gauche.
- **Vent et cap** : un seul cadran (`WindDialView`), le même style qu'en vol ; à pied le nord est en haut et « CAP 045° » est une ligne du cadran (`WalkCompass`).
- **Verdict de décollage** : une ligne colorée sous le cadran, quand l'anémomètre est emporté. Les rafales restent dans l'inventaire.
- **Invites du sol** : une ou deux pastilles « touche : action » en bas au centre, jamais sur le pilote (`GroundInvite`). Le composant est local : le `KeyHint` du kit affiche une action à clé de texte fixe, alors que l'invite vient de la phrase du jeu. Même apparence (touche claire, or en manette).
- **Menu « Au sol »** (Tab) : cartes du kit, raison d'un choix impossible sous la ligne ; navigation inchangée.
- **Approche** : panneau du kit, mêmes couleurs et formes (● ▲ ■).
- **Bulletin (T)** : cartes. Résumé ; quatre cases de vent (3000, 2000, 1000 m et au sol) avec direction et vitesse ; brise ; convection ; turbulence ; risques en alerte ; puis un verdict par décollage (icône, badge « Conseillé », « Praticable » ou « Déconseillé », et la raison). Les rafales ne sont pas fournies par `WeatherBulletin` : à ajouter côté simulation.
- **Navette** : une carte par arrêt (icône village, nom, altitude, distance à vol d'oiseau, prix, temps de trajet estimé « ≈ N min »).
- **Radio** : fond et texte du kit (taille « Texte », cyan).
- **Pictogrammes absents du kit** : horloge (temps de marche), énergie, sentier, vitesse : texte seul pour l'instant. À prévoir dans `Kit/Icons.cs` (lot final).

### Lots 5 et 10 — livrés (carte ; titre, chargement, création du pilote)
Fichiers : `UI/MapScreen.cs`, `UI/RegionMap.cs`, `UI/TitleScreen.cs`, `UI/LoadingVeil.cs`, `UI/PilotCreation.cs`, `UI/SaveFlash.cs` (`UI/LoadingScreen.cs` : logique seule, rien à changer).
- **Carte** : carte à 65 % de la largeur (1040 × 860 px de référence, à gauche), une seule colonne de 500 px à droite : fiche de l'élément choisi en haut (icône, nom, type, distance, détail, actions « Y aller », « Suivre le sentier », « Poser le repère »), filtres en 12 puces à icône (dorée = affichée) avec « Tout » et « Rien » et le nom de la puce choisie, liste « Éléments, par distance » en cartes compactes (icône du type, nom, distance), Fermer et l'aide repliée en bas (« H : Aide des commandes » ; H, Start ou un clic la déplient).
- **Étiquettes** : priorité élément choisi > décollages > villages > personnages et repères > sommets (`RegionMapView.Prio*`). Une étiquette qui toucherait une étiquette plus prioritaire n'est pas dessinée ; elle grandit de 100 à 120 % avec le zoom ; les sommets n'apparaissent qu'à partir du zoom 2.
- **Navigation** : inchangée ; dans la légende, ← → passent aussi d'une puce à l'autre.
- **Titre** : « Jouer » (primaire) sans progression, « Continuer » (primaire) avec ; les autres boutons sont normaux ; quitter en brique ; logo à 3,6 fois la taille Display ; sous-titre à la taille Titre, filet doré.
- **Chargement** : fond uni, titre à 1,5 fois la taille Display, panneau du kit avec l'étape, barre `GaugeBar` (teinte d'info) et le conseil précédé d'une icône (École).
- **Création du pilote** : panneau du kit (fond sombre translucide), titre doré, sexe en état « choisi » (`ToggleStyle`), « Commencer » primaire.
- **Bulle de sauvegarde** : fond de panneau du kit, point vert, texte du corps.

Pictogrammes absents du kit : gare du téléphérique, arrêt de navette, repère posé, autres repères. La carte les montre par la forme du repère (carré ou disque) dans sa couleur. À prévoir au lot final dans `Kit/Icons.cs`.

### Statut final par lot (lot final)

Captures : `unity/ChMickair/Captures/ui_apres/` (1280 × 720 et 1920 × 1080). Relecture visuelle faite sur les 22 écrans.

| Lot | Statut | Captures | Reste à reprendre |
|---|---|---|---|
| 0 Découpage et kit | livré | `menu_sites` | aucun |
| 1 HUD de vol | livré : essentiel par défaut, « F1 : touches » | `hud_vol_complet`, `hud_vol_messages_objectif` | corrigé : le panneau de mission s'élargit en vol, la distance reste entière |
| 2 HUD à pied | livré, icônes horloge, énergie, sentier, vitesse | `hud_pied_gps_repere`, `hud_pied_messages` | aucun |
| 3 Menu : coque, Aller à…, Pilotage, Météo | livré | `menu_sites`, `menu_flight`, `menu_weather` | aucun (textes longs en zone à défilement) |
| 4 Réglages | livré | `menu_settings` | liste coupée en bas (défilement) |
| 5 Carte | livré : légende en pictogrammes (téléphérique, arrêt de navette, repère) | `carte` | corrigé : le pilote est réservé avant la pose des noms ; marge de 3 px ; les repères gardent leurs formes (dessin par primitives, pas de sprite) |
| 6 Équipement et boutique | livré : onglets sellettes et vêtements en icônes | `boutique`, `menu_gear` | corrigé : distintifs à fond sombre (`boutique`) |
| 7 Sac | livré ; fiche corrigée (rangées vides, plantage) | `sac_ouvert_pied`, `sac_fiche_objet` | corrigé : noms sur deux lignes, badge « Équipé » à fond sombre ; boutons de la fiche côte à côte (`sac_fiche_objet`) ; icône sac à valider en jeu |
| 8 Défis | livré : pastille « Réussie » devenue une coche | `menu_missions` | aucun visible ; le bord haut de la liste passe sous « Choisis une leçon » |
| 9 Navette | livré | `navette_arret` | aucun |
| 10 Titre, chargement, pilote | livré | `titre`, `chargement_epreuve`, `ecole_liste` | « Non, plus tard » sans fond dans le dialogue du moniteur (`ecole_liste`), corrigé ; « Au revoir » reste discret (rôle Ghost, voulu) |

**Non capturées : fin de manche (pilote posé hors course) et fin de compétition.** Le départ d'une compétition est refusé dans les scènes de capture : le pilote reste en vol et la téléportation vers le décollage est refusée (« Pose-toi d'abord : « Aller à… » se fait à pied »). L'outil existant `CompetitionCaptures` présente le même refus aujourd'hui. La dernière capture valide est `unity/ChMickair/Captures/competitions/v16_compet_fin_resultat.png` (16/11). **Régression à investiguer** avant de refaire ces captures.

Décisions du lot final :
- `WalkCompass` est conservé : `PlayHud` l'appelle encore (`Build`, `Block`, `Set`). Il est à retirer quand le cap à pied sera rattaché directement au cadran de vent.
- Touche H manette : libellé « Start » (la carte s'ouvre avec Start).
- Icônes : 26 au total (ajout de coche, téléphérique, arrêt de navette, repère, horloge, énergie, sentier, vitesse, sellette, vêtement ; sac redessiné avec évidement, comme `BagIcons.Pack`).
- `HikeFlyBag` : garde contre les rangées vides (plantage à l'ouverture d'une fiche, constaté pendant les captures).

### Lot final : intégration (un seul agent)
Fusion `strings.csv`, `docs/CHANGELOG.md`, captures `ui_apres` complètes (1280 × 720 et 1920 × 1080, FR et ES), `dotnet test` complet, mise à jour de ce guide (« phase 2 livrée »).

### Critères d'acceptation (tous les lots)
- Aucune taille ni couleur en dur hors `UiTheme`.
- Compilation sans « error CS ». Tests sim (`Localization`, `Layout`, `Hud`) verts.
- Navigation clavier et manette inchangée (mêmes touches, même ordre de focus).
- Aucun élément ne couvre le personnage en vol (capture `hud_vol_complet`).
- Textes dans les trois langues.

### Lot V32-UI — finitions de la refonte (v32)

Quatre points restés à l'ancien style sont repris. **Compas de vol** : panneau sombre du kit, cap en or dans une bande titrée (plus de libellé qui flotte), anneau et graduations sobres, N en or. **Dialogues de l'écran titre** (quitter, recommencer, réglages, crédits) : panneau du kit, titre doré relu à chaque changement de langue, boutons par rôle (Danger pour « Quitter » et « Oui, archiver »). **Carte** : à zoom ×1, seuls les décollages, villages, atterrissages (nom court, sans « · manche à air »), et la gare portent un nom ; les personnages (pastille toujours visible), maisons et hameaux s'ajoutent à partir de ×2, les arrêts de navette et les sommets à partir de ×3 ; un même nom n'est écrit qu'une fois (téléphérique). **Touche O** (appareil photo) : ajoutée à l'aide à pied, à l'aide de vol (F1) et à l'onglet Pilotage. **Anneaux du kit** : `UiKit.RingOf` refait son sprite quand Unity l'a détruit (changement de scène) ; avant, les jauges de frein et le cadran G s'affichaient en disques pleins. **Bulletin** : l'onglet Météo indique « Vent 15 km/h, rafales 25 km/h » sur chaque ligne ; les cartes de vent du bulletin en vol ont une ligne « rafales » sous la vitesse. Les rafales sont le vent moyen de la ligne plus la plus forte turbulence que la simulation donne autour des décollages (`WeatherBulletin.GustKmh`, tests `V32BulletinGustTests`). Piège à retenir : un calque blanc translucide se compose en espace linéaire et paraît bien plus clair que son opacité (un blanc à 30 % ≈ gris moyen) ; pour un liseré discret, prendre une opacité basse. Captures : `unity/ChMickair/Captures/v32_ui/`.

## 9. Audit de phase 1 (top 10)

Relevé sur `ui_avant` et le code. Statut au lot 0 indiqué entre crochets.

| # | Problème | Où | Priorité |
|---|---|---|---|
| 1 | Messages, conseil, toast et invite empilés au centre en vol | `PlayHud.cs` (`_message`, `_pickupBox`, `_adviceBox`, invite) | P1 [lot 1] |
| 2 | HUD de vol surchargé (sept à neuf blocs), GPS 3D et carte GPS redondants | `PlayHud.cs`, `GpsDevice.cs`, `FlightGauges.cs` | P1 [lot 1] |
| 3 | Bandeau d'aide clavier en haut, deux lignes de 16 px | `PlayHud.cs` (`_help`) | P1 [lot 1] |
| 4 | Boutons de menu quasi noirs, listes de texte | `MainMenu.cs` (`Btn`), `UiKit.ButtonIdle` | P1 [pilote et lot 0 : corrigé sur la coque et « Aller à… »] |
| 5 | Débordements à 1280 × 720 dans l'onglet Défis | `MainMenu.Missions.cs`, `Missions/MissionsMenu.cs` | P1 [lot 8] |
| 6 | Styles incohérents d'un écran à l'autre | tous | P1 [style choisi, à appliquer par lot] |
| 7 | Carte : trois colonnes denses, libellés qui se chevauchent | `MapScreen.cs`, `RegionMap.cs` | P2 [lot 5] |
| 8 | Une vingtaine de tailles de texte différentes | ensemble | P2 [tailles du kit, à reprendre par lot] |
| 9 | Boutique : texte coupé, trois colonnes, gammes en vert saturé | `Shop/ShopWindow.cs` | P2 [lot 6] |
| 10 | Sac : colonnes vides, grille « ? », tuiles d'équipement vides | `HikeFly/HikeFlyBag.cs` | P2 [lot 7] |

Non capturés : fin de manche (bilan), chargement de sauvegarde, navette (à capturer dans les lots 8 et 9).

## 10. Lignes de changelog proposées

- UI : kit commun (`UiTheme`, `Widgets`, `KeyHint`, icônes `Icons`) dans `Game/UI/Kit/`, au style « sombre épuré ».
- UI : menu principal (coque et « Aller à… ») : cartes de lieux avec icônes, onglets à accent doré, textes plus grands ; navigation inchangée.
- Code : `PlayHud` et `MainMenu` découpés en fichiers partiels (sans changement de comportement).
- Audit UI : captures avant refonte et plan de phase 2 en lots (`docs/fr/ui-guide.md`).

## 11. Commandes v33 (lot V33-COMMANDES, 2026-12-07)

Source : `docs/fr/audit-pnj-commandes-v33.md`, top 10 (points 1 à 4, 6, 8 et 10). Les libellés suivent la disposition réelle : sur AZERTY, les freins sont Q et D, la sellette A et E (jetons `{k:x}` de `ControlLabels.cs`).

### Liste des commandes après v33

| Action | Clavier | Manette |
|---|---|---|
| Recentrer la caméra (partout) | **F** | Select + stick droit |
| Avance rapide jusqu'à la fin (compétition) | **Y** (avant : F) | Select + Y |
| Jusqu'à l'approche finale (précision) | G | Select + X |
| Appareil photo (défis photo) | O | **Select + Start** (nouveau) |
| Regard | souris ; **pavé 8 2 4 6** ; **Alt + flèches** (portables) | stick droit |
| Plier la voile | Espace (**I ne plie plus**) | X maintenu, au sol |
| Sac | I | Select + ↓ |
| Frein symétrique (S) | S ; **molette** en vol = plafond par paliers de 10 % (20 à 100 %, 60 % par défaut) | LT + RT |
| Accélérateur | Z ou Haut ; **Alt + molette** = plafond (100 % par défaut) | RB |
| Zoom caméra en vol | **Ctrl + molette** (la molette seule règle le dosage) | molette |
| Aperçu de la boutique | glisser, **pavé 8 2 4 6** ou Alt + flèches ; molette = zoom | stick droit |

Le zoom à pied et en mode poursuite garde la molette. En vol, la molette règle le frein S : chaque cran change le plafond de 10 % et l'affiche à l'écran.

### Réglages (groupe « jeu »)

- **Sensibilité du stick droit** (0,5 à 2, 1 par défaut) : à côté de la sensibilité souris. Elle règle le regard au stick droit et au clavier de regard ; la souris garde la sienne.
- **Frein S au clavier (plafond)** et **Accélérateur au clavier (plafond)** : mêmes valeurs que la molette, par paliers de 10 %. Le réglage par défaut (60 % pour le frein, 100 % pour l'accélérateur) est celui d'avant v33.

### Rappels selon le périphérique

- Le dialogue d'un personnage affiche sa ligne de touches : « ↑↓ : choisir · Entrée : valider · Échap : au revoir » au clavier, « stick gauche : choisir · A : valider · B : au revoir » à la manette. Elle se met à jour quand le périphérique change.
- L'aperçu de la boutique indique « Glisser ou pavé 8 2 4 6 » au clavier, « stick droit » à la manette.
- Les autres invites (navette, bus magique, interface de vol) utilisaient déjà les jetons `{k:}` et `{c:}` qui suivent le dernier périphérique utilisé : rien n'a changé pour elles.

### Choix et reports

- **Clavier à l'écran pour la saisie à la manette** (point 7 du top 10) : non traité dans ce lot.
- Le remappage des touches reste absent (point 7 de l'audit, hors top 10).
- La saisie de texte à la manette reste à la croix et à la lettre, sans clavier à l'écran.

### Captures

`unity/ChMickair/Captures/v33_commandes/` : aide des commandes en vol, clavier AZERTY (`aide_commandes_vol_clavier.png`) contre manette (`aide_commandes_vol_manette.png`), et groupe jeu des Réglages avec les nouveaux curseurs (`reglages_stick_clavier.png`, `reglages_stick_manette.png`). Outil : `Editor/Captures/V33CommandesCaptures.cs`.

## 12. Clavier à l'écran et aide par périphérique (lot V33-COMMANDES-2, 2026-12-07)

### Clavier à l'écran (manette)

Quand un champ de saisie a le focus (nom du pilote, code secret) et que la manette est le dernier périphérique utilisé, un clavier apparaît en bas de l'écran (en haut si le champ est dans la moitié basse). Il suit le style du kit : panneau sombre **opaque** sur un voile qui assombrit l'écran (v33-3 : le menu ne se lit plus à travers les touches ; un clic sur le voile finit la saisie sans toucher le menu), curseur doré, Valider en vert.

- **Disposition** : AZERTY en français, QWERTY en anglais, QWERTY avec ñ en espagnol. Accents usuels sur la troisième rangée (é è ç ï ô ; á é í ó ú en espagnol). Chiffres, « _ » et « - » (les codes en contiennent). Rangée de commandes : Maj, Espace, Effacer, Annuler, Valider.
- **Manette** : croix ou stick = déplacer (répétition) · **A** = taper · **B** = effacer · **X** = majuscules · **Start** = valider.
- **Souris** : clic sur une touche ; clic en dehors du clavier = fin de la saisie. Le clavier fonctionne aussi à la souris.
- **Annuler** rétablit le texte d'avant l'ouverture. **Valider** fait comme la touche Entrée du champ (code secret ou nom).
- Dès qu'une touche du clavier ou un clic hors du clavier est utilisé, le clavier à l'écran se ferme : le champ garde le focus et la saisie reprend au clavier réel.
- Pendant le clavier ouvert, la manette ne commande plus le jeu (A, B, X et Start tapent au clavier) ; Échap garde son effet.
- Code : `Sim/Hud/VirtualKeyboard.cs` (grille, curseur et édition, pure, testée), `Game/UI/VirtualKeyboard.cs` (affichage, manette, souris), `Game/UI/KitInputField.cs` (champ qui ne se ferme pas sur la validation du système pendant la saisie au clavier à l'écran).

### Aide des commandes par périphérique

- Une ligne d'aide ne montre que les touches (clavier) ou que les boutons (manette). Deux balises le permettent : `{kb:…}` (clavier seul) et `{pad:…}` (manette seule), à côté des balises `{c:…}` et `{k:…}` existantes.
- Lignes corrigées : cartes « À pied », « Au sol », « En vol », « Menus » (la croix, Entrée et A ; Échap et B), navigation du pied de menu et de la boutique, rappels `GA_HINT`, `PREVIEW_HINT`, `MINIMAP_SHOWN` / `MINIMAP_HIDDEN` (la touche J n'existe pas à la manette).
- **Interface** : à la manette, H est **Select + ↑** (et non Start, qui ouvre le menu).
- **Carte** (aide M) : n'affiche que les lignes de la manette ou, au clavier, les touches et la souris.
- **Menus** : le pied de menu suit le dernier périphérique (et non la présence d'une manette branchée).
- Changer de périphérique relit les textes du menu ouvert, sans reconstruire l'interface (une saisie en cours n'est pas détruite).

### Essai en jeu simulé

`Assets/Editor/Captures/V33K2PlayTest.cs` lance la scène Vallée en lecture avec graphismes et des périphériques virtuels (clavier, souris, manette ajoutés à l'Input System). Il journalise chaque vérification dans `unity/ChMickair/Captures/v33_commandes3/journal.txt` et capture l'écran (`01`…`08`). En cas d'échec, la sonde `Editor/Captures/V33InputProbe.cs` (branchée sur `InputSystem.onAfterUpdate`) ajoute au journal l'état des boutons vu à chaque mise à jour (↓ appui, = tenu, ↑ relâché), le clavier à l'écran, le champ focus et le menu. Lancement : sans `-quit` (la lecture doit rester ouverte), avec le verrou `/tmp/chmickair_unity.lock`.

**Dernière passe (lot V33-COMMANDES-3) : 44 OK, 0 ÉCHEC.** Les 32 échecs du lot précédent venaient de trois causes :

| Échec | Cause | Correction |
|---|---|---|
| B, X, croix, Start, clics et validations avec le clavier ouvert (et tout ce qui suivait) | **Jeu** : B est l'action « Annuler » du module d'interface ; `TMP_InputField.OnCancel` quittait la saisie avant que le clavier ne lise B (la sonde montre B ↓ vu, puis clavier fermé à la mise à jour suivante) ; le B suivant fermait le menu. | `KitInputField.OnCancel` ignore Annuler tant que le clavier à l'écran tient le champ (Échap du clavier réel garde l'effet de TMP). |
| Start (Valider) pouvait aussi ouvrir / fermer le menu | **Jeu** (ordre des `Update` non fixé) : si le clavier se fermait avant la lecture du jeu, Start passait au jeu. | `VirtualKeyboard.Busy` (ouvert, ou fermé à cette image ou la précédente) fait taire la manette dans `PlayInputReader` et l'écran-titre. |
| Molette à pied (zoom) | **Jeu** : la vue orbitale retirait 0,01 m par cran ; l'Input System donne ±1 par cran (et non ±120) : zoom invisible. | Zoom proportionnel, ~10 % par cran (`OrbitZoomPerNotch`), à pied et en vol (Ctrl + molette). |
| Alt + molette (accélérateur) | **Harnais** : l'accélérateur est à 100 % par défaut, le cran vers le haut était borné. | Premier cran vers le bas (100 → 90 %), puis retour. |
| Ctrl + molette (zoom en vol) | **Harnais** : la vue de poursuite zoome par un facteur (`_camZoom`), l'essai lisait la distance orbitale. | L'essai compare le zoom de toutes les vues. |
| Clavier rouvert juste après Annuler | **Harnais** : A est ignoré 0,25 s après une fermeture (A encore tenu ne rouvre pas le champ) ; 10 images en lecture batch durent moins de 0,25 s. | Attente de 0,4 s (temps réel) avant de rouvrir. |

Vérifiés en jeu : clavier à l'écran à la manette (A, B, X, croix, Start) et à la souris, Annuler, nom et code secret validés par Start sans fermer le menu, fermeture par une touche du clavier réel, aide par périphérique, pavé 4 / Alt + flèche / pavé 6, molette à pied (vue en cours et vue orbitale), molette en vol (frein par paliers), Alt + molette, Ctrl + molette, F, Y, Select + Start, Start.

### Décisions et reports

- Accents hors de la grille (é è ç ï ô, á é í ó ú) ajoutés seulement sur la troisième rangée ; les autres lettres accentuées se saisissent au clavier réel.
- Le remappage des touches reste absent.

## 13. École : fin d'essai, voile au sol, textes (lot V33-ECOLE-FLUX, 2026-12-07)

- **Un seul panneau à la fois** : le bandeau de résultat (centre, haut) disparaît quand la fenêtre de résultat s'ouvre, sur Échap ou B, après 8 s au plus, ou au départ d'un autre essai. Le guide « Voile à remettre » attend qu'il ait disparu.
- **Fenêtre d'échec** (leçon, niveau de stage, défi) : titre (moniteur, « Niveau raté » ou « Défi raté »), cause, question, rappel des touches (`V33E_RESULT_KEYS` : « L : recommencer · Échap : quitter », « LS … B » à la manette), puis **Recommencer** (bouton principal, focus par défaut) et **Quitter** (bouton discret).
- **Invites de la voile au sol** (pastilles en bas au centre, même composant qu'à pied) : étalage en cours, voile prête (« Z : gonfler et décoller · Espace : plier la voile »), posé (« Z : repartir · Espace : plier la voile »), pliage (« Espace maintenu : plus vite »). À la manette : stick gauche ↑ et X. Elles se taisent sous un menu, une fenêtre, le menu « Au sol » ou le guide « Voile à remettre ».
- **Liste des leçons** : zone défilante de 432 px (36 leçons), titres de niveau à hauteur réservée (40 px), libellés réduits jusqu'à 80 % (`UiKit.Shrinkable`), défilement qui suit le focus clavier et manette.
- **Panneau de leçon à pied** : à gauche de la colonne mini-carte / GPS (x = −248, y = −184), au lieu de dessous (la check-list descendait sur le GPS) ; check-list en 16 px.
- **`GridFit`** : la hauteur arrondie au pas de 8 repart de la hauteur naturelle de l'enfant à chaque image. Avant, elle restait collée à la plus grande hauteur vue : une fenêtre rouverte sur une vue plus courte gardait 100 à 200 px de vide.
- **Changement de périphérique** : l'école ne recalcule que son texte (libellés de touches) ; reconstruire les boutons sous le pointeur faisait perdre le premier clic après la manette.
- **Vérification** : `Editor/Captures/V33EcoleFluxPlayTest.cs` mesure chaque texte des panneaux (coupé, plus large ou plus haut que son cadre, hors de son bouton) en fr, en, es à 1280 × 720 et 1920 × 1080. Captures : `Captures/v33_ecole/<langue>_<largeur>_C*.png`.

## 14. États et couleurs (lot V33-LISIBILITE, 2026-12-07)

Demande du client : « vérifier l'UI de tous les menus : le style, la lecture, la lisibilité et la compréhension des éléments en fonction de leurs couleurs, notamment dans les Défis : les éléments effectués et à faire ». Ajout : refaire le sac (catégories, état, poids, comparaison, aperçu 3D).

### Un seul jeu d'états pour tout le jeu

Source : `Sim/Hud/ItemStatus.cs` (`ItemStatus`, `ItemStatuses`, pur, testé hors Unity) ; le kit lit `UiTheme.Status`, `UiTheme.StatusIcon`, `UiTheme.StatusLabel`. **Un état = une couleur ET une icône ET un libellé** : la couleur n'est jamais seule.

| État | Couleur (sRGB) | Icône (`IconKind`) | Libellé fr / en / es | Contraste sur carte (scène noire / blanche) | Pire cas daltonien |
|---|---|---|---|---|---|
| À faire / disponible | ambre (1,00 ; 0,82 ; 0,34) | `Todo` (cercle vide) | À faire / To do / Por hacer | 7,5 / 7,3 | 6,6 |
| En cours | bleu ciel (0,42 ; 0,74 ; 1,00) | `Play` (triangle) | En cours / In progress / En curso | 5,3 / 5,2 | 4,9 |
| Réussi / effectué | menthe claire (0,62 ; 0,95 ; 0,72) | `Check` (coche) | Réussi / Done / Hecho | 8,2 / 8,0 | 7,8 |
| Échoué (à retenter) | corail clair (1,00 ; 0,64 ; 0,46) | `Retry` (flèche circulaire) | À retenter / Try again / Por reintentar | 5,6 / 5,4 | 4,6 |
| Verrouillé (+ condition) | gris (0,66 ; 0,68 ; 0,71) | `Padlock` (cadenas) | Verrouillé · <condition> | 4,8 / 4,7 | 4,6 |
| Nouveau | rose (1,00 ; 0,60 ; 0,88) | `Star` (étoile) | Nouveau / New / Nuevo | 5,6 / 5,5 | 4,8 |
| Conseillé | turquoise (0,30 ; 0,90 ; 0,86) | `Flag` (fanion) | Conseillé / Recommended / Recomendado | 7,0 / 6,8 | 6,5 |
| Équipé | or plein (accent), texte encre | `Clothing` (porté) | Équipé / Equipped / Equipado | encre sur or 13,8 | 13,0 |
| Possédé (rangé, dans le sac) | blanc cassé (0,90 ; 0,92 ; 0,95) | `Bag` (sac) | Possédé, Rangé, Dans le sac, À la maison | 9,1 / 8,8 | 8,6 |

- **Choix des teintes** : fait et à faire s'opposent sur l'axe jaune–bleu-vert et par la luminance, jamais vert contre rouge. Les cinq états d'une liste (à faire, en cours, réussi, échoué, verrouillé) restent séparés de ΔE ≥ 20 deux à deux en protanopie, deutéranopie et tritanopie (`ItemStatusTests.CoreListStatesStayDistinctForColourBlindPlayers`). Nouveau et conseillé se confondent en deutéranopie : l'icône et le libellé les séparent.
- **Fond réel** : carte du kit `CardIdle` (0,20 ; 0,25 ; 0,29 ; 96 %) sur le panneau (0,02 ; 0,03 ; 0,045 ; 92 %) sur la scène, **composés en espace linéaire** (projet en couleurs linéaires) : `ItemStatuses.CardOver`. Bornes : scène noire et blanche ; « ciel » (0,45 ; 0,55 ; 0,62) donne les mêmes valeurs à 0,1 près. Simulation : Machado 2009, sévérité 1, en linéaire (`ItemStatuses.Simulate`, même matrice que `tools/cvd_simulate.py`).
- **Pastille d'état** (`Widgets.StatusChip`) : icône + libellé dans la couleur de l'état sur fond sombre (« équipé » : fond or plein, encre). Elle garde sa couleur quand son bouton a le focus (`UiKit.KeepColor`).
- **Carte d'état** (`Widgets.StatusCard`) : barre de 4 px et icône de l'état, titre, ligne d'état (« À retenter · 2 essais », « Verrouillé · après la leçon 6 ») ; fait : titre atténué. **Titre de groupe** avec compteur à droite (`Widgets.GroupHeader`, « 3 / 7 faits »).

### Piège : couleur d'un bouton multipliée deux fois

`UiKit.Tint` met la même couleur sur l'image du bouton et sur la teinte de son état : Unity **multiplie** les deux (en linéaire). Une carte `CardIdle` sortait presque noire (mesuré 0, 1, 1) et une carte choisie `TabOn` sortait brune (encre sur brun : 2:1). `UiTheme.ForTint(couleur voulue)` donne la racine carrée en linéaire : le produit retombe sur la couleur voulue. Utilisé par `Widgets.CardTint` (cartes de liste du kit, cartes et catégories du sac). Les autres boutons gardent leur rendu actuel (mesuré dans les captures des lots précédents).

### Ordre de lecture et compteurs

`ItemStatuses.ReadingOrder` : dans chaque groupe, **à faire** (conseillé, à retenter, à faire), puis **en cours**, puis **verrouillé**, puis **faits**, l'ordre d'origine gardé dans chaque famille (le parcours de l'école reste dans l'ordre). Les faits sont **repliés** derrière « Voir les réussis (n) » (bouton du groupe ; la ligne choisie reste visible). `ItemStatuses.Count` donne « 3 / 7 faits ».

### Écrans

- **Défis** (`Missions/MissionsMenu.cs`) : sous-onglets avec compteur (« École 5/35 ») ; indice « À faire en haut, réussis repliés en bas. » ; leçons (la prochaine est « Conseillé », verrouillée : « après la leçon 6 »), missions (échouée : « À retenter · n essais », réussie : « Réussi · meilleur … », en cours), **nouveau groupe Personnages** (quêtes des PNJ, `Sim/Hud/QuestLog.cs` : colis de Matylde, gant de Gaspard, défis d'Elias, Adan, Chusín… ; fiche : à qui parler, état, récompense), **Sommets et photos** en cartes d'information (à faire : consigne et récompense ; faits : une ligne, repliés), stages, compétitions (« inscription à l'abri », « meilleur rang n »). Récompense visible (pièce + nombre) pour tout ce qui reste ; atténuée si verrouillé. Objectif suivant : fanion et turquoise « conseillé » (plus de vert seul).
- **Bug corrigé** : un voile gris translucide couvrait la liste des Défis (le filet du volet « Comment gagner des pièces », frère du panneau, restait affiché volet fermé). Bouton « Arrêter la mission » réduit au lieu d'être coupé ; la consigne suit le titre de la fiche.
- **Aller à…** : groupe avec lieux secrets : « 1 / 2 trouvés » ; secret à trouver : carte verrouillée « Verrouillé · secret à découvrir à pied » ; secret trouvé : pastille « Secret trouvé » (état nouveau). Cartes désactivées (hors marche) lisibles au lieu de noires.
- **Boutique** : état de chaque carte en pastille : « Équipé 1/4 » (or plein), « Possédé 1/4 », « Actif » (accessoire), « Manque 8 » (verrouillé, pièces manquantes) ; sinon le prix.
- **Sac** (`HikeFly/HikeFlyBag.cs`, refait) : voir ci-dessous.
- **Carte** : filtres sur deux rangées (la douzième puce sortait du panneau), coche sur chaque catégorie affichée ; légende du repère de quête dans l'aide.
- **Réglages** (et tout `UiKit.ToggleRow`) : « Oui » / « Non » écrit à gauche de l'interrupteur.
- **Titre** : la langue choisie porte une coche, texte encre sur l'or.
- **Bulletin** : pastilles déjà écrites (« Conseillé », « Praticable ») ; non modifié (fichiers `PlayHud`, hors lot).

### Sac (demande du client)

- **Catégories** (colonne de gauche, avec leur nombre) : Voiles, Sellettes, Secours, Casques, Vêtements, Accessoires, Objets (consommables), Collection (`GearCompare.Order`).
- **Cartes** (deux colonnes) : vignette du coloris et icône, nom sur deux lignes, état (« Équipé », « Rangé », « Dans le sac », « À la maison », « À trouver ») et poids. Résumé : « Sellettes : 3 · 1,9 kg portés » ; charge totale en haut (« Charge : 13,3 / 18 kg » et jauge en mode sac limité).
- **Aperçu 3D** (`GearPreview` « sac », comme la boutique) : l'objet choisi est montré sur le pilote (voile en vol, sellette assise, tenue) ; tourner : glisser, pavé 4 6 8 2, stick droit ; zoom : molette, + / −, gâchettes LT / RT. « Essayer sur le pilote » garde l'article dans l'aperçu pendant qu'on parcourt le sac ; rien ne change avant « S'équiper ». À la fermeture, la tenue réelle revient (`GearLook.Apply`).
- **Fiche** : nom, état, poids, niveau ; voile : classe, finesse, vitesse bras hauts ; **comparaison avec l'objet porté** (`GearCompare.Rows`) : voile : finesse, vitesses, taux de chute, poids, classe EN ; sellette : poids, traînée, protection, niveau ; flèche ↑ ↓ **et** mot (« mieux », « moins bien », « plus exigeant ») ; puis l'effet de la sellette. Actions en bas : S'équiper, ou Utiliser / Abandonner.
- **Navigation** : catégories en colonne, cartes en grille, essai, actions, Fermer ; aide du pied selon le périphérique (`V33L_BAG_HINT_KEYS` / `_PAD`, relue au changement).

### Vérification

- Tests : `sim-tests/ItemStatusTests.cs` (15 : icônes et libellés uniques, contraste ≥ 4,5 sur le fond réel avec et sans daltonisme, pastille sur carte dorée, ΔE ≥ 20 des états de liste, règles d'état, ordre de lecture, compteurs, composition linéaire, quêtes, comparaison voile et sellette, catégories).
- Captures : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33LisibiliteCaptures.Run -captureTag avant|apres [-captureLang en|es] [-captureSets 1280x720]`. La sauvegarde de test est créée dans le script (leçons, missions réussies et échouées, mission en cours, défis, stages, compétition, quêtes, un secret trouvé, voile Rufus, sellettes de course et cocon) ; la sauvegarde du joueur n'est pas touchée. Sortie : `unity/ChMickair/Captures/v33_lisibilite/`.
- Daltonisme : `python3 tools/cvd_simulate.py unity/ChMickair/Captures/v33_lisibilite --only apres_` écrit `<nom>__protan.png`, `__deutan.png`, `__tritan.png`.

### Reste

- Liste des Défis courte (200 px : trois cartes visibles) ; l'objectif suivant et « Comment gagner des pièces » prennent le bas de la page.
- Les autres boutons du jeu gardent la double multiplication de couleur (rendu plus sombre que la valeur écrite) : à reprendre écran par écran avec `UiTheme.ForTint`, captures à l'appui.
- Bulletin et HUD (`PlayHud`) non modifiés (autre lot en cours).

**Retouches** : Défis : liste de 232 px (titre et trois cartes) avec l'objectif suivant en tête, titres et lignes d'état à taille constante sur deux lignes au besoin (`StatusCard` grandit), textes de la fiche à sa largeur, « Mes brevets » à gauche. Sac : cadres au fond `Panel` du kit (`ForTint` reste réservé aux cartes), fiche sans barre et jusqu'à 16 px des boutons. Conseil de voile : la voile portée hors boutique (Rufus) compte.

## 15. Menus agrandis, palette 60 / 30 / 10 et boutique à filtres (retour client, 2026-12-14)

> **Charte graphique (2026-12-15)** : la palette, la police (Sora), les tokens (rayon 12, ombres, contours, opacités) et les
> usages permis / interdits sont désormais définis dans **[`charte-graphique.md`](charte-graphique.md)** — source unique
> `Sim/Hud/BrandPalette.cs`. Le bouton principal est **teal** (plus or) ; l'or est réservé aux événements, au focus et aux détails.
> Les valeurs ci-dessous sont l'historique du 2026-12-14.

Retour client après essai en jeu : boutique « pas facile de naviguer et trouver ce que je veux », noms de leçons tronqués, réglages dont
la musique recharge à chaque option. Consigne : « tous les menus plus grands, plus lisibles, meilleure navigation, penser couleur
règle 60 / 30 / 10 ». Captures (français, anglais, espagnol) : `unity/ChMickair/Captures/v34_menus/` (dossier ignoré par git ;
`tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V34MenusCaptures.Run -captureDir <dossier> -screen-width 1600 -screen-height 900`).

### Palette 60 / 30 / 10 (`UiTheme`, valeurs testées dans `Sim/Hud/MenuMetrics.cs` → `MenuPalette`)

| Part | Rôle | Couleur (sRGB) | Où |
|---|---|---|---|
| **60 %** | Dominante neutre | `Dominant` = `Panel` (0,02 · 0,03 · 0,045, 92 %) | Fond des panneaux, des pages, des fenêtres |
| **30 %** | Secondaire | `Secondary` = `CardIdle` (0,20 · 0,25 · 0,29) ; `SurfaceIdle` / `TabOff` (ardoise) | Cartes et lignes de liste, boutons non actifs, onglets non choisis, sélecteurs |
| **10 %** | Accent, **une seule** couleur d'action | `Accent` (or 1 · 0,86 · 0,45) ; `TabOn` (or sourd) ; `PrimaryIdle` (or franc) | Sélection (onglet, ligne), bouton principal (Acheter, Équiper, Commencer, Reprendre), prix et valeurs importantes, titres de section, focus clavier, interrupteurs allumés, remplissage des curseurs |
| états | Réservées aux états, jamais au décor | `StateSuccess` (vert menthe), `StateWarning` (orange doux), `StateDanger` (corail) ; brique pour « Quitter » | Messages de réussite, avertissements (PTV, niveau, sac), actions qui quittent |

Ce qui a été retiré des menus : le **vert de montagne** du bouton principal et des interrupteurs (devenus or), le **cyan** des curseurs (or),
les couleurs d'icônes par type de lieu dans « Aller à… » (une seule couleur neutre ; la forme de l'icône distingue le type), les badges de
niveau à quatre couleurs de la boutique (le niveau est écrit : `●●○○ Intermédiaire`), le beige `Head` des titres (accent). Les neuf états de
liste (`ItemStatuses` : à faire, en cours, fait, à retenter, verrouillé, nouveau, conseillé, équipé, possédé) gardent leurs couleurs
testées (daltonisme, contraste ≥ 4,5 : `ItemStatusTests`) : ce sont des états, toujours accompagnés d'une icône et d'un libellé.

Règles : texte principal blanc 95 % sur 60/30 % ; texte sur l'accent = **encre** (`UiTheme.Ink`, contraste ≥ 7 : onglet choisi, bouton
principal, ligne choisie) ; au plus une couleur d'accent par écran ; la couleur n'est jamais seule (icône ou texte avec). `ToggleStyle`
(onglet ou ligne « choisi ») et `Role.Primary` passent par `ForTint` : sans cela, la double multiplication de couleur les rendait brun
foncé (texte illisible, vu sur la capture de la boutique).

### Noms des tokens (à réutiliser)

- Couleurs (`UiTheme`) : `Dominant` (= `Panel`), `Secondary` (= `CardIdle`), `Accent` (= `Focus`), `TabOn` / `TabOnHigh` (sélection), `PrimaryIdle/High/Press` (bouton principal, or), `Ink` (texte sur accent), `StateSuccess`, `StateWarning`, `StateDanger`. Valeurs pures : `Sim/Hud/MenuMetrics.cs` (`MenuPalette`).
- Tailles de texte : `UiTheme.Size(TextSize.Display|Title|Heading|Body|Caption)` = 34, 26, 21, 18, 18 ; agrandies par `UiTheme.MenuScale` (1,25) dans les menus.
- Espacements : `UiTheme.Space.Tight` 8, `Default` 16, `Section` 32 ; `UiTheme.Pad(TextSize)`.
- Aides : `Widgets.ToggleStyle(button, on)`, `Widgets.Style(button, Role)`, `Widgets.FitEdge`, `UiTheme.ForTint`.

### Tailles : menus agrandis (`MenuMetrics`, `UiTheme.MenuScale` = 1,25)

Les panneaux de menu sont dessinés dans un repère logique puis agrandis d'un facteur unique de **1,25** : le texte de corps (18) vaut
**22,5 px** au repère 1600 × 896 (≥ 22), le titre de section (21) 26 px, le titre de menu (34) 42 px ; le padding suit la taille du texte
(`UiTheme.Pad` : 8, 16, 32). Espacements : 8 / 16 / 32 seulement (grille de 8 px, rien de changé).

| Fenêtre | Repère logique | À l'écran | Part de l'écran |
|---|---|---|---|
| Menu Échap (Aller à, Défis, Équipement, Météo, Pilotage, Réglages ; dialogues posés dessus) | 980 × 640 (était 900 × 620) | 1225 × 800 | 89 % de la hauteur, 77 % de la largeur |
| Boutique | 1200 × 640 (était 1304 × 640, texte 18 à l'échelle 1) | 1500 × 800 | 89 % de la hauteur, 94 % de la largeur |

Plus de « … » dans les listes : les noms passent à la ligne (trois lignes au plus, la carte grandit), les textes d'une ligne se réduisent
(jamais sous 70 %) au lieu d'être coupés. Défis : liste à 480 px (était 400), nom entier, état sur sa propre ligne, « Prochain objectif »
sur deux lignes au besoin (la liste se place dessous). Équipement, Météo, Pilotage et Réglages suivent la largeur de colonne de 440 px (était 400) ;
les lignes de réglage passent à 56 px, les sélecteurs à 40 px de haut (224 de large), les curseurs ont une zone cliquable de 32 px et une
poignée de 20 × 32, les interrupteurs font 60 × 32 ; la page Pilotage défile aussi à 100 % (lignes plus hautes).

### Boutique repensée (`Game/Shop/ShopWindow.cs`, `Sim/Hud/ShopListing.cs`)

- **Liste en une colonne** : vignette, **nom entier**, niveau en pastilles (`●●○○ Intermédiaire`) à gauche, état ou prix à droite, **sur la ligne du dessous**
  (plus de badge qui chevauche « Équipé »). Pastille d'état sombre dans la couleur de l'état : « Équipé » en accent, « Possédé » en blanc, « Manque 30 » en gris, prix en accent avec pièce.
- **Filtres et tri** (trois sélecteurs au-dessus de la liste) : **marque** (voiles : Niko, Piej, Nanard, Ch'Mick) ou **catégorie** (sellette, secours, veste, casque, gants, pantalon,
  chaussures, softshell), **niveau**, **tri** (catalogue, prix croissant ou décroissant, niveau croissant ou décroissant, nom). Compteur « 6 sur 24 affichés ». Les filtres repartent à zéro
  au changement d'onglet. La liste garde sa position d'une reconstruction à l'autre et montre toujours la ligne de l'article choisi. L'ancien niveau « gamme » (liste des marques, puis modèles) est supprimé : `OpenGamme(marque)` applique le filtre.
- **Fiche** : le nom, la norme, le **prix** (accent, avec pièce) et les boutons **Acheter / Équiper / Vendre** sont fixes en haut de la fiche ; les détails défilent dessous : tailles et statut PTV
  par taille, coloris, mesures (polaire mesurée `WingStall`), avertissements (PTV, niveau, sac, parakites, EN-D, hors EN), double appui hors PTV, caractère et effet de la taille (`WingAdvice`). Rien n'a été retiré du chantier voiles M3.
- **Clavier et manette** : ↑ ↓ parcourent la liste, → va à l'action principale de la fiche, ← revient à la ligne, **Tab / Maj + Tab** changent de zone (filtres, liste, aperçu, fiche),
  Début, Fin, Page ↑ et Page ↓ sautent dans la liste, **Entrée (ou A) sur l'article déjà choisi l'achète ou l'équipe** (jamais au clic de souris ; une voile hors PTV demande une seconde confirmation),
  Échap ferme, la molette fait défiler. Après un choix dans un filtre, le focus reste sur ce filtre. Aide des touches en bas de la fenêtre.

### Réglages : la musique ne recharge plus

**Cause** : la musique du menu (onglet Réglages, `TitleMusic`) était une instance créée par chaque `MainMenu`. Changer la **langue** ou la **taille du texte** reconstruit tout le HUD
(`PlayHud.Rebuild`) : un nouveau menu créait un second `TitleMusic` qui repartait de zéro (fondu d'entrée de 2 s) pendant que l'ancien, jamais éteint, continuait : la musique « rechargeait » et se doublait.
De plus, `InGameMusic.Apply` s'exécutait à chaque changement de n'importe quel réglage.
**Correctif** : instance unique `TitleMusic.OptionsInstance()` qui survit à la reconstruction ; `MusicPolicy.ForOptionsMusic(playing, wanted)` ne démarre ni n'arrête rien si l'état voulu est déjà celui du moment ;
`InGameMusic.Apply` compare l'interrupteur et le volume avec la dernière valeur vue (`MusicPolicy.Diff` puis `Reaction`) : une option sans rapport ne fait rien, le curseur de volume ne change que le volume, en continu.
Tests : `sim-tests/MenuRedesignTests.cs` (18, dont 6 sur la musique).

### À voir à l'écran

Navigation clavier et manette dans la boutique (Tab, Entrée sur l'article choisi) ; changement de langue et de taille du texte avec la musique des Réglages allumée ; menus à 125 % et 150 %
(Pilotage et Réglages défilent) ; boutique en anglais et en espagnol (noms longs) ; défilement de la fiche de la boutique avec la molette.

## 16. Navigation des menus (retour client, 2026-12-14)
Convention commune dans `docs/fr/ui-navigation.md` : flèches / stick pour se déplacer, **Tab / Maj + Tab et LB / RB pour les onglets** (menu pause),
Entrée / A pour valider, Échap / B pour revenir puis fermer, focus visible en or, premier élément utile sélectionné, mêmes touches rappelées en
bas de chaque menu. Pile des menus (`Sim/Hud/MenuStack.cs`) : jamais deux menus visibles, un seul Échap par image. Réglages : la musique ne
redémarre plus au changement d'une option (`MusicPolicy`, § 15) ; volume de la musique éteinte : « Éteinte » à la place du pourcentage.


## 17. Menu pause : sections des Réglages et vue conservée (retour client, 2026-12-14)
- Barre de sections (4 boutons du kit, hauteur 38 px, `SectionBarH` = 46) au-dessus de la zone défilante des Réglages ; palette 60 / 30 / 10 inchangée
  (boutons `Role.Normal`, focus doré), libellés réduits jusqu'à 75 % plutôt que tronqués.
- « Reprendre » (accent) reçoit le focus à l'ouverture. Aucun texte tronqué : les noms de pistes du sélecteur « Musique » se réduisent (14-18 pt).
- Règle : un contrôle n'agit que sur sa valeur (jamais défilement, focus ni reconstruction) ; voir `ui-navigation.md` § 5.
