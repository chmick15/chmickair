#!/usr/bin/env python3
"""Extrait les sections et cas de docs/fr/recette.html vers le JSON lu par le jeu.

Le HTML définit SECTIONS en JavaScript (fonctions et map inclus) : on évalue le bloc
<script> qui le contient avec node (aucun navigateur), puis on écrit le JSON :
  {"sections":[{"titre":"…","cas":[{"id":"…","titre":"…","comment":"…","attendu":"…"}]}]}
Usage : python3 tools/recette_export_json.py
"""
import json
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "docs", "fr", "recette.html")
OUT = os.path.join(ROOT, "unity", "ChMickair", "Assets", "StreamingAssets", "recette-tests.json")

JS_DUMP = "\nprocess.stdout.write(JSON.stringify(SECTIONS.map(s => ({id: s.id, titre: s.titre, cas: s.cas}))));\n"


def main():
    html = open(SRC, encoding="utf-8").read()
    scripts = re.findall(r"<script>(.*?)</script>", html, re.S)
    # Le bloc qui définit SECTIONS (le premier contenant « const SECTIONS »).
    block = next((s for s in scripts if "const SECTIONS" in s), None)
    if block is None:
        sys.exit("SECTIONS introuvable dans " + SRC)
    # Le bloc peut toucher au DOM plus bas : on ne garde que la partie qui va jusqu'à SECTIONS.
    end = block.index("\nfunction aujourdhui")
    js = block[:end] + JS_DUMP
    res = subprocess.run(["node", "-e", js], capture_output=True, text=True, check=False)
    if res.returncode != 0:
        sys.exit("node a échoué : " + res.stderr[-800:])
    data = json.loads(res.stdout)
    sections = []
    for s in data:
        cas = [{"id": c["id"], "titre": c["label"], "comment": c["test"], "attendu": c["attendu"]} for c in s["cas"]]
        sections.append({"titre": s["titre"], "cas": cas})
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump({"sections": sections}, f, ensure_ascii=False, indent=1)
    total = sum(len(s["cas"]) for s in sections)
    print("%d sections, %d cas -> %s" % (len(sections), total, OUT))


if __name__ == "__main__":
    main()
