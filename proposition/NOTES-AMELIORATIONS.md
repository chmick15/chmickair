# Proposition d'amélioration du pilote (PilotRig v27)

Périmètre : **`Assets/Scripts/Game/Paraglider/PilotRig.cs` uniquement** — aucune autre classe modifiée,
aucun nouvel asset, API publique inchangée (tout ce qui existait reste appelable pareil).

## Contenu de la proposition

| Fichier | Rôle |
|---|---|
| `PilotRig.cs.patch` | Patch à appliquer sur `main` (`git apply PilotRig.cs.patch`) — ou voir le diff directement dans la PR |
| `apercu-pilote.html` | Aperçu 3D local (Three.js) : « Actuel vs Amélioré » côte à côte, avec les contrôles de la proposition. S'ouvre dans un navigateur, ne nécessite rien d'autre |

## Améliorations

### 1. Réalisme visuel
- **Yeux** : blanc et iris (sous-maillages 10-11 de la tête), alignés sur les verres des lunettes,
  à fleur de la surface du visage. Absents de la version actuelle — c'est le manque le plus visible
  du visage, notamment dans l'aperçu boutique et en vue 3e personne.
- Le reste (nez, oreilles, pommettes, arcades, lèvres, mèches) existait déjà et est conservé.

### 2. Personnalisation
- `PilotMorphology { Build, Limbs }` + `SetMorphology()` : **carrure** (0,85–1,20 : épaules, buste,
  rayons des bras) et **longueur relative des bras** (0,94–1,06). Limites assumées : les jambes gardent
  leur longueur pour que les pieds restent ancrés au sol (`FeetLocalY` dépend de la simulation, hors
  périmètre PilotRig) ; la hauteur « assis en vol » est pilotée par le CoM de la sim.
- `PilotHair { FromSex, Short, Mid, Long }` + `SetHairStyle()` : la longueur des mèches devient un
  réglage indépendant du sexe (comportement v22 conservé par défaut avec `FromSex`).
- `SetAppearance(skin, hair)` : teintes de peau et de cheveux (matériaux partagés, comme les couleurs
  d'équipement) ; les lèvres suivent la peau automatiquement.

### 3. Performance
- **Cache de maillages partagés** (`SharedMesh`/`MeshCache`) : les pièces sont identiques pour tous les
  pilotes de même configuration (tenue, accessoires, sexe, coiffure, morphologie, positions de
  mousquetons). Aujourd'hui chaque instance reconstruit et possède ses propres `Mesh` — avec plusieurs
  compétiteurs IA et randonneurs en scène, c'est autant de maillages et de mémoire en double. Le cache
  supprime aussi le coût CPU de reconstruction à chaque création (boutique, refits).
  `ReleaseMeshes()` conserve son rôle (destruction des objets) mais ne détruit plus les maillages partagés.
- **Zéro allocation par image dans `ApplyPose`** : la liste d'exclusions d'`AddHeld`, le tableau de bras
  et les tableaux de points de prise sont réutilisés d'une image à l'autre (avant : 2 listes + 4 tableaux
  alloués par image et par pilote).

## Recommandation « assets ou pas »
Rester **100 % procédural** pour ce périmètre : le projet n'a aucune dépendance d'asset pour les
personnages, le pipeline actuel (MeshKit + matériaux générés) est cohérent et léger en mémoire.
Des assets (FBX riggé + textures) ne se justifieraient que pour un saut de qualité faciale important
(blendshapes, expressions), avec un coût réel en taille de build et en complexité — à envisager
séparément si tu le souhaites, pas dans ce patch.

## Vérification faite
- Diff appliqué proprement sur une copie de `main`, accolades/parenthèses équilibrées, plus aucune
  référence aux anciens `Own`/`KillMeshes`/`_meshes`.
- **À valider dans Unity** (le sandbox n'a pas d'éditeur Unity) : ouvrir la scène `Titre` ou `Vallee`,
  vérifier l'aperçu pilote (boutique/menu), un vol avec freins + accélérateur, la marche au sol et
  l'apparition de plusieurs compétiteurs.
