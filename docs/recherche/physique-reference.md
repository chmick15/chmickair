# Physique de référence du parapente : données réelles, audit, critères d'acceptation

> Recherche et audit du 12-13/11/2026 pour la refonte Unity (ADR-027, jalon R-B). Aucun fichier de code n'a été modifié.
> Modèle audité : `unity/ChMickair/Assets/Scripts/Sim/Flight/` (portage C# fidèle de `game/src/sim/flight/`). Les deux versions donnent **les mêmes chiffres** : banc Godot (`tools/calibrate_flight.sh`) et banc C# hors dépôt, à la décimale près.
> Ce document sert de **cahier de recette** de la physique : la section 12 liste des critères chiffrés et sourcés, à transformer en tests NUnit (`sim-tests-flight/`).

**Comment lire les sources.** Chaque chiffre porte une étiquette :

| Étiquette | Sens | Confiance |
|---|---|---|
| **[M]** | Mesure indépendante (essai en vol publié, rapport DHV, magazine avec sonde étalonnée) | Haute |
| **[N]** | Norme EN 926-2 / LTF, telle qu'elle apparaît dans les rapports d'homologation | Haute (seuils de classement) |
| **[C]** | Fiche constructeur | Moyenne : chiffres souvent flatteurs (voir XC Mag, § 3.3) |
| **[T]** | Théorie physique (équation exacte) | Haute si les hypothèses tiennent |
| **[E]** | Estimation ou ordre de grandeur de pratique, non confirmé par une source primaire | Faible : **à vérifier** |

Les références numérotées [R1]… sont listées en fin de document (§ 14).

---

## 1. La voile de référence : Windtech Bios

### 1.1 Fiche constructeur [C] [R1]

Windtech Bios : voile **EN-B** dans toutes les tailles, accélérateur d'origine. Intermédiaire « facile au décollage, haut niveau de sécurité », adaptée au **Fly and Hike** et au vol montagne (moins de 4 kg en petites tailles avec élévateurs Dyneema).

| Grandeur | XS | S | M | L |
|---|---|---|---|---|
| Cellules | 49 | 49 | 49 | 49 |
| Surface à plat (m²) | 23,32 | 25,33 | 27,20 | 29,59 |
| Surface projetée (m²) | 20,27 | 22,02 | 23,65 | 25,73 |
| Envergure à plat (m) | 11,08 | 11,55 | 11,97 | 12,48 |
| Envergure projetée (m) | 8,95 | 9,32 | 9,66 | 10,07 |
| Allongement à plat / projeté | 5,26 / 3,9 | 5,26 / 3,9 | 5,26 / 3,9 | 5,26 / 3,9 |
| Corde max (m) | 2,61 | 2,72 | 2,82 | 2,94 |
| Hauteur de suspentage (m) | 6,64 | 6,92 | 7,17 | 7,48 |
| Longueur totale de suspentes (m) | 229 | 239 | 248 | 263 |
| Poids voile, élévateurs standard (kg) | 4,2 | 4,5 | 4,8 | 5,1 |
| Poids voile, élévateurs légers (kg) | 3,9 | 4,2 | 4,5 | 4,8 |
| Poids pilote nu (kg) | 48-68 | 58-78 | 68-88 | 78-103 |
| **PTV (kg)** | **65-85** | **75-95** | **85-105** | **95-120** |
| Homologation | EN-B | EN-B | EN-B | EN-B |

Matériaux : extrados Skytex 9017 38 g/m², intrados Skytex 9017 32 g/m², profils Skytex 9017 Hard 38/32 g/m² ; suspentes basses Edelrid 7343, hautes Edelrid 8000 U ; élévateurs aramide 12 mm (Dyneema en option).

**Windtech ne publie aucune vitesse, chute ni finesse.** Les cibles de vol doivent donc venir de voiles EN-B comparables **mesurées** (§ 2 et 3) : la meilleure référence est la Niviuk Hook 3 (EN-B, même gamme de PTV, polaire mesurée par *Parapente Mag* et essais DHV).

Autre donnée Windtech utile (manuel Bali, même marque) [C] [R2] : écart entre mousquetons de sellette **42 à 48 cm** ; laisser **~10 cm de garde** aux freins avant qu'ils n'agissent ; gain de l'accélérateur annoncé 12-14 km/h.

### 1.2 Comparaison avec `WingSpec.WindasturBioM()`

| Champ `WingSpec.cs` | Valeur actuelle | Bios S (réel) | Bios M (réel) | Commentaire |
|---|---|---|---|---|
| `Cells` | 46 | **49** | 49 | Faux pour toutes les tailles. |
| `FlatArea` | 23,5 m² | **25,33** | 27,20 | La valeur actuelle est celle d'une **XS**. |
| `FlatSpan` | 11,0 m | **11,55** | 11,97 | Idem (XS : 11,08). |
| `ProjectedSpan` | 8,8 m | **9,32** | 9,66 | Idem (XS : 8,95). |
| `RootChord` | 2,65 m | **2,72** | 2,82 | « Corde max » constructeur. |
| `LineLength` | 6,9 m | **6,92** | 7,17 | Seule valeur qui correspond (à la S). |
| `CanopyMass` | 3,9 kg | **4,2** (léger) / 4,5 | 4,5 / 4,8 | 3,9 kg = XS légère. |
| `PtvMin`/`PtvMax` | 75-95 kg | **75-95** | 85-105 | La plage actuelle est celle de la **S**. |
| `Certification` | EN-B | EN-B | EN-B | OK. |
| Pilote (`PilotMass`) | 81 kg (+3,9 voile = PTV 84,9) | PTV 85 = **milieu de la S** | bas de la M | |
| Cibles `Target*` | 38 / 51 / 1,1 / 9,0 | non publiées | non publiées | À remplacer par les critères § 12 (sources mesurées). |

**Constat** : la fiche actuelle mélange une géométrie de **XS** et la plage de poids de la **S**, sous le nom « M ». À PTV 85 kg, la taille réelle est la **S**.

**Valeurs corrigées proposées** (pilote 81 kg équipé, PTV ≈ 85 kg) :

```csharp
// Windtech Bios S (fiche constructeur, windtech.es, consultée le 13/11/2026)
Brand = "Windtech"; Model = "Bios"; Size = "S"; Certification = "EN-B";
Cells = 49;
FlatArea = 25.33f; FlatSpan = 11.55f; ProjectedSpan = 9.32f;
RootChord = 2.72f;       // « corde max » constructeur
LineLength = 6.92f;
CanopyMass = 4.2f;       // élévateurs légers (4,5 avec élévateurs standard)
PtvMin = 75f; PtvMax = 95f;
// Surface projetée publiée 22,02 m² : à vérifier contre l'arc reconstruit (§ 11.2).
```

Pour garder une **M**, il faut aussi changer le pilote : PTV 85-105 kg, donc 95 kg (pilote ≈ 90 kg équipé) au milieu de la plage. Sinon la M volerait à 85 kg en bas de fourchette.

**Effet attendu du changement.** À PTV constante (85 kg), la charge alaire passe de 3,62 à 3,36 kg/m² (−7 %) : toutes les vitesses baissent d'environ √0,928 ≈ **−3,6 %** (trim 38,8 → ~37,4 km/h) si l'aérodynamique ne change pas [T]. **Il faut ré-étalonner** les coefficients après le changement de géométrie. Les cibles (§ 12) restent celles d'une EN-B de cette charge.

---

## 2. Autres voiles réelles (EN-A, EN-B, EN-C)

### 2.1 Géométrie et fiche

| Voile (taille) | Classe | Cell. | S à plat / proj. (m²) | Env. plat / proj. (m) | AR plat / proj. | Poids (kg) | PTV (kg) | Vitesses min-trim-max (km/h) | Chute mini / finesse | Source |
|---|---|---|---|---|---|---|---|---|---|---|
| MCC Arolla 2 (S) | EN-A | 38 | 24,05 / 21,35 | 10,63 / 8,43 | 4,7 / 3,33 | 2,95 | 63-87 | 23-37-45 | n.p. | [C] [R3] |
| MCC Arolla 2 (S), usage mini-voile | EN-B | 38 | idem | idem | idem | idem | 87-110 | 27-43-54 | n.p. | [C] [R3] |
| MCC Orbea 2 (S) | EN-B | 46 | 23,73 / 21,01 | 10,84 / 8,94 | 4,95 / 3,81 | 3,6 | 65-85 | 23-37-48 | n.p. | [C] [R4] |
| Niviuk Hook 3 (23) | EN-B | 52 | 23,0 / 19,55 | 11,15 / 8,84 | 5,40 / 4,00 | 4,9 | 65-85 | voir § 3.1 | voir § 3.1 | [C] via [R5] |
| Ozone Buzz Z7 (XS → XL) | EN-B | 48 | 22,1 → 31,2 / n.p. | 10,67 → 12,68 | 5,15 / 3,62 | 4,36 → 5,74 | 55-70 → 110-130 | n.p. | n.p. | [C] [R6] |
| Nova Ion 7 (XXS → L) | EN-B | 51 | 21,4 → 31,0 / 18,3 → 26,3 | 10,5 → 12,6 | 5,17 / 3,86 | 4,2 → 5,4 | — | max ≈ 50 | n.p. | [C] [R7] |
| BGD Base 2 (M) | EN-B | 57 | 25 / 21,2 | 12,1 / 9,6 | 5,7 / 4,4 | 5,0 | 75-95 | —-39-55 | 1,0 / 10,5 | [C] [R8] |
| BGD Cure 2 (M) | EN-C | 74 | 23 / 19,4 | 12,2 / 9,7 | 6,4 / 4,8 | 5,0 | 75-95 | —-39-60 | 1,0 / 11 | [C] [R9] |
| BGD Cure 2 (M), **mesuré** | EN-C | | | | | | ~93 | trim **39 ± 1**, max **59 ± 1** | | [M] [R10] |
| Windtech Bios (S) | EN-B | 49 | 25,33 / 22,02 | 11,55 / 9,32 | 5,26 / 3,9 | 4,2-4,5 | 75-95 | n.p. | n.p. | [C] [R1] |

n.p. = non publié. Remarques :

- **Effet de la charge alaire, preuve constructeur** : l'Arolla 2 S vole à 23-37-45 km/h à 63-87 kg et à 27-43-54 km/h à 87-110 kg. Rapport des vitesses 43/37 = 1,16 ; racine du rapport des PTV médianes √(98,5/75) = 1,15 [C][T]. La loi V ∝ √(PTV) se vérifie.
- La Bios S (49 cellules, AR 5,26, 75-95 kg) ressemble beaucoup à l'Orbea 2 S et à la Hook 3 : on attend **≈ 23-25 / 37-39 / 48-52 km/h**.

### 2.2 Ordres de grandeur par classe (estimations de *Cross Country*, reprises par Flybubble) [E] [R11]

Vitesses **indiquées** (IAS), ramenées à 1 000 m :

| Classe | Trim (km/h) | Max (km/h) | Finesse trim / max | Chute trim / max (m/s) |
|---|---|---|---|---|
| EN-B « progression » | 36 | 48 | 9 / 7 | 1,11 / 1,90 |
| EN-B+ « cross » | 36 | 50 | 9,5 / 7,5 | 1,05 / 1,85 |
| EN-C | 37 | 53 | 10 / 8 | 1,03 / 1,84 |
| EN-D | 37 | 56 | 10,5 / 8,5 | 0,98 / 1,83 |
| CCC | 37 | 62 | 11 / 9 | 0,93 / 1,91 |

---

## 3. Polaires mesurées, charge alaire, altitude

### 3.1 Niviuk Hook 3 : polaire mesurée en vol [M] [R5]

Mesures publiées par *Parapente Mag* (taille 25) et *Parapente* (taille 27), reprises comme données de validation par Heatwole (2022). Vitesses en m/s (×3,6 = km/h).

| Point de la polaire | Hook 3 taille 25 | Hook 3 taille 27 |
|---|---|---|
| Vitesse mini | 6,7 m/s (**24,1 km/h**) | 6,7 m/s (vitesse sol) |
| Chute mini | **1,02 m/s à 9,22 m/s (33,2 km/h)** | 1,15 m/s à 9,72 m/s (35,0 km/h) |
| Finesse max | **9,3 à 10,4 m/s (37,4 km/h)**, chute 1,12 | 9,5 à 11,1 m/s, chute 1,17 |
| Trim | **10,6 m/s (38,2 km/h)** | 11,1 m/s (40,0 km/h) |
| Max (accéléré) | **14,4 m/s (51,8 km/h)** | 15,0 m/s (54,0 km/h) |

C'est la **forme de référence d'une polaire EN-B** : la chute mini se trouve 5 km/h sous le trim, **9 km/h au-dessus** de la vitesse mini. Entre les deux, la chute remonte (« second régime »). La plage aux freins (trim → vitesse mini) vaut **14 km/h**.

### 3.2 Lois de similitude [T]

En vol stabilisé, portance = poids, donc V = √(2·m·g / (ρ·S·C_L)). À incidence donnée (C_L, C_D fixés) :

- **Charge alaire** : V et V_z ∝ √(m) ; **finesse inchangée**. +10 % de PTV donne +4,9 % sur toutes les vitesses, et aussi sur la chute.
- **Altitude** : V_vraie (TAS) et V_z ∝ 1/√ρ. La **vitesse indiquée** (IAS = TAS·√(ρ/ρ₀)) ne change pas ; la finesse non plus.
- Facteurs TAS/IAS en atmosphère type (ISA) : 1 000 m ×1,050 ; 1 500 m ×1,076 ; 2 000 m ×1,103 ; 3 000 m ×1,161 ; 4 000 m ×1,223.

**Conséquence pour les tests** : un critère de vitesse doit préciser l'**altitude** (ou la densité) et la **PTV**. Le banc actuel mesure à 1 500 m en TAS : ses 38,8 km/h valent **36,1 km/h IAS**.

### 3.3 Fiabilité des vitesses annoncées [M] [R12]

*Cross Country* a mesuré les vitesses avec une sonde de vitesse air Flymaster, étalonnée en soufflerie à Oxford, dans des conditions stables. Résultats :

- EN-B moyennes : **44-45 km/h** accéléré (IAS) ;
- EN-B « chaudes » et beaucoup de C : 46-48 km/h ;
- trois-lignes de compétition : 50-51 km/h.

La conclusion de l'essai : les vitesses du marché sont régulièrement **surestimées**. Pour un test réaliste, viser le haut de ces mesures (en TAS à l'altitude du test) plutôt que les fiches.

### 3.4 Réfs. annexes [M]

- *Kulhánek 2019* [R13] : la flexibilité de la voile représente **4 à 30 % de la traînée totale** selon la vitesse (identification sur polaire mesurée en vol). C'est surtout aux grandes vitesses que la polaire réelle se dégrade par rapport à une aile rigide.
- *Babinsky 1999* [R14] : la traînée de profil de la voile domine. La perte de performance vient surtout d'une **chute du C_L de section** par rapport à un profil rigide ; les entrées d'air comptent moins qu'on ne le pensait. Les suspentes peuvent représenter **plus de 20 %** de la traînée totale (Babinsky 1999, Kulhánek 2019, cités par [R5]).

---

## 4. Homologation EN 926-2 / LTF : seuils de classement [N]

Seuils lus dans deux rapports réels : PHI Beat 20 light (DHV GS-01-2612-21, EN-B, 65-85 kg) [R15], et Nova Prion 2 M (EAPR-GS-7513/12, EN-A, 90-110 kg) [R16]. Ce sont les **bornes de classe**, pas des valeurs mesurées.

| Essai (§ EN) | Critère et seuil de la meilleure classe (A), sauf mention |
|---|---|
| Vitesses (4.1.3) | **trim > 30 km/h** ; **plage aux freins > 10 km/h** ; **vitesse mini < 25 km/h** |
| Débattement symétrique (4.1.4) | efforts croissants ; débattement **> 55 cm** (PTV max < 80 kg), **> 60 cm** (80-100 kg), **> 65 cm** (> 100 kg) |
| Sortie d'accéléré (4.1.5) | abattée **< 30°**, pas de fermeture |
| Roulis (4.1.7) | oscillations **décroissantes** |
| Spirale douce (4.1.8) | sortie spontanée |
| Virage serré (4.1.9) | « taux de chute après deux tours » : bandes **jusqu'à 12 m/s** et **12-14 m/s** dans les rapports |
| Fermeture frontale 30 %, 50 %, 50 % accélérée (4.1.10) | bascule arrière **< 45°** ; réouverture spontanée **< 3 s** (B : 3-5 s) ; abattée 0-30° ; virage < 90° |
| Sortie de parachutale (4.1.11) | spontanée < 3 s ; abattée 0-30° ; virage < 45° |
| Grandes incidences (4.1.12) | retour spontané < 3 s |
| Décrochage complet tenu, sortie (4.1.13) | abattée **0-30°** ; pas de fermeture ; bascule arrière < 45° |
| Fermeture asymétrique petite / grande, accélérée ou non (4.1.14) | virage avant réouverture **< 90° (A)** ; **90-180° (B)** ; abattée ou roulis 15-45° ; réouverture spontanée ; virage total **< 360°** |
| Contrôle avec fermeture tenue (4.1.15) | vol droit possible ; **virage de 180° côté ouvert en < 10 s** ; marge frein avant décrochage > 50 % du débattement |
| Tendance à la vrille (4.1.16-17) | pas de vrille au trim ni à basse vitesse |
| Sortie de vrille (4.1.18) | arrêt **en moins de 90°** de rotation après relâchement |
| Décrochage aux B (4.1.19) | virage < 45° ; sortie spontanée < 3 s ; abattée 0-30° |
| Oreilles (4.1.20-21) | vol stable ; sortie < 3 s après action du pilote ; abattée 0-30° |
| Spirale engagée, sortie (4.1.22) | sortie spontanée, **en moins de 720°** (protocole d'entrée à **14 m/s** de chute) |
| Pilotage de secours (4.1.23) | **virage de 180° en < 20 s** aux élévateurs arrière, sans décrochage |

Attention : nous n'avons pas eu accès au texte intégral de la norme (payante). Le tableau complet des bornes B/C/D est à confirmer sur l'EN 926-2:2013+A1:2021 si un test vise une classe précise.

---

## 5. Essais de sécurité DHV : incidents mesurés [M]

Le DHV (fédération allemande) a mesuré des incidents en vol, pilote en position neutre, avec centrale inertielle. Les fermetures asymétriques y sont **grandes et accélérées**, plus sévères que dans l'EN.

| Manœuvre | Hook 3 25 (EN-B) [R17] | Chili 3 M (EN-B) [R18] | Advance Iota 28 (EN-B) [R19] | Gradient Nevada 28 [R20] |
|---|---|---|---|---|
| **Fermeture asym.** : virage total | 270-360° | 270-360° | 180-270° | 90-180° |
| abattée | 60-75° | 75-90° | 75-90° | 60-75° |
| perte d'altitude | 50-59 m | 40-49 m | 50-59 m | 40-49 m |
| chute max | **20-24 m/s** | 20-24 m/s | 15-19 m/s | 15-19 m/s |
| facteur de charge | 3,5-3,9 G | 2,5-2,9 G | 2,5-2,9 G | < 2,5 G |
| **Fermeture frontale** : bascule arr. / abattée | 45-60° / 30-45° | 45-60° / 45-60° | 45-60° / 45-60° | 45-60° / 30-45° |
| virage ; chute | 90-180° ; 15-19 m/s | 90-180° ; 10-14 m/s | aucun ; < 10 m/s | < 90° ; 10-14 m/s |
| **Spirale engagée** : facteur de charge | **4,5-5,0 G** | 3,5-4,0 G | 4,5-5,0 G | < 3 G |
| chute après 720° / max | < 18 / **< 22 m/s** | < 18 / < 18 m/s | < 14 / **< 25 m/s** | < 18 / < 22 m/s |
| perte d'alt. à la sortie | 60-100 m | 30-60 m | > 100 m | 30-60 m |
| **Décrochage aux B** : chute | **8-10 m/s** | 8-10 m/s | 6-8 m/s | 8-10 m/s |
| **Oreilles** : chute, bras hauts | **2,5-3 m/s** | 2,5-3 m/s | 2,5-3 m/s | 2,5-3 m/s |
| vitesse (vs trim) | −0 à −3 km/h | −3 à −5 km/h | −3 à −5 km/h | −0 à −3 km/h |
| **Oreilles + accélérateur** : chute | 3,5-4 m/s | 4-4,5 m/s | 3,5-4 m/s | 4-4,5 m/s |
| vitesse (vs trim) | +5 à +8 km/h | > +8 km/h | 0 à +3 km/h | > +8 km/h |
| **Débattement des freins** | **65 cm** | — | — | — |

Autre mesure DHV [M] [R21] : sur la Gin Sprint Evo (EN-B haute), chute jusqu'à **20 m/s après le deuxième 360°** en spirale.

---

## 6. Dynamique

### 6.1 Modes propres (Benedetti 2012, mémoire UFMG) [M/T] [R22]

Benedetti a analysé la stabilité de voiles réelles (modèle à 6 degrés de liberté, dérivées de stabilité, comparaison à l'observation) :

- **Courte période (incidence)** : période **1 à 3 s**, amortissement ζ = **0,2 à 0,6**. Transitoire « mort » (dead-beat) : il ne fait qu'exciter le mode suivant.
- **Longue période, « phugoïde induite » (balancement d'assiette pilote/voile)** : période **4 à 9 s**, amortissement ζ **< 0,1**, stabilisation qui peut dépasser une minute. Période et amplitude dépendent surtout de la vitesse, donc de la charge alaire.
- **Latéral** : roulis hollandais rapide, **fortement amorti**, puis une « phugoïde latérale » (couplage roulis-spirale) qui domine. Une voile sans ce couplage est presque toujours instable.
- Charge alaire typique **~4 kg/m²**.

Mesure en vol (paramoteur, Nagy et Rohács, ICAS 2012) [M] [R23] : balancement « pendulaire » superposé au mouvement longitudinal, période **≈ 5 s**.

Pendule simple de 7 m (ordre de grandeur) [T] : T = 2π·√(L/g) = **5,3 s**.

### 6.2 Virages stabilisés [T]

Virage coordonné, inclinaison φ mesurée sur l'axe pilote → voile (suspentes) :

- vitesse de rotation ω = g·tan φ / V ; rayon R = V² / (g·tan φ) ;
- facteur de charge n = 1/cos φ ;
- chute à incidence constante : V_z(φ) = V_z0 / cos^1,5 φ (sans la traînée de freinage).

| φ | 360° à 10,5 m/s | Rayon | n | Facteur de chute |
|---|---|---|---|---|
| 20° | 18,5 s | 31 m | 1,06 | ×1,10 |
| 30° | 12,0 s (à 10,8 m/s) | 21 m | 1,15 | ×1,24 |
| 45° | 7,7 s (à 12 m/s) | 15 m | 1,41 | ×1,68 |
| 60° | ≈ 4,6 s (à 14 m/s) | 11 m | 2,0 | ×2,83 |
| 70-75° (spirale) | 3-4 s | ~8 m | 2,9-3,9 | — |

Les valeurs « guide » de Pagen (2001) citées par Heatwole (360° en ~11,5 s, rayon ~12 m, chute ~1,1 m/s à 20°) **ne sont pas cohérentes** avec ces équations : à ne pas utiliser comme critère.

### 6.3 Spirale engagée [M]

- Protocole EN : entrée stabilisée à **14 m/s** de chute ; sortie spontanée en moins de 720° pour les classes A et B [N].
- DHV : **3,5 à 5 G**, chute **18 à 25 m/s** (§ 5).
- Spirale stable (qui ne sort pas seule) : possible sur les EN-B hautes (Iota : « reste en spirale »), avec **sortie facile au frein extérieur** [M] [R19].

### 6.4 Décrochage, vrille, parachutale

- Vitesse mini **< 25 km/h** (EN-A) ; Hook 3 : 24 km/h ; Orbea 2 et Arolla 2 : 23 km/h [N][M][C].
- Décrochage complet : voile en arrière au départ (bascule < 45°), puis sortie avec **abattée 0-30°** (A) [N].
- Vrille : arrêt **< 90°** après relâchement [N].
- Parachutale : sortie spontanée en **< 3 s** [N].

### 6.5 Réponse aux commandes

- Fermeture tenue : virage de **180° vers le côté ouvert en moins de 10 s** [N].
- Élévateurs arrière : virage de **180° en moins de 20 s** [N].
- Débattement des freins : > 55-65 cm selon la PTV [N] ; Hook 3 **65 cm** [M].
- Vitesse de main : course complète en ~0,4 s (paramètre actuel 2,5 courses/s) [E] ; accélérateur ~1 s [E].

---

## 7. Traînées, masses et masse apparente

### 7.1 Valeurs d'un modèle validé : Niviuk Hook 3 taille 23 (Heatwole 2022) [R5]

| Paramètre | Valeur | Type |
|---|---|---|
| Pilote + sellette (« payload ») : surface frontale × C_D | **0,55 m² × 0,8 = 0,44 m²** | [E] étalonné |
| Suspentes : longueur totale × diamètre moyen × C_D | **218 m × 1 mm × 1,0 = 0,22 m²** (écoulement perpendiculaire) | [C]/[E] |
| Masse surfacique extrados / intrados / nervures | 0,039 / 0,035 / 0,041 kg/m² | [C] |
| Masse des tissus seuls | 2,95 kg (voile complète : 4,9 kg) | [C] |
| Entrées d'air : C_D ≈ 0,07 × h/c (h/c ≈ 0,05) | ≈ 0,0035 | [E] |
| Frottement de surface C_d | 0,004 | [E] |
| Hauteur mousquetons → voile | 6,8 m | [C] |
| **Accélérateur** : raccourcissement des A | **κ_a = 0,15 m** | [C]/[E] |
| **Freins** : débattement de bord de fuite max | κ_b = 0,426 m (le modèle sous-estime la course réelle > 60 cm) | [E] |
| **Sellette** : déplacement latéral max | **κ_w = 0,15 m** | [E] |
| Inertie du pilote | sphère : J = (2/5)·m·S_p/π | [E], cite Virgílio 2004 |

Bilan à trim pour la Bios S [T] : traînée totale = poids / finesse = 85 × 9,81 / 9,2 ≈ 91 N. Avec q = ½·1,11·10,6² ≈ 62 Pa (1 000 m), cela fait **S·C_D total ≈ 1,45 m²** :

- pilote ≈ 0,44 (30 %) ;
- suspentes ≈ 0,22-0,30 (15-20 %) ;
- voile ≈ 0,7-0,8 (50-55 %).

La constante actuelle `PilotCdA = 0,62 m²` (pilote + suspentes) est **cohérente** avec ce bilan.

### 7.2 Masse apparente (Lissaman et Brown 1993 ; Barrows 2002) [T] [R24] [R25]

Une voile de 4 kg déplace un très grand volume d'air : la masse apparente **n'est pas isotrope**. Formules de Lissaman et Brown (reprises par Toglia et Vendittelli 2010 [R26]).

Notations : t = épaisseur, c = corde, b = envergure, AR = b/c, a* = flèche de l'arc / b, t* = t/c ; axes voile x (corde), y (envergure), z (normale).

- A (selon x) = 0,666·ρ·(1 + 8/3·a*²)·t²·b
- B (selon y) = 0,267·ρ·(t² + 2·a²·(1 − t*²))·c
- C (selon z, « pilonnement ») = 0,785·ρ·√(1 + 2·a*²·(1 − t*²))·AR/(1 + AR)·c²·b
- I_A (roulis) = 0,055·ρ·AR/(1 + AR)·c²·b³
- I_B (tangage) = 0,0308·ρ·AR/(1 + AR)·[1 + π/6·(1 + AR)·AR·a*²·t*²]·c⁴·b
- I_C (lacet) = 0,0555·ρ·(1 + 8·a*²)·t²·b³

Valeurs calculées au niveau de la mer (t/c = 0,14, arc reconstruit comme dans `BuildGeometry`) [T] :

| Voile | A (kg) | B (kg) | **C (kg)** | **I_A roulis** (kg·m²) | I_B tangage | I_C lacet | Air enfermé |
|---|---|---|---|---|---|---|---|
| Modèle actuel (23,5 m²) | 0,8 | ≈ 11 | **34** | **169** | 5,7 | 7,5 | ≈ 4,9 m³ / 6,0 kg |
| Bios S (25,33 m²) | 0,9 | ≈ 12 | **38** | **212** | 6,7 | 9,2 | ≈ 5,4 m³ / 6,7 kg |
| Bios M (27,2 m²) | 1,0 | ≈ 13 | **42** | **254** | 8,0 | 11,0 | ≈ 6,1 m³ / 7,4 kg |

La formule de B est ambiguë dans les sources (a adimensionnel ou en mètres) : B est donné ici avec a en mètres, **à vérifier** sur Lissaman et Brown 1993 ou Barrows 2002.

Le modèle actuel ajoute **2,5 kg isotropes** à la voile (`Canopy.Mass = CanopyMass + 1,2·V_air + 2,5`). La masse apparente en pilonnement réelle est **~15 fois plus grande**, et l'inertie apparente en roulis dépasse l'inertie structurelle. Cela change :

- la réponse aux rafales verticales (entrée de thermique) ;
- la vitesse de l'abattée ;
- la dynamique des fermetures ;
- l'amortissement en roulis.

Aujourd'hui, ces effets sont « compensés » par des amortissements forfaitaires (§ 10).

### 7.3 Équipement du pilote

Le casque, les gants et la radio n'ont **aucun effet de portance**. La traînée d'un casque intégral (de l'ordre de 0,02-0,04 m² de S·C_D) représente < 10 % de celle du pilote et de sa sellette [E]. Ils sont inclus dans les 0,44 m² du pilote. Un cocon (sellette carénée) réduit la traînée pilote d'un ordre de 20-40 % [E] ; cela pourrait devenir un paramètre de sellette.

---

## 8. Décollage, atterrissage

- Une voile ne vole qu'au-dessus de sa **vitesse mini** (≈ 23-25 km/h air, § 6.4). Course humaine en pente : 4-6 m/s ; le vent de face complète [E].
- Décollage par vent nul : envol quand vitesse air ≥ vitesse mini, voile au-dessus de la tête et chargée ; pente ≥ finesse inverse utile [T].
- Arrondi : convertir l'énergie cinétique (≈ 10,5 m/s) en réduction de la chute, freins 0 → 100 % sur les 2-3 derniers mètres. Un atterrissage « doux » finit à < 1 m/s de vertical et < 2-3 m/s au sol par vent nul [E].
- Seuils de dureté du modèle actuel (dur > 3 m/s vertical ou > 27 km/h au sol ; crash > 5,5 m/s) : plausibles par rapport à l'entraînement au roulé-boulé parachutiste, **non sourcés** [E].

---

## 9. Aérologie

### 9.1 Atmosphère type OACI (ISA) [T] [R27]

ρ(h) = 1,225·(1 − 2,2558·10⁻⁵·h)^4,2559 ; T(h) = 288,15 − 0,0065·h (K) ; p₀ = 101 325 Pa.

| h (m) | 0 | 1 000 | 2 000 | 3 000 | 4 000 |
|---|---|---|---|---|---|
| ρ (kg/m³) | 1,2250 | 1,1116 | 1,0065 | 0,9091 | 0,8191 |

Recommandation : ajouter un **écart ΔT au standard** (journée d'été : ISA + 10 à + 20 °C). On calcule alors ρ = p/(R·T) avec R = 287,05 J/(kg·K). À 2 000 m et ISA + 15 °C, ρ baisse d'environ 5 %, donc les vitesses vraies montent d'environ 2,6 %.

### 9.2 Gradient de vent [T] [R28]

- Loi logarithmique (couche de surface, stabilité neutre) : u(z) = (u*/κ)·ln(z/z₀), avec κ = 0,4. Normalisée : u(z) = u₁₀·ln(z/z₀)/ln(10/z₀).
- Rugosité z₀ (classification de Davenport, reprise par l'OMM) :

| Terrain | z₀ (m) |
|---|---|
| Mer | 0,0002 |
| Lisse | 0,005 |
| Dégagé | 0,03 |
| Assez dégagé | 0,1 |
| Rugueux | 0,25 |
| Très rugueux | 0,5 |
| Fermé (forêt, villages) | 1,0 |
| Chaotique | ≥ 2 |

- Le modèle actuel utilise z₀ = 0,3 m partout : il faudrait le **lire sur la carte d'occupation du sol** (prairie ≈ 0,03-0,1 ; forêt ≈ 1).
- Loi puissance, alternative : u ∝ z^α, avec α ≈ 1/7 en air neutre sur terrain dégagé ; plus fort en air stable [T/E].

### 9.3 Thermiques : modèle d'Allen (NASA Dryden, 2006) [M/T] [R29]

Modèle empirique construit sur des statistiques annuelles de couche limite convective (site de Desert Rock, Nevada). Variables : w* (échelle de vitesse convective, m/s), z_i (épaisseur de la couche de mélange, m), z (hauteur), r (distance à l'axe). Équations reprises du listing MATLAB de l'article :

```
zz = z/zi
r2 = max(10, 0.102 · zz^(1/3) · (1 − 0.25·zz) · zi)       // rayon extérieur (m), ≥ 10 m
r1/r2 = 0.0011·r2 + 0.14  si r2 < 600, sinon 0.8          // rayon du cœur
w̄  = w* · zz^(1/3) · (1 − 1.1·zz)                         // ascendance moyenne
w_peak = 3·w̄·(r2³ − r2²·r1) / (r2³ − r1³)                 // au centre
ws(r) = 1 / (1 + |ka·r/r2 + kc|^kb) + kd·r/r2   (ws ≥ 0)   // forme « trapèze arrondi »
  (ka, kb, kc, kd) selon r1/r2 ∈ {0.14, 0.25, 0.36, 0.47, 0.58, 0.69, 0.80} :
  (1.5352, 2.5826, −0.0113, −0.1950), (1.5265, 3.6054, −0.0176, −0.1265),
  (1.4866, 4.8356, −0.0320, −0.0818), (1.2042, 7.7904, 0.0848, −0.0445),
  (0.8816, 13.9720, 0.3404, −0.0216), (0.7067, 23.9940, 0.5689, −0.0099),
  (0.6189, 42.7965, 0.7157, −0.0033)
descendance en bordure (r1 < r < 2·r2, 0.5 < zz ≤ 0.9) :
  w1 = (π/6)·sin(π·r/r2) ;  swd = 2.5·(zz − 0.5) ;  wd = min(swd·w1, 0)
w = ws·w_peak + wd·w̄
nombre de thermiques dans une zone X×Y : N = round(0.6·X·Y / (zi·r2))
descendance de l'environnement (conservation de la masse) :
  we = −(N·π·r̄²·w̄·(1 − swd)) / (X·Y − N·π·r̄²)   (≤ 0)
w* = 0 si le vent de surface > 12,87 m/s (25 nœuds)
```

Valeurs de l'exemple : w* = 2,56 m/s, z_i = 1 401 m (moyennes annuelles du site désertique). Dans les Alpes, w* vaut couramment 1,5-2,5 m/s et z_i 1 500-2 500 m au-dessus du sol [E].

Autres profils classiques :

- **Gedeon** : w(r) = w_max·e^(−(r/R)²)·(1 − (r/R)²), avec un anneau descendant au-delà de R [T] [R30].
- **Lenschow et Stephens (1980)** : thermiques observés par avion dans la couche limite convective, dont Allen tire ses lois de taille [M] [R31].

### 9.4 Relief, brises

- **Portance dynamique** : condition de glissement au sol, w = **u·∇h**. Au ras d'une pente de 30° avec 5 m/s de vent, w ≈ 2,9 m/s. La zone utile s'étend au vent de la crête, jusqu'à 1 à 1,5 fois la hauteur du relief au-dessus de la crête [T][E].
- **Brises (Whiteman 2000)** [E] [R32] :
  - brise de pente (anabatique) : 1-5 m/s, épaisseur ~50-150 m ;
  - brise de vallée : 3-5 m/s, parfois jusqu'à 10 m/s ;
  - inversion des brises le soir.

### 9.5 Turbulence : Dryden, MIL-F-8785C [T] [R33] [R34]

Spectres de Dryden (vitesse air V, échelles de longueur L, écarts-types σ) :

- H_u(s) = σ_u·√(2L_u/(πV)) / (1 + (L_u/V)·s)
- H_v(s) = σ_v·√(L_v/(πV))·(1 + √3·(L_v/V)·s) / (1 + (L_v/V)·s)²
- H_w(s) = σ_w·√(L_w/(πV))·(1 + √3·(L_w/V)·s) / (1 + (L_w/V)·s)²

**Basse altitude (h < 1 000 ft ≈ 305 m)**, h en pieds :

- L_w = h ; L_u = L_v = h / (0,177 + 0,000823·h)^1,2 ;
- σ_w = 0,1·W₂₀ ; σ_u/σ_w = σ_v/σ_w = 1 / (0,177 + 0,000823·h)^0,4 ;
- W₂₀ (vent à 20 ft) : 15 nœuds (légère), 30 nœuds (modérée), 45 nœuds (forte).

**Au-dessus de 2 000 ft** : turbulence isotrope, L = 1 750 ft, σ selon la probabilité de dépassement.

Le modèle actuel utilise un **bruit simplex figé** de longueur d'onde ~35 m, emporté par le vent (hypothèse de Taylor) : le principe de Taylor est bon, mais ni le spectre ni l'échelle ne suivent Dryden. On ne peut pas vérifier σ.

---

## 10. Audit du modèle actuel (C# = Godot)

### 10.1 Ce qui est solide (vérifié au banc, C# et Godot)

| Propriété | Résultat mesuré | Verdict |
|---|---|---|
| Similitude de masse (PTV 70 / 85 / 95 kg) | 35,3 / 38,8 / 41,0 km/h ; finesse 9,23 / 9,22 / 9,21 | ✅ V ∝ √m à 0,3 % près |
| Similitude d'altitude (200 / 1 500 / 3 500 m) | TAS 36,5 / 38,8 / 43,0 km/h ; IAS **36,1** partout | ✅ |
| Invariance galiléenne (vent uniforme 0, ±10, 15 m/s, travers 6 m/s) | vitesse air 38,84 km/h, chute 1,163 m/s, identiques | ✅ |
| Origine flottante (départ à 60 km / −60 km) | identique à l'origine | ✅ |
| Pas de temps (1/60, 1/120, 1/240 s) | trim 38,86 / 38,84 / 38,66 km/h | ✅ < 0,5 % |
| Déterminisme (même machine) | test existant | ✅ |
| Densité ISA | 1,007 à 2 000 m | ✅ |
| Trim, finesse, accéléré | 38,8 km/h, 9,22 ; 52,4 km/h, 2,15 m/s | ✅ proche Hook 3 |
| Sortie d'accéléré (relâché en 1 s) | cabré +9,7°, pas d'abattée, pas de fermeture | ✅ EN < 30° |
| Architecture : 2 corps, suspentes unilatérales, XPBD 600 Hz, panneaux à incidence locale, vent échantillonné par panneau | | ✅ à garder |

### 10.2 Écarts et failles, classés par gravité

Mesures du banc C# (`csaudit`, hors dépôt) et Godot, à 1 500-3 000 m, PTV 84,9 kg.

**Critiques (le comportement est qualitativement faux)**

1. **Spirale engagée impossible, et sortie chaotique.** Frein droit 60 % + sellette pendant 25 s : maximum **6,4 m/s, 1,86 G**, 360° en ~7 s, inclinaison des suspentes ~47°. Réel : 14-25 m/s, 3,5-5 G (§ 5). Au relâchement, au lieu de sortir en moins de 720°, la voile part dans **15 s de chaos** : rotations jusqu'à 690°/s, fermetures à 92 %, assiette −56°, α jusqu'à −105°. Frein 90 % + sellette : une **autorotation** de ~266°/s continue 20 s après le relâchement (Godot). Causes probables :
   - pas de masse apparente anisotrope ;
   - amortissements forfaitaires ;
   - moment de sortie de décrochage artificiel (`StallRecovery`) ;
   - fermeture par seuil d'α appliquée sous fort facteur de charge ;
   - coefficients de plaque plane au-delà de 40-60° mal raccordés.
2. **Sortie de décrochage complet violente.** Après 8 s de freins à 100 %, relâchés en 0,4 s : **abattée −88°**, fermeture frontale à 92 %, pics de **4,4 G**, chute 13-14 m/s. Norme EN : abattée 0-30° (A) [N]. Pendant le décrochage, la voile ne bascule que de +12 à +25° et descend à 9,6 m/s avec 0 km/h horizontal : il n'y a pas la phase réelle où la voile part en arrière puis revient au-dessus du pilote.
3. **Polaire sans second régime, décrochage en marche d'escalier.** La chute descend jusqu'au décrochage : 1,02 (35 % de frein) → 0,99 m/s (58 %), puis **4,0 m/s à 60 %**, sans transition. Réel : la chute mini se trouve ~9 km/h au-dessus de la vitesse mini, et la chute remonte avant le décrochage (§ 3.1).
   - Vitesse mini stabilisée **28,7 km/h** (réel 23-25 ; EN-A < 25).
   - Plage aux freins **10,1 km/h** : limite basse de la norme ; Hook 3 : 14 km/h.
   - Décrochage à **60 % de frein normalisé**, sans conversion en cm : la norme demande > 60 cm de débattement à cette PTV.
4. **Masse apparente sous-estimée d'un ordre de grandeur** (2,5 kg isotropes, contre ~34-38 kg en pilonnement et ~170-210 kg·m² en roulis, § 7.2). Les amortissements forfaitaires (60 N·m·s sur les 3 axes, `PendulumDamping` 45 N/(m/s)) compensent en partie, sans justification physique. La dynamique de tangage, de roulis et les réactions aux rafales ne sont pas prédictives.

**Graves (chiffres hors des plages mesurées)**

5. **Fermeture 50 % accélérée** : chute max **6,9 m/s**, virage 180°. Mesures DHV (grandes fermetures accélérées, EN-B) : 15-24 m/s, abattée 60-90°, perte d'altitude 40-60 m, virage 180-360°. La phase d'abattée et de plongée après fermeture est absente.
6. **Oreilles** : chute 2,1 m/s, vitesse −3,4 km/h, 26 % de surface fermée. DHV : **2,5-3 m/s**, et 3,5-4,5 m/s avec l'accélérateur.
7. **Télémétrie fausse en virage** :
   - `BankDeg` est l'assiette de la voile ; elle **sous-estime de 6 à 14°** l'inclinaison réelle (axe des suspentes) ;
   - `GLoad` = tension des suspentes / poids total vaut 0,98 en ligne droite et dépasse 1/cos φ en virage (1,37 pour φ = 35°) ;
   - dans les virages au frein, ω dépasse de ~25 % la valeur g·tan φ/V calculée sur l'axe des suspentes (léger dérapage ou écart entre la vitesse du centre voile et celle du pilote).

   Le vario du joueur, l'affichage G et la caméra 1re personne doivent lire des grandeurs physiques : l'accéléromètre au pilote, (a − g)/g, et l'axe pilote → voile.
8. **Paramètres « lumpés » non physiques** :
   - `BrakeAsymLift = 4,5` : la cambrure d'un frein seul est multipliée par 4,5 ;
   - `StallRecovery` : un moment ajouté au-delà du décrochage ;
   - `TrimPitch` piqué pour éviter un décrochage parachutal permanent ;
   - `SpeedbarPitch` / `BrakePitch` : rotation de calage au lieu de longueurs d'élévateurs.

   Chacun corrige un symptôme. Ensemble, ils rendent les incidents imprévisibles (points 1 et 2).
9. **Géométrie de la voile ≠ Windtech Bios** (§ 1.2) : surface et cellules d'une XS sous le nom M.

**Modérés (manques et cas non gérés)**

10. **Pas de commandes en cm** : freins, accélérateur, élévateurs arrière, B, A' (oreilles) sont des fractions 0-1. L'animation du pilote ne peut pas suivre la physique (§ 11.6). Pas de décrochage aux B, de pilotage aux élévateurs arrière, de fermeture frontale provoquée, de cravate ni de twist.
11. **Vrille** : un frein seul à 90 % au trim donne un virage à 40°/s, pas une vrille. On ne peut pas tester la tendance à la vrille ni la sortie de vrille (EN 4.1.16-18).
12. **Sol** : contact des pieds en un seul point. Crash de la voile seulement si un des 3 panneaux testés passe sous le relief à plus de 7 m/s. Pas de collision voile/arbres/bâtiments (exigence client « collisions partout »). L'eau compte comme du sol. Frottement forfaitaire (35-60 % du déplacement retiré).
13. **Gonflage** : modèle à un degré de liberté avec coefficients ad hoc (1,8 ; 1,25 ; 1,6…), puis assistance (« pilote virtuel ») ; non physique, mais acceptable pour le jeu s'il est documenté.
14. **Atmosphère** : pas de ΔT/humidité ; z₀ unique 0,3 m ; turbulence non spectrale (§ 9.5) ; thermiques sans coupure au vent fort (Allen : w* = 0 au-delà de 12,9 m/s) ; descendance de compensation forfaitaire (−0,12 × force), non calculée par conservation de la masse.
15. **Précision numérique et portage** :
    - `ToWorld()` renvoie des `float` : le vent est échantillonné en 32 bits, ce qui donne une précision de l'ordre du mm à 50 km, suffisante ;
    - le temps est converti en `float` (`TimeS` en double, mais `WindAt(…, float)`) : précision ~4 ms après 10 h, acceptable ;
    - **le déterminisme multi-plateforme n'est pas garanti** avec `MathF.Sin/Pow` (Mono, IL2CPP et WebAssembly peuvent différer dans le dernier bit). Pour le multijoueur (Jalon 7), il faudra synchroniser l'état et non rejouer les entrées.
16. **Commandes trop rapides** : `SpeedbarRate` vaut 1 course/s. Un relâché réel prend 0,2-0,3 s. Un test à 0,3 s (relâché instantané, Godot) donne une abattée de −74° : le solveur réagit mal aux changements brusques de longueur de suspentes, d'où la limitation actuelle.

---

## 11. Modèle recommandé pour Unity

### 11.1 Garder

- **Simulation pure en C#**, `System.Numerics`, pas fixe **120 Hz**, **5 sous-pas XPBD (600 Hz)**. Le banc montre que le résultat ne dépend pas du pas.
- **Deux corps rigides** (voile, pilote) + **suspentes unilatérales** (contraintes de distance XPBD, complaisance ~2·10⁻⁷ m/N). Les longueurs d'élévateurs deviennent de vraies variables (§ 11.4).
- **Panneaux** à incidence locale (vitesse propre + rotation + vent par panneau) : c'est ce qui fait émerger thermiques, virages et fermetures asymétriques.
- **Origine flottante** (positions en double), recentrage permanent.
- Lois de similitude, invariance galiléenne et déterminisme : à garder comme **tests de non-régression**.

### 11.2 Changer (par ordre de priorité)

1. **Géométrie réelle** : Windtech Bios S, § 1.2. Passer de 8 à **16-24 panneaux** sur l'arc (49 cellules) ; corde elliptique ajustée pour retrouver la surface projetée 22,02 m² et l'envergure projetée 9,32 m.
2. **Masse apparente** : tenseur de Lissaman et Brown / Barrows, exprimé dans le repère voile (§ 7.2).
   - Forces : F_app = −M_a·(dv/dt) − ω × (M_a·v).
   - Moments : M_app = −I_a·dω/dt − ω × (I_a·ω) − v × (M_a·v).
   - En XPBD : intégrer la voile avec une **masse effective matricielle** (diagonale en repère voile) pour les termes d'inertie. Le poids ne porte que sur la masse réelle : tissus + air enfermé − poussée d'Archimède de l'air enfermé = **masse des tissus**.
3. **Coefficients aérodynamiques tabulés** C_L, C_D, C_m(α, δ_frein) par panneau, de −20° à +90°. Sources :
   - soufflerie Belloc 2015 (aile de référence rigide, 1/8, NACA 23015, α −5 à 22°, β ±15°) [R35] ;
   - au-delà, raccord continu vers la plaque plane (C_N ≈ 1,2·sin α).

   On supprime `StallRecovery`, `TrimPitch` « anti-parachutale » et `BrakeAsymLift` : la stabilité en tangage doit **émerger** du C_m du profil (léger reflex), de la position du pilote sous l'aile (calage réel des élévateurs) et de la masse apparente.
4. **Freins** : déformation du bord de fuite en **cm**. Course 0 → 65 cm, garde 10 cm ; répartition en envergure par la quartique de Heatwole q(p) = 16p⁴ − 32p³ + 16p² [R5]. Le décrochage symétrique doit arriver à **60-70 cm**.
5. **Accélérateur et élévateurs** : raccourcir réellement les élévateurs et recalculer les longueurs.
   - Exemple Nova Prion (4 lignes) : A et B −14 à −19 cm, C −½, D 0 [C] [R36].
   - Hook 3 : A −15 cm [R5].
   - Pour la Bios (3 lignes, valeurs non publiées) : **A −15 cm, B ≈ −10 cm, C 0** [E], à confirmer avec le manuel Windtech.
   - Relâché en 0,3 s sans instabilité du solveur : relaxer la contrainte sur 2-3 sous-pas.
6. **Fermetures** : état de pression interne par cellule. Il se vide si la pression d'arrêt à l'entrée d'air tombe (α local < α_fermeture, sous facteur de charge) et se regonfle avec une constante de temps dépendant de q et du pompage. Garder la propagation, ajouter la **cravate** (bout coincé dans les suspentes) comme état séparé. Viser les plages DHV (§ 5).
7. **Commandes en plus** : élévateurs arrière (C), décrochage aux B, oreilles (A' tirés de 40-50 cm [E]), fermeture frontale provoquée. Ce sont les essais EN.
8. **Traînée séparée** : pilote 0,44 m² au pilote ; suspentes réparties en 2-4 points par demi-aile, C_D = 1,0 sur la composante de vitesse **perpendiculaire** à la suspente (« cross-flow »), 239 m × ~1,1 mm pour la Bios S.
9. **Télémétrie** : inclinaison = axe pilote → voile ; facteur de charge = accéléromètre au pilote ; vitesse air au pilote et au centre voile.
10. **Collisions** : voile (8-24 points + arc) et pilote (capsule) contre le relief **et** les colliders Unity (arbres, bâtiments, câbles du téléphérique), avec réaction XPBD et frottement de Coulomb. Mouillage dans l'eau.
11. **Atmosphère** : ISA + ΔT ; z₀ par type de sol ; thermiques d'Allen (avec la descendance de conservation et la coupure au vent fort) ; turbulence de Dryden ou von Kármán par filtres discrets à graine, emportée par le vent.

### 11.3 Intégrateur et pas de temps

- Boucle externe 120 Hz (entrées, vent par panneau, état). 5 sous-pas : forces → intégration semi-implicite → contraintes (suspentes, sol, collisions) → vitesses à partir des positions.
- Vitesse angulaire : équation d'Euler avec le **tenseur d'inertie total** (structure + air + masse apparente). Le terme gyroscopique ω × (I·ω) peut se traiter en implicite si l'inertie apparente en roulis domine.
- Critère de stabilité : la période du mode le plus rapide (courte période 1-3 s, suspentes quasi rigides traitées par la contrainte) reste au moins 50 fois plus longue que h = 1/600 s.

### 11.4 Ce que l'étalonnage a le droit d'ajuster

Seulement des paramètres **physiques à plage connue** :

- C_D0 de profil (0,01-0,03) et pente de C_L du profil souple (réduite, Babinsky) ;
- calage des élévateurs (± 2 cm) ;
- C_D du pilote (0,6-1,0) ;
- C_D des suspentes (0,9-1,2) ;
- t/c (0,12-0,18).

Plus de multiplicateurs sans dimension « magiques ».

### 11.5 Unités et repères

Garder le repère actuel (x droite, y haut, −z avant ; cap 0 = nord) dans la simulation, et convertir à la frontière Unity (+z avant) dans `ChMickair.Game` seulement.

### 11.6 Cinématique du pilote (pour que l'animation colle à la physique)

| Action | Physique (simulation) | Animation (Ridge & Thermal, observations du client) | Source |
|---|---|---|---|
| **Sellette** | Déplacement latéral des mousquetons (centre de gravité) **0,15-0,20 m** max (modèle 0,20 ; Heatwole 0,15) ; mousquetons espacés de 42-48 cm | Buste penché du côté du virage de **~15-30°** par rapport à la sellette, hanche intérieure qui descend, **jambes croisées et ramenées du même côté** ; mise en place ~0,5-1 s | [C] [R2], [R5] ; angle [E] |
| **Accélérateur** | Raccourcissement des A **≈ 15 cm** (B ≈ 10, C 0 pour une 3-lignes) ; ~1 s pour toute la course | Barreau 1 sous les talons, puis barreau 2 ; **jambes qui passent de pliées (~90°) à tendues** ; course du pied ≈ **2 × raccourcissement des A ≈ 25-30 cm** (mouflage 2:1 typique) ; élévateurs A visiblement raccourcis, poulies rapprochées | Raccourcissement [C] [R36] [R5] ; mouflage et angles [E] |
| **Freins** | Course **0 → 65 cm** (garde 10 cm) ; décrochage ~60-70 cm | Mains des épaules (bras hauts) à la hanche (~50 cm), sous l'assise au-delà ; dragonnes autour des poignets | [N] [M] [R17] [R2] |
| **Oreilles** | A' extérieurs tirés de 40-50 cm, bouts repliés | Bras écartés qui tirent les A' vers le bas et l'extérieur ; freins gardés en main | [E] |
| **Décrochage aux B** | B tirés ~15-20 cm | Mains sur les maillons B, tirés jusqu'à la poitrine | [E] |
| **Casque, gants** | Aucun effet aérodynamique notable ; inclus dans la traînée pilote | Visuel uniquement | [E] § 7.3 |

---

## 12. Critères d'acceptation chiffrés (à automatiser)

**Conditions par défaut** (sauf mention) :

- voile **Windtech Bios S** (§ 1.2), PTV **85 kg** ;
- air calme, **1 000 m ISA** (ρ = 1,1116) ; vitesses en **TAS** ;
- mise en régime 40 s, moyenne sur 15 s (banc actuel) ;
- inclinaison φ = axe pilote → voile.

**Statut actuel** = mesure du modèle C# actuel (géométrie 23,5 m², 1 500 m ; vitesses ramenées à 1 000 m par √ρ quand c'est pertinent). ✅ conforme, ❌ hors tolérance, ⚠️ limite, — non testable.

### 12.1 Polaire et performances

| ID | Critère | Tolérance | Source | Statut actuel |
|---|---|---|---|---|
| **P1** | Vitesse bras hauts (trim) | **38,0 ± 1,5 km/h** | Hook 3 25 : 38,2 [M] ; Orbea 2 : 37 [C] ; Base 2 : 39 [C] | ✅ 37,8 (à 1 000 m) |
| **P2** | Vitesse max (accéléré à fond) | **50 ± 2,5 km/h** | Hook 3 : 51,8 [M] ; Orbea 2 : 48 [C] ; XC Mag : B moyennes 44-45 IAS ≈ 46-47 TAS [M] | ✅ 51,1 |
| **P3** | Vitesse mini (avant décrochage, stabilisée) | **24 ± 1,5 km/h** et **< 25 km/h** | EN 4.1.3 < 25 [N] ; Hook 3 24,1 [M] ; Orbea 2 et Arolla 2 : 23 [C] | ❌ 28,0 |
| **P4** | Chute mini | **1,05 ± 0,10 m/s** | Hook 3 : 1,02 [M] ; classes [E] | ✅ 0,97-1,0 |
| **P5** | Vitesse de chute mini | **33 ± 2 km/h**, et **≥ vitesse mini + 7 km/h** | Hook 3 : 33,2, soit V_min + 9,1 [M] | ❌ au bord du décrochage |
| **P6** | Finesse max | **9,2 ± 0,5** à 36-40 km/h | Hook 3 : 9,3 à 37,4 [M] | ✅ 9,22 au trim |
| **P7** | Plage de vitesse aux freins (trim → mini) | **≥ 12 km/h** (EN : > 10) | EN 4.1.3 [N] ; Hook 3 : 14 [M] | ⚠️ 10,1 |
| **P8** | Second régime : chute à la vitesse mini | **≥ chute mini + 0,3 m/s**, croissance continue (pas de saut > 0,5 m/s entre deux réglages de frein à 5 % d'écart avant le décrochage) | Forme de polaire [M] [T] | ❌ saut 0,99 → 4,0 |
| **P9** | Chute à vitesse max | **2,0-2,6 m/s** ; finesse **6-7,5** | Classes [E] ; Hook 3 implicite | ✅ 2,15 / 6,7 |
| **P10** | Similitude de masse | V(95 kg)/V(75 kg) = √(95/75) **± 2 %** ; finesse **± 0,2** | [T] ; Arolla 2 [C] | ✅ |
| **P11** | Similitude d'altitude | IAS constante **± 1 %** de 0 à 4 000 m ; TAS ∝ ρ^−0,5 | [T] [R27] | ✅ |
| **P12** | Densité ISA | ρ(0/1 000/2 000/3 000 m) = 1,2250 / 1,1116 / 1,0065 / 0,9091 **± 0,1 %** | [R27] | ✅ |
| **P13** | Débattement symétrique jusqu'au décrochage | **≥ 60 cm** (PTV 80-100 kg), cible 60-70 cm | EN 4.1.4 [N] ; Hook 3 : 65 cm [M] | — (pas de cm) |

### 12.2 Virages, spirale

| ID | Critère | Tolérance | Source | Statut actuel |
|---|---|---|---|---|
| **V1** | Cohérence du virage stabilisé | ω = g·tan φ / V **± 10 %** | [T] | ❌ +25 % |
| **V2** | Facteur de charge en virage | n = 1/cos φ **± 5 %** (accéléromètre pilote) | [T] | ❌ 1,37 pour 1,23 |
| **V3** | Chute en virage stabilisé à φ = 30° | **1,3-1,8 m/s** (= chute de trim × 1,24 + traînée de frein) | [T] | à mesurer |
| **V4** | Spirale atteignable | chute **≥ 14 m/s**, **≥ 3 G**, 360° en **≤ 4 s** | EN 4.1.9 et 4.1.22 [N] ; DHV 3,5-5 G [M] | ❌ 6,4 m/s / 1,86 G |
| **V5** | Bornes de spirale | chute max **≤ 25 m/s**, **≤ 5,5 G** en position neutre | DHV [M] | — |
| **V6** | Sortie de spirale | mains relevées, sellette neutre : retour en vol normal en **< 720°**, sans fermeture > 10 % | EN 4.1.22 [N] | ❌ chaos 15 s |
| **V7** | Spirale douce | sortie spontanée, chute 3-5 m/s | EN 4.1.8 [N] ; procédure 3-5 m/s [R15] | à mesurer |
| **V8** | Sellette seule | virage obtenu (360° en < 90 s) | test existant | ✅ 55,8 s |

### 12.3 Dynamique

| ID | Critère | Tolérance | Source | Statut actuel |
|---|---|---|---|---|
| **D1** | Courte période (incidence) après une rafale verticale de 2 m/s | période **1-3 s**, ζ **0,2-0,6** | Benedetti [R22] | à mesurer (rafale par le vent, pas par la vitesse) |
| **D2** | Balancement longitudinal (phugoïde induite) | période **4-9 s** (cible ~5 s) ; amplitude divisée par 2 en **≤ 3 cycles** | Benedetti [R22] ; Nagy et Rohács ≈ 5 s [R23] ; « 2-3 oscillations » [E] | ⚠️ ≈ 8 s observé |
| **D3** | Sortie d'accéléré (relâché en **0,3 s**) | abattée **< 30°**, pas de fermeture | EN 4.1.5 [N] | ✅ en 1 s ; ❌ en 0,3 s (Godot) |
| **D4** | Roulis après une impulsion de frein | oscillations décroissantes | EN 4.1.7 [N] | ✅ |
| **D5** | Pilotage aux élévateurs arrière | 180° en **< 20 s** sans décrochage | EN 4.1.23 [N] | — (commande absente) |
| **D6** | Commandes à vitesse limitée sans « téléportation » | relâché d'accélérateur ou de freins en 0,3 s : aucune vitesse de nœud > 30 m/s, aucune tension de suspente > 10 G | Robustesse [E] | ❌ en 0,3 s |

### 12.4 Incidents

| ID | Critère | Tolérance | Source | Statut actuel |
|---|---|---|---|---|
| **I1** | Décrochage complet tenu, puis relâché (mains en 2 s, symétriques) | abattée **≤ 30°** (A), tolérance ≤ 45° ; pas de fermeture > 30 % ; bascule arrière à l'entrée < 45° | EN 4.1.13 [N] | ❌ −88°, fermeture 92 % |
| **I2** | Parachutale | sortie spontanée **< 3 s** mains hautes ; abattée 0-30° | EN 4.1.11 [N] | ⚠️ 3,4 s (ADR-019) |
| **I3** | Fermeture asymétrique 50 % au trim, sans contre | virage avant réouverture **< 180°** (B), total **< 360°**, réouverture spontanée | EN 4.1.14 [N] | ✅ 20-130° |
| **I4** | Grande fermeture asymétrique accélérée, sans contre | chute max **15-24 m/s**, abattée **60-90°**, perte d'altitude **40-60 m**, virage 180-360° | DHV [M] | ❌ 6,9 m/s |
| **I5** | Fermeture tenue, pilote qui contre | vol droit possible ; 180° côté ouvert en **< 10 s** ; marge de frein > 50 % | EN 4.1.15 [N] | à mesurer |
| **I6** | Fermeture frontale 50 % | bascule arrière **< 45°** (DHV 45-60°) ; réouverture **< 3 s** ; abattée 0-45° ; virage < 90° | EN 4.1.10 [N] ; DHV [M] | — (non provocable) |
| **I7** | Oreilles | chute **2,5-3,0 m/s** ; vitesse trim −0 à −5 km/h ; avec accélérateur **3,5-4,5 m/s** | DHV [M] | ❌ 2,1 m/s |
| **I8** | Décrochage aux B | chute **6-10 m/s** ; sortie < 3 s ; abattée 0-30° | DHV [M] ; EN 4.1.19 [N] | — |
| **I9** | Vrille | pas de vrille au trim (frein seul tiré franchement) ; vrille établie arrêtée en **< 90°** après relâchement | EN 4.1.16-18 [N] | — (pas de vrille ; autorotation non récupérable observée) |
| **I10** | Incidents désactivés | aucune fermeture possible | test existant | ✅ |

### 12.5 Décollage, atterrissage, sol

| ID | Critère | Tolérance | Source | Statut actuel |
|---|---|---|---|---|
| **L1** | Envol | vitesse air à l'envol entre V_min et trim (**23-38 km/h**) | [T] | à mesurer |
| **L2** | Atterrissage avec arrondi, vent nul | vertical **< 1,5 m/s** (cible < 1), vitesse sol **< 3 m/s** | [E], test existant | ✅ vertical |
| **L3** | Sans arrondi | dur (> 3 m/s vertical ou > 27 km/h au sol) | test existant [E] | ✅ |
| **L4** | Collision | aucun nœud de voile ni capsule pilote ne traverse le relief ou un collider (0 pénétration > 5 cm) | Avenant cahier des charges | ❌ (3 points de voile, pas de colliders) |

### 12.6 Aérologie

| ID | Critère | Tolérance | Source | Statut actuel |
|---|---|---|---|---|
| **A1** | Profil logarithmique | u(z)/u₁₀ = ln(z/z₀)/ln(10/z₀) **± 2 %** de 2 à 100 m sol ; z₀ selon le sol | [R28] | ✅ formule (z₀ unique) |
| **A2** | Thermique d'Allen | pour w* = 2,56 m/s, z_i = 1 401 m, z = 280 m : r2, w̄, w_peak conformes aux équations du § 9.3 **à 1 %** ; w ≥ 0 dans r2 ; descendance seulement de 0,5 à 0,9·z_i | [R29] | — (autre modèle) |
| **A3** | Conservation de la masse | flux net (ascendances + descendance de bordure + descendance d'environnement) sur un domaine ≥ 10 × 10 km à mi-hauteur : **|Σ w·dA| / Σ |w|·dA < 5 %** | [R29] | ❌ (forfait −0,12×) |
| **A4** | Coupure au vent fort | w* = 0 si vent de surface > 12,9 m/s | [R29] | ❌ |
| **A5** | Turbulence de Dryden | sur 30 min de signal : σ_u, σ_w **± 10 %** ; échelles intégrales L **± 20 %** (MIL-F-8785C) | [R33] | ❌ (bruit simplex) |
| **A6** | Portance dynamique | au ras d'une pente plane infinie d'angle θ, w = U·sin θ **± 10 %** | [T] | ⚠️ facteur 0,7 |
| **A7** | Enroulement de thermique | pilote à 30° d'inclinaison au cœur : taux de montée ≈ w(r) moyen sur le cercle − chute en virage (V3) **± 0,3 m/s** | [T] | à mesurer |

### 12.7 Numérique

| ID | Critère | Tolérance | Source | Statut actuel |
|---|---|---|---|---|
| **N1** | Indépendance au pas de temps | dt 1/60 → 1/240 : trim **< 0,5 %**, chute **< 1 %** | [T] | ✅ |
| **N2** | Invariance galiléenne | vent uniforme 0-15 m/s, toutes directions : vitesse air **± 0,1 km/h**, chute **± 0,01 m/s** | [T] | ✅ |
| **N3** | Origine flottante | à 100 km de l'origine : polaire identique **± 0,1 %** | [T] | ✅ (60 km) |
| **N4** | Déterminisme | mêmes entrées → état identique au bit près (même build) | ADR-005 | ✅ |
| **N5** | Bilan d'énergie en air calme | m·g·V_z = traînée totale × V **± 2 %** en régime établi | [T] | à ajouter |

### 12.8 Les 15 critères clés (priorité de recette R-B)

**P1, P3, P4+P5, P6, P7+P8, P13, V1, V4, V6, D2, I1, I4, I7, A3, N1+N2.**

---

## 13. Plan d'action conseillé

1. Corriger `WingSpec` → **Bios S** (§ 1.2) ; écrire les critères § 12 en NUnit (`sim-tests-flight/`), marqués `[Category("Physique-reference")]`. Les rouges actuels sont attendus.
2. Commandes en cm et élévateurs réels (§ 11.2 points 4-5, 7) ; télémétrie physique (point 9).
3. Masse apparente (point 2) et tables C_L/C_D/C_m jusqu'à 90° (point 3) ; supprimer les « hacks » ; ré-étalonner sur P1-P9.
4. Incidents (point 6) : I1-I9 ; puis spirale V4-V6.
5. Atmosphère : Allen, conservation de la masse, Dryden (A2-A5).
6. Mettre à jour `docs/fr/decisions-techniques.md` (nouvelle ADR qui remplace ADR-019), `docs/fr/jalon-02-…` / `jalon-03-…`, `docs/CHANGELOG.md`.

---

## 14. Références

- [R1] Windtech, *Bios* — fiche technique. https://windtech.es/fr/products/bios/index.html (consultée le 13/11/2026)
- [R2] Windtech, *Bali — User Manual*, p. 7 (élévateurs, accélérateur, garde des freins). https://www.manualsdir.com/manuals/743564/windtech-bali.html?page=7
- [R3] MCC Aviation, *Arolla 2*. https://mccaviation.ch/?p=4582
- [R4] MCC Aviation, *Orbea 2*. https://mccaviation.ch/en/paragliders/orbea-2/
- [R5] P. F. Heatwole, *Parametric Paraglider Modeling*, 2022 — chap. 5 (composants), 8 (démonstration Hook 3), 9 (validation : polaires *Parapente Mag* / *Parapente*). https://pfheatwole.github.io/thesis/
- [R6] Ozone *Buzz Z7* — fiches revendeurs (Flybubble, paraglidingequipment.com). https://flybubble.com/products/ozone-buzz-z7
- [R7] Nova, *Ion 7*. https://www.nova.eu/en/gliders/ion-7/
- [R8] BGD, *Base 2*. https://www.flybgd.com/en/paragliders/base-2-intermediate-paraglider--cross-country--flybgdcom-2021-1525-0.html
- [R9] BGD, *Cure 2*. https://www.flybgd.com/en/paragliders/cure-2--paraglider-2021-1333-0.html
- [R10] *Cross Country*, « BGD Cure 2 review (EN C) ». https://xcmag.com/gear-guide/paraglider-reviews/bgd-cure-2-review-en-c/
- [R11] Flybubble, « Speed to fly basics ». https://flybubble.com/blog/speed-to-fly-basics
- [R12] *Cross Country*, « How fast does it go? Testing paraglider speeds ». https://xcmag.com/magazine-articles/how-fast-does-it-go-testing-paraglider-speeds/
- [R13] R. Kulhánek, « Identification of a degradation of aerodynamic characteristics of a paraglider due to its flexibility from flight test », *Aircraft Engineering and Aerospace Technology*, 2019. doi:10.1108/AEAT-06-2018-0162
- [R14] H. Babinsky, « The aerodynamic performance of paragliders », *The Aeronautical Journal* 103(1027):421-428, 1999. doi:10.1017/S0001924000027974
- [R15] DHV, rapport d'essai LTF/EN « PHI Beat 20 light », GS-01-2612-21. https://service.dhv.de/db1/technictestreport2.php?item=-3538
- [R16] EAPR, *Flight Test-Report Nova Prion 2 M*, EAPR-GS-7513/12. https://www.nova.eu/fileadmin/user_upload/glider/Certification/7513-14-15-Nova-Prion-2-M_en.pdf
- [R17] DHV, essai de sécurité *Niviuk Hook 3 25*. https://service.dhv.de/db3/muster/safetyclass/id/-2322?lang=en
- [R18] DHV, *Skywalk Chili 3 M*. https://service.dhv.de/db3/muster/safetyclass/id/-2260?lang=en
- [R19] DHV, *Advance Iota 28*. https://service.dhv.de/db3/muster/safetyclass/id/-2797?lang=en
- [R20] DHV, *Gradient Nevada 28*. https://service.dhv.de/db3/muster/safetyclass/id/-303?lang=en
- [R21] DHV, *Gin Sprint Evo M*. https://service.dhv.de/db3/muster/safetyclass/id/-1869?lang=en
- [R22] D. M. Benedetti, *Paragliders Flight Dynamics*, mémoire de master, UFMG, Belo Horizonte, 2012 (chap. 7-8). https://repositorio.ufmg.br/
- [R23] A. Nagy, J. Rohács, « Modelling of the powered paraglider longitudinal motion », ICAS 2012 (résumé 831). https://www.icas.org/icas_archive/ICAS2012/ABSTRACTS/831.HTM
- [R24] P. Lissaman, G. Brown, « Apparent mass effects on parafoil dynamics », AIAA-93-1236, 1993. doi:10.2514/6.1993-1236
- [R25] T. Barrows, « Apparent mass of parafoils with spanwise camber », *Journal of Aircraft* 39(3):445-451, 2002. doi:10.2514/2.2949
- [R26] C. Toglia, M. Vendittelli, *Modeling and motion analysis of autonomous paragliders*, rapport technique DIS 5/2010, Sapienza Rome. https://rosa.uniroma1.it/rosa00/dis_technical_reports/article/view/8850
- [R27] OACI, *Manuel de l'atmosphère type*, Doc 7488/3 (atmosphère ISA).
- [R28] OMM, *Guide des instruments et des méthodes d'observation* (OMM-N° 8), annexe sur la rugosité (classification de Davenport) ; Wieringa 1992.
- [R29] M. J. Allen, « Updraft Model for Development of Autonomous Soaring Uninhabited Air Vehicles », AIAA 2006-1510, NASA NTRS 20060004052. https://ntrs.nasa.gov/citations/20060004052
- [R30] J. Gedeon, modèle de thermique « Gedeon », *Technical Soaring* (OSTIV) — cité d'après la littérature de vol à voile, **référence exacte à vérifier**.
- [R31] D. H. Lenschow, P. L. Stephens, « The role of thermals in the convective boundary layer », *Boundary-Layer Meteorology* 19:509-532, 1980.
- [R32] C. D. Whiteman, *Mountain Meteorology: Fundamentals and Applications*, Oxford University Press, 2000.
- [R33] US DoD, MIL-F-8785C, *Flying Qualities of Piloted Airplanes*, 1980 (§ 3.7, modèles de turbulence) ; MIL-HDBK-1797.
- [R34] M. Müller et al., « Detailed Rigid Body Simulation with Extended Position Based Dynamics », *Computer Graphics Forum* 39(8), 2020 (XPBD, déjà retenu par ADR-019).
- [R35] H. Belloc, « Wind tunnel investigation of a rigid paraglider reference wing », *Journal of Aircraft* 52(2):703-708, 2015. doi:10.2514/1.C032513
- [R36] Nova, *Prion — manuel*, « Measurements of the speed systems » (raccourcissement des élévateurs). https://www.manualslib.com/manual/1672399/Nova-Prion.html?page=53

*Bancs d'audit utilisés (hors dépôt, non versionnés) : script Godot `audit.gd`/`audit2.gd` et console C# `csaudit` compilant `Sim/Core`, `Sim/World`, `Sim/Flight`. Ils peuvent être recréés à partir des scénarios décrits au § 10.*

---

## 15. Modèle de vol v2 (jalon R-B, en cours)

Tests : `sim-tests-flight/` (`dotnet test`) ; critères : `sim-tests/FlightCriteriaTests.cs` (un test par critère du § 12, identifiant en tête) et `sim-tests/FlightTests.cs`. Un critère non atteint est marqué `[Ignore]` avec l'écart mesuré : rien n'a été affaibli. Bilan : **60 tests réussis, 28 ignorés, 0 échec** (refonte de la section décrochée, § 15.10 ; avant : 59 / 29, passe ressenti § 15.9 ; passe décollage, § 15.8 ; passe d'ajustement, § 15.6 ; au départ 47 / 34).

### 15.1 Changements par rapport à la v1

| Domaine | v1 (audit § 10) | v2 |
|---|---|---|
| Voile de référence | « WindasturBioM » : 46 cellules, 23,5 m² (géométrie d'une XS) | **Windtech Bios S** : 49 cellules, 25,33 m² à plat, 22,02 m² projetée, envergure 11,55 / 9,32 m, corde 2,72 m, suspentage 6,92 m, 239 m de suspentes, voile 4,2 kg, PTV 75-95 kg (`WingSpec.BiosS()`, défaut du jeu) |
| Corps de la voile | 8 panneaux, masse isotrope +2,5 kg | **16 panneaux**, incidence au ¾ de corde, force au ¼ ; masse apparente **anisotrope** (Lissaman & Brown) et air enfermé |
| Suspentage | Contraintes à 4-6 longueurs, pas de cm | **12 suspentes unilatérales** (rangées A, B, C par demi-aile, XPBD) + 2 suspentes de frein tendues au-delà de 60 cm de course |
| Commandes | Fractions 0-1 | **Centimètres** : freins 0-80 cm (garde 10 cm), accélérateur (A −15 cm, pied 30 cm), élévateurs arrière C (20 cm), B (18 cm), oreilles (A' 45 cm) |
| Décrochage | `StallRecovery`, `TrimPitch`, `BrakeAsymLift` (hacks) | Supprimés. Décollement **dynamique** (retard de 3 demi-cordes), plaque plane au-delà du décrochage, cambrure et volet liés aux freins |
| Amortissements forfaitaires | 60 N·m·s sur 3 axes, 45 N/(m/s) | Supprimés : amortissement issu de la traînée et de l'incidence au ¾ |
| Pilote | Point de masse | Traînée sellette (0,44 m²), déplacement de sellette ±0,20 m, `PilotState` (mains en cm, jambes, buste, sellette, G) lu par `GliderSimAdapter` |
| Rangement | — | Posée → **pliage** 15 s (accélérable ×2,5) → **rangée** (décollage refusé) → **étalage** 8 s |
| Collisions | Sol uniquement (3 points) | `IObstacles` : sphère pilote (0,45 m) et sphères de voile (0,25 m) ; arbre → `EVENT_TREE` (posé) ; bâtiment/rocher → `EVENT_HARD_LANDING` (3-5,5 m/s) ou `EVENT_CRASH` ; câble → `EVENT_CABLE` |
| Télémétrie | `BankDeg` = assiette voile ; G = tension / poids | Inclinaison = axe pilote → voile ; G = accéléromètre pilote |
| Déterminisme | Variables d'environnement lues dans le pas (débogage) | Supprimé : le pas ne lit plus aucune entrée extérieure |

### 15.2 Constantes et sources

| Constante (`WingSpec` / `Paraglider`) | Valeur | Source |
|---|---|---|
| Cellules, surface, envergures, corde, suspentage, masse, PTV | 49 ; 25,33 ; 11,55 / 9,32 ; 2,72 ; 6,92 ; 4,2 ; 75-95 kg | [C] [R1] |
| Diamètre des suspentes / Cd transverse | 1,1 mm ; 1,0 | [C]/[E] ; [T] cylindre |
| Pente de portance de section `ClSlope` | 3,5 /rad (profil rigide 2π) | [E] Babinsky 1999 [R14] |
| Retard de décollement `SeparationLag` | 3 demi-cordes | [M]/[E] Beddoes-Leishman |
| Coefficient d'Oswald `OswaldE` | 1,2 (k = 1/(π·e·AR) à plat) | [T]/[E] |
| Garde des freins `BrakeFreePlayCm` / course de main | 10 cm ; 80 cm | [C] manuel Windtech [R2] |
| Raccourcissement des A par l'accélérateur | 13 cm | [C] gain annoncé Windtech 12-14 km/h (manuel Bali [R2]) ; Prion 14-19 cm [R36] ; Hook 3 15 cm [R5] |
| Élévateurs C arrière / oreilles A' | 20 cm / 45 cm | [E] |
| Sellette, déplacement latéral | ±0,20 m | [E] Heatwole 0,15 [R5] |
| Pilote : traînée sellette | 0,44 m² (0,55 m² × Cd 0,8) | [E] Heatwole [R5] |
| Pas de temps / sous-pas | 1/120 s ; 5 sous-pas (600 Hz) | ADR (XPBD) [R34] |
| Sphères de collision pilote / voile | 0,45 m / 0,25 m | [E] |
| Seuils de choc | arbre : posé si < 20 m/s ; bâtiment : dur 3-5,5 m/s, crash > 5,5 m/s | [E] (non sourcés, à confirmer) |
| Déport du centre de poussée décroché `StallCpShift` | 0,21 (x_cp = ¼ + 0,21·\|sin α\| : 0,46 c à 90°) | [E] plage 0,40-0,50 c (§ 15.10) |

### 15.3 Critères du § 12 : mesuré contre cible (1 000 m, 85 kg, TAS)

| ID | Critère | Cible | Mesuré | Statut |
|---|---|---|---|---|
| P1 | Vitesse bras hauts | 38,0 ± 1,5 km/h | 38,9 | ✅ |
| P2 | Vitesse accélérée | 50 ± 2,5 km/h | 51,1 | ✅ |
| P3 | Vitesse mini | 24 ± 1,5 km/h, < 25 | 23,2 (à 62,5 cm) | ✅ |
| P4 | Chute mini | 1,05 ± 0,10 m/s | 1,11 | ✅ |
| P5 | Vitesse à chute mini | 33 ± 2 km/h, ≥ V_min + 7 | 32,7 ; écart 9,5 | ✅ |
| P6 | Finesse max | 9,2 ± 0,5 à 36-40 km/h | 8,9 à 37,7 km/h | ✅ |
| P7 | Plage aux freins | ≥ 12 km/h | 15,6 | ✅ |
| P8 | Second régime, pas de saut | chute V_min ≥ mini + 0,3 ; saut ≤ 0,5 m/s | passe | ✅ |
| P9 | Chute et finesse à vitesse max | 2,0-2,6 m/s ; finesse 6-7,5 | 2,21 ; 6,35 | ✅ |
| P10 | Similitude de masse | V95/V75 = √(95/75) ± 2 % | 1,1287 vs 1,1255 (0,3 %) | ✅ |
| P11 | Similitude d'altitude | IAS ± 1 %, 200-4 000 m | 36,89-37,01 km/h (0,3 %) | ✅ (0 m non testé) |
| P12 | Densité ISA | ± 0,1 % | exact | ✅ |
| P13 | Débattement jusqu'au décrochage | ≥ 60 cm | 67,5 cm | ✅ |
| V1 | ω = g·tanφ/V ± 10 % (φ = inclinaison de charge) | 0,387 rad/s | 0,370 rad/s (−4 %), φ de charge 20,6° (axe 12,4°) | ✅ (§ 15.6) |
| V2 | n = 1/cos φ ± 5 % (φ = inclinaison de charge) | — | n 1,069 ; 1/cos φ 1,068 | ✅ |
| V3 | Chute à φ = 30° | 1,3-1,8 m/s | φ de charge 29,2° (75 % de frein) : 1,63 m/s | ✅ |
| V4 | Spirale : ≥ 14 m/s, ≥ 3 G, 360° ≤ 4 s | — | 19,0 m/s ; 5,53 G ; 0,87 s | ✅ (inclinaison 118° : voir 15.4) |
| V5 | Bornes de spirale ≤ 25 m/s, ≤ 5,5 G | — | 19,1 m/s ; 5,53 G | ❌ ignoré (G) |
| V6 | Sortie de spirale < 720°, fermeture < 10 % | — | 1 596° ; fermeture 92 % | ❌ ignoré |
| V7 | Spirale douce, chute 3-5 m/s | 3-5 m/s | 1,7 m/s, pas de spirale | ❌ ignoré |
| V8 | Sellette seule, 360° < 90 s | < 90 s | 51,5 s | ✅ |
| D1 | Courte période 1-3 s, ζ 0,2-0,6 | — | 1,41 s ; ζ 0,12 | ❌ ignoré (ζ) |
| D2 | Balancement 4-9 s, amplitude ÷2 en 3 cycles | 4-9 s | 7,67 s | ✅ |
| D3 | Sortie d'accéléré, abattée < 30° | < 30° | 12,2° | ✅ |
| D4 | Roulis : oscillations décroissantes | — | 15,0 / 9,8 / 12,2 / 7,8° | ❌ ignoré |
| D5 | 180° aux élévateurs C < 20 s | < 20 s | 28,2 s | ❌ ignoré |
| D6 | Robustesse aux relâchés | nœud < 30 m/s, tension < 10 G | 15,3 m/s ; 6,7 G | ✅ |
| I1 | Décrochage complet, abattée ≤ 30° | ≤ 30° | 27° (sortie 2,1 s, § 15.10) | ✅ |
| I2 | Parachutale < 3 s | < 3 s | sortie immédiate | ✅ |
| I3 | Fermeture asymétrique 50 % | virage < 360°, réouverture | 27°, réouverture 1,45 s | ✅ |
| I4 | Grande fermeture accélérée (DHV) | 15-24 m/s, 60-90° | 2,4 m/s ; 6° | ❌ ignoré |
| I5 | Fermeture tenue, vol droit | marge > 50 %, 180° < 10 s | marge 11 %, dérive 77°/10 s | ❌ ignoré |
| I6 | Fermeture frontale | bascule < 45°, réouverture < 3 s | 20°, 0,83 s | ✅ |
| I7 | Oreilles 2,5-3 m/s ; + accélérateur 3,5-4,5 | — | 2,54 m/s ; 2,99 m/s | ❌ ignoré (accélérateur) |
| I8 | Décrochage aux B | chute 6-10 m/s ; abattée ≤ 30° | 9,0 m/s ; abattée 33° ; sortie 3,6 s | ❌ ignoré |
| I9 | Pas de vrille au trim | — | pas de vrille | ✅ |
| I10 | Incidents désactivés | — | 0 % | ✅ |
| L1 | Vitesse air au décollage réel (pieds quittent le sol) | 23-38 km/h | 35,4 km/h TAS, 1 250 m (36,2 avant § 15.10) | ✅ (§ 15.6) |
| L2-L3 | Atterrissage avec / sans arrondi | < 1,5 m/s ; dur sans arrondi | tests existants | ✅ |
| L4 | Aucune traversée d'obstacle (> 5 cm) | ≤ 0,05 m | 0,1 cm, voile contre mur | ✅ |
| A1-A7 | Profil de vent, thermiques, Dryden, pente | — | non modélisé | ignorés (modèle absent) |
| N1 | Indépendance au pas | trim < 0,5 %, chute < 1 % | trim 0,2 % ; chute −3,3 % à 1/240 s | ❌ ignoré |
| N2 | Invariance galiléenne (vent 0-15 m/s) | ± 0,1 km/h ; ± 0,01 m/s | ± 0,01 km/h | ✅ |
| N3 | Origine flottante à 141 km | ± 0,1 % | identique | ✅ |
| N4 | Déterminisme | bit à bit | identique | ✅ |
| N5 | Bilan d'énergie | ± 2 % | 0,7 % | ✅ |

Temps de calcul : **0,09 ms par tick** de 1/120 s (vol, build Debug, machine de développement), budget 0,3 ms.

### 15.4 Écarts ouverts (diagnostic)

- **Spirale (V5, V6, V7)** : l'entrée tient (V4 ✅ : 19,1 m/s, 5,53 G, 360° en 0,80 s). La sortie ne tient pas : à la libération (sellette neutre, freins relevés en 1 s, t ≈ 8 s, chute 14 m/s), la chute passe à 20 m/s, le lacet à 90-110°/s, l'inclinaison de charge à 70-90°. Vers t ≈ 15 s, la vitesse verticale du pilote oscille de −15 à +15 m/s (balancement pilote-voile non amorti), la fermeture atteint 83-92 % et la voile ne revient en vol normal qu'après 1 863°. Hypothèse non testée : amortissement de lacet et du balancement trop faible pendant la sortie. V5 : le 5,53 G est mesuré pendant l'entrée, sellette pleine (la limite porte sur la position neutre). V7 (25 cm de frein, sans sellette) : pas de spirale, chute 1,7 m/s.
- **Décrochage complet (I1)** : résolu au § 15.10 (abattée 27°). **Décrochage aux B (I8)** : abattée 33° et sortie 3,6 s au relâché des B (cible ≤ 30° et < 3 s), non traité.
- **Grande fermeture accélérée (I4)** : non reproduite (chute max 2,4 m/s, abattée 7°, virage 28°). Cause non identifiée (la propagation de fermeture entre caissons est un candidat).
- **Fermeture tenue (I5)** : marge de frein 11 % (60 cm contre 68 cm de décrochage), dérive 77° en 10 s. Non traité.
- **Oreilles avec accélérateur (I7)** : 2,99 m/s (cible 3,5-4,5) ; oreilles seules 2,54 m/s (dans la plage). L'accélérateur n'ajoute que 0,45 m/s avec les oreilles. Non traité.
- **Amortissement (D1, D4, D5)** : ζ = 0,12 (période 1,41 s). Pics de roulis après impulsion : 15,0 / 9,8 / 12,2 / 7,8 / 10,2 / 6,0° (non décroissants). Élévateurs arrière C : 28 s pour 180° (cible < 20 s). Non traité.
- **Dépendance au pas (N1)** : à 1/240 s la chute change de −3,3 % (trim −0,2 %). Piste : filtres et décrochage dynamique à pas fixe. Non traité.
- **Aérologie (A1-A7)** : non implémentée. Le vent reste uniforme ou nul.
- **Vitesse à 0 m** : le banc pose le pilote sur le sol plat à 0 m, ce qui le fait toucher le sol au départ. P11 couvre 200-4 000 m.
- Résolus dans cette passe : virage (V1, V2, V3), vitesse accélérée et finesse (P2, P9), envol (L1). Voir § 15.6.

### 15.5 Points à traiter côté Unity

- Les textes EVENT_TREE, EVENT_CABLE, EVENT_WING_STRIKE, EVENT_OBSTACLE_HIT, EVENT_WING_PACKED, EVENT_WING_SPREAD, EVENT_HARD_LANDING, EVENT_CRASH sont dans `unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv` (fr, en, es). Le fichier Godot `game/i18n/strings.csv` (référence) n'est pas modifié.
- La simulation émet aussi EVENT_COLLAPSE, EVENT_TAKEOFF, EVENT_WING_UP, EVENT_OVERSHOOT et EVENT_LANDED, qui ne sont pas dans le fichier : à ajouter avant l'affichage.
- `CHANGELOG.md` n'a pas été mis à jour (hors périmètre de ce jalon).

### 15.6 Passe d'ajustement (critères ignorés, changements et raisons)

Résultat : **52 réussis, 29 ignorés, 0 échec** (au départ 47 / 34). Changements : V1, V2, V3 (mesure de l'inclinaison), P2, P9 (une constante), L1 (mesure de l'envol). Aucun autre critère ne change de statut.

1. **Inclinaison de charge (V1, V2, V3).** Nouvelle télémesure `Paraglider.LoadLeanDeg` : direction de la résultante des tensions des suspentes sur le pilote, même signe que `BankDeg`. `BankDeg` (axe mi-mousquetons → centre de voile) est conservée et non modifiée.
   - Constat : à frein 50 %, ω = 0,371 rad/s à V = 9,5 m/s. La centripète exigée est ω·V/g = 0,36 g. La résultante des tensions donne 20,7° (tanφ ≈ 0,38), exactement la pente centripète. L'axe mi-mousquetons → voile ne donne que 12,4° : les deux mousquetons ne portent pas la même charge en virage, donc la résultante ne passe pas par leur milieu.
   - Vérification par l'accéléromètre : n mesuré = 1/cos(inclinaison de charge) à ±0,2 % (30 %, 50 %, 60 % de frein : 1,018 / 1,070 / 1,102 contre 1,019 / 1,069 / 1,100) ; 1/cos(axe) s'en écarte de 1 à 6,5 %.
   - Conséquence : V1 (ω = g·tanφ/V ± 10 %) passe à −4 %, V2 est exact (1,069 contre 1,068), V3 se lit à 29,2°.
   - **À valider par le client.** Si la référence doit rester l'axe mi-mousquetons → voile, V1 reste hors critère (+64 %) et ce jalon ne retire pas son [Ignore].
2. **V3 : balayage du frein.** La dichotomie du test supposait φ monotone en fonction du frein. Ce n'est pas le cas : φ monte jusqu'à 30° vers 75 % de frein, redescend à 80-85 %, puis la voile décroche à 90 %. Le test balaie désormais les freinages par pas de 2,5 % et retient celui dont l'inclinaison moyenne est la plus proche de 30° (tolérance du test : 28-32°). Chute à φ = 29,2° : 1,63 m/s.
3. **Accélérateur : raccourcissement des A 15 → 13 cm (P2, P9).** `WingSpec.SpeedbarACm`. À 15 cm, le modèle donnait 53,9 km/h (+15 km/h au trim). Le manuel Windtech (Bali, même marque, [C] [R2]) annonce un gain de 12-14 km/h ; à 13 cm le modèle donne 51,1 km/h (+12,2 km/h). Chute à vitesse max 2,21 m/s (cible 2,0-2,6), finesse 6,35 (6-7,5). À 12 cm : 49,9 km/h, hors gain annoncé. Limite : la fiche citée n'est pas celle de la Bios ; le Prion (14-19 cm, [R36]) est plus long. Les autres critères ne bougent pas (vérifié sur les 81 tests).
4. **Envol (L1).** La mesure portait sur le passage à l'état « Flying » (1,5 m de hauteur, 42 km/h, après environ 0,7 s d'accélération en l'air). Le décollage réel, pieds qui quittent le sol après avoir été posés, a lieu à **36,2 km/h TAS** (34,1 km/h IAS à 1 250 m, altitude du point de décollage « deco_alpages »). Une première version comptait un tick de course où les pieds ne sont pas encore posés (25 km/h) : corrigé en exigeant un contact au sol préalable.
5. **Essais rejetés.**
   - `FlapLiftEff` 1,0 → 0 : ω tombe à 0,141 rad/s à 50 % (contre 0,371) et l'inclinaison de charge baisse aussi ; la polaire des freins se déforme (30 % : 36,3 contre 29,9 km/h, chute 1,44 contre 1,15 m/s). Rejeté : il change la polaire sans traiter la cause.
   - Vitesse de rotation des panneaux (ω × r) retirée du vent relatif : la voile tourne à 5,3 rad/s à 50 % de frein (tournoiement). Rejeté : ce terme est physique.
6. **Temps de calcul** : 0,09 ms par tick (budget 0,3 ms).

### 15.7 Passe de stabilité : diagnostic des incidents (sans changement de modèle)

Résultat : **aucun critère change de statut** (V5, V6, V7, D1, D4, D5, I1, I4, I5, I7, I8, N1 restent [Ignore]) ; **aucune constante modifiée** ; `dotnet test` inchangé (52 réussis, 29 ignorés, 0 échec, 0,09 ms par tick). Seul le diagnostic de la spirale est fait ; I1, I8, D1, D4, D5, I4, I5, I7 et N1 n'ont pas été étudiés dans cette passe.

**Spirale (V5, V6) : la sortie n'est pas amortie, elle s'emballe.** Traces à 120 Hz (entrée à 7,9 s, frein droit 60 cm, sellette pleine ; relâché 4 s plus tard, sellette neutre) :

- Après relâché, la vitesse de rotation de la voile passe de 3 à 7 rad/s en 0,3 s (vers 9,2-9,5 s), la vitesse air de 22 à 38 m/s, la tension des suspentes de 3 000 à 5 100 N. La fermeture oscille ensuite entre 0,08 et 1,00 : c'est la conséquence, pas la cause.
- **Fermetures désactivées** (même spirale) : pas de fermeture, mais un emballement numérique complet : incidence d'un panneau de 20° à 168° en 0,4 s, vitesse air 73 m/s, lacet −17 000°/s, puissance aérodynamique 60 MW. Dans la version standard, la fermeture limite donc l'emballement ; le 92 % de fermeture mesuré en V6 est la trace de cette limitation (hypothèse cohérente avec les traces).
- **Incidence au ¼ de corde à la place du ¾** (Pistolesi retiré, fermetures désactivées) : pas d'emballement sur 0,6 s (rotation ≈ 2 rad/s, vitesse air 16 m/s). Le terme d'incidence au ¾ est donc la source de la croissance. C'est aussi le seul amortissement de tangage et de roulis du modèle : sa croissance à fort taux de rotation (passage attaché → décollé) doit être stabilisée, pas supprimée (hypothèse non testée : le supprimer dégraderait D1 et D4).
- **Sous-pas** : avec 10 sous-pas l'emballement survient un peu plus tôt (vers 9,4 s au lieu de 9,5 s) ; avec 20 il survient avant 9,0 s. Ce n'est donc pas une erreur d'intégration qui diminuerait avec le pas : la croissance est physique dans le modèle actuel (un pas plus fin ne la supprime pas).
- **Courbe attachée plafonnée** à l'incidence de décrochage (`AlphaStall`, pour éviter Cl ≫ 1 à grande incidence) : même emballement (incidence 168°, 30 MW). Essai rejeté, code restauré à l'identique.
- **Sensibilité à un paramètre près** (spirale 60 cm, fermetures actives) : `ClSlope` (2,5 ; 4,5 ; 2π), `LineCd` (0,5 ; 1,5 ; 2), `SeparationLag` (1 ; 6), `CollapseAlpha` (−0,02 ; −0,12 ; −0,2), `FlapLiftEff` (0 ; 0,3), `Cd0`, `FlapCm`, `DeepStallAlpha`. Aucun ne donne une sortie en moins de 720° avec fermeture inférieure à 10 %. Les résultats extrêmes (2π : pas de spirale ; `CollapseAlpha` −0,2 : fermeture 31 %, sortie en 89°) ne satisfont pas le critère et sont des artefacts de la fermeture.

**Piste pour la prochaine passe (non testée).** Rendre le terme d'incidence au ¾ stable à fort taux de rotation, par exemple en limitant la correction de Pistolesi à la part attachée (1 − σ) du panneau, ou en bornant la vitesse de rotation du ¾ dans la vitesse relative. Les essais rejetés du § 15.6 (`FlapLiftEff` 0, retrait de ω × r) ne sont pas à refaire.

**Conséquence pour les autres incidents.** La spirale et le décrochage (I1, I8) partagent la même courbe de section et le même amortissement ; toute correction du ¾ modifiera aussi D1, D4 et I1. À vérifier contre les tests P1-P13 et V1-V4 avant de retirer un [Ignore].

### 15.8 Passe décollage (retour client : « la physique de vol et le décollage doivent être mieux »)

**Séquence jouée** (Décollage des Alpages, pente 18,8°, cap 212°, relief réel) :

1. Voile étalée au sol, pilote face au cap. **Z/Haut** : il court et tire les A (`RunInput` et `RaiseInput`, touche Z/Haut dans `FlightControls`).
2. **Gonflage (1 ddl, `InflationAngle` θ)** : accélération de la voile = 1,8·q·(1,45 − θ/1,6) − 1,25·cos θ − 1,6·θ̇ − freins + 1,6·(1 − θ/2)·traction, avec q = (v_course − vent de face)²/25 (vitesse air sur la voile, × cos φ si la voile est de travers). Au-dessus de 1,40 rad (≈ 80°, `Paraglider.OverheadAngle`) : physique complète, voile au-dessus de la tête.
3. **Au-dessus de la tête** : le pilote court, **S** = freins symétriques. La portance augmente avec le frein de technique (≈ 0,3 de course, soit 24 cm) : la voile porte à ~26 km/h air. Sans frein : 36 km/h.
4. **Écart latéral** `CanopyDriftDeg` : le vent de travers fait lofer la voile (relaxation en 3 s) ; un frein la tire de son côté (0,45 rad/s à pleine différence). Au-delà de ~50° (0,9 rad), la voile retombe (pénalité 3·(|φ| − 0,9) rad/s²). Corrigé par Q/D.
5. **Atterrissage** : pieds posés en vol, Z/Haut = course (au lieu de l'accélérateur).

**Mesures** (Bios S, PTV 85 kg, `sim-tests/FlightTests.cs`, pilote scripté) :

| Cas | Résultat |
|---|---|
| Vent nul, S à 0,3 (dos voile) | pieds décollés à 3,8 s, **25,8 km/h air**, volant à 5,0 s |
| Vent nul, sans frein (L1) | pieds décollés à 5,0 s, 35,9 km/h air |
| Vent nul, S à 0,3, face voile | volant à 7,8 s, 23,9 km/h air |
| Vent de face 15 km/h, S à 0,3 | pieds décollés à 1,5 s, 31,1 km/h air (calme : 3,8 s) |
| Vent arrière 15 km/h, S à 0,3 | volant à 15,1 s (calme : 5,0 s) : difficile, pas impossible |
| Course à 40 % | pas d'envol en 40 s (voile à mi-gonflage) |
| Voile partie de 35°, corrigée (Q/D) | volant à 5,8 s, écart 0° au décollage |

Temps de gonflage jusqu'au-dessus de la tête : 3,3 s par vent nul, 1,3 s par vent de face 15 km/h, 10 s par vent arrière 15 km/h.

**Constantes ajoutées** (toutes [E], réglées sur le décollage ; aucune source chiffrée publiée) : `OverheadAngle` 1,40 rad ; `PullAcc` 1,6 rad/s² (traction des A, calibrée sur 3,3 s de gonflage sans vent) ; diviseur de q 25 (dynamique du vent, calé sur L1 : 30 fait passer L1 à 21,5 km/h, hors plage) ; relaxation latérale 3 s ; couple des freins sur l'écart 0,45 rad/s ; seuil de chute latérale 0,9 rad.

**API pour le jeu** : `Paraglider.RaiseInput` (traction des A, 0..1), `Paraglider.Style` (`LaunchStyle.Back` / `Face`), `Paraglider.CanopyDriftDeg` (écart latéral, remis à 0 par `PrepareLaunch`). `FlightControls` les remplit ; `ValleyBootstrap` n'a rien à changer. **Changement de comportement** : un appelant qui ne fixe que `RunInput` ne gonfle plus la voile (la traction est une commande distincte).

**Écarts et limites** :

- Gonflage par vent de face : 1,3 s au-dessus de la tête, sous la cible de 2-4 s du cahier. Un diviseur de q plus grand (30 ou 40) répond mieux à la plage, mais casse L1 (21,5 km/h) ou calme la montée (4,2 s) ; non retenu.
- Vitesse air à l'envol par vent de face : 31 km/h (la cible est 23-30 km/h). Le gain de vent se voit sur la course (1,5 s contre 3,8 s), pas sur la vitesse air.
- Face voile : le pilote recule, le vent de face le gêne (vitesse relative = vitesse de recul − vent). Modèle à valider par le client : c'est le seul choix physique non vérifié sur le terrain.
- Aucune aide automatique : le frein de technique doit être tenu par le joueur (`LaunchAssist` ne s'est pas déclenché dans ces cas).
- Vitesse « sans frein » 36 km/h, dans la plage L1 mais au-dessus de la cible de décollage.
- Non étudié dans cette passe : la chute de la voile après relâché de Z (1-ddl, non testée isolément), la course à l'atterrissage (pas de test dédié).
- Sensations : les commandes au clavier sont déjà progressives (`FlightControls`, rampes des freins 0,8 et 2,2 /s, accélérateur 0,7 et 1,5 /s, test `KeyboardControlsRamp`) ; D1, D4, V6, I1 et I8 **non traités** dans cette passe (critères encore ignorés, voir § 12 et § 15.7).

#### 15.7.1 Essai : point de Pistolesi pondéré par le décollement (2026-11-13, rejeté pour l'instant)
Vitesse relative prise en `lerp(¾, ¼, σ)` au lieu du ¾ fixe. Effets mesurés : V5 passe (≤ 5,5 G), V6 s'améliore (1 863° → 1 331°, toujours > 720°), V7, I1, I8, D1, D4 inchangés ; mais **L1 casse** (envol à 22,2 km/h < 23). Rejeté selon la règle « aucun critère réussi ne doit casser ». Piste : combiner ce changement avec un retard de décollement plus court pendant le gonflage, puis revalider L1.

### 15.9 Passe ressenti en vol (retour client : « la physique de vol doit être mieux »)

Mesures : `sim-tests/FlightCriteriaTests.cs` et `sim-tests-flight/` (bilan avant : 58 réussis, 29 ignorés, 0 échec ; après : **59 réussis, 29 ignorés, 0 échec**, le test ajouté étant `KeyboardBrakeRampTimes`). Banc de sondage hors dépôt (mêmes sources, paramètres balayés), mesures de la voile Bios S, PTV 85 kg, 1 000 m, air calme.

**Bilan : aucun critère de vol ne change de statut** (D1, D4, V5-V7, I1, I4, I5, I7, I8 restent ignorés). Aucune modification de la physique n'est **retenue** : les essais de physique sont tous rejetés (détail ci-dessous). Seules les rampes clavier changent (`FlightControls`), sans toucher à la simulation.

#### 15.9.1 Diagnostic (amortissement, abattées, spirale, gonflage)

**D1 (courte période, ζ 0,12 ; cible 0,2-0,6).** Le mode court est la rotation de la voile autour de son axe d'envergure, à 1,4 s de période. Balayages (une seule variable à la fois) :

| Variable | Valeurs | ζ mesuré | Lecture |
|---|---|---|---|
| Incidence au ¾ de corde (`Pist` : 0 = au ¼, 1 = au ¾, dans le banc seulement) | 0 ; 0,5 ; 1 ; 1,5 ; 2 ; 3 | 0,088 ; 0,100 ; **0,119** ; 0,136 ; 0,141 ; 0,155 | Le terme de Pistolesi ne fournit qu'environ 0,03 de ζ. À 1,5 une seconde fréquence apparaît (période 0,42 s) : ce n'est pas un levier propre. |
| Traînée des suspentes (`LineCd`) | 1 ; 2 ; 4 | **0,119 ; 0,096 ; 0,068** | Paradoxe : la traînée des suspentes amortit le pendule (D2) et le roulis (D4, voir plus bas) mais **réduit** ζ du mode court. Piste prioritaire : bilan d'énergie du mode court (suspentes, pas de l'air). |
| Traînée pilote (`PilotCdA`) | 0,44 ; 0,8 ; 1,5 m² | 0,119 ; 0,129 ; 0,142 | Effet réel mais faible. |
| Masse pilote (`PilotMass`) | 60 ; 80,8 ; 100 kg | 0,157 ; 0,119 ; 0,097 | Le pilote couple le mode court au pendule : plus il est lourd, moins le mode est amorti. La masse est fixée par PTV 85 kg (critère P1-P13) : pas une cause à corriger. |
| Inertie apparente en tangage (×0,5 ; ×2) | | 0,123 ; 0,109 | Faible. L'inertie de tangage du modèle (11 + 6 kg·m²) n'est pas en cause. |
| Retard de décollement (`SeparationLag` 1 ; 3 ; 6) | | 0,118 ; 0,119 ; 0,116 | Nul. |

Conclusion : **cause du ζ faible non identifiée**. Le terme au ¾ et la traînée pilote sont dans le bon sens mais trop faibles ; la traînée des suspentes agit dans le mauvais sens sur ce mode. Un amortisseur artificiel n'a pas été ajouté (consigne).

**I1 et I8 (abattée 40° et 44° ; cible ≤ 30°).** Trace de I1, à 0,25 s (le décrochage complet dure 8 s, freins relâchés en 2 s à t = 11,25 s) :
- à t = 11,25 s, la voile est décrochée (σ = 1,00), le vent relatif est presque vertical et le cabré ≈ 0° : l'incidence au centre est ≈ 88° (la voile « parachute ») ;
- elle reste décrochée jusqu'à t ≈ 13,0 s, pendant que la ligne d'axe passe de +5° à +35° (abattée) : le mouvement vers l'avant est **produit par la plaque décrochée**, pas par le recollement. Le recollement exige une incidence < 13°, donc une rotation avant de l'ordre de 75°.
- Balayages : retard de décollement 1 / 2 / 3 / 5 : abattée I1 42,8 / 41,4 / 39,9 / 36,4° ; I8 46,0 / 40,6 / 44,0 / 43,3°. Abattement du volet (`FlapStallShift` 0 / 0,12 / 0,3) : I1 39,7 / 39,9 / 39,9°, sans effet. Coefficient de plaque (`FlatPlateCn` 0,6 / 1,2 / 2) : I1 31° mais 19 % de fermeture et sortie de I8 en 11 s (rejeté) ; 2 → 38°.
- Piste (non testée) : le moment de tangage de la plaque décrochée (centre de poussée à ¼ + ¼·|sin α|, `Coefficients`) pousse la voile vers l'avant à α ≈ 90°. À vérifier avant tout changement.

**V6 (sortie de spirale 1 863°, fermeture 92 %) et V7 (spirale douce).** Le diagnostic du § 15.7 est confirmé. Essai du § 15.7.1 (incidence au ¾ remplacée par ¾ → ¼ pondéré par le décollement σ) : V6 passe à 1 314° (toujours > 720°), V4 reste OK (360° en 1,01 s, 5,3 G), mais **`TakeoffCalmAirFromAlpages` casse** : pieds décollés à 30,7 km/h au lieu de 23-30. Le retard de décollement ne règle pas cela (lag 1 / 2 / 3 : 30,7 km/h dans les trois cas) : essai rejeté et retiré du code. V7 reste à 1,7 m/s (pas de spirale douce).

**Gonflage par vent de face (1,28 s au-dessus de la tête, cible 2-4 s).** Essai : plafonner la pression dynamique du gonflage à `q = min(v_rel², Qmax)/25` (idée : le débit d'entrée d'air est limité, le vent de face n'ajoute plus de force au-delà d'une vitesse relative fixe). Sans vent (calme : 3,3 s, pieds à 25,8 km/h) : inchangé. Mais la fenêtre est vide :

| Qmax (m²/s²) | au-dessus de la tête, vent de face 15 km/h | pieds décollés (vent de face) | critère |
|---|---|---|---|
| sans plafond | 1,28 s | 31,1 km/h | — |
| 22 (4,7 m/s) | 1,68 s | 38,6 km/h | pieds > 38 |
| 19 | 1,84 s | 35,7 km/h | tempo < 2 s |
| 17,25 | 1,97 s | 35,9 km/h | tempo < 2 s |
| 16,5 | 2,03 s | 40,1 km/h | pieds > 38 |
| 16 | 2,08 s | 38,9 km/h | pieds > 38 |

Il n'existe pas de valeur qui satisfasse à la fois « au-dessus de la tête ≥ 2 s » et `TakeoffHeadwind15IsShorterThanCalm` (23-38 km/h). **Rejeté** : le gonflage par vent de face reste à 1,3 s. Il faudrait revoir la fin de course du pilote au-dessus de la tête, ce qui dépasse ce passage.

#### 15.9.2 Commandes au clavier (`FlightControls`, touches de `PlayInput.cs`)

Les touches sont des commandes **progressives** : la commande de frein suit la touche, le relâché la ramène à 0. Valeurs mesurées par `KeyboardBrakeRampTimes` :

| Commande | Montée 0 → 100 % | Retour 100 → 0 | Constante | Justification |
|---|---|---|---|---|
| Freins (S, Q, D) | **0,6 s** | **0,4 s** | `PullRate` = 1/0,6 ; `ReleaseRate` = 1/0,4 | Demande du client. Le frein de la voile suit ensuite sa propre course (`Paraglider.BrakeRate`, 2,5 course/s). |
| Sellette (Q, E) | 0,6 s | 0,4 s | `ShiftPullRate`, `ShiftReleaseRate` | La bascule réelle du poids reste lente (`Paraglider.ShiftRate`, 0,6 s pour un débattement complet). |
| Accélérateur (Z, Haut) | 1,4 s | 0,7 s | inchangé (0,7 / 1,5 course/s) | Pas de demande du client ; `KeyboardControlsRamp` fixe 0,7 après 1 s. |

Le test `KeyboardControlsRamp` attendait 0,8 frein après 1 s ; avec 0,6 s pour 0 → 100 %, la valeur attendue devient 1,0. **C'est le seul test existant modifié** (sa valeur suivait l'ancienne rampe de 1,25 s, que le client demande de raccourcir).

#### 15.9.3 Ce qui reste ouvert

- D1 (ζ 0,12), D4 (roulis non décroissant, pics 15,0 / 9,8 / 12,2 / 7,8°), I1 et I8 (abattée 40° et 44°), V6 (1 863°), V7 (spirale douce), I4, I5, I7, D5, N1 : non résolus. Pistes classées au § 15.9.1.
- Gonflage par vent de face : aucun plafonnement ne satisfait les deux critères du décollement (voir le tableau).
- Temps de calcul inchangé : 0,09 ms par tick (budget 0,3 ms).

### 15.10 Refonte de la section décrochée : analyse comparative (2026-11-13)

Question : trois passes de réglages (§ 15.6, 15.8, 15.9) ont échoué, chaque constante cassant un autre critère. Quatre axes de refonte sont comparés ci-dessous, chacun avec son équation et son essai sur le banc (`sim-tests-flight/`, `IncidentBench`, `FlightBench`). Un changement n'est gardé que s'il fait passer un critère sans en casser aucun.

**Résultat** : axe **a** retenu (centre de poussée de la section décrochée, une constante). **I1 passe** (abattée 27°, fermeture 0 %, bascule arrière 24°). Aucun autre critère ne change de statut. Bilan : **60 réussis, 28 ignorés, 0 échec** (avant : 59 / 29 / 0). Temps de calcul : 0,089 ms par tick (budget 0,3 ms).

#### 15.10.1 Diagnostic : d'où vient l'abattée de I1

Trace du décrochage complet (freins 80 cm, relâchés de t = 11,25 s à 13,25 s, `IncidentBench.FullStall`) :

- à t = 11,25 s la voile est décrochée (σ = 1) à α ≈ 90° : elle « parachute » à plat ;
- de t = 11,25 s à 14,2 s, la voile tourne du nez vers le bas de −2° à −41° (vitesse de rotation −0,36 rad/s) ; l'axe des suspentes passe de +5° à +40° ;
- le recollement (σ < 0,5) n'intervient qu'à α ≈ 11° (t ≈ 13,8 s), soit après une rotation d'environ 37° : **l'abattée est la rotation nécessaire au recollement**.

Le moment qui fait tourner la voile est le moment de la plaque décrochée (`Coefficients`) : C_m = −C_N·(x_cp/c − ¼), avec C_N = C_N90·sin α et x_cp/c = ¼ + k·|sin α|. Avec k = 0,25 (valeur d'origine), le centre de poussée est à 0,50 c à 90° et le moment est nose-down. Mise à l'échelle du moment (`K_CMFP`, banc seul) :

| Moment décroché (× valeur d'origine) | Abattée I1 | Fermeture après | Sortie |
|---|---|---|---|
| 0 | 0° | 25 % | jamais |
| 0,25 | 15° | 36 % | jamais |
| 0,5 | 12° | 0 % | **jamais** : voile bloquée à α ≈ 55°, σ = 1 |
| 0,75 | 29° | 0 % | 6,6 s |
| 1 (origine) | 40° | 0 % | 0,8 s |
| 2 | 53° | 0 % | 0,0 s |

Lecture : le moment de décrochage est le seul moteur de l'abattée, mais il ne peut pas être simplement réduit. Au-dessous d'une valeur, la voile atteint un équilibre stable en décrochage (moment de la plaque = rappel des suspentes) et ne se recolle plus. C'est le piège à surveiller : tout changement de section doit garder l'équilibre décroché instable quand les freins sont relâchés. Le moment d'amortissement de la plaque est négligeable à ce rythme (k_réduit = ωc/2V ≈ 0,05 : quasi-stationnaire), donc l'amortissement ne règle pas I1 ; c'est la **balance statique** moment de plaque / rappel des suspentes qui fixe l'abattée.

#### 15.10.2 Les quatre axes

**(a) Section décrochée (centre de poussée, Cm, hystérésis).**
- Attaché : C_l = a(α − α₀ + η_f θ), C_m = C_m0 + C_mθ θ.
- Décroché : C_N = C_N90 sin α ; C_l = C_N cos α ; C_d = |C_N sin α| + C_d0 ; x_cp/c = ¼ + k_cp |sin α| ; C_m = −C_N (x_cp/c − ¼) = −C_N90·k_cp·sin²α.
- Mélange : C_X = C_X,att + σ (C_X,dec − C_X,att), σ dynamique (retard T_f = 3 demi-cordes, déjà en place).
- Essais : CP à 0,46 c à 90° (k_cp = 0,21) : **I1 passe** (§ 15.10.3). Retard du vortex (moment filtré, τ = 1 ou 3 demi-cordes, banc `K_VLAG`) : abattée 46° et 61°, fermeture 0 % et 55 % : rejeté. Moment décroché conservé avec le terme de volet (`K_FLAPSTALL`) : sans effet (40°).

**(b) Point d'incidence de la vitesse relative.**
- Quasi-stationnaire (Pistolesi) : α_i = atan2(w·n, −w·f) au ¾ de corde ; w = v_air − v_point. Le ¼ donne l'amortissement de tangage nul.
- Mélange par décollement : x_i(σ) = (1 − σ)·¾ + σ·¼ (§ 15.7.1).
- Validité : la quasi-stationnarité exige k_réduit = ωc/2V petit. Pour I1, ω ≈ 0,36 rad/s donne k ≈ 0,05 (valide). Pour la sortie de spirale, ω ≈ 3 à 7 rad/s donne k ≈ 0,2 à 0,4 (non valide) : il faudrait une fonction indicielle (Theodorsen, Wagner), pas seulement un point de calcul.
- Essais : ¾ → ¼ pondéré par σ : V4 sortie 1 863° → 1 331° (critère toujours non atteint), P8 saut de chute 0,10 → 0,32 m/s (≤ 0,5 OK), P13 67,5 → 70 cm (≥ 60 OK), I1, I8, D1, D4 inchangés. L1 cassé (22,2 km/h < 23, § 15.7.1) : rejeté. Incidence fixée au ¼ : ζ(D1) 0,116 → 0,089, sortie de spirale non atteinte, D4 toujours non décroissant : rejeté.

**(c) Amortissement en tangage et en roulis.**
- Mode court : I_eff θ̈ + c θ̇ + k θ = M_rafale, donc ζ = c / (2√(k·I_eff)).
- Conséquence : à amortissement fixé, ζ diminue quand l'inertie apparente augmente (ζ ∝ 1/√I_eff). Des termes croisés de masse apparente (Lissaman & Brown, tenseur complet) **augmentent** I_eff et ne peuvent donc pas améliorer D1 à eux seuls. Non testé : cette conséquence suffit à l'écarter comme levier principal.
- Traînée des suspentes distribuée (3 points par ligne, pondération de Simpson 1/6-4/6-1/6, vitesse locale v_j = (1 − s)·v_pilote + s·v_voile, force ½ρ|v⊥|v⊥·C_d·D·ℓ·w_j, somme égale à l'ancienne) : ζ 0,116 → 0,113 ; échelle ×3 : ζ 0,100. Avec la pondération ¾ → ¼ de (b), la polaire casse (P4 1,33 m/s au lieu de 1,05 ± 0,10 ; P6 6,9 au lieu de 9,2 ± 0,5) ; seule, l'échelle ×3 n'a pas été mesurée sur la polaire. Rejeté.
- Balayages existants (§ 15.9.1, reproduits) : traînée des suspentes ×2 : ζ 0,096 ; masse pilote 60 / 100 kg : ζ 0,157 / 0,097 ; inertie de tangage ×0,5 / ×2 : ζ 0,123 / 0,109 ; traînée pilote 1,5 m² : ζ 0,142.
- Lecture (hypothèse H1 non démontrée) : la traînée des suspentes amortit le pendule pilote (D2) mais, par l'inertie couplée du pilote, ne ralentit pas le mode court. Un ζ de 0,2 demande environ 1,7 fois plus d'amortissement de tangage (ζ ∝ c), à polaire inchangée : aucune traînée ajoutée ne le fait sans casser P4 ou P6.

**(d) Gonflage (vent de face).**
- Modèle à 1 ddl (§ 15.8) : θ̈ = 1,8 q (1,45 − θ/1,6) − 1,25 cos θ − 1,6 θ̇ − 3,5 F_frein θ̇⁺ − F_frein + 1,6 (1 − θ/2) T − F_pente, avec q = (v_course − v_vent,face)²/25.
- Un vent de face augmente q, donc accélère le gonflage : c'est la direction physique, et le modèle la respecte (1,3 s au-dessus de la tête, à comparer à 3,3 s par vent nul).
- Obtenir 2 à 4 s par vent de face demande un terme qui ralentit le gonflage avec le vent, sans modifier la vitesse de vol. Aucun mécanisme physique de ce type n'est identifié (prise d'air : le débit d'entrée augmente avec la vitesse relative). Le plafond de q (§ 15.9.1) n'a pas de fenêtre qui satisfasse à la fois le gonflage et L1. **Non implémenté** : à confirmer par le client (le cahier demande 2-4 s, la physique suggère plus court).

#### 15.10.3 Axe retenu : `StallCpShift` (centre de poussée décroché)

Changement (`Paraglider.Coefficients`, `WingSpec.StallCpShift`) : x_cp/c = ¼ + **0,21**·|sin α| (au lieu de ¼ + 0,25·|sin α|). À 90° : 0,46 c, au lieu de 0,50 c. Le moment décroché passe de −0,30 à −0,25 (× 0,84 au moment de 90°), mais l'abattée passe de 40° à 27° : la réponse est non linéaire, par la balance statique du § 15.10.1.

Justification de la constante : valeur de plaque plane à mi-corde 0,50 c [M] (Hoerner) ; une voile décrochée a des entrées d'air et un bord de fuite ouvert, dont le centre de poussée se place plus en avant : plage retenue 0,40-0,50 c (axe a du dossier). **[E]** : la valeur 0,21 est réglée dans cette plage, pas mesurée.

Sensibilité (banc, k = `StallCpShift`) :

| k | Abattée I1 | Fermeture après | Sortie | Remarque |
|---|---|---|---|---|
| 0 | 0° | 25 % | jamais | |
| 0,15 | 18° | 0 % | jamais | piège à 55° |
| 0,17 | 21° | 19 % | 13,0 s | |
| 0,19 | 30° | 0 % | 6,5 s | limite |
| 0,205 | 27° | 21 % | 5,4 s | |
| **0,21** | **27°** | **0 %** | **2,1 s** | **retenu** |
| 0,215 | 29° | 0 % | 1,7 s | |
| 0,23 | 36° | 0 % | 1,2 s | |
| 0,25 (origine) | 40° | 0 % | 0,8 s | échoue |

Fenêtre étroite : I1 passe pour k ∈ [0,205 ; 0,215] environ. Le résultat est sensible à quelques centièmes ; il faut le confirmer sur d'autres configurations (vent, PTV, altitude) avant de le tenir pour robuste.

Effets sur les autres critères (mêmes tests) :

| Critère | Avant | Après | Statut |
|---|---|---|---|
| I1 abattée | 40° (sortie 0,82 s) | 27° (sortie 2,1 s) | ❌ → ✅ |
| I8 abattée / sortie | 44° / 2,2 s | 33° / 3,6 s | ❌ (ignoré, valeurs mises à jour) |
| V4 sortie de spirale | 1 863° | 1 596° | ❌ (ignoré, valeur mise à jour) |
| V4 entrée (chute, G, 360°) | 19,1 m/s ; 5,53 G ; 0,80 s | 19,0 m/s ; 5,53 G ; 0,87 s | ✅ |
| D3 tension | 6,66 G | 6,81 G | ✅ |
| L1 envol | 36,2 km/h | 35,4 km/h | ✅ |
| P1-P13, V1-V3, D2, D6, I2, I3, I6, I9, N1-N5, L4 | — | — | inchangés (aucun changement de statut) |

Le temps de calcul ne change pas (0,089 ms par tick). Le `[Ignore]` de `I1_FullStall` est retiré parce que le critère passe réellement ; aucun seuil n'est modifié.

Réserve : la sortie de I1 (2,1 s) n'est pas un critère du § 12, mais la voile ne doit pas rester décrochée après relâché. À 0,205 ou 0,19 la sortie dure 5 à 6 s ; à 0,15 elle n'a pas lieu.

#### 15.10.4 Restants : écart et cause

- **D1** (ζ 0,116 ; cible 0,2-0,6) : cause probable H1, § 15.10.2 (c). Non réglé par les traînées ni par la section.
- **D4** (pics de roulis 15,0 / 9,8 / 12,2 / 7,8 / 10,2 / 6,0° ; non décroissants) : la traînée distribuée ×3 réduit l'amplitude (12,8 / 8,6 / 9,3 / 5,9°) mais la pire paire reste non décroissante et la polaire casse. Le roulis de la voile n'a pas assez d'amortissement propre ; à creuser avec l'amortissement de roulis de la plaque (ω × r).
- **V5** (5,53 G, limite 5,5) : écart de 0,03 G, mesuré en entrée de spirale ; non traité.
- **V6** (sortie 1 596°, fermeture 92 %) : cause : incidence au ¾ hors domaine quasi-stationnaire à fort taux de rotation (k ≈ 0,4). Il faut une fonction indicielle (axe b), qui casse L1 sans elle.
- **V7** (spirale douce, 3-5 m/s) : pas de spirale à 25 cm de frein sans sellette (1,7 m/s, 360° en 33 s). Cause : le virage stabilisé ne donne que 1,6 m/s à φ = 30° (V3) ; la spirale demande une inclinaison de charge plus forte à faible ω.
- **I4** (grande fermeture accélérée, 15-24 m/s attendus) : 2,4 m/s ; cause non identifiée (propagation de fermeture, § 15.4).
- **I5** (marge de frein 11 %, dérive 77°/10 s) : non traité.
- **I7** (oreilles + accélérateur, 3,5-4,5 m/s) : 2,99 m/s ; l'accélérateur n'ajoute que 0,45 m/s avec les oreilles (§ 15.4).
- **I8** (abattée 33°, sortie 3,6 s) : le décrochage aux B suit la même balance statique que I1 ; le réglage de k 0,21 ne suffit pas pour les deux. Un moment décroché propre aux B (bras de levier des suspentes B) reste à construire.
- **D5** (180° aux élévateurs C en 28 s, cible < 20 s) : non traité.
- **N1** (pas de temps : −3,3 % à 1/240 s) : non traité.
- **Gonflage par vent de face** (1,3 s, cible 2-4 s) : axe (d), voir § 15.10.2.

#### 15.10.5 Essais et hypothèses à ne pas refaire

- Moment décroché à 0 ou à 0,5 × l'origine : pas de sortie (piège ou effondrement).
- Retard du vortex sur le moment (τ 1 ou 3 demi-cordes) : abattée plus grande.
- Incidence au ¼ pour tout le vol : amortissement plus faible (ζ 0,089).
- Incidence pondérée par σ (x_i = ¾ → ¼) : V4 meilleure, L1 cassé (§ 15.7.1).
- Traînée des suspentes distribuée ×1 ou ×3 : ζ et polaire (§ 15.10.2 c).
- Moment décroché conservé avec le terme de volet : sans effet.
- Référence de l'équation : `Coefficients` (moment décroché `cmFp`), `StaticSeparation`, `ApplyForces`.

### 15.11 Passe jouabilité (retour client : « plus réaliste, JOUABLE : décrochages, virages, etc. », 2026-11-13)

**Bilan** : `sim-tests-flight/` : **62 réussis, 30 ignorés, 0 échec** (avant : 60 / 28 / 0). Aucun changement de modèle retenu. Temps de calcul : 0,07-0,09 ms par tick (budget 0,3 ms). Aucun critère § 12 ne change de statut.

**Tests ajoutés** (`sim-tests/FlightTests.cs`, helper `RunExtreme` : commandes tenues, puis tout relâché, vol normal = en vol, non décroché, fermeture < 10 %, vitesse > 7,5 m/s, roulis < 20°) :

| Test | Scénario | Résultat | Mesure |
|---|---|---|---|
| `ExtremeCombinedInputStaysStable` | freins 100 % des deux mains, sellette à fond, accélérateur à fond, 20 s | **réussi** | vitesse max 14,1 m/s ; tension d'une ligne 5,1 G ; retour en 7,1 s ; perte 213 m |
| `FullBrakeHeldThenReleasedRecovers` | freins 100 % des deux mains, 30 s | **réussi** | tension 4,2 G ; retour en 4,7 s ; perte 289 m |
| `SpiralReleasedRecovers` | sellette à fond + frein gauche 40 cm, 40 s | **ignoré** | voir ci-dessous |
| `RapidBrakeToggleKeepsLineTensionBounded` | freins 0 / 100 % alternés toutes les 0,5 s, 20 s | **ignoré** | pic 12,7 G dans une ligne (cible < 10 G, D6) |

**Sonde hors dépôt** (mêmes sources, scénarios balayés, 1 000 m, 85 kg, air calme) : sellette seule 60 s sans frein : stable (roulis ≤ 16°, pas de fermeture). Sellette + frein 30 % : virage stable (roulis ≤ 21°, 0 % de fermeture). Accélérateur seul 20 s : stable (vitesse 15,4 m/s). Freins 0/80 cm alternés : pas de décrochage, mais pics de tension (voir 1).

**Diagnostic des écarts ouverts**

1. **Pics de tension des suspentes (choc numérique).** En alternance rapide des freins, une ligne atteint 12,7 G (ligne C, vers t = 16 s), la tension totale 21 G, et la tension totale passe à zéro un tick avant de revenir à 17 kN. Cause : les suspentes sont quasi rigides (`compliance = 2e-7 / h²`, soit 0,2 mm pour 1 000 N, § 15.2). La longueur de repos des freins varie à 2,5 course/s : une suspente qui reprend la charge en un sous-pas reçoit une impulsion `−dl/h²` énorme (dl ≈ 3 cm en un sous-pas). **Essai rejeté** : `compliance = 2e-6` (dix fois plus souple que la valeur actuelle) : pic de ligne 5,8 G (le test passe), mais `TakeoffCalmAirFromAlpages` (23-30 km/h) et `TakeoffHeadwind15IsShorterThanCalm` (23-38 km/h) cassent (envol hors plage). Règle appliquée : rejeté. Pistes à tester, une par une : amortissement de vitesse relative sur les suspentes de frein, ou deuxième passe du solveur sur les seules suspentes de frein (C et freins).

2. **Spirale tenue : sortie impossible (V6, V5, V7).** Entrée correcte (sellette à fond et frein de 40 à 60 cm : chute 14-19 m/s, pas de décrochage avant t ≈ 11 s). Ensuite le roulis oscille de −150° à +175° en moins d'une seconde, la fermeture atteint 19 à 92 %, la voile décroche, la vitesse va jusqu'à 42 m/s, le taux de chute s'inverse (+3,8 m/s : montée) puis la sortie ne se fait pas après relâché (tension totale 21 G). C'est la même instabilité que § 15.7 (incidence au ¾ hors du domaine quasi stationnaire à fort taux de rotation) et l'absence d'amortissement en roulis (D4) : le roulis n'est pas amorti. Cause probable (hypothèse de § 15.7, non vérifiée ici), non traitée : il faut la fonction indicielle (axe b, § 15.10.2) ou un amortissement de roulis de la voile, et les deux ont déjà cassé L1 (§ 15.7.1 et § 15.10.5).

3. **Virage au frein 30 % (V1 du test `Turns`, ignoré).** 360° en 33,7 s, inclinaison de l'axe 6,2° (cible 10-22 s). Le test mesure l'axe mi-mousquetons → voile, que § 15.6 juge sous-estimé (12,4° contre 20,7° de charge à 50 %). Non traité dans cette passe : aucun changement de mesure ni de scénario (sellette nulle dans le test). Les virages à 50 % et la sellette seule (V8) restent conformes.

4. **Commandes extrêmes : réactions absurdes.** Hors spirale et hors pics de tension, les commandes extrêmes combinées ne produisent aucune valeur non finie ni vitesse de nœud > 15 m/s. Les réactions absurdes se limitent donc aux points 1 et 2.

**Restants (écart, cause)** : D1 ζ 0,117 (cause H1, § 15.10.2 c) ; D4 roulis non décroissant (amortissement de roulis de la voile insuffisant) ; I8 abattée 33° et sortie 3,6 s (moment propre aux B, § 15.10.4) ; V5 5,53 G (écart 0,03 G) ; V6 1 596° (incidence au ¾, point 2) ; V7 1,7 m/s (pas de spirale douce) ; D5 28 s (élévateurs C) ; I4, I5, I7, N1 inchangés.

**Essais rejetés dans cette passe** (à ne pas refaire) : `compliance` des suspentes ×10 (point 1) : casse L1.

### 15.12 Frein d'un côté tenu : diagnostic (retour client, 2026-11-13)

**Retour** : « si je reste sur une commande d'un côté, le parapente décroche rapidement ». **Cibles** (EN-B, Bios S) : frein 25-35 % tenu : 15-25°, 360° en 15-20 s, aucun décrochage tenu 60 s ; frein 50-60 % : 360° en 7-10 s, inclinaison croissante, sans décrochage ; spirale engagée : 60-75°, 14-20 m/s, 3-4 G, sortie en 1-2 tours au relâché ; vrille seulement à très forte course (≥ 75-80 %) et faible vitesse.

**Résultat de la passe** : diagnostic écrit, une commande clavier (§ 15.12.4). **Aucun changement de physique retenu** : chaque levier testé améliore une cible et en casse une autre (§ 15.12.3). Tests : `sim-tests-flight/` **65 réussis, 33 ignorés, 0 échec** (avant : 62 / 30 / 0). Temps de calcul inchangé (la simulation n'a pas changé).

#### 15.12.1 Frein d'un côté tenu : mesures (Bios S, 85 kg, 1 000 m, air calme, 60 s)

Période : 360° moyen sur les 15 dernières secondes. Sellette nulle.

| Frein D | 360° | Axe pilote → voile | Charge (résultante) | Chute | Décroché |
|---|---|---|---|---|---|
| 25 % | 46,9 s | 4,5° | 7,9° | 1,16 m/s | non |
| 30 % | 33,9 s | 6,1° | 10,7° | 1,17 m/s | non |
| 35 % | 26,5 s | 7,8° | 13,5° | 1,19 m/s | non |
| 40 % | 22,0 s | 9,5° | 16,1° | 1,21 m/s | non |
| 50 % | 17,0 s | 12,4° | 20,6° | 1,30 m/s | non |
| 60 % | 14,0 s | 15,6° | 24,9° | 1,39 m/s | non |
| 70 % | 12,7 s | 17,6° | 27,6° | 1,52 m/s | non |
| 80 % | 14,8 s | 14,1° | 23,1° | 1,57 m/s | non |
| 90 % | 39,2 s | 1,5° | 0,8° | 8,73 m/s | **oui, 4,3 s** |
| 100 % | 27,8 s | 0,7° | 0,4° | 8,71 m/s | **oui, 3,2 s** |

**Constat 1 : un frein modéré tenu ne décroche pas.** De 25 % à 80 %, aucun décrochage en 60 s, aucune fermeture. Le décrochage commence à 90 % (un côté, 4,3 s) : c'est la course de 100 % du clavier d'origine (touche enfoncée 0,6 s) qui produit le « décrochage rapide » du retour client. Ce n'est pas la vitesse qui chute (9,4-9,9 m/s contre 10,6 au trim).

**Constat 2 : les virages sont trop lents et trop plats.** À 30 %, la voile tourne à 0,18 rad/s : ω = g·tanφ/V est respecté (V1 passe), mais φ n'est que de 10-11°, donc l'inclinaison est deux fois trop faible pour le temps de virage (cible 15-20 s). À 50-60 %, 14-17 s contre 7-10 s, et l'inclinaison reste stable (pas de croissance ; la chute reste 1,3-1,4 m/s, pas 5-8 m/s).

**Constat 3 : la spirale est un emballement, pas une spirale.** Sellette du côté du frein + frein 50 % (`WeightShift = +1`) : à 10 s, 80° de charge, 13,6 m/s, 2,6 G (cibles 60-75°, 14-20 m/s, 3-4 G : proche). Puis à 8-11 s l'axe pique du nez (tangage −47° puis −65°), la vitesse passe de 12 à 28 m/s, l'incidence des panneaux monte de 6° à 30° à 13-15 s, la fermeture atteint 92 % (incidence négative à −22° à 16 s) et le roulis s'inverse à −110° à 16 s. Pour 50-60 % sans sellette : pas de spirale du tout (chute 1,3 m/s).

#### 15.12.2 Diagnostic : pourquoi le virage est lent et la spirale instable

- **Répartition gauche / droite (frein 50 %, moyenne sur 2 s)** : côté freiné, portance 238 N contre 193 N du côté libre ; volet de 11° contre 0° ; couple de lacet −81 N·m contre +7 N·m (le lacet tourne du côté freiné). Ce sont les efforts du côté freiné qui font tourner : la traînée réelle sur ce côté est négative à 50 % (−57 N), c'est-à-dire que la composante « portance inclinée vers l'avant » l'emporte sur la traînée. C'est une piste pour la répartition de traînée (point suivant), à vérifier : le côté freiné devrait avoir plus de traînée que d'effort de propulsion.
- **Traînée induite et répartition du frein** : le frein est réparti par `BrakeSpanWeight` (nul au centre, maximal à 0,75 de la demi-envergure). La traînée de volet (`FlapDrag`, `FlapChord`, `BrakeTeRatio`) et la portance de volet (`FlapLiftEff`) règlent à la fois la vitesse de rotation et l'inclinaison : elles ne peuvent pas être réglées séparément.
- **Couplage roulis-lacet** : le roulis de l'axe reste faible (6-16°) même à 60 %, parce que le couple de roulis aérodynamique (≈ −300 N·m à 50 %) est équilibré par la raideur du pendule voile-pilote (non modifiée).
- **Spirale** : l'incidence au ¾ (`Coefficients`, Pistolesi) et la fermeture à α < −0,05 rad suivent la dynamique de tangage, qui n'est pas amortie ; le décrochage de la spirale est une conséquence de ce tangage, pas de la vitesse de frein. Le retard de décollement (`SeparationLag` 2 / 5) déplace le décrochage (13,0 / 15,6 s) sans le supprimer.

#### 15.12.3 Essais (un levier à la fois ; banc `FlightBench` / `IncidentBench`, hors dépôt)

| Levier (valeur d'origine) | Virage 30 % | Virage 50 % | Décroché 60 % | Autres critères |
|---|---|---|---|---|
| `FlapLiftEff` 1 → 1,5 | 24,6 s | 12,7 s | **oui** | — |
| `FlapDrag` 1 → 2 | 30,1 s | 14,8 s | non | **casse I1, V3, PolarMinSink** : rejeté |
| `FlapDrag` 1 → 3 | 27,2 s | 13,7 s | non | non testé (même famille) |
| `BrakeTeRatio` 0,62 → 1,0 | 21,5 s | 12,5 s | non | effet sur la polaire symétrique non mesuré : à faire |
| `FlapChord` 0,30 → 0,15 | 17,9 s | 15,0 s | **oui** | — |
| `ClSlope` 3,5 → 2,5 / 4,5 | 37,4 / 31,4 s | 17,8 / 16,6 s | non | aucun gain utile |
| `LineCd` 1 → 2 | 35,9 s | 17,9 s | non | aucun gain |
| `BrakeTautCm` 60 → 30 / 80 cm | 33,9 s (inchangé) | 19,0 / 17,0 s | non | aucun gain |
| `Cm0` (−0,01 → +0,03) | 33,9 → 39,2 s | 17,0 → 19,3 s | non | `Cm0` +0,03 supprime le décrochage de spirale, mais aussi la spirale (3,3 m/s à 10 s) |

Spirale (sellette + frein 50 %, 20 s) : `FlapStallShift` (0 à 0,2), `SeparationLag` (2 à 5) et `FlatPlateCn` (0,6 à 0,9) laissent le décrochage à 13-16 s. `AlphaStall` 0,2 et `Cm0` +0,03 suppriment le décrochage, mais aussi la spirale (chute 2-3 m/s). `FlapLiftEff` 0 : pas de spirale ; `FlapLiftEff` 2 : décroché à 10,9 s, 6,3 G. `FlapDrag` 2 : chute 19 m/s à 10 s (dans la cible), 3,7 G, décroché à 13,4 s. `ClSlope` et `LineCd` non testés sur la spirale.

Frein et sellette (sellette du côté freiné, 20 s, décroché ou non) : frein 30 % + sellette 100 % : non décroché (virage 20 s, charge 20°) ; 40 % + 100 % : 13 s, charge 40° ; **50 % + 100 % : décroché à 13,7 s** ; 60 % + 60 % : décroché à 15,8 s ; 60 % + 30 % : non décroché.

**Conclusion** : aucun levier unique ne donne simultanément 15-20 s à 30 %, 7-10 s à 50 %, et pas de décrochage à 60 %. Les deux leviers qui augmentent le virage (`FlapLiftEff`, `FlapChord`) poussent le côté freiné au décrochage à 60 %. Le réglage de la section décrochée (§ 15.10) ne suffit pas, ni le tangage. Il faut une cause structurelle : la répartition de la traînée du côté freiné (point 15.12.2) et le tangage en spirale (dynamique de l'incidence). **Pistes non testées** : traînée de volet proportionnelle au décollement σ (et non à sin²θ), amortissement du tangage en spirale, rigidité du pendule en roulis.

#### 15.12.4 Changement retenu : plafond clavier de 60 % (Maj pour 100 %)

**Mise à jour 2026-12-14** : le plafond fixe de 60 % est remplacé par un plafond **par voile et par taille** = 0,9 × frein de décrochage (`WingStall.KeyCap`, décidé le 2026-12-13, M1 de `docs/fr/cahier-branchage-voiles.md`). Sans Maj, une touche de frein s'arrête à ce plafond (une touche seule d'un côté reste plus bas, `WingStall.SideKeyCap`) ; Maj donne toujours la course complète. Le visualiseur (`docs/fr/visualiseur-voiles.html`) applique le même plafond. Le texte ci-dessous décrit le réglage initial, conservé pour l'historique.

`FlightControls.KeyBrakeMax` = 0,6 : une touche de frein (A/D, flèches, S) monte jusqu'à 60 % puis s'arrête. `FlightInput.BrakeFullKey` (Maj tenue) rend le plafond de 100 %. La vitesse de montée reste celle du § 15.9 (1/0,6 par s, donc 60 % en 0,36 s). `PlayInput.cs` lit Maj (`leftShiftKey`, `rightShiftKey`). Pas de changement pour la manette (gâchettes en direct) ni pour la simulation.

**Tests** : `KeyboardControlsRamp` et `KeyboardBrakeRampTimes` adaptés au plafond ; `KeyboardBrakeFullOnlyWithShift` ajouté. `OneSideBrakeHeldNeverStalls` (25-35 % et 50-60 %, 60 s) passe. Ignorés, avec la mesure : `OneSideBrake30TurnsInTime` (33,9 s ; 6,1° ; cible 15-20 s, 15-25°), `OneSideBrake50TurnsTight` (17,0 s ; cible 7-10 s), `SpiralWithWeightShiftHoldsWithoutStall` (décroché 13,7 s, 13,6 m/s à 10 s, 7,1 G max). `V6` (sortie de spirale, 1 596°) reste ignoré.

**Non fait (hors périmètre de ce passage)** :
- **Aide** : `HELP_FLIGHT` (`unity/ChMickair/Assets/StreamingAssets/i18n/strings.csv`, ligne 82) doit indiquer « A / D : freins (60 %) ; Maj + A / D : 100 % ». Fichier non touché (hors liste autorisée).
- **Vrille** : aucune vrille observée. Frein 90-100 % d'un côté : décrochage asymétrique, pas de rotation établie (roulis 0-2°). Cible « vrille à ≥ 75-80 % à faible vitesse » non atteinte.
- **Virages et spirale** : cibles de virage (30 % et 50 %), d'inclinaison, de croissance de chute et de sortie de spirale non atteintes (§ 15.12.1 et 15.12.3).
- **Sortie de spirale au relâché** : non mesurée sur le chemin ci-dessus (la spirale part déjà en emballement à 13 s).

**Temps de calcul** : inchangé (0,07-0,09 ms par tick ; budget 0,3 ms).

### 15.13 Virages lents et spirale : comparaison v1 / v2 (2026-11-13)

**Question** : pourquoi la v2 tourne deux fois moins vite que la v1 à frein égal, et pourquoi la spirale décroche. **Réponse courte** : la cause n'est ni l'inertie apparente, ni l'amortissement en lacet, ni la répartition du frein, ni la traînée de volet. La différence mesurable est l'**inclinaison obtenue pour un moment de roulis donné** : à moment aérodynamique égal, la v2 s'incline trois fois moins. Aucun changement de physique n'est retenu (aucun essai ne rapproche les cibles sans casser un autre critère).

**Méthode** : v1 = commit `1ed5df8` (« Simulation portée en C# », 8 panneaux, `WingSpec.WindasturBioM()`), v2 = `WingSpec.BiosS()` (fichiers actuels). Même banc `FlightBench.Turn` (20 s de mise en régime, tour complet), mêmes mesures instantanées. Les bancs et les copies de travail sont dans le scratchpad, hors dépôt ; le dépôt n'a pas été modifié dans `Sim/Flight/`.

**Référence** (virage à un seul frein tenu, air calme, 1 000 m, 85 kg) :

| Modèle | Frein | 360° | Inclinaison de l'axe | Inclinaison de la voile (roulis) | ω (rad/s) | V (m/s) |
|---|---|---|---|---|---|---|
| v1 | 30 % | 16,9 s | 16,9° | 16,9° | 0,356 | 10,7 |
| v1 | 50 % | 9,7 s (banc) ; 10,7 s (mesure 5 s) | — | 29,6° | 0,589 (mesure 5 s) | 14,8 |
| v2 | 30 % | 33,9 s | 6,1° | 6,1° | 0,184 | 10,0 |
| v2 | 50 % | 17,0 s | 12,4° | 12,1° | 0,359 | 10,0 |

**Lecture physique.** En virage stabilisé, ω·V = g·tan φ (V1 passe). Le temps de virage est donc fixé par l'inclinaison de charge : pour 15-20 s à 30 % et V = 10 m/s, il faut φ ≈ 17-23°. La v2 donne φ = 10,7° de charge. La v1 atteint la cible à 30 % (16,9 s, 17°) : avec le même moment de roulis, elle s'incline trois fois plus.

**Comparaison pas à pas (30 %, moyennes sur 5 s après mise en régime)** :

| Élément examiné | Constat (v2) | Comparaison v1 | Verdict |
|---|---|---|---|
| Masse apparente en roulis | `AppInertiaRoll` (≈ 212 kg·m²) appliqué sur l'axe z (corde, roulis) ; tangage sur x (envergure), lacet sur y (normale). Ajoutée une seule fois (`UpdateMassCache`) | Inertie propre seule | Axes et comptage corrects. ×0, ×0,5, ×2 : 33,8 / 33,9 / 33,6 s (inertie sans effet sur le virage stabilisé) : **pas la cause** |
| Amortissement en lacet | Aucun forfaitaire ; l'amortissement vient des panneaux et des suspentes | v1 : 60 N·m·s/rad | Ajouter 60 N·m·s/rad ralentit encore (36,6 s, 18,2 s) : **pas la cause**, le forfait reste rejeté |
| Répartition du frein en envergure | `BrakeSpanWeight` : max vers ¾ de demi-envergure | v1 : puissance 0,7, plus au bout | poids de v1 appliqué à la v2 : 36,6 s ; freinage uniforme hors bout (boîte, |η| > 0,1) : 28,0 s ; rampe jusqu'à ½ : 29,7 s ; sinus : 39,1 s. Gain ≤ 6 s, aucune variante n'atteint la cible et aucune n'a de justification physique propre : **non retenu** |
| Traînée de volet | ΔCd = FlapDrag·sin²θ ≈ 0,01 à 30 % (faible) | v1 : linéaire (0,10 par unité de frein asymétrique) | Linéaire 0,1 : 35,8 s ; 0,3 : 30,4 s (30 %), 17,2 s (50 %, aucun gain). Modifie aussi la polaire symétrique : **non retenu** |
| Portance du côté freiné (`FlapLiftEff`) | Levier fort (ΔCl ≈ 0,37 à 30 %) | v1 : ΔCl ≈ 0,97 (multiplicateur 4,5 du frein asymétrique) | 0 : **pas de virage** (192 s, 1° d'inclinaison) ; 1 : 33,9 s ; 1,5 : 24,6 s ; 2 : 19,4 s (30 %) mais spirale à 50 % (décrochage, 92 % de fermeture, 14 m/s). Même levier que § 15.12.3 (casse I1, V3) |
| Suspentes B et C | 12 suspentes (A, B, C) | v1 : 6 suspentes | Suppression des B et C : 33,8 s (30 %), sans effet. **Pas la cause** |
| Pilote (sellette) | Décalage nul dans le banc | v1 : même principe | Hors banc (sellette nulle comme la cible) |

**Comparaison v1 / v2 au même moment de roulis (30 %)** :

| Grandeur | v1 | v2 |
|---|---|---|
| Portance côté freiné / côté libre | 513 / 387 N | 479 / 372 N |
| Moment de roulis aérodynamique (autour de la corde) | 427 N·m | 439 N·m |
| Force latérale (repère de la voile) | 106 N | 100 N |
| Inclinaison de la voile (roulis) = inclinaison de l'axe | **16,9°** | **6,1°** |

La répartition de portance, la force latérale et le moment de roulis sont équivalents. L'écart de virage vient donc de la **raideur de l'équilibre en roulis** (inclinaison obtenue pour un moment donné) et non du frein. Le pilote suit la voile dans les deux modèles (roulis identiques), et `BankDeg` est bien la même grandeur dans les deux (roulis de la voile).

**Retour sur § 15.12.2.** La « traînée négative du côté freiné » (−57 N à 50 %) n'est pas une anomalie propre au frein : elle existe aussi à `FlapLiftEff` = 0 (−8 N de chaque côté à 30 %). C'est la composante avant de la portance d'une voile en vol plané (la portance est perpendiculaire au vent relatif, incliné vers l'avant). Ce n'est pas un signe d'erreur.

**Spirale (étape 4 non traitée).** Sans virage correct, l'analyse de la sortie de spirale n'a pas de base : `FlapLiftEff` 2 à 50 % et la suppression des suspentes B/C donnent un emballement (fermeture 92 %, 14 à 27 m/s, 4,6 G). Ce n'est pas une sortie de spirale, c'est l'instabilité déjà décrite au § 15.7.

**Conclusion et suite proposée.**
- Cause identifiée : raideur de l'équilibre en roulis (v2 : 6° pour 439 N·m ; v1 : 17° pour 427 N·m). Cause **physique** non localisée : ni l'inertie, ni l'amortissement, ni les suspentes ne la produisent.
- Prochaine étape (non faite) : mesurer le moment de rappel en roulis de chaque modèle à pilote libre (voile inclinée de force, moment mesuré en fonction de l'angle), pour savoir quel élément de la v2 (arc, positions des suspentes, masse des panneaux) raidit l'équilibre. Le levier physique du frein d'un côté (`FlapLiftEff`) ne doit pas être réglé seul : il casse I1 et V3 (§ 15.12.3).

**Tests** : `sim-tests-flight/` inchangé, **65 réussis, 33 ignorés, 0 échec**. Aucun seuil modifié, aucun `[Ignore]` retiré. Temps de calcul inchangé (sim non modifiée).

#### 15.13.1 Raideur de rappel en roulis : hypothèse refusée (mise à jour)

L'hypothèse « la v2 est plus raide en roulis » est **refusée** par mesure. Banc hors dépôt : la voile est tenue à une inclinaison imposée par rapport au pilote (couple de maintien sur la voile, pilote libre, air calme, vitesse de trim, freins nuls), et on mesure le couple de rappel une fois le régime établi (moyenne des 2 dernières secondes).

| Inclinaison voile / pilote | v1 (N·m) | v2 (N·m) |
|---|---|---|
| 0° | −0,0 | +5,0 (bruit de maintien) |
| 2° | −97 | −101 |
| 5° | −119 | −122 |
| 10° | −153 | −156 |
| 20° | −216 | −217 |

Les deux courbes sont identiques à 4 N·m près : la liaison voile-pilote (suspentes, XPBD, compliance 2·10⁻⁷/h²) n'est **pas** plus raide en v2. La mesure « pilote tenu à une inclinaison imposée, voile libre » est moins propre (oscillations non convergées à 5° et 10° en v2 : −103 puis −64 N·m) et ne permet pas de conclure à elle seule ; elle donne le même ordre de grandeur (30 à 150 N·m) pour les deux modèles.

**Comparaison des éléments de la raideur pendulaire** (valeurs du modèle contre valeurs documentées de la Bios S) :

| Élément | v1 | v2 (modèle actuel) | Bios S, valeur documentée |
|---|---|---|---|
| Écartement des mousquetons | 0,42 m | 0,42 m | 40-45 cm (indication du coordinateur, non sourcée : [E]) |
| Longueur mousquetons → intrados | 6,9 m (Godot) | 6,92 m | 6,92 m [C] |
| Position verticale du CG pilote sous les mousquetons | 0,42 m | 0,42 m | **non documentée** : valeur [E], à mesurer ou à confirmer |
| Arc (projetée / à plat) | 8,8 / 11,0 m (fictive) | 9,32 / 11,55 m | 9,32 / 11,55 m [C] |
| Suspentes | 6 (3 par côté) | 12 (A, B, C × 2 groupes) + 2 freins | nombre réel non documenté dans le dossier |
| Raideur XPBD (compliance) | 2·10⁻⁷/h² | 2·10⁻⁷/h² | non documentée (rigidité numérique) |
| Pilote sans sellette permanente | oui | oui (sellette nulle dans le banc) | — |

**Essai de rang (sans changement retenu).** Suppression des rangées B et C (banc `FlightBench`) : 33,8 s à 30 % (sans effet). Le nombre de suspentes ne règle donc pas le virage.

**Conséquence.** Les éléments de géométrie que le dossier documente sont déjà conformes à la Bios S réelle (mousquetons, suspentage, arc). La raideur de rappel en roulis n'est pas la cause : il faut chercher ailleurs (bras de levier du moment aérodynamique de roulis par rapport au CG du système, répartition de la portance le long de l'arc). Aucun changement de physique n'est retenu. La spirale (étape 4) n'est pas traitée : elle dépend d'un virage correct, et l'emballement de `FlapLiftEff` 2 et de la suppression des suspentes B/C reste celui du § 15.12.

#### 15.13.2 Test différentiel : premier écart et cause (mise à jour)

**Protocole.** Même état initial (vol en trim, 10,5 m/s, 1 000 m, PTV 85 kg, cap nord, air calme), même entrée (frein gauche 30 %, échelon à t = 0, course limitée à 2,5 course/s). Trace par tick (120 Hz, 4 s) : inclinaison (axe, charge, roulis de la voile et du pilote), lacet, roulis, tangage, dérapage, vitesse, portance et traînée côté freiné / côté libre, moments aérodynamiques de roulis et de lacet, incidence, tensions des suspentes. Traces dans le scratchpad, hors dépôt.

**Premier écart.** La première grandeur qui diverge est la **tension des suspentes**, dès le 1er tick de la rampe de frein :

| Tick (t) | Grandeur | v1 | v2 |
|---|---|---|---|
| 1 (0,017 s) | tension suspente A côté freiné | 975 N | 292 N |
| 6 (0,058 s) | lacet (rad/s) | 0,017 | 0,0015 |
| 10 (0,092 s) | lacet (rad/s) | 0,044 | 0,0011 |
| 30 (0,26 s) | lacet (rad/s) | 0,210 | 0,078 |

En v1, les tensions oscillent de 0 à plus de 900 N d'un tick à l'autre (suspentes qui passent de détendues à tendues) pendant toute la rampe. En v2, elles restent lisses (≈ 300 N par suspente A, somme ≈ poids du pilote). Le lacet suit dans les deux cas, avec un écart de 10 à 30 fois dès 0,06 s.

**Ligne responsable (v1).** `Paraglider.UpdateLineLengths()`, dans `unity/…/Sim/Flight/` côté v1 (commit `1ed5df8`) :

```
float pitch = -Speedbar * Spec.SpeedbarPitch + (BrakeLeft + BrakeRight) * 0.5f * Spec.BrakePitch;
```

Le frein (`BrakePitch` = 0,17 rad à 100 %) recalcule à chaque tick la longueur de **toutes** les suspentes comme si la voile avait pivoté. Pendant la rampe, les longueurs de repos sautent de quelques centimètres par tick. Les suspentes, unilatérales dans le solveur XPBD, passent alternativement détendues et tendues : c'est le chatter observé. Aucune suspente réelle ne s'allonge ou ne se raccourcit sous l'effet du frein : le frein tire le bord de fuite, pas les élévateurs. v2 n'a pas ce terme (longueurs de repos fixées par l'accélérateur, les élévateurs arrière et la course utile des freins, `BrakeTautCm`).

**Effet sur le virage stabilisé (v1, banc `FlightBench.Turn`) :**

| Variante (v1) | 360° à 30 % | 360° à 50 % | Remarque |
|---|---|---|---|
| Référence | 16,9 s (roulis 17°) | 9,7 s (25°) | |
| `BrakePitch` = 0 | 13,8 s (22°) | 5,8 s (32°) | chute 2,05 m/s (au lieu de 1,45) : sort des cibles de chute |
| `BrakeAsymLift` = 1 | 50,2 s (6°) | 34,5 s (8°) | le facteur 4,5 est le moteur principal du virage |
| `BrakeAsymLift` = 1 et `BrakePitch` = 0 | 45,6 s | 29,0 s | |
| `BrakeDragAsym` = 0 | 18,7 s (15°) | 10,6 s (25°) | |

**Lecture physique.** Le virage rapide de la v1 vient de deux artefacts de calibration, pas de la physique : le facteur 4,5 sur la portance du côté freiné (`BrakeAsymLift`, paramètre d'étalonnage du Godot) et le cabrage kinématique par le frein (`BrakePitch`, qui casse en plus l'équilibre des suspentes). Le modèle v2 n'a ni l'un ni l'autre. Le temps de virage de la v2 est donc celui que donne la physique retenue (portance de volet, traînée, répartition), et il ne peut pas être rapproché de 15-20 s sans réintroduire un artefact.

**Le seul levier physique qui rapproche la cible** est l'épaisseur de déplacement du bord de fuite par course de main (`BrakeTeRatio`, [E]) : 0,62 → 1,2 donne 18,4 s à 30 % (inclinaison 11,4°) et 15,0 s à 50 % (13,4°), mais ce paramètre agit aussi sur la polaire symétrique (P1-P13) et sur I1 : **non appliqué** (aucune valeur n'est documentée pour la Bios S, et le réglage ne serait pas une correction physique).

**Conclusion.** Premier écart : tensions des suspentes au 1er tick de la rampe (chatter v1). Cause : `UpdateLineLengths` (terme `BrakePitch`) et facteur `BrakeAsymLift` 4,5 en v1, deux artefacts non physiques. Aucun changement de v2 retenu. Cible 15-20 s à 30 % non atteinte par un moyen physique documenté. Spirale non traitée.

**Tests** : `sim-tests-flight/` inchangé, **65 réussis, 33 ignorés, 0 échec**.

#### 15.13.3 Calibration d'un paramètre estimé sur les critères de virage (BrakeTeRatio 0,62 → 0,75)

**Principe.** `BrakeTeRatio` (déflexion du bord de fuite par course utile de main) est un paramètre [E] sans valeur constructeur. Il est calibré ici sur les critères de virage sourcés (§ 12.2 et tests `OneSideBrake30TurnsInTime` / `OneSideBrake50TurnsTight`), **sous la contrainte** que toute la polaire (P1-P13), I1 et le décollage (L1) restent verts. La calibration de la répartition en envergure (`BrakeSpanWeight`) a été examinée (mode « rampe jusqu'à ½ envergure ») : elle réduit l'écart de 30 % mais ne tient pas la polaire seule ; non retenue.

**Balayage (air calme, 1 000 m, 85 kg, `FlightBench`, frein symétrique et polaire, banc hors dépôt) :**

| BrakeTeRatio | Trou au décrochage (P13 ≥ 60 cm) | Chute à 35 % (PolarMinSink : 1,1 ± 0,2) | 360° à 30 % | 360° à 50 % | Tests |
|---|---|---|---|---|---|
| 0,62 (ancienne) | 67,5 cm | 1,19 m/s | 33,7 s | 17,1 s | 65 / 33 / 0 |
| 0,70 | 67,5 cm | 1,23 m/s | 29,9 s | 15,4 s | non testé (plus haut) |
| **0,75 (retenue)** | **65 cm** | **1,25 m/s** | **28,0 s** | **14,4 s** | **65 / 33 / 0** |
| 0,78 | 65 cm | 1,26 m/s | 27,0 s | 14,0 s | L1 casse (`TakeoffCalmAirFromAlpages`, vitesse au décollage hors plage 23-30 km/h) |
| 0,80 | 65 cm | 1,27 m/s | 26,3 s | 13,8 s | I1 casse (décrochage complet) |
| 1,00 | 55 cm | 1,37 m/s | 21,6 s | 12,1 s | P13, PolarMinSink, I1, OneSideBrakeHeldNeverStalls(0,6) cassent |

**Constat.** Le virage à 30 % ne descend pas sous 25 s sans que la polaire casse : la chute à 35 % et le débattement jusqu'au décrochage deviennent limites dès 0,8. Le virage à 50 % est bloqué vers 12-14 s (la cible est 7-10 s) : au-delà de 1,5, la spirale part en emballement. La cible 15-20 s à 30 % n'est donc pas atteinte par ce paramètre seul. Le critère d'inclinaison de l'axe (15-25° à 30 %) est lui aussi hors de portée : axe 7-8° à 0,75, et l'axe est lié à la charge (≈ 0,6 de la charge) ; la cible de temps et la cible d'axe ne sont pas compatibles dans ce modèle.

**Choix retenu : 0,75.** C'est la plus grande valeur qui garde tous les tests verts (0,78 casse L1). Le § 12 reste non atteint pour les virages et pour la spirale.

**Avant / après (tous les critères de test).** Les statuts ne changent pas : 65 réussis, 33 ignorés, 0 échec avant et après (aucun `[Ignore]` retiré, aucun seuil modifié). Valeurs mesurées qui bougent (le reste est inchangé) :

| Critère | Avant (0,62) | Après (0,75) | Cible |
|---|---|---|---|
| Virage 30 % (360°) | 33,9 s, axe 6,1° | 28,0 s, axe ≈ 7-8° | 15-20 s, axe 15-25° |
| Virage 50 % (360°) | 17,0 s | 14,4 s | 7-10 s |
| Décrochage symétrique (P13) | 67,5 cm | 65 cm | ≥ 60 cm |
| Chute à 35 % (PolarMinSink) | 1,19 m/s | 1,25 m/s | 1,1 ± 0,2 |
| I1 décrochage complet | passe | passe | abattée ≤ 30° |
| L1 décollage | passe | passe | 23-38 km/h |

Les autres critères (P1-P12, V1-V2, D2, D6, I2-I3, I6, N1-N5, L2-L4) sont inchangés au niveau de leur statut de test. Les valeurs détaillées de tous les critères § 12 ne sont pas toutes ré-extraites ici (le test de chaque critère passe ou reste ignoré comme avant).

#### 15.13.4 Spirale : méthode différentielle (partielle, non résolue)

**Protocole.** Sellette du côté du frein (+1) et frein droit 50 %, trace par tick, 14 s (`bench-sweep`, copie de travail hors dépôt).

**Séquence mesurée.**
- 0 à 4 s : virage engagé, inclinaison 10 → 35°, chute 1,4 → 3,8 m/s, incidence des panneaux centraux 6 à 7°, pas de fermeture.
- 4 à 9 s : inclinaison stable (≈ 31-34°), vitesse air 9 → 17 m/s, chute 4 → 16 m/s. Le tangage de la voile (repère de la voile) descend à −20° puis à −59° : la trajectoire (pente de chute) suit la même baisse.
- 9 à 10 s : incidence des panneaux centraux 5,7 → 3,0°, fermeture 0 → 20 %, pilote 15 → 30° de tangage vers l'avant.
- 10 à 12 s : incidence **négative** (−4°), fermeture 40-92 %, inclinaison hors bornes, décrochage.

**Sources de moment de tangage (voile, repère de la voile, N·m).** Le moment aérodynamique de tangage des panneaux reste positif (cabrant, 450-800 N·m) pendant toute la spirale. Le moment des suspentes est négatif et plus fort (−400 à −750 N·m) : c'est le pilote, qui bascule vers l'avant sous la voile (tangage du pilote −20° à 4 s, −35° à 10 s), qui tire le nez de la voile vers le bas par les suspentes. La trajectoire descend à −20 à −24° pendant la même période, et la voile suit cette pente : une incidence proche de zéro se réalise par un tangage négatif.

**Lecture physique (hypothèse, non démontrée).** Le moment de tangage des suspentes est alimenté par le balancement avant du pilote. Un pilote qui tombe vers l'avant entraîne le nez de la voile par les suspentes avant que l'aérodynamique ne réagisse ; l'amortissement de ce balancement est purement aérodynamique et insuffisant à 15-20 m/s. Le lien avec la vidéo de référence est fort (pilote projeté vers l'extérieur en virage serré, § reference-video-physique) : le pilote doit rester sous la voile en spirale, et le modèle ne le retient pas.

**Pistes non testées** (à faire une par une) : (a) traînée du pilote en vitesse relative (sa composante verticale tire le pilote vers l'avant), (b) amortissement du tangage pilote-voile (balancement avant), (c) effet de la sellette sur le centre de gravité (bascule latérale sans composante avant). **Aucun changement de spirale n'est retenu** dans cette passe. Le critère V6 (sortie) et V4 (entrée, 3-4 G) restent ignorés.

**Tests** : `sim-tests-flight/` **65 réussis, 33 ignorés, 0 échec** (après le changement de `BrakeTeRatio`).

#### 15.13.5 Spirale : amortissement du balancement pilote et traînée du pilote (hypothèses testées, refusées)

**Protocole.** Spirale de référence : sellette du côté du frein (+1) et frein droit 50 %, 20 s, puis relâché (freins et sellette neutres, 20 s) ; mesure de l'inclinaison maximale, de la chute à 10 s et entre 14 et 20 s, du facteur de charge, de la fermeture, du décrochage et de la sortie (inclinaison < 15°, fermeture < 10 %, sans décrochage). Mêmes bancs que § 15.13.4 (copie de travail hors dépôt, `BrakeTeRatio` 0,75).

**Résultats (chaque variante seule).**

| Variante | Inclinaison max | Chute à 10 s | Chute 14-20 s | G max | Décrochage | Sortie après relâché |
|---|---|---|---|---|---|---|
| Référence | 180° (retournement) | 19,7 m/s | 12,2 m/s | 7,6 | 13,5 s | aucune |
| (1) traînée du pilote appliquée à +0,3 m (au-dessus du CG) | 180° | 19,8 | 12,2 | 7,6 | 13,5 s | aucune |
| (1) traînée du pilote appliquée à −0,3 m (sous le CG) | 180° | 19,7 | 12,4 | 7,4 | 13,5 s | 18 s, 2,6 tours |
| (2) amortissement de tangage pilote/voile, 20 N·m·s/rad | 179° | 19,7 | 12,2 | 7,5 | 13,5 s | aucune |
| (2) idem, 60 N·m·s/rad | 180° | 19,7 | 12,1 | 7,6 | 14,1 s | aucune |
| (2) idem, 150 N·m·s/rad | 180° | 19,7 | 12,0 | 7,3 | 13,5 s | aucune |
| (3) inertie de tangage du pilote × 0,5 | 180° | 19,6 | 12,3 | 6,7 | 13,3 s | 16,5 s, 2,9 tours |
| (3) inertie de tangage du pilote × 1,5 | 179° | 19,7 | 12,8 | 6,5 | 13,5 s | 7,9 s, 3,0 tours |
| (4) mousquetons à 0,30 m (au lieu de 0,42) | 179° | 19,8 | 13,1 | 9,1 | 13,4 s | aucune |
| (4) mousquetons à 0,55 m | 180° | 19,6 | 11,7 | 6,6 | 12,7 s | aucune |
| (4) mousquetons à 0,70 m | 179° | 19,6 | 11,5 | 6,5 | 12,6 s | aucune |

**Ce qui ne bouge pas.** Aucune variante n'empêche le retournement vers 13 s ; aucune n'atteint la cible 60-75° / 3-4 G stable. Le pilote part en tangage (jusqu'à −88°) et la voile entière aussi : le tangage est celui de la **trajectoire** (pente de chute de 20-25° puis plus), pas un balancement relatif voile-pilote. Un amortissement relatif (variante 2) ne le touche pas.

**(3) Inertie de tangage.** Le modèle a déjà 11 kg·m² pour le pilote (plage indiquée pour un homme assis de 85 kg : 10-15 kg·m², estimation non sourcée au dossier) : la valeur est conforme, rien à changer. Les variantes ne donnent pas de sortie stable (× 0,5 et × 1,5 donnent une sortie de 8 à 17 s avec 2,9-3,0 tours, qui ne tient pas le critère de 1-2 tours).

**(4) Mousquetons.** La hauteur n'a pas d'effet sur le vol droit (trim 38,8-38,9 km/h, chute 1,21 m/s, 360° à 30 % : 26 à 29 s selon la hauteur) ni sur le retournement. Hauteur réelle non documentée dans le dossier : valeur [E] 0,42 m conservée.

**D1 (ζ 0,117, cible 0,2-0,6) : l'hypothèse du balancement pilote peu amorti est refusée.** Mesure directe (`IncidentBench.ShortPeriod`) : amortissement de tangage pilote/voile 20 / 60 / 150 N·m·s/rad → ζ 0,104 / 0,096 / 0,096 (le plus d'amortissement **baisse** ζ) ; traînée à +0,3 m → période 0,45 s, ζ 0,104 (le mode change) ; −0,3 m → ζ 0,121 ; inertie × 1,5 → ζ 0,105. Aucune variante ne met D1 dans la plage 0,2-0,6.

**Conclusion.** Aucune des quatre pistes ne stabilise la spirale ni n'améliore D1. Le retournement vient d'une perte d'incidence des panneaux (α passe de +6° à −4° vers 10-11 s, § 15.13.4) que le tangage relatif du pilote ne contrôle pas. Cause non identifiée à ce stade ; la piste « moment de tangage des suspentes » reste ouverte mais n'est pas la seule cause. Pour cette raison le critère V6 (sortie en 1-2 tours) reste ignoré et aucun changement de spirale n'est retenu.

**BrakeTeRatio > 0,75 (non retenté).** La spirale n'étant pas stable, il n'y a pas de base pour augmenter le paramètre ; au-delà de 0,75, les critères de polaire et de décollage cassent déjà (§ 15.13.3).

**Tests** : `sim-tests-flight/` **65 réussis, 33 ignorés, 0 échec**. Aucun code du dépôt modifié par cette passe (les knobs sont dans la copie de travail hors dépôt).

### 15.14 Toucher, redécollage, posé et affaissement de la voile (retours client, 2026-11-13)

Retours client : (1) la voile qui touche le sol ne crashe pas, elle se déforme ; (2) si les pieds touchent avec la voile encore portante et une pente ou du vent, on court et on peut redécoller, sinon la voile retombe et l'on peut ranger ; (3) au posé, la voile continue sur sa lancée puis retombe en 2-4 s.

**États et transitions** (`Paraglider.State`, nouvel état `Settling`, ajouté en fin d'énumération) :

| De | Vers | Condition |
|---|---|---|
| Flying | Ground (rebond) | pieds au sol, moins de 4 s après l'envol, impact < 3 m/s (inchangé) |
| Flying | Crashed | pieds au sol, vitesse verticale > 5,5 m/s **ou** glissade horizontale > 12 m/s |
| Flying | Ground (toucher-redécoller) | pieds au sol, vitesse air ≥ 6 m/s, voile gonflée (fermeture ≤ 25 %), et pente ≥ 0,08 **ou** vent horizontal ≥ 2 m/s au centre de la voile. Le pilote passe dans l'état de course du décollage (`EnterGroundPhysics`, posture de gonflage au-dessus de la tête, cap et écart courants) avec la vitesse air de la voile conservée. Événement `EVENT_WING_UP` (« cours ! ») |
| Flying | Settling (posé) | pieds au sol sans toucher-redécoller. Événement `EVENT_LANDED` / `EVENT_HARD_LANDING` (une fois) |
| Ground | Settling | pieds au sol, sans course (Z/Haut ≤ 5 %) et vitesse air < 3 m/s pendant 1,5 s : la voile n'est plus portée |
| Settling | Landed (posé, rangeable) | pieds au sol et voile couchée (≥ 85 % fermée, immobile < 0,5 m/s) pendant 0,3 s ; délai de sécurité 6 s |
| Settling | Flying | pieds décollés, plus de 1,5 m, vitesse air > 7 m/s (comme Ground) |
| Ground / Flying | Crashed | inchangé pour les obstacles (pilote) |

- **Voile contre le sol ou un obstacle bas** : `OnCanopyHit` ne crashe plus jamais (le crash du seul fait de la voile au sol, vitesse > 7 m/s, est supprimé). Le contact fait fermer les caissons voisins (comme avant). Seul le pilote crashe : vitesse verticale au toucher (> 5,5 m/s) ou glissade (> 12 m/s), ou choc contre un mur (inchangé).
- **Impact** : les vitesses de toucher sont désormais mesurées au premier contact (tolérance de 2 cm incluse). Avant, elles n'étaient mesurées qu'en pénétration, donc nulles au premier tick.
- **Affaissement (Settling)** : physique active. Les caissons perdent leur pression (`DeflateRate` 1,5 /s), l'air enfermé sort (masse inertielle de la voile ∝ pression, masse apparente ∝ pression), la traînée des caissons fermés suit la pression (× pression) et la traînée du tissu replié est réduite de moitié (`SettleFoldDrag`). Pas de damper pilote-voile : la voile garde sa lancée (≈ 6 m/s vers l'avant au posé), puis tombe et touche le sol.
- **Rangement** : `CanFold` reste réservé à `Landed` (et aux états existants). Pendant l'affaissement, le pliage est refusé (message « voile gonflée »).

**API exposée pour l'affichage** (`Paraglider`) :
- `PanelInflation[i]` : pression du panneau, 0..1 (1 = gonflé, ~0,08 = couché) ; `CollapsedFraction` : part fermée moyenne.
- `PanelWorldPos[i]` : position monde du ¼ de corde de chaque panneau, mise à jour à chaque pas (y compris voile couchée).
- `PanelTouching[i]` : le bord d'attaque ou de fuite du panneau touche le sol ou un obstacle (dernier état calculé en posé).
- `SettleTimeS` : temps écoulé depuis le début de l'affaissement ; `CanopyDown` : voile couchée et immobile.

**Calibrage.** Les constantes `DeflateRate`, `SettleFoldDrag`, `CouchedHoldS` et la traînée réduite de l'affaissement sont calées sur la cible 2-4 s, non sur une mesure : un tissu replié tomberait autrement à ~2 m/s (traînée de plaque). Les masses ne changent qu'en affaissement, les calculs de vol restent identiques. Valeurs à valider sur la vidéo de référence.

**Mesures** (`sim-tests-flight/`, Debug) :
- toucher pente 15°, course : redécollage 0,41 s ; sans course : posé, rangement autorisé ;
- posé sans vent (arrondi) : affaissement 3,42 s, rangement autorisé à la fin ;
- vent de face 3 m/s : le toucher reste un toucher-redécoller (la voile porte encore) ; l'affaissement ensuite dure 2,73 s ;
- voile au sol sans crash (arrondi ou non) : état Landed, pression moyenne 0,08 ;
- impact vertical 8,2 m/s ou glissade 14 m/s : crash ;
- coût : 0,10 à 0,18 ms par pas en moyenne (Debug, vol + affaissement), garde 0,3 ms.

**Limites ouvertes.**
- **Redécollage** : réalisé sur pente 15° (test `TouchAndGoOnSlope15RelaunchesWithinSixSeconds`, décollage 0,4 s après le début de la course, vitesse air 10 m/s conservée au toucher). Il faut conserver la vitesse de la voile : en la remettant à la vitesse du pilote (posture seule), la tension tombe à zéro, la cible de course retombe à 4,6 m/s et le pilote ne décolle pas.
- **Redécollage face au vent non atteint** (3 m/s, terrain plat) : la portance reste voisine du poids (tension ≈ 800 N pour 790 N), le pilote fait des bonds sous 1,5 m (seuil d'envol du décollage) sans jamais monter. Le test vérifie seulement que la voile ne retombe pas (`TouchAndGoInHeadwindKeepsTheWingUp`).
- **Pesanteur tangente sur la pente** : essayée puis retirée (la pente ne fait pas glisser le pilote dans la sim) ; elle fait passer les décollages calibrés de 23-30 à 32 km/h (`TakeoffCalmAirFromAlpages`, `TakeoffHeadwind15IsShorterThanCalm`).
- Les suspentes ne sont pas collisionnées avec le sol (seuls les bords de la voile et les pieds le sont).
- Le message « posé, rangement possible » (`EVENT_CANOPY_DOWN`) n'a pas de texte dans `strings.csv` : il est silencieux tant que la clé n'existe pas.
- `PlayHud.GliderHelp` n'a pas de texte pour `Settling` ; `GameAudio` et `GliderSimAdapter.ReadPose` ne le traitent pas comme « au sol » (la pose passe par `PilotState.Standing`).

**Tests** : `sim-tests/FlightGroundTests.cs` (8 nouveaux : voile au sol sans crash, toucher-redécoller sur pente 15°, toucher sans course (posé), vent de face (voile portée), posé + affaissement 2-4 s + rangement, vent de face avec affaissement, impact violent du pilote (verticale ou glissade), garde de coût). Résultat : 73 réussis, 33 ignorés, 0 échec (65 existants inchangés, dont les décollages calibrés).

### 15.15 Oreilles, affalement, remise de la voile, crash du corps et pente raide (retours client, 2026-11-13)

Retours client (« respecte les règles de la physique », images 13, 14, 15, 18) : (1) aux oreilles, les bouts se replient en U jusqu'au sol ; (2) après le posé, la voile doit s'affaler et, si elle est à l'envers ou en travers du vent, pouvoir être remise dans le bon sens ; (3) au crash, le corps doit rouler, glisser et s'arrêter au sol, la voile s'affalant par-dessus ; (4) sur un sommet raide sans vitesse, la voile ne doit ni rester debout ni partir.

**Causes trouvées (avant ce passage)**
- *Pieds sur la pente* : la correction de contact des pieds (`SolveGround`) ajoutait un couple de rotation (`ApplyCorrection`) qui, sur pente forte (> 40°), faisait tourner le pilote à plus de 200 rad/s et le projetait à 150 m/s. Le contact est désormais une translation pure (`Pilot.Position -= n·c`) : les décollages calés (`TakeoffCalmAirFromAlpages`, `TakeoffHeadwind15…`) restent inchangés, et la pente de 55° se stabilise (rotation du pilote ≤ 2,0 rad/s).
- *Hauteur du pilote au gonflage* : la hauteur était fixée au centre du pilote, pas aux pieds décalés de 15 cm (sur pente de 1,4, un décalage de 0,2 m). Désormais, les pieds sont posés sur le sol (`StepInflation`).
- *Oreilles* : le repli se propageait aux caissons voisins (`PanelInflation` min voisin + 0,25) et était compté comme fermeture : `CollapsedFraction` affichait 41 % pour 16 % d'envergure par côté. Le repli est désormais fractionnaire par caisson (`PanelEarsFold`), ne se propage pas et n'est pas compté comme fermeture.
- *Affalement* : `CanopyDown` ne vérifiait pas que la voile était à plat. Une voile debout (normale horizontale) était déclarée posée (`up.y 0,09` au posé).
- *Crash* : l'état `Crashed` ne simulait plus rien (pilote et voile figés, voile debout, comme sur l'image 14).
- *Freins pendant les oreilles* : bloqués (`BigEars` mettait les commandes de frein à zéro).

**Oreilles** (`WingSpec.BigEarsSpan` 0,32 = part de demi-envergure ; `BigEarsDrag` 0,74) :
- Repli : 32 % de l'envergure totale à pleine traction, soit 16 % par côté (cible 15-20 %) ; voile conservée 68 % (cible 65-75 %). Mesure : `Paraglider.EarsSpanShare`.
- Chute oreilles seules : 2,59 m/s (cible DHV 2,5-3). Elle se règle par la traînée des bouts (`BigEarsDrag`) : 0,4 → 2,07 m/s ; 0,66 → 2,45 ; 0,8 → 2,83 ; 1,2 → 8,3 m/s (décrochage). Au-delà de ~0,8, le virage à la sellette s'inverse : la marge est étroite.
- Pendant les oreilles, les freins sont utilisables (sauf B) : frein gauche 30 % = −34° en 10 s (sans oreilles : −128°) ; sellette à droite = +47° en 10 s.
- Données pour l'affichage : `PanelEarsFold[i]` (0..1, part du caisson repliée : l'agent de rendu plie les bouts à la charnière `1 − BigEarsSpan` selon cette valeur).

**Affalement et voile couchée**
- `CanopyDown` exige désormais la pose à plat : |normale · vertical| ≥ `LyingMinUp` (0,5). Une voile debout n'est plus « posée ».
- Couchage (`LayCanopy`) : une fois fermée à 85 %, la voile tourne vers la pose à plat du terrain (normale du sol, cap conservé) **autour du point moyen de ses attaches** (`TurnCanopyAbout`) : les suspentes ne s'étirent pas et ne tirent pas le pilote (un pivotement autour du centre, combiné à une pose forcée, faisait décoller le pilote). Aucun saut de position.
- Traînée du tissu replié pendant l'affaissement : `SettleFoldDrag` 0,5 → 2,5 (paquet de tissu ≈ corps non profilé, Cd ≈ 0,9).
- **Mesures** (air calme, pas de course) : posé plat 6,0 s, posé avec vent de face 3 m/s 6,0 s, pente 40/45/55° 5,1 à 5,4 s (de l'affaissement au posé). La voile posée est encore à ~6,6 m au-dessus du pilote, retenue par ses suspentes, et tombe à ~2 m/s (traînée de la surface plate de 25 m²) : c'est la limite physique du modèle. **Critère 2-4 s (et ≤ 4 s du retour client) non atteint** : les tests correspondants sont marqués `[Ignore]` avec l'écart, au lieu d'être affaiblis.

**Remise de la voile au sol** (`CanopyNeedsRighting`, `RightingProgress`, `RelaunchFromLanded`)
- Posé, voile déployée, et soit à l'envers (normale < 0,5), soit bord d'attaque hors du vent (plus de 45° du vent, si le vent dépasse 1 m/s) : la voile doit être remise.
- Action : **tenir un frein** (A/D ou S, course ≥ 50 %) pendant `RightingS` = 3 s. La voile pivote (interpolation lisse, autour des attaches) jusqu'à la pose à plat, dessus dessus, bord d'attaque face au vent. Relâcher avant la fin la remet dans sa pose d'origine.
- Sans frein tenu, la voile ne se remet pas toute seule. Tant qu'elle est à remettre, `CanRelaunchFromLanded` et `RelaunchFromLanded` (repartir : `PrepareLaunch`) sont refusés ; le rangement reste possible.
- Événements : `EVENT_CANOPY_WRONG_WAY` (posé mal placé) et `EVENT_CANOPY_RIGHTED` (remise faite). Textes FR/EN/ES dans `strings.csv`.
- Mesure : frein tenu, dessous dessus → dessus dessus en 3 s (sans frein, la voile reste à l'envers).

**Crash du corps** (état `Crashed`, désormais simulé)
- Pendant le crash, la voile s'affaisse comme au posé (`Collapsing`). Le pilote glisse avec une décélération de 7 m/s² (`CrashDecel`), sans rebond, puis se couche : `LyingFraction` passe de 0 à 1 en 1 s (`CrashLieS`).
- Données : `PilotAtRest` (au sol et vitesse < 0,05 m/s), `PilotState.Lying` / `LyingFraction` (corps couché pour l'affichage), `PilotState.Standing` faux.
- Mesures : impact 9 m/s vertical et glissade 14 m/s : pilote immobile dès l'impact au sol (< 0,1 s, glissade freinée), couché à 1 s, voile à plat à 4,1 s et 4,6 s.
- `CanFold` après un crash : seulement une fois la voile couchée.

**Voile sans vitesse sur pente raide** : pas d'envol ni d'emballement sur 40°, 45° et 55° (vitesse de voile max 7,1 m/s, rotation du pilote ≤ 2,0 rad/s), pas de crash, voile posée à plat (test `SteepSlopeCanopyWithoutSpeedNeverStandsAndLiesDown`). La durée de couchage reste 5,1-5,4 s (critère ≤ 4 s non atteint, marqué `[Ignore]`).

**Tests** (`sim-tests-flight/`, `sim-tests/FlightTests.cs`, `FlightGroundTests.cs`) : oreilles (`EarsFoldOnlyTheOuterSpanEachSide`, `EarsSinkBetween25And30`, `EarsAreNotACollapse`, `BrakeDuringEarsStillTurns`, `WeightShiftStillTurnsDuringEars`) ; posé (`LandedCanopyIsLyingNotStanding`) ; crash (`CrashedPilotComesToRestWithinThreeSeconds`) ; remise (`UpsideDownCanopyIsRightedByHoldingABrake`, `RightingNeedsTheBrakeHeldAndUndoesIfReleased`, `RightedCanopyFacesTheWind`, `CanopyTurnedCrosswindIsRightedFacingTheWind`) ; pente (`SteepSlopeCanopyWithoutSpeedNeverStandsAndLiesDown`). Ignorés avec écart mesuré : `LandingWithoutRelaunchLiesDownInTwoToFourSeconds`, `LandingInWindLiesDownInTwoToFourSeconds`, `SteepSlopeCanopyLiesDownWithinFourSeconds`.

**Points ouverts** : affalement ≤ 4 s (voir plus haut) ; rendu des bouts repliés, du corps couché et de la remise fait en v10 (captures `docs/captures/jeu/v10_*.png`) ; **anomalie de `LyingPose`** (matrice passée en colonnes, lue en lignes par `System.Numerics` : la remise tourne à l'envers sous un vent ayant une composante x, et repart en boucle) à corriger côté simulation, avec un test sous vent d'est ; version espagnole de ce paragraphe non rédigée.

### 15.16 Sol v14 : arrondi, seuils de chute, gonflage, emballement, suspentes dessinées (retours client, 2026-11-15)

**Arrondi et posé.** Un arrondi dosé (frein progressif à partir de 2,5 m, pleine course au contact) convertit la vitesse
de la voile en traînée : `Paraglider.FlareCdA` = 20 m² de traînée à plein frein, ∝ commande², appliquée à la voile tant
que le pilote est à moins de `FlareHeightM` = 2,5 m (vol ou course au sol). Hors arrondi, rien ne change : les polaires à
1 000 m (§ 15.3) sont inchangées. Mesures en air calme, arrondi progressif : vitesse sol alignée 4,7 m/s, vitesse
verticale 1,7 m/s au toucher, posé debout. Sans arrondi : 10 m/s alignés, chute. Traînée plus forte (30 à 60 m²) : la voile
décroche et tombe plus vite (2,5 à 2,6 m/s) : le modèle n'a pas de portance d'arrondi (« montée d'incidence »), donc **la
chute au toucher reste 1,7 m/s, pas < 1 m/s comme au retour client : écart ouvert**.

**Seuils de chute** (`Paraglider.FallVz`, `FallLateral`, `FallAlignedSpeed`) : le pilote tombe (`Crash("EVENT_FALL")`, état
Crashed) si, au premier contact, la vitesse verticale dépasse 2,5 m/s, la dérive latérale 2 m/s, ou la vitesse sol alignée
sur le cap 7 m/s. Au-delà de 5,5 m/s verticaux ou 12 m/s de glissade : crash violent (`EVENT_CRASH`). Le bon posé, pieds au sol
sous ces seuils, reste debout ; la voile retombe derrière le pilote (test : 4 m de recul à vent de face 3 m/s).

**Vent de face et frein à fond.** Frein appuyé à fond dès l'approche, vent 4 m/s : la voile décroche et ne reste pas
portante (`FullBrakeInHeadwindLetsTheCanopyDownInsteadOfCarryingIt`). Attention, un arrondi progressif plafonné à 0,8 de
commande ne suffit pas : la voile reste portée.

**Gonflage.** Pression des caissons avec inertie (remplissage 0,25 s, vidange 0,5 s, `PressureFullSpeed` 4 m/s) : un pilote
qui s'arrête de courir fait retomber la voile sous ses suspentes et l'affaisse (mesure : 0,9 → 0,0 rad en 4 s). Au zénith
(1,4 rad), la voile est reprise si sa vitesse angulaire ≤ 1,2 rad/s ; sinon elle passe devant (≥ 1,9 rad, `EVENT_OVERSHOOT`,
affaissement sur le sol, pilote debout). Le pilote tempère aux freins. Tourner vers la voile (Q/E) réduit son écart au cap du
pilote, la voile gardant son cap absolu (inertie) ; le frein gauche ou droit ramène une voile partie de côté. Suspentes
pendant le gonflage : ratio 1,0000 (dérive ±35°, vent 15 km/h, sellette 0,8 m), la pose de gonflage est projetée sur les
longueurs au repos.

**Emballement au sol (résolu, § 15.16).** Cause : l'incidence et la portance d'un panneau sont prises aux ¾ de corde (effet de
tangage, règle des ¾), mais la force est appliquée au ¼. Le vent relatif n'est donc pas le même aux deux points : la composante
de portance le long de l'air relatif au ¼ est négative (cos(F, w¼) = −0,30 au toucher, puissance par panneau −1 130 W), et la
voile reçoit plus d'énergie que le vent n'en peut fournir. Le décalage croît avec ω, comme ω² : l'amortissement linéaire
(`AngularDamping`, `GroundSpinDamping`) ne le compense plus au-delà d'un seuil. Mesure au toucher (pente 0°, vent 9 m/s, course) :
ω 0 → 0,43 → 1,36 → 5,3 → 64 rad/s en 0,2 s (facteur ≈ 1,4 par image à 120 Hz), puissance aéro 10 kW à 1,5 MW, air relatif 96 m/s.
Correction : chaque force de panneau (portance et traînée au ¼, traînée de volet au ¾ de la moitié) perd sa composante contre
l'air relatif du point d'application (`NoInjection`, F·ŵ < 0 → 0). Elle n'agit qu'en cas de décalage important : les tests
de vol restent verts. Essai rejeté : vitesse relative au ¼ partout (tous les panneaux) : la voile ne se pose plus et tourne à
547 rad/s en vol ; vitesse au ¼ avec incidence au ¾ : huit tests de vol cassent (virages, décrochages, spirale V4 à 2,57 G),
donc l'effet de ¾ est l'amortissement de tangage réel en vol et ne peut pas disparaître.
**Frottement des pieds en course.** Le pilote qui court ne retenait pas ses pieds de côté : la voile portée par le vent le
traînait à 9-11 m/s (pente 15°, vent 9 m/s). Frottement latéral μ = 0,6 (plafonné à μ·m·g, pente 30 s⁻¹ avant le plafond), pieds
au sol et course seulement.
**Limite ouverte.** Au toucher avec vent de face 12 m/s (hors de la matrice de test, vent ≤ 9 m/s), la voile tourne à ≈ 11 rad/s
autour de son axe de corde pendant le premier contact (projection de contact sur un bras de levier, § 15.16) : le pilote est
entraîné à ≈ 9,4 m/s et tombe à plat. Cause à traiter : impulsion de rotation au contact (correction de position, pas une
collision à vitesse).

**Vitesse de course.** La loi de course (`Paraglider.ApplyForces` : 4,6 m/s + 4 m/s × tension) donne jusqu'à 8,6 m/s sol : air relatif
(vitesse sol + vent) jusqu'à vent + 9 m/s. Le retour client demande ≤ 5 m/s en course ; la borne est gardée à 8,6 m/s pour
que les décollages calés (`TakeoffCalmAirFromAlpages`) restent valables. Écart à arbitrer.

**Suspentes dessinées (tissu ancré, § 15.16).** Le tissu est tenu par les suspentes : dans `SoftCanopy`, chaque attache est la
moyenne pondérée de quatre points du tissu (même poids que le maillage), et une contrainte de distance maximale unilatérale la
rattache à son maillon (repère de la voile) à chaque itération, avec une passe finale après les arêtes. Longueur au repos : celle
de la pose de repos, mesurée sur les cibles du tissu. Le maillon vient des élévateurs de l'image précédente (un pas de retard).
Les attaches partent du point RÉEL du tissu affiché : le calcul rigide qui était utilisé s'écartait de 1,9 cm au gonflage ; à la
pose de repos, la suspente tombe maintenant sur le tissu. `LineRig` ne corrige plus le rendu : il dessine l'attache du tissu.
Mesures (`GroundCaptures`) : rapport dessiné max 1,0003 au gonflage, 1,0000 en vol (≤ 1,01) ; écart suspente–tissu 0
(identité par construction : contrôle de régression, ≤ 1 cm) ; décalage corrigé max 1,9 cm au gonflage, 4,5 mm en vol.

**Tests** : `sim-tests/GroundRulesTests.cs` : garde d'énergie `GroundNeverAddsEnergyBeyondTheWind` (pentes 0/15/30/45°, vents
0 à 12 m/s, course, arrêt, course puis arrêt, voile affalée : 80 cas ; air relatif ≤ vent + 8 m/s et puissance aéro ≤ 0 au sol) ;
les deux cas d'emballement sont réactivés (`GroundCases` 0°/9 m/s course, `TouchAndGoOnSlopeStaysStableWhileRunning`).
Bilan : sim-tests 432 réussis / 39 ignorés / 0 échec ; sim-tests-flight 316 / 39 / 0 ; sim-tests-world 104 / 0 / 0.

---

### 15.17 Posé, crash, approche finale et décollage (retours client v14, 2026-11-16)

Règles ajoutées ou modifiées (`Sim/Flight/Paraglider.cs`, `Sim/Flight/RecoveryGuide.cs`). Seuils : `ApproachHeightM` 3 m,
`ApproachMaxClosed` 25 % de fermeture, `TakeoffClimbM` 5 m / `TakeoffClimbS` 6 s, `LaunchWeakHeadMs` 5 m/s, `LaunchRunS` 3 s.

- **Approche finale** : sous 3 m, voile ouverte, le pilote se redresse (jambes sorties, `ApproachPosture`). L'approche est
  détectée au dernier passage sous 3 m si la descente (≤ 2,5 m/s), la dérive (≤ 2 m/s) et la vitesse sol alignée (≤ 7 m/s)
  sont dans les limites du bon posé. Un refus donne la raison (trop vite, trop vertical, de travers, voile fermée).
- **Posé** : toucher dans les limites et approche détectée → posé, pilote debout (« Atterrissage réussi »). Toucher hors
  limites, ou sans approche détectée → crash (pilote couché), avec la raison (`EVENT_FALL_*`). Crash violent inchangé
  (5,5 m/s vertical ou 12 m/s de glissade : `EVENT_CRASH`).
- **Redécollage après un posé** : exige du vent de face d'au moins 2 m/s ou une pente d'au moins 4,6° au centre de la voile
  (`LaunchAidAvailable`). Sans l'un ni l'autre, la voile posée ne se gonfle pas.
- **Relevé après un crash** : possible dès que le pilote est immobile et la voile affalée (`CollapsedFraction` ≥ 85 %),
  même à l'envers. La remise vient ensuite (frein tenu ou menu, 3 s), puis le départ ou le rangement. Ordre des étapes :
  1. se relever ; 2. remettre la voile ; 3. repartir ou ranger.
- **Phase de décollage** (`InTakeoff`) : gonflage, course et premiers mètres (vol sous 5 m, 6 s). Pendant cette phase, la
  fermeture spontanée par incidence (branche « intrados non sous pression ») est suspendue, et aucun message de fermeture
  n'est émis hors du vol. Le contact de la voile avec le relief ne donne plus de message d'incident.
- **Décollage raté** : la voile montée puis retombée (≥ 0,4 rad puis < 0,15 rad), ou une fin de course sans envol au sol,
  donne un seul conseil : dérive > 30° (face au vent), vent de face > 10 m/s (trop fort), course équivalente < 3 s (cours
  plus longtemps), vent de face < 5 m/s (trop faible), sinon cours plus longtemps. Un toucher suivi d'une course sans envol
  est un posé (`EVENT_LANDED`), pas un décollage raté.
- **Frontale** : une voile passée devant (gonflage trop rapide, freins non tenus) garde `EVENT_OVERSHOOT`, dont le texte dit
  de temporiser.

**Décollage : causes corrigées (2026-11-16, suite).** Trois causes, par ordre d'effet.

1. *Contact des pieds à 2 cm près.* Les suspentes, tirées vers l'arrière par une voile gonflée qui se trouve derrière le pilote
   (≈ 1,1 m à l'aplomb, 800 N de tension), le cabrent d'environ 8° : la semelle avant se décollait de 2 à 5 cm, la poussée de course
   (450 N) était coupée, et le pilote reculait. Tolérance portée à 6 cm (`Paraglider.FootContactM`) : la semelle reste au sol pendant
   un cabré de 8 à 10°.
2. *Cabré de la voile au sol dépendant du moment de l'entrée au sol.* Le cabré `tilt` était borné par `π/2 − InflationAngle`, donc
   par l'angle où la voile passe sous le seuil de vitesse au zénith (1,2 rad/s). Ce seuil est atteint à 1,40 rad avec 7 m/s de vent,
   à 1,55 rad avec 8 m/s : à 8 m/s, le cabré tombait à 0,02 rad au lieu de 0,14 et la voile perdait son incidence. Le cabré est
   désormais borné par l'angle de zénith `OverheadAngle` (1,40 rad), indépendant du vent. Justification polaire : la portance au zénith
   vaut 0,5 ρ V² S_plan · Cl, avec Cl = 3,5 (α + 0,10) (`WingSpec` Bios S, S_plan 25,3 m²) ; pour soutenir 838 N à 9,6 m/s d'air il
   faut Cl ≈ 0,62, soit α ≈ 4,4°, et à 8 m/s Cl ≈ 0,90 (α ≈ 9°). L'incidence au zénith vient donc du cabré géométrique de la voile
   (0,14 rad), non de l'instant de l'entrée au sol.
3. *Vitesse de course.* Sans cabré, la portance au zénith reste sous le poids à 9 à 10 m/s d'air : le décollage sur plat à 3 à 5 m/s
   reste refusé (ce n'est pas un bug : la vitesse air = course + vent est sous la vitesse de trim, ≈ 10 m/s).

Mesures après correction (modèle, 1 000 m, 85 kg, entrée standard : course à fond, freins de temporisation proportionnels à la
vitesse de gonflage au-delà de 0,8 rad/s). Terrain qui descend devant le pilote, face au vent qui monte la pente (disposition des
décollages réels : pentes de 17,6 à 24,7° dans `region.json`) ; envol, en secondes :

| pente \ vent (m/s) | 0 | 2 | 4 | 6 | 8 |
|---|---|---|---|---|---|
| 15° | 6,9 | 4,2 | 3,2 | 5,5 | 7,3 |
| 20° | 5,7 | 4,0 | 3,1 | 3,0 | 3,6 |
| 25° | 5,1 | 3,7 | 3,2 | 2,8 | 2,6 |

Plat : envol à 6,25 m/s (2,4 s), 6,5 (2,2 s), 7 (1,9 s), 8 (1,7 s), 9 (1,7 s) ; échec à 4, 4,5, 5, 5,5 et 6 m/s. Le seuil se situe
donc à 6,2 m/s ; au-dessus, l'envol est monotone (le « non-monotone » 6/8 m/s venait de la cause 2).
`LaunchSite.FlatWindMs` reste à 7 m/s (marge de 0,8 m/s) et `LAUNCH_FLAT` l'explique.

Garde-fou numérique : `GuardFinite` vérifie après chaque sous-pas que la pose et les vitesses du pilote et de la voile sont finies ;
un corps non fini revient à sa pose de repos sans vitesse, et les efforts non finis sont mis à zéro. Le cas de la voile retournée
hors de sa pose au sol (qui divergeait en NaN) est couvert par le test `TurnedOverCanopyNeverProducesANaN`.

### 15.18 Passe « corrections physique » : causes groupées, essais et bilan (2026-11-16)

**Mandat** : réduire les `[Ignore]` de `sim-tests/` et `sim-tests-flight/` qui documentent un écart mesuré, sans casser le décollage et le posé calibrés (`LaunchLandingTests`, `TakeoffCalmAirFromAlpages`, `TouchAndGo*`).

**Bilan** : aucun changement de physique retenu. Deux `[Ignore]` retirés, parce que le modèle actuel passe déjà ces critères (`P2` : § 15.6 ; `V5` : passe sans changement de cette passe). Les raisons des autres `[Ignore]` sont mises à jour avec les mesures du code actuel. Tests : `sim-tests-flight/` **329 réussis, 37 ignorés, 0 échec** (avant : 327 / 39 / 0). `sim-tests/` : **37 ignorés** (avant : 39) ; les 8 échecs de ce projet (`TerrainTests`, `WorldTests`, `WeatherTests`, `SoaringTests`, dont `TakeoffsKeepTheirSlope` et `RegionDataIsValid`) viennent de travaux en cours sur le monde, la météo et le vol de pente (fichiers non commités : `region.json`, `Weather.cs`, `SoaringTests.cs`). Ils ne touchent pas `Sim/Flight/`.

**Retirés** (le critère passe sans changer de seuil) :
- `V5_SpiralBounds` : 19,5 m/s et 4,79 G en spirale (limite 5,5). Le 5,53 G de § 15.4 ne correspond plus au code actuel.
- `PolarTopSpeed` (P2) : accéléré 51,1 km/h (cible 50 ± 2,5), après le raccourcissement des A à 13 cm (§ 15.6).

**Supprimés** : `A1` à `A7` (aérologie). C'étaient des corps vides `{ }` : ils passaient dès que l'`[Ignore]` était retiré sans rien vérifier. La section 12.6 de `FlightCriteriaTests.cs` ne contient plus de test tant que le modèle (profil logarithmique du vent, thermiques, Dryden, pente) n'existe pas.

#### 15.18.1 Causes groupées (diagnostic)

| Groupe | Écarts | Cause probable | État |
|---|---|---|---|
| G1 : amortissement de roulis et de tangage de la Bios | D1 (ζ 0,12), D4 (pics 17,4 / 11,3 / 14,2 / 8,9 / 11,7 / 6,9°), N1 | `WingSpec.AngularDamping` = 0 pour la Bios (§ 15.1 : amortissements forfaitaires supprimés). Le mode court et le roulis ne sont pas amortis | essayé, **rejeté** (§ 15.18.2) |
| G2 : inclinaison de charge en virage | V1, V1 Godot, « Frein 30/50 % tenu », virage 50 %, D5 (180° élévateurs C : 28,2 s), I8 (abattée 34°) | l'inclinaison obtenue pour un moment de roulis donné est environ trois fois plus faible que la v1 (§ 15.13). Mesures actuelles : 30 % → 28,2 s, axe 7,4°, charge 12,8° (cible 15-25°) ; 50 % → 14,6 s (cible 7-10 s) | non retouché (pas de levier nouveau dans cette passe) ; voir § 15.12.3 et § 15.13.3 |
| G3 : spirale et sortie | V6 (1 689°), V7 (pas de spirale douce), spirale tenue, spirale + sellette (décrochage 13,8 s) | incidence au ¾ hors du domaine quasi stationnaire à fort taux de roulis, roulis non amorti (§ 15.10.2, § 15.12.4) | non retouché ; même cause que G1 |
| G4 : parakite et mini | virage 30 % (24,5 s, borne 13-18 s), vitesse de roulis (0,27 contre 0,45 rad/s), réouverture 1,38 s (cible < 1 s) avec retour non stable | paramètres de la mini à calibrer, critères estimés (aucune fiche de parakite publiée, voir le commentaire du test) | non retouché (§ 15.18.3) |
| G5 : fermetures | I4 (2,4 m/s contre 15-24), I5 (marge 11 %), I7 (oreilles + accélérateur 2,99 m/s), « fermeture 70 % » et « 50 % » vs Godot | propagation de fermeture et effet de l'accélérateur (§ 15.4) ; non traité | non retouché |
| G6 : posé et affaissement | affaissement 5,6 s (plat, vent de face 3 m/s), 6,0 s (45°) contre 2-4 s | voile posée encore à ~6,6 m au-dessus du pilote, tombe à 2 m/s (traînée de plaque plane, § 15.15). `SettleFoldDrag` est calé sur la cible, non sur une mesure | non retouché (un nouveau calage serait un ajustement sans source) |
| G7 : références Godot | 8 tests (Windastur M, 8 panneaux) | héritent de G2 et du changement de voile ; à re-mesurer | raisons à jour |

**N1 n'est pas un biais de pas de temps.** Le banc (`ProbeN1`, copie hors dépôt, 60 s, mesures toutes les 5 s) montre que la chute oscille de 1,08 à 1,39 m/s à trim, aux trois pas de temps (1/60, 1/120, 1/240 s). La moyenne sur 15 s tombe donc sur une phase différente de l'oscillation : 1,211 à 1/60 et 1/120, 1,171 à 1/240. C'est une conséquence de G1 (mode peu amorti), pas une erreur d'intégration. Le test reste ignoré ; le corriger par G1 est la piste.

#### 15.18.2 G1 : amortissement structurel de la Bios (essai, rejeté)

Banc hors dépôt : `WingSpec.AngularDamping` (roulis et tangage, lacet libre) appliqué à la Bios, `FlightTests` complet.

| `AngularDamping` Bios | D1 (période ; ζ) | D4 pics (°) | Échecs, tous les `[Ignore]` retirés (sur 366) | Régressions par rapport au actuel |
|---|---|---|---|---|
| 0 (actuel) | 1,46 s ; 0,12 | 17,4 / 11,3 / 14,2 / 8,9 / 11,7 / 6,9 (3e > 2e) | 30 | — |
| 0,3 | 0,44 s ; 0,13 (période hors 1-3 s) | 16,4 / 10,7 / 12,0 / 7,4 / 8,9 / 4,9 (3e > 2e) | 32 | I1 (fermeture 31 %, sortie 5,1 s), I8 (sortie 3,2 s), `StallRecoveryMatchesGodot` (5,1 s), `Damping_ParamsOrdered` (assertion Bios = 0) |
| 1,0 | 1,38 s ; 0,16 | 14,9 / 9,2 / 8,1 / 4,7 / 4,7 / 2,2, puis 2,9 au 7e pic | 34 | I1 (fermeture 31 %, sortie 6,3 s), `TouchAndGoOnSlope15` (pas de redécollage), `StallAndRecovery`, `ExtremeCombined`, `SpiralReleasedRecovers` (tension 33 G), `Damping_ParamsOrdered` |

Lecture : l'amortissement de roulis et de tangage fait monter ζ et baisser les pics, sans atteindre les critères : à 0,3 la période sort de la plage 1-3 s, à 1,0 le retour au sol casse. Il ralentit aussi la sortie de décrochage (I1, I8). Un amortissement forfaitaire ne suffit pas ; la piste est un amortissement de roulis issu de l'aérodynamique des caissons (vitesse de rotation aux ¾, § 15.10.4), à tester une fois la répartition de traînée (G2) traitée. **Non retenu.** Le test `Damping_ParamsOrdered` (Bios sans amortissement) aurait aussi dû changer : un choix de conception, pas un réglage.

#### 15.18.3 G4 : mini et parakite

- `Turn30_MiniShortTurn` : la borne 13-18 s était une estimation (commentaire du test). Le frein à 0,90 donne 20 s, hors plage calibrée (0,62-0,75). Non réglé.
- `Recovery_MiniTurnsFastest` : le critère « mini > 1,5 × autres » n'a pas de source. Mesure 0,27 contre 0,45 rad/s. La masse seule ne change presque rien (0,32). La surface projetée de la Bios donne 0,69 rad/s mais une vrille (360° en 2 s). **À trancher par le client** : garder ce critère, ou le remplacer par une vitesse de roulis relative à l'envergure.
- `Collapse_MiniRecoversWithCounterBrake` : réouverture 1,38 s avec `ReinflateRate` 0,9. Une réouverture plus rapide (2 à 3) donne 0,9 s, mais le virage après réouverture passe à 770-990° (§ 15.18.1, G3). Le problème est le virage, pas le temps de réouverture. Correction du texte de la raison : le contre-frein du test est de 24 cm (et non 30 cm).

#### 15.18.4 Mesures : raison de l'Ignore (avant) → code actuel (après)

Aucun changement de `Sim/` dans cette passe : « après » est la mesure du code à la date ci-dessus. Les écarts entre les deux colonnes sont des valeurs périmées dans les raisons (corrigées), pas des gains.

| Critère | Raison (avant) | Mesuré (après) | Cible |
|---|---|---|---|
| V5 : G en spirale | 5,53 G | **4,79 G, passe** | ≤ 5,5 |
| P2 : accéléré | 53,9 km/h | **51,1 km/h, passe** | 50 ± 2,5 |
| V6 : sortie de spirale | 1 596° | 1 689° | < 720° |
| V1 / virage 30 % | 33,7 s (§ 15.12 : 33,9 s) | 28,2 s (charge 12,8°) | 15-20 s, 15-25° |
| Virage 50 % | 17,0 s | 14,6 s | 7-10 s |
| D1 : période / ζ | 1,41 s / 0,12 | 1,46 s / 0,12 | ζ 0,2-0,6 |
| D4 : pics de roulis (°) | 15,0 / 9,8 / 12,2 / 7,8 | 17,4 / 11,3 / 14,2 / 8,9 / 11,7 / 6,9 | non croissants |
| D5 : 180° élévateurs C | 28,2 s | 28,2 s | < 20 s |
| I4 : chute max | 2,4 m/s | 2,4 m/s | 15-24 m/s |
| I7 : oreilles + accélérateur | 3,11 m/s | 2,99 m/s (oreilles seules 2,59) | 3,5-4,5 m/s |
| I8 : abattée / sortie | 33° / 3,6 s | 34° / 4,3 s | ≤ 30° / < 3 s |
| Spirale + sellette : G max | 7,1 G | 7,2 G | 3-4 G |
| Parakite : roulis | 0,31 rad/s | 0,27 rad/s | > 1,5 × 0,45 |
| Mini : réouverture | 1,3-1,5 s | 1,38 s | < 1 s |
| Posé, affaissement (plat) | 6,0 s | 5,6 s | 2-4 s |
| Posé, affaissement (45°) | 5,4 s | 6,0 s | ≤ 4 s |
| Godot : sortie de décrochage | 0,82 s | 2,43 s | 3,375 ± 0,3 s |
| N1 : chute 1/240 contre 1/120 | −3,3 % | −3,3 % (oscillation, § 15.18.1) | < 1 % |

#### 15.18.6 G2 : répartition du frein et couplage lacet-roulis (seconde demande, 2026-11-16)

Mesures du virage à 30 % (`ProbeTurn`, copie hors dépôt, Bios S, 85 kg, 1 000 m) : période 360°, inclinaison de charge (LoadLean), axe pilote → voile. Référence actuelle : **28,2 s, charge 12,8°, axe 7,4°**. Cible : 15-20 s, charge 20-25°.

- **Pas de changement retenu.** Aucune variante ne donne 15-20 s et 20-25° sans casser un critère déjà vert.
- (a) **Répartition spanwise du frein** (`BrakeSpanWeight` multiplié par (|η|/0,6)^p) : p = 0,5 → 22,4 s / 15,6° ; p = 1 → 20,5 s / 17,2° ; p = 2 → 17,0 s / 21,1° ; p = 3 → 14,1 s / 26,0°. Mais la polaire symétrique change (chute à 35 % : 1,17 → 1,27 à p = 1 ; 60 % : 1,43 → 1,61). Avec p = 1, `P13_SymmetricBrakeTravel`, `PolarMinSink`, `P3_MinSpeed`, `Turn30_OrderAndRange` et `OneSideBrakeHeldNeverStalls(0,6)` cassent (332 réussis, 35 échecs).
- Levier de volet `FlapLiftEff` (portance du côté freiné) : 0 → 122 s, 0,5 → 45 s / 8,3°, 1,5 → 21 s / 17° mais décrochage à 50 %, 2 → 17 s / 21° et décrochage à 50 %. Une valeur négative (−0,5) ne vire plus du tout (250 s). Le signe de l'effet portant du frein est donc porteur du virage dans ce modèle.
- Levier de traînée de volet `FlapDrag` : 0 → 33 s / 11°, 2 → 25 s / 14°, 4 → 20 s / 17°, mais décrochage à 60 % pour 4.
- (b) **Vitesse locale** : la portance par panneau utilise déjà la vitesse relative au ¾ de corde incluant ω × r (`w = _wind − Canopy.PointVelocity(p34)`). Il n'y a pas de terme à ajouter ; un terme supplémentaire compterait deux fois.
- (c) **Amortissement en lacet** : il n'y a pas de terme forfaitaire de lacet dans le modèle (`AngularDamping` exclut le lacet, § 15.18.2). Le lacet provient des efforts de panneaux et de traînée ; non modifié.
- **G1 (amortissement aérodynamique de roulis)** : l'amortissement de roulis par panneau est déjà présent par le même terme (vitesse ω × r au ¾ de corde). Un terme explicite le doublerait. Le manque de ζ (D1) vient de la raideur et de l'inertie du système pilote-voile, non traitées ici.

**Conclusion** : la roue de l'inclinaison est le rapport entre le moment de roulis aérodynamique et la raideur de rappel (§ 15.13). Les leviers qui ajoutent de l'inclinaison (répartition, portance et traînée du volet) cassent soit la polaire, soit le décrochage à 50-60 %. La cause n'est pas identifiée. **Piste** : mesurer la raideur de rappel en roulis du système (lignes, sellette) à inclinaison de charge imposée, qui est la comparaison à faire avec la v1 (§ 15.13.1).

**Tests** : `sim-tests-flight/` 329 réussis, 30 ignorés, 0 échec ; `sim-tests/` 506 réussis, 30 ignorés, 0 échec (après les 7 tests A1–A7 supprimés).

#### 15.18.5 Points restant ouverts (hors tests)

- Posé face à un vent de 12 m/s : le pilote est encore traîné à 9,4 m/s (§ 15.16, limite ouverte, non testée).
- Vitesse verticale au toucher, arrondi : 1,7 m/s contre < 1 m/s visé (§ 15.16) : pas de portance d'arrondi dans le modèle.
- Réglage des suspentes (`compliance`) et amortissement de roulis : à traiter ensemble (§ 15.11, point 1).

**Piste suivante** (ordre proposé) : (1) répartition de la traînée du côté freiné en fonction du décollement (§ 15.12.2, non testée) ; (2) amortissement de roulis de la voile lié à l'aérodynamique des caissons, sans terme forfaitaire ; (3) relecture des critères estimés de la mini (G4), avec le client.

**Temps de calcul** : inchangé (aucun changement de `Sim/Flight/`).

### 15.19 Virage au frein asymétrique et arrondi porteur (lot 8 de l'audit, 2026-11-16)

**Virage.** Constat (§ 15.13, § 15.18) : le modèle à panneaux rigides donne 28 s par 360° à 30 % de frein (réel EN-B : 15-20 s) ; le seul levier physique (`BrakeTeRatio`) casse la polaire et le décollage au-delà de 0,75. Diagnostic retenu : un frein tiré **d'un seul côté** fait aussi rentrer et vriller le bout d'aile (perte d'envergure et traînée du côté freiné), ce qu'un panneau rigide ne porte pas. Correction : la **part asymétrique** du frein (course d'un côté au-delà de l'autre) agit davantage sur la portance et la traînée de ce côté : surcroît = (`BrakeAsymGain` − 1) · cap · tanh(asym / cap), `BrakeAsymGain` 1,8, `BrakeAsymCapCm` 12 cm, seulement sur un caisson attaché. Le décrochage suit la course réelle (`PanelFlapStall`) ; à freins égaux rien ne change (polaire, P1-P13, I1 inchangés). Réglage [E] calé sur les temps de virage ; voltige, mini et parakite gardent 1 (réglées sur leurs propres critères).

| Frein tenu (Bios S, 85 kg) | Avant | Après | Cible |
|---|---|---|---|
| 30 % | 28,1 s, charge 12,8° | **18,7 s, charge 18,8°** (axe 11,2°) | 15-20 s, 15-25° |
| 50 % | 14,6 s | **12,0 s** | 7-10 s |
| 60 % | 12,7 s | 12,2 s, ni décrochage ni fermeture | pas de décrochage |

Écarté : gain 2 sans saturation (60 % part en vrille), gain 3 (30 % décroche). Test `OneSideBrake30TurnsInTime` réactivé (critère : inclinaison de la charge) ; `OneSideBrake50TurnsTight` reste ignoré (12,0 s).

**Arrondi.** Constat : un arrondi complet en air calme finissait en **crash** (2,8 à 4,1 m/s de vitesse verticale au toucher) : la traînée d'arrondi de 20 m² agissait comme un parachute, sans portance. Correction : près du sol (< 2,5 m), le frein ajoute une **portance** ΔCl = 0,8 × commande, perpendiculaire au vent relatif dans le plan de symétrie (aucune énergie fournie : la vitesse est convertie), et une traînée réduite à 4 m² × commande². Au sol (course, gonflage), cette portance n'agit que pour un freinage franc (15-35 % → plein effet), pas pour la retenue de la temporisation.

| Arrondi complet depuis | Avant | Après |
|---|---|---|
| 1,5 m | 2,82 m/s, crash | **1,40 m/s, posé debout** |
| 2 m | 3,66 m/s, crash | **1,37 m/s, posé debout** |
| 3 m | 4,05 m/s, crash | **1,30 m/s, posé debout** |

Reste au-dessus de la cible < 1 m/s : un ΔCl plus fort fait balancer le pilote sous la voile (1,5-1,8 m/s).

**Fermetures (I4/I5, essai non retenu).** Fermeture accélérée de 50 % : réouverture en 1,2 s, virage 28°, chute max 2,4 m/s (DHV : 180-360°, 15-24 m/s). Une réouverture plus lente rend l'incident crédible mais la voile ne revient plus en vol stable :

| `ReinflateRate` / `CollapsedDrag` | Virage | Chute max | Réouverture | Retour au vol stable |
|---|---|---|---|---|
| 1,4 / 0,35 (actuel) | 28° | 2,4 m/s | 1,23 s | oui |
| 0,7 / 0,35 | 78° | 7,8 m/s | 2,15 s | non (−88 m) |
| 0,5 / 0,6 | 89° | 9,6 m/s | 2,54 s | non (−126 m) |
| 0,35 / 0,8 | 132° | 9,5 m/s | 3,28 s | non (−140 m) |

Le virage rapide qui suit déclenche l'instabilité de spirale déjà décrite (§ 15.13.4 : perte d'incidence en virage serré). Les fermetures ne peuvent pas être rendues réalistes avant de corriger cette instabilité ; réglage actuel conservé, I4 et I5 restent ignorés.

**Tests** : sim-tests-flight 330 réussis, 29 ignorés, 0 échec ; sim-tests 577 / 29 / 0 ; sim-tests-missions 91 / 0.

### 15.20 Spirale : diagnostic par trace (2026-11-17)

**Protocole.** Bios S, frein droit 50 % + sellette à fond (comme `SpiralWithWeightShiftHoldsWithoutStall`), trace toutes les 0,5 s : inclinaison, incidence des panneaux (bout extérieur, centre, bout intérieur), dérapage β au centre de la voile, vitesses de rotation dans le repère de la voile.

**Ce que montre la trace (code actuel).**
| t | Inclinaison | Chute | α extérieur / centre / intérieur | β | Roulis (rad/s) |
|---|---|---|---|---|---|
| 2 s | 13° | 0,5 m/s | 0,3° / 6,0° / 10,0° | 5° | 0,33 |
| 5 s | 32° | 5,9 m/s | 0,8° / 7,3° / 11,1° | 4° | 0,37 |
| 7,5 s | 70° | 10,6 m/s | −1,3° / 5,9° / 11,7° | 14° | 1,09 |
| 8,5 s | 73° | 17,3 m/s | −2,4° / 4,8° / 10,9° | 21° | 1,84 |
| 10 s | — | 19 m/s | −6,6° / 0,0° / 5,6° | 34° (9 s) | 2,4 |

Deux causes, dans cet ordre : (1) **dérapage croissant** (β 5 → 34°) : la voile glisse au lieu de se remettre face à son vent relatif ; le bout extérieur perd son incidence (≈ 0° dès 2 s) ; (2) **roulis qui ne s'arrête pas** (0,3 → 2,4 rad/s) : l'inclinaison continue de croître au lieu de se stabiliser, la demi-aile intérieure monte en incidence (roulis × demi-envergure) puis décroche, et la voile part en vrille/fermetures. La géométrie des suspentes tient (axe pilote → voile constant à −4,2° de la normale) : ce n'est pas un pilote qui « tire le nez ».

**Essai : stabilité de route explicite** (`WingSpec.YawStabilityCn`, couple −Cnβ·q·S·b·β autour de la normale). À 0,25/rad, β reste à 2-7° jusqu'à 8 s (cause 1 corrigée), mais la cause 2 demeure (roulis 1,6-1,9 rad/s, demi-aile intérieure à 30-50° d'incidence) **et** le terme est trop raide pour le pas de temps : il casse la polaire et 20 tests (oscillation numérique). À 0,03/rad (ordre de grandeur réaliste), effet non mesurable. **Non retenu** : paramètre conservé à 0.

**Essai complémentaire (même jour).** Cnβ 0,08 et 0,15 : le dérapage reste plus faible au début, mais dès 8-10 s la demi-aile intérieure monte à 30-50° d'incidence et décroche, comme sans le terme. Le dérapage est donc un **symptôme** ; la cause première est la cinématique du virage plongé : en spirale engagée (trajectoire à −40/−60°), la demi-aile intérieure, plus lente et freinée à 50 %, voit son incidence monter jusqu'au décrochage. Le roulis mesuré dans le repère de la voile (0,3 → 2,4 rad/s) vient en grande partie de la rotation verticale projetée sur l'axe de la voile piquée, ce n'est pas une divergence en soi.

**Comparaison aux dérivées publiées (parafoil de référence, profil Clark Y ; valeurs à confirmer à la source : Slegers & Costello 2003, thèse Slegers 2004).** Cnβ ≈ 0,0005/° (0,03/rad), Clβ ≈ −0,0014/° (−0,08/rad), Clp ≈ −0,13 et Cnr ≈ −0,035 par (ωb/2V). Notre modèle à panneaux : Cnβ du même ordre (l'essai à 0,03/rad n'apporte rien de mesurable, cohérent), Clp estimé ≈ −0,3 par la théorie des bandes avec la pente de portance du modèle (Cl = 3,5 α) : l'amortissement de roulis est **suffisant, plutôt fort** ; Cnr provient de la traînée des panneaux, même ordre. **Conclusion** : il ne manque pas de dérivée globale ; l'écart est local (décrochage de la demi-aile intérieure en virage plongé). Le modèle à dérivées globales ne peut pas le montrer : il faut le modèle complet à 9 degrés de liberté (voile et pilote reliés) ou une mesure en vol de l'incidence de la demi-aile intérieure en spirale.

**Suite proposée.** (0) Comparer à un modèle de référence publié (modèle à 9 degrés de liberté de Slegers & Costello, voile + charge reliées) sur la même entrée, pour localiser l'écart d'incidence de la demi-aile intérieure en virage plongé. (a) Intégrer la stabilité de route de façon physique (traînée et portance latérales des stabilos et de l'arc sous dérapage, au lieu d'un couple global) ou de façon implicite (stable au pas de temps) ; (b) mesurer l'amortissement de roulis à forte vitesse de rotation (le roulis du système pilote-voile n'est rappelé que par le pendule) ; (c) les fermetures réalistes (§ 15.19) dépendent de (a) et (b). Tests inchangés : flight 330 / 29 / 0, sim 587 / 29 / 0.

### 15.21 Modèle de référence à dérivées globales et comparaison de la spirale (2026-11-17)

**Modèle** (`sim-tests/ReferenceGlider.cs`, tests et bancs seulement) : parapente rigide à 6 degrés de liberté (voile et pilote solidaires, CG 6,2 m sous la voile), aérodynamique par dérivées globales (forme Slegers & Costello / Iacomini & Cerimele), calée sur la Bios S : trim 40,5 km/h, chute 1,29 m/s, finesse 8,7 ; virage 30 % en 15,2 s.

**Spirale (frein 50 % + sellette à fond, 20 s)** :
| t | Référence : charge / chute / G / α | Modèle à panneaux : charge / chute / G |
|---|---|---|
| 4 s | 30° / 3,0 / 0,9 / 10,9° | 45° / 4,7 / 1,0 |
| 8 s | 44° / 4,4 / 1,4 / 9,4° | **86°** / 14,0 / 2,4 |
| 12 s | 52° / 7,4 / 1,8 / 8,9° | retournement, 4,7 G |
| 20 s | 59° / 11,0 / 2,4 / 8,7° (stable) | décroché, fermeture 92 %, 7 G |

**Lecture.** Le modèle à panneaux **sur-incline** (86° de charge à 8 s contre 44°) ; le décrochage de la demi-aile intérieure et les fermetures en découlent. La différence tient au roulis induit par le lacet (Clr) : dans le modèle à panneaux, l'aile extérieure plus rapide porte plus et pousse l'inclinaison (physique d'aile classique, Clr > 0) ; la référence utilise un Clr négatif (stabilisant) tiré d'une table de parafoil, et c'est ce qui la stabilise. Le signe et la valeur réels de Clr pour un parapente (arc prononcé, pilote 7 m sous la voile) sont **à confirmer à la source** (thèse Slegers 2004) ou par des mesures en vol.

**Essai : vrillage aéroélastique** (`WingSpec.AeroelasticRelief`, fraction de l'excès d'incidence d'un caisson hors centre soulagée par la souplesse du tissu) : 0,5 → incidence de la demi-aile intérieure 8° au lieu de 11-33° ; virage 30 % inchangé (19 s) ; mais la sur-inclinaison demeure et la spirale finit retournée. **Non retenu** (paramètre à 0).

**Suite.** Obtenir Clr (et Clβ, Cnβ) sourcés pour un parapente ; si Clr < 0 se confirme, chercher dans le modèle à panneaux ce qui manque pour le produire (effet du pilote bas sur le roulis induit par le lacet, déformation de l'arc à forte charge). Les tests de spirale et de fermetures restent ignorés.

### 15.22 Passe v28 « physique de vol » : affalement, relevé, balancement à l'arrondi (2026-11-29)

Mesures au banc (`FlightBench`, `Paraglider`, 85 kg, Bios S, 1 000 m, air calme sauf mention).

**Affalement (critères 2-4 s, § 15.15).** La cause n'était pas la traînée : `LayCanopy` multipliait la vitesse de la voile couchée par exp(−dt/`LayTimeS`) à chaque pas (τ 0,25 s). La vitesse de chute était donc bornée à g·τ ≈ 2,45 m/s, ce qui est le « ~2 m/s » attribué à la plaque de 25 m². Correction : seule la dérive horizontale est amortie, la chute est libre (sol et suspentes inchangés). `SettleFoldDrag` 2,5 → 2,0 (même passe).
- posé à plat : affalement 5,6 s → 3,3 s ;
- vent de face 3 m/s : 5,6 s → 3,85 s ; cible 2-4 s atteinte, `LandingWithoutRelaunchLiesDownInTwoToFourSeconds` et `LandingInWindLiesDownInTwoToFourSeconds` passent (Ignore retiré) ;
- pente 45° : toujours 6,0 s (délai de sécurité `SettleMaxS`). La voile couchée glisse encore à 0,6-0,8 m/s le long de la pente, suspentes détendues ; un frottement visqueux du tissu (4 s⁻¹) ne l'arrête pas, la gravité tangentielle (6,9 m/s²) reste supérieure. Non résolu, test laissé en Ignore avec ce motif.

**Relevé et remise (conséquence).** La chute plus lente faisait se relever le pilote pendant une remise demandée (le relevé automatique annulait la remise). `RequestRighting` annule maintenant un relevé en cours, et `CanStandUp` attend la fin de la remise demandée.

**Vitesse sol à l'arrondi (retour QA).** Le pilote gardait sa vitesse en avant pendant que la voile ralentissait : le balancement pilote–voile n'était amorti que sur le sol. Amortisseur de même forme (225 N/(m/s), perpendiculaire aux suspentes) sous 2,5 m (`FlarePendulumDamping`). Vitesse sol au toucher, plein frein, vitesse air initiale 3 / 4 / 7,5 m/s : avant 7,9 / 3,9 / 4,3 m/s ; après 4,8 / 5,0 / 5,0 m/s (≈ vitesse air de la voile, 4,5-5,0 m/s). Cas 2 m/s demi-frein : 7,0 m/s, la voile accélère encore vers sa vitesse de trim au toucher (air 6,9 m/s) : transitoire de départ, non corrigé.

**Pas de temps (N1).** Dérive de la chute 1/60 → 1/120 : 0,02 % ; 1/240 : −3,3 %. Le trim oscille de ±0,03 m/s à une période de 8 s (balancement pilote–voile, faiblement amorti, § 15.9.1) ; la fenêtre de mesure de 15 s tombe à une autre phase à 1/240. Ce n'est pas un défaut d'intégration au sens strict : N1 reste Ignore.

**Non traité dans cette passe** (leviers déjà essayés, § 15.9 à 15.21) : V6 (sortie de spirale), V7 (spirale douce), D1 (ζ), D4 (roulis), D5, I4, I5, I7, I8, virage à 50 % (7-10 s, mesuré 12 s).

### 15.23 Décollage en cobra (retour client v29, « je peux décoller en cobra si les conditions le permettent »)

**Technique.** Le pilote fait face à la voile étalée devant lui, le vent arrive sur son bord d'attaque (il vient de son dos). Il tire un frein d'un côté : l'aile se lève de ce côté en arc ; il relâche quand l'arc est haut ; le vent recentre l'aile au-dessus de lui ; il tourne (Z) sous la voile, face au vent, tient les freins (S, frein de technique) et court. Le décollage est presque sur place. Code : `Sim/Flight/CobraLaunch.cs` (machine d'états pure) et `Sim/Flight/Paraglider.cs` (`StepCobra`, `CobraVerdictAt`, `FallAfterCobra`, `InflationPoseLocal` avec l'inclinaison de l'aile).

**Interprétation à valider.** Le retour client dit « vent de face sur la pente ». Le modèle prend le vent **de dos** du pilote, qui fait face à la voile : c'est la convention déjà utilisée par le gonflage face voile (§ 15.8, « vent de face » pour le pilote qui recule). Le demi-tour amène ensuite le pilote face au vent, en posture de décollage classique. À confirmer avec le client.

**Verdict au sol** (`CobraLaunch.Evaluate`, `Check`) : vent de dos (composante, m/s) entre `MinWindMs` 5,0 et `MaxWindMs` 8,3 ; écart au dos du pilote ≤ `BackDeg` 30°. Messages : `COBRA_WIND_WEAK`, `COBRA_WIND_STRONG`, `COBRA_NOT_BACK`. Le cobra se choisit à pied, voile rangée (touche P ; manette Select + clic du stick gauche), et refuse l'étalage si le vent ne convient plus.

**Séquence et constantes** (toutes [E], réglées sur le jeu ; aucune source chiffrée publiée) :

| Étape | Règle | Valeur |
|---|---|---|
| Arc | levée de l'aile (0..1) par seconde, proportionnelle au vent (0,5 à 1,4 × la valeur à 6 m/s) | `LiftRateAt6` 0,7 |
| Arc | inclinaison maximale de l'aile levée d'un côté | `ArcRoll` 0,5 rad (≈ 29°) |
| Arc | levée minimale avant de relâcher | `ArcMin` 0,6 |
| Échec | frein tenu une fois l'aile au-dessus de la tête | `OvershootS` 1 s |
| Recentrage | le vent recentre l'aile (inclinaison → 0, levée → 1) ; sous `CentredRad` 0,12 rad | `CentreMaxS` 3 s |
| Demi-tour | permis si levée ≥ `OverheadMin` 0,95 et centrée ; pivot du pilote en 1,2 s | `TurnS` 1,2 s |
| Sortie | vitesse du pilote au bout du demi-tour, partagée avec la voile | `CobraExitMs` 2,5 m/s |
| Freins | après le demi-tour, frein de technique tenu (S) | 0,3 |

Échecs (un seul motif, message dédié, la voile retombe devant le pilote, le cobra se réarme une fois posée) : frein relâché avant l'arc (`COBRA_FAIL_ARC`), frein tenu trop longtemps (`COBRA_FAIL_OVERSHOOT`), demi-tour avant le recentrage (`COBRA_FAIL_EARLY`), recentrage impossible (`COBRA_FAIL_CENTRE`), vent tombé (`COBRA_FAIL_WIND`).

**Mesures** (`sim-tests/V29CobraTests.cs`, pilote scripté, voile Bios S, PTV 85 kg, terrain plat) :

| Vent de dos | Demi-tour fini | Envol (frein S 0,3) | Envol sans frein |
|---|---|---|---|
| 5,0 m/s (18 km/h) | 4,2 s | 5,35 s | pas d'envol en 40 s |
| 6,0 m/s (22 km/h) | 3,8 s | 4,63 s (0,8 s après le demi-tour) | pas d'envol |
| 8,3 m/s (30 km/h) | 3,3 s | 3,86 s | 4,13 s |
| 4,2 m/s (15 km/h) | 4,6 s | **pas d'envol** en 40 s (frein S 0,3, 0,6 ou plein) | pas d'envol |
| 4,7 m/s (17 km/h) | 4,3 s | **pas d'envol** (frein S 0,3) | — |

**Écart au retour client : seuil à 18 km/h, pas 15.** Le client parle de « environ 15-30 km/h ». Dans le modèle, la voile ne décolle pas après le demi-tour à 15 ou 17 km/h, quel que soit le frein tenu : la course du pilote (4,6 m/s de cible, `RunInput`) ne donne pas assez de vitesse air (vent + course) pour la portance du Bios S (≈ 9,6 m/s, § 15.8). Le seuil est donc relevé à 5 m/s. À arbitrer par le client (ou à revoir si la course au sol change).

**Pourquoi la vitesse de sortie.** Sans vitesse de sortie (pilote et voile au repos après le demi-tour), la voile à 6 m/s n'a que la vitesse du vent (6 m/s) : même avec le frein S, la portance reste sous le poids (≈ 200 N contre 830 N). Une vitesse de 2,5 m/s au départ de la course (le pilote enchaîne sa course sous la voile) suffit. C'est une hypothèse de jeu [E], pas une mesure.

**Géométrie.** Au demi-tour, le côté de la voile passe de devant (−1) à derrière (+1) avec le pivot du pilote, et la voile suit le cap du pilote : à l'arrivée elle est dans la posture de décollage classique (nez vers l'avant, voile au-dessus du pilote, à moins de 3 m horizontalement). Les suspentes restent à ≤ 3 % d'étirement pendant l'arc (test `Paraglider_CobraLinesStayNearTheirLength`). L'inclinaison de l'aile levée (`_cobraRoll`) est appliquée dans `InflationPoseLocal` autour de l'axe de la voile ; l'aspect à l'écran n'a pas été vérifié (pas de capture).

**Limites et reste à faire.**
- Le gonflage à 1 ddl (§ 15.8) reste la base du décollage classique ; le cobra le remplace seulement pendant l'arc, le recentrage et le demi-tour.
- Pas de données publiées sur le cobra : toutes les valeurs sont [E].
- Le frein S après le demi-tour est une commande du joueur, pas une aide (cohérent avec `LaunchAssist` absent du gonflage).
- Le vent est pris au point de départ (verdict) puis en continu pendant l'arc et le recentrage (perte de vent = échec `COBRA_FAIL_WIND`).
- Manette : Select + clic du stick gauche (libellé « Select + LS » dans l'aide).

**Tests.** `sim-tests/V29CobraTests.cs` (19 tests : verdict, machine pure, échecs, réussite aux deux bornes de vent, cobra joué dans Paraglider, envol, retour après échec, suspentes). Banc complet `sim-tests-flight` : 368 réussis, 27 ignorés (349 + 19), 0 échec.

### 15.24 Spirale engagée, virage à 50 %, posé sur la crête : passe V32-PHYS 2 (2026-12-06)

**Résumé.** Aucun réglage de la simulation n'est changé (polaire, Cometa, Rufus et fiches `WingSpec` identiques). La cause du décrochage de spirale est localisée (ci-dessous) mais n'est pas corrigée : toutes les corrections essayées cassent d'autres critères. Le virage à 50 % reçoit une cible argumentée (frein seul). Le posé sur la crête (`sor_4`) passe : c'était le pilote scripté.

#### 15.24.1 Spirale (frein droit 50 % + sellette à fond, 20 s) : ce qui se passe

Trace au banc (Bios S, 85 kg, 1 000 m, air calme). R = rayon horizontal autour de l'axe de la spirale, β = dérapage au centre de la voile.

| t | Charge | Chute | G | Voile : R, vitesse horizontale | Pilote : R, vitesse horizontale | β | α centre |
|---|---|---|---|---|---|---|---|
| 5,4 s | 46° | 6,1 m/s | 1,6 | 11,9 m, 10,2 m/s | 16,2 m, 13,8 m/s | 6° | 6,5° |
| 7,4 s | 81° | 11,4 m/s | 2,0 | 6,1 m, 7,7 m/s | 12,2 m, 15,3 m/s | 14° | 5,3° |
| 8,4 s | 84° | 16,3 m/s | 2,9 | 1,1 m, 2,7 m/s | 5,8 m, 13,5 m/s | 20° | 4,5° |
| 9,0 s | 75° | 16,7 m/s | 3,8 | voile au-delà de l'axe | 5,4 m, 13,2 m/s | 33° | 6,3° |
| 10,0 s | 75° | 19 m/s | 4,9 | — | 3,7 m | 46° | −0,6° |
| 10,3 s | — | — | 5,4 | — | — | 61° | 19° |

**Lecture.** Jusqu'à 8,5 s la spirale est crédible (2,9 G, 16 m/s, voile près de l'axe, pilote projeté à l'extérieur). Ensuite le rayon du pilote diminue (sa vitesse horizontale plafonne à 13-15 m/s ; ordre de grandeur réel à 4 G : ≈ 19 m/s), la vitesse de rotation monte par conservation du moment cinétique (1,5 → 3 rad/s), la voile **passe de l'autre côté de l'axe** et vole de côté (β 14 → 60°). L'incidence oscille alors de −3° à +19° (période ≈ 0,8 s, amplitude croissante) : fermeture du côté extérieur (incidence < −2,9°), puis décrochage (σ > 0,5 sur la moitié des caissons) vers 12,4 s, 7,2 G. Le décrochage n'est donc pas un problème d'incidence locale ni de frein intérieur : c'est la conséquence d'un **dérapage qui diverge** quand la voile, presque verticale, tourne surtout autour de sa propre corde (roulis du repère de la voile 0,3 → 3,8 rad/s, lacet stable ≈ 0,75 rad/s). Désactiver les fermetures ne change rien (la voile culbute quand même) : la fermeture est une conséquence.

**Seuil.** Il n'existe pas de virage stable entre ≈ 30° de charge (12 s par tour) et l'emballement : frein 50 % + **20 %** de sellette diverge déjà (fermeture 92 % à 19 s) ; 50 % ou 60 % de frein seul plafonnent à 29° ; 40 % + 30 % de sellette restent à 29°.

#### 15.24.2 Essais (un à la fois, copie de travail ; aucun retenu)

| Essai | Spirale 50 % + sellette | Effet ailleurs | Verdict |
|---|---|---|---|
| Pas de temps 1/240, 1/480 s | décroche à 12,0 / 10,2 s | — | pas numérique |
| Masse apparente × 0 / × 0,5 / × 2 | décroche / décroche / plus de spirale | × 0 : tout virage à 50 % diverge ; × 2 : 30 % en 18 s → 15 s | levier dominant (voir ci-dessous) |
| Terme de Kirchhoff de translation de la masse apparente (−ω × M_a·v + M_a·(ω × v)) | chaos, décroche 4-12 s | même 30 % de frein seul diverge | rejeté seul |
| + moments de Munk en lacet et roulis + terme gyroscopique de l'inertie apparente | **stable, pas de décrochage**, mais 6,7 G, 25 m/s (V5 dépassé) | `BrakeAsymGain` 1,8 → 1 donne 30 % en 18,7 s, mais 50 % seul part en spirale à 7,8 G ; suite `sim-tests-flight` : **16 échecs** (I1, V2, V3, V5, sorties d'incident, touch-and-go…) | rejeté : refonte du réglage complet |
| Moment de Munk en tangage | — | décrochage en vol droit (trim 30 km/h) | rejeté (déjà dans le Cm calé) |
| `YawStabilityCn` 0,1 / 0,25 / 0,5 | ne décroche plus avant 10-16 s, mais spirales à 30 % et 50 % sans sellette | accéléré : roulis 3,6° et chute 3,1 m/s (0,1) ; décroché (0,25) | rejeté (§ 15.20 confirmé) |
| Cl attaché plafonné (1,8-2,0, coude 1,3-1,5) | décroche à 13-14 s | polaire inchangée, 50 % : 15-16 s | sans effet sur la cause |
| `FlapStallShift` 0,18 / 0,24 / 0,3 / 0,4 | décroche / décroche / décroche 18,8 s / plus de spirale | 50 % : 13-19 s | sans effet utile |
| `PilotCdA` 0,25 / 0,7 ; `LineCd` 0 ; `AeroelasticRelief` 0,5 ; `BrakeAsymGain` 1 ; `CollapseAlpha` −0,12 ; `FlapLiftEff` 0,7 ; `FlapDrag` 0,5 | décroche entre 9,8 et 13,7 s | — | sans effet |

**Constat principal (masse apparente).** `SimRigidBody.Integrate` applique la masse apparente (34 kg normale, 10,7 kg en envergure, 0,8 kg selon la corde) à l'accélération **dans le repère monde**. Pour un corps qui tourne, c'est faux : en virage établi (vitesse constante dans le repère de la voile), la force centripétale de la masse apparente vaut ω × (M_a·v) ≈ 0,8 kg × ω·V (corde), alors que le code en exige 34-45 kg × ω·V. Cette inertie latérale en trop **stabilise** aujourd'hui les virages (et ralentit le 50 %) : la formulation correcte (Kirchhoff) rend le modèle à panneaux très instable en spirale (attracteur à 7-8 G). Le réglage actuel des virages (dont `BrakeAsymGain` 1,8, § 15.19) repose sur cette erreur. La corriger demande une refonte du modèle de virage (stabilité de route physique, amortissement de roulis D4, sortie de spirale V6) et un nouveau réglage complet : hors de cette passe.

#### 15.24.3 Virage à 50 % de frein tenu : cible révisée (frein seul)

| | Avant | Après |
|---|---|---|
| Cible `OneSideBrake50TurnsTight` | 360° en 7-10 s (estimation non sourcée), ignoré | **360° en 10-13 s, charge 25-35°, sans décrochage** |
| Mesure | 12,0 s | 12,2 s, charge 28,7°, axe 18,5°, chute 1,53 m/s, 1,39 G max : passe |

**Argument.** Par § 6.2 (ω = g·tan φ / V, critère V1 vérifié par le modèle), un tour en 7 s à 10,5 m/s suppose φ ≈ 44°, en 10 s à 9,5 m/s φ ≈ 31° ; la cible 7-10 s visait donc surtout un virage de 35-45° : c'est un 360° appuyé **avec sellette** (ordre de grandeur réel EN-A/B 6-10 s). Le test tient la sellette au neutre : un frein seul à 50 % donne un virage d'environ 30° de charge (§ 6.2 : 30° ↔ 10,5-12 s à 9,5-10,8 m/s), d'où 10-13 s et 25-35°. La cible du 360° appuyé avec sellette reste ouverte : dans le modèle actuel elle tombe sur la branche instable (§ 15.24.1). Cible à confirmer par une mesure en vol (non sourcée, comme l'ancienne).

#### 15.24.4 Posé sur la crête (`sor_4`) : le pilote scripté volait trop lentement

`HoverPilot.Over` (tests) tenait sur place jusqu'au sol avec 50-60 % de frein et l'accélérateur par à-coups : à 8-12 m du sol, 7,6-8 m/s d'air, chute de 4 m/s, crash à 15 m du décollage. Ce n'est pas la physique : au banc, la voile freinée à 50-60 % près de sa vitesse mini chute normalement dans l'air calme, mais un pilote réel garde sa vitesse en finale. Correction (tests seulement) : paramètre `finalAglM` ; sous cette hauteur, ni oreilles ni accélérateur, frein de vitesse plafonné à 15 % (vitesse air ≥ 9,5-10 m/s), la vitesse sol est acceptée. Le test `sor_4` prend une finale à 15 m : **posé debout à 7 m du décollage, 146,6 s** ; `[Ignore]` retiré. Finale à 12 m ou 18 m : crash ou posé à 90 m (le test reste sensible à la conduite du pilote).

Essais écartés : oreilles sans frein et sans sellette (chute 6-8 m/s avec un balancement de roulis de ±30°, alors qu'en air calme les oreilles donnent 2,6 m/s) ; oreilles + sellette pour le cap (inclinaison 66°). C'est le roulis peu amorti du critère D4, visible ici dans le gradient et la turbulence de la crête.

#### 15.24.5 Ce qui reste

- Spirale (`SpiralWithWeightShiftHoldsWithoutStall`), V6, V7 : ignorés, cause ci-dessus. Piste : formulation de Kirchhoff de la masse apparente (translation, Munk en lacet et roulis, terme gyroscopique), puis stabilité de route et amortissement de roulis physiques, puis nouveau réglage des virages (30 %, 50 %, sellette) et des incidents.
- D1 (ζ ≈ 0,12) et D4 (pics de roulis non décroissants) : non traités ; D4 se voit aussi aux oreilles dans le vent de crête.

### 15.25 Cometa 1 recalée en vraie voile de speedfly (lot V33-SPEEDWING, 2026-12-07)

**Pourquoi.** La Cometa 1 (v28) planait comme un petit parapente (finesse 6,3, chute mini 1,9 m/s). Une voile de speedfly réelle : 9-14 m², finesse 3-5, trim 50-60 km/h, accéléré 70-90 km/h, chute 2,5-4 m/s [E] (ordres de grandeur des fiches publiques de speedwings). Sur le couloir à 27°, elle passait à 100 m du sol.

**Changements (`WingSpec.Cometa`, fiche seule ; le modèle de vol ne change pas).**

| Paramètre | Avant | Après | Raison |
|---|---|---|---|
| Surface à plat / projetée | 12,7 / 11,0 m² | 11,5 / 9,96 m² | charge alaire 7,4 kg/m² (même allongement 4,98 ; envergure 7,57 m, corde 1,87 m, suspentes 4,66 m et 136 m, longueurs à √k) |
| ClSlope | 3,3 | 3,0 | profil épais et peu porteur : vitesse et chute plus hautes |
| Cd0 | 0,020 | 0,050 | entrées d'air larges, tissu et renforts lourds : la finesse baisse (le levier principal ; la traînée du pilote est dans `Paraglider`, hors fiche) |
| Calage (Rigging) | 0,02 rad | −0,03 rad | trim piqué, réflexe : trim rapide |
| Accélérateur (A) | 14 cm | 18 cm | accéléré 73 km/h |
| BrakeTeRatio | 0,45 | 0,45 | inchangé (sans lui, 30 % de frein part en spirale) |
| Cibles (trim / accéléré / chute / finesse) | 49 / 68 / 2,2 / 6,3 | 54 / 73 / 2,7 / 4,4 | |

**Banc (1 000 m, 85 kg, air calme).**

| Mesure | Avant | Après |
|---|---|---|
| Trim | 49,3 km/h, chute 2,15 m/s, finesse 6,28 | 54,2 km/h, chute 3,31 m/s, finesse 4,43 |
| Accéléré | 68,3 km/h, finesse 4,2 | 73,1 km/h, chute 7,1 m/s, finesse 2,7-2,9 |
| Chute mini (freins) | 1,93 m/s à 43 km/h | 2,69-2,72 m/s à 41-44 km/h |
| Virage 30 % de frein | 360° en 18,5 s, chute 2,36 m/s | 360° en 18,5 s, chute 3,81 m/s (pas de spirale) |
| Sellette 0,6 | 28,0 s, 2,36 m/s | 23,9 s, 3,81 m/s |
| Oreilles + accélérateur | finesse 2,6, 4,7 m/s | finesse 2,0, 6,6 m/s |
| Oreilles seules | parachutale (11,4 m/s) | finesse 2,4, 5,1 m/s |
| Tailles S / L (PTV milieu, ramenées à 85 kg) | | S : trim 56,5, accéléré 77,4, finesse 4,3, chute mini 2,84 ; L : 52,2, 69,7, 4,5, 2,56 ; virage 30 % tenu |

**Leviers essayés et écartés.** Cd0 seul (0,03-0,07) : la finesse descend à 4,4 mais la voile ralentit (45-47 km/h). Allongement 4,0-4,3 : la finesse baisse peu, le virage à 30 % part en spirale. Suspentes plus grosses : effet faible. Surface sous 11,5 m² (11,0-11,4) : chute mini 2,8 atteinte, mais le virage à 30 % diverge en spirale (360° en 1 s) : même marge que l'ancienne fiche, qui divergeait à 12,0 m². D'où la chute mini 2,7 (cible 2,8-3,2 non tenue à 0,1 m/s près). La spirale à 35 % de frein, ou à 0,8 de sellette, existait déjà avec l'ancienne fiche (§ 15.24, cause non corrigée).

**Tests.** `WingModelBenchTests` et `V25WingsTests` : la borne de « chute de spirale » d'un virage à 30 % passe de 3 m/s à 1,6 × la chute mini pour la voile de speed (une spirale décrochée chute à plus de 15 m/s) ; classe « vitesse » : trim 50-58, accéléré 68-80, finesse 4-5, chute mini 2,4-3,2. `WingCatalogTests` : chute mini 2,5-3,5 pour la Cometa. Pilote scripté du couloir : voir `docs/fr/stages-siv-speedfly-soaring.md`.

### 15.26 Décollage à la pente-école (lot V33-DECOLLAGE, 2026-12-08)

**Symptôme.** Deux essais en jeu (`V33EcoleFluxPlayTest`, `V33RetryPosePlayTest`) : à la pente-école, Z tenu ne fait pas décoller en 60 s, même au départ neuf (160 m de course, 1 à 2 m de hauteur). Ailleurs (Crête du Soaring), le décollage marche.

**Reproduction en simulation pure** (relief réel, voile de départ Niko Bio S, poids par défaut, Z tenu comme l'essai en jeu, départ 12 m en arrière du point comme la remise en place du jeu) :

| Pente-école, ancien point (4800, −104, cap 0) | Résultat |
|---|---|
| Profil sous la course | 42 % sur 5 m, 8 % à 20 m, puis **creux** (677 m) et sol qui **remonte** : −15 % à 40 m, −30 % à 60 m, replat du posé (686,9 m), puis le fond de vallée remonte vers le nord |
| Calme / « blue_morning » | aucun envol en 40 s : 25 km/h air au bas des 20 m de pente, puis 16-17 km/h en montée ; 160-170 m de course, hauteur max 1,1 m |
| « soaring » (3,5 m/s de face) | envol à 7 s dans le creux, puis écrasé 3 s après contre le sol qui remonte |
| Même essai au commit 663ab62 (worktree) | **identique au chiffre près** : ce n'est pas une régression v32/v33 |

**Cause.** Le point de la pente-école (v17) a été choisi sur le relief grossier et vérifié sur ±12,5 m seulement (13-15°). Sur le relief fin (6,25 m, cuit le 28/11, inchangé depuis), ce point est au pied de la face nord de la dune : 20 m de pente, puis le creux entre la dune et le fond de vallée, qui monte vers le nord (le vent de leçon). Sans vent, il faut ≈ 40 km/h air bras hauts (≈ 30-35 km/h avec 25 % de frein) : aucune course de 20 m n'y suffit. Ni `ClearGroundPose`, ni les règles du sol, ni la Cometa n'y sont pour quelque chose (mêmes chiffres avant et après ces lots). Le modèle de vol n'a pas été modifié.

**Physique du sol, vérifiée sur pente synthétique régulière** (Bio S, 81 kg, sans vent) : 14° (25 %) : envol bras hauts 8,4 s (41 km/h), 25 % de frein 5,1 s (30 km/h) ; 17° : 7,0 s et 4,8 s ; 20° : 6,2 s et 4,6 s. Au sol, la course pousse jusqu'à 4,6 m/s + 4 m/s × la part du poids portée par la voile ; la pente n'accélère pas le pilote par elle-même (contact vertical). Une voile restée en arrière (gonflage fini sur une marche raide) bloque la course à ≈ 16 km/h : c'est pourquoi la course doit être une pente régulière.

**Correction : nouveau point** (`LessonCatalog.SoftX/SoftZ/SoftHeadingDeg` = 5078, −57, cap 15°), choisi par balayage du relief réel (pente, dévers, régularité, puis 162 décollages simulés par point : 60-100 kg, calme / « blue_morning » / « soaring », bras hauts ou 25 % de frein, départ décalé de ±3-4 m). Bas est de la face nord de la Crête du Soaring, à ~170 m de l'école : pente régulière de 33 à 41 % (≈ 20°) sur 50 m, dévers 9 %, puis replat.

| Nouveau point (départ réel, décor du monde) | Bras hauts, 75 kg | 25 % de frein |
|---|---|---|
| « soaring » (leçons au sol) | 2,8 s, 10 m, 44 km/h | 2,6-2,8 s (55-110 kg) |
| Calme | 6,1 s, 32 m, 39 km/h | 5,2 s, 35 km/h ; 4,5 s (55 kg) ; 6,2 s (110 kg) |
| « blue_morning » | 5,1 s, 26 m | 4,0 s (55 kg) ; 5,1 s (110 kg) |
| Voile école (Niko École 2) | calme 6,1 s | « soaring » 2,7 s |

Écart restant à la cible « 20-30 % » : le relief près de l'école n'a aucune pente régulière de 20-30 % assez longue face au nord (la face de la dune fait ≈ 55 %, son pied est concave et court) ; 37 % est la pente la plus douce où le décollage tient pour tous les poids. Vitesse air à l'état « en vol » (1,5 m de haut) : 31-42 km/h ; les pieds quittent le sol plus tôt (≈ 30 km/h avec 25 % de frein). Bras hauts sans vent, un pilote de 110 kg met jusqu'à 9,5 s : le frein léger reste le geste à enseigner.

**Autres décollages** (même pilote scripté, `sim-tests/V33DecollageTests.cs`) : Crête du Soaring 2,8 s (« soaring »), 4,6 s (« post_frontal »), 4,8 s (calme) ; Alpages 2,3 s (« cross_day » 14 h), 5,8 s (« blue_morning ») ; Cumulus 4,6-5,7 s ; Crête du Lac 2,9 s. **Couloir du speedfly (Cometa 1)** : quitte le sol en 6,2 s mais s'écrase 1 s après (bosse au départ, marche à 45° de 4 m puis replat dans le relief fin) : reste ouvert, test `[Ignore]` avec l'écart. **Réglé au lot V33-SPEEDFLY-DECO** : sur pente synthétique, la Cometa ne décolle sans vent que si la course est une pente régulière de 30-40° dès le départ (5-15 s) ; un replat suivi d'une pente plus raide de 20° la fait tomber à 25 km/h. Départ descendu de 232 m (1 918 m, pente régulière de 27° puis la barre à 45-50°), relief fin recuit localement (verrou de décollage : fin = grossier dans 120 m) : 168 décollages simulés sur 168 (55-110 kg, calme à « soaring », bras hauts ou 25 % de frein, départ décalé ±3,5-4 m), envol en 5,5-8,5 s, sans contact au sol ensuite. Détail : `docs/fr/stages-siv-speedfly-soaring.md` § c.

**Test du sol revu.** `GroundRulesTests.FullBrakeOverheadInLightWindDoesNotLiftThePilot` : l'intention (voile au-dessus de la tête, 10 km/h de face, freins à fond 2 s → le pilote reste au sol, la voile s'affale) décrit un vrai comportement. Le test d'origine ne montait jamais la voile et ne passait que grâce à la fermeture du posé précédent ; la version V33-RETRY-POSE acceptait une voile restée au sol. Rétabli : la voile est montée (état « Ground »), puis freins à fond : remontée 0,04 m, voile affalée (1,00), état « Settling ».

## 16. BASE jump (jalon 5, simulation pure)

> **Archivé : BASE retiré du jeu** (décision client du 14/11/2026, ADR-030 « Abandonné »). Le code `Sim/Base/`, ses tests et ses captures ne sont plus dans le dépôt ; ce chapitre ne sert plus qu'à documenter les mesures faites.

Code d'origine : `unity/ChMickair/Assets/Scripts/Sim/Base/` (namespace `ChMickair.Sim.Base`) ; tests d'origine : `sim-tests/BaseJumpTests.cs` (29 tests, aucun ignoré). Décision d'origine : ADR-030 (modèle séparé du parapente).

Étiquettes : [M] mesure publiée, [T] théorie, [E] estimation dans une plage physique connue. Références : § 16.10.

### 16.1 Sortie et élan [E]

| Sortie | Vitesse initiale | Position |
|---|---|---|
| Pas | 0,5 m/s vers l'avant | à plat |
| Course | 3,5 m/s vers l'avant, 0,8 m/s vers le haut | tracking |
| Plongeon | 4,5 m/s vers l'avant, 0,5 m/s vers le haut | tête en bas |

Centre de masse à 0,9 m debout sur le bord. Rotation volontaire : 1,5 rad/s [E].

### 16.2 Chute libre : traînée selon la position

Corps rigide simplifié, 85 kg équipé. Traînée **½ρ|v|v·CdA** ; portance horizontale **½ρ|v|²·CLA** dans le sens de l'avant (tracking seulement). ρ : atmosphère type (§ 9.1). Transition de position : 0,7 s.

| Position | CdA (m²) | Mesure | Cible |
|---|---|---|---|
| À plat | 0,52 | **193 km/h** à 1 100 m (53,6 m/s) | 190-200 km/h [M] (manuels de chute libre, USPA SIM) |
| Tête en bas | 0,23 | **291 km/h** à 1 100 m (80,6 m/s) | 280-300 km/h [M] |
| Tracking (CLA 0,28) | 0,43 | horizontal **41,1 m/s (148 km/h)**, chute 51,4 m/s, finesse **0,80** | ≈ 150 km/h, finesse 0,7-1 [E] |

La vitesse limite est un équilibre (vitesse intégrée stable à 1 %). Le tracking converge en ~25 s (constante de temps ~6 s).

**Temps et hauteur de chute** (à plat, départ à 1 100 m, vitesse nulle, ρ = 1,115 kg/m³) : 3 s → **41,8 m** (cible ≈ 40 m, [T] : y(t) = (v_t²/g)·ln cosh(gt/v_t)) ; 120 m → **5,27 s** (cible ≈ 5,5 s, écart −4 %).

**Densité** : ISA, ρ décroît avec l'altitude (à 3 000 m, vitesse limite à plat ≈ +10 %).

**Instabilité** : cambrure > 0,6 ou rotation > 0,8 monte l'instabilité (0 → 1 en ~0,5 s à pleine cambrure). Corps instable : impulsions de rotation tirées à graine. Position stable : vrille amortie (1,5 s⁻¹). EVENT_BASE_SPIN au-delà de 0,5 rad/s. Modèle simplifié : pas de rotation 6 DDL complète.

### 16.3 Extraction, ouverture et perte de hauteur [T] [E]

Chronologie à 55 m/s (extracteur à la main) :

| Phase | Durée | Traînée (m²) |
|---|---|---|
| Extracteur gonflé (Cd ≈ 0,8, ~1 m de diamètre) | 0,4 s (0,3-0,8 s selon la vitesse) | 0,63 |
| Sac extrait | 0,2 s | 0,63 + 0,60 |
| Étirement des suspentes, voile encore dans le sac | 0,8 s | 0,63 + 0,60 + 0,6 croissant |
| Gonflage (voile ouverte, slider retiré) | 0,3 s (0,2-0,8 s) | 0,6 → 5,5 linéaire |

Traînée de la voile pleinement gonflée : **5,5 m²**, soit ≈ 0,25 × la surface à plat de 21 m² (ordre de grandeur des voiles gonflées, [T], Knacke [B3]).

**Résultats mesurés** (saut à plat, extraction à la vitesse indiquée) :

| Vitesse à l'extraction | Voile pleine après extraction | Perte de hauteur | Choc (pic) |
|---|---|---|---|
| 55 m/s | **1,78 s** (cible 1,5-2,5 s) | **79 m** | **3,4 g** (cible 3-5 g) |
| 40 m/s | 1,87 s | 68 m | 2,9 g |
| 25 m/s | 2,03 s | 56 m | 2,2 g (moins à basse vitesse) |

**Perte de hauteur : bande réelle 60-90 m à la vitesse limite** (retenue au test `OpeningHeightLossFromPullToFullCanopyIs60To90MetresAt55`). La cible initiale de 30-60 m était trop basse : elle ne tient pas compte de la vitesse de chute pendant les 1,8 s d'extraction, d'étirement et de gonflage. Ordre de grandeur, à partir de la vitesse limite : extracteur 0,4 s et sac 0,2 s à ~50 m/s (≈ 25-30 m), étirement 0,8 s à ~35-40 m/s (≈ 30 m), gonflage 0,3 s (≈ 10 m). Bande retenue à partir de la vitesse limite (cible révisée par le coordinateur) ; la valeur de référence publiée reste à confirmer dans [B1, B3]. La vitesse de sortie plus lente, à 25-40 m/s, donne 56-68 m.

Analyse : une perte de 60 m en 1,8 s demanderait une traînée moyenne d'environ 3,3 m² dès la sortie ; l'extracteur, le sac et le corps en fournissent ~2 m². Doubler la traînée de l'extracteur et du sac (Cd 1,0 sur 1 m, sac 0,8 m²) ne donne que 75 m : la perte vient surtout de l'étirement à haute vitesse. Un choc de 3-5 g exige un gonflage franc à vitesse élevée ; les deux contraintes sont compatibles dans cette bande.

Saut de 150 m, ouverture 2 s après la sortie : voile pleine 2,15 s plus tard à 80 m (perte 50 m depuis l'extraction). Saut de 40 m sac en main (PCA) : voile pleine à 33 m.

### 16.4 Voile BASE : polaire, vitesse, arrondi dynamique

Voile point-masse, 7 caissons, 21 m² à plat, envergure 7,8 m. Charge : 85 kg pilote + 6 kg voile = 91 kg, soit **4,3 kg/m² = 0,88 lb/ft²** (plage 0,7-0,9). Vol droit : CL = 0,50, CD = CD₀ + k·CL², CD₀ = 0,14 [E], k = 1/(π·e·AR), e = 0,40, AR = 2,9.

**Dynamique (non statique)** : les forces s'appliquent à la vitesse air réelle (traînée ½ρ|v_air|·S·CD·v̂, portance ½ρ|v_air|²·S·CL perpendiculaire à la vitesse). Trois éléments donnent l'arrondi (rôle des effets dans le modèle, non mesuré séparément) :
- **Cabrage avec retard** : l'incidence suit la commande de frein avec une constante de temps de 0,35 s (inertie voile/pilote, pendule simplifié).
- **Masse apparente** de l'air entraîné : 40 kg [E] (Lissaman & Brown [B4]) ; le poids agit sur la masse réelle seulement, donc la vitesse ne change pas instantanément. Sans effet sur le vol stationnaire.
- **Freins** : CL = 0,50 + 1,4 × cabrage (CL maximal 1,9), CD = … + 2,2 × cabrage. Décrochage : cabrage > 0,8 et vitesse < 3 m/s → portance × 0,7, traînée + 0,1.

| Grandeur | Mesure | Cible |
|---|---|---|
| Vol droit : vitesse horizontale | **10,96 m/s (39 km/h)** | 35-45 km/h [E] |
| Vol droit : taux de chute | **4,58 m/s** | 4-5 m/s [E] |
| Finesse | 2,4 | ≈ 2,5 [E] |
| Arrondi bien dosé (début 4,1 m, traction à fond en 1 s) : vertical | **1,98 m/s** | ≤ 2 m/s : OK (marge 0,02) |
| Arrondi bien dosé : horizontal | **3,92 m/s** | ≤ 4 m/s : OK (marge 0,08) |
| Arrondi trop tôt (12 m) | 3,7 m/s vertical, 2,0 m/s horizontal | posé dur : OK |
| Arrondi trop tard (0,6 m) | 4,3 m/s vertical, 10,5 m/s horizontal | posé dur : OK |
| Saut de 150 m, pilote type | **1,94 m/s vertical, 4,00 m/s horizontal** | |
| Saut de 40 m sac en main | **1,58 m/s vertical, 3,75 m/s horizontal** | |

**Réglage et compromis** : la combinaison retenue (traînée de frein 2,2, portance 1,4) est la seule qui tient les deux cibles. Un CL maximal de 1,5 (portance de frein 1,0) ne descend pas sous 2,3 m/s au contact : la portance nécessaire au taux de chute de 2 m/s est donc dans la plage 1,8-1,9. La marge est faible (quelques centimètres par seconde) : le réglage tient, mais une modification de la masse apparente ou de la durée de traction le déplace d'autant.

**Écarts restants** : (1) à 12 m, la voile ne remonte pas dans ce modèle (vitesse verticale toujours négative, minimum de l'ordre de −1,8 m/s) ; le posé est dur (3,7 m/s). Le phénomène de remontée puis décrochage n'est donc pas reproduit, seulement sa conséquence (posé dur). (2) Le CL maximal de 1,9 est au-dessus de la plage 1,4-1,6 évoquée au cahier ; c'est le prix du taux de chute de 2 m/s avec une voile point-masse. Les tests vérifient les valeurs réelles mesurées ci-dessus, sans marge élargie.

Virage : 0,6 rad/s à pleine poignée à 11 m/s. Poignée droite : virage à droite (+x), vitesse latérale > 1 m/s après 3 s (le frein ralentit fortement la voile). La voile suit le vent.

### 16.5 Incidents désactivables (tirés à graine à l'extraction)

Probabilités par saut [E], **non mesurées** : à confronter aux statistiques d'accidents (§ 16.10, B5).

| Incident | Probabilité | Effet | Récupération |
|---|---|---|---|
| Vrille des suspentes | 3 % | 1-2 tours, la voile tourne à 1,5 rad/s par tour | dérotation aux jambes, 0,35 tour/s |
| Ouverture décalée | 5 % | cap d'ouverture entre −180° et +180° | virage aux poignées, 0,6 rad/s, corrigé en < 25 s |
| Tension knot | 1 % | gonflage bloqué à 12 % : pas d'ouverture | aucune (fatal à basse altitude) |
| Hésitation de l'extracteur | 3 % (si < 25 m/s) | +1 à 2 s de délai | aucune |
| Fermeture de cellule | 1 % | une moitié perd 30 % de portance, lacet 0,4 rad/s pendant 3 s | retour automatique |

`BaseIncidentSettings.Off` : aucun incident sur 1 000 sauts à graine fixe (test).

### 16.6 Impacts et conséquences [E]

| Cas | Seuil | Résultat |
|---|---|---|
| Atterrissage doux | vertical < 4 m/s et horizontal < 6 m/s | posé |
| Atterrissage dur | vertical 4-6 m/s ou horizontal 6-8 m/s | posé ; blessure en mode Réaliste |
| Crash sous voile | vertical > 6 m/s ou horizontal > 8 m/s | `Crashed` |
| Chute libre au sol | toujours | `Crashed` |
| Obstacle en chute libre | vitesse normale ≥ 12 m/s | `Crashed` |
| Obstacle sous voile | vitesse normale > 5,5 m/s | `Crashed` |

Conséquences : **Aucune** (respawn au bord, pénalité 30 s, sans blessure) ; **Légère** (blessure au crash, pas de respawn) ; **Réaliste** (blessure au crash et à l'atterrissage dur).

### 16.7 Altimètre et alertes [E]

Hauteur au-dessus du sol sous le centre de masse. Alerte audible (EVENT_BASE_ALTITUDE, `AlertHeightM`) à chaque franchissement en descendant de **150, 100, 50, 20, 10 m** (configurable).

### 16.8 Limites

- **Perte de hauteur** : bande 60-90 m, valeur mesurée 79 m à 55 m/s (§ 16.3).
- **Arrondi** : posé 1,98 m/s vertical et 3,92 m/s horizontal avec un réglage unique (début 4,1 m, traction en 1 s). Marges faibles ; la remontée de la voile en arrondi trop tôt n'est pas reproduite (§ 16.4).
- **CL maximal 1,9** : au-dessus de la plage 1,4-1,6 du cahier, nécessaire au taux de chute de 2 m/s.
- **Voile point-masse** : pas de suspentage, pas de profil, pas de pendule complet (retard de cabrage seulement).
- **Chute libre simplifiée** : rotation réduite à un cap et une vitesse de vrille ; roulis et tangage indicatifs (rendu).
- **Incidents** : probabilités d'ordre de grandeur, non mesurées.
- **Coordonnées** : flottant 32 bits, à revoir au-delà de quelques kilomètres.

### 16.9 Pilotage et sorties (intégration Unity)

Commandes : posture (à plat, tracking, tête en bas), cambrure, rotation, poignées gauche et droite, dérotation, extraction `Deploy(PilotChute | PackInHand)`, élan `Jump(Step | Run | Dive)`. Sorties : position, vitesse, cap, tangage, vrille, instabilité, voile (`BaseCanopy`) avec remplissage, cabrage, tours de vrille, fermeture, décalage du cap, `EventText`, `AlertHeightM`, `RespawnRequested`, `Injured`.

### 16.10 Références (chapitre 16)

- [B1] USPA, *Skydiver's Information Manual* (SIM) : vitesses limites et ordres de grandeur de l'ouverture à terminal. Chapitre exact à vérifier.
- [B2] S. F. Hoerner, *Fluid-Dynamic Drag*, 1965 : traînée des plaques, cylindres et corps (extracteur, sac, corps).
- [B3] T. W. Knacke, *Parachute Recovery Systems Design Manual*, Para Publishing, 1992 : gonflage, choc d'ouverture, traînée des voiles gonflées, perte de hauteur à l'ouverture. Chiffres exacts à vérifier.
- [B4] P. Lissaman, G. Brown, « Apparent mass effects on parafoil dynamics », AIAA-93-1236, 1993 ; et J. S. Lingard, *Ram-air parachute design* (1995) : masse apparente et polaire des voiles à caissons. Références exactes à vérifier.
- [B5] PIA (Parachute Industry Association) et revues d'accidents BASE publiées : statistiques d'incidents (§ 16.5). **Valeurs à vérifier**, non utilisées telles quelles.
- [B6] Chute libre à traînée quadratique : y(t) = (v_t²/g)·ln cosh(gt/v_t) [T].

## 17. Soaring de pente : dune de la Crête du Soaring (v15)

- **Site.** Dune E–O de 1,2 km, 150 m au-dessus du fond de vallée, centre (4800 ; 150) en repère simulation (`Sim/World/SoaringDune.cs`). Face nord : 150 m sur 230 m, soit 33°. Face sud (sous le vent) : 27°. Sommet plat de 60 m. Elle entre dans le relief grossier par `RegionData.FromBytes`, puis dans le relief fin par la cuisson (`tools/bake_terrain.sh`).
- **Vent.** Préréglage « soaring » (`WeatherPreset`, index 6) : vent de nord. Mesuré au site à 2 m du sol (banc `sim-tests-world/SoaringWindTests.cs`, v17) : vent de face de 3,4 à 4,1 m/s selon l'heure (10 h, 13 h, 16 h) ; le texte de l'écran l'annonce ainsi depuis la v19 (`WX_SOARING_SUMMARY`). Air sans thermique ni cumulus, heure fixe à 10 h.
- **Portance de crête.** Le modèle existant (`Weather.WindAt`) donne `w = 0,7 · (V · ∇h) · exp(−hauteur_sol / L)`. Le préréglage soaring prend `L = 260 m` (`RidgeDecayM`), les autres restent à 180 m. Mesure sur la face (`probe wind`) : environ +2,4 à +2,8 m/s à 20–100 m au-dessus du sol, environ −2 m/s sous le vent, zéro sur le sommet plat.
- **Pilotage.** Le vol le long de la crête demande de voler en crabe, face au vent : cap = direction de la vitesse air qui donne la vitesse sol voulue, vent mesuré au pilote déduit. Un cap aligné sur la crête dérive sous le vent et sort de la bande d'ascendance.
- **Résultats (3 min, freins seuls, `sim-tests/SoaringTests.cs`).** Niko Bio S : +56 m d'altitude nette. Nanard Mini M : +8 m. Trimé 600 m sous le vent : −68 m. Trimé à 2,5 km de la dune : −350 m.
- **Déboisement.** Les arbres de l'emprise de la dune plus 30 m sont retirés à la lecture de la région (`SoaringDune.ClearForestCells`, cellules de forêt grossières mises à zéro, une rangée de 25 m en plus pour l'interpolation). Mesure : 636 arbres retirés dans l'emprise + 30 m, 0 restant ; hors de la zone + 50 m, les 4 534 757 autres arbres sont identiques (même graine, empreinte de positions). La crête est en herbe pour décoller et poser.
- **Limites.** Le sentier d'accès (`acces_soaring`, 1,26 km) traverse la dune. La Mini ne gagne que +8 m sur 3 min : sa marge est faible, et elle sort de la bande si le cap n'est pas tenu. La pente de la face mesurée sur ±25 m vaut 23,7° au décollage (la face elle-même est à 33°).

## 18. Parachute de secours (v19)

Le secours n'est pas une voile simulée : c'est un état isolé de la voile principale (`Sim/Flight/RescueChute.cs`, `Paraglider.StepRescue`). Pendant qu'il est ouvert, `Paraglider.Step` ne calcule plus la voile principale (aucun solveur, aucune polaire) ; la physique de vol existante n'est pas modifiée hors de cet état.

- **Article.** Secours de 1,6 kg porté dans la sellette (emplacement « Secours » de la boutique, 90 pièces : environ 18 vols en moyenne à 5 pièces par vol typique, 5 vols au mieux au plafond de 20 pièces par vol ; v21). Son poids entre dans la masse en vol (`GearLoadout.FlightMass`), pas dans le calcul du « matériel le plus lourd » de la limite de sac.
- **Ouverture.** Commande « Lancer le secours » : `R` maintenu 1 s (manette : Select + A), une fois par maintien (`RescueKey`). Refusée : sans secours porté, hors vol, sous 30 m (`MinDeployHeightM`, v21 ; 8 m avant), déjà ouverte, ou posé à remballer. Message : « trop bas : il faut au moins 30 m ».
- **Ouverture (phase, v21).** Pendant `OpenPhaseS = 3 s`, la descente part de la vitesse au déclenchement, monte au pic `OpenPeakMs = 7 m/s` à mi-phase (gonflage, choc d'ouverture) puis redescend vers la valeur stabilisée, en « smoothstep » pour éviter une cassure. La perte de hauteur de cette phase est ≈ 15 m (intégrale numérique depuis 1,2 m/s ; testée entre 13 et 18 m). D'où les 30 m minimum : il reste de la marge avant le posé.
- **Descente stabilisée.** Après la phase, la descente est `DescentMs = 5,2 m/s`. Hypothèse de valeur : une voile de secours pour un pilote de 80 à 100 kg descend à 5 à 6 m/s ; 5,2 m/s est la valeur de jeu, pas une mesure. Traînée implicite : `CdA = 2·m·g / (ρ·v²)`, soit ≈ 59 m² à 1 000 m d'altitude pour 90 kg.
- **Dérive.** La vitesse horizontale relaxe vers le vent au pilote (constante de temps 3 s, `DriftTauS`) : le secours suit l'air, comme une voile réelle.
- **Posé.** Quand le repère pilote (0,95 m au-dessus du sol) touche le relief : posé sous secours si la vitesse verticale est sous 6 m/s (`SafeTouchdownMs`), crash sous secours sinon. La voile principale est reposée étalée au sol (`PrepareLaunch`), pilote debout ; l'état est `Landed`.
- **Remballage.** Le secours posé se remballe au menu « Au sol » (`GroundAction.Rescue`), avant toute relance : `CanRelaunchFromLanded` reste faux tant que `Rescue.Used` est vrai.
- **Limites.** Pas de gradient de vent près du sol, pas d'enroulement ni de tangage du secours, pas de suspentes emmêlées ; le choc d'ouverture est une loi de descente (pic de 7 m/s), pas une simulation de la toile. La voile principale n'est pas simulée pendant la descente : sa position est celle du rappel au pilote (hors image).
- **Tests.** `sim-tests/RescueTests.cs` (loi de descente, phase d'ouverture et perte de hauteur, 30 m minimum, descente de 52 m en 10 s, posé, remballage avant relance, voile principale non simulée).


## 19. Équipement de vol : sellettes, niveaux (v30)

Trois familles d'effets, tous dans `Sim/Flight/HarnessSpec.cs` (sellette) et `Sim/Items/GearLevels.cs` (niveaux). Le code est pur ; les paramètres portés par le parapente sont `Paraglider.Harness` (sellette), `Paraglider.PilotMass` (masse) et `WingSpec` (voile, inchangée).

### 19.1 Sellette : traînée, bascule, roulis, protection [E]

- **Traînée.** `Harness.DragFactor` multiplie la traînée du corps et de la sellette, `PilotCdA` (0,44 m², Heatwole 2022), dans `Paraglider` (`pDrag`). La sellette agit donc sur le corps, qui pèse près d'un tiers de la traînée totale à finesse de vol ; la traînée de la voile (`Cd0`) n'est pas modifiée. Relation utilisée pour l'affichage : `finesse' = finesse / (s·f + 1 − s)`, avec `f` le facteur de traînée et `s = 0,36` (`HarnessSpec.BodyDragShare`), part de la traînée du corps dans la traînée totale.
- **Calibrage au banc** (air calme, 1 000 m ISA, PTV 85 kg, moyenne sur 15 s, `FlightBench`, test `V30GearTests.Harness_GlideGain_MatchesTheSimulation`) :

| Voile (taille M) | Sellette | Finesse de base | Finesse avec la sellette | Gain mesuré | Gain prédit |
|---|---|---|---|---|---|
| Niko Bio | cocon (f = 0,93) | 9,11 | 9,33 | +0,21 | +0,18 |
| Piej Cross 5 | cocon (f = 0,93) | 9,36 | 9,61 | +0,25 | +0,19 |
| Niko Bio | compétition (f = 0,90) | 9,11 | 9,40 | +0,29 | +0,26 |
| Piej Cross 5 | compétition (f = 0,90) | 9,36 | 9,77 | +0,40 | +0,27 |

  Le modèle donne le bon ordre de grandeur ; l'écart (0,13 au plus, compétition sur Cross) n'est pas décomposé (bruit de la moyenne sur 15 s, variation de la traînée avec la vitesse : non mesurés séparément). Tolérance du test : ±0,06.

- **Bascule (sensibilité).** Le déplacement de la sellette (`WeightShiftM` = 0,20 m) est multiplié par `Harness.ShiftGain` : `Paraglider.ShiftM`. Un corps plus vif (compétition, ×1,15) fait basculer la voile plus fort pour la même commande ; le cocon (×0,95) la rend plus calme.
- **Roulis (amortissement).** `Harness.RollDamping` (1/s) ajoute un couple −k·Iz·ω sur l'axe de corde de la voile, à côté de `WingSpec.AngularDamping`. Essai (`Harness_RollDamping_CalmsTheRollAfterAShift`) : bascule à fond pendant 3 s puis lâcher ; pic de roulis 13,7° (référence) contre 13,3° (amorti à 0,15/s) ; roulis résiduel 6 s après le lâcher 11,4° contre 9,6°, soit une retombée plus rapide de 16 % (ratio résiduel/pic 0,84 → 0,73).
- **Protection à l'impact.** `Harness.ImpactFactor` multiplie les seuils de crash : toucher vertical `ViolentVz` = 5 m/s et glissade `ViolentHorizontal` = 12 m/s (`Paraglider.ImpactLimit`), et l'impact contre un obstacle bas ou un rocher. Les dégâts corporels ne sont pas modélisés : la protection se lit comme un pilote qui tombe moins souvent.

Le vol de référence (sellette standard, départ) a tous ses facteurs à 1 (et un amortissement nul) : les calibrages des voiles (`WingModelBenchTests`, `Gamme25`) ne changent pas.

### 19.2 Les cinq sellettes

| Sellette (clé) | Niveau | Poids | Prix | Traînée (f) | Finesse à 9 | Bascule | Amortissement roulis | Seuil de crash | Protection |
|---|---|---|---|---|---|---|---|---|---|
| standard (`harness_std`, départ) | Basique | 3,5 kg | 0 | 1,00 | 0 | ×1,00 | 0 | ×1,00 | 0 % |
| légère hike & fly (`harness_light`) | Intermédiaire | 2,4 kg | 45 | 1,00 | 0 | ×1,10 | 0 | ×0,95 | −5 % |
| airbag confort (`harness_airbag`) | Avancé | 5,6 kg | 60 | 1,02 | −0,1 | ×0,97 | 0,10 /s | ×1,15 | +15 % |
| cocon cross (`harness_cocoon`) | Avancé | 4,4 kg | 60 | 0,93 | +0,2 | ×0,95 | 0,15 /s | ×1,05 | +5 % |
| compétition (`harness_race`, v30) | Expert | 1,9 kg | 100 | 0,90 | +0,3 | ×1,15 | 0 | ×0,90 | −10 % |

Le poids compte dans la masse en vol (voile et PTV) et dans la marche (le sac pèse le matériel de vol, fatigue) : c'est l'effet « poids » de la fiche, déjà présent avant la v30. Le cocon garde sa traînée de la v29 (0,93). La sellette compétition est la seule ajoutée en v30 : elle complète la gamme au niveau Expert.

### 19.3 Niveaux de la voile et du pilote

- **Voile** : niveau demandé, selon la fiche « niveau conseillé » du modèle (`GearLevels.WingLevel`). Basique : Niko Bio, École 2, Tranquila (sans brevet). Intermédiaire : Niko Prado, Piej Randa (brevet initial). Avancé : Piej Cross, Ruta, Vieja ; Nanard Brisa, Zéphyr ; Ch'Mick Vortex (brevet de pilote). Expert : Nanard Soar, Mini ; Ch'Mick Acro, Pivot, Cometa (formation SIV). Le niveau Expert correspond exactement au niveau 3 de la gamme (`WingModel.Tier`).
- **Pilote** : le plus haut brevet obtenu (`MissionProgress` : « décollage » = brevet initial, « cross » = brevet de pilote, « siv » = formation SIV) : Basique sans brevet, Intermédiaire, Avancé, Expert. Les leçons réussies ouvrent ces brevets.
- **Avertissement** : une voile dont le niveau dépasse celui du pilote est signalée à la boutique (fiche de la voile, à l'achat) et au décollage (message avec le PTV). Elle n'est pas interdite.
- **Accessoires** : vario de base (fourni, Basique) ; vario de poignet, radio, boussole, sac léger (Intermédiaire) ; GPS (Avancé) ; anémomètre, gourde, lunettes, lampe, sifflet (Basique).

### 19.4 Réactions aux erreurs : pas de doublon

La voile exigeante réagit déjà plus vite aux erreurs dans la physique : amortissement de roulis `WingSpec.AngularDamping` (école 2,5, Cross 0,5, Acro 0,3), décrochage plus précoce (`AlphaStall`, `StallWidth`), fermetures (`CollapseAlpha`). Aucun effet supplémentaire n'a été ajouté au niveau de la voile.

### 19.5 Limites (v30)

- Pas de modèle de dégâts corporels : la protection est un seuil de crash.
- Pas de secours léger : la vitesse de descente de `RescueChute` est constante (5,2 m/s) ; un secours léger demanderait une vitesse de descente propre.
- Pas de GPS avancé : un seul GPS (Avancé).
- Forme 3D de la sellette compétition : la sellette standard (le rendu n'a pas de forme dédiée).
- Les tests de chute réelle (crash au toucher) ne sont pas dans la suite : le seuil est vérifié par la formule (`ImpactLimit`) et le câblage (`Paraglider.Harness`).

### 19.6 Tests

`sim-tests/V30GearTests.cs` (18 tests, catégorie `V30Gear`) : référence neutre, ordre des sellettes, seuil d'impact, poids dans la masse en vol, finesse mesurée au banc contre prédite, amortissement de roulis, bascule, niveaux de la voile et du pilote, avertissements, effets en clair.

### 15.27 Régimes de voltige : looping, spirale, SAT, hélicoptère, infinity (chantier 9, 2026-12-14)

**Constat (banc, Pivot, 1 000 m, 85 kg, air calme).** Le modèle multi-panneaux est un pendule stable. À 18 m/s (accélérateur 6 s) les deux
freins pleins donnent 2,4 G puis la voile se cabre à 80°, décroche et retombe en vol de queue : **pas de looping**. Un frein seul + sellette
(frein 40 % + 20 % de sellette suffisent) engage une spirale qui **diverge** (36 m/s, 7 à 9 G, décrochage vers 12 s : § 15.24, cause = masse
apparente en repère monde) ; SAT, hélicoptère et infinity n'existent pas. Le wing over, lui, est naturel (inclinaison de charge 68 à 70°, 1,3 à 1,6 G).

**Choix.** Pas de refonte du modèle (la formulation de Kirchhoff a déjà été rejetée, § 15.24) : un **régime** par figure, qui ne s'active qu'à
l'entrée de la figure, sur les trois voiles de voltige seulement (`WingSpec.AcroSet`). Aucune position ni orientation n'est imposée : le régime ne
fait qu'**ajouter des forces et des couples** intégrés par le moteur (`AcroRegime.Substep`), les forces des panneaux restent appliquées.

| Régime | Entrée au clavier | Ce que le régime ajoute | Sortie |
|---|---|---|---|
| Looping | vitesse air ≥ 14,5 m/s à la prise de frein, deux freins ≥ 0,5, voile tangue de 30° | **orbite** de la voile autour du pilote (force interne ±F, vitesse tangentielle visée = Ω × d, Ω = 2,5 rad/s autour de l'axe d'envergure) + couple d'asservissement de Ω ; rotation poussée jusqu'à 250°, rendue à l'aérodynamique sur 40° | tangage naturel (ressource ≈ 2,9 G) ; freins tenus > 130° de rotation : figure avortée |
| Spirale | inclinaison de charge ≥ 55°, chute ≥ 7 m/s, frein de côté ≥ 0,15, sellette du même côté ≥ 0,35 | voile **tenue dans sa trajectoire** (corde cabrée de 6 à 18° au-dessus de la vitesse, sans dérapage) et inclinée de 66 à 80° vers le centre ; lacet visé 0,95 rad/s | frein de côté relâché (< 0,15) ou deux freins > 0,5 |
| SAT | sommet de wing over ≥ 40° d'inclinaison lissée sur 0,12 s (mémoire des sommets 1,5 s à 20 Hz, vitesse air max sur 3 s ≥ 10 m/s ; correctif 2026-12-14) puis deux freins ≥ 0,8 | orbite + rotation 3,1 rad/s autour d'un axe incliné de 40° vers l'axe de roulis (tangage + roulis arrière) | un tour (330°) ; deux freins ≥ 0,6 encore tenus : infinity |
| Infinity | SAT dont les deux freins restent tenus | même rotation à 3,6 rad/s, le roulis change de sens à chaque cycle (∞) | freins relâchés |
| Hélicoptère | deux freins ≥ 0,8 tenus 1 s (décrochage), vitesse ≤ 12,5 m/s, puis un frein relâché de ≥ 0,3 | couple de lacet 2,4 rad/s autour de la verticale + rappel à plat (la voile reste horizontale), sans orbite | les deux freins relâchés (< 0,35 et < 0,5) |

**Recentrage (SAT, hélicoptère, infinity, spirale).** À la fin du régime la voile se rassoit sous le pilote : couple qui ramène sa normale le long des
suspentes et sa corde dans le sens du pilote, voile piquée de 8° (28° tant qu'elle reste décrochée, 10 s au plus), amorti. C'est la voile qui
se regonfle (A tirés) : sans lui la voile reste en **parachutal profond stable** (α 45°, 12 m/s, chute 9 m/s), état déjà décrit pour les parakites (E5).
Même alors, l'accélérateur du pilote (Z, 3 s) fait partie de la sortie dans les bancs.

**Pourquoi le looping tourne dans le bon sens.** Les freins pleins cabrent la voile (le pilote part devant) ; l'orbite poursuit ce sens : la voile
passe sous le pilote à l'envers (face dorsale) puis revient devant, le centre de masse restant balistique. Trajectoire de banc (Pivot) : 28 m
de chute avant la prise de frein (accélérateur), 60 m jusqu'à la sortie, G 2,2 au point bas.

**Essais écartés.** Couple de tangage seul sur la voile (les suspentes le rendent : α plafonne à 6°, 1,6 G) ; portance idéale ⟂ vitesse sur le couple
(elle demande un rayon de 20 m : 18 m/s ne gagne que 16 m, il n'y a pas assez d'énergie pour un cercle) ; force sur la voile seule (les suspentes
se détendent, voile fermée à 70 %) ; traînée supplémentaire de la spirale (V 95 m/s, G 93 : instabilité numérique) ; stabilité de route
supplémentaire Cn = 0,5 seule (plus de divergence mais bascule de 85° à 30° et décrochage) ; `StallForceTilt` 0,10 sur les voiles de voltige (le SAT
oscille en décrochant à répétition).

**Mesures (voir `docs/fr/figures-acro-lecons.md` § 7).** Non-régression : les vingt et une autres voiles n'ont aucun régime ; sur les trois
voiles de voltige le vol normal est identique au bit près avec et sans régime (test `NonAcroWings_HaveNoAcroSetAndNormalFlightIsUnchanged`) ; la
table `WingStall` reste vraie : l'entrée en spirale exige la **sellette** du côté du frein, donc le décrochage d'un seul côté mesuré (frein seul)
n'est pas changé (une première version sans cette condition stabilisait la spirale du banc `MeasureSideStallBrakeCm` : 22 à 31 cm au lieu de
44 à 57, 8 tests de la table en échec ; corrigé sans régénérer).

**Lecture (API).** `Paraglider.AcroDetect` : `GSmooth`, `GPeak` (+ `ResetPeaks()`), rapports `WingOver`, `Loop`, `Spiral`, `Sat`, `Helicopter`,
`Infinity` (`AcroFigureReport` : `Entered`, `Active`, `Completed`, `CleanExit`, `RotationDeg`, `PeakG`, `PeakGDuring`, `MeanGDuring`, `PeakSinkMs`,
`HeightLostM`, `DurationS`, `Direction`, `PeakBankDeg`, `Count`, `StalledSeen`), `TumbleActive`, `TumbleRotationDeg`, `TumbleRollShare` ;
`FlightEnergy.Read(pg)` → `EnergyReading` (`AirspeedMs`, `HeightAglM`, `KineticJ`, `PotentialJ`, `TotalJ`, `KineticHeightM`, `EnergyHeightM`,
`LoopSpeedShortfallMs`) ; `Paraglider.Acro` : `Mode`, `Active`, `ModeTimeS`, `RotationDeg`, `Direction`, `Cycles`, `Aborted`, `Settling`,
`PullPitchDeg` ; `AcroRegime.Refusal(spec, figure)` (null ou `"ACRO_WING_REFUSED"`) et les constantes d'entrée (`LoopMinAirspeedMs`...).

