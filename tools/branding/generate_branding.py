#!/usr/bin/env python3
# Identité visuelle de Ch'Mickair, bloc 2 (logo, 15/12/2026) : TOUT le logo est régénéré par cette commande.
#
#   python3 tools/branding/generate_branding.py
#
# Dépendances (hors dépôt, dans un venv local) : fonttools, uharfbuzz, pillow ; outil `rsvg-convert` (librsvg).
#   python3 -m venv /tmp/venv-branding && /tmp/venv-branding/bin/pip install fonttools uharfbuzz pillow
#   /tmp/venv-branding/bin/python tools/branding/generate_branding.py
#
# Couleurs : lues dans unity/ChMickair/Assets/Scripts/Sim/Hud/BrandPalette.cs (source unique de la charte).
# Police : Sora Bold / Regular (SIL OFL 1.1, unity/ChMickair/Assets/Fonts/Sora/). Le texte est CONVERTI EN TRACÉS dans
# les SVG (aucune police requise pour les afficher). Symbole : dessin géométrique original (pilote de dos, casque intégral,
# sellette, voile de parapente basse et large à caissons et stabilos, suspentes en V vers deux élévateurs).
# Doc : docs/fr/charte-graphique.md § 9 (logo : variantes, zone de protection, tailles minimales, interdits).
#
# Sorties (branding/) :
#   logo-sombre.svg (MAÎTRE : horizontal, fond Abysse -> Nuit), logo-clair.svg, logo-mono-encre.svg, logo-mono-blanc.svg,
#   logo-inverse.svg (accent inversé, fond Teal profond), logo-empile-sombre.svg (symbole au-dessus du nom),
#   symbole.svg (symbole complet), symbole-compact.svg (version compacte, lisible à 32 px),
#   icone-32.png, icone-64.png, icone-128.png, icone-512.png, logo-sombre-1200.png, logo-clair-1200.png,
#   itch-cover-630x500.png, github-social-1280x640.png, splash-1600x900.png, splash-21x9-2520x1080.png
# et unity/ChMickair/Assets/Branding/icon.png (1024 px, icône du jeu, lue par Assets/Editor/AppIcon.cs) + PlayerIcon.icns
# (Mac, copiée dans l'app par tools/package_release.sh ; régénérée avec iconutil sur macOS), et les copies 512 px
# screenshots/00_icone.png + github/screenshots/00_icone.png (README publics, vidéos promo).
# --proofs : planches de preuve (JPG <= 1600 px) dans docs/fr/preuves/2026-12-15-logo-*.jpg.

import math
import os
import random
import re
import subprocess
import sys
import tempfile

import uharfbuzz as hb
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "branding")
PALETTE_CS = os.path.join(ROOT, "unity/ChMickair/Assets/Scripts/Sim/Hud/BrandPalette.cs")
FONT_DIR = os.path.join(ROOT, "unity/ChMickair/Assets/Fonts/Sora")
BOLD = os.path.join(FONT_DIR, "Sora-Bold.ttf")
REGULAR = os.path.join(FONT_DIR, "Sora-Regular.ttf")
UNITY_ICON = os.path.join(ROOT, "unity/ChMickair/Assets/Branding/icon.png")
# copies de l'icône (512 px, RGB) affichées par les README publics et les vidéos promo (tools/promo_video*.sh)
ICON_COPIES = [os.path.join(ROOT, "screenshots/00_icone.png"), os.path.join(ROOT, "github/screenshots/00_icone.png")]
UNITY_ICNS = os.path.join(ROOT, "unity/ChMickair/Assets/Branding/PlayerIcon.icns")

NAME = "Ch’Mickair"          # apostrophe typographique dans le logo
SLOGAN = "SABÍA QUE VOLARÍA"       # espagnol, conservé dans toutes les langues


# ------------------------------------------------------------------ palette (source unique : BrandPalette.cs)
def read_palette(path=PALETTE_CS):
    src = open(path, encoding="utf-8").read()
    pal = dict(re.findall(r'static readonly Rgb (\w+) = FromHex\("(#[0-9A-Fa-f]{6})"\)', src))
    need = ("Night", "Abyss", "Ridge", "RidgeLow", "RidgeHigh", "Slate", "Mist", "Gold", "GoldDeep", "GoldOnLight",
            "TealDeep", "White", "Ink", "InkSoft", "Snow")
    missing = [n for n in need if n not in pal]
    if missing:
        sys.exit(f"BrandPalette.cs : couleurs introuvables {missing}")
    return {k: v.upper() for k, v in pal.items()}


P = read_palette()


def lum(hexa):
    def ch(c):
        c = int(c, 16) / 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    h = hexa.lstrip("#")
    return 0.2126 * ch(h[0:2]) + 0.7152 * ch(h[2:4]) + 0.0722 * ch(h[4:6])


def contrast(a, b):
    la, lb = sorted((lum(a), lum(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


# ------------------------------------------------------------------ variantes (rôle -> couleur)
# fond : (haut, bas) ; un seul ton = aplat. detail=None : pas d'or (la fente du casque reste, en négatif).
VARIANTS = {
    "sombre":    dict(bg=(P["Abyss"], P["Night"]), wing=P["Slate"], body=P["Mist"], lines=P["Mist"], detail=P["Gold"],
                      name=P["White"], slogan=P["Mist"]),
    "clair":     dict(bg=(P["Snow"],), wing=P["Ridge"], body=P["Ink"], lines=P["Ink"], detail=P["GoldOnLight"],
                      name=P["Ink"], slogan=P["InkSoft"]),
    "mono-encre": dict(bg=(P["Snow"],), wing=P["Ink"], body=P["Ink"], lines=P["Ink"], detail=None,
                       name=P["Ink"], slogan=P["Ink"]),
    "mono-blanc": dict(bg=(P["Night"],), wing=P["White"], body=P["White"], lines=P["White"], detail=None,
                       name=P["White"], slogan=P["White"]),
    "inverse":   dict(bg=(P["TealDeep"],), wing=P["White"], body=P["White"], lines=P["White"], detail=P["Gold"],
                      name=P["White"], slogan=P["White"]),
}


def f(v):
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s == "-0" else s


def poly(pts):
    return "M" + " L".join(f"{f(x)},{f(y)}" for x, y in pts) + " Z"


# ------------------------------------------------------------------ géométrie du symbole (repère 512 x 512)
def ell(cx, cy, rx, ry, th):
    t = math.radians(th)
    return cx + rx * math.cos(t), cy - ry * math.sin(t)


def normal(rx, ry, th):
    t = math.radians(th)
    nx, ny = math.cos(t) / rx, math.sin(t) / ry
    n = math.hypot(nx, ny)
    return nx / n, -ny / n


def band(cx, cy, rx, ry, a, b, thick, n=24):
    """Bande sous l'ellipse de a à b degrés (arc de voile) ; thick(th) = épaisseur (corde vue de dos)."""
    outer, inner = [], []
    for i in range(n + 1):
        th = a + (b - a) * i / n
        x, y = ell(cx, cy, rx, ry, th)
        nx, ny = normal(rx, ry, th)
        t = thick(th)
        outer.append((x, y))
        inner.append((x - nx * t, y - ny * t))
    return outer + inner[::-1]


# Paramètres retenus (proposition P2 « portrait » : pilote au premier plan, voile juste derrière) — voir charte § 9.
FULL = dict(cy=200, rx=246, ry=104, a0=-24, a1=204, cells=9, gap=1.3, t0=50, tmin=15, drop=32,
            ptop=190, ps=2.0, nlines=3, lw=4.0, riser=2.2, arms=True, helmet=0.8)
COMPACT = dict(cy=158, rx=232, ry=92, a0=-24, a1=204, cells=5, gap=2.0, t0=64, tmin=26, drop=36,
               ptop=178, ps=2.3, nlines=1, lw=11.0, riser=1.5, arms=True, helmet=0.9)


def symbol(c, compact=False, uid="s"):
    """Symbole (groupes nommés : voile, suspentes, pilote > casque, detail-or, buste, sellette). Renvoie (svg, bbox)."""
    k = COMPACT if compact else FULL
    cx = 256
    cy, rx, ry, a0, a1 = k["cy"], k["rx"], k["ry"], k["a0"], k["a1"]
    mid, half = (a0 + a1) / 2, (a1 - a0) / 2

    def thick(th):
        q = abs(th - mid) / half
        return k["tmin"] + (k["t0"] - k["tmin"]) * (1 - q ** 2)

    # voile : caissons séparés par de fines fentes, stabilos en bout d'aile
    cells, gap = k["cells"], k["gap"]
    step = (a1 - a0) / cells
    parts = []
    for i in range(cells):
        a = a0 + i * step + (gap / 2 if i else 0)
        b = a0 + (i + 1) * step - (gap / 2 if i < cells - 1 else 0)
        parts.append(poly(band(cx, cy, rx, ry, a, b, thick, 10)))

    def under(th):
        x, y = ell(cx, cy, rx, ry, th)
        nx, ny = normal(rx, ry, th)
        t = thick(th)
        return x - nx * t, y - ny * t

    for th, side in ((a0 + 0.4, -1), (a1 - 0.4, 1)):
        x, y = ell(cx, cy, rx, ry, th)
        xi, yi = under(th)
        tip = ((x + xi) / 2 + side * k["drop"] * 0.35, max(y, yi) + k["drop"])
        parts.append(poly([(x, y), tip, (xi, yi)]))
    wing = f'<g id="voile" fill="{c["wing"]}">' + "".join(f'<path d="{p}"/>' for p in parts) + "</g>"

    # pilote de dos
    hr = 30 * k["ps"]                   # module du corps
    hh = hr * k["helmet"]               # rayon du casque intégral
    hy = k["ptop"] + hh
    helmet = (f'M{f(cx - hh)},{f(hy)} A{f(hh)},{f(hh)} 0 0 1 {f(cx + hh)},{f(hy)} '
              f'Q{f(cx + hh)},{f(hy + hh * 0.78)} {f(cx + hh * 0.62)},{f(hy + hh * 0.9)} '
              f'L{f(cx - hh * 0.62)},{f(hy + hh * 0.9)} Q{f(cx - hh)},{f(hy + hh * 0.78)} {f(cx - hh)},{f(hy)} Z')
    # bande centrale du casque (le détail or), détachée de la coque par deux fentes nettes (lisible sans contraste de teinte)
    sw_ = hh * (0.34 if compact else 0.24)
    g_ = hh * (0.15 if compact else 0.07)
    clip = (f'<clipPath id="{uid}-coque"><path d="M0,0 H{f(cx - sw_ / 2 - g_)} V512 H0 Z M{f(cx + sw_ / 2 + g_)},0 H512 V512 '
            f'H{f(cx + sw_ / 2 + g_)} Z"/></clipPath>'
            f'<clipPath id="{uid}-bande"><rect x="{f(cx - sw_ / 2)}" y="0" width="{f(sw_)}" height="512"/></clipPath>')
    helmet_svg = f'<path id="casque" d="{helmet}" clip-path="url(#{uid}-coque)"/>'
    if c["detail"]:
        helmet_svg += f'<path id="detail-or" d="{helmet}" fill="{c["detail"]}" clip-path="url(#{uid}-bande)"/>'
    # buste en V : trapèzes qui tombent de la nuque vers des deltoïdes ronds, taille resserrée ; fente sous le casque
    sy = hy + hh * 0.98
    sw, ww, nk = hr * 1.42, hr * 0.78, hh * 0.5
    dy = hr * 0.30                      # chute des épaules
    wy = sy + hr * 1.3
    torso = (f'M{f(cx - nk)},{f(sy)} L{f(cx + nk)},{f(sy)} C{f(cx + sw * 0.8)},{f(sy)} {f(cx + sw)},{f(sy + dy * 0.4)} '
             f'{f(cx + sw)},{f(sy + dy + hr * 0.12)} L{f(cx + ww)},{f(wy)} L{f(cx - ww)},{f(wy)} '
             f'L{f(cx - sw)},{f(sy + dy + hr * 0.12)} C{f(cx - sw)},{f(sy + dy * 0.4)} {f(cx - sw * 0.8)},{f(sy)} {f(cx - nk)},{f(sy)} Z')
    # sellette : coque assise sous la taille (protection dorsale arrondie), séparée par la fente de la ventrale
    ty = wy + hr * 0.14
    tw = hr * 1.12
    bottom = ty + hr * 1.3
    harness = (f'M{f(cx - tw)},{f(ty)} L{f(cx + tw)},{f(ty)} L{f(cx + tw * 1.02)},{f(ty + hr * 0.45)} '
               f'C{f(cx + tw)},{f(ty + hr * 1.05)} {f(cx + tw * 0.5)},{f(bottom)} {f(cx)},{f(bottom)} '
               f'C{f(cx - tw * 0.5)},{f(bottom)} {f(cx - tw)},{f(ty + hr * 1.05)} {f(cx - tw * 1.02)},{f(ty + hr * 0.45)} Z')
    car = ((cx - tw, ty + hr * 0.08), (cx + tw, ty + hr * 0.08))
    rtop = sy - hr * 1.15
    arms = ""
    if k["arms"]:
        aw = hr * 0.44
        for side in (-1, 1):
            arms += (f'<line x1="{f(cx + side * (sw - aw * 0.5))}" y1="{f(sy + dy * 0.5 + aw * 0.5)}" x2="{f(cx + side * tw * 1.12)}" '
                     f'y2="{f(sy - hr * 0.7)}" stroke="{c["body"]}" stroke-width="{f(aw)}" stroke-linecap="round"/>')
    pilot = (f'<g id="pilote" fill="{c["body"]}">{helmet_svg}<path id="buste" d="{torso}"/>{arms}'
             f'<path id="sellette" d="{harness}"/></g>')

    # suspentes : deux faisceaux en V, chacun vers SON élévateur (jamais un point unique comme un parachute)
    tops = [(car[0][0] - hr * 0.25, rtop), (car[1][0] + hr * 0.25, rtop)]
    n = k["nlines"]
    left = [a1 - 6 - i * ((a1 - 6) - 100) / (n - 1) for i in range(n)] if n > 1 else [146]
    right = [180 - t for t in left]
    ls = ""
    for angles, top in ((left, tops[0]), (right, tops[1])):
        for th in angles:
            x, y = under(th)
            ls += f'<line x1="{f(x)}" y1="{f(y)}" x2="{f(top[0])}" y2="{f(top[1])}"/>'
    ris = "".join(f'<line x1="{f(a[0])}" y1="{f(a[1])}" x2="{f(b[0])}" y2="{f(b[1])}"/>' for a, b in zip(car, tops))
    lines = (f'<g id="suspentes" stroke="{c["lines"]}" stroke-width="{f(k["lw"])}" stroke-linecap="round">{ls}'
             f'<g id="elevateurs" stroke-width="{f(k["lw"] * k["riser"])}">{ris}</g></g>')
    tipx = rx + k["drop"] * 0.35
    bbox = (cx - max(rx, tipx), cy - ry, cx + max(rx, tipx), bottom)
    return f"<defs>{clip}</defs>{wing}{lines}{pilot}", bbox


# ------------------------------------------------------------------ texte vectorisé (Sora -> tracés)
_FONTS = {}


def _font(path):
    if path not in _FONTS:
        blob = hb.Blob.from_file_path(path)
        face = hb.Face(blob)
        tt = TTFont(path)
        _FONTS[path] = (hb.Font(face), face.upem, tt.getGlyphSet(), tt.getGlyphOrder())
    return _FONTS[path]


def text_width(path, text, size, tracking=0.0):
    return text_path(path, text, size, 0, 0, tracking)[1]


def text_path(path, text, size, x, y, tracking=0.0):
    """Tracé SVG du texte (crénage HarfBuzz) ; tracking en em. Renvoie (d, largeur)."""
    font, upem, gs, order = _font(path)
    buf = hb.Buffer()
    buf.add_str(text)
    buf.guess_segment_properties()
    hb.shape(font, buf, {"kern": True, "liga": True})
    s = size / upem
    pen = SVGPathPen(gs, ntos=f)
    adv = 0.0
    infos = list(zip(buf.glyph_infos, buf.glyph_positions))
    for i, (info, pos) in enumerate(infos):
        gs[order[info.codepoint]].draw(TransformPen(pen, (s, 0, 0, -s, x + (adv + pos.x_offset) * s, y - pos.y_offset * s)))
        adv += pos.x_advance + (tracking * upem if i < len(infos) - 1 else 0)
    return pen.getCommands(), adv * s


# ------------------------------------------------------------------ compositions
NAME_SIZE = 150          # hauteur des capitales = 0,73 em
SLOGAN_TRACKING = 0.26  # em : petites capitales espacées


def slogan_size(size):
    unit = text_width(REGULAR, SLOGAN, 100, SLOGAN_TRACKING) / 100
    return text_width(BOLD, NAME, size) / unit


def text_block(size):
    """Hauteur du bloc nom + slogan (capitales, sans jambages)."""
    return size * 0.73 + size * 0.28 + slogan_size(size) * 0.73


def wordmark(c, x, name_base, size=NAME_SIZE, align="left"):
    """Nom + slogan ; le slogan est espacé pour finir pile sous le nom. Renvoie (svg, largeur)."""
    nw = text_width(BOLD, NAME, size)
    tracking = SLOGAN_TRACKING
    ss = slogan_size(size)              # corps du slogan : il finit pile sous le nom
    sw = text_width(REGULAR, SLOGAN, ss, tracking)
    width = max(nw, sw)
    x0 = x if align == "left" else x - width / 2
    d1, _ = text_path(BOLD, NAME, size, x0, name_base)
    d2, _ = text_path(REGULAR, SLOGAN, ss, x0, name_base + size * 0.28 + ss * 0.73, tracking)
    svg = f'<path id="nom" fill="{c["name"]}" d="{d1}"/><path id="slogan" fill="{c["slogan"]}" d="{d2}"/>'
    return svg, width


def background(c, w, h, uid):
    if len(c["bg"]) == 1:
        return "", f'<rect id="fond" width="{w}" height="{h}" fill="{c["bg"][0]}"/>'
    defs = (f'<linearGradient id="{uid}-fond" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{c["bg"][0]}"/>'
            f'<stop offset="1" stop-color="{c["bg"][1]}"/></linearGradient>')
    return defs, f'<rect id="fond" width="{w}" height="{h}" fill="url(#{uid}-fond)"/>'


def place(sym_svg, bbox, x, y, h):
    """Pose le symbole pour que sa boîte englobante ait la hauteur h, coin haut-gauche en (x, y). Renvoie (svg, largeur)."""
    bx0, by0, bx1, by1 = bbox
    s = h / (by1 - by0)
    return (f'<g transform="translate({f(x - bx0 * s)},{f(y - by0 * s)}) scale({f(s)})">{sym_svg}</g>', (bx1 - bx0) * s)


def svg_doc(w, h, body, title):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {f(w)} {f(h)}" width="{f(w)}" height="{f(h)}">'
            f'<title>{title}</title>{body}</svg>\n')


def logo_horizontal(variant, with_bg=True):
    """Logo horizontal : symbole à gauche, nom à droite, slogan dessous. Zone de protection = 1 casque (0,3 h)."""
    c = VARIANTS[variant]
    H = 300                     # hauteur du symbole
    pad = 0.3 * H               # zone de protection
    sym, bbox = symbol(c, uid=f"h-{variant}")
    sym_svg, sw = place(sym, bbox, pad, pad, H)
    gap = 0.16 * H
    # bloc texte centré sur la hauteur du symbole : capitales 0,73 em + slogan
    size = 118
    block = text_block(size)
    base = pad + H / 2 - block / 2 + size * 0.73
    words, ww = wordmark(c, pad + sw + gap, base, size)
    W, Ht = pad + sw + gap + ww + pad, H + 2 * pad
    defs, bg = background(c, W, Ht, f"h-{variant}")
    body = f"<defs>{defs}</defs>{bg if with_bg else ''}{sym_svg}<g id='texte'>{words}</g>"
    return svg_doc(W, Ht, body, f"Ch'Mickair — logo ({variant})"), (W, Ht)


def logo_stacked(variant):
    c = VARIANTS[variant]
    H = 300
    pad = 0.3 * H
    sym, bbox = symbol(c, uid=f"e-{variant}")
    size = 118
    nw = max(text_width(BOLD, NAME, size), 1)
    W = max(nw, (bbox[2] - bbox[0]) * H / (bbox[3] - bbox[1])) + 2 * pad
    sym_w = (bbox[2] - bbox[0]) * H / (bbox[3] - bbox[1])
    sym_svg, _ = place(sym, bbox, (W - sym_w) / 2, pad, H)
    base = pad + H + 0.16 * H + size * 0.73
    words, _ = wordmark(c, W / 2, base, size, align="center")
    Ht = base - size * 0.73 + text_block(size) + pad
    defs, bg = background(c, W, Ht, f"e-{variant}")
    return svg_doc(W, Ht, f"<defs>{defs}</defs>{bg}{sym_svg}<g id=\"texte\">{words}</g>", "Ch'Mickair — logo empilé"), (W, Ht)


def symbol_doc(variant, compact, bg=True, radius=0):
    c = VARIANTS[variant]
    sym, bbox = symbol(c, compact, uid=f"{'c' if compact else 'f'}-{variant}")
    m = 512 * (0.06 if compact else 0.08)
    s = (512 - 2 * m) / max(bbox[2] - bbox[0], bbox[3] - bbox[1])
    w, h = (bbox[2] - bbox[0]) * s, (bbox[3] - bbox[1]) * s
    g, _ = place(sym, bbox, (512 - w) / 2, (512 - h) / 2, h)
    defs, rect = background(c, 512, 512, f"{'c' if compact else 'f'}-{variant}")
    if radius:
        rect = rect.replace("<rect ", f'<rect rx="{radius}" ')
    return svg_doc(512, 512, f"<defs>{defs}</defs>{rect if bg else ''}{g}",
                   "Ch'Mickair — symbole" + (" compact" if compact else ""))


# ------------------------------------------------------------------ scènes (pochette, aperçu social, splash)
def ridges(w, h, seed=27, top=0.62):
    """Crêtes procédurales (à graine) dans la famille Crête, sous le logo : profondeur sans bruit."""
    rnd = random.Random(seed)
    layers = [(P["RidgeLow"], 0.60, top), (P["Abyss"], 0.85, top + 0.12), (P["Night"], 1.0, top + 0.22)]
    out = ""
    for color, op, base in layers:
        pts, x = [(0, h)], 0.0
        y = h * base
        while x <= w:
            pts.append((x, y))
            x += w * rnd.uniform(0.04, 0.09)
            y = max(h * (base - 0.12), min(h * (base + 0.05), y + h * rnd.uniform(-0.07, 0.07)))
        pts += [(w, h * base), (w, h)]
        out += f'<path fill="{color}" fill-opacity="{op}" d="{poly(pts)}"/>'
    return out


def scene(w, h, layout="horizontal", logo_w=0.72, top=0.64):
    """Fond Abysse -> Nuit, crêtes, logo centré dans le tiers haut."""
    defs = (f'<linearGradient id="sc" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{P["Abyss"]}"/>'
            f'<stop offset="1" stop-color="{P["Night"]}"/></linearGradient>')
    if layout == "horizontal":
        inner, (lw, lh) = logo_horizontal("sombre", with_bg=False)
    else:
        inner, (lw, lh) = logo_stacked("sombre")
        inner = re.sub(r'<rect id="fond"[^>]*/>', "", inner)
    s = w * logo_w / lw
    if lh * s > h * top:
        s = h * top / lh
    x, y = (w - lw * s) / 2, (h * top - lh * s) / 2 + h * 0.02
    body = re.sub(r"^<svg[^>]*>|</svg>\s*$", "", inner)
    body = re.sub(r"<title>.*?</title>", "", body)
    return svg_doc(w, h, f'<defs>{defs}</defs><rect width="{w}" height="{h}" fill="url(#sc)"/>{ridges(w, h, top=top)}'
                         f'<g transform="translate({f(x)},{f(y)}) scale({f(s)})">{body}</g>', "Ch'Mickair")


# ------------------------------------------------------------------ rendu
def render(svg_text, png, w, h=None, flatten=None):
    with tempfile.NamedTemporaryFile("w", suffix=".svg", delete=False) as t:
        t.write(svg_text)
    cmd = ["rsvg-convert", "-w", str(w)] + (["-h", str(h)] if h else []) + [t.name, "-o", png]
    subprocess.run(cmd, check=True)
    os.unlink(t.name)
    if flatten:  # PNG sans alpha (icône Unity : RGB comme l'ancienne)
        from PIL import Image
        im = Image.open(png).convert("RGB")
        im.save(png, optimize=True)


def make_icns(svg_text, dst):
    """PlayerIcon.icns (Mac, copiée par tools/package_release.sh) : chaque taille rendue depuis le SVG (iconutil, macOS)."""
    import shutil
    if not shutil.which("iconutil"):
        print("iconutil absent (hors macOS) : PlayerIcon.icns non régénérée.")
        return
    d = tempfile.mkdtemp(suffix=".iconset")
    for s in (16, 32, 128, 256, 512):
        render(svg_text, os.path.join(d, f"icon_{s}x{s}.png"), s, s)
        render(svg_text, os.path.join(d, f"icon_{s}x{s}@2x.png"), 2 * s, 2 * s)
    subprocess.run(["iconutil", "-c", "icns", d, "-o", dst], check=True)
    shutil.rmtree(d)


def write(name, text):
    p = os.path.join(OUT, name)
    open(p, "w", encoding="utf-8").write(text)
    return p


def main():
    os.makedirs(OUT, exist_ok=True)
    sizes = {}
    for v in VARIANTS:
        txt, wh = logo_horizontal(v)
        write(f"logo-{v}.svg", txt)
        sizes[v] = wh
    write("logo-empile-sombre.svg", logo_stacked("sombre")[0])
    write("symbole.svg", symbol_doc("sombre", False))
    comp = symbol_doc("sombre", True)
    write("symbole-compact.svg", comp)
    for s in (32, 64, 128, 512):
        render(comp, os.path.join(OUT, f"icone-{s}.png"), s, s)
    render(comp, UNITY_ICON, 1024, 1024, flatten=True)
    make_icns(comp, UNITY_ICNS)
    for dst in ICON_COPIES:
        if os.path.isdir(os.path.dirname(dst)):
            render(comp, dst, 512, 512, flatten=True)
    render(open(os.path.join(OUT, "logo-sombre.svg")).read(), os.path.join(OUT, "logo-sombre-1200.png"), 1200)
    render(open(os.path.join(OUT, "logo-clair.svg")).read(), os.path.join(OUT, "logo-clair-1200.png"), 1200)
    # Bloc 4 : logo horizontal SANS fond (PNG transparent) pour l'interface (titre, chargement, menu) ; copie dans les Resources d'Unity.
    clear = logo_horizontal("sombre", with_bg=False)[0]
    render(clear, os.path.join(OUT, "logo-sombre-transparent-1200.png"), 1200)
    res = os.path.join(os.path.dirname(UNITY_ICON), "Resources", "Branding")
    os.makedirs(res, exist_ok=True)
    render(clear, os.path.join(res, "logo-horizontal.png"), 800)
    render(scene(630, 500, "stacked", 0.80, 0.80), os.path.join(OUT, "itch-cover-630x500.png"), 630, 500)
    render(scene(1280, 640, "horizontal", 0.74, 0.70), os.path.join(OUT, "github-social-1280x640.png"), 1280, 640)
    render(scene(1600, 900, "horizontal", 0.62, 0.62), os.path.join(OUT, "splash-1600x900.png"), 1600, 900)
    render(scene(2520, 1080, "horizontal", 0.50, 0.62), os.path.join(OUT, "splash-21x9-2520x1080.png"), 2520, 1080)
    print("branding/ régénéré ; icon.png (1024 px) et PlayerIcon.icns remplacées dans Assets/Branding.")
    if "--proofs" in sys.argv:
        import logo_proofs
        logo_proofs.run(sys.modules[__name__])


if __name__ == "__main__":
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    main()
