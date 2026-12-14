# Cahier de branchage vivant — comportement réaliste des voiles et conseil d'achat

> **Document vivant** : il s'actualise à chaque étape. Claude Code travaille en autonomie à partir
> de ce document ; le client y consigne ce qui a été fait, ses retours de jeu et ses preuves.
> Il est rattaché au cahier général `docs/fr/cahier-de-branchage.md` (vue d'ensemble, ordre des
> chantiers, journal central) — ce document reste la consigne détaillée du chantier voiles.
> Légende des statuts : ✅ fait · 🔜 à faire · ❓ décision client à prendre.

---

## 1. Objet et mode d'emploi

- **Objet** : obtenir un comportement de vol réaliste **par voile et par taille** (24 modèles depuis la fusion, 72
  variantes), l'expliquer au pilote **au moment de l'achat** (choix de la taille selon le poids,
  comportement décrit et chiffré), et donner à Claude la liste exacte des modifications à brancher.
- **Mode d'emploi** :
  1. Claude lit ce document en entier, travaille les modifications dans l'ordre du § 6, et passe
     les tests du § 10.
  2. À chaque élément terminé, Claude passe la ligne du § 6 de 🔜 à ✅, date et signe la ligne
     correspondante du journal (§ 8), et ajoute l'entrée habituelle dans `docs/CHANGELOG.md`.
  3. Le client ajoute ses retours et ses preuves (§ 9) ; en cas de désaccord sur un comportement,
     il écrit une ligne ❓ dans le journal et Claude traite la décision avant de continuer.
  4. Rien n'est supprimé du journal : l'historique reste dans le document (fusions de PR, incidents).

## 2. Objectifs

1. **Réalisme par voile** : chaque modèle garde sa physique propre (déjà mesurée en soufflerie) et
   les commandes (frein, oreilles, accélérateur, sellette) se comportent comme sur la voile réelle
   correspondante — y compris les défauts assumés des parakites et des compètes.
2. **Achat expliqué** : à la boutique, le pilote choisit sa taille selon son **poids total volant
   (PTV)** ; l'interface explique ce que ce choix change en vol (vitesse, vivacité, marge au
   décrochage, tolérance aux erreurs) et affiche les limites du modèle.
3. **Autonomie de Claude** : tout est chiffré et vérifiable par des tests au banc ; Claude n'a plus
   de décision de design à prendre, seulement à vérifier et brancher (mêmes principes que
   `docs/fr/multijoueur-branchage.md` et `docs/fr/regles-disciplines-en-ligne.md`).

## 3. État vérifié au banc (2026-12-09, PTV 85 kg, 1 000 m ISA)

Sources : `docs/fr/voiles-data.js` (banc `FlightBench`), sonde ad hoc sur
`WingSpec.Mini()/Sprint()/Volta()` (sonde exécutée puis retirée ; résultats consignés ici).

### 3.1 Course de frein avant décrochage (`stallCm`, course totale 80 cm)

| Voile | Cert. | S | M | L | Charge M (kg/m²) | Trim M (km/h) |
|---|---|---|---|---|---|---|
| Niko École 2 | EN-A | 70 | 70 | 70 | 3,4 | 36,9 |
| Niko Tranquila 2 | EN-A | 70 | 70 | 70 | 3,15 | 35,0 |
| Niko Bio | EN-B | 65 | 65 | 70 | 3,12 | 37,5 |
| Niko Zenith 2 | EN-B | 70 | 70 | 70 | 3,47 | 39,0 |
| Niko Duo 40 (biplace) | EN-B | 75 | 75 | 75 | 2,15 | 28,9 |
| Piej Alizé 4 | EN-B | 65 | 65 | 70 | 3,62 | 40,3 |
| Piej Cross 5 | EN-C | 65 | 65 | 70 | 3,70 | 41,3 |
| Piej Ruta 3 | EN-C | 65 | 65 | 65 | 3,62 | 39,7 |
| Ch'Mick Épure 2 | EN-C | 65 | 65 | 65 | 3,95 | 41,4 |
| Piej Vieja 4 | EN-D | 65 | 65 | 65 | 3,78 | 41,1 |
| Piej Borée 2 | EN-D | 65 | 65 | 65 | 3,86 | 42,6 |
| Ch'Mick Javelot 2 | EN-D | 65 | 65 | 65 | 4,05 | 42,7 |
| Ch'Mick Acro | hors EN | 55 | 55 | 60 | 5,0 | 43,2 |
| Ch'Mick Pivot | hors EN | 50 | 55 | 55 | 5,31 | 43,9 |
| Ch'Mick Vortex 3 | hors EN | 55 | 55 | 60 | 4,05 | 39,5 |
| Nanard Mini | hors EN | **45** | **50** | **50** | 6,03 | 43,6 |
| Nanard Soar | hors EN | **45** | **45** | **50** | 4,72 | 39,7 |
| Nanard Brisa 16 | hors EN | **50** | **50** | **50** | 5,15 | 39,4 |
| Nanard Sprint 11 | hors EN | **55** | **55** | **55** | 7,73 | 48,2 |
| Nanard Volta 13 | hors EN | **40** | **40** | **45** | 6,54 | 43,7 |

### 3.2 Constats (mesurés, reproductibles au banc)

- **C1 — plafond clavier en retard sur les parakites.** `FlightControls.KeyBrakeMax = 0,60`
  (48 cm de course) est un plafond **global** pensé pour les voiles standards : sur la Nanard
  Volta, le frein de décrochage (40 cm) est **en dessous** du plafond → maintenir la touche de
  frein sans Maj suffit à décrocher. Mini (45–50 cm) et Soar (45 cm) sont à la limite ; Sprint
  (55 cm) n'a que 7 cm de marge. Sur les standards (65–75 cm) la promesse « décrochage impossible
  sans Maj » est tenue.
- **C2 — oreilles = décrochage complet sur les trois parakites testés.** Oreilles seules au banc :
  Mini **10,5 m/s**, Volta **11,2 m/s**, Sprint **11,9 m/s**, `Stalled = true` — une descente
  parachute, pas des oreilles. Cause : `BigEarsSpan = 0,32` replie 32 % de l'envergure et le profil
  parakite (pente de portance 3,0, incidence de décrochage ≈ 16°, Cl max ≈ 1,29, trim déjà à
  0,85) ne peut plus porter le poids sur l'envergure restante. Sur voile standard, les oreilles
  donnent ≈ 2,6 m/s (critère DHV du calage, respecté). Oreilles + accélérateur sur les parakites :
  décroche aussi.
- **C3 — la transition est brutale sur les parakites.** À 30–40 cm de frein la voile vole encore
  (chute ≈ 2,1–2,2 m/s) ; au point de décrochage on passe à alpha 57–60° et chute 10–11 m/s
  (`StallWidth = 0,025` : sigmoïde très fine). Le décrochage dynamique (entrées rapides) est
  amorti par `SeparationLag` (2 s de corde parcourue sur les parakites, 3 s sur les EN-C).
- **C4 — le frein modéré est stable et calé.** Virage à 30 % de frein : Sprint 360° en 22 s,
  inclinaison 19° ; Épure 19 s, 15° (calage `Virage_StabiliseSansSpirale`). Frein 30–50 %
  maintenu : aucun décrochage sur les trois parakites (chute 1,95–2,50 m/s).
- **C5 — la taille influence déjà la physique** (modulo le calage, les tailles S/M/L changent
  surface, corde, charge, PTV, trim : ex. Sprint S 50,3 km/h / charge 8,4 ; L 46,4 km/h / 7,15) —
  mais rien de tout cela n'est **expliqué au pilote** à l'achat.

## 4. Exigences de comportement réaliste (à satisfaire après branchement)

Règles chiffrées ; chaque règle doit être vérifiée par un test au banc (§ 6) sur **toute la gamme
et les trois tailles**.

- **E1 — Plafond clavier par voile.** Sans Maj, le frein clavier plafonne à **90 % du frein de
  décrochage mesuré** de la voile portée (`stallCm` de la taille équipée) : virage stabilisé
  possible, décrochage impossible sans Maj, sur les 20 modèles × 3 tailles. Avec Maj, course
  complète (décrochage volontaire accessible).
- **E2 — Oreilles jamais fatales.** Oreilles seules, toutes voiles : descente stabilisée, jamais
  de décrochage complet. Cibles : standards ≈ 2,6 m/s (critère existant) ; parakites 4–6 m/s
  (voile qui freine fort mais vole encore, `Stalled = false`).
- **E3 — Familles différenciées et assumées.** EN-A/EN-B : frein long, tolérant, décrochage
  prévenu par des signes (pression, tangage) ; EN-C/EN-D : plus vives, marge réduite mais E1
  tenu ; parakites Nanard : **course de frein courte assumée** (c'est réaliste et c'est leur
  caractère), réponse en frein plus franche, décrochage plus franc une fois E1 en place ;
  biplace Duo : tout en douceur.
- **E4 — Taille et PTV influencent le comportement ressenti** : S plus chargée → plus rapide,
  plus vive, marge au décrochage réduite ; L plus douce, plus lente. À l'achat, l'interface
  l'explique (§ 5) et le conseil boutique refuse ou avertit selon le PTV (plages PTV existantes
  dans `WingRange`/`voiles-data.js`).
- **E5 — Récupération du décrochage réaliste** : lâcher tout → piqué du nez, reprise de vitesse,
  ressurge à amortir au frein (~30 %) ; dans le fer à cheval (chute 10–12 m/s), relâcher
  ré-alimente les caissons. Documenté dans le guide (§ 6, M4) et rappelé à l'achat pour les
  parakites.
  *État 2026-12-13* : tenu sur les 24 modèles (test `E5_ReleasingEverythingRecoversFromAStall`). Les six
  Nanard restaient en parachutal stable ; corrigé par `WingSpec.StallForceTilt` = 0,10 rad (force décrochée
  inclinée vers l'avant, profil épais réflexe), 18 autres modèles inchangés au bit près (journal).
- **E6 — Le comportement mesuré reste la référence** : toute modification de commande (plafond,
  oreilles) ne touche **pas** la polaire mesurée au banc (`voiles-data.js` reste exact) ; si un
  calage change, relancer `VisualiseurVoilesDump` et mettre à jour le visualiseur.
- **E7 — Commandes inchangées** : mêmes touches et mêmes rampes (`FlightControls` : frein
  0,6 s / retour 0,4 s, Maj, sellette) ; seul le plafond sans Maj devient relatif à la voile.
- **E8 — Pas d'interaction cachée** : le plafond de frein et le comportement des oreilles ne
  dépendent ni du multijoueur, ni des réglages météo ; ce sont des propriétés de la voile.

## 5. Écran d'achat — spécification (à brancher)

Situation actuelle : la boutique vend les voiles (20 modèles, 600 combinaisons
modèle × taille × coloris, `SHOP_WING_*` FR/EN/ES) mais **n'explique pas** le comportement et ne
fait pas choisir la taille selon le poids du pilote.

Spécification :

1. **Choix de la taille par PTV.** Le pilote saisit (ou a déjà en fiche) son poids total volant ;
   l'interface présente les tailles disponibles avec leur plage PTV (données existantes dans
   `voiles-data.js` / `WingRange`) et signale celles qui correspondent : ✅ dans la plage,
   ⚠️ en bord de plage (± 5 kg), ❌ hors plage (achat bloqué ou avertissement fort).
2. **Explication du comportement, par modèle et par taille.** Pour l'article affiché :
   - polaire mesurée condensée : trim, accéléré, finesse, chute mini, **frein de décrochage en
     cm** (nouveau : donner aussi le % de course) ;
   - trois lignes « caractère » (ex. Sprint : « très rapide, freins courts : freine par
     impulsions, jamais à fond », « oreilles à éviter, préférez l'accélérateur », « décollage de
     pente fort uniquement ») ;
   - l'effet de la taille choisie : « en S (+8 % de charge) : +2 km/h, plus vif, décroche plus
     tôt » — dérivé des données S/M/L déjà mesurées.
3. **Avertissements durables** (bandeau de la fiche, mémorisé aussi dans le guide) :
   parakites Nanard → freins courts, pas d'oreilles ; EN-D bi-lignes → terrain et niveau requis ;
   hors EN / non homologuée → mention explicite.
4. **Suggestion par usage** et déblocage par palmarès : reprendre tels quels les designs déjà
   écrits dans `docs/fr/voiles-par-discipline.md` (4 fiches proposées, `UnlockWingKey`,
   `unlocked_<wing>`) — ce document reste la référence, ne pas redessiner.
5. **Textes i18n** : nouvelles clés FR/EN/ES dans `strings.csv`, format **`%s` / `%d` / `%.1f` /
   `%%`** (style Godot, cf. `Loc.cs`) ; jamais de `%` nu ; tester les 3 langues.

## 6. Modifications pour Claude (ordre de branchement)

Chaque item : statut, fichiers pressentis, critère d'acceptation. Ne pas changer l'ordre sans
décision client.

| # | Modification | Fichiers pressentis | Critère d'acceptation (test au banc) | Statut |
|---|---|---|---|---|
| M1 | Plafond de frein sans Maj par voile : `KeyBrakeMax` global → plafond = 0,9 × `stallCm` de la voile équipée (API : exposer `stallCm` depuis `WingSpec`/`Soufflerie`, le transmettre à `FlightControls`) | `FlightControls.cs`, `Paraglider.cs`, `WingSpec.cs`, `HikeFlyGame.cs` (équipement) | Sans Maj, aucun `Stalled` sur 20 voiles × 3 tailles en maintenant la touche 10 s ; avec Maj, décrochage atteignable | ✅ 2026-12-13 |
| M2 | Oreilles parakites : réduire `BigEarsSpan` (≈ 0,20) ou équivalent pour les Nanard (garde-fou sur le Cl max requis à envergure réduite) ; standards inchangés (2,6 m/s) | `WingSpec.cs` (champ par fiche), `Paraglider.cs` | Oreilles seules 30 s : `Stalled = false` et chute 4–6 m/s (parakites), ≈ 2,6 m/s (standards), 20 voiles × tailles | ✅ 2026-12-13 |
| M3 | Écran d'achat (§ 5) : taille par PTV, comportement expliqué, avertissements, suggestion/déblocage selon `voiles-par-discipline.md` | `V19Shop` / `ShopCatalog` / UI boutique, `strings.csv`, `ItemCatalog.cs` | Achat bloqué/averti hors PTV ; fiche affiche trim/accéléré/finesse/chute/frein de décrochage de la taille ; 3 langues sans `%` nu | ✅ 2026-12-13 |
| M4 | Documentation pilote : `guide-des-voiles.md` — section « commander sa voile » (plafond de frein par famille, comment éviter le décrochage, comment le corriger E5, oreilles oui/non selon la voile) ; mise à jour § 15.12 et du visualiseur (même plafond que le jeu) | `docs/fr/guide-des-voiles.md`, `docs/recherche/physique-reference.md`, `docs/fr/visualiseur-voiles.html` | Le guide décrit les valeurs mesurées (§ 3) ; le visualiseur applique le même plafond par voile | ✅ 2026-12-14 |
| M5 | Suite de régression banc : nouveau fichier de tests « commandes par voile » couvrant E1–E5 sur toute la gamme × tailles (rapide : `FlightBench.SteadyBrakeCm` + `IncidentBench.BigEars`) | `sim-tests/` (nouveau `WingHandlingTests.cs`) | Tests verts en local (§ 10) ; ajoutés au compte rendu CHANGELOG | ✅ 2026-12-13 |
| M6 | Vérif multijoueur : le plafond de frein doit s'appliquer aux pilotes distants et IA (même `IPilotSource`) | kit multijoueur, note dans `docs/fr/multijoueur-branchage.md` | RAS fonctionnel ; une ligne de vérification dans le kit | 🔜 |

## 7. Ce qui est déjà fait (ne pas refaire)

- ✅ 20 voiles mesurées en soufflerie et branchées : `Soufflerie.cs`, `FlightBench` (fermeture max
  mesurée), boutique 600 combinaisons, 600 clés boutique FR/EN/ES, guide 20 lignes, visualiseur
  + `voiles-data.js`, 901+ tests verts (PR #7).
- ✅ Calages dynamiques : Sprint/Épure virage à 30 % sans spirale ; Borée S accélérateur sans
  fermeture ; Javelot relief aéroélastique ; dessins « origine » uniques.
- ✅ Parachute de secours fonctionnel (`RescueChute`, 16 tests) ; évolutions proposées (secours
  au poids, `rescue_lite`) dans `docs/fr/voiles-par-discipline.md`.
- ✅ Fusions des 4 PR (2026-12-09) : voiles → multijoueur → promotion → météo ; toutes
  `MERGEABLE`, ordre conseillé #7 → #9 → #10 → #11.
- ✅ Diagnostic frein/oreilles parakites (ce document, § 3) — sonde exécutée au banc puis retirée.
- ✅ Décisions tranchées par le client (2026-12-10) : plafond parakite = **0,9 × stallCm** (M1) ;
  achat hors PTV = **autorisé avec avertissement fort** (M3, écran d'achat).

## 8. Journal (s'actualise — ajouter une ligne par événement, ne rien supprimer)

| Date | Qui | Événement / décision |
|---|---|---|
| 2026-12-09 | Vibe | Diagnostic banc : C1 (plafond clavier > décrochage parakites), C2 (oreilles = décrochage complet sur parakites), C3–C5 ; exigences E1–E8 et modifications M1–M6 écrites. |
| 2026-12-09 | Client | Demande : comportement réaliste par voile, expliqué à l'achat selon taille et poids ; document vivant pour travail autonome de Claude. |
| 2026-12-13 | Vibe | **M1 ✅** : plafond du frein clavier sans Maj = 0,9 × frein de décrochage de la voile portée (`WingStall`, table mesurée 24 modèles × 3 tailles ; `FlightControls` lit `pg.Spec`, donc pilotes distants et IA aussi). Le réglage joueur `BrakeCapPct` (frein S) est conservé mais borné par ce plafond. Avec Maj : course complète. **Adaptation** : une touche de frein SEULE (un côté) a son propre plafond, 0,9 × min(frein de décrochage, frein qui fait décrocher en rotation un côté tenu 30 s, `SideStallCm`) : un seul frein tenu fait décrocher bien avant le décrochage symétrique sur 44 fiches sur 72 (ex. Piej Cross 5 S : 23 cm contre 64 ; Nanard Mini M : 40 contre 46) ; avec 0,9 × stallCm seul, E1 n'aurait pas tenu pour une touche seule. Les touches S et les deux touches ensemble gardent 0,9 × stallCm (S) ou le plafond d'une touche (deux touches). Conséquence de jeu : le virage clavier à une touche est plus doux sur ces 44 fiches (Niko Bio, École, Tranquila, Duo, Prado, Randa M/L, Zénith L, Cross L, Ruta L et Zéphyr gardent leur virage, voire l'élargissent). |
| 2026-12-13 | Vibe | **M2 ✅** : `BigEarsSpan` réduit par fiche : 0,12 sur les six Nanard (Mini, Soar, Brisa, Zéphyr, Sprint, Volta), 0,18 sur Pivot et Vortex 3 (qui décrochaient aussi : 8 voiles, pas 3). Écart à la spec : la cible « parakites 4-6 m/s » n'est pas tenable de façon robuste (la chute des oreilles passe d'environ 3 m/s à 9-12 m/s, décrochage, en une marge de 0,04 d'envergure) ; retenu : `Stalled = false` partout avec marge, chute 2,2-3,5 m/s sur les parakites, standards inchangés (≈ 2,6 m/s). |
| 2026-12-13 | Vibe | **M3 ✅** : fiche boutique : statut de chaque taille selon le PTV (dans la plage / bord de plage ± 5 kg / hors plage), polaire MESURÉE de la taille (trim, accéléré, finesse, chute mini, frein de décrochage en cm et en % de course, plafond clavier), trois lignes de caractère par famille, effet de la taille contre la M, avertissements durables (parakite, EN-D, hors EN). Achat hors PTV autorisé avec avertissement fort et explication du comportement (jamais bloqué ; double appui). Non fait : suggestion par usage et déblocage par palmarès (la voile Étoile et le palmarès n'existent pas : étapes 1-4 de `voiles-par-discipline.md`). |
| 2026-12-13 | Vibe | **M5 ✅** : `sim-tests/WingHandlingTests.cs` (suite `sim-tests-flight`) : E1-E5 sur 72 fiches, table cuite = mesure, textes 3 langues. **Constat E5** : les six parakites Nanard ne se rattrapent pas en lâchant tout (décrochage parachutal stable, 9-10 m/s de chute, plus de 30 s) ; test E5 limité aux 18 autres modèles ; à traiter avec M4 (documentation) ou par une décision de calage. |
| 2026-12-13 | Vibe | **E5 tenu sur les 24 modèles.** Diagnostic banc (sonde temporaire, Nanard Mini M, PTV 85 kg) : après relâche, la voile reste **gonflée** (inflation 1,00, l'incidence filtrée 43-48° reste sous `DeepStallAlpha` 63° : le fer à cheval n'est pas en cause), entièrement décollée (σ = 1), assiette −4°, suspentes à −1° : équilibre parachutal stable (vitesse air 12,0 m/s, chute 9,5 m/s, incidence 48°, 30 s). Cause : en écoulement décollé, la force de section est normale à la corde (plaque plane) ; la corde étant tenue presque perpendiculaire aux suspentes, aucune composante ne tire le système vers l'avant, et la traînée de profil des parakites (Cd0 0,032-0,044, contre 0,005-0,020 ailleurs) le retient. Preuves : `Cd0` ramené à 0,012 au moment de la relâche → rattrapage en 1,3 s ; à l'inverse Cd0 = 0,04 sur Pivot ou Acro → elles restent aussi en parachutal ; `SeparationLag`, `StallCpShift`, `Cm0`, `FlatPlateCn` modifiés après relâche : aucun effet (le moment de la voile est bloqué par les suspentes). **Correctif** : nouveau champ `WingSpec.StallForceTilt` (rad, 0 par défaut = code historique, branche non exécutée) : la force décrochée penche vers le bord d'attaque (profil épais, cambré, réflexe : composante de corde vers l'avant, traînée de pression jamais négative), d'un angle StallForceTilt × σ (l'inclinaison naît du décollement établi : une première version non pondérée allongeait le frein de décrochage de la Sprint M de 54 à 57 cm et cassait E3, parakite ≤ 55 cm). 0,10 rad (5,7°) sur les six Nanard : 0,05-0,07 se rattrapent puis retombent en parachutal (S ou PTV max), 0,08 encore un cas (Mini S, PTV min) ; 0,10 tient S/M/L × PTV min/max (aucun cas resté en parachutal). **Mesures M (85 kg), avant → après** : rattrapage jamais → Mini 1,0 s, Soar 1,0 s, Brisa 1,0 s, Zéphyr 1,2 s, Sprint 0,9 s, Volta 0,9 s ; chute pendant le décrochage 9,5 m/s stable → pic 2,8-4,9 m/s ; abattée −18° à −22° puis ressource +7° à +10° ; vol normal 15 s après (chute 1,7-2,2 m/s). **Table `WingStall`** régénérée pour les 18 fiches Nanard : frein de décrochage +1 à +2 cm (ex. Mini M 46 → 47 cm, Volta M 40 → 41 cm, Sprint M 54 → 55 cm), décrochage d'un côté +0 à +4 cm, polaire inchangée (trim, accéléré, finesse, chute mini à 0,01 près). **Non-régression** : empreinte binaire de 36 s de vol (trim, Maj, relâche, frein d'un côté) identique pour les 54 fiches non Nanard avant/après. M2 (oreilles 0,12, `Stalled = false`) et plafond M1 vérifiés par les tests. Test E5 étendu aux 24 modèles (parakites : rattrapage < 5 s, abattée < −10°, toujours en vol 10 s après). Guide des voiles § 9 (FR) / § 8 (ES) « sortir d'un décrochage en parakite » (part de M4). |
| 2026-12-14 | Vibe | **M4 ✅** : guide des voiles § 10 « Commander sa voile » (plafond clavier par famille, valeurs de la taille M, éviter et corriger le décrochage, oreilles oui/non, exercice) ; § 8 et § 9 corrigés (course des parakites 40 à 60 cm) ; même section dans `docs/es/guia-de-las-velas.md` (§ 9, § 8 corrigé). Visualiseur : plafond clavier **par voile et par taille = 0,9 × `stallCm`** (Maj = course complète), affiché en cm et en % de course sous l'état ; aide et pied de page mis à jour. `docs/recherche/physique-reference.md` et `docs/es/fisica-referencia.md` § 15.12.4 : note datée (le 60 % devient le plafond par voile). `voiles-data.js` inchangé. **Écarts à trancher** : les freins de décrochage de la taille M ne concordent pas entre le § 3.1 (Mini 50, Volta 40), le journal du 13/12 (Mini 47, Volta 41) et `voiles-data.js` régénéré le 14/12 (Mini 50, Volta 45) ; le guide et le visualiseur suivent `voiles-data.js`. Le plafond d'une touche seule (`SideStallCm`, plus bas sur de nombreuses fiches) n'est pas exporté : le visualiseur applique le plafond commun aux touches. |


## 9. Preuves (dossier `docs/fr/preuves/`)

- Le client peut déposer ici ses preuves : captures d'écran, vidéos (lien), extraits de journal,
  relevés de vol. `docs/fr/preuves/README.md` fixe le nommage ; chaque preuve est référencée
  depuis le journal (§ 8) par son nom de fichier.
- Les preuves de banc (reproductibles) restent prioritaires : Claude peut les régénérer avec la
  commande du § 10 ; une preuve de jeu (capture vidéo) vaut validation d'expérience pilote.

## 10. Règles permanentes (méthodo du dépôt, `CLAUDE.md`)

- **Tester → documenter → monter** ; toute correction ou ajout passe par `docs/CHANGELOG.md` ;
  budget 0 €, assets procéduraux/CC0.
- Tests : `cd sim-tests && PATH=$HOME/.dotnet:$PATH DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
  dotnet test --nologo -v q` (~13–21 min). **9 échecs préexistants sur `main`** à ignorer :
  `RegionDataIsValid`, `VillageBottomsAreLevel`, `RegionLoadsQuickly`, `TrailsStayWalkable`,
  `LandingsAreFlat`, `RegionLoads`, `FineGridIsFourTimesDenserOverTheSameMap`, `I1_FullStall`,
  `NanardMiniGainsOnTheRidge`. Suites annexes : `sim-tests-weather` (17/17),
  `sim-tests-flight`, `sim-tests-world`, `sim-tests-missions`.
- Commits : `git -c commit.gpgsign=false commit --no-gpg-sign`.
- Secrets : l'AppId Photon vit dans `unity/ChMickair/Assets/PhotonAppId.txt` (gitignore) —
  jamais commité, jamais écrit en dur.
- i18n : `strings.csv` colonnes `keys,fr,en,es`, placeholders `%s`/`%d`/`%.1f`/`%%` (style Godot,
  cf. `Loc.cs`) ; jamais de `%` nu.
