#!/usr/bin/env python3
"""Fond de l'écran titre et du chargement : une image de la séquence « titre » (PromoCaptures) assombrie côté menu.

  tools/unity_playtest.sh /tmp/promo.log -executeMethod ChMickair.EditorTools.PromoCaptures.Run -captureDir D -promoShots titre,titre21
  python3 tools/title_background.py D 160
"""
import os, sys
from PIL import Image

NIGHT = (0x05, 0x08, 0x0B)
OUT = os.path.join(os.path.dirname(__file__), "..", "unity/ChMickair/Assets/Branding/Resources/Branding")


def lerp(a, b, t):
    t = max(0.0, min(1.0, t))
    return a + (b - a) * t


def veil(u, v):
    """Opacité du voile nuit : u de gauche à droite, v de bas en haut (menu à gauche, crédits en bas)."""
    t = max(0.0, min(1.0, (u - 0.30) / 0.24))
    a = lerp(0.80, 0.66, u / 0.30) if u < 0.30 else lerp(0.66, 0.0, t * t * (3 - 2 * t))
    return max(a, lerp(0.50, 0.0, v / 0.22))


def main(folder, frame):
    for shot, name, size in (("titre", "montage-16x9.jpg", (1600, 900)), ("titre21", "montage-21x9.jpg", (2520, 1080))):
        img = Image.open(os.path.join(folder, shot, f"{frame:04d}.jpg")).convert("RGB").resize(size, Image.LANCZOS)
        w, h = 320, 180
        mask = Image.new("L", (w, h))
        mask.putdata([round(255 * veil(x / (w - 1), 1 - y / (h - 1))) for y in range(h) for x in range(w)])
        img.paste(Image.new("RGB", size, NIGHT), (0, 0), mask.resize(size, Image.BICUBIC))
        img.save(os.path.join(OUT, name), quality=92)
        print(name, size)


main(sys.argv[1], int(sys.argv[2]))
