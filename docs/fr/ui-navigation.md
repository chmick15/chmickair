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
- Ordre au sol : fenêtre extérieure (moniteur, résultat) > bilan de vol > menu « Au sol » (`ModalOrder`).
- **Échap** : ferme le sommet ; s'il reste un menu dessous, on y revient (bulletin → pause) ; sinon le jeu reprend ; sans menu, il ouvre la pause.
  Un seul Échap par image (`TryConsumeEscape`) : l'appui qui vient de fermer un panneau ne rouvre jamais la pause.
- Le jeu est en pause et le curseur libre dès qu'un menu est ouvert, sauf le bilan de vol (le vol continue, curseur verrouillé ; Entrée ferme).

## 3. Espacements et tailles
Grille de 8 px, espacements 8 / 16 / 32 ; couleurs et tailles de texte : les tokens de `docs/fr/ui-guide.md` (palette 60 / 30 / 10, `UiTheme`).
Aucun nom tronqué « … » : retour à la ligne ou colonne unique.
