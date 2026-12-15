# Identité visuelle Ch'Mickair — logo, charte, menus, écrans de base

Brief acté par le client le 2026-12-15 (remplace le brief « logo seul » du 2026-12-14). Aucune question
à poser : appliquer. Statut : 🔜 — à lancer après le pilote FBX et la fin de Photon.

## Contexte

Dépôt github.com/chmick15/chmickair (Unity 6000.5.8f1, URP, budget 0 €, assets CC0/OFL uniquement).
Toute l'UI est construite par code : `Game/UI/UiKit.cs` (fabrique commune, canevas 1600×900) utilisée par
TitleScreen, LoadingVeil, MainMenu (6 onglets), MissionsMenu, PlayHud, MapScreen, ShopWindow. Branding
actuel : `branding/` + `Assets/Branding/icon.png`. Le cahier `docs/fr/cahier-de-branchage.md` reste le
document maître (tester → documenter → montrer ; i18n `strings.csv` fr/en/es ; jamais de % nu ;
tolérance : 9 échecs préexistants au maximum sur main). Objectif : une identité NOUVELLE, moderne et
cohérente — le jeu montre ses pilotes, ses paysages et ses voiles — composants modernes, fonctionnels,
parfaits, SANS régression.

État existant à reprendre (ne pas jeter) : palette 60/30/10 et tokens `UiTheme` (`docs/fr/ui-guide.md`
§ 15), navigation commune (`docs/fr/ui-navigation.md`, `Sim/Hud/MenuStack.cs`, `MenuNavigation.cs`),
charte des messages (`docs/fr/ui-messages-charte.md`, `MessageZones`, `ModalOrder`, portées de
messages), mémoire de vue des menus (`MenuViewMemory`), barre de sections des Réglages.

## Ordre de travail (strict — chaque étape prépare la suivante)

### 1) Charte graphique — palette, typographie, tokens → `docs/fr/charte-graphique.md`
- Palette complète : couleurs nommées (hex + usage), dégradés doux autorisés, règle 60/30/10
  (60 % dominante : fonds et masses ; 30 % secondaire : voile, crêtes, cartes ; 10 % accent or :
  événements, focus, détails). Or réservé aux événements ; teal/actions aux boutons primaires ; rouge
  aux destructifs. Contraste WCAG AA minimum sur tous les textes, AAA sur HUD/valeurs/messages. Le logo et
  l'UI naissent de cette même palette : une seule source de vérité.
- Typographie : UNE police libre (OFL/CC0 — ex. Inter, Sora ou équivalent), 2 graisses maximum, chiffres
  tabulaires pour les instruments. Utilisée partout : UI ET logo.
- Tokens centralisés en constantes UiKit : rayons (12 px), espacements, ombres, épaisseurs — une seule
  ligne à modifier par valeur.
- Usages et interdits écrits.

### 2) Logo — refonte complète → `branding/` + icônes
- Symbole : pilote de DOS, silhouette pure et minimale (flat géométrique, aplats, bords nets) : casque
  intégral (esprit TSG), sellette marquée, voile portée ou juste derrière. Badass mais calme (« pilote
  qui maîtrise »). Arc de voile bas et large : jamais confondu avec un parachute.
- Composition horizontale : symbole à gauche, « Ch'Mickair » à droite, slogan en petites capitales
  espacées « SABÍA QUE VOLARÍA » (espagnol, conservé dans TOUTES les langues).
- Palette charte en 60/30/10 ; 4 variantes : fond sombre, fond clair, monochrome, accent inversé. Version
  simplifiée obligatoire lisible à 32 px (favicon / icône Unity).
- Police de la charte, nom en graisse forte.
- Livrables : SVG maître + 4 variantes + compacte ; PNG 32/128/512, itch_cover 630×500, github_social
  1280×640, splash, `Assets/Branding/icon.png` remplacée ; anciens fichiers dans l'historique git, tous
  les usages pointent vers les nouveaux.
- Tests à montrer : lisibilité 32/64/128 px côte à côte, AA sur fond sombre ET clair, monochrome net,
  aperçu in situ (itch, écran titre, coin GitHub).

### 3) Refonte des composants (dans UiKit — aucun écran réécrit à la main)
Boutons (idle/hover/press/disabled), interrupteurs, curseurs, pickers, cartes, champs de texte,
dialogues, barres de défilement : dégradés doux, coins 12 px, cartes éclairées, en-têtes illustrés par
des visuels du jeu. Non négociable : lisible à 150 % (Shrinkable conservé), focus clavier/manette
conditionnel (KeyboardNav), chaînage UiKit.Link intact, scroll-follow intact, daltonien (StatusColor
conforme dans la nouvelle palette), `HudOverlapCheck` vert sur tous les écrans, aucune régression (une
suite complète par étape, seule sur la machine).

### 4) Écrans de base — titre et chargement
- Montage dédié par captures d'éditeur : pilote + voile + vallée (`tools/branding/wing_gallery.py`,
  `docs/fr/voiles-planches/`, GearPreview, captures existantes — le pilote est désormais le corps FBX en
  tenue de vol) — 1600×900 + variante 21/9, dans la palette charte.
- Titre : montage en fond, voile calibrée pour AA, nouveau logo (horizontal + slogan), colonne de
  boutons restylée, sélecteur de langue, version, aide.
- Chargement : même imagerie + astuce (les 12 LOAD_TIP restent, sans doublon d'une partie à l'autre),
  barre honnête conservée (95 % jusqu'à la construction de la vallée).

### 5) Menus — 6 onglets conservés, harmonisés
Sites / Missions / Équipement / Météo / Vol / Réglages : structure inchangée (navigation chaînée), chaque
page au nouveau style, mêmes densités d'information, en-têtes d'onglets illustrés (vignette discrète :
montagne, école, voile…), Équipement avec vignettes plus grandes. Navigation : tick sonore très discret
au déplacement du focus ; ligne d'aide du pied contextuelle par onglet.

### 6) Les 4 décisions d'expérience actées
- HUD : mode « essentiel » PAR DÉFAUT — vario, altitude, cap ; GPS/carte/radio/technique à la demande.
  Les 3 modes restent dans les réglages. Hiérarchie : or = événement, blanc = consigne, vert = diagnostic.
- Panneau « Accessibilité » dans les réglages : daltonien, taille du texte, taille du focus, réduction
  des animations (toute nouvelle animation en tient compte).
- Onboarding : carte d'accueil actuelle + « chaperon » — 3 repères d'appel dans le monde (école, panneau
  météo, déco) qui disparaissent une fois visités.
- Feedback : renforcer l'or des événements (pop bref) + sons courts procéduraux (`Tone.cs`) : pièce,
  coche, erreur. Aucun asset payant.

## Méthode et quota
- Un plan bref d'abord (palette, police, silhouette du logo), validé par capture, PUIS la passe large.
- Sous-agents Haiku pour les inventaires (couleurs, tailles, clés i18n, usages du logo) ; l'orchestrateur
  dessine, décide, vérifie les diffs. Sonnet par défaut ; Opus seulement pour la palette, le logo et les
  bugs durs.
- UN rendu client par bloc (captures avant/après).
- Preuves : une capture par écran refait dans `docs/fr/preuves/` (JPG ≤ 1600 px), entrée CHANGELOG,
  journal du cahier § 7, commits propres, PR de retour vers main.
- **Priorité si quota court : 1) 2) 5) 3) 4) 6)** — palette et logo d'abord. Si arrêt : finir le bloc en
  cours, commiter, noter le point de reprise exact au journal (« repris ici »), s'arrêter.
