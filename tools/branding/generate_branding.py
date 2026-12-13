#!/usr/bin/env python3
# Génère l'identité visuelle de Ch'Mickair : logo (SVG + PNG), pochette itch.io (630x500)
# et aperçu social GitHub (1280x630). Tout est dessiné par code (règle « procédural ou CC0 »,
# docs/CREDITS.md) : pas de police système — les lettres sont des tracés vectoriels maison.
#
# Usage : python3 tools/branding/generate_branding.py
# Sorties : branding/logo.svg, branding/logo-full.svg, branding/logo_512.png,
#           branding/logo-full_640.png, branding/itch_cover.png, branding/github_social.png

import glob
import math
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter


def find_font():
    """Une vraie police bold si disponible (rendu plus soigné) ; sinon None → fonte
    monoline maison. DejaVu Sans Bold : licence libre Bitstream Vera — elle n'est pas
    embarquée dans le dépôt, on la cherche sur la machine (matplotlib, Linux, macOS, Windows)."""
    candidates = []
    try:
        import matplotlib
        candidates.append(os.path.join(os.path.dirname(matplotlib.__file__),
                                       "mpl-data", "fonts", "ttf", "DejaVuSans-Bold.ttf"))
    except Exception:
        pass
    candidates += glob.glob("/usr/share/fonts/**/DejaVuSans-Bold.ttf", recursive=True)
    candidates += ["/System/Library/Fonts/Supplemental/Arial Bold.ttf",
                   "C:/Windows/Fonts/arialbd.ttf"]
    for c in candidates:
        if os.path.exists(c):
            return c
    return None

FONT_PATH = find_font()

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "branding")
os.makedirs(OUT, exist_ok=True)

# Palette (vallée alpine : ciel, glacier, voile bicolore rouge/bleu du jeu)
SKY_TOP = (96, 165, 218)
SKY_BOTTOM = (214, 234, 244)
CANOPY_A = (211, 68, 66)      # rouge
CANOPY_B = (59, 111, 181)     # bleu
INK = (28, 40, 54)            # traits, pilote, texte
WHITE = (245, 248, 250)


# ---------------------------------------------------------------- fonte monoline
# Chaque lettre : (largeur, [tracés]) — tracé = liste de points (x, y) sur une grille
# de hauteur 1 (haut = 0, bas = 1). Rendu en traits ronds, épaisseur ~0,16.

def arc(cx, cy, r, a0, a1, n=14):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

GLYPHS = {
    "C": (0.62, [arc(0.32, 0.5, 0.32, 115, 245)]),
    "H": (0.62, [[(0, 0), (0, 1)], [(0.62, 0), (0.62, 1)], [(0, 0.5), (0.62, 0.5)]]),
    "M": (0.82, [[(0, 1), (0, 0), (0.41, 0.66), (0.82, 0), (0.82, 1)]]),
    "I": (0.16, [[(0.08, 0), (0.08, 1)]]),
    "K": (0.58, [[(0, 0), (0, 1)], [(0.58, 0), (0.02, 0.55), (0.58, 1)]]),
    "A": (0.66, [[(0, 1), (0.33, 0), (0.66, 1)], [(0.1, 0.62), (0.56, 0.62)]]),
    "R": (0.6, [[(0, 1), (0, 0)] + arc(0.32, 0.24, 0.24, -90, 90), [(0, 0.48), (0.32, 0.48)], [(0.32, 0.48), (0.6, 1)]]),
    "E": (0.5, [[(0.5, 0), (0, 0), (0, 1), (0.5, 1)], [(0, 0.5), (0.38, 0.5)]]),
    "F": (0.5, [[(0.5, 0), (0, 0), (0, 1)], [(0, 0.5), (0.38, 0.5)]]),
    "L": (0.5, [[(0, 0), (0, 1), (0.5, 1)]]),
    "Y": (0.6, [[(0, 0), (0.3, 0.48), (0.6, 0)], [(0.3, 0.48), (0.3, 1)]]),
    "&": (0.64, [arc(0.42, 0.22, 0.2, -60, 235), [(0.42, 0.42), (0.16, 1)], [(0.06, 0.66), (0.6, 0.66)]]),
    "'": (0.18, [[(0.09, 0), (0.09, 0.3)]]),
    " ": (0.34, []),
}


def word_paths(word):
    """Renvoie (largeur, tracés normalisés) pour un mot, grille hauteur 1."""
    paths, x = [], 0.0
    for ch in word:
        w, lines = GLYPHS[ch]
        for line in lines:
            paths.append([(px + x, py) for px, py in line])
        x += w + 0.12
    return x - 0.12, paths


def text_width(word, height, tracking=0.06):
    if FONT_PATH:
        f = ImageFont.truetype(FONT_PATH, int(height))
        return sum(f.getlength(c) for c in word) + tracking * height * (len(word) - 1)
    return word_paths(word)[0] * height


def draw_word(draw, word, x0, y0, height, color, stroke_ratio=0.15):
    """Dessine un mot centré sur x0 ; `height` = hauteur de capitale en px."""
    if FONT_PATH:
        f = ImageFont.truetype(FONT_PATH, int(height))
        tracking = 0.06 * height
        w = text_width(word, height)
        cx = x0 - w / 2
        for ch in word:
            draw.text((cx, y0), ch, font=f, fill=color)
            cx += f.getlength(ch) + tracking
        return
    total, paths = word_paths(word)
    x0 = x0 - total * height / 2
    s = max(2, round(height * stroke_ratio))
    for line in paths:
        pts = [(x0 + px * height, y0 + py * height) for px, py in line]
        draw.line(pts, fill=color, width=s, joint="curve")
        for p in (pts[0], pts[-1]):
            r = s / 2
            draw.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=color)


# ---------------------------------------------------------------- le « mark »
# Voile bicolore (arc à 7 caissons), suspentes, pilote. Coordonnées relatives : canvas 1x1.

CANOPY_ANGLES = [(200, 340)]      # emprise de l'arc (°, y vers le bas, 270° = zénith)
CELLS = 7


def canopy_points(cx, cy, r, a0=200, a1=340, n=48):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def draw_mark(draw, s, ink=INK, ca=CANOPY_A, cb=CANOPY_B, line_w=None):
    cx, cy = s * 0.5, s * 0.56
    r = s * 0.30
    thick = line_w or max(3, round(s * 0.035))

    # Voile : 7 caissons en couleurs alternées (comme la voile du jeu).
    a0, a1 = CANOPY_ANGLES[0]
    for k in range(CELLS):
        s0 = a0 + (a1 - a0) * k / CELLS
        s1 = a0 + (a1 - a0) * (k + 1) / CELLS
        pts = canopy_points(cx, cy, r, s0 - 0.6, s1 + 0.6, 12)
        draw.line(pts, fill=ca if k % 2 == 0 else cb, width=thick, joint="curve")
        for p in (pts[0], pts[-1]):
            rr = thick / 2
            draw.ellipse([p[0] - rr, p[1] - rr, p[0] + rr, p[1] + rr], fill=ca if k % 2 == 0 else cb)
    # Cloisons : fins traits radiaux vers le bas de l'arc.
    for k in range(1, CELLS):
        a = a0 + (a1 - a0) * k / CELLS
        p = (cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a)))
        draw.line([p, (p[0], p[1] + thick * 0.9)], fill=ink, width=max(1, thick // 5))

    # Suspentes : du pilote vers 7 points d'attache de l'arc.
    pilot = (s * 0.5, s * 0.84)
    for k in range(7):
        a = a0 + (a1 - a0) * (0.5 + k) / CELLS
        p = (cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a)))
        draw.line([pilot, (p[0], p[1] + thick * 0.4)], fill=ink, width=max(1, s // 160), joint="curve")

    # Pilote : tête + corps (silhouette minimaliste).
    hr = s * 0.028
    head = (pilot[0], pilot[1] - s * 0.05)
    draw.ellipse([head[0] - hr, head[1] - hr, head[0] + hr, head[1] + hr], fill=ink)
    draw.line([(pilot[0], head[1] + hr), (pilot[0], pilot[1] + s * 0.02)], fill=ink, width=max(2, s // 70))


def svg_mark(size=256):
    """Le mark en SVG (même géométrie que le rendu PIL)."""
    s = 256.0
    cx, cy, r = s * 0.5, s * 0.56, s * 0.30
    thick = s * 0.035
    parts = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {s:.0f} {s:.0f}" width="{size}" height="{size}">']
    a0, a1 = CANOPY_ANGLES[0]
    for k in range(CELLS):
        s0 = a0 + (a1 - a0) * k / CELLS
        s1 = a0 + (a1 - a0) * (k + 1) / CELLS
        pts = canopy_points(cx, cy, r, s0 - 0.6, s1 + 0.6, 12)
        d = "M " + " L ".join(f"{x:.1f},{y:.1f}" for x, y in pts)
        color = "#d34442" if k % 2 == 0 else "#3b6fb5"
        parts.append(f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{thick:.1f}" stroke-linecap="round" stroke-linejoin="round"/>')
    for k in range(1, CELLS):
        a = a0 + (a1 - a0) * k / CELLS
        x, y = cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))
        parts.append(f'<line x1="{x:.1f}" y1="{y:.1f}" x2="{x:.1f}" y2="{y + thick * 0.9:.1f}" stroke="#1c2836" stroke-width="{thick / 5:.1f}"/>')
    pilot = (s * 0.5, s * 0.84)
    for k in range(7):
        a = a0 + (a1 - a0) * (0.5 + k) / CELLS
        p = (cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a)))
        parts.append(f'<line x1="{pilot[0]:.1f}" y1="{pilot[1]:.1f}" x2="{p[0]:.1f}" y2="{p[1] + thick * 0.4:.1f}" stroke="#1c2836" stroke-width="{s / 160:.1f}"/>')
    hr = s * 0.028
    head = (pilot[0], pilot[1] - s * 0.05)
    parts.append(f'<circle cx="{head[0]:.1f}" cy="{head[1]:.1f}" r="{hr:.1f}" fill="#1c2836"/>')
    parts.append(f'<line x1="{pilot[0]:.1f}" y1="{head[1] + hr:.1f}" x2="{pilot[0]:.1f}" y2="{pilot[1] + s * 0.02:.1f}" stroke="#1c2836" stroke-width="{s / 70:.1f}" stroke-linecap="round"/>')
    parts.append("</svg>")
    return "\n".join(parts)


# ---------------------------------------------------------------- compositions

def render_logo_png(path, size):
    s = size * 2  # rendu 2x puis réduction (antialiasing)
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    draw_mark(ImageDraw.Draw(img), s)
    img = img.resize((size, size), Image.LANCZOS)
    img.save(path)


def render_logo_full_png(path, size):
    """Mark + wordmark, horizontal, fond transparent."""
    H = size
    cap = H * 0.30
    text_w = text_width("CH'MICKAIR", cap)
    sub_w = text_width("HIKE & FLY", cap * 0.42)
    mark_s = int(H * 0.92)
    W = int(mark_s * 0.12 + mark_s + mark_s * 0.25 + max(text_w, sub_w) + H * 0.2)
    img = Image.new("RGBA", (W * 2, H * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    tmp = Image.new("RGBA", (mark_s * 2, mark_s * 2), (0, 0, 0, 0))
    draw_mark(ImageDraw.Draw(tmp), mark_s * 2)
    small = tmp.resize((mark_s, mark_s), Image.LANCZOS)
    img.paste(small, (0, (H - mark_s) // 2), small)
    # Wordmark à droite, centré verticalement sur deux lignes.
    tx = mark_s * 1.25 + max(text_w, sub_w) / 2
    draw_word(d, "CH'MICKAIR", tx, H * 0.22, cap, INK)
    draw_word(d, "HIKE & FLY", tx, H * 0.62, cap * 0.42, (90, 110, 130), stroke_ratio=0.18)
    img = img.resize((W, H), Image.LANCZOS)
    img.save(path)


def cover(src, dst, w, h, crop_bias=0.35, title=True):
    """Composition : capture du jeu (recadrée), dégradé sombre en bas, lockup."""
    img = Image.open(src).convert("RGB")
    sw, sh = img.size
    target = w / h
    cw = int(sh * target)
    if cw > sw:
        cw = sw
    x0 = (sw - cw) // 2
    y0 = int((sh - int(cw / target)) * crop_bias)
    base = img.crop((x0, y0, x0 + cw, y0 + int(cw / target))).resize((w, h), Image.LANCZOS)
    base = base.filter(ImageFilter.GaussianBlur(0.6))

    grad = Image.new("L", (1, h))
    for y in range(h):
        t = y / h
        # sombre progressif à partir de 45 % de la hauteur
        grad.putpixel((0, y), int(210 * max(0.0, (t - 0.42) / 0.58) ** 1.4))
    shadow = Image.new("RGB", (w, h), (14, 24, 38))
    base = Image.composite(shadow, base, grad.resize((w, h)))

    d = ImageDraw.Draw(base, "RGBA")
    if title:
        # mark discret + titre + sous-titre, centrés dans la zone sombre.
        ms = int(h * 0.16)
        tmp = Image.new("RGBA", (ms * 2, ms * 2), (0, 0, 0, 0))
        draw_mark(ImageDraw.Draw(tmp), ms * 2)
        mark = tmp.resize((ms, ms), Image.LANCZOS)
        base.paste(mark, ((w - ms) // 2, int(h * 0.50)), mark)
        cap = h * 0.115
        total, _ = word_paths("CH'MICKAIR")
        d.line  # (wordmark blanc)
        draw_word(d, "CH'MICKAIR", w / 2, h * 0.685, cap, WHITE, stroke_ratio=0.16)
        cap2 = h * 0.05
        draw_word(d, "HIKE & FLY", w / 2, h * 0.845, cap2, (188, 205, 220), stroke_ratio=0.2)
    base.save(dst, quality=92)
    print("écrit", dst, base.size)


if __name__ == "__main__":
    # Source de la pochette : BRANDING_SRC (une capture plus réussie, ex. screenshots/07_voile.png)
    src = os.environ.get("BRANDING_SRC") or os.path.join(ROOT, "screenshots", "05_hud.png")
    with open(os.path.join(OUT, "logo.svg"), "w") as f:
        f.write(svg_mark())
    with open(os.path.join(OUT, "logo-full.svg"), "w") as f:
        f.write(svg_mark(256))
    print("écrit logo.svg / logo-full.svg (le lockup complet est composé en PNG)")
    print("police texte :", FONT_PATH or "fonte monoline maison")
    render_logo_png(os.path.join(OUT, "logo_512.png"), 512)
    render_logo_png(os.path.join(OUT, "logo_128.png"), 128)
    render_logo_full_png(os.path.join(OUT, "logo-full_640.png"), 200)
    cover(src, os.path.join(OUT, "itch_cover.png"), 630, 500, crop_bias=0.30)
    cover(src, os.path.join(OUT, "github_social.png"), 1280, 630, crop_bias=0.25)
