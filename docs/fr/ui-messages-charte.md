# Charte des messages à l'écran (chantier 2, UI/UX) — 2026-12-13

**Règle absolue : aucun message n'apparaît brut (clé non traduite), tronqué ou superposé à un autre texte.**
Preuve du défaut d'origine : `docs/fr/preuves/2026-12-09-ui-message-pliage-brut-centre.jpg`. Code : `Sim/Hud/MessageZones.cs`
(zones, priorité), `Sim/Hud/MessageQueue.cs` (file des événements de vol), tests `sim-tests/MessageChartTests.cs`.

## 1. Le défaut du pliage et sa cause

Pendant le pliage, quatre textes se disputaient le bas et le haut du centre : la progression (`PROGRESS_FOLD`, 214 px du bas),
l'invite de la voile au sol (`V33E_PROMPT_FOLDING`, « Pliage de la voile… · Espace maintenu : plus vite », 232 px du bas — elle
recouvrait la progression de 34 px), l'aide du haut (`HELP_FOLDING`, « Maintenir Espace : plus vite ») et, selon la taille de texte,
des pastilles à retour à la ligne. Résultat à l'écran : « Pliage de la Espace mainte » (deux textes l'un sur l'autre, coupé).
Correction : la progression est seule dans sa zone ; la touche est seule dans la rangée du bas ; l'aide du haut se tait.

## 2. Zones (une par rôle) — repère 1600 × 900, grille de 8 px

| Rôle | Zone | Position | Durée / file | Priorité |
|---|---|---|---|---|
| Sécurité (fermeture, décrochage, secours ouvert, oreilles, chute rapide) | ligne d'état du haut, sous l'aide | pile du haut (y = 24 + 48 + 8 + 48 + 8) | tant que l'état dure | 5 |
| Événement de vol (`Raise(EVENT_*)`, posé, arbre, crash, leçon/mission) | haut centre, sous le vario/GPS, x 352–1264 | y = 24, 1 ligne (au plus 220 px) | `MessageQueue` : 0,35 s par mot, 6 s pour une alerte, file de 6, la plus haute priorité passe devant | 4 |
| Progression (étalage, pliage, remise) | bas centre, **seule** | 288 px du bas, 624 × 48 | tant que dure l'action | 3 |
| Ramassage (toast) | bas gauche en vol, bas centre à pied | 64 px du bas (vol), 296 (pied) | file propre, 3 s | 2 |
| Conseil du moniteur | bas centre | 296 px du bas (vol), 192 (pied), 664 px | file propre, 7 s, minuterie figée si masqué | 1 |
| Touches (aide contextuelle de la voile au sol, F1) | rangée du bas, au-dessus des freins | 232 px du bas, 40 px de haut | tant que l'état dure | 0 |

Rembourrage : 8 px sous 24 px de police, 16 px au-delà (`MessageZones.PaddingFor`). Espacements : 8 (serré), 16 (défaut), 32 (section) seulement.
Progression et touches sont séparées de 16 px (232 + 40 + 16 = 288).

## 3. Priorité

`Sécurité > Événement de vol > Progression > Ramassage > Conseil > Touches` (`MessageArbiter`).
- La sécurité remplace l'aide contextuelle (touches) et le conseil, jamais l'inverse : un conseil ou une aide ne fait taire aucune alerte.
- La progression remplace le conseil (même colonne centrale) ; la touche « Espace maintenu : plus vite » reste, elle accompagne la progression.
- Les événements de vol et les ramassages ont leur zone propre : rien ne les masque.
- Un conseil masqué n'est pas perdu : sa minuterie est figée, il revient ensuite.
- Deux zones ne se recouvrent que si l'une fait taire l'autre (test `Conflicts`).

## 4. Pas de troncature

- Texte plus court (progression ≤ 40 caractères dans les trois langues, touche du bas ≤ 40) ou retour à la ligne avec cadre qui grandit
  (ramassage, conseil, événement : hauteur mesurée, bornée). Plus d'ellipsis « … » sur le ramassage.
- Taille auto bornée par le réglage « Taille du texte » (`UiKit.Fit`) ; test : aucune `fontSize` codée en dur au-dessus de 48 dans Play, UI, Missions, Competition.

## 5. Inventaire des textes éphémères

**En vol / au sol (`Game/Play`)** : progression `PROGRESS_SPREAD / FOLD / RIGHT` (`PlayHud.Vol.cs`, `_progressTxt`) ;
invites de touches `V33E_PROMPT_*`, `V33T_PROMPT_*` (`WingGroundPrompt` → `GroundInvite`) ; aide `HELP_*` (`GliderHelp`) ; état de sécurité
`FH_RESCUE / BIG_EARS / COLLAPSED / STALLED`, `FH_COLLAPSE_LEFT/RIGHT` (vue 1re personne), `ALERT_SINK` (chute rapide) ; panneau d'approche `APP_*` ;
guide de remise `REC_*` ; menu « Au sol » `GA_*` ; rappel PTV ; bandeau radio ; toast de ramassage (`Pickup`), conseil du moniteur (`Advice`, `ADVICE_TAG`).
**Événements de vol (`Paraglider.Raise`)** : `EVENT_WING_SPREAD/PACKED/UP`, `EVENT_TAKEOFF`, `EVENT_LANDED`, `EVENT_HARD_LANDING`, `EVENT_OBSTACLE_HIT`,
`EVENT_CABLE`, `EVENT_WING_STRIKE`, `EVENT_TREE`, `EVENT_COLLAPSE`, `EVENT_CANOPY_RIGHTED / WRONG_WAY`, `EVENT_OVERSHOOT`, `EVENT_RESCUE_*`, `EVENT_FALL_*`, `EVENT_CRASH*`,
`COBRA_*` ; tous passent par `ValleyBootstrap.OnGliderEvent` → `PlayHud.Message` (file `MessageQueue`, catégories Welcome < Toast < Event < Objective < Crash).
**Autres appelants de `PlayHud.Message/Pickup/Advice`** (≈ 83 appels) : `ValleyBootstrap` (46), `HikeFlyGame` (13), `MissionController` (11), `CompetitionController` (6),
`MapScreen` (3), `RegionRewards` (2), `ValleyBootstrap.LentWing` (1) : bandeaux de leçon, d'échec, de mission, de compétition, dialogues, boutique (hors périmètre de cette passe : écran d'achat).
Toutes les clés trouvées dans les sources (Raise, Message/Pickup/Advice, familles PROGRESS_/HELP_/EVENT_/ALERT_/FH_/APP_/GA_/REC_/ADVICE_/V33E_PROMPT_/V33T_PROMPT_)
sont contrôlées en fr/en/es par `EveryMessageKey_ExistsInThreeLanguages`.

## 6. Reste à vérifier à l'écran
Pliage et étalage en vol (une progression, une touche, aucune aide du haut) ; décrochage ou fermeture pendant une invite (l'invite s'efface) ;
ramassage long à 125 % et 150 % de taille de texte (retour à la ligne, pas de « … ») ; conseil de reprise masqué pendant le pliage puis de retour ;
position définitive de la zone « événements de vol » (haut centre, choix facultatif du client : mockup à proposer).

## 7. Règle des modales au sol (retours client 2026-12-14, « chevauchement des menus »)

**Jamais deux panneaux modaux visibles ensemble.** Code pur : `Sim/Hud/ModalOrder.cs`, tests `sim-tests/ModalOrderTests.cs`.
- Ordre : fenêtre extérieure (résultat de compétition, moniteur) > **bilan de vol** (`FlightBilanPanel`) > **menu « Au sol »** (`GroundActions`).
  Après un crash ou un posé, le bilan s'affiche seul ; à sa fermeture (Continuer, Entrée, Échap, B, ou Tab) le menu « Au sol » s'ouvre. Un menu
  ouvert qui perd la place se ferme (`GroundActions.Suspend`) et se rouvre seul ensuite.
- La liste d'étapes « Voile à remettre » (`REC_*`) n'est pas une modale : elle reste masquée tant que le bilan ou le menu est ouvert.
  Mêmes mots que le menu (« Redresser la voile », « Repartir », « Ranger la voile »), mêmes touches (Tab, Entrée, Haut, Espace).
- Menu « Au sol » : titre court « Au sol » ; l'action recommandée est la première possible (secours posé à remballer, sinon redresser, puis
  repartir ou ranger), marquée « Conseillé » et déjà sélectionnée ; les lignes impossibles sont grisées avec **une seule** ligne d'explication
  sous les lignes (`GroundMenu.SingleReasonKey`), jamais répétée par bouton. Le chevron ne recouvre plus le texte : le libellé s'écrit dans le
  « Titre » de la carte (à droite de l'icône), plus dans le « Texte » du bouton. Grille de 8 px, espacements 8 / 16 / 32.

## 8. Une aide n'est affichée que si son état est vrai maintenant (retour client 2026-12-14, « conseils de sol en vol »)

**Jamais d'invite d'action (« E : étaler la voile », « Espace : plier »…) dans un message à durée.** Les invites vivent dans une zone recalculée chaque
image à partir de l'état réel (`_invite`, `_help`, `WingGroundPrompt`) : table pure `Sim/Hud/AidRules.cs`, tests `sim-tests/V34AidScopeTests.cs`.
- Les toasts de lieu (`PlaceText`, `TOAST_ARRIVED`…) ne portent que le nom, l'altitude et un constat (« Décollage atteint ! »), sans touche.
- Chaque message a une **portée** (`MessageScope` : `Any`, `OnFoot`, `InFlight`, `Sim/Hud/MessageQueue.cs`). Les messages de marche sont `OnFoot` ;
  à la bascule marche / vol (`MessageQueue.SetContext`, appelé à chaque image par `PlayHud.Refresh`), à pied comme dans la file des conseils, tout
  message d'une autre portée est retiré, même si une fenêtre figeait son minuteur ; un message hors contexte est refusé à la pose.
- Téléportation (`ValleyBootstrap.PutAt` → `PlayHud.Relocated`) : accueil, toasts et événements d'avant sont retirés ; **alertes (Crash) et objectifs
  (Objective) restent**, ainsi que ce que la mission pose juste après.
- Même esprit pour les thermiques : aucune touche ni option muette. Sans thermique (matin, trop faible, rien à 3 km) : la sonde (U) le dit
  (`THERMAV_*`), un message par vol (60 s mini entre deux) quand la visualisation est activée, la légende de la carte et l'aide des Réglages aussi.
