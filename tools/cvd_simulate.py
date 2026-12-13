#!/usr/bin/env python3
"""Versions daltoniennes simulées des captures (lot V33-LISIBILITE).

Usage : python3 tools/cvd_simulate.py <dossier ou png>... [--only motif]
Pour chaque PNG (sauf ceux déjà simulés), écrit trois fichiers à côté :
  <nom>__protan.png, <nom>__deutan.png, <nom>__tritan.png
Simulation de Machado, Oliveira et Fernandes (2009), sévérité 1, appliquée en RGB LINÉAIRE (même matrice que
ChMickair.Sim.Hud.ItemStatuses.Simulate, testée dans sim-tests). Utilise ImageMagick (magick) s'il est installé,
sinon Pillow (plus lent).
"""
import os
import shutil
import subprocess
import sys

MATRICES = {
    "protan": [[0.152286, 1.052583, -0.204868], [0.114503, 0.786281, 0.099216], [-0.003882, -0.048116, 1.051998]],
    "deutan": [[0.367322, 0.860646, -0.227968], [0.280085, 0.672501, 0.047413], [-0.011820, 0.042940, 0.968881]],
    "tritan": [[1.255528, -0.076749, -0.178779], [-0.078411, 0.930809, 0.147602], [0.004733, 0.691367, 0.303900]],
}


def with_magick(src, dst, m):
    flat = " ".join(f"{v:.6f}" for row in m for v in row)
    subprocess.run(["magick", src, "-alpha", "off", "-colorspace", "RGB", "-color-matrix", flat, "-colorspace", "sRGB", dst], check=True)


def with_pillow(src, dst, m):
    from PIL import Image
    lin = [((c / 255) / 12.92 if c <= 10 else (((c / 255) + 0.055) / 1.055) ** 2.4) for c in range(256)]
    def gam(v):
        v = 0.0 if v < 0 else 1.0 if v > 1 else v
        return round(255 * (12.92 * v if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055))
    img = Image.open(src).convert("RGB")
    out = []
    for r, g, b in img.getdata():
        lr, lg, lb = lin[r], lin[g], lin[b]
        out.append(tuple(gam(m[i][0] * lr + m[i][1] * lg + m[i][2] * lb) for i in range(3)))
    res = Image.new("RGB", img.size)
    res.putdata(out)
    res.save(dst)


def main(args):
    only = None
    if "--only" in args:
        i = args.index("--only")
        only = args[i + 1]
        args = args[:i] + args[i + 2:]
    files = []
    for a in args:
        if os.path.isdir(a):
            files += [os.path.join(a, f) for f in sorted(os.listdir(a)) if f.endswith(".png")]
        else:
            files.append(a)
    files = [f for f in files if not any(f.endswith("__" + k + ".png") for k in MATRICES)]
    if only:
        files = [f for f in files if only in os.path.basename(f)]
    use_magick = shutil.which("magick") is not None
    for f in files:
        for k, m in MATRICES.items():
            dst = f[:-4] + "__" + k + ".png"
            (with_magick if use_magick else with_pillow)(f, dst, m)
        print("simulé :", os.path.basename(f))


if __name__ == "__main__":
    main(sys.argv[1:])
