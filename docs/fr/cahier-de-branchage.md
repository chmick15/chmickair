# Cahier de branchage général — ChMickair

> ## 📋 Message d'introduction pour Claude (à copier-coller tel quel)
>
> Tu travailles sur le dépôt `chmick15/chmickair` (simulateur Hike & Fly, Unity 6000.5.8f1).
> Lis en entier `docs/fr/cahier-de-branchage.md` (ce document) avant toute action : il liste tout
> ce qui a été préparé en amont, l'ordre de travail, et les règles du dépôt. Le design est tranché
> et documenté — ton travail est de **vérifier et brancher**, pas de redessiner.
>
> 1. Travaille les chantiers dans l'ordre du § 3, un chantier à la fois, une branche par chantier.
> 2. Pour chaque chantier, le document spécialisé référencé est ta consigne détaillée
>    (fichiers, valeurs, critères d'acceptation, tests). La **carte du dépôt** (§ 2 bis) renvoie
>    vers chaque dossier, fichier de code, suite de tests et outil de chaque partie — commence
>    par là pour savoir où ouvrir. Ne modifie rien que ces documents ne demandent pas.
> 3. À chaque élément terminé : passe son statut à ✅ ici et dans le document spécialisé, ajoute
>    une ligne datée au journal (§ 7), mets à jour `docs/CHANGELOG.md`, et passe les tests (§ 8).
> 4. Ne décide jamais seul une question marquée ❓ : liste-la au client et attends sa réponse.
> 5. Si un comportement en jeu contredit un document, fais une mesure au banc pour vérifier,
>    puis corrige le document OU le code — et explique dans le journal lequel des deux avait tort.
> 6. Règles permanentes (§ 8) : tester → documenter → monter ; budget 0 € ; assets
>    procéduraux/CC0 ; secrets jamais commités ; commits sans GPG.
> 7. **Règle de jouabilité (chantier 8, non négociable)** : aucun élément jouable (leçon,
>    mission, défi, compétition) n'est livré sans avoir vérifié **C1–C4** de
>    `verifications-jouabilite.md` — toujours une action à faire et à apprendre ; réalisable
>    de bout en bout (décollage, vol, atterrissage si nécessaire) ; conditions qui permettent
>    le vol ; zéro bug. Navigation fluide et logique, chaque chose compréhensible en un
>    regard, menus impeccables. Tout élément qui bloque (ex. décollage impossible sur le
>    « Défi Vol Rasant suivi ») est un **bug prioritaire** à corriger immédiatement.
>
> **Avant tout travail, fais l'action 0 toi-même** : sur GitHub, fusionne les PR dans l'ordre
> **#7 → #9 → #10 → #11** — une par une, en vérifiant que le CI est vert entre chaque (chaque PR
> contient les précédentes, toutes `MERGEABLE` au 2026-12-09). La PR **#6 (musiques
> d'ambiance)** est déjà intégrée dans #11 : elle se marquera « merged » automatiquement quand
> #11 fusionnera — ne la fusionne pas séparément. La PR **#8 (ancienne gamme de 16 voiles)** est
> **obsolète** (remplacée par #7, gamme de 20) : ferme-la sans la fusionner. Le reste de ce
> document suppose que `main` contient tout. Si une PR n'est pas fusionnable ou qu'un test
> échoue, arrête-toi et signale-le au client au lieu de forcer. Rends compte après la fusion,
> puis avant d'attaquer le chantier 3 (multijoueur : il touche le code de vol).

---

> **Document vivant** : point d'entrée unique de tout le branchage. Chaque chantier détaille ses
> spécifications dans un document spécialisé ; ce document général donne la vue d'ensemble, l'ordre
> de travail et le journal central. Légende : ✅ fait · 🔜 à faire · ❓ décision client à prendre.

## 1. Le projet en deux minutes

Simulateur Hike & Fly open source (GPL-3.0) : monde alpin généré par code, simulation physique
propre à 120 Hz (parapente à caissons, pendulaire, incidence, fermetures, décrochage), 20 voiles
mesurées au banc, météo/thermiques analytiques, boutique, carrières et compétitions. Objectif des
prochaines étapes : brancher ce qui a été **préparé, mesuré et spécifié** en amont dans quatre
branches (PR #7, #9, #10, #11), dans le respect de la méthode du dépôt.

## 2. Chantiers préparés (état à la création de ce document)

| # | Chantier | Branche / PR | Document spécialisé (la consigne détaillée) | État préparation |
|---|---|---|---|---|
| A | **Voiles** : 20 modèles mesurés en soufflerie, boutique, visualiseur, comportement réaliste + écran d'achat | PR #7 (branché) + cahier | `docs/fr/cahier-branchage-voiles.md` (M1–M6, E1–E8) | ✅ spécifié — branchage 🔜 |
| B | **Multijoueur** : socle réseau testé, kit de branchage, 5 disciplines en ligne | PR #9 (socle testé 29/29) | `docs/fr/multijoueur-branchage.md` (8 étapes) + `docs/fr/regles-disciplines-en-ligne.md` (écrans, i18n, config, 7 tests) | ✅ spécifié — ✅ **branché, Fusion compris (2026-12-14)** : étapes 0–7 faites ; transport Photon Fusion 2 éprouvé à deux instances (Mac, cloud `eu`), reste à valider à l'écran par le client (`multijoueur-branchage.md` § 0) |
| C | **Promotion** : branding, planches, fiches itch FR/EN, plans de captures | PR #10 (docs + assets) | `docs/fr/promotion-plan.md` + `docs/fr/captures-a-prendre.md` | ✅ préparé — publication 🔜 |
| D | **Météo/thermiques** : analyse et 7 propositions chiffrées P1–P7 | PR #11 (analyse) | `docs/fr/meteo-thermiques-ameliorations.md` (P1–P7, ordre conseillé) | ✅ spécifié — branchage 🔜 |
| E | **Voiles par discipline** : 4 fiches proposées, conseil boutique, déblocage par palmarès | (dans PR #7) | `docs/fr/voiles-par-discipline.md` (plan en 6 étapes) | ✅ spécifié — branchage 🔜 |
| F | **UI/UX** : passe complète sur l'affichage des messages (aucun texte brut, tronqué ou superposé) | (nouveau — spec dans le § 3, chantier 2) | preuve : `docs/fr/preuves/2026-12-09-ui-message-pliage-brut-centre.jpg` | 🟡 code fait (13/12), à valider à l'écran |
| G | **Leçons, missions et défis** : recommandation complète des 18 leçons (niveau débloqué, voile conseillée, déblocages), **actions de validation du joueur partout** (leçon par leçon § 2 sexies, étapes guidées de mission MS5, déroulé du défi), conseils d'échec enrichis, moniteur contextuel | (dans PR #7, analyse nouvelle) | `docs/fr/lecons-ecole-ameliorations.md` (L1–L6 + § 2 bis à 2 sexies, ~5 j) | ✅ spécifié — L1–L3, MS1–MS3 branchés ; **L4, L5 branchés, L6 (briefs) branchée, circuit partagé en attente du multijoueur** (2026-12-14) ; MS4–MS5, défi du jour 🔜 |
| H | **Musiques** : 4 thèmes procéduraux « Ciel Bémol » / « Vallée » (branchés, PR #6) + **« Volt »** (speedfly/compétitions, ✅ usages et mix actés) + **« Veridis Futura »** (longue forme 5 min, multijoueur) + **« Dale Tiempo al Tiempo »** (progressive house cinématique 2 min 43, usage ❓) à transcrire | PR #6 (absorbée dans #11) | `docs/fr/musique-ambiances.md` (maquettes Strudel, propositions par pièce) | ✅ 4 pistes branchées — « Volt », « Veridis », « Dale » 🔜 (❓ § 5) |
| I | **Retours de vol 10/12** : secours à refondre, états du pilote (couché/lac), leçons à hauteur suffisante, mobile du pilote (photos, journal de vol), pilote renommé **JIMENA JULEZ** (tenue style Kim Possible, pas d'âge), bugs (carte, volume, double piste audio) | (nouveau — retours client) | `docs/fr/retours-de-vol-2026-12-10.md` (7 sections, 4 preuves) | ✅ §§ 3a–3d, 4, 1, 5 faits (2026-12-13) ; § 3e (dimensionnement) et § 6 (mobile) 🔜 |
| J | **Vérification jouabilité complète** : chaque leçon/mission/défi/compétition doit avoir une action à faire et à apprendre, être réalisable de bout en bout (décollage, vol, atterrissage si nécessaire), conditions de vol garanties, zéro bug, navigation fluide et logique, menus impeccables. Bug prioritaire V1 : décollage impossible sur « Défi Vol Rasant suivi » (relief) — V1 n'est qu'un exemple, chaque élément vérifié et ajusté, meilleure distinction des 4 familles | (nouveau — retours client) | `docs/fr/verifications-jouabilite.md` (règle C1–C4, V1, méthode) | 🔜 spec — branchage 🔜 |
| K | **Cours acro — 6 figures** : Wing Over, SAT, Hélicoptère, Infinity Tumbling, Spirale Asymétrique, Looping — explications, étapes pour réussir, physique top (facteur de charge G, rotations, énergie), hauteur minimale par figure, voiles adaptées | (nouveau — retours client) | `docs/fr/figures-acro-lecons.md` (tableau F1–F6, déroulé en 4 phases, physique à brancher) | 🔜 spec — branchage 🔜 |
| L | **FPV retravaillé — nouveau corps** cohérent avec la sellette : postures debout/assis/dorsal, bras et poings liés aux commandes (freins visibles), cocon/cuisses/élévateurs dans le champ, yeux recalés sur la posture assise | (nouveau — retours client) | `docs/fr/fpv-corps-sellette.md` (F1–F5, dépend du chantier 7) | ✅ fait 2026-12-14 (§ 6 du doc : postures `PilotPosture`, cadrage 16°, preuves `FpvCaptures`) |
| M | **Récompenses de vol libre** : bilan de vol après le posé — altitude gagnée, durée, temps au ras du relief, distance, thermiques exploités — paliers payés en pièces, plafond anti-farm | (nouveau — retours client) | `docs/fr/recompenses-vol-libre.md` (paliers ❓, branchage, ~1–1,5 j) | ✅ code fait 2026-12-13, à valider à l'écran (bilan de vol, paliers payés, plafond 30 ; remplace la paie en vol de `FlightRewardMeter`) |

Tout est déjà fusionné entre branches dans l'ordre : chaque PR contient les précédentes (A ⊂ B ⊂ C ⊂ D).
**Hors chaîne** : la PR #6 (musique) est fusionnée dans #11 (elle se clôturera seule) ; la PR
**#8 est obsolète** — son ancienne gamme de 16 voiles (Plume, Alto, Strato, Duo) a été remplacée
par les 20 modèles de #7 : à fermer sans fusionner.

## 2 bis. Carte du dépôt — où tout se trouve (renvois par chantier)

Chemins relatifs à la racine du dépôt. Le document spécialisé de chaque chantier est la consigne
; cette carte dit **où ouvrir** : documents, code, tests, outils, assets.

**Commun à tous les chantiers** :

- Méthode et contexte : `CLAUDE.md` (règles du dépôt), `docs/CHANGELOG.md` (journal obligatoire),
  `docs/cahier-des-charges.md`, `docs/fr/decisions-techniques.md`, `docs/fr/glossaire.md`.
- Code sim (pur C#, testable hors Unity) : `unity/ChMickair/Assets/Scripts/Sim/` — sous-dossiers
  `Flight/`, `Missions/`, `Competition/`, `Weather/`, `World/`, `Net/`, `Items/`, `Hud/`,
  `Radio/`, `Audio/`, `Core/`.
- Tests : `sim-tests/` (suite principale, net10.0/NUnit) + suites annexes `sim-tests-flight/`,
  `sim-tests-world/`, `sim-tests-missions/`, `sim-tests-weather/` (commandes et 9 échecs
  préexistants : § 8).
- Outils : `tools/` (`unity_batch.sh` build sans éditeur, `run_tests.sh`, `branding/`,
  `package_release.sh`, `serve_web.py`…).
- Preuves de jeu du client : `docs/fr/preuves/` (nommage dans le README du dossier).
- Outils : `tools/` (`unity_batch.sh` build sans éditeur, `run_tests.sh`, `branding/`,
  `package_release.sh`, `serve_web.py`…).
- Preuves de jeu du client : `docs/fr/preuves/` (nommage dans le README du dossier).
- Musique (déjà branchée, PR #6) : `Sim/Audio/AmbienceMusic.cs` +
  `Game/Audio/InGameMusic.cs` (fondu croisé, `SetTrack`), doc `docs/fr/musique-ambiances.md`,
  tests `sim-tests/AmbienceMusicTests.cs` ; restant : appels par état de jeu (chantier 6, § 3).
- Retours de vol 10/12 (chantier 7) : `docs/fr/retours-de-vol-2026-12-10.md` + 4 preuves
  `docs/fr/preuves/2026-12-10-*.jpg` ; code visé : `RescueChute` (secours),
  `Paraglider.State`/`PilotState` (états du pilote), `InGameMusic`/`TitleMusic` (bug double
  piste), rendu de la carte (rafraîchissement).
- Vérification jouabilité complète (chantier 8) : `docs/fr/verifications-jouabilite.md` ;
  éléments à contrôler : `Lessons.Build` (18 leçons), `MissionCatalog.cs` (10 missions),
  défi du jour (à créer), `CompetitionCatalog.cs` ; points de départ/relief : données de
  terrain et sites (`Sim/World/`), préréglages météo (`Sim/Weather/`) ; preuves dans
  `docs/fr/preuves/`.
- Cours acro (chantier 9) : `docs/fr/figures-acro-lecons.md` ; code visé : `Lessons.cs`
  (leçon `acro`, index 14), `Paraglider` (facteur de charge G, modes de rotation),
  `School.AdviceOf` (conseils d'échec figures) ; tests `sim-tests-flight/`.
- FPV — nouveau corps (chantier 10) : `docs/fr/fpv-corps-sellette.md` ; code visé :
  `Game/Paraglider/FirstPersonView.cs` (EyeOffset, ViewTiltDownDeg, FOV),
  `Game/UI/GearPreview.cs` (sellette v23, tenue Outfit), banc `BodyCaptures` ;
  dépend de la machine à états du pilote (chantier 7).
- Récompenses de vol libre (chantier 11) : `docs/fr/recompenses-vol-libre.md` ; code visé :
  `Sim/Missions/MissionProgress.cs` (`AddFlight`, nouveau `_milestones`),
  `Game/Missions/MissionController.cs` (fin de vol), `Game/UI/SaveFlash.cs` (sauvegarde),
  écran bilan de fin de vol ; tests banc d'accumulation.

| Chantier | Documents (spec) | Code | Tests | Outils / assets |
|---|---|---|---|---|
| **1. Voiles** | `cahier-branchage-voiles.md` (M1–M6, E1–E8, tableau stallCm, journal) ; compléments : `voiles-par-discipline.md`, `guide-des-voiles.md` | `Sim/Flight/WingSpec.cs` (20 voiles, `BrakeHandTravelCm`, `BigEarsSpan`), `Sim/Flight/Paraglider.cs` (physique, décrochage, oreilles), `Sim/Flight/FlightControls.cs` (`KeyBrakeMax`), `Sim/Items/ShopCatalog.cs` (boutique, écran d'achat M3) | `WingModelBenchTests.cs`, `WingRangeTests.cs`, `WingCatalogTests.cs` (banc M5) | visualiseur : `docs/fr/visualiseur-voiles.html` + `voiles-data.js` ; planches : `docs/fr/voiles-planches/` (21 PNG) |
| **1b. Leçons, missions, défis** | `lecons-ecole-ameliorations.md` (L1–L6, § 2 bis à 2 sexies, MS1–MS5, défi) ; contexte : `jalon-06-missions-ecole.md` | `Sim/Missions/Lessons.cs` (18 leçons + étapes `Build`), `Sim/Missions/School.cs` (moniteur), `Sim/Missions/MissionCatalog.cs`, `Tasks.cs`, `MissionProgress.cs`, `Sim/Hud/HikeFlySchool.cs` (4 vues), `MissionsMenu`/`MissionHud` | `V21Tests.cs`, `V22Tests.cs`, `V25SchoolTextTests.cs` ; `LessonReachTests.cs`, `LessonScenarioTests.cs` (sim-tests-missions) | clés i18n `LS_*`/`MS_*`/`SCH_*` dans `strings.csv` |
| **2. UI/UX** | spec dans le § 3 de ce document (chantier 2) ; preuve : `docs/fr/preuves/2026-12-09-ui-message-pliage-brut-centre.jpg` | `Sim/Hud/PlayHud.cs` (`_progressTxt` ≈ l. 1118, `PROGRESS_FOLD`), autres écrans de `Sim/Hud/` | `V25HudLayoutTests.cs`, `LocalizationTests.cs` | `strings.csv` (keys,fr,en,es ; `%s`/`%d`/`%.1f`/`%%`) |
| **3. Multijoueur** | `multijoueur-branchage.md` (kit 8 étapes, § 9 décisions) + `regles-disciplines-en-ligne.md` (5 disciplines, ~50 clés i18n, 7 tests) ; analyse : `multijoueur-photon.md` | socle testé `Sim/Net/` (`NetInput`, `NetSnapshot`, `NetReconciler`, `NetClock`, `NetSessionConfig`) + branchage sans Fusion : `INetTransport` / `FakeNetTransport`, `NetRoomClient`, `OnlineRound`, `IPilotSource`/`NetPilot`, `OnlineDisciplines`, `OnlineEconomyGuard`, `FakeLocalSession` ; jeu : `Game/Net/` (`OnlineController`, `OnlineViews`, `OnlineHudView`, `OnlineAvailability`), `Game/UI/MainMenu.Online.cs` ; `Game/Net/Fusion/FusionNetTransport` (assemblage `ChMickair.NetFusion`, `OnlineSelfTest`), `NetPeerTracker`/`NetTimeSync`/`NetBundle`/`NetChannelKey` (purs, `Sim/Net/NetPeerTracker.cs`) | `NetSessionTests.cs` (socle) + `OnlineNetTests.cs` (35 : transport, lobby, 7 tests d'acceptation, manche, déconnexion, mode local) + `FusionAdapterTests.cs` (11 : suivi des pairs, clés, lots, horloge NTP) ; test réel : `-chmNetTest` (`00-installation.md` A12) | secret : `unity/ChMickair/Assets/PhotonAppId.txt` (gitignore, chmod 600, jamais commité) |
| **4. Promotion** | `promotion-plan.md`, `captures-a-prendre.md` ; textes : `fiche-itch.md` (FR), `docs/en/itch-page.md` (EN) | 3 README (`README.md`, `README.fr.md`, `README.es.md`) | — (captures et builds) | branding : `branding/` + `tools/branding/generate_branding.py`, `wing_gallery.py` ; build : `tools/unity_batch.sh` ; publication : itch (butler) + release GitHub |
| **5. Météo/thermiques** | `meteo-thermiques-ameliorations.md` (P1–P7, P7 = 4 modes de visualisation) | `Sim/Weather/` (`ThermalField`, préréglages, bulletin), `Sim/World/ThermalViz.cs` (à créer, P7) | `sim-tests-weather/` (17/17) | — |

## 3. Ordre de travail

| Chantier | Contenu | Statut |
|---|---|---|
| **0. Fusionner les PR** | Sur GitHub, dans l'ordre **#7 → #9 → #10 → #11**, une par une en vérifiant le vert entre chaque (toutes `MERGEABLE`, chaque PR contient les précédentes). Le reste de ce document suppose que `main` contient tout. | 🔜 |
| **1. Voiles — comportement et achat** | Suivre `cahier-branchage-voiles.md` : M1 (plafond de frein par voile) → M2 (oreilles parakites) → M3 (écran d'achat taille/PTV) → M4 (guide pilote) → M5 (tests de régression banc) → M6 (vérif multijoueur). Puis `voiles-par-discipline.md` (4 fiches, conseil boutique, déblocage, secours au poids). | 🔜 |
| **1b. Leçons, missions et défis** | Suivre `lecons-ecole-ameliorations.md` dans l'ordre : **L1–L6** (recommandation complète au § 2 bis : niveau débloqué par leçon avec licences `decollage`/`cross`/`siv` et pièces, voile conseillée par leçon, déblocages missions/compétitions ; L3 briefs après M1/M2, L5 après M3, L6 après le chantier 3). **Règle absolue (§ 2 sexies)** : chaque leçon, mission et défi doit donner au joueur des actions explicites à faire pour valider — les 18 leçons l'ont déjà (étapes vérifiées, ne pas réduire) ; ajouter **MS5** (étapes guidées de mission, jalons non fatals + repères). **En parallèle, missions MS1–MS3** (§ 2 quater : voile recommandée par mission, briefs, cohérence récompenses) ; **MS4** (leçon Lift → discipline Gain, kind `Altitude`) avec le chantier 3. **Défi du jour** (§ 2 quinquies) après MS1–MS3, il réutilise MS5 — récompense ✅ actée : pièces + cosmétique (badge, streak 3/7/30 j ; seul le défi hebdomadaire reste ❓ facultatif). **Prévisualisation des objectifs** (§ 2 sexies) : tous les objectifs visibles avant la leçon, cochés au fil de l'eau, mesure en direct — à brancher avec L1. Vérification UI/UX faite (§ 2 ter) : tout est faisable dans les 4 vues existantes de l'école, aucun nouvel écran. | 🟡 **Semaine 1 branchée (2026-12-14), à valider à l'écran** : L1, L2, L3, prévisualisation des objectifs, MS1, MS2, MS3 (50 leçons, `lecons-ecole-ameliorations.md` § 6). 🟡 **MS4, MS5 et défi du jour branchés (2026-12-14, `lecons-ecole-ameliorations.md` § 8), à valider à l'écran** ; défi hebdomadaire reporté ; L4–L6 : voir leur entrée du journal. |
| **2. UI/UX — passe messages** | **Constat (preuve `2026-12-09-ui-message-pliage-brut-centre.jpg`)** : le message de progression du pliage (`PROGRESS_FOLD`, affiché par `PlayHud.cs` — texte central `_progressTxt`, ≈ ligne 1118) se superpose à l'aide centrale « Maintenir Espace : plus vite » et s'affiche tronqué : « Pliage de la Espace mainte » — illisible. **Règle absolue : aucun message ne peut apparaître brut, tronqué ou superposé à un autre texte.** Passe à faire : (a) inventaire de tous les textes éphémères (progressions centrales, événements de vol `Raise(EVENT_*)`, aides contextuelles, messages boutique/dialogues) ; (b) charte : une seule zone par rôle (progression au centre seule, aides clavier en bas, événements de vol dans une zone dédiée avec durée et file d'attente), jamais deux textes au même endroit, troncature interdite (texte plus court ou taille auto), i18n FR/EN/ES ; (c) hiérarchie de priorité : sécurité (fermeture, décrochage, secours) remplace l'aide contextuelle, jamais l'inverse ; (d) tests : clés présentes en 3 langues, pas de chevauchement des zones. | 🟡 **code fait 2026-12-13, à valider à l'écran** : charte et inventaire dans `docs/fr/ui-messages-charte.md` ; `Sim/Hud/MessageZones.cs` (zones, priorité), pliage/étalage = progression seule au centre + touche seule en bas (l'aide du haut se tait), conseil et touches cèdent à la sécurité, ramassage sans « … » ; tests `sim-tests/MessageChartTests.cs` |
| **3. Multijoueur** | Suivre `multijoueur-branchage.md` étape par étape (~2,5 semaines) et `regles-disciplines-en-ligne.md` pour les 5 disciplines (écrans, i18n, `NetSessionConfig`, 7 tests d'acceptation). Décisions actées : speedfly discipline à part entière, pseudo saisi à chaque session, **6 joueurs max**, RPC Fusion, récompenses gelées, `NET_ROOM_FULL`. ⚠️ AppId Photon dans `unity/ChMickair/Assets/PhotonAppId.txt` (gitignore) — le lire au runtime, jamais l'écrire en dur ni le commiter. | 🟡 **Branché, Fusion compris (2026-12-14)** : étapes 0 à 7 faites ; `FusionNetTransport` (données fiables Fusion groupées en lots, hôte = maître de la salle Shared, horloge NTP) éprouvé avec deux processus du build Mac sur le cloud Photon (connexion, code, manche partagée, classements identiques, < 1 m de divergence, ≈ 0,2 Ko/s par joueur). **Reste au client** : valider à l'écran à deux fenêtres ou deux Mac (procédure : `multijoueur-branchage.md` § 0), et importer Fusion/AppId sur chaque machine (`00-installation.md` A12). WebGL : le code compile, non exécuté dans un navigateur. |
| **4. Promotion — refondre, nettoyer, republier** | (a) **Nettoyer GitHub** : inventorier et retirer ce qui ne sert plus (captures obsolètes, fichiers redondants, branches fusionnées à supprimer côté distant, doublons) — proposer la liste au client avant suppression ; (b) **Refaire la documentation itch.io** : réécrire la page avec l'état actuel (20 voiles, disciplines, météo) à partir de `fiche-itch.md`/`itch-page.md` ; (c) **Recompiler** : build Unity sans `error CS` (`tools/unity_batch.sh --nographics`) puis build distribuable ; (d) **Actualiser l'ensemble** : vraies captures 3D selon `captures-a-prendre.md`, branding régénéré depuis une capture fraîche (`tools/branding/generate_branding.py`), README, aperçu social, description, topics ; (e) **Republier** : itch.io (butler, `tools/butler/`) et release GitHub. | 🔜 |
| **5. Météo/thermiques** | Suivre `meteo-thermiques-ameliorations.md` dans l'ordre conseillé : **P1** (thermiques actifs sur carte) → **P2** (oiseaux) → **P3** (sonde d'air) → **P7** (visualisation des colonnes, 4 modes dans les options, `Game/World/ThermalViz.cs`) → **P4** (brume/ciel voilé) → **P5/P6**. Lecture pure de `ThermalField`, modèle de vol inchangé, réglage de visualisation local (non transmis en multijoueur). | 🟡 **P1, P2, P3, P7 faits (14/12)**, à valider en jeu ; P4–P6 non commencés. Détail : `meteo-thermiques-ameliorations.md` (statuts) |
| **6. Musique — « Volt », « Veridis Futura », « Dale Tiempo al Tiempo » et appels par état de jeu** | (a) **Transcrire « Volt »** (mélodic techno 124 BPM, ✅ usages : speedfly + manches de compétition ; ✅ mix 0,40 en manche) en 5ᵉ piste de `Sim/Audio/AmbienceMusic.cs` (~1–1,5 j, P1 du § « Volt »). (b) **Transcrire « Veridis Futura »** (longue forme 160 mesures pour le multijoueur) en 6ᵉ piste (~1,5–2 j : chœur robotique, basse french touch saturée, arrangement par blocs, rendu par blocs de 32 mesures — ⚠️ perf, P3 du § « Veridis »). (c) **Transcrire « Dale Tiempo al Tiempo »** (progressive house cinématique 124 BPM, 84 mesures, deux drops) en 7ᵉ piste (~1,5–2 j : enveloppes attack/release, pan stéréo animé, shaker ; rendu par blocs — P1–P3 du § « Dale ») — ✅ usage acté : **manches multijoueur** (décision 2026-12-10) — **✅ (c) fait 2026-12-14** (`Sim/Audio/DaleMusic.cs`, rendu par blocs, `SetTrack("dale")`). (d) **Appeler `SetTrack(...)`** : menu → « ciel-bemol », vol tranquille → « vallee », cross/vitesse → « vallee-montee », speedfly + manches de compétition en ligne → « volt », lobby multijoueur → « veridis », **manches multijoueur → « dale »** (tout acté, plus aucune ❓). Tests tempo/déterminisme/raccord/niveaux pour chaque piste. **(d) ✅ fait 2026-12-14** (`Sim/Audio/MusicRouting.cs`, `ValleyBootstrap.Music.cs` ; « volt » absente → repli « vallee-montee », « veridis » absente → repli « ciel-bemol », « dale » jouable ; lobby/manches multi : indicateurs prêts, non branchés). **(a) ✅ fait 2026-12-14** (`Sim/Audio/VoltMusic.cs`, 16 mesures en 2 blocs, `volt` dans `MusicTracks.Available`, mix 0,40 en manche via `MusicRouter.LevelFor`, flux commun `BlockStreamer`, tests `V34Volt`, à écouter). **(b) ✅ fait 2026-12-14** (`Sim/Audio/VeridisMusic.cs`, 160 mesures en 10 blocs de 16, `veridis` dans `MusicTracks.Available` : le lobby multi joue « veridis », `VeridisStreamer`, tests `V34Veridis`, à écouter). Chantier 6 complet. | ✅ |
| **7. Retours de vol 10/12** | Suivre `retours-de-vol-2026-12-10.md` : **3a–3e** (refonte secours : rangement, lancement, apparition, voile principale qui se dégonfle à l'ouverture) → **4** (machine à états du pilote : plus de décollage couché, voile qui s'étire ; amerrissage au lac ❓) → **1** (pilote renommé JIMENA JULEZ, tenue style Kim Possible, jamais d'âge) → **5** (leçons : altitude minimale par étape) → **6** (mobile du pilote : photos, journal de vol, options ❓). **Quick wins G1–G3 et B1 (carte qui s'actualise, volume musique, double piste au changement de langue, carte qui chevauche les instructions)** à faire avec le chantier 2. Les preuves sont dans `docs/fr/preuves/` (4 JPG du 2026-12-10). | ✅ §§ 3a–3d, 4, 1, 5 (2026-12-13) ; reste § 3e (secours au poids), § 6 (mobile), vérifs à l'écran |
| **8. Vérification jouabilité complète** | Suivre `verifications-jouabilite.md` : pour **chaque leçon, mission, défi et compétition**, vérifier la règle **C1–C4** (toujours une action à faire et à apprendre ; réalisable de bout en bout — décollage, vol, atterrissage si nécessaire ; conditions qui permettent le vol ; zéro bug) + **V1 prioritaire** (« Défi Vol Rasant suivi » : décollage impossible à cause du relief — **V1 n'est qu'un EXEMPLE, il y en a sûrement d'autres : chaque élément est vérifié et ajusté en jeu, aucun n'est présumé bon**) + **meilleure distinction entre les 4 familles** (leçon = enseigne, mission = applique, défi du jour = épreuve quotidienne courte, compétition = épreuve contre IA — chacune identifiable en un regard) + passe **navigation** (parcours menu → école → missions → défis → compétitions → boutique sans friction, chaque chose compréhensible en un regard, états verrouillés expliqués) + **menu impeccable** (charte du chantier 2 étendue à tous les écrans). Tableau de contrôle par élément, corrections testées et documentées, re-passe finale, preuves, rendu client. À faire **après les chantiers 1–7 et 9–11** — sauf V1, à corriger dès possible. | 🔜 |
| **9. Cours acro — 6 figures** | Suivre `figures-acro-lecons.md` : ajouter au cours d'acrobatie les figures **Wing Over, Looping, Spirale Asymétrique, SAT, Hélicoptère, Infinity Tumbling** — fiche par figure (explication, physique, hauteur minimale, voile conseillée), déroulé en 4 phases (préparer → entrer → tenir → sortir, toujours une action, mesure en direct), **physique à brancher** : facteur de charge G (`Paraglider.LoadFactor`), modes de rotation SAT/dorsal/hélico, lecteur d'énergie — banc par figure dans `sim-tests-flight`, aucune régression. Ordre : G → wing over/looping → spirale/SAT → hélico → infinity. Avec le chantier 1 (M1–M2) et avant le chantier 8. | 🟡 **Physique faite 2026-12-14** (`AcroRegime.cs`, `AcroDetect.cs`, `AcroFiguresTests.cs` : 6 figures au clavier sur Acro/Pivot/Vortex M, G, énergie, détection, bancs) ; ✅ **leçons faites 2026-12-14** (cinq leçons 51 à 55, fiches, mesure en direct, conseils d'échec, textes fr/en/es : `figures-acro-lecons.md` § 8) — **à voir en jeu** ; S/L des voiles de voltige, Niko Bio et SAT sans régime engagé : voir `figures-acro-lecons.md` § 7 et § 8. |
| **10. FPV — nouveau corps adapté à la sellette** | Suivre `fpv-corps-sellette.md` : **F1** postures debout/assis/dorsal pilotées par la machine à états du chantier 7, **F2** bras et poings liés aux commandes (le frein tiré se voit), **F3** cocon/cuisses/élévateurs + tenue JIMENA JULEZ cohérente, **F4** yeux recalés sur la posture assise (`EyeOffset`/`ViewTiltDownDeg` revus, banc `BodyCaptures`), **F5** preuves FPV (debout/assis/dorsal, frein neutre/tiré). Après le chantier 7, coordonné avec le chantier 9 (posture dorsale). | ✅ 2026-12-14 (écart : cuisses hors cadre, roulis non amorti) |
| **11. Récompenses de vol libre** | Suivre `recompenses-vol-libre.md` : **bilan de vol** après le posé — altitude gagnée, durée, temps au ras du relief, distance, thermiques exploités — **paliers payés en pièces** (une fois par palier et par vol, plafond ~30 pièces ❓, crash = paliers partiels), écran bilan i18n, accumulateurs au pas de sim (mêmes définitions que `DistanceTask`/`GainTask`), `_milestones` sauvegardé, tests banc. Après MS3 ; valeurs ❓ ajustables en un seul fichier. | ✅ **code fait 2026-12-13, à valider à l'écran** : `Sim/Items/FlightBilan.cs` + `FlightRewardValues.cs`, `Game/Play/FlightBilanPanel.cs`, `RegionRewards` (remplace la paie 5 km / 150 m, garde le bonus de précision), `milestones` sauvegardé, textes `RL_*`, tests `FlightBilanTests.cs` |

Dépendances à respecter : le chantier 1b (leçons) vient **après** M1–M2 du chantier 1 (ils changent
la physique que les briefs enseignent) et L5 attend M3 (écran d'achat) ; le chantier 2 (UI/UX)
**avant** le 3 (multijoueur) — les écrans en ligne s'ajoutent à une charte de messages déjà
propre ; le chantier 3 (multijoueur) vient **après** le 1 (voiles) car il s'appuie sur
`IPilotSource` posé pendant M1/M6 ; le chantier 5 (météo) peut avancer en parallèle du 4 ; le P7
de météo se branche avant le multijoueur si possible (il touche le HUD) ; le chantier 8
(vérification jouabilité complète) vient **en dernier**, après les chantiers 1–7 et 9–11 — sauf les
bugs de réalisabilité (V1 « Défi Vol Rasant suivi » n'est qu'un exemple, il y en a sûrement
d'autres), à corriger dès leur découverte ; le chantier 9 (acro) s'appuie sur M1–M2 du
chantier 1 et nourrit le chantier 8 ; le chantier 10 (FPV) vient après le chantier 7 (états
du pilote, identité JIMENA JULEZ) ; le chantier 11 (récompenses vol libre) vient après MS3.

### 3.1 Organisation du travail — économie de tokens (obligatoire)

- **Orchestration — Opus 5.5 est le chef d'orchestre, les sous-agents Haiku 5.5 exécutent.**
  Toi (Opus 5.5) tu pilots l'ensemble : tu lis les documents, tu décides, tu répartis, tu
  **vérifies tout** et tu réponds au client. Les tâches décomposables et auto-vérifiables
  (recherches, éditions ciblées, suites de tests, inventaires de clés i18n, parcourirs
  d'éléments de la passe C1–C4) sont **convoquées en sous-agents Haiku 5.5** avec une consigne
  précise et un critère de réussite mesurable ; tu contrôles leur résultat (diff, sortie de
  tests, tableau) avant de l'accepter — rien ne passe sans ta vérification. Règles de
  qualité : **aucune invention** (toute valeur vient d'un document, d'une mesure de code ou
  du banc — sinon tu la signales ❓), **aucune régression** (les suites passent aux mêmes
  niveaux qu'avant : 9 échecs préexistants maximum), **aucun travail brouillon** (tout ce
  qui est poussé est vérifié, testé, documenté). L'organisation doit rester efficace : un
  sous-agent par tâche isolée, pas de convoquation superflue, et le chef d'orchestre
  re-vérifie lui-même les points sensibles (physique de vol, sérialisation, secrets).
- **Lire une fois** : chaque document spécialisé et chaque fichier de travail se lisent **une
  seule fois** au début du chantier ; ensuite on travaille à partir du diff et des références
  `fichier:ligne`, pas en re-les affichant.
- **Éditions ciblées** : remplacements précis (search/replace) — jamais la réécriture complète
  d'un fichier existant, jamais de re-formatage de fichiers non touchés par le chantier.
- **Recherche ciblée** : grep sur un symbole ou une clé i18n plutôt que re-lecture d'un gros
  fichier ; dans les messages, citer `fichier:ligne` au lieu de coller de longs extraits.
- **Tests proportionnés** : docs seul → pas de suite de tests ; code sim → seulement la suite
  touchée ; **une** suite complète par chantier, juste avant la PR. Toujours comparer aux 9
  échecs préexistants (§ 8) au lieu de re-vérifier à la main.
- **Commits utiles** : un commit par unité cohérente (jamais de « vidage »), message qui dit le
  quoi et le pourquoi en une ligne.
- **Journal sobre** : une ligne datée par jalon dans § 7 — pas de résumé du code ni de collage
  de sorties de tests (mettre le compte réussis/échecs, c'est tout).

### 3.2 Plan semaine 1 — compression du quota (obligatoire si indiqué dans le prompt client)

**Ordre resserré (dans cet ordre strict, une session = un chantier, `/clear` entre deux) :**

1. **Étape 0** — fusions #7 → #9 → #10 → #11, fermer #8 (~1 h, débloque tout) ;
2. **Chantier 1 (voiles)** — le strict nécessaire : **M1** (plafonds), **M2** (oreilles),
   **M3** (écran d'achat), **M5** (tests). M4/M6 reportés ;
3. **Bug V1 + quick wins** — « Défi Vol Rasant suivi » + G1–G3 + B1 (chantier 7 § 7) ;
4. **Chantier 2 (UI/UX)** — charte messages + passe menus dans les écrans existants ;
5. **Chantier 11 (récompenses vol libre)** — petit et fort impact ;
6. **Chantier 7 (retours de vol)** — 3a–3e secours + états du pilote ; si le quota tient, § 5
   leçons à hauteur suffisante ;
7. **Chantier 1b (leçons)** — L1–L3 + prévisualisation des objectifs + MS1–MS3, si quota. ✅ fait 2026-12-14 (code, tests filtrés verts, build Unity 0 erreur ; à valider à l'écran).

**REPORTÉS — ne pas commencer même s'il reste du quota en fin de semaine :** chantier 3
(multijoueur, ~2,5 semaines), 4 (promotion), 5 (météo), 6 (musique), 9 (acro), 10 (FPV),
M4/M6, L4–L6, MS4–MS5, défi du jour, chantier 8 (passe complète). Une nouvelle demande du
client en cours de semaine va au journal (§ 7) « demandes reçues, reportées » — on ne déraille
pas le chantier en cours.

**Règles de quota (semaine 1) :**

- **Modèle** : Sonnet par défaut ; Opus uniquement pour le plan de chaque chantier et les
  bugs difficiles — jamais Opus pour des éditions routinières ;
- **Ne jamais relire** un document entier après la première lecture du cahier : travailler par
  références `fichier:ligne` ; ne jamais afficher un fichier complet pour une édition ciblée ;
- **Tests** : suite touchée pendant le chantier ; **une** suite complète par chantier juste
  avant le commit, lancée en `nohup` avec polling ; ne jamais relancer une suite verte ;
- **Sous-agents Haiku 5.5** : tous les inventaires (clés i18n, textes, parcourirs C1–C4),
  corrections i18n, relances de tests ; le chef d'orchestre vérifie les diffs ;
- **Rendu client : UN par chantier, à la fin** — pas de points d'étape intermédiaires ;
- **Arrêt propre** : si le quota s'annonce court en milieu de chantier, finir l'élément en
  cours, committer, écrire le point d'arrêt exact dans le journal (§ 7 : « repris ici ») et
  s'arrêter — jamais de travail à moitié poussé.

**Allers-retours client réduits à deux par jour :**

- Les questions ❓ ne bloquent plus : **toutes les 9 décisions ont été tranchées par le client
  le 2026-12-10 (§ 5.0)** — les décisions finales s'appliquent directement, sans défaut
  provisoire ;
- Le client valide les builds Unity à **deux moments fixes par jour** et recopie les erreurs
  de console **en un seul bloc** ;
- **Deux synchronisations par jour maximum** ; tout le reste passe par le journal et les
  commits.

### 3.3 Plan semaine 2 — couverture du reste (mêmes règles de quota que § 3.2)

**Ordre (une session = un chantier, `/clear` entre deux ; les dépendances semaine 1 sont déjà
posées : M1–M2 pour l'acro, états du pilote pour le FPV, MS1–MS3 pour MS4–MS5/défi) :**

1. **Chantier 9 (acro)** — les 6 figures (Wing Over, Looping, Spirale Asym, SAT, Hélicoptère,
   Infinity) avec physique G et rotations déterministes, voiles Acro/Pivot/Vortex/Bio SIV
   (~2,5–3 j, `figures-acro-lecons.md`) ;
2. **Chantier 10 (FPV)** — nouveau corps postures debout/assis/dorsal, bras liés aux freins,
   yeux recalés, tenue JIMENA JULEZ (~1,5–2 j, `fpv-corps-sellette.md`) ;
3. **Chantier 6 (musique)** — transcription **« dale » d'abord** (manche multi actée), puis
   **« volt »**, puis **« veridis »** si le quota tient ; rendu par blocs obligatoire, appels
   `SetTrack` actés § 5.0 (~3–4 j pour les trois, `musique-ambiances.md`) ;
4. **Fin de l'école** — **MS4–MS5** + **défi du jour** (récompense actée : pièces + cosmétique,
   déroulé d'actions au § 2 sexies de `lecons-ecole-ameliorations.md`) + **L4–L6** (~2 j) ;
5. **Chantier 5 (météo)** — P1 → P2 → P3 → P7 (thermiques actifs, oiseaux, sonde d'air, modes
   de visualisation en vol) ; P4–P6 seulement si quota (~1,5–2 j, `meteo-thermiques-ameliorations.md`) ;
6. **Chantier 3 (multijoueur)** — kit 8 étapes du `multijoueur-branchage.md` (~2,5 j) ; c'est la
   plus grosse brique de la semaine : si le quota s'annonce court, la couper proprement à une
   frontière d'étape (point de reprise au journal) plutôt que de bâcler les étapes 7–8 ci-dessous ;
7. **Chantier 8 (passe jouabilité complète)** — C1–C4 sur TOUTES les leçons/missions/défis/
   compétitions (~1 j), puis **chantier 4 (promotion)** — nettoyage GitHub validé au préalable,
   refonte itch.io, recompilation, republication (~1–1,5 j). **Ces deux étapes sont
   intangibles : elles verrouillent la qualité et la publication, elles passent avant tout
   dépassement de scope.**

**Reportés absolus (au-delà des 2 semaines, déjà étiquetés « plus tard ») :** P4–P6 météo si
non faits, M4/M6 (guide pilote, vérif multi), « Volt — Calme », nage jouable au lac, défi
hebdomadaire, apps mobile carte/météo/radio, photographier des POI.

**Triage de mi-semaine (vérifié au journal de la veille) :** si après l'étape 4 il reste moins
de la moitié du quota, l'ordre devient 7 (jouabilité + promotion) → 5 météo P1–P3+P7 → 6
musique « dale »+« volt » seulement → 3 multijoueur coupé propre. Le client est prévenu dans le
rendu du jour.

## 4. Ce qui est déjà fait (ne pas refaire)

- ✅ 20 voiles mesurées en soufflerie et branchées (banc, boutique 600 combinaisons, visualiseur,
  `voiles-data.js`, guide 20 lignes) ; calages dynamiques (Sprint/Épure virage 30 %, Borée S
  accélérateur, Javelot aéroélastique) — PR #7.
- ✅ Socle multijoueur pur testé 29/29 (`Sim/Net/` : NetInput 5 o, NetSnapshot 66 o, recalage,
  horloge, config JSON) — PR #9.
- ✅ Règles des 5 disciplines en ligne écrites en amont (écrans, ~50 clés i18n FR/EN/ES,
  extensions config, 7 tests d'acceptation) — PR #9.
- ✅ Branding généré par code (logo, pochette itch, aperçu social), planches des 20 voiles
  (21 PNG), fiches itch FR/EN, 3 README à jour (20 voiles) — PR #10.
- ✅ Analyse météo/thermiques vérifiée dans le code (Weather 17/17), propositions P1–P7 chiffrées
  — PR #11.
- ✅ Parachute de secours fonctionnel (`RescueChute`, 16 tests).
- ✅ Diagnostic banc du comportement des parakites (plafond clavier, oreilles) — voir
  `cahier-branchage-voiles.md` § 3.
- ✅ Musiques d'ambiance procédurales « Ciel Bémol » et « Vallée » (4 pistes, versions Montée,
  croisement 2 s, aucun fichier audio) — PR #6, intégrée à #11 ; tests `AmbienceMusicTests`.
  Reste à cadrer : les appels `SetTrack` selon l'état de jeu (❓ § 5).

## 5. Questions ❓ en attente du client

### 5.0 Décisions client actées (2026-12-10 — plus aucune ❓ bloquante)

Les 9 questions ❓ restantes ont été **tranchées par le client le 2026-12-10**. Ce tableau
remplace les défauts provisoires : ce sont les décisions finales — plus aucune question ne
bloque la semaine compressée (§ 3.2).

| Question | Décision finale (client) |
|---|---|
| Piste des manches multijoueur | **« dale »** (Dale Tiempo al Tiempo) — lobby = « veridis », compétitions en ligne = « volt » |
| Paliers récompenses vol libre | **Valeurs proposées conservées** (250/750/1 500 m ; 5/15/30 min ; 30 s/2/5 min ; 2/5/10 km) ; plafond 30 pièces/vol |
| Amerrissage au lac | **Récupération rapide** (pilote remis sur la berge, voile à re-ranger) ; nage jouable reportée |
| Applications du mobile | **3 applications seulement** (Photos, Journal de vol, Options) ; carte/météo/radio reportées |
| Achat de voile hors PTV | **Autorisé avec avertissement fort** + explication du comportement (pas bloqué) |
| Plafond de frein parakite | **0,9 × stallCm** (M1 du cahier voiles) |
| Défi hebdomadaire | **Reporté** (non branché en semaine 1) |
| « Volt — Calme » (sans batterie) | **Reportée** |
| Date itch.io / liste de nettoyage GitHub | Décidées avec le chantier 4 (reporté) |

Au fil des chantiers, les autres questions ouvertes ont été tranchées : récompense du défi du
jour = **pièces + cosmétique** (badge « Défi du jour », streak 3/7/30 jours) ; prévisualisation
des objectifs de leçon actée (tous visibles avant de commencer, cochés au fur et à mesure,
mesure en direct « 18/30 m ») ; identité du pilote JIMENA JULEZ, tenue style Kim Possible,
aucune mention d'âge. Restent seules ❓ facultatives : position finale de la zone « événements
de vol » (mockup à proposer au client pendant le chantier 2) et les décisions du chantier 4
(itch.io, nettoyage GitHub).

- Voiles : ✅ plafond parakite = **0,9 × stallCm** ; achat hors PTV = **autorisé + avertissement
  fort** (`cahier-branchage-voiles.md`, § 5.0).
- Multijoueur : rien — les 4 décisions ouvertes du kit ont été tranchées (§ 9 du kit).
- Promotion : décidées avec le chantier 4 (reporté) — date de publication itch.io, fréquence des
  devlogs ; liste de nettoyage GitHub à valider avant suppression (chantier 4a).
- UI/UX : seule question restante, facultative — position définitive de la zone « événements de vol » (haut centre sous le HUD, ou coin) — proposer un mockup au client pendant le chantier 2.
- Météo : rien — l'ordre P1→P2→P3→P7→P4→P5/P6 est acté.
- Défis : ✅ récompense actée — **pièces + cosmétique** (badge « Défi du jour », streak 3/7/30 jours). Défi hebdomadaire : **reporté**.
- Musique : ✅ tous les appels `SetTrack` actés — menu → « ciel-bemol », vol tranquille →
  « vallee », cross/vitesse → « vallee-montee », speedfly + compétitions en ligne → « volt »,
  lobby multi → « veridis », **manches multi → « dale »** (§ 5.0, `musique-ambiances.md`).
- Musique, **décision client du 2026-12-14** : (1) **rotation au menu pause** : une piste différente à chaque
  ouverture parmi « ciel-bemol », « veridis », « dale », « volt » (`MusicRotation.Next`), en mode Automatique seulement ;
  (2) **« Musique en vol » ALLUMÉE par défaut** (0,50 ; un joueur qui l'avait éteinte la garde éteinte) ;
  (3) réglage **« Musique : Automatique / piste »** dans Réglages > Son (`MusicRouter` : `MusicContext.Forced`,
  prime sur tout, y compris la rotation) avec aperçu dans l'onglet Réglages (musique allumée : la piste du jeu joue,
  le générique `TitleMusic` seulement musique éteinte).
- Musique « Volt » : ✅ nom, usages (speedfly/compétitions en ligne) et mix 0,40 en manche actés
  le 2026-12-09. « Volt — Calme » : **reportée**.
- Musique « Veridis Futura » : ✅ usage acté — lobby/salle d'attente multijoueur = « veridis ».
- Musique « Dale Tiempo al Tiempo » : ✅ usage acté le 2026-12-10 — **manches multijoueur**
  (remplace la recommandation provisoire « volt ») ; transcription ~1,5–2 j avec trois briques
  nouvelles (enveloppes attack/release, pan stéréo animé, shaker).
- Récompenses de vol libre (chantier 11) : ✅ paliers actés — altitude 250/750/1 500 m,
  durée 5/15/30 min, rase-mottes 30 s/2/5 min, distance 2/5/10 km, plafond 30 pièces/vol
  (`recompenses-vol-libre.md` § 2).
- Retours de vol 10/12 : ✅ lac = **récupération rapide** (nage reportée) ; mobile =
  **3 applications** (Photos, Journal de vol, Options) — `retours-de-vol-2026-12-10.md` § 4 et § 6.
- Leçons : prévisualisation des objectifs actée — tous les objectifs visibles avant la leçon, cochés au fur et à mesure, mesure en direct sur les objectifs chiffrés (« 18/30 m ») (`lecons-ecole-ameliorations.md` § 2 sexies).

## 6. Preuves

Le client dépose ses preuves de jeu dans `docs/fr/preuves/` (nommage dans le README du dossier)
et les référence dans le journal (§ 7). Les mesures de banc restent reproductibles par les tests
(§ 8) ; une preuve de jeu vaut validation d'expérience pilote. PNG > 2 Mo : compresser en JPG
(≤ 1600 px de large) avant dépôt.

**Preuves déjà déposées** :

- `2026-12-09-ui-message-pliage-brut-centre.jpg` — message de progression du pliage superposé à
  l'aide centrale et tronqué (« Pliage de la Espace mainte ») → chantier 2 (UI/UX).

## 7. Journal central (s'actualise — une ligne par événement, ne rien supprimer)

| Date | Qui | Événement / décision |
|---|---|---|
| 2026-12-09 | Vibe | Création du cahier général : orchestration des chantiers, renvois vers les documents spécialisés, ordre de travail et dépendances. |
| 2026-12-09 | Vibe | Fusion des 4 PR entre branches (voiles → multijoueur → promotion → météo) ; toutes `MERGEABLE` sur GitHub. |
| 2026-12-09 | Client | Retour de vol : décrochage au frein et aux oreilles sur les Nanard → diagnostic banc et cahier des voiles (`cahier-branchage-voiles.md`). |
| 2026-12-09 | Client | Décisions multijoueur actées : speedfly discipline à part, pseudo à chaque session, 6 joueurs max, RPC Fusion. |
| 2026-12-09 | Client | Nouveaux chantiers demandés : passe UI/UX (les messages ne doivent jamais apparaître bruts/tronqués/superposés — preuve déposée), refonte documentation itch.io, nettoyage GitHub, recompilation et republication complète. Travail organisé pour économiser les tokens (§ 3.1). |
| 2026-12-09 | Vibe | Analyse leçons et recommandations (`lecons-ecole-ameliorations.md`) : 18 leçons vérifiées dans le code, moniteur à conseils fixes (5 causes d'échec), aucune recommandation de voile à l'école ; propositions L1–L6 chiffrées (~3,25 j) rattachées au chantier 1b. |
| 2026-12-09 | Vibe | Passe 2 leçons : recommandation complète des 18 leçons (niveaux/licences/déblocages, voile conseillée par leçon), vérification UI/UX (faisable sans nouvel écran), missions MS1–MS4, faisabilité défi du jour. |
| 2026-12-09 | Vibe | Passe 3 leçons : actions de validation du joueur partout — tableau des 18 leçons leçon par leçon (étapes réelles extraites de `Lessons.cs`), nouveau chantier **MS5** (étapes guidées de mission, jalons non fatals), déroulé d'actions du défi du jour ; règle commune « aucune validation passive silencieuse ». |
| 2026-12-09 | Client | Décisions actées : prévisualisation des objectifs de leçon (tous visibles avant de commencer, cochés au fur et à mesure, mesure en direct type « 18/30 m ») ; récompense du défi du jour = pièces + cosmétique (badge, streak 3/7/30 j). |
| 2026-12-09 | Vibe | Cahier général enrichi : carte du dépôt (§ 2 bis) avec renvois par chantier vers chaque dossier, document, fichier de code, suite de tests et outil ; message d'introduction mis à jour ; récompense du défi actée dans le chantier 1b. |
| 2026-12-09 | Vibe | Message d'introduction : instruction explicite pour Claude de fusionner lui-même les PR #7 → #9 → #10 → #11 (CI vert entre chaque, sans forcer) avant tout travail. |
| 2026-12-09 | Vibe | Analyse des 6 PR ouvertes : #6 (musique, indépendante) fusionnée dans #11 (CHANGELOG/CREDITS réconciliés) ; #8 (ancienne gamme 16 voiles) obsolète — remplacée par #7 (20 modèles), à fermer sans fusionner ; #9/#10 intégralement couvertes par #11. Ordre de fusion inchangé, chantier 6 (appels `SetTrack` par état de jeu) ajouté. |
| 2026-12-09 | Client | Nouvelle pièce musicale validée (mélodic techno 124 BPM, La mineur) : maquette Strudel archivée dans `musique-ambiances.md` sous « Volt » (nom proposé), analyse (12 couches, même progression que « Vallée ») et propositions d'intégration P1–P5 (transcription C# 5ᵉ piste, version Calme, usages speedfly/compétitions, mix, perf) — chantier 6 enrichi. |
| 2026-12-09 | Client | Décisions musique actées : « Volt » (nom conservé) en speedfly/compétitions, volume 0,40 en manche ; nouvelle pièce « Veridis Futura » (124 BPM, 160 mesures, longue forme intro→build→break→drop→sortie) pour le mode multijoueur — maquette archivée, propositions d'intégration (transcription ~1,5–2 j, rendu par blocs pour la perf, lobby vs manche ❓). |
| 2026-12-10 | Client | Retours de vol (4 preuves déposées) : secours à refondre (rangement, lancement, apparition, voile principale qui reste pendante), pilote qui reste couché/décolle couché/voile étirée, suspentes au-dessus de la zone bleue, carte qui chevauche les instructions de leçon, leçons à hauteur suffisante, mobile du pilote (photos, journal de vol), map qui ne s'actualise pas, volume musique inchangeable, double piste audio au changement de langue ; passe UI/UX sur tous les menus. |
| 2026-12-10 | Client | Identité du pilote actée : **JIMENA JULEZ** (remplace « Nell Vergara »), tenue style Kim Possible, aucune mention d'âge. Chantier 7 créé (`retours-de-vol-2026-12-10.md`). |
| 2026-12-10 | Client | Exigence de jouabilité actée : **chaque leçon, mission, défi et compétition doit avoir quelque chose à faire et à apprendre, être réalisable de bout en bout** (décollage, vol, atterrissage si nécessaire ; conditions qui permettent le vol), **zéro bug**, navigation fluide et logique, chaque chose compréhensible en un regard, menus impeccables. Bug prioritaire V1 signalé : « Défi Vol Rasant suivi » — décollage impossible à cause du relief. Chantier 8 créé (`verifications-jouabilite.md`). |
| 2026-12-10 | Client | Trois nouveaux chantiers demandés : **9 — cours acro complet** (Wing Over, SAT, Hélicoptère, Infinity Tumbling, Spirale Asymétrique, Looping : explications, étapes pour réussir, physique top, voiles adaptées — `figures-acro-lecons.md`) ; **10 — FPV retravaillé** avec un nouveau corps cohérent et bien adapté à la sellette (`fpv-corps-sellette.md`) ; **11 — récompenses de vol libre** (monté tant de mètres, volé tant de temps, proche du relief tant de temps… récompense après vol — `recompenses-vol-libre.md`, paliers ❓). |
| 2026-12-10 | Client | Septième pièce musicale validée : **« Dale Tiempo al Tiempo »** (progressive house cinématique 124 BPM, 84 mesures ≈ 2 min 43 s, deux drops, 12 couches dont pan stéréo animé, enveloppes attack/release, shaker) — maquette Strudel archivée dans `musique-ambiances.md` § « Dale », propositions P1–P4 (transcription 7ᵉ piste ~1,5–2 j, rendu par blocs ⚠️, mix 0,40 en manche) ; usage ❓ (candidat manches multi/compétitions). Coquilles corrigées dans `musique-ambiances.md` (titre sans « Veridis Futura », intro « boucles de 16 mesures » qui n'incluait pas les longues formes). |
| 2026-12-10 | Client | **9 décisions tranchées (❓ toutes résolues, § 5.0)** : manches multijoueur = **« dale »** (lobby = « veridis », compétitions en ligne = « volt ») ; lac = récupération rapide (nage reportée) ; achat hors PTV = autorisé + avertissement fort ; plafond parakite = 0,9 × stallCm ; paliers vol libre = valeurs proposées (plafond 30 pièces/vol) ; mobile = 3 applications (Photos, Journal de vol, Options) ; défi hebdo reporté ; « Volt — Calme » reportée ; itch.io/nettoyage avec le chantier 4. Chantier 6 (d) et `musique-ambiances.md` harmonisés (recommandation provisoire « manche multi = volt » remplacée partout). |
| 2026-12-10 | Client | **Budget acté : 2 semaines de crédits Claude Code** — le cahier passe à un plan en deux semaines : § 3.2 (semaine 1, ordre resserré inchangé) + **§ 3.3 (semaine 2 : acro 9 → FPV 10 → musique 6 « dale »/« volt »/« veridis » → MS4–MS5/défi du jour/L4–L6 → météo 5 P1–P3+P7 → multijoueur 3 → passe jouabilité 8 complète → promotion 4)**, reportés absolus explicites et triage de mi-semaine. |
| 2026-12-14 | Agent | **Chantier 9 — physique des six figures** : régimes AcroRegime (looping, spirale engagée stable, SAT, hélicoptère, infinity), détection AcroDetect (G lissé, énergie, rapports par figure), 29 bancs `Acro` au clavier sur Acro/Pivot/Vortex M, table WingStall inchangée, 21 autres voiles sans régime ; leçons et textes restent à faire (`figures-acro-lecons.md` § 7, `physique-reference.md` § 15.27). |
| 2026-12-14 | Agent | **Chantier 9 — leçons des figures** : cinq leçons ajoutées au parcours Acro (index 50 à 54, « 51. Looping », « 52. Spirale asymétrique », « 53. SAT », « 54. Hélicoptère », « 55. Infinity tumbling »), 4 étapes chacune (préparer, entrer, tenir, sortir), validées par `AcroDetect` / `Paraglider.Acro` / `FlightEnergy` ; hauteurs minimales 150 / 300 / 250 / 250 / 400 m (première étape) ; Ch'Mick Acro taille M prêtée ; fiche (explication, physique mesurée, erreurs classiques, voile, touches) ; panneau de leçon : G, pic, rotation, hauteur et marge, rappel de sortie ; cinq causes d'échec (voile refusée, vitesse, freins gardés en dorsal, parachutal, relâché trop tôt) ; textes fr/en/es ; `V33AcroFigureLessonsTests` (19 tests). **Écart** : le régime SAT ne s'engage pas au clavier (la culbute validée est celle du modèle seul) — voir `figures-acro-lecons.md` § 8. |
| 2026-12-14 | Agent | **Chantier 3 — étapes 2 et 7 (Fusion)** : `FusionNetTransport` (Photon Fusion 2.1.4, Shared Mode, assemblage optionnel `ChMickair.NetFusion`), `NetPeerTracker`/`NetTimeSync`/`NetBundle`/`NetChannelKey` purs testés (11 tests), « Créer/Rejoindre » en ligne dans le menu, autotest réel `-chmNetTest`. Prouvé à deux instances (Mac) sur le cloud Photon `eu` : classement identique, divergence < 1 m, horloge à 13 ms, ≈ 0,2 Ko/s par joueur. Écart documenté : données fiables groupées au lieu de RPC (ADR-041). |
| 2026-12-14 | Vibe | **Pilote amélioré (PR #5) porté sur le code v34** : inventaire de 31 éléments (`docs/fr/pilote-ameliore-integration.md`), portés : morphologie, coiffure, teintes, cache de maillages (8 pilotes : 208 → 26 maillages), zéro allocation dans `ApplyPose`, jambes (croisement, balancement), micro-mains ; FPV et `BodyCaptures` inchangés ; FBX du client libres de droits (CREDITS), non importés (plan § 5). Tests `PilotAmelioreTests`. |
| 2026-12-15 | Agent | **Outil de recette hors ligne** `docs/fr/recette.html` : 238 cas en 20 sections (56 leçons, 18 missions, 6 défis du jour, 11 compétitions, 24 voiles, etc.), statuts, commentaires, captures réduites en JS, export Markdown (`recette-AAAA-MM-JJ.md` + `preuves/`), impression PDF. Aucune dépendance réseau ; aucun fichier du jeu modifié. |

*(les journaux détaillés de chaque chantier restent dans leurs documents spécialisés — par ex.
`cahier-branchage-voiles.md` § 8 ; ce journal central suit les jalons inter-chantiers.)*

## 8. Règles permanentes (méthodo du dépôt, `CLAUDE.md`)

- **Tester → documenter → monter** ; toute correction ou ajout passe par `docs/CHANGELOG.md` ;
  budget 0 €, assets procéduraux/CC0 uniquement.
- Tests : `cd sim-tests && PATH=$HOME/.dotnet:$PATH DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
  dotnet test --nologo -v q` (~13–21 min). **9 échecs préexistants sur `main`** à ignorer :
  `RegionDataIsValid`, `VillageBottomsAreLevel`, `RegionLoadsQuickly`, `TrailsStayWalkable`,
  `LandingsAreFlat`, `RegionLoads`, `FineGridIsFourTimesDenserOverTheSameMap`, `I1_FullStall`,
  `NanardMiniGainsOnTheRidge`. Suites annexes : `sim-tests-weather` (17/17),
  `sim-tests-flight`, `sim-tests-world`, `sim-tests-missions`.
- Commits : `git -c commit.gpgsign=false commit --no-gpg-sign`.
- Secrets : l'AppId Photon vit dans `unity/ChMickair/Assets/PhotonAppId.txt` (gitignore,
  chmod 600) — jamais commité, jamais écrit en dur ; le lire au runtime.
- i18n : `strings.csv` colonnes `keys,fr,en,es`, placeholders `%s`/`%d`/`%.1f`/`%%` (style Godot,
  cf. `Loc.cs`) ; jamais de `%` nu ; tester les 3 langues.
- Livrables par chantier : branche dédiée (`vibe/<chantier>-<suffixe>`), commits propres, PR de
  retour vers `main` ; ne jamais pousser directement sur `main`.
| 2026-12-13 | Vibe | Chantier 11 (récompenses de vol libre) : bilan de vol après le posé, paliers 250/750/1 500 m · 5/15/30 min · 30 s/2/5 min · 2/5/10 km payés 2/5/10 pièces (+5 si ≥ 3 ascendances), plafond 30, crash partiel (altitude et relief) ; remplace la paie en vol 5 km / 150 m (pas de double paiement), garde le bonus de précision ; `milestones` sauvegardé ; à valider à l'écran. |
| 2026-12-13 | Vibe | Chantier 7 (retours de vol 10/12) : refonte du secours (lancer, apparition, voile principale qui se dégonfle, redressement et oscillation, direction limitée, remballage expliqué, bug du secours resté ouvert à « Recommencer »), machine à états du pilote (`PilotPhaseNow`, `PilotDown/Recover/Ready`, couché ≥ 2,5 s) et **lac = récupération rapide** (décision client), pilote renommé **JIMENA JULEZ** (sans âge ; gants noirs, cargo kaki, col montant), leçons à hauteur suffisante (`LessonHeights`, « remonte d'abord », hauteur requise au brief). § 6 (mobile) non fait. |
| 2026-12-14 | Client | **Retours client essai semaine 1 (2026-12-14)**, 9 retours : (1) pliage OK ; (2) boutique à revoir ; (3) se relever / redresser la voile à revoir (corrigé : menu « Au sol » refait) ; (4) chevauchement des menus (corrigé : règle des modales, `Sim/Hud/ModalOrder.cs`) ; (5) secours moche, parfois invisible ; (6) suspentes trop longues au rangement après secours ; (7) vue bizarre au rangement du secours ; (8) décrochage Nanard parfait ; (9) menus plus grands, règle 60/30/10 ; carte qui suit le pilote OK ; changer une option relance la musique (à corriger). |
| 2026-12-14 | Client | **Navigation et menus** : convention commune (`docs/fr/ui-navigation.md`), pile des menus `Sim/Hud/MenuStack.cs` (jamais deux menus, Échap revient puis ferme, un Échap par image), Tab / LB-RB pour les onglets du menu pause, musique des Réglages qui ne redémarre plus (`MusicPolicy`). |
| 2026-12-14 | Vibe | **Chantier 1b, semaine 1** : L1 (voile conseillée, brevet exigé et obtenu, déblocages, pour les 50 leçons), L2 (décrochage, fermeture, balise manquée, spirale), L3 (briefs : plafond de frein, Maj, oreilles), prévisualisation des objectifs (fiche et panneau de leçon, mesure en direct), MS1–MS3 (voile par mission, briefs, barème sans double paiement ; textes de paie périmés corrigés). Tests : `V33Chantier1bTests` (23) + 160 tests leçons et 95 textes verts, Unity 0 `error CS`. Détail : `lecons-ecole-ameliorations.md` § 6. |
| 2026-12-14 | Vibe | **Chantier 6 (c) et (d)** : « Dale Tiempo al Tiempo » transcrite (`DaleMusic.cs`, 124 BPM, 84 mesures, 7 blocs de 12 mesures rendus en tâche de fond, stéréo, pan animé, enveloppes lentes, shaker) et appelable par `SetTrack("dale")` ; routage par état de jeu `MusicRouter` (menu → ciel-bemol, vol → vallee, vitesse ≥ 45 km/h tenue 4 s → vallee-montee, speedfly/compétition → volt, repli vallee-montee tant que « volt » manque, lobby multi → veridis, repli ciel-bemol, manches multi → dale) ; tests `DaleMusicTests` ; à écouter en jeu. |
| 2026-12-14 | Vibe | **Chantier 6 (a)** : « Volt » transcrite (`VoltMusic.cs`, 124 BPM, 16 mesures, 2 blocs de 8 rendus en tâche de fond, kick à hauteur glissante, nappe/lead supersaw, texture de bruit balayée), flux générique `BlockStreamer` partagé avec « dale », `volt` ajoutée aux pistes disponibles (speedfly/Cometa et manches de compétition ne retombent plus sur « vallee-montee »), **mix 0,40 en manche** (`MusicRouter.LevelFor`, retour à 0,30 ensuite) ; tests `VoltMusicTests` (V34Volt) ; à écouter en jeu. |
| 2026-12-14 | Vibe | **Chantier 6 (b)** : « Veridis Futura » transcrite (`VeridisMusic.cs`, 124 BPM, 160 mesures ≈ 5 min 10 s, 10 blocs de 16 mesures rendus en tâche de fond ≈ 0,6 s de CPU chacun, dix couches par section, chœur robotique à formants, basse french touch saturée), `veridis` ajoutée aux pistes disponibles (lobby multijoueur : plus de repli « ciel-bemol »), `VeridisStreamer` sur le flux commun ; tests `VeridisMusicTests` (V34Veridis) ; à écouter. |
| 2026-12-14 | Vibe | **Chantier 5 (météo/thermiques) : P1, P2, P3, P7** — lecture pure de `ThermalField` (`Sim/Weather/ThermalViews.cs`), modèle de vol inchangé. **P1** : carte, GPS et mini-carte montrent les colonnes actives (48 plus fortes : disque plein = en montée, anneau = coupée du sol, flèche de dérive 4 min, point clair = plafond atteint) avec légende `THERMMAP_LEGEND` ; **P2** : 3 à 5 rapaces procéduraux par colonne active (8 colonnes, 3 km), un seul maillage dynamique, `Game/World/ThermalBirdsView.cs` ; **P3** : sonde d'air, touche **U**, 4 points à 25 m, 1 sonde / 2 s, 3 s d'affichage, zone `Sonde` de `MessageZones` (rôle `Probe`, sans chevauchement) ; **P7** : 4 modes (Aucune / Marqueurs / Colonnes / Complet) dans Réglages, `cm.thermviz`, local, appliqué en direct, `Game/World/ThermalViz.cs`, « Complet » forcé en vol accessible. Tests : `sim-tests/ThermalAirTests.cs` (15, dans `sim-tests-weather` : 51/51), `ThermalAirHudTests.cs` (7). Captures : `Editor/Captures/Chantier5Captures.cs`. |
| 2026-12-14 | Vibe | **Chantier 10 (FPV, corps adapté à la sellette)** : le corps complet existait (v14–v33, poings = fraction de frein, tenue de Jimena) ; ajouté `Sim/Pilot/PilotPosture.cs` (posture debout / assis / approche / dorsal / couché pilotée par `PilotPhaseNow`, `Acro`, `AcroDetect`, lecture seule), cadrage FPV par posture avec transition bornée (`FirstPersonView`), inclinaison 8° → 16° et regard qui suit les mains au frein, tests `sim-tests/PilotPostureTests.cs` (9, catégorie `FpvPosture`), preuves `Editor/Captures/FpvCaptures.cs`. Écarts : cuisses hors cadre, roulis non amorti. |
| 2026-12-14 | Vibe | **Chantier 1b, fin de l'école (leçons) : L4, L5, L6** — **L4** : moniteur contextuel (`Sim/Missions/SchoolCoach.cs`, `Sim/Items/SchoolProfiles.cs`) : voile équipée hors de la plage de PTV → il propose d'abord « Choisir sa voile » (ou, la leçon faite, ajoute le conseil boutique), parakite possédé et brevet de pilote → il propose le parcours speedfly, leçon ratée deux fois d'affilée → rappel ciblé (`LessonFailLog`, dans les flags de l'inventaire) ; la chaîne par défaut (index + 1) reste le cas général. **L5** : 56e leçon « Choisir sa voile » (parcours « Ta voile », index 55, ouverte après `premier_vol`, `LessonDef.AtShop`), 4 gestes à la boutique (ouvrir, taille dans la plage, essayer, acheter ou équiper) lus sur des événements (`LessonFlags`, `ShopWindow.LessonEvent`), étapes à pied (`LessonStep.OnFoot`, `LessonTask.UpdateOnFoot`), GPS chez le vendeur, aucune validation passive. **L6** : briefs du speedfly (leçon 16, balises du couloir) alignés sur les règles de la discipline en ligne ; **le circuit partagé avec le slalom en ligne attend le multijoueur** (chantier 3, non branché). Tests : `V34Lecons456Tests` (14), `V34SchoolProfileTests` (2), registre de validation et pilote passif ; build Unity 0 erreur ; à valider à l'écran. |
| 2026-12-14 | Vibe | **Chantier 1b, fin de l'école (missions) : MS4, MS5, défi du jour** — **MS4** : `MissionKind.Lift` → `Altitude`, nouvelle `AltitudeTask` (score = gain maximal au-dessus du départ, comme la discipline en ligne ; `GainTask` gardée pour ses tests). **MS5** : `Sim/Missions/MissionSteps.cs` — jalons non fatals (`LessonStep` réutilisé : consigne `MS_STEP_*`, mesure `LessonProgress`, repère `LessonAim`, texte `LessonPreview`) pour distance, balises, hike & fly, posé de précision, altitude, durée ; `MissionStepper` les valide indépendamment ; HUD à pied (liste complète) et en vol (jalon courant), fiche du menu avant le départ, flèche vers le repère du jalon ; écarts au tableau d'origine documentés (carte, ascendance en route, 100 m, Venturi, 360 serrés). **Défi du jour** : `Sim/Missions/DailyChallenge.cs` — graine = date locale, 6 modèles de balises réussis par pilote scripté avec tous leurs jalons et refusés au pilote passif (distances et altitude écartées après essai), 10 pièces + badge « Défi du jour » une fois par jour, série 3/7/30 jours sauvegardée (`MissionProgress.Daily`), pas de double paiement (`FreeFlightPays`), groupe en tête de Défis › Missions, HUD au ton « épreuve », badge dans « Mes diplômes ». Tests : `V33DailyTests` (16), `V33DailyChallengeTests` (25), `V33ValidationCoverageTests` (une ligne `daily:<id>` par modèle), `sim-tests-missions` entier vert (360). Build Unity `--nographics` : 0 `error CS`. Reste : défi hebdomadaire (reporté), vérification à l'écran (§ 8.5). |
| 2026-12-14 | Vibe | **Chantier 3 (multijoueur) branché sans Fusion** — interface `INetTransport` + transport factice (`FakeNetHub` : latence, gigue, pertes à graine, 6 pairs max, changement d'hôte) ; `NetRoomClient` (lobby : créer/rejoindre par code, pseudo, prêt, lancer, manches, rejouer) ; `OnlineRound` (tick partagé, commandes 15 Hz visées +8 ticks, instantanés 1 Hz, déterminisme, IA de remplissage en polaire seule, remplacement par une IA et reprise, abandon, points 10/8/6/4/2/1) ; `IPilotSource` (`LocalPilotSource`, `NetPilot`, `AiPilotSource`) ; `CompetitionKind.Altitude`, tours de slalom, `OnlineEvents()` (5 disciplines, speedfly en 3 épreuves) ; économie gelée (`Inventory.SessionReadOnly`, `OnlineEconomyGuard`, `PlayerInventory.Save` muet) ; jeu : bouton « En ligne » du menu, HUD de manche et tableaux, pilotes distants par `ParagliderView` (PilotRig intact), musique lobby/manche, 69 clés fr/en/es. **Socle corrigé** (repère monde des instantanés, rattrapage au bon plafond, cible extrapolée) : `multijoueur-branchage.md` § 1 bis. Tests `OnlineNetTests` (35, dont les 7 d'acceptation). ADR-040. **Attend le client : étapes 0 et 1 (compte Photon + AppId, import de Fusion)** ; puis étape 2 (`FusionNetTransport`) et 7. À valider à l'écran. |
| 2026-12-15 | Vibe | **Identité visuelle, bloc 1 (charte graphique)** — palette unique UI + logo `Sim/Hud/BrandPalette.cs` (36 couleurs, 60 / 30 / 10, or = événements, teal = action, brique = destructif), 51 paires de contraste prouvées (`BrandPaletteTests`, AA partout, AAA HUD/messages), police **Sora** Regular + Bold (OFL 1.1, TMP SDF dynamiques, repli LiberationSans, chiffres tabulaires `<mspace>`), tokens `BrandTokens` → `UiTheme` (rayon 12, focus, ombres). Doc `docs/fr/charte-graphique.md`, planche `docs/fr/preuves/2026-12-15-charte-graphique-planche.jpg`. **Repris ici** : bloc 2 (logo) à partir de la charte § 8. |
| 2026-12-15 | Vibe | **Identité visuelle, bloc 2 (logo)** — symbole original (pilote de dos, casque intégral à bande or, sellette, voile basse et large à caissons et stabilos, suspentes en deux V), proposition P2 retenue sur 3 ; maître `branding/logo-sombre.svg` + 4 variantes + compacte (texte Sora vectorisé), icônes 32-512, pochette itch, aperçu social 1280 × 640, splash 16/9 et 21/9, `Assets/Branding/icon.png` + `PlayerIcon.icns` remplacées ; une commande `tools/branding/generate_branding.py [--proofs]` ; preuves `docs/fr/preuves/2026-12-15-logo-*.jpg` ; charte § 9. **Repris ici** : bloc 3 (composants UiKit) ; au bloc 4, brancher le logo image dans `TitleScreen.cs` (aujourd'hui texte « Ch'Mickair »), le splash Unity et le favicon WebGL (charte § 9, fin). |
| 2026-12-15 | Vibe | **Identité visuelle, bloc 5 (menus)** — 6 onglets conservés (structure et navigation inchangées) : vignettes d'onglets procédurales (montagne, trophée, voile, nuage, cadran, curseurs ; un détail or), Équipement avec vignettes 3D des articles (40 px) et corrections de lisibilité 125 / 150 %, tick sonore de focus discret et limité (muet avec « Réduire les effets »), aide du pied contextuelle par onglet (1 ligne, courte à 125 / 150 %) ; 11 tests `MenuBlock5Tests` ; captures 6 onglets × fr/en/es × 100/125/150 % ; preuves `docs/fr/preuves/2026-12-15-menus-*.jpg` ; charte § 10, `ui-navigation.md` § 6. **Repris ici** : bloc 3 (composants UiKit, charte § 7) puis blocs 4 et 6. |
| 2026-12-15 | Vibe | **Identité visuelle, bloc 4 (écrans de base + branchements du logo)** — montage pilote + voile + vallée (16:9 et 21:9, voile Nuit ≥ 60 % côté texte, `BrandMontageCaptures`) ; titre : logo horizontal transparent, colonne de boutons (principal teal) ; chargement : même imagerie + astuces sans doublon (`TipRotation`, 2 tests) ; menu pause : petit logo en en-tête, « Retour au jeu » teal (token `Role.Primary`, plus aucun bouton principal en or) ; splash Unity : symbole du jeu + logo Unity ; favicon WebGL : documenté (pas de gabarit). Preuves `docs/fr/preuves/2026-12-15-{ecran-titre,chargement,menu-logo}.jpg` ; charte § 9. |
| 2026-12-15 | Vibe | **Identité visuelle, bloc 3 (composants, lot 1)** — boutons restylés (ardoise de la charte au lieu du presque noir), désactivé lisible (`DisabledStyle`, `SetInteractable`), dégradé doux sans texture (`SoftGradientFx`), interrupteur / curseur / barre de défilement / champ de texte aux tokens ; `BrandPaletteTests` + 1 test ; captures 3 langues × 3 échelles, boutique, HUD ; charte § 11. **Repris ici** : bloc 4 (écrans de base) ; reste du bloc 3 (dialogues illustrés, couleurs en dur § 7, `HudOverlapCheck` Stats × VentBoussole) noté charte § 11. |
| 2026-12-15 | Claude | **Point de reprise (quota hebdomadaire ≈ 96 %)** — fait et commité : semaine 1, acro, musiques, météo, FPV, école, multijoueur Photon Fusion (testé à deux instances), pilote FBX (tenues de vol, boutique H/F, Kim Possible par code), identité visuelle blocs 1 (charte, Sora), 2 (logo) et 5 (menus), nettoyage du dépôt (~13 Go disque, 1 111 captures non citées retirées de HEAD). **Repris ici** après la remise à zéro du 20/12, dans l'ordre : identité bloc 3 (composants UiKit + liste § 7 de la charte : RegionMap, MapScreen, vario LCD, FlightGauges, GpsDevice, ShopWindow, ButtonIdle, boutons désactivés ; `HudOverlapCheck` Stats × VentBoussole), bloc 4 (titre et chargement, brancher le logo dans `TitleScreen.cs` l.159, splash Unity, favicon WebGL), bloc 6 (HUD essentiel, Accessibilité, chaperon, sons) ; puis passe jouabilité (chantier 8, défauts : Grand Décollage du Cross, spirale hors voiles acro, marche FPV corps femme) ; puis promotion (chantier 4 : page itch, aperçu GitHub, release) ; enfin PR vers main après validation client. |
| 2026-12-15 | Claude | Bloc 3 (composants) : lot 1 fait (boutons ardoise, désactivé lisible, dégradé doux, tokens, cadre de focus des champs, HudOverlapCheck vert). **Repris ici** : lot 2 (dialogues, en-têtes illustrés), lot 3 (couleurs en dur : ShopWindow, GpsDevice, FlightGauges, vario LCD, MapScreen/RegionMap), puis bloc 4 (dont bouton principal « Retour au jeu » encore or → teal, logo dans TitleScreen et en-tête du menu), bloc 6, jouabilité, promotion, PR vers main. |
| 2026-12-15 | Vibe | **Identité visuelle, bloc 3 (lots 2 et 3)** — dialogues en carte éclairée avec vignette d'en-tête, champ de texte à contour fin, jauges (plaque HUD 96 %), GPS, vario LCD, boutique, carte M passés aux tokens (exceptions cartographiques et verre LCD documentés, charte § 11.1) ; 19 paires de contraste ; libellés du GPS en vol rendus visibles (cadre trop bas avec Sora). Preuves `docs/fr/preuves/2026-12-15-composants-{dialogue,gps-jauges,carte}.jpg`. Reste : tailles et marges littérales, MissionScene, VirtualKeyboard, PlayHud.*. |
| 2026-12-15 | Client | **PREMIÈRE TÂCHE après la remise à zéro (20/12)** : recette en jeu (Ctrl+Maj+R) — afficher la LISTE des 255 tests de `docs/fr/recette.html` dans le panneau (sections, « Comment tester » / « Attendu », statut ✔/✘/⚠ par test, commentaire, capture Ctrl+Maj+P jointe au test courant, précédent/suivant, filtre « à faire »), source unique de la liste (extraire les données de recette.html dans `StreamingAssets/recette-tests.json` lu par le jeu ET le HTML), export Markdown des résultats + captures dans `~/Documents/ChMickair/recette-<date>/` (Mac, AZERTY, pas de touches F). Puis bloc 6, jouabilité, promotion. |
| 2026-12-24 | Claude | **Recette, première partie : défauts corrigés** (menu, carte, HUD, thermiques, marche et vélo, salon à 6, départ en vol), nouveau fond du titre, vidéo de promotion filmée dans le jeu (`PromoCaptures`, `tools/promo_video3.sh`). Reste à tester par le client : sections 4, 5, 6, 13 et la fin de 7. |
| 2026-12-24 | Claude | **Essais scriptés des sections 5, 6, 7 et 13** (`docs/fr/recette-essais-2026-12-24.md`) : 4 défauts ouverts, dont le Grand Décollage du Cross (à déplacer et recuire). |
