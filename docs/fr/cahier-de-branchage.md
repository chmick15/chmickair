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
>    (fichiers, valeurs, critères d'acceptation, tests). Ne modifie rien que ces documents ne
>    demandent pas.
> 3. À chaque élément terminé : passe son statut à ✅ ici et dans le document spécialisé, ajoute
>    une ligne datée au journal (§ 7), mets à jour `docs/CHANGELOG.md`, et passe les tests (§ 8).
> 4. Ne décide jamais seul une question marquée ❓ : liste-la au client et attends sa réponse.
> 5. Si un comportement en jeu contredit un document, fais une mesure au banc pour vérifier,
>    puis corrige le document OU le code — et explique dans le journal lequel des deux avait tort.
> 6. Règles permanentes (§ 8) : tester → documenter → monter ; budget 0 € ; assets
>    procéduraux/CC0 ; secrets jamais commités ; commits sans GPG.
>
> Commence par le chantier 0 (fusion des PR), puis rends compte avant d'attaquer le chantier 2
> (multijoueur : il touche le code de vol).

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
| B | **Multijoueur** : socle réseau testé, kit de branchage, 5 disciplines en ligne | PR #9 (socle testé 29/29) | `docs/fr/multijoueur-branchage.md` (8 étapes) + `docs/fr/regles-disciplines-en-ligne.md` (écrans, i18n, config, 7 tests) | ✅ spécifié — branchage 🔜 |
| C | **Promotion** : branding, planches, fiches itch FR/EN, plans de captures | PR #10 (docs + assets) | `docs/fr/promotion-plan.md` + `docs/fr/captures-a-prendre.md` | ✅ préparé — publication 🔜 |
| D | **Météo/thermiques** : analyse et 7 propositions chiffrées P1–P7 | PR #11 (analyse) | `docs/fr/meteo-thermiques-ameliorations.md` (P1–P7, ordre conseillé) | ✅ spécifié — branchage 🔜 |
| E | **Voiles par discipline** : 4 fiches proposées, conseil boutique, déblocage par palmarès | (dans PR #7) | `docs/fr/voiles-par-discipline.md` (plan en 6 étapes) | ✅ spécifié — branchage 🔜 |

Tout est déjà fusionné entre branches dans l'ordre : chaque PR contient les précédentes (A ⊂ B ⊂ C ⊂ D).

## 3. Ordre de travail

| Chantier | Contenu | Statut |
|---|---|---|
| **0. Fusionner les PR** | Sur GitHub, dans l'ordre **#7 → #9 → #10 → #11**, une par une en vérifiant le vert entre chaque (toutes `MERGEABLE`, chaque PR contient les précédentes). Le reste de ce document suppose que `main` contient tout. | 🔜 |
| **1. Voiles — comportement et achat** | Suivre `cahier-branchage-voiles.md` : M1 (plafond de frein par voile) → M2 (oreilles parakites) → M3 (écran d'achat taille/PTV) → M4 (guide pilote) → M5 (tests de régression banc) → M6 (vérif multijoueur). Puis `voiles-par-discipline.md` (4 fiches, conseil boutique, déblocage, secours au poids). | 🔜 |
| **2. Multijoueur** | Suivre `multijoueur-branchage.md` étape par étape (~2,5 semaines) et `regles-disciplines-en-ligne.md` pour les 5 disciplines (écrans, i18n, `NetSessionConfig`, 7 tests d'acceptation). Décisions actées : speedfly discipline à part entière, pseudo saisi à chaque session, **6 joueurs max**, RPC Fusion, récompenses gelées, `NET_ROOM_FULL`. ⚠️ AppId Photon dans `unity/ChMickair/Assets/PhotonAppId.txt` (gitignore) — le lire au runtime, jamais l'écrire en dur ni le commiter. | 🔜 |
| **3. Promotion** | Suivre `promotion-plan.md` : GitHub (aperçu social `branding/github_social.png`, description, topics, releases) puis itch.io (cover, textes `fiche-itch.md`/`itch-page.md`, tags, devlog). Les captures 3D demandent Unity sur la machine du client : suivre `captures-a-prendre.md` (routines `V*Captures`), en attendant utiliser les planches `docs/fr/voiles-planches/`. | 🔜 |
| **4. Météo/thermiques** | Suivre `meteo-thermiques-ameliorations.md` dans l'ordre conseillé : **P1** (thermiques actifs sur carte) → **P2** (oiseaux) → **P3** (sonde d'air) → **P7** (visualisation des colonnes, 4 modes dans les options, `Game/World/ThermalViz.cs`) → **P4** (brume/ciel voilé) → **P5/P6**. Lecture pure de `ThermalField`, modèle de vol inchangé, réglage de visualisation local (non transmis en multijoueur). | 🔜 |

Dépendances à respecter : le chantier 2 (multijoueur) vient **après** le 1 (voiles) car il
s'appuie sur `IPilotSource` posé pendant M1/M6 ; le chantier 4 (météo) peut avancer en parallèle
du 3 ; le P7 de météo se branche avant le branchage multijoueur si possible (il touche le HUD).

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

## 5. Questions ❓ en attente du client

- Voiles : valeur exacte du plafond parakite (0,9 × décrochage vs courbe par famille) ;
  autoriser l'achat hors PTV avec avertissement fort ou le bloquer (`cahier-branchage-voiles.md`).
- Multijoueur : rien — les 4 décisions ouvertes du kit ont été tranchées (§ 9 du kit).
- Promotion : date de publication itch.io et fréquence des devlogs.
- Météo : rien — l'ordre P1→P2→P3→P7→P4→P5/P6 est acté.

## 6. Preuves

Le client dépose ses preuves de jeu dans `docs/fr/preuves/` (nommage dans le README du dossier)
et les référence dans le journal (§ 7). Les mesures de banc restent reproductibles par les tests
(§ 8) ; une preuve de jeu vaut validation d'expérience pilote.

## 7. Journal central (s'actualise — une ligne par événement, ne rien supprimer)

| Date | Qui | Événement / décision |
|---|---|---|
| 2026-12-09 | Vibe | Création du cahier général : orchestration des 5 chantiers, renvois vers les documents spécialisés, ordre de travail et dépendances. |
| 2026-12-09 | Vibe | Fusion des 4 PR entre branches (voiles → multijoueur → promotion → météo) ; toutes `MERGEABLE` sur GitHub. |
| 2026-12-09 | Client | Retour de vol : décrochage au frein et aux oreilles sur les Nanard → diagnostic banc et cahier des voiles (`cahier-branchage-voiles.md`). |
| 2026-12-09 | Client | Décisions multijoueur actées : speedfly discipline à part, pseudo à chaque session, 6 joueurs max, RPC Fusion. |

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
