# Plan de promotion — GitHub + itch.io (à exécuter, rien à brancher dans le code)

*Tout le contenu est prêt sur cette branche. Ce document dit quoi mettre où, dans quel ordre, et ce qui reste à la main.*

---

## 1. Ce qui a été préparé sur cette branche

| Livrable | Fichier(s) | État |
|---|---|---|
| Logo (mark vectoriel) | `branding/logo.svg`, `logo_512.png`, `logo_128.png` | ✅ généré, préréglages figés |
| Lockup complet (mark + nom + sous-titre) | `branding/logo-full_640.png` | ✅ |
| Pochette itch.io | `branding/itch_cover.png` (630 × 500) | ✅ prête à uploader |
| Aperçu social GitHub | `branding/github_social.png` (1280 × 630) | ✅ prêt à uploader |
| Générateur reproductible | `tools/branding/generate_branding.py` | ✅ testé (aucune police embarquée : cherche DejaVu Bold/Helvetica/Arial, sinon fonte monoline maison) |
| Fiche itch.io FR (textes prêts à coller) | `docs/fr/fiche-itch.md` | ✅ |
| Fiche itch.io EN | `docs/en/itch-page.md` | ✅ |
| Plan de captures manquantes | `docs/fr/captures-a-prendre.md` | ✅ |
| README mis à jour (logo, section presse) | `README.md`, `README.fr.md`, `README.es.md` | ✅ |

**Règle assets respectée** : tout est dessiné par code ; le texte utilise une police système libre (DejaVu Sans Bold, licence Bitstream Vera) ou, à défaut, la fonte monoline maison — aucun fichier de police commité.

---

## 2. GitHub — actions (une fois la branche fusionnée)

1. **Aperçu social** : Settings → General → Social preview → *Edit* → uploader `branding/github_social.png`. (Upload manuel : GitHub ne le fait pas via le dépôt.)
2. **Description du dépôt** : `Simulateur de parapente Hike & Fly gratuit — école, missions, compétitions. Free Hike & Fly paragliding simulator.` (limité à ~350 signes)
3. **Topics** (Settings → General → Topics) : `unity`, `paragliding`, `flight-simulator`, `hike-and-fly`, `simulator`, `indie`, `gpl3`
4. **README** : déjà à jour sur la branche (logo en tête, lien itch, section presse) — rien à faire de plus.
5. **Releases** (optionnel, recommandé plus tard) : une release par version itch avec les mêmes zips — le lien « Releases » rassure.

## 3. itch.io — actions (tableau de bord https://itch.io/dashboard)

1. **Cover** : remplacer par `branding/itch_cover.png` (630 × 500 — itch recadre à cette taille exacte).
2. **Screenshots** : uploader dans l'ordre : `05_hud` (voile déployée au-dessus de la vallée), `01_titre`, `03_velo`, `02_vol`, `04_pieces`. Recharger la page en navigation privée pour voir le changement.
3. **Textes** : coller depuis `docs/fr/fiche-itch.md` (description courte, corps, tags) — adapter seulement si la page actuelle contient quelque chose que cette fiche n'a pas (alors rapatrier cette ligne dans la fiche pour ne rien perdre).
4. **Tags** : `paragliding, flight-sim, hike-and-fly, outdoors, sports, relaxing, singleplayer, casual, simulator, free` (max 10).
5. **Classification** : Downloadable · Released (ou *In development* pour afficher la progression — recommandé tant que les jalons continuent) · gratuit.
6. **Devlog** (optionnel mais efficace) : un court article par jalon, en reprenant le texte FR de `docs/fr/fiche-itch.md` comme base ; les 29 tests réseau et la soufflerie font des sujets de devlog racontables (captures à l'appui).

## 4. Captures manquantes (le seul travail « en jeu »)

Suivre `docs/fr/captures-a-prendre.md` : 7 vues listées (gonflage, voile de côté, compétition, précision, téléphérique, école, crépuscule) avec les outils existants (`tools/unity_batch.sh`). Quand la vue « voile de côté » est prise :

```bash
BRANDING_SRC=screenshots/07_voile.png python3 tools/branding/generate_branding.py
```

…puis re-uploader la pochette et l'aperçu social.

## 5. Cohérence à vérifier avant publication

- [ ] **Nombre de voiles** : cette branche est basée sur `main` (12 voiles). Après fusion de la PR #7 (20 voiles), mettre à jour « 12 » → « 20 » dans les trois README et dans les deux fiches itch (1 ligne chacune), et régénérer si un visuel mentionne le chiffre (aucun ne le mentionne).
- [ ] **Version itch = version du zip** : le CHANGELOG indique le jalon courant ; si la page passe en *In development*, ajouter le numéro dans le titre du zip.
- [ ] **Langues** : la page itch affiche FR + EN (fiches prêtes) ; l'ES peut attendre (le jeu lui-même est trilingue).
- [ ] **Liens croisés** : la page itch pointe vers le dépôt GitHub (déjà dans les crédits des fiches) ; les README pointent vers la page itch (déjà fait).

## 6. Estimation

| Action | Durée |
|---|---|
| GitHub (social preview, description, topics) | 15 min |
| itch (cover, captures, textes, tags) | 45 min |
| 7 nouvelles captures en jeu | 1–2 h |
| Devlog (optionnel) | 30 min/article |
