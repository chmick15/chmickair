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
