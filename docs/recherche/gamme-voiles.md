# Gamme de voiles : fiches publiques, ordres de grandeur et calibrage

Objet : donner à la boutique une gamme cohérente (débutant, intermédiaire, avancé, voltige, parakite), dont chaque voile
vole comme sa classe. Les noms de modèles et les marques de gamme (Niko, Piej, Nanard, Ch'Mick) sont inventés, sauf la
Windtech Bios (EN-B, inchangée), vendue sous le nom Niko Bio. Il n'y a pas de fabricant unique « Altivol » (v17).
Les chiffres ci-dessous sont des valeurs annoncées par les fabricants et revendeurs, ou des ordres de grandeur reconnus.
Rien n'est recopié mot à mot. Les valeurs non publiées sont marquées **[E]** (estimation).

Sources d'étiquette, comme dans `physique-reference.md` : [C] fiche constructeur, [M] mesure publiée, [E] estimation.

## 1. Ce que publient les fiches (et ce qu'elles ne publient pas)

| Voile | Classe | Surface à plat / projetée (m²) | Allongement à plat / projeté | Caissons | Poids voile (kg) | PTV | Vitesses | Finesse, chute | Source |
|---|---|---|---|---|---|---|---|---|---|
| MCC Arolla 2 (S) | EN-A | 24,05 / 21,35 | 4,7 / 3,33 | 38 | 2,95 | 63-87 kg | 23-37-45 km/h | n.p. | [C] [R3] (physique-reference § 2.1) |
| Lynx 2 (M) | EN-C | 23 / 19,5 | 6,2 / 4,6 | 65 | 3,7 | 75-95 kg | n.p. | n.p. | [C] flybgd |
| GTO 3 (M) | EN-C | 24,39 / 20,38 | 6,5 / 4,95 | 71 | 4,46 | 90-105 kg | n.p. | n.p. | [C] gingliders |
| Cure 2 (M) | EN-C | 23 / 19,4 | 6,4 / 4,8 | 74 | 5,0 | 75-95 kg | **mesuré** : trim 39 ± 1, max 59 ± 1 km/h à ~93 kg | chute mini 1,0, finesse 11 | [M] [R10] (physique-reference § 2.1) |
| Pasha 3 (42, classe non précisée, homologation « EN ») | EN | 42,23 / 37,8 | 5,35 / n.p. | 54 | 9,0 | 145-220 kg | mini 22-24, max 36-38, accéléré 41-43 km/h | finesse max 8,6, chute mini 1,1 m/s | [C] macpara |
| 162 Session (15-17) | Acro, non homologuée | 15,3-17,3 / 13-14,7 | 5,46 / 4,06 | 48 | 4,2-4,6 | n.p. | n.p. | n.p. | [C] paradelta / Ozone |
| Windtech Dune (14-23) | Parakite, load test | 14,11-23,60 / 12,8-20,5 | « 5,6 » / « 4,28 » (voir § 4) | 61 | 3,5 (14) à 4,6 (23) | pilote indicatif +55 à +65 kg | n.p. | n.p. | [C] parapentemania |
| Niviuk Jester (14-24) | Parakite, EN 926-1 annoncée | 14-24 / 11,9-20,4 | 5,5 / 4,2 | 53 | 3,29 (14) à 3,95 (18) | PTV max 115 kg (min n.p.) | n.p. | n.p. | [C] airetaventure |

n.p. = non publié. Ce qui manque presque partout : vitesses et finesse des voltigeurs et des parakites. Le
tableau de § 2 le dit clairement.

Autres points publiés, utiles pour l'ordre de grandeur :
- Mac Para Elixir (EN-C en cours d'homologation, extrait de recherche, non ouvert) : accéléré 56-58 km/h.
- Classes EN (estimation du cross-country, reprise dans `physique-reference.md` § 2.2 [E] [R11]) : EN-B trim 36 / max 48 km/h, finesse trim 9 ; EN-C trim 37 / max 53, finesse trim 10 ; EN-D 37 / 56, finesse 10,5.

## 2. Gamme retenue (v15) : 4 marques, 10 modèles, 3 tailles, coloris

Marques fictives, modèles inventés, caractéristiques réalistes d'après les fiches du § 1 (et les classes EN du § 1).

| Gamme | Modèle | Clé | Classe | Surface S / M / L (m²) | Allongement à plat | Caissons (M) | Masse voile M (kg) | PTV M (kg) | Facilité | Prix (pièces) | Base de la fiche |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Niko | Bio | `niko_bio` | EN-B | 25,3 / 27,2 / 29,6 | 5,3 | 49 | 4,5 | 85-105 | 4 | 20 (départ S origine : 0) | Windtech Bios réelle, renommée ; S, M, L réelles |
| Niko | École 2 | `niko_ecole` | EN-A | 23,0 / 25,0 / 27,0 | 5,0 | 42 | 4,8 | 65-95 | 5 | 30 | École 2 (§ 2 ancienne, Arolla 2 [C]) |
| Niko | Tranquila 2 | `niko_tranquila` | EN-A | 24,8 / 27,0 / 29,2 | 4,7 | 48 | 5,0 | 65-100 | 5 | 25 | [E] : balade, allongement bas |
| Piej | Cross 5 | `piej_cross` | EN-C | 21,2 / 23,0 / 24,8 | 6,6 | 66 | 4,6 | 75-100 | 2 | 65 | Cure 2 [M], GTO 3, Lynx 2 [C] |
| Piej | Ruta 3 | `piej_ruta` | EN-C | 21,6 / 23,5 / 25,4 | 6,0 | 60 | 4,5 | 75-100 | 3 | 50 | [E] : ancienne génération, plus stable |
| Piej | Vieja 4 | `piej_vieja` | EN-D | 20,7 / 22,5 / 24,3 | 6,6 | 70 | 4,4 | 70-100 | 1 | 90 | [E] : compétition, traînée basse (EN-D 37/56, finesse 10,5 [E]) |
| Nanard | Mini | `nanard_mini` | Hors EN (parakite) | 13,0 / 14,1 / 15,2 | 4,8 | 53 | 3,4 | 70-110 | 1 | 110 | Dune 14, Jester 14 [C] |
| Nanard | Soar | `nanard_soar` | Hors EN (parakite) | 16,6 / 18,0 / 19,4 | 4,8 | 56 | 3,9 | 70-105 | 2 | 95 | [E] : parakite grande surface, soaring |
| Ch'Mick | Acro | `chmick_acro` | Non homologuée (voltige) | 15,6 / 17,0 / 18,4 | 5,0 | 48 | 4,2 | 65-95 | 1 | 90 | 162 Session [C] (allongement réduit à 5,0) |
| Ch'Mick | Pivot | `chmick_pivot` | Non homologuée (voltige) | 14,7 / 16,0 / 17,3 | 5,0 | 50 | 3,8 | 65-90 | 1 | 120 | [E] : voltige compacte, aérodynamique de l'Acro |

Tailles : S et L à −8 % et +8 % de surface (longueurs à √, masse et PTV proportionnels à la surface), même profil et même
allongement. La Bios garde ses trois tailles réelles (S = la voile de départ, inchangée).

### 2 bis. Voiles ajoutées à la soufflerie (4 modèles de plus que la v25)

Quatre styles absents de la gamme, calés au banc (`sim-tests/WingCatalogWindTunnelTests.cs`, chaque modèle à son PTV
médian, taille M, 1 000 m ISA). Ordres de grandeur des mêmes sources que ci-dessus.

| Gamme | Modèle | Clé | Classe | Surface / allongement (M) | Masse voile | PTV (M) | Fiche banc (trim / accéléré / finesse / chute mini) | Base |
|---|---|---|---|---|---|---|---|---|
| Niko | Plume 2 | `niko_plume` | EN-B | 24,0 m² / 5,5 | 2,1 kg | 60-82 | 38 / 50 km/h / 8,8 / 1,05 m/s | [E] : voiles « light » hike & fly 2,0-2,3 kg, suspentes fines, tissu souple |
| Piej | Alto 2 | `piej_alto` | EN-B | 24,5 m² / 5,98 | 4,4 kg | 70-95 | 39,5 / 52 km/h / 9,6 / 1,05 m/s | [E] : EN-B sportive entre la Bio et la Cross |
| Piej | Strato 2 | `piej_strato` | EN-C (deux lignes) | 22,0 m² / 7,45 | 4,9 kg | 70-100 | 42 / 58 km/h / 10,5 / 1,0 m/s | [E] : EN-C 2 lignes, suspentage épuré, calage avant |
| Ch'Mick | Duo 39 | `chmick_duo` | EN-B (biplace) | 39,0 m² / 4,67 | 5,4 kg | 120-220 | 40,5 / 48 km/h / 8,4 / 1,3 m/s | [E] : tandems 38-40 m², 6,5-7 kg (version légère du jeu : 5,4 kg), très amortis |

Physique distincte par style : la Plume a un relief aéroélastique (tissu souple) et une inertie faible ; l'Alto des freins
fermes ; la Strato un point de suspension avancé, la plus basse traînée de profil après la Vieja et une réouverture lente ;
le Duo un décrochage tardif, un fort amortissement et des fermetures qui se rouvrent seules.

**Coloris.** Chaque modèle a trois coloris propres, chacun avec son motif (procédural, sur la voile) : chevrons en V,
bandes de corde, damier en bout d'aile, dégradé vers les bouts, diagonales. Six coloris sont communs à tous les modèles :
le dessin d'origine (rouge central) et cinq coloris unis (vert sapin, jaune soleil, bleu glacier, violet alpin, gris
anthracite). Les six communs sont les six coloris de l'ancienne Bios : la migration garde ainsi la couleur exacte.
Le motif et la couleur d'accent de chaque coloris propre sont dans `WingRange.cs`.

**Achat et équipement.** Un exemplaire = modèle × taille × coloris (270 articles). On l'achète dans sa couleur ; la
boutique montre les tailles et les coloris en aperçu 3D avant achat. Dans Équipement, la voile possédée se choisit telle
quelle (« Niko Bio · M · Origine ») ; il n'y a plus de pastilles de recoloration pour une voile.

**Prix (v17, tranché au lot 6 de l'audit).** Un prix par MODÈLE, tailles et coloris compris : le premier exemplaire d'un
modèle coûte le prix de la fiche (colonne « Prix »). Ensuite, pour un modèle déjà possédé : une 2ᵉ taille coûte 20 % du
prix (`ShopCatalog.SizeExchangeShare`) ; un coloris de plus, 10 % (`ColourExtraShare`), au moins 6 pièces. Les accessoires
gardent leur prix. La revente rend la moitié de ce qu'il coûterait à racheter (`Inventory.SellPriceOf`) : revendre ne
rapporte jamais plus que ce qu'on a payé, et acheter puis revendre fait perdre de l'argent. Le départ (Niko Bio S
d'origine) est gratuit ; ses coloris de plus coûtent 6 pièces.

**Sauvegarde.** Bios → Niko Bio S (coloris gardé), École → Niko École 2 M, Cross → Piej Cross 5 M, Mini → Nanard Mini M,
portées sous leur nouveau nom si elles l'étaient. Le départ (Niko Bio S origine) reste possédé, gratuit.

**Masse.** Le poids porté d'une voile est la masse de sa fiche : la Bios passe de 3,9 à 4,2 kg dans le sac (sac de départ
10,5 kg avec le pantalon et les chaussures de départ, `ItemCatalog.BasePackKg`).

**Masse en vol (v17).** `GearLoadout.FlightMass` = pilote nu (75 kg, réglable) + articles portés (sellette, vêtements de vol et
de marche, voile) + accessoires emportés. Départ : 85,5 kg, dans la plage de PTV de la Bios S (75–95 kg). Au décollage, le
simulateur reçoit la masse hors voile (`Paraglider.PilotMass`, via `GearLoadout.SimPilotMass` ; il ajoute la voile lui-même).
Hors plage de PTV, la fiche, l'équipement et le décollage le disent : « Hors PTV : voile sous-chargée » ou « surchargée ».
Les objets de collection et le matériel du sac ne comptent pas.

**Sac limité (v17).** Limite 18 kg (`Inventory.MaxPackKg`). Le matériel de vol le plus lourd (voile la plus lourde, sellette
airbag, veste, casque, gants) avec la tenue de marche de départ reste sous la limite − 3 kg : il reste de la place pour le
reste (testé dans `sim-tests/ShopLotSixTests.cs`). L'achat avertit si l'article ferait dépasser la limite.

## 3. Résultats du banc (1 000 m ISA, PTV 85 kg, air calme)

Chiffres mesurés par les tests de `sim-tests/WingRangeTests.cs` (catégorie `Gamme`).

| Voile | Trim | Accéléré | Finesse | Chute mini (vitesse) | 360° à 30 % | Décrochage aux freins | Fermeture 50 % sans contre | Fermeture 50 % avec contre (24 cm) |
|---|---|---|---|---|---|---|---|---|
| École | 36,9 | 46,2 | 8,25 | 1,14 | 30,2 s | 67,5 cm | 17°, réouverture 0,55 s | n.t. |
| Bios | 38,9 | 51,1 | 8,86 | 1,11 | 28,0 s | 65,0 cm | 27°, 1,46 s | réouverture 1,46 s, retour 4,7 s |
| Cross | 41,3 | 54,0 | 9,36 | 1,08 | 22,9 s | 65,0 cm | 48°, 1,78 s | réouverture 1,78 s, retour 6,2 s |
| Acro | 43,2 | 56,3 | 7,68 | 1,44 (38 km/h) | 17,4 s | 55,0 cm | 40°, 1,58 s | n.t. |
| Parakite | 43,6 | 54,2 | 5,67 | 1,94 (39 km/h) | 24,5 s (voir § 5) | 47,5 cm | 62°, 1,50 s | réouverture 1,50 s, **pas de retour** (voir § 5) |

Dix modèles, taille M, mesures du banc (`sim-tests/WingModelBenchTests.cs`, catégorie `GammeBanc`) :

| Modèle | Trim | Accéléré | Finesse | Chute au trim | 360° à 30 % |
|---|---|---|---|---|---|
| Niko Bio | 37,5 | 48,8 | 9,11 | 1,14 | 31,6 s |
| Niko École 2 | 36,9 | 46,2 | 8,25 | 1,23 | 30,2 s |
| Niko Tranquila 2 | 35,0 | 43,0 | 8,20 | 1,18 | 34,0 s |
| Piej Cross 5 | 41,3 | 54,0 | 9,36 | 1,22 | 22,9 s |
| Piej Ruta 3 | 39,7 | 51,8 | 9,37 | 1,17 | 24,3 s |
| Piej Vieja 4 | 41,1 | 55,8 | 9,62 | 1,18 | 23,0 s |
| Nanard Mini | 43,6 | 54,2 | 5,67 | 2,10 | 24,5 s |
| Nanard Soar | 39,7 | 49,0 | 6,06 | 1,79 | 27,7 s |
| Ch'Mick Acro | 43,2 | 56,3 | 7,68 | 1,55 | 17,4 s |
| Ch'Mick Pivot | 43,9 | 57,7 | 7,32 | 1,65 | 14,8 s |

Taille (même modèle, 85 kg) : École 2 à 38,5 km/h en S, 35,4 km/h en L ; Cross 5 à 43,1 km/h en S, 39,7 km/h en L : la
petite taille va plus vite (charge alaire plus forte).

Réglage : la Pivot, d'abord trop rapide et en spirale au virage à 30 % (chute 11 à 15 m/s), a reçu l'aérodynamique et le
rayon de lignes de l'Acro ; elle tourne alors en 15 s et ne décroche pas.

Vitesses en km/h, chute en m/s, angles en degrés (virage après fermeture), temps en secondes.
n.t. = non testé. Lignes de la Bios : identiques à la référence avant ce travail (aucun changement de sa fiche).

Ordre des classes, vérifié : finesse parakite < École < Bios < Cross, avec la voltige entre la parakite et l'École ; trim
École < Bios < Cross < voltige ; décrochage aux freins : une EN-A décroche bien après la voltige et la parakite.

## 4. Défauts de données relevés

- **Dune : allongement incohérent.** La fiche annonce 5,6 pour les tailles 14 à 23, mais le calcul surface/envergure
  donne 4,1 (14 m²), 4,5 (18 m²), 5,6 (20 m²) et 5,9 (23 m²). Le modèle prend 4,8 pour la parakite 14 m², entre le calcul
  et la valeur annoncée, faute de fiche cohérente.
- **Dune : PTV.** La fiche donne un poids pilote indicatif de 55 à 65 kg, donc un PTV proche de 60 à 75 kg, alors que
  la Jester annonce 115 kg de PTV maximum. La plage 70-110 kg est un compromis entre les deux.
- **Pas de vitesse ni de finesse publiées** pour les voltigeurs, les parakites (Dune, Jester) ni les mini-voiles
  testées. Ces valeurs sont des estimations de charge alaire, pas des mesures.
- **Skin 4 P, Nova Vortex (EN-C), Little Cloud** : la fiche n'a pas pu être lue (PDF illisible, accès refusé, pas de
  chiffres sur la page). Ces voiles ne servent pas de référence.

## 5. Ce qui ne colle pas encore (tests `[Ignore]`)

1. **Fermeture 50 % de la parakite, 85 kg, contre-frein 24 cm pendant 3 s après réouverture** : réouverture 1,50 s,
   mais aucun retour en vol droit dans les 20 s (chute max 11 m/s). Même symptôme que le test
   `Collapse_MiniRecoversWithCounterBrake` (105 kg) : le contre-frein du côté fermé empêche la voile de se redresser.
   Le test de retour en vol droit à 85 kg n'a pas été ajouté : il ne passe pas.
2. **Virage à 30 % de la parakite** : 20 à 24,5 s selon la déflexion, régime établi (contrôlé à 20, 40 et 60 s de
   mise en régime), inclinaison 13 à 16°. Aucune fiche publiée ; la borne 13-18 s du premier jet était une estimation.
   Relever la déflexion effective à 0,90 donne 20 s, mais sort de la plage calibrée du dossier (0,62-0,75).
3. **Vitesse de roulis après impulsion** : 0,31 rad/s contre 0,45 rad/s au plus pour les autres voiles. La masse
   seule ne l'explique pas (2,0 kg : 0,32 rad/s) ; l'ancienne surface projetée (11,5 m²) donne 0,69 rad/s, mais
   avec une vrille (virage de 2 s). Le couplage géométrie-roulis du modèle reste à comprendre.

Aucune modification de `Paraglider.cs` : le moteur de fermeture n'a pas été touché (la modification qui permettrait de
régler ces trois points relève du moteur, pas de la fiche).

## 6. Sources consultées

- Windtech Dune (parakite, tailles 14 à 23) : https://parapentemania.fr/shop/product/windtech-voile-dune
- Ozone 162 Session (voltige, non homologuée) : https://shop.paradelta.ch/fr/parapente/162-session.html
- Lynx 2 (EN-C, 65 caissons) : https://www.flybgd.com/fr/parapentes/lynx-2--parapendio-2021-1953-0.html
- GIN GTO 3 (EN-C) : https://www.gingliders.com/fr/paragliders/gto-3
- Mac Para Pasha 3 (EN, DHV 1-2) : https://www.macpara.com/fr/previous-products/pasha-3
- Niviuk Jester (parakite) : https://www.airetaventure.com/en/519587-paragliding-wing-jester-niviuk.html
- Classes EN (estimations) et données repères : `docs/recherche/physique-reference.md` § 2 (références [R3], [R10], [R11]).
- Recherches générales sans chiffres exploitables : catégorie EN-A, EN-C, parakite, voltige (résultats d'annuaires et
  de guides d'achat).

## 7. Points à valider par le client

- Le Cross (41,3 km/h à 85 kg) est au-dessus des fiches EN-C mesurées (Cure 2 : 39 ± 1 km/h à 93 kg, soit environ 37 à
  85 kg). Le calage actuel est conservé car il est dans les tests existants. Une baisse de 2 à 3 km/h est possible.
- Les prix de la boutique, l'ordre d'affichage et la facilité restent à la charge de la boutique (liste `WingRange.Models`).
- Six coloris communs (et non « quelques ») : ce sont les six coloris de l'ancienne Bios, pour que la migration garde la couleur exacte. À réduire si le client le préfère, avec une règle de migration vers le plus proche.
- Prix : tranché en v17 (un prix par modèle, tailles et coloris compris ; 2ᵉ taille 20 %, coloris de plus 10 % au moins 6 pièces ;
  revente à la moitié du prix de rachat). Le client peut ajuster les deux pourcentages (`ShopCatalog`).
