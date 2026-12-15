#!/usr/bin/env python3
"""Planche de la charte graphique Ch'Mickair (identité visuelle, bloc 1).

Lit la palette nommée dans la SOURCE UNIQUE (unity/ChMickair/Assets/Scripts/Sim/Hud/BrandPalette.cs, tableau `Swatches`),
recalcule les contrastes WCAG des paires principales (même formule que ItemStatuses.Contrast / BrandPaletteTests) et dessine :
  1. la palette (pastilles, nom, hex, usage), groupée 60 / 30 / 10 + action, destructif, neutres, états, clair ;
  2. la règle 60 / 30 / 10 en barre ;
  3. Sora Regular / Bold (échantillons fr / en / es, tailles du kit), chiffres proportionnels vs tabulaires (tnum) ;
  4. les paires de contraste, fond sombre ET clair, avec leur ratio et le niveau atteint.
Sortie : docs/fr/preuves/2026-12-15-charte-graphique-planche.jpg (1600 px de large, JPG).
Usage : python3 tools/branding/charte_board.py [sortie.jpg]
"""
import os
import re
import sys

from PIL import Image, ImageDraw, ImageFont, features

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "unity/ChMickair/Assets/Scripts/Sim/Hud/BrandPalette.cs")
FONTS = os.path.join(ROOT, "unity/ChMickair/Assets/Fonts/Sora")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "docs/fr/preuves/2026-12-15-charte-graphique-planche.jpg")


def lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def srgb(c):
    c = max(0.0, min(1.0, c))
    return 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055


def h2f(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def lum(c):
    r, g, b = map(lin, c)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(a, b):
    la, lb = lum(a), lum(b)
    return (max(la, lb) + 0.05) / (min(la, lb) + 0.05)


def over(top, alpha, under):
    return tuple(srgb(alpha * lin(t) + (1 - alpha) * lin(u)) for t, u in zip(top, under))


def to255(c):
    return tuple(round(x * 255) for x in c)


src = open(SRC, encoding="utf-8").read()
swatches = re.findall(r'new Swatch\("([^"]+)", "(#[0-9A-F]{6})", PaletteGroup\.(\w+), "([^"]+)"\)', src)
P = {n: h2f(x) for n, x, _, _ in swatches}
GROUPS = [("Dominant", "60 % · dominante (nuit)"), ("Secondary", "30 % · secondaire (crêtes, voile, cartes)"),
          ("Accent", "10 % · accent or (événements, focus, détails)"), ("Action", "Action · teal (bouton principal)"),
          ("Destructive", "Destructif · brique et rouge"), ("Neutral", "Neutres (texte, filets)"),
          ("Light", "Fond clair"), ("State", "États (réservés aux états)")]

W, H = 1600, 2700
img = Image.new("RGB", (W, H), to255(P["Abysse"]))
d = ImageDraw.Draw(img)
reg = os.path.join(FONTS, "Sora-Regular.ttf")
bold = os.path.join(FONTS, "Sora-Bold.ttf")


def F(size, b=False):
    return ImageFont.truetype(bold if b else reg, size)


WHITE = (255, 255, 255)
MUTED = to255(over((1, 1, 1), 0.68, P["Abysse"]))
GOLD = to255(P["Or"])
d.text((48, 36), "Ch'Mickair — charte graphique", font=F(44, True), fill=WHITE)
d.text((48, 96), "Palette unique (UI et logo) · Sora Regular + Bold (SIL OFL 1.1) · WCAG AA partout, AAA HUD / valeurs / messages",
       font=F(20), fill=MUTED)

# 1. Palette
y = 150
x0 = 48
for key, title in GROUPS:
    items = [s for s in swatches if s[2] == key]
    d.text((x0, y), title, font=F(20, True), fill=GOLD)
    y += 32
    x = x0
    for name, hexa, _, usage in items:
        if x + 180 > W - 48:
            x = x0
            y += 120
        c = to255(h2f(hexa))
        d.rounded_rectangle((x, y, x + 168, y + 60), radius=12, fill=c, outline=(255, 255, 255, 40) if lum(h2f(hexa)) < 0.03 else None)
        ink = (18, 20, 18) if contrast((0.07, 0.08, 0.07), h2f(hexa)) > contrast((1, 1, 1), h2f(hexa)) else WHITE
        d.text((x + 10, y + 34), hexa, font=F(16, True), fill=ink)
        d.text((x, y + 66), name, font=F(16, True), fill=WHITE)
        words, line, lines = usage.split(), "", []
        for wd in words:
            t = (line + " " + wd).strip()
            if d.textlength(t, font=F(13)) > 168:
                lines.append(line)
                line = wd
            else:
                line = t
        lines.append(line)
        d.text((x, y + 88), lines[0] + ("…" if len(lines) > 1 else ""), font=F(13), fill=MUTED)
        x += 184
    y += 128

# 2. Règle 60 / 30 / 10
d.text((x0, y), "Règle 60 / 30 / 10 (surface d'un écran)", font=F(20, True), fill=GOLD)
y += 34
bw = W - 96
parts = [(0.60, P["Nuit"], "60 % nuit"), (0.30, P["Crête"], "30 % crête"), (0.07, P["Or"], "10 % or"), (0.03, P["Teal"], "")]
x = x0
for share, col, lab in parts:
    w = int(bw * share)
    d.rectangle((x, y, x + w, y + 48), fill=to255(col))
    ink = (18, 20, 18) if lum(col) > 0.3 else WHITE
    d.text((x + 10, y + 13), lab, font=F(17, True), fill=ink)
    x += w
y += 76

# 3. Typographie
d.text((x0, y), "Typographie · Sora (2 graisses)", font=F(20, True), fill=GOLD)
y += 36
samples = [(34, True, "Display 34 · Voler, c'est lire le ciel"), (26, True, "Title 26 · Flying means reading the sky"),
           (21, True, "Heading 21 · Volar es leer el cielo"), (18, False, "Body 18 · Thermique à 3 h, vent d'ouest 15 km/h, plafond 2 400 m."),
           (18, False, "Caption 18 · Atterrissage conseillé : Mosses · ¿Despegar ahora? Œuvre, ça, ñ, ü, é — « guillemets »")]
for size, b, text in samples:
    d.text((x0, y), text, font=F(size, b), fill=WHITE)
    y += int(size * 1.5)
y += 8
num_feat = features.check("raqm")
d.text((x0, y), "Chiffres : proportionnels (défaut)", font=F(16), fill=MUTED)
d.text((x0 + 560, y), "tabulaires (tnum ; dans le jeu : <mspace=0.676em>)", font=F(16), fill=MUTED)
y += 26
for v in ["+1.1 m/s", "-0.8 m/s", "1 834 m", "11 111 m"]:
    d.text((x0, y), v, font=F(28, True), fill=WHITE)
    if num_feat:
        d.text((x0 + 560, y), v, font=F(28, True), fill=WHITE, features=["tnum"])
    else:  # repli : chiffres centrés dans des cases de 0,676 em
        cx, f = x0 + 560, F(28, True)
        for ch in v:
            adv = 0.676 * 28 if ch.isdigit() else d.textlength(ch, font=f)
            off = (adv - d.textlength(ch, font=f)) / 2 if ch.isdigit() else 0
            d.text((cx + off, y), ch, font=f, fill=WHITE)
            cx += adv
    y += 38
y += 20

# 4. Contrastes (même calcul que BrandPaletteTests ; fonds translucides composés sur une scène blanche = pire cas)
d.text((x0, y), "Contrastes WCAG (pire scène : neige blanche pour les fonds translucides)", font=F(20, True), fill=GOLD)
y += 36
white = (1, 1, 1)
menu_bg = over(P["Nuit"], 0.92, over(P["Voile d'écran"], 0.88, white))
hud_bg = over(P["Nuit"], 0.96, white)
alert_bg = over(P["Fond d'alerte"], 0.96, white)
pairs_dark = [("Texte 95 %", over(white, 0.95, menu_bg), menu_bg, 7), ("Texte atténué 68 %", over(white, 0.68, menu_bg), menu_bg, 4.5),
              ("Or · titre", P["Or"], menu_bg, 7), ("Teal · lien", P["Teal"], menu_bg, 4.5),
              ("HUD valeur", over(white, 0.95, hud_bg), hud_bg, 7), ("HUD or", P["Or"], hud_bg, 7),
              ("HUD succès", P["Succès"], hud_bg, 7), ("HUD danger*", P["Danger"], hud_bg, 4.5),
              ("Alerte*", P["Alerte"], alert_bg, 4.5), ("Encre / teal", P["Encre"], P["Teal"], 7),
              ("Encre / or", P["Encre"], P["Or"], 7), ("Encre / or sourd", P["Encre"], P["Or sourd"], 4.5)]
pairs_light = [("Encre / neige", P["Encre"], P["Neige"], 7), ("Encre douce / neige", P["Encre douce"], P["Neige"], 7),
               ("Crête / neige", P["Crête"], P["Neige"], 7), ("Teal profond / neige", P["Teal profond"], P["Neige"], 4.5),
               ("Or sur clair / neige", P["Or sur clair"], P["Neige"], 4.5), ("Rouge sur clair", P["Rouge sur clair"], P["Neige"], 4.5),
               ("Encre / touche", P["Encre"], P["Touche"], 7), ("Blanc / teal profond", white, P["Teal profond"], 4.5)]
cw, ch = 240, 84
for row in (pairs_dark, pairs_light):
    x = x0
    for name, fg, bg, need in row:
        if x + cw > W - 40:
            x = x0
            y += ch + 12
        r = contrast(fg, bg)
        lvl = "AAA" if r >= 7 else ("AA" if r >= 4.5 else "ÉCHEC")
        d.rounded_rectangle((x, y, x + cw - 12, y + ch), radius=12, fill=to255(bg), outline=to255(P["Crête"]))
        d.text((x + 12, y + 8), name, font=F(17, True), fill=to255(fg))
        d.text((x + 12, y + 42), f"{r:0.2f}:1 · {lvl}", font=F(22, True), fill=to255(fg))
        x += cw
    y += ch + 24
d.text((x0, y), "* sur la neige plein cadre : AA garanti (AAA jusqu'à une scène gris moyen, prouvé par BrandPaletteTests).",
       font=F(15), fill=MUTED)
y += 40
img = img.crop((0, 0, W, min(H, y)))
os.makedirs(os.path.dirname(OUT), exist_ok=True)
img.save(OUT, quality=90)
print("planche :", OUT, img.size, "· couleurs :", len(swatches), "· tnum :", num_feat)

# Pastilles du tableau de la charte (docs/fr/charte/pastilles/<HEX>.png, 40 × 24, coins 6 px).
PAST = os.path.join(ROOT, "docs/fr/charte/pastilles")
os.makedirs(PAST, exist_ok=True)
for name, hexa, _, _ in swatches:
    p = Image.new("RGBA", (40, 24), (0, 0, 0, 0))
    ImageDraw.Draw(p).rounded_rectangle((0, 0, 39, 23), radius=6, fill=to255(h2f(hexa)) + (255,), outline=(128, 128, 128, 255))
    p.save(os.path.join(PAST, hexa.lstrip("#") + ".png"))
print("pastilles :", PAST, len(swatches))
