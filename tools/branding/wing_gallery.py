#!/usr/bin/env python3
"""Planches visuelles du catalogue de voiles, d'après docs/fr/voiles-data.js.

Le dessin est un portage fidèle du visualiseur docs/fr/visualiseur-voiles.html
(contour de voile, motifs de coloris, coutures de caissons, vue de profil avec
pilote, polaire mesurée). Ce ne sont pas des captures du rendu 3D : ce sont des
schémas calculés à partir des données mesurées au banc — les couleurs, caissons,
tailles et polaires sont ceux du jeu. Les captures du rendu réel se prennent en
Unity (voir docs/fr/captures-a-prendre.md).

Usage :
    python3 tools/branding/wing_gallery.py [chemin_voiles-data.js]

Sortie : docs/fr/voiles-planches/voiles-galerie.png + une planche par voile.
Nécessite Pillow. Police : DejaVu Sans si présente sur la machine (non commitée),
sinon police bitmap par défaut de Pillow.
"""
import glob
import json
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "docs", "fr", "voiles-planches")

BG = (14, 21, 32)
PANEL = (20, 30, 43)
LINE = (36, 52, 74)
TXT = (220, 230, 242)
DIM = (139, 163, 189)
GOLD = (232, 180, 55)
OK = (127, 208, 138)
WARN = (255, 107, 94)

DISCIPLINE = {
    "Niko": "école et loisir",
    "Piej": "cross, randonnée, Hike & Fly",
    "Nanard": "mini-voiles, vitesse, soaring",
    "Ch'Mick": "voltige et performance",
}


def find_font(bold=True, size=16):
    pats = [
        os.path.expanduser("~/.local/lib/python*/site-packages/matplotlib/mpl-data/fonts/ttf/DejaVuSans%s.ttf" % ("-Bold" if bold else "")),
        "/usr/share/fonts/**/DejaVuSans%s.ttf" % ("-Bold" if bold else ""),
        "/usr/share/fonts/**/Arial%s.ttf" % ("Bold" if bold else ""),
    ]
    for p in pats:
        hits = sorted(glob.glob(p, recursive=True))
        if hits:
            return ImageFont.truetype(hits[0], size)
    return ImageFont.load_default()


def css(rgb):
    return tuple(max(0, min(255, round(v * 255))) for v in rgb)


def load_data(path):
    s = open(path, encoding="utf-8").read()
    dec = json.JSONDecoder()
    data, _ = dec.raw_decode(s[s.index("{"):])
    return data


def lerp(a, b, t):
    return a + (b - a) * t


def bez(p0, p1, p2, p3, n=24):
    return [((1 - u) ** 3 * p0[0] + 3 * (1 - u) ** 2 * u * p1[0] + 3 * (1 - u) * u ** 2 * p2[0] + u ** 3 * p3[0],
             (1 - u) ** 3 * p0[1] + 3 * (1 - u) ** 2 * u * p1[1] + 3 * (1 - u) * u ** 2 * p2[1] + u ** 3 * p3[1])
            for u in (i / n for i in range(n + 1))]


def quad(p0, p1, p2, n=20):
    return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t ** 2 * p2[0],
             (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t ** 2 * p2[1]) for t in (i / n for i in range(n + 1))]


# --- contour de voile (port de canopyPath : arc en plan, corde réduite aux bouts) ---
def canopy_pts(span, chord, curve, n=24):
    half = span / 2
    k = span * 0.16
    lead = [(t, k * (t / half) ** 2) for t in (-half + span * i / n for i in range(n + 1))]
    trail = []
    for i in range(n, -1, -1):
        t = -half + span * i / n
        s = abs(t / half)
        trail.append((t, k * s * s + chord * (1 - curve * 1.1 * s * s)))
    return lead + trail


def chord_y(span, chord, curve, s):
    return span * 0.16 * s * s + chord * (1 - curve * 1.1 * s * s)


def draw_pattern(img, dr, pts, col, bb, off, scale):
    """Port de drawPattern : remplissage main + motif accent, clippé au contour."""
    mask = Image.new("L", img.size, 0)
    md = ImageDraw.Draw(mask)
    md.polygon([(off[0] + x * scale, off[1] + y * scale) for x, y in pts], fill=255)
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    ld.polygon([(off[0] + x * scale, off[1] + y * scale) for x, y in pts], fill=css(col["main"]) + (255,))
    acc = css(col["accent"])
    rep = max(1, col["rep"])
    u = max(bb["w"], bb["h"]) / 20 * scale
    bx, by = off[0] + bb["x"] * scale, off[1] + bb["y"] * scale
    bw, bh = bb["w"] * scale, bb["h"] * scale
    pat = col["pattern"]
    if pat == 1:  # chevrons
        for i in range(rep):
            x = bx + (i + 0.5) * bw / rep
            ld.line([(x - u * 1.6, by), (x + u * 0.4, by + bh / 2), (x - u * 1.6, by + bh)], fill=acc, width=max(1, round(u * 0.7)))
    elif pat == 2:  # bandes
        for i in range(rep):
            ld.rectangle([bx + (i + 0.1) * bw / rep, by, bx + (i + 0.55) * bw / rep, by + bh], fill=acc)
    elif pat == 3:  # damier
        n = max(2, rep)
        sw, sh = bw / n, bh / max(2, round(n * bh / bw))
        rows = max(2, round(n * bh / bw))
        for i in range(n):
            for j in range(rows):
                if (i + j) % 2 == 0:
                    ld.rectangle([bx + i * sw, by + j * sh, bx + (i + 1) * sw, by + (j + 1) * sh], fill=acc)
    elif pat == 4:  # dégradé
        w_px = max(2, round(bw))
        m, a = css(col["main"]), acc
        for x in range(w_px):
            t = x / (w_px - 1)
            ld.line([(bx + x, by), (bx + x, by + bh)], fill=tuple(round(lerp(m[c], a[c], t)) for c in range(3)))
    elif pat == 5:  # diagonales
        for i in range(-6, rep * 2 + 6):
            o = i * bw / rep * 0.5
            ld.line([(bx + o, by), (bx + o + bh, by + bh)], fill=acc, width=max(1, round(u * 0.6)))
    elif pat == 6:  # arc-en-ciel
        for i in range(6):
            hue = i * 60
            r, g, b = [round(255 * v) for v in hsl_to_rgb(hue / 360, 0.85, 0.55)]
            ld.rectangle([bx + i * bw / 6, by, bx + (i + 1) * bw / 6, by + bh], fill=(r, g, b))
    layer_rgb = layer.convert("RGB")
    img.paste(layer_rgb, (0, 0), mask)
    return mask


def hsl_to_rgb(h, s, l):
    def f(n):
        k = (n + h * 12) % 12
        a = s * min(l, 1 - l)
        return l - a * max(-1, min(k - 3, 9 - k, 1))
    return f(0), f(8), f(4)


# --- vue de dessus : voile + coutures de caissons ---
def draw_plan(img, dr, wing, sz, col, box):
    pts_model = canopy_pts(sz["span"], sz["chord"], wing["trailingCurve"])
    xs = [p[0] for p in pts_model]
    ys = [p[1] for p in pts_model]
    w_m, h_m = max(xs) - min(xs), max(ys) - min(ys)
    scale = min(box[2] / w_m, box[3] / h_m) * 0.96
    off = (box[0] + box[2] / 2 + (min(xs) + max(xs)) / 2 * -scale, box[1] + box[3] / 2 + (min(ys) + max(ys)) / 2 * -scale)
    bb = {"x": -sz["span"] / 2, "y": 0, "w": sz["span"], "h": sz["chord"] * 1.25}
    mask = draw_pattern(img, dr, pts_model, col, bb, off, scale)
    px = [(off[0] + x * scale, off[1] + y * scale) for x, y in pts_model]
    dr.line(px + [px[0]], fill=(255, 255, 255, 128), width=2, joint="curve")
    for i in range(1, wing["cells"]):
        s = -1 + 2 * i / wing["cells"]
        x = s * sz["span"] / 2
        y0 = sz["span"] * 0.16 * s * s
        y1 = chord_y(sz["span"], sz["chord"], wing["trailingCurve"], abs(s))
        dr.line([(off[0] + x * scale, off[1] + y0 * scale), (off[0] + x * scale, off[1] + y1 * scale)], fill=(0, 0, 0, 70), width=1)


# --- vue de profil : profil cambré + suspentes + pilote (bras hauts) ---
def draw_side(dr, col, box):
    cx, cy = box[0] + box[2] / 2, box[1] + box[3] * 0.30
    c = min(box[2] * 0.55, 190)
    m = css(col["main"])
    prof = bez((-c / 2, 0), (-c / 6, -c * 0.14), (c / 6, -c * 0.14), (c / 2, -c * 0.02))
    prof += quad((c / 2, -c * 0.02), (c * 0.6, c * 0.05), (c * 0.18, c * 0.05))
    prof += quad((c * 0.18, c * 0.05), (0, c * 0.07), (-c / 2, 0))
    dr.polygon([(cx + x, cy + y) for x, y in prof], fill=m, outline=(255, 255, 255, 140))
    dr.ellipse([cx - c * 0.32 - c * 0.045, cy - c * 0.05 - c * 0.02, cx - c * 0.32 + c * 0.045, cy - c * 0.05 + c * 0.02], fill=(0, 0, 0, 90))
    wing_y = -c * 0.06
    pilot_y = c * 1.7
    dr.line([(cx - c * 0.28, cy + wing_y), (cx - 10, cy + pilot_y)], fill=(200, 215, 235, 180), width=2)
    dr.line([(cx + c * 0.30, cy + wing_y), (cx + 10, cy + pilot_y)], fill=(200, 215, 235, 180), width=2)
    py = cy + pilot_y
    dr.rounded_rectangle([cx - 14, py, cx + 14, py + 26], radius=6, fill=(28, 42, 61), outline=(58, 79, 107), width=2)
    dr.ellipse([cx - 6.5, py - 14.5, cx + 6.5, py - 1.5], fill=(220, 230, 242))
    dr.line([(cx - 6, py + 26), (cx - 12, py + 44)], fill=(220, 230, 242), width=4)
    dr.line([(cx + 6, py + 26), (cx + 12, py + 44)], fill=(220, 230, 242), width=4)


# --- polaire mesurée (port de drawPolar) ---
def draw_polar(dr, sz, box, f_small):
    x0, y0, w, h = box
    pts = sz["polar"]
    max_v = max(sz["topKmh"], max(p["kmh"] for p in pts)) + 4
    max_s = max(2.6, max(p["sink"] for p in pts)) + 0.4
    X = lambda v: x0 + 34 + (v / max_v) * (w - 44)
    Y = lambda s: (y0 + h - 26) - (s / max_s) * (h - 40)
    dr.line([(X(0), Y(0)), (X(max_v), Y(0))], fill=(139, 163, 189, 128), width=1)
    dr.line([(X(0), Y(0)), (X(0), Y(max_s))], fill=(139, 163, 189, 128), width=1)
    v = 0
    while v <= max_v:
        dr.text((X(v) - 6, y0 + h - 20), str(v), font=f_small, fill=DIM)
        v += 10
    s = 0.0
    while s <= max_s:
        dr.text((x0 + 4, Y(s) - 6), f"{s:.1f}", font=f_small, fill=DIM)
        s += 0.5
    cruise = [p for p in pts if not p["stalled"]]
    dr.line([(X(p["kmh"]), Y(p["sink"])) for p in cruise], fill=GOLD, width=2)
    dr.text((x0 + w - 90, y0 + h - 20), "km/h", font=f_small, fill=DIM)
    dr.text((x0 + 4, y0 + 4), "m/s", font=f_small, fill=DIM)


def chip(dr, x, y, w, h, color, outline, label, f, txt_col):
    dr.rounded_rectangle([x, y, x + w, y + h], radius=6, fill=color, outline=outline, width=2)
    dr.text((x + w + 8, y + h / 2 - 9), label, font=f, fill=txt_col)


def wing_card(w, fonts, out_path):
    f_big, f_mid, f_small, f_tiny = fonts
    W, H = 1500, 1050
    img = Image.new("RGB", (W, H), BG)
    dr = ImageDraw.Draw(img, "RGBA")
    dr.rectangle([24, 24, W - 24, H - 24], outline=LINE, width=2)

    disc = DISCIPLINE.get(w["gamme"], "")
    dr.text((56, 48), f"{w['gamme']} {w['model']}", font=f_big, fill=GOLD)
    dr.text((56, 104), disc + f"  —  {w['cells']} caissons", font=f_mid, fill=TXT)

    chips = [(w["certification"], OK if w["certification"].startswith("EN") else WARN)]
    chips.append((f"palier vendeur {w['tier']} (0 débutant … 3 expert)", DIM))
    chips.append((f"{w['price']} pièces", DIM))
    chips.append((f"facilité {w['ease']}/5", DIM))
    chips.append((f"vent {w['windMin']}–{w['windMax']} km/h", DIM))
    cx = 56
    for label, c in chips:
        wbox = dr.textlength(label, font=f_small) + 24
        dr.rounded_rectangle([cx, 148, cx + wbox, 184], radius=8, outline=c, width=2)
        dr.text((cx + 12, 156), label, font=f_small, fill=TXT)
        cx += wbox + 14

    plan_box = (48, 210, 900, 560)
    side_box = (980, 210, 490, 330)
    polar_box = (980, 580, 490, 250)
    for b in (plan_box, side_box, polar_box):
        dr.rectangle([b[0], b[1], b[0] + b[2], b[1] + b[3]], fill=PANEL, outline=LINE, width=1)
    dr.text((plan_box[0] + 12, plan_box[1] + 8), "vue de dessus — coloris d'origine", font=f_small, fill=DIM)
    dr.text((side_box[0] + 12, side_box[1] + 8), "vue de profil (schéma)", font=f_small, fill=DIM)
    dr.text((polar_box[0] + 12, polar_box[1] + 8), f"polaire mesurée — taille M (PTV {sz_m(w)['ptvMin']}–{sz_m(w)['ptvMax']} kg)", font=f_small, fill=DIM)

    origin = {"main": [0.90, 0.14, 0.10], "accent": w["origin"]["accent"], "pattern": w["origin"]["pattern"], "rep": w["origin"]["rep"]}
    draw_plan(img, dr, w, sz_m(w), origin, (plan_box[0] + 20, plan_box[1] + 40, plan_box[2] - 40, plan_box[3] - 60))
    draw_side(dr, origin, (side_box[0] + 40, side_box[1] + 20, side_box[2] - 80, side_box[3] - 60))
    draw_polar(dr, sz_m(w), (polar_box[0] + 10, polar_box[1] + 10, polar_box[2] - 20, polar_box[3] - 20), f_tiny)

    ty = 800
    dr.text((56, ty - 28), "Tailles et recommandation boutique (PTV = poids total volant)", font=f_mid, fill=GOLD)
    col_w = 460
    for i, skey in enumerate(["S", "M", "L"]):
        s = w["sizes"].get(skey)
        if not s:
            continue
        x0 = 56 + i * col_w
        dr.rectangle([x0, ty, x0 + col_w - 24, ty + 190], fill=PANEL, outline=LINE, width=1)
        max_glide = max(p["glide"] for p in s["polar"])
        min_sink = min(p["sink"] for p in s["polar"])
        rows = [
            (f"taille {skey}", f"PTV {s['ptvMin']:.0f}–{s['ptvMax']:.0f} kg"),
            (f"surface {s['area']:.1f} m²", f"envergure {s['span']:.1f} m"),
            (f"masse {s['mass']:.1f} kg", f"charge {s['loading']:.2f} kg/m²"),
            (f"trim {s['trimKmh']:.0f} km/h", f"accéléré {s['topKmh']:.0f} km/h"),
            (f"finesse max {max_glide:.1f}", f"chute mini {min_sink:.2f} m/s"),
        ]
        dr.text((x0 + 14, ty + 10), f"taille {skey} — PTV {s['ptvMin']:.0f}–{s['ptvMax']:.0f} kg", font=f_small, fill=OK)
        yy = ty + 42
        for a, b in rows[1:]:
            dr.text((x0 + 14, yy), a, font=f_tiny, fill=TXT)
            dr.text((x0 + 240, yy), b, font=f_tiny, fill=TXT)
            yy += 28

    cx = 56
    dr.text((56, H - 66), "coloris :", font=f_small, fill=DIM)
    cx += 90
    for c in w["colours"]:
        name = c["key"].replace("_", " ")
        wbox = dr.textlength(name, font=f_small) + 60
        dr.rounded_rectangle([cx, H - 74, cx + 44, H - 40], radius=6, fill=css(c["main"]), outline=css(c["accent"]), width=3)
        dr.text((cx + 52, H - 66), name, font=f_small, fill=TXT)
        cx += wbox + 18

    img.save(out_path)


def sz_m(w):
    return w["sizes"]["M"] if "M" in w["sizes"] else next(iter(w["sizes"].values()))


def gallery(data, out_path):
    wings = data["wings"]
    cols, rows = 5, 4
    cw, ch = 320, 260
    W, H = 80 + cols * cw, 130 + rows * ch
    img = Image.new("RGB", (W, H), BG)
    dr = ImageDraw.Draw(img, "RGBA")
    f_big = find_font(True, 34)
    f_name = find_font(True, 15)
    f_sub = find_font(False, 13)
    dr.text((40, 36), f"Ch'Mickair — catalogue des {len(wings)} voiles (coloris d'origine)", font=f_big, fill=GOLD)
    dr.text((40, 84), f"schémas d'après les mesures du banc (banc Soufflerie, 1 000 m ISA, PTV {data['ptv']} kg) — captures du rendu 3D : voir docs/fr/captures-a-prendre.md", font=f_sub, fill=DIM)
    for i, w in enumerate(wings):
        r, c = divmod(i, cols)
        x0, y0 = 40 + c * cw, 130 + r * ch
        dr.rectangle([x0, y0, x0 + cw - 20, y0 + ch - 20], fill=PANEL, outline=LINE, width=1)
        col = {"main": [0.90, 0.14, 0.10], "accent": w["origin"]["accent"], "pattern": w["origin"]["pattern"], "rep": w["origin"]["rep"]}
        sz = sz_m(w)
        box = (x0 + 10, y0 + 10, cw - 60, ch - 90)
        draw_plan(img, dr, w, sz, col, box)
        dr.text((x0 + 14, y0 + ch - 70), f"{w['gamme']} {w['model']}", font=f_name, fill=TXT)
        dr.text((x0 + 14, y0 + ch - 46), f"{w['certification']} — {DISCIPLINE.get(w['gamme'],'')}", font=f_sub, fill=DIM)
        dr.text((x0 + 14, y0 + ch - 26), f"PTV {sz['ptvMin']:.0f}–{sz['ptvMax']:.0f} kg — {w['price']} pièces", font=f_sub, fill=DIM)
    img.save(out_path)


def main():
    path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "docs", "fr", "voiles-data.js")
    if not os.path.exists(path):
        sys.exit(f"fichier de données introuvable : {path}\n"
                 "Il est régénéré par le banc (sim-tests/VisualiseurVoilesDump.cs) sur la branche voiles.")
    data = load_data(path)
    os.makedirs(OUT, exist_ok=True)
    fonts = tuple(find_font(b, s) for b, s in ((True, 44), (True, 22), (True, 16), (False, 14)))
    gallery(data, os.path.join(OUT, "voiles-galerie.png"))
    print("écrit", os.path.join(OUT, "voiles-galerie.png"))
    for w in data["wings"]:
        name = w["key"].replace("_", "-")
        p = os.path.join(OUT, f"voile-{name}.png")
        wing_card(w, fonts, p)
        print("écrit", p)


if __name__ == "__main__":
    main()
