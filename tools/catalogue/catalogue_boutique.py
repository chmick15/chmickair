"""Catalogue boutique proposé (aperçu du pilote) — source unique.

Génère :
  proposition/catalogue-boutique.json          (données lues par apercu-pilote.html, injectées dans la page)
  proposition/CATALOGUE-BOUTIQUE.md            (tableau lisible : catégories, modèles, coloris, prix)
  proposition/ClothingRange.propositions.cs.txt (lignes au format de Sim/Items/ClothingRange.cs, à intégrer)

Format aligné sur le jeu : un ARTICLE = modèle × coloris (ShopCatalog.ArticleId = clé modèle + "_" + coloris).
Les modèles « existant: True » reprennent les clés, prix et poids de ClothingRange.cs ; les autres sont des propositions.
Usage : python3 -I tools/catalogue/catalogue_boutique.py   (depuis la racine du dépôt)
"""
import json, pathlib, re

RACINE = pathlib.Path(__file__).resolve().parents[2]
PROP = RACINE / "proposition"

def h(r, g, b):  # RVB 0..1 (format du jeu) -> #rrggbb
    return "#%02x%02x%02x" % tuple(round(max(0, min(1, v)) * 255) for v in (r, g, b))

# --- coloris (clé stable, nom affiché, couleur) ---
C = lambda k, n, hx: {"key": k, "nom": n, "hex": hx}
CASQUE = [C("blanc", "Blanc", h(.92, .92, .89)), C("noir", "Noir", h(.07, .07, .08)), C("rouge", "Rouge", h(.80, .12, .10)),
          C("bleu", "Bleu", h(.30, .62, .92)), C("jaune", "Jaune", h(.96, .80, .12))]
# NPB Aéro 2.0 : coloris satinés repris des coloris du casque de référence (menthe, noir, olive, rouge doux, jaune acide)
# + propositions (blanc, orange, lilas, bleu nuit)
NPB = [C("menthe", "Menthe satiné", "#7cc8ae"), C("noir_satin", "Noir satiné", "#1b1d1f"), C("olive", "Olive satiné", "#6b7048"),
       C("rouge_doux", "Rouge doux satiné", "#c9524a"), C("jaune_acide", "Jaune acide satiné", "#d8e04a"),
       C("blanc_satin", "Blanc satiné", "#e9e8e2"), C("orange_satin", "Orange satiné", "#e0752e"),
       C("lilas", "Lilas satiné", "#b4a3d6"), C("bleu_nuit", "Bleu nuit satiné", "#243a63")]
ECRAN = [C("miroir_argent", "Miroir argent", "#cfd6de"), C("miroir_bleu", "Miroir bleu iridium", "#5b8fd6"),
         C("fume", "Fumé", "#3a4652"), C("clair", "Clair", "#dfe8ee")]
SELLETTE = [C("gris", "Gris", h(.25, .27, .30)), C("bleu", "Bleu", h(.16, .30, .62)), C("orange", "Orange", h(.90, .42, .10)),
            C("noir", "Noir", h(.07, .07, .08)), C("rouge", "Rouge", "#a3262a"), C("vert", "Vert sapin", "#2f5a3c")]
VESTE = [C("bleu", "Bleu", h(.16, .36, .78)), C("rouge", "Rouge", h(.80, .14, .12)), C("vert", "Vert", h(.14, .42, .24)),
         C("jaune", "Jaune", h(.95, .78, .14)), C("noir", "Noir", h(.08, .08, .09)), C("orange", "Orange", "#e1541e")]
HAUT_TISSU = [C("noir", "Noir", "#151518"), C("blanc", "Blanc cassé", "#e9e3d2"), C("bordeaux", "Bordeaux", "#7a1f2b"),
              C("gris", "Gris chiné", "#8a8d92"), C("bleu", "Bleu", "#2f5fa8"), C("vert", "Vert d'eau", "#6fa58f")]
BAS = [C("kaki", "Kaki", h(.36, .31, .22)), C("vert", "Vert", h(.20, .30, .20)), C("ardoise", "Ardoise", h(.25, .27, .32)),
       C("olive", "Olive", "#46512c"), C("noir", "Noir", "#26292e"), C("jean", "Jean", "#3d5f8c")]
CHAUSS = [C("brun", "Brun", h(.30, .22, .15)), C("noir", "Noir", h(.10, .10, .11)), C("orange", "Orange", h(.85, .45, .12)),
          C("blanc", "Blanc", "#f4f4f2"), C("gris", "Gris", "#8b8e93")]
TETE_SOL = [C("rouge", "Rouge", "#c0392b"), C("bleu", "Bleu pétrole", "#2d6a8f"), C("noir", "Noir", "#1a1b1e"),
            C("moutarde", "Moutarde", "#c79a2c"), C("prune", "Prune", "#6b2d5c"), C("blanc", "Blanc", "#ecebe6")]

def M(key, nom, slot, prix, kg, style, coloris, apercu, existant=False, effet="None", desc=""):
    return {"key": key, "nom": nom, "slot": slot, "prix": prix, "kg": kg, "style": style, "effet": effet,
            "existant": existant, "apercu": apercu, "desc": desc, "coloris": coloris}

CATEGORIES = [
    {"id": "casques", "nom": "Casques de vol", "modeles": [
        M("helmet_std", "Casque ouvert", "Helmet", 0, 0.6, "HelmetBowl", CASQUE, {"tetiere": "casque", "couleur": "casque"}, True,
          desc="Casque de parapente ouvert : couvre-oreilles, petite visière, bord caoutchouc."),
        M("helmet_bol", "Casque bol skate", "Helmet", 12, 0.45, "HelmetSkate", CASQUE, {"tetiere": "bol", "couleur": "casque"},
          desc="Bol léger sans couvre-oreilles, aérations rondes."),
        M("helmet_pro", "Intégral classique", "Helmet", 18, 0.9, "HelmetFull", CASQUE, {"tetiere": "integral", "couleur": "casque"}, True,
          desc="Intégral de descente : mentonnière, écran fumé, logos NPB."),
        M("helmet_npb_aero", "NPB Aéro 2.0", "Helmet", 34, 1.1, "HelmetAero", NPB, {"tetiere": "npbAero", "couleur": "casque"},
          desc="Intégral aérodynamique inspiré du casque de descente de référence : coque satinée en goutte, grand écran "
               "intégré à pivots, aérations de mentonnière, gros logo NPB. Écran au choix (catégorie Écrans)."),
    ]},
    {"id": "ecrans", "nom": "Écrans (NPB Aéro 2.0)", "modeles": [
        M("visor_npb", "Écran NPB Aéro", "Accessory", 9, 0.08, "VisorAero", ECRAN, {"ecran": True},
          desc="Écran de rechange du NPB Aéro 2.0 (un coloris = un article)."),
    ]},
    {"id": "couvrechefs", "nom": "Casquettes & bonnets (au sol)", "modeles": [
        M("cap_std", "Casquette", "Headwear", 6, 0.08, "CapStd", TETE_SOL, {"tetiere": "casquette", "couleur": "casque"},
          desc="Casquette ajustée ; se porte aussi à l'envers (option de port, même article)."),
        M("beanie_std", "Bonnet", "Headwear", 7, 0.08, "BeanieStd", TETE_SOL, {"tetiere": "bonnet", "couleur": "casque"}),
        M("beanie_pompon", "Bonnet à pompon", "Headwear", 9, 0.1, "BeaniePompom", TETE_SOL, {"tetiere": "bonnetPompon", "couleur": "casque"}),
    ]},
    {"id": "hauts", "nom": "Hauts", "modeles": [
        M("jacket_std", "Veste zippée", "Jacket", 0, 0.4, "JacketStd", VESTE, {"haut": "veste", "couleur": "veste"}, True),
        M("jacket_pull", "Pull col roulé", "Jacket", 16, 0.5, "JacketKnit", HAUT_TISSU, {"haut": "pull", "couleur": "veste"}),
        M("jacket_tee", "Tee-shirt", "Jacket", 8, 0.15, "JacketTee", HAUT_TISSU, {"haut": "tee", "couleur": "veste"}),
        M("jacket_court", "Haut court col montant", "Jacket", 12, 0.2, "JacketCrop", HAUT_TISSU, {"haut": "court", "couleur": "veste"}),
    ]},
    {"id": "bas", "nom": "Bas", "modeles": [
        M("pants_std", "Pantalon", "Pants", 0, 0.7, "PantsStd", BAS, {"bas": "pantalon", "couleur": "pantalon"}, True),
        M("pants_rando", "Pantalon cargo", "Pants", 18, 0.6, "PantsCargo", BAS, {"bas": "cargo", "couleur": "pantalon"}, True),
        M("pants_pantacourt", "Pantacourt", "Pants", 14, 0.45, "PantsCapri", BAS, {"bas": "pantacourt", "couleur": "pantalon"}),
        M("pants_short", "Short", "Pants", 10, 0.3, "PantsShort", BAS, {"bas": "short", "couleur": "pantalon"}),
    ]},
    {"id": "chaussures", "nom": "Chaussures", "modeles": [
        M("shoes_std", "Rando montantes", "Shoes", 0, 1.0, "ShoesHigh", CHAUSS, {"chaussures": "rando", "couleur": "chaussures"}, True),
        M("shoes_basses", "Baskets", "Shoes", 18, 0.7, "ShoesLow", CHAUSS, {"chaussures": "basket", "couleur": "chaussures"}, True),
        M("shoes_bottine", "Bottines", "Shoes", 22, 0.8, "ShoesBoot", CHAUSS, {"chaussures": "bottine", "couleur": "chaussures"}),
    ]},
    {"id": "sellettes", "nom": "Sellettes (selon la pratique)", "modeles": [
        M("harness_std", "École / loisir", "Harness", 0, 3.5, "HarnessStd", SELLETTE, {"sellette": "std", "couleur": "sellette"}, True,
          desc="Assise ouverte et dossier mousse : la sellette de l'école et des vols du dimanche."),
        M("harness_light", "Hike & fly (légère)", "Harness", 45, 2.4, "HarnessLight", SELLETTE, {"sellette": "light", "couleur": "sellette"}, True,
          desc="Sangles et panneau dorsal fin, sans mousse : se plie dans le sac de marche."),
        M("harness_airbag", "Confort airbag", "Harness", 60, 5.6, "HarnessAirbag", SELLETTE, {"sellette": "airbag", "couleur": "sellette"}, True,
          desc="Gros airbag sous l'assise et dans le dos : protection maximale au décollage et à l'atterrissage."),
        M("harness_cocoon", "Cross (cocon)", "Harness", 60, 4.4, "HarnessCocoon", SELLETTE, {"sellette": "cocoon", "couleur": "sellette"}, True,
          effet="Cocoon", desc="Cocon qui enveloppe les jambes et carénage arrière : moins de traînée pour le cross."),
        M("harness_acro", "Acro", "Harness", 75, 6.2, "HarnessAcro", SELLETTE, {"sellette": "acro", "couleur": "sellette"},
          desc="Assise basse, grosse protection dorsale et deux conteneurs de secours ventraux (voltige)."),
    ]},
]

def main():
    data = {"categories": CATEGORIES}
    (PROP / "catalogue-boutique.json").write_text(json.dumps(data, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    # injection dans la page (bloc <script type="application/json" id="catalogue">)
    page = PROP / "apercu-pilote.html"
    s = page.read_text(encoding="utf-8")
    bloc = '<script type="application/json" id="catalogue">' + json.dumps(data, ensure_ascii=False) + "</script>"
    if 'id="catalogue"' in s:
        s = re.sub(r'<script type="application/json" id="catalogue">.*?</script>', lambda m: bloc, s, flags=re.S)
    else:
        s = s.replace('<script type="importmap">', bloc + '\n<script type="importmap">', 1)
    page.write_text(s, encoding="utf-8")
    # tableau lisible
    n_art = sum(len(m["coloris"]) for c in CATEGORIES for m in c["modeles"])
    L = ["# Catalogue boutique proposé (aperçu du pilote)", "",
         "Généré par `tools/catalogue/catalogue_boutique.py` — ne pas éditer à la main.", "",
         "Un **article** = modèle × coloris (comme `ShopCatalog` du jeu : identifiant `clé_coloris`).",
         "« Existant » = modèle déjà présent dans `ClothingRange.cs` (clé, prix et poids repris) ; sinon proposition.", "",
         f"**{len(CATEGORIES)} catégories · {sum(len(c['modeles']) for c in CATEGORIES)} modèles · {n_art} articles (modèle × coloris)**", ""]
    for c in CATEGORIES:
        L += [f"## {c['nom']}", "", "| Modèle | Clé | Emplacement | Prix | Poids | Existant | Coloris |", "|---|---|---|---|---|---|---|"]
        for m in c["modeles"]:
            col = ", ".join(f"{k['nom']} `{k['hex']}`" for k in m["coloris"])
            L.append(f"| {m['nom']} | `{m['key']}` | {m['slot']} | {m['prix']} | {m['kg']} kg | {'oui' if m['existant'] else 'nouveau'} | {col} |")
        L.append("")
    (PROP / "CATALOGUE-BOUTIQUE.md").write_text("\n".join(L), encoding="utf-8")
    # proposition C# (format ClothingRange.cs)
    cs = ["// Proposition (aperçu du pilote) — lignes au format de Sim/Items/ClothingRange.cs. NON compilé : à intégrer à la main.",
          "// Nouveaux ClothingStyle à ajouter à l'enum et à construire dans PilotRig : "
          + ", ".join(sorted({m['style'] for c in CATEGORIES for m in c['modeles'] if not m['existant']})) + ".",
          "// Nouveaux ShopSlot proposés : Headwear (casquettes/bonnets portés au sol). Les écrans sont des accessoires du casque NPB Aéro.", ""]
    for c in CATEGORIES:
        for m in c["modeles"]:
            pal = "Palette_" + m["key"]
            cs.append(f"static readonly ClothingColour[] {pal} = {{ " + ", ".join(
                f'C("{k["key"]}", {int(k["hex"][1:3],16)/255:.2f}f, {int(k["hex"][3:5],16)/255:.2f}f, {int(k["hex"][5:7],16)/255:.2f}f)' for k in m["coloris"]) + " };")
    cs.append("")
    for c in CATEGORIES:
        cs.append(f"// {c['nom']}")
        for m in c["modeles"]:
            cs.append(f'{"// (existant) " if m["existant"] else ""}M("{m["key"]}", ShopSlot.{m["slot"]}, {m["prix"]}, {m["kg"]}f, ArticleEffect.{m["effet"]}, ClothingStyle.{m["style"]}, Palette_{m["key"]}),')
    (PROP / "ClothingRange.propositions.cs.txt").write_text("\n".join(cs) + "\n", encoding="utf-8")
    print(f"{len(CATEGORIES)} catégories, {sum(len(c['modeles']) for c in CATEGORIES)} modèles, {n_art} articles")

if __name__ == "__main__":
    main()
