# Catalogue boutique proposé (aperçu du pilote)

Généré par `tools/catalogue/catalogue_boutique.py` — ne pas éditer à la main.

Un **article** = modèle × coloris (comme `ShopCatalog` du jeu : identifiant `clé_coloris`).
« Existant » = modèle déjà présent dans `ClothingRange.cs` (clé, prix et poids repris) ; sinon proposition.

**7 catégories · 24 modèles · 139 articles (modèle × coloris)**

## Casques de vol

| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |
|---|---|---|---|---|---|---|
| Casque ouvert | `helmet_std` | Helmet | 0 | 0.6 kg | oui | Blanc `#ebebe3`, Noir `#121214`, Rouge `#cc1f1a`, Bleu `#4c9eeb`, Jaune `#f5cc1f` |
| Casque bol skate | `helmet_bol` | Helmet | 12 | 0.45 kg | nouveau | Blanc `#ebebe3`, Noir `#121214`, Rouge `#cc1f1a`, Bleu `#4c9eeb`, Jaune `#f5cc1f` |
| Intégral classique | `helmet_pro` | Helmet | 18 | 0.9 kg | oui | Blanc `#ebebe3`, Noir `#121214`, Rouge `#cc1f1a`, Bleu `#4c9eeb`, Jaune `#f5cc1f` |
| NPB Aéro 2.0 | `helmet_npb_aero` | Helmet | 34 | 1.1 kg | nouveau | Menthe satiné `#7cc8ae`, Noir satiné `#1b1d1f`, Olive satiné `#6b7048`, Rouge doux satiné `#c9524a`, Jaune acide satiné `#d8e04a`, Blanc satiné `#e9e8e2`, Orange satiné `#e0752e`, Lilas satiné `#b4a3d6`, Bleu nuit satiné `#243a63` |

## Écrans (NPB Aéro 2.0)

| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |
|---|---|---|---|---|---|---|
| Écran NPB Aéro | `visor_npb` | Accessory | 9 | 0.08 kg | nouveau | Miroir argent `#cfd6de`, Miroir bleu iridium `#5b8fd6`, Fumé `#3a4652`, Clair `#dfe8ee` |

## Casquettes & bonnets (au sol)

| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |
|---|---|---|---|---|---|---|
| Casquette | `cap_std` | Headwear | 6 | 0.08 kg | nouveau | Rouge `#c0392b`, Bleu pétrole `#2d6a8f`, Noir `#1a1b1e`, Moutarde `#c79a2c`, Prune `#6b2d5c`, Blanc `#ecebe6` |
| Bonnet | `beanie_std` | Headwear | 7 | 0.08 kg | nouveau | Rouge `#c0392b`, Bleu pétrole `#2d6a8f`, Noir `#1a1b1e`, Moutarde `#c79a2c`, Prune `#6b2d5c`, Blanc `#ecebe6` |
| Bonnet à pompon | `beanie_pompon` | Headwear | 9 | 0.1 kg | nouveau | Rouge `#c0392b`, Bleu pétrole `#2d6a8f`, Noir `#1a1b1e`, Moutarde `#c79a2c`, Prune `#6b2d5c`, Blanc `#ecebe6` |

## Hauts

| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |
|---|---|---|---|---|---|---|
| Veste zippée | `jacket_std` | Jacket | 0 | 0.4 kg | oui | Bleu `#295cc7`, Rouge `#cc241f`, Vert `#246b3d`, Jaune `#f2c724`, Noir `#141417`, Orange `#e1541e` |
| Pull col roulé | `jacket_pull` | Jacket | 16 | 0.5 kg | nouveau | Noir `#151518`, Blanc cassé `#e9e3d2`, Bordeaux `#7a1f2b`, Gris chiné `#8a8d92`, Bleu `#2f5fa8`, Vert d'eau `#6fa58f` |
| Tee-shirt | `jacket_tee` | Jacket | 8 | 0.15 kg | nouveau | Noir `#151518`, Blanc cassé `#e9e3d2`, Bordeaux `#7a1f2b`, Gris chiné `#8a8d92`, Bleu `#2f5fa8`, Vert d'eau `#6fa58f` |
| Haut court col montant | `jacket_court` | Jacket | 12 | 0.2 kg | nouveau | Noir `#151518`, Blanc cassé `#e9e3d2`, Bordeaux `#7a1f2b`, Gris chiné `#8a8d92`, Bleu `#2f5fa8`, Vert d'eau `#6fa58f` |

## Bas

| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |
|---|---|---|---|---|---|---|
| Pantalon | `pants_std` | Pants | 0 | 0.7 kg | oui | Kaki `#5c4f38`, Vert `#334c33`, Ardoise `#404552`, Olive `#46512c`, Noir `#26292e`, Jean `#3d5f8c` |
| Pantalon cargo | `pants_rando` | Pants | 18 | 0.6 kg | oui | Kaki `#5c4f38`, Vert `#334c33`, Ardoise `#404552`, Olive `#46512c`, Noir `#26292e`, Jean `#3d5f8c` |
| Pantacourt | `pants_pantacourt` | Pants | 14 | 0.45 kg | nouveau | Kaki `#5c4f38`, Vert `#334c33`, Ardoise `#404552`, Olive `#46512c`, Noir `#26292e`, Jean `#3d5f8c` |
| Short | `pants_short` | Pants | 10 | 0.3 kg | nouveau | Kaki `#5c4f38`, Vert `#334c33`, Ardoise `#404552`, Olive `#46512c`, Noir `#26292e`, Jean `#3d5f8c` |

## Chaussures

| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |
|---|---|---|---|---|---|---|
| Rando montantes | `shoes_std` | Shoes | 0 | 1.0 kg | oui | Brun `#4c3826`, Noir `#1a1a1c`, Orange `#d9731f`, Blanc `#f4f4f2`, Gris `#8b8e93` |
| Baskets | `shoes_basses` | Shoes | 18 | 0.7 kg | oui | Brun `#4c3826`, Noir `#1a1a1c`, Orange `#d9731f`, Blanc `#f4f4f2`, Gris `#8b8e93` |
| Bottines | `shoes_bottine` | Shoes | 22 | 0.8 kg | nouveau | Brun `#4c3826`, Noir `#1a1a1c`, Orange `#d9731f`, Blanc `#f4f4f2`, Gris `#8b8e93` |

## Sellettes (selon la pratique)

| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |
|---|---|---|---|---|---|---|
| École / loisir | `harness_std` | Harness | 0 | 3.5 kg | oui | Gris `#40454c`, Bleu `#294c9e`, Orange `#e66b1a`, Noir `#121214`, Rouge `#a3262a`, Vert sapin `#2f5a3c` |
| Hike & fly (légère) | `harness_light` | Harness | 45 | 2.4 kg | oui | Gris `#40454c`, Bleu `#294c9e`, Orange `#e66b1a`, Noir `#121214`, Rouge `#a3262a`, Vert sapin `#2f5a3c` |
| Confort airbag | `harness_airbag` | Harness | 60 | 5.6 kg | oui | Gris `#40454c`, Bleu `#294c9e`, Orange `#e66b1a`, Noir `#121214`, Rouge `#a3262a`, Vert sapin `#2f5a3c` |
| Cross (cocon) | `harness_cocoon` | Harness | 60 | 4.4 kg | oui | Gris `#40454c`, Bleu `#294c9e`, Orange `#e66b1a`, Noir `#121214`, Rouge `#a3262a`, Vert sapin `#2f5a3c` |
| Acro | `harness_acro` | Harness | 75 | 6.2 kg | nouveau | Gris `#40454c`, Bleu `#294c9e`, Orange `#e66b1a`, Noir `#121214`, Rouge `#a3262a`, Vert sapin `#2f5a3c` |
