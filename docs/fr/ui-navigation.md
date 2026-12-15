# Navigation des menus — convention commune (retours client 2026-12-14)

Valable pour le menu pause (Aller à / Défis / Équipement / Météo / Pilotage / Réglages), la boutique, le sac, la carte, le bulletin
météo, le glossaire, le bilan de vol et le menu « Au sol ». Code pur : `Sim/Hud/MenuStack.cs`, `Sim/Hud/MenuNavigation.cs`,
`Sim/Hud/ModalOrder.cs` ; tests `sim-tests/MenuStackTests.cs`, `ModalOrderTests.cs`.

## 1. Touches

| Geste | Clavier | Manette | Souris |
|---|---|---|---|
| Se déplacer | flèches | croix / stick gauche | survol = focus |
| Changer de zone ou d'onglet | Tab / Maj + Tab | LB / RB | clic sur l'onglet |
| Valider | Entrée | A | clic |
| Retour, puis fermer | Échap | B | — |
| Faire défiler | flèches (le focus suit) | stick | molette |

- Le **focus est toujours visible** (cadre et fond de l'accent or) dès qu'on navigue au clavier ou à la manette ; à la souris, seul le survol.
- À l'ouverture, le **premier élément utile** est sélectionné (`MenuNavigation.FirstUseful`) : l'onglet courant, ou la première ligne possible
  (menu « Au sol » : l'action « Conseillé »).
- Les **mêmes touches sont rappelées en bas de chaque menu** (`MENU_NAV`, `MENU_NAV_PAD`, `GA_HINT`, `SHOP_KEYS`), selon le dernier périphérique utilisé.
- Une option indisponible est **grisée avec une seule ligne d'explication** (jamais répétée par bouton) ; une option dont la valeur n'agit pas
  (musique éteinte) l'écrit à la place de la valeur (« Éteinte »).

## 2. Apparition : une pile, jamais deux menus

`MenuStack` : seul le sommet de la pile est visible.
- Le bulletin et le glossaire s'ouvrent **par-dessus** le menu pause (boutons du menu) ; tout autre menu est **refusé** tant qu'un menu est ouvert
  (carte par-dessus une fenêtre du jeu : refermée aussitôt, `PlayHud.SyncMenuStack`).
- **« En ligne »** (chantier 3, `MainMenu.Online.cs`) est un dialogue du menu pause comme « Sauvegarde » ou « Affichage » (bouton du pied) : pas un `MenuKind` de plus ; Échap ou B le referme avant le menu (`CancelQuitConfirm`). En manche en ligne, le menu pause s'ouvre sans arrêter le temps (les autres pilotes volent) ; les tableaux de fin de manche libèrent le curseur et arrêtent le jeu local (`OnlineController.ResultsVisible`).
- Ordre au sol : fenêtre extérieure (moniteur, résultat) > bilan de vol > menu « Au sol » (`ModalOrder`).
- **Échap** : ferme le sommet ; s'il reste un menu dessous, on y revient (bulletin → pause) ; sinon le jeu reprend ; sans menu, il ouvre la pause.
  Un seul Échap par image (`TryConsumeEscape`) : l'appui qui vient de fermer un panneau ne rouvre jamais la pause.
- Le jeu est en pause et le curseur libre dès qu'un menu est ouvert, sauf le bilan de vol (le vol continue, curseur verrouillé ; Entrée ferme).

## 3. Espacements et tailles
Grille de 8 px, espacements 8 / 16 / 32 ; couleurs et tailles de texte : les tokens de `docs/fr/ui-guide.md` (palette 60 / 30 / 10, `UiTheme`).
Aucun nom tronqué « … » : retour à la ligne ou colonne unique.

## 5. Menu pause : place conservée et sections (retour client, 2026-12-14)

- **Un réglage ne déplace jamais la page ni le focus.** Curseur, bascule ou liste : seules les valeurs de la page active sont relues, en place
  (`MainMenu.RefreshValues`) ; aucune reconstruction, sauf langue, taille du texte ou disposition du clavier, et alors l'onglet, le défilement
  de chaque zone et le contrôle sélectionné sont rétablis (`MainMenu.CaptureView/RestoreView`, `Sim/Hud/TextScaleRebuild.cs`, `MenuViewMemory`).
- **Le défilement suit le clavier et la manette, pas la souris** (`UiKit.ScrollFollow`, `MenuNavigation.ShouldRevealOnSelect`) : un clic ou un
  glissement sur un curseur laisse la page où elle est. Même suivi sur Réglages, Pilotage, Missions, Équipement, Aller à, boutique et sac.
- **À l'ouverture, « Reprendre » (action principale, accent) est sélectionné** quand une partie est en cours (Entrée reprend le jeu) ; sinon l'onglet courant.
- **Réglages** : barre de sections **Jeu / Son / Affichage / Pilote et code** au-dessus de la page défilante ; ← → entre sections, Entrée défile
  jusqu'à la section (en place, le focus reste sur la section), ↓ entre dans les réglages, ↑ remonte à l'onglet. Un seul Échap par niveau (`MenuStack`).
- **Musique** : l'onglet Réglages joue la piste du jeu (aperçu) quand la musique est allumée ; « Musique : Automatique / piste » juste sous le volume.
- Limite connue : la colonne de navigation à gauche (Reprendre / Aller à / … / Quitter) n'est pas faite : la mise en page à deux colonnes de 440 px de
  chaque onglet (≈ 70 constantes de largeur, Missions comprises) n'y tient pas sans réécriture ; les onglets restent en haut.

## 6. Tick de focus et aide contextuelle (bloc 5, 2026-12-15)

- **Tick sonore** : un « tic » de 14 ms, très doux, quand le focus **change sous l'effet d'une touche de navigation** (flèches, Tab, croix, stick, LB / RB) dans
  le menu pause. Jamais à l'ouverture, ni pour une sélection programmatique (reconstruction, retour de focus), ni à la souris.
  Procédural (`Sim/Audio/FocusTick.cs`, oscillateur `Tone`, hauteur 2 100 Hz, enveloppe sans clic), joué par `GameAudio.PlayFocusTick`.
  **Limiteur** : écart minimal 70 ms et au plus 8 ticks sur une seconde glissante (une flèche maintenue ne fait pas de rafale).
  **Niveau** : 0,16 (le clic d'interface vaut 0,8) × volume général (celui des effets et de l'interface). **Muet** avec « Réduire les effets »
  (Réglages > Affichage > accessibilité) ou volume nul.
- **Aide du pied contextuelle** : la ligne change avec l'onglet (`Sim/Hud/MenuHelp.cs`, clés `MENU_HELP_<ONGLET>` et `MENU_HELPS_<ONGLET>`).
  Aller à : lieu, y aller, carte, fermer · Défis : section, défi, détails ou départ · Équipement : article, essayer puis « S'équiper », tourner l'aperçu ·
  Météo : réglage, changer, ouvrir la liste, bulletin · Pilotage : parcourir, régler, activer · Réglages : section, réglages, aller à la section.
  Règle inchangée : **une seule ligne** ; la version complète à 100 % si elle tient (≤ 125 caractères), la **courte** à 125 / 150 %. Touches de la manette
  quand elle est le dernier périphérique (`{kb:…}{pad:…}`).
