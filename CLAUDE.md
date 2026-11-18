# CLAUDE.md — règles du projet Ch'Mickair

Simulateur de vol libre Hike & Fly (parapente uniquement ; BASE jump retiré par décision client du 14/11/2026). **Migration en cours vers Unity 6000.5.8f1 (URP), projet `unity/ChMickair/`** (ADR-027) ; l'ancien projet Godot `game/` sert de référence.
**Source de vérité : `docs/cahier-des-charges.md`.** Décisions : `docs/fr/decisions-techniques.md`.

## Méthode (cahier C.1)
Développer un jalon en autonomie → tester soi-même → documenter (sous-agent Haiku, FR + ES, blocs Explication / Pratique / Exercice) → montrer + 2-5 tests client → attendre validation. Décisions mineures : choisir, documenter, signaler. Toute correction met à jour la doc concernée **et** `docs/CHANGELOG.md`.

## Commandes
- Tests : `tools/run_tests.sh`
- Cuisson des régions (après modif du générateur) : `tools/bake_region.sh`
- Banc d'essai natif : `tools/godot.sh --path game --rendering-driver opengl3 --resolution 1728x1117 -- --bench`
- Étalonnage du vol : `tools/calibrate_flight.sh` ; captures natives : `tools/godot.sh --path game --rendering-driver opengl3 --resolution 1280x720 -- --shots=<dossier>` (vol/météo) ou `-- --shots4=<dossier>` (objets, PNJ, téléphérique)
- Le navigateur intégré est bridé (rAF ~1-20/s) quand il est caché : ne pas s'y fier pour les IPS.
- Export Web : `tools/export_web.sh` (→ `build/web/`)
- Serveur local : `python3 tools/serve_web.py` → http://localhost:8060
- Godot : `tools/godot.sh` (variable `GODOT` pour surcharger le chemin)

## Unity (refonte)
- Simulation pure : `unity/ChMickair/Assets/Scripts/Sim/` (C# 9, `System.Numerics`, aucune référence UnityEngine), testée hors Unity : `dotnet test sim-tests`.
- Unity en ligne de commande : `/Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath unity/ChMickair …` (licence Personal activée dans Unity Hub).
- Assets : gratuits uniquement, licence notée dans `docs/CREDITS.md`.

## Règles de code (Godot, historique)
- Renderer **Compatibility** uniquement (seul dispo en Web). Pas de C#, pas de GDExtension (sauf ADR contraire).
- `src/sim/` = simulation pure (`RefCounted`, aucun nœud), avancée **uniquement** via `SimClock.ticked` avec `dt` fixe (120 Hz). Aléatoire toujours à graine.
- GDScript typé statiquement. Textes UI via `tr()` + `game/i18n/strings.csv` (fr, en, es).
- Assets : procédural ou CC0 uniquement, listés dans `docs/CREDITS.md`.
- Budget 0 € : aucun service ou asset payant.
