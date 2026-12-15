#!/usr/bin/env python3
# Planches de preuve du logo (bloc 2) : lisibilité 32/64/128, contrastes WCAG, variantes (dont monochrome), aperçus in situ.
# Lancé par : python3 tools/branding/generate_branding.py --proofs   (mêmes dépendances que le générateur)
# Sorties : docs/fr/preuves/2026-12-15-logo-*.jpg (JPG <= 1600 px).

import os
import tempfile

from PIL import Image, ImageDraw, ImageFont

PREFIX = "2026-12-15-logo-"


def run(g):
    out_dir = os.path.join(g.ROOT, "docs/fr/preuves")
    P = g.P
    tmp = tempfile.mkdtemp()

    def F(size, bold=False):
        return ImageFont.truetype(g.BOLD if bold else g.REGULAR, size)

    def rgb(h):
        h = h.lstrip("#")
        return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))

    def png(svg_text, w, h=None):
        p = os.path.join(tmp, f"r{len(os.listdir(tmp))}.png")
        g.render(svg_text, p, w, h)
        return Image.open(p).convert("RGBA")

    def save(im, name):
        im = im.convert("RGB")
        if im.width > 1600:
            im = im.resize((1600, round(im.height * 1600 / im.width)), Image.LANCZOS)
        path = os.path.join(out_dir, PREFIX + name + ".jpg")
        im.save(path, quality=90)
        print("preuve :", os.path.relpath(path, g.ROOT))

    WHITE, MUTED, GOLD = (255, 255, 255), rgb("#AEB8C0"), rgb(P["Gold"])

    def board(w, h, title, sub):
        im = Image.new("RGB", (w, h), rgb(P["Abyss"]))
        d = ImageDraw.Draw(im)
        d.text((40, 28), title, font=F(34, True), fill=WHITE)
        d.text((40, 74), sub, font=F(18), fill=MUTED)
        return im, d

    # ------------------------------------------------------------ 1. lisibilité 32 / 64 / 128 (compacte et horizontale)
    im, d = board(1600, 980, "Logo · lisibilité 32 / 64 / 128 px",
                  "Taille réelle (pixels du fichier), puis 32 px agrandi x4 sans lissage. Compacte = icône, favicon, Unity.")
    y = 120
    for theme, bgv in (("sombre", "sombre"), ("clair", "clair")):
        bg = rgb(P["Night"] if theme == "sombre" else P["Snow"])
        ink = WHITE if theme == "sombre" else rgb(P["Ink"])
        d.rectangle((40, y, 1560, y + 400), fill=bg)
        d.text((60, y + 12), f"Fond {theme}", font=F(20, True), fill=ink)
        comp = g.symbol_doc(bgv, True)
        x = 60
        for s in (128, 64, 32):
            t = png(comp, s)
            im.paste(t, (x, y + 60), t)
            d.text((x, y + 60 + s + 8), f"{s} px", font=F(16), fill=ink)
            x += s + 40
        z = png(comp, 32).resize((128, 128), Image.NEAREST)
        im.paste(z, (x, y + 60), z)
        d.text((x, y + 196), "32 px x4", font=F(16), fill=ink)
        # horizontal : hauteur 32, 64, 128 px
        txt, (lw, lh) = g.logo_horizontal(bgv)
        x2, yy = 720, y + 50
        for hpx in (128, 64, 32):
            wpx = round(lw * hpx / lh)
            t = png(txt, wpx, hpx)
            im.paste(t, (x2, yy), t)
            d.text((x2 + wpx + 12, yy + hpx // 2 - 10), f"h = {hpx} px", font=F(16), fill=ink)
            yy += hpx + 22
        y += 420
    d.text((40, 950), "Minimum : compacte 16 px (favicon), conseillée >= 32 px. Horizontale : 64 px de haut (zone de protection comprise), slogan lisible dès 96 px ; en dessous -> compacte.",
           font=F(18), fill=MUTED)
    save(im, "lisibilite")

    # ------------------------------------------------------------ 2. contrastes WCAG de chaque couleur du logo
    colors = [("Blanc", "White", "nom (sombre, mono, inversé)"), ("Brume", "Mist", "pilote, suspentes, slogan (sombre)"),
              ("Ardoise", "Slate", "voile (sombre)"), ("Or", "Gold", "détail du casque (sombre, inversé)"),
              ("Encre", "Ink", "pilote, nom (clair, mono)"), ("Crête", "Ridge", "voile (clair)"),
              ("Encre douce", "InkSoft", "slogan (clair)"), ("Or sur clair", "GoldOnLight", "détail du casque (clair)")]
    bgs = [("Nuit", P["Night"]), ("Abysse", P["Abyss"]), ("Neige", P["Snow"]), ("Teal profond", P["TealDeep"])]
    rows = []
    im, d = board(1600, 140 + 64 * (len(colors) + 1) + 220, "Logo · contrastes WCAG 2.x",
                  "Texte (nom, slogan) : AA >= 4,5:1. Formes graphiques (symbole) : >= 3:1 (critère 1.4.11). "
                  "En gras : la paire réellement utilisée par une variante.")
    used = {("White", "Night"), ("White", "Abyss"), ("Mist", "Night"), ("Mist", "Abyss"), ("Slate", "Night"),
            ("Slate", "Abyss"), ("Gold", "Night"), ("Gold", "Abyss"), ("Ink", "Snow"), ("Ridge", "Snow"),
            ("InkSoft", "Snow"), ("GoldOnLight", "Snow"), ("White", "TealDeep"), ("Gold", "TealDeep")}
    keyof = {v: k for k, v in P.items()}
    x0, y = 40, 130
    colw = [330, 250, 300, 300, 300]
    head = ["Couleur (rôle)", *[b[0] + " " + b[1] for b in bgs]]
    xs = [x0]
    for w_ in colw[:-1]:
        xs.append(xs[-1] + w_)
    for i, h in enumerate(head):
        d.text((xs[i], y), h, font=F(18, True), fill=GOLD)
    y += 40
    for label, key, role in colors:
        hexa = P[key]
        d.rounded_rectangle((xs[0], y + 4, xs[0] + 36, y + 40), 8, fill=rgb(hexa), outline=(90, 100, 110))
        d.text((xs[0] + 48, y), f"{label} {hexa}", font=F(18, True), fill=WHITE)
        d.text((xs[0] + 48, y + 24), role, font=F(13), fill=MUTED)
        for j, (bn, bh) in enumerate(bgs):
            r = g.contrast(hexa, bh)
            is_used = (key, keyof.get(bh, "")) in used or (key, {"#05080B": "Night", "#0E131A": "Abyss"}.get(bh, "")) in used
            verdict = "AAA" if r >= 7 else "AA" if r >= 4.5 else "AA gros / forme" if r >= 3 else "—"
            xx = xs[j + 1]
            d.rounded_rectangle((xx, y, xx + colw[j + 1] - 20, y + 48), 8, fill=rgb(bh),
                                outline=rgb(P["Gold"]) if is_used else None, width=3 if is_used else 1)
            d.text((xx + 12, y + 10), f"{r:.2f}:1 · {verdict}".replace(".", ","), font=F(20, is_used), fill=rgb(hexa))
            rows.append((label, hexa, bn, r, is_used))
        y += 64
    y += 20
    C = lambda a, b: f"{g.contrast(P[a], P[b]):.2f}:1".replace(".", ",")
    notes = [
        "Toutes les paires utilisées (cadre or) passent : texte >= 4,5:1 (AA), formes >= 3:1.",
        f"Le détail or du casque est détaché de la coque par deux fentes du fond : il se lit contre le FOND (Or / Nuit {C('Gold', 'Night')} ;",
        f"Or sur clair / Neige {C('GoldOnLight', 'Snow')} ; Or / Teal profond {C('Gold', 'TealDeep')}), pas contre la coque "
        f"(Or / Brume {C('Gold', 'Mist')} : contraste de teinte seul).",
        f"Monochrome : une seule encre (Encre / Neige {C('Ink', 'Snow')}, Blanc / Nuit {C('White', 'Night')}) ; le détail devient une fente.",
    ]
    for n_ in notes:
        d.text((40, y), n_, font=F(18), fill=MUTED)
        y += 30
    save(im, "contrastes")

    # ------------------------------------------------------------ 3. variantes + monochrome net
    im, d = board(1600, 1560, "Logo · 4 variantes + monochrome + compacte",
                  "Sombre (maître) · clair · monochrome encre / blanc · accent inversé (teal profond) ; compacte pour chaque fond.")
    y = 120
    for v, label in (("sombre", "Fond sombre (maître)"), ("clair", "Fond clair"), ("mono-encre", "Monochrome encre"),
                     ("mono-blanc", "Monochrome blanc"), ("inverse", "Accent inversé")):
        txt, (lw, lh) = g.logo_horizontal(v)
        t = png(txt, 1100, round(1100 * lh / lw))
        t = t.resize((round(t.width * 270 / t.height), 270), Image.LANCZOS)
        im.paste(t, (40, y), t)
        c = png(g.symbol_doc(v, True), 270)
        im.paste(c, (40 + t.width + 30, y), c)
        d.text((40 + t.width + 320, y + 10), label, font=F(18, True), fill=WHITE)
        y += 286
    save(im, "variantes")

    # ------------------------------------------------------------ 4. in situ : page de jeu (pochette 630 x 500)
    W, H = 1600, 1090
    im = Image.new("RGB", (W, H), (34, 34, 38))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, W, 56), fill=(24, 24, 28))
    d.text((24, 16), "maquette · page de jeu (vitrine d'une plateforme de jeux indépendants)", font=F(18), fill=(170, 170, 175))
    d.rectangle((140, 90, 1460, 1090), fill=(250, 250, 250))
    cover = Image.open(os.path.join(g.OUT, "itch-cover-630x500.png")).convert("RGB")
    # grille de vignettes (la pochette est affichée en 315 x 250 dans une liste)
    d.text((180, 116), "Jeux de simulation · nouveautés", font=F(26, True), fill=(30, 30, 30))
    for i in range(4):
        x = 180 + i * 320
        if i == 1:
            im.paste(cover.resize((300, 238), Image.LANCZOS), (x, 170))
            d.text((x, 418), "Ch'Mickair", font=F(20, True), fill=(30, 30, 30))
            d.text((x, 446), "Simulateur de vol libre (parapente)", font=F(16), fill=(90, 90, 90))
        else:
            d.rectangle((x, 170, x + 300, 408), fill=(205, 208, 212))
            d.rectangle((x, 422, x + 160, 440), fill=(210, 210, 210))
            d.rectangle((x, 450, x + 240, 464), fill=(228, 228, 228))
    d.text((180, 510), "Pochette pleine taille (630 x 500)", font=F(22, True), fill=(30, 30, 30))
    im.paste(cover, (180, 550))
    d.text((850, 560), "Ch'Mickair", font=F(40, True), fill=(20, 20, 20))
    d.text((850, 616), "Simulateur de vol libre Hike & Fly", font=F(22), fill=(80, 80, 80))
    for k in range(5):
        d.rectangle((850, 680 + k * 34, 850 + (520 if k % 2 == 0 else 440), 696 + k * 34), fill=(225, 225, 228))
    d.rounded_rectangle((850, 880, 1100, 930), 6, fill=rgb(P["Teal"]))
    d.text((890, 893), "Télécharger", font=F(20, True), fill=rgb(P["Ink"]))
    save(im, "insitu-itch")

    # ------------------------------------------------------------ 5. in situ : écran titre simulé (1600 x 900)
    sp = Image.open(os.path.join(g.OUT, "splash-1600x900.png")).convert("RGBA")
    ov = Image.new("RGBA", sp.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(ov)
    labels = (("Jouer", True), ("Missions", False), ("Équipement", False), ("Réglages", False), ("Quitter", False))
    x = (1600 - (len(labels) * 196 - 16)) // 2
    for lab, primary in labels:
        d.rounded_rectangle((x, 640, x + 180, 692), 12, fill=rgb(P["Teal"]) + (255,) if primary else rgb(P["Ridge"]) + (235,))
        tw_ = d.textlength(lab, font=F(22, True))
        d.text((x + 90 - tw_ / 2, 652), lab, font=F(22, True), fill=rgb(P["Ink"]) if primary else WHITE)
        x += 196
    d.text((24, 862), "v0.33 · FR / EN / ES · F1 aide", font=F(16), fill=MUTED)
    d.text((1200, 862), "maquette (écran refait au bloc 4)", font=F(16), fill=MUTED)
    save(Image.alpha_composite(sp, ov), "insitu-titre")

    # ------------------------------------------------------------ 6. in situ : coin GitHub (aperçu social dans une carte de lien)
    im = Image.new("RGB", (1600, 900), (13, 17, 23))
    d = ImageDraw.Draw(im)
    d.text((40, 30), "maquette · aperçu social du dépôt (carte de lien partagée dans une messagerie)", font=F(18), fill=(139, 148, 158))
    d.rounded_rectangle((40, 80, 1000, 860), 12, fill=(22, 27, 34), outline=(48, 54, 61))
    soc = Image.open(os.path.join(g.OUT, "github-social-1280x640.png")).convert("RGB").resize((920, 460), Image.LANCZOS)
    im.paste(soc, (60, 100))
    d.text((60, 580), "chmick15 / chmickair", font=F(26, True), fill=(230, 237, 243))
    d.text((60, 624), "Simulateur de vol libre Hike & Fly — parapente, budget 0 €.", font=F(20), fill=(139, 148, 158))
    d.text((60, 670), "github.com", font=F(18), fill=(88, 166, 255))
    # coin : avatar et icône d'onglet
    d.text((1060, 90), "Icône d'onglet / favicon (32 px, réel)", font=F(18, True), fill=(230, 237, 243))
    tab = (1060, 130, 1540, 180)
    d.rounded_rectangle(tab, 8, fill=(33, 38, 45))
    fav = png(g.symbol_doc("sombre", True), 32)
    im.paste(fav, (1072, 139), fav)
    d.text((1116, 142), "Ch'Mickair — simulateur", font=F(18), fill=(230, 237, 243))
    d.text((1060, 220), "Avatar d'organisation (128 px)", font=F(18, True), fill=(230, 237, 243))
    av = png(g.symbol_doc("sombre", True, radius=64), 128)
    im.paste(av, (1060, 256), av)
    d.text((1060, 420), "En-tête du README (fond clair / sombre)", font=F(18, True), fill=(230, 237, 243))
    for k, v in enumerate(("sombre", "clair")):
        txt, (lw, lh) = g.logo_horizontal(v)
        t = png(txt, 480, round(480 * lh / lw))
        im.paste(t, (1060, 456 + k * (t.height + 16)), t)
    save(im, "insitu-github")
    return rows
