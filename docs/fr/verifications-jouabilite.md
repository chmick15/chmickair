# Vérification jouabilité complète — leçons, missions, défis, compétitions (chantier 8)

> **Consigne du client (2026-12-10)** : « il faut vérifier chaque leçon, mission, défi,
> compétition — il faut forcément qu'il y ait quelque chose à faire à apprendre, et que
> chaque élément soit réalisable, que les conditions permettent le vol, le décollage,
> l'atterrissage si nécessaire. S'assurer que chaque mission est réalisable — par exemple
> **Défi Vol Rasant suivi : je ne peux pas décoller à cause du relief, problème**. Il faut
> vérifier qu'il n'y ait aucun bug dans l'application, que la navigation soit fluide et
> logique, qu'on comprenne facilement à quoi sert chaque chose, que le menu soit impeccable. »

C'est une **passe d'assurance qualité de bout en bout**, à faire une fois tout le branchage
terminé (chantiers 1–7) — sauf les bugs bloquants signalés (V1 ci-dessous), à corriger dès
leur découverte.

## 1. La règle des 4 conditions (vrai pour CHAQUE élément jouable)

Pour **chacune** des 18 leçons (`Lessons.Build`), des 10 missions (`MissionCatalog.cs`), du
**défi du jour** et de **chaque compétition** (`CompetitionCatalog.cs`), vérifier que :

| # | Condition | Comment vérifier |
|---|-----------|------------------|
| C1 | **Il y a toujours quelque chose à faire et à apprendre** — aucune étape passive : consigne affichée, action du joueur, condition vérifiée sur la sim, retour visible (règle § 2 sexies de `lecons-ecole-ameliorations.md`) | Relire chaque étape en jouant ; toute étape sans action est un bug |
| C2 | **L'élément est réalisable de bout en bout** : le décollage est possible (relief, espace, pente, vent), le vol tient, et l'atterrissage/posé est possible quand l'élément l'exige | Parcourir chaque élément en entier, du brief au résultat |
| C3 | **Les conditions permettent le vol** : point de décollage praticable, météo du site cohérente avec l'objectif (pas de vent nul pour du soaring, pas de foehn bloquant en leçon d'école…) | Lancer chaque élément et constater ; corriger préréglages/sites si besoin |
| C4 | **Aucun bug** : crash, état bloquant, compteur ou validation qui ne se déclenche pas, texte brut/tronqué/superposé, sauvegarde perdue | Journal de la passe + preuves dans `docs/fr/preuves/` |

Un seul élément qui rate une condition = ticket de correction. **Le résultat attendu : 100 %
des éléments jouables de bout en bout, sans blocage, avec un apprentissage clair.**

## 2. Bugs de réalisabilité — V1 n'est qu'un EXEMPLE (prioritaire)

- **V1 — « Défi Vol Rasant suivi » : décollage impossible à cause du relief.** *Statut (2026-12-13) : corrigé (nouveau départ du couloir, lot V33-SPEEDFLY-DECO) et prouvé par `V33SpeedflyCorridorTests.OnFootTakeoffThenLowPassOfLevelOne` : décollage à pied puis vol rasant de 200 m validé. Reste la passe C1–C4 sur les autres éléments.* Constaté par
  le client en jeu. À reproduire, diagnostiquer (pente du décollage, obstacle, vent, point
  d'apparition, zone d'envol trop courte ou en montée) et corriger — puis appliquer la même
  vérification à **tous** les points de départ des défis et missions qui exigent un vol rasant
  ou bas. Preuve à déposer dans `docs/fr/preuves/`.
- **V1 n'est qu'un exemple.** Le client l'indique explicitement : « il y en a sûrement
  d'autres qui posent problème ». La passe C1–C4 ci-dessus existe justement pour les trouver
  TOUS : chaque leçon, mission, défi et compétition est parcourue en entier, ajustée si
  besoin, et re-validée. Un élément bloqué, trop dur, trop facile, mal calibré ou dont les
  conditions n'autorisent pas le décollage/l'atterrissage = ticket de correction, sans
  exception. Aucun élément n'est présumé bon tant qu'il n'a pas été vérifié en jeu.
- **Meilleure distinction entre les 4 familles** : chaque famille doit être clairement
  distincte dans son rôle et sa présentation — la **leçon** enseigne (consigne guidée,
  moniteur, altitude minimale) ; la **mission** applique un objectif concret (balise,
  distance, précision) ; le **défi du jour** est une épreuve courte, renouvelée chaque jour
  (même code que MS5, récompense pièces + cosmétique) ; la **compétition** oppose le joueur
  aux IA avec départ commun et chrono. Un joueur doit savoir en un regard à quelle famille
  il a affaire et ce qu'on attend de lui — si deux familles se ressemblent trop, clarifier
  leur présentation (icône, libellé, écran, récompense).

## 3. Navigation fluide, logique et lisible (la « carte mentale » du joueur)

- **Parcours type à vérifier sans friction** : menu principal → école (leçon) → retour →
  missions → défi du jour → compétitions → boutique (choisir sa voile par PTV) → vol libre →
  pause/options (volume, langue, qualité) → reprise. Chaque enchaînement se fait en 1–2 clics
  et on retombe logiquement d'où on venait.
- **À quoi sert chaque chose doit se comprendre en un regard** : chaque bouton, chaque entrée
  de menu porte un libellé clair (i18n FR/EN/ES) ; au premier lancement, le joueur comprend
  où aller pour apprendre, où pour se mesurer, où pour s'équiper.
- **Menu impeccable** : s'appuie sur la charte du chantier 2 (aucun message brut, tronqué ou
  superposé ; une zone par rôle) — étendre la passe à **tous les écrans** (école, missions,
  défis, compétitions, boutique, carte, mobile, options), pas seulement les messages de vol.
- **Cohérence des états** : une leçon validée, une mission terminée, un défi du jour réussi
  se voient immédiatement (coche, badge, pièces) ; les éléments verrouillés expliquent
  **pourquoi** (licence, pièces) et comment se débloquer (renvoi vers la leçon qui l'octroie).

## 4. Méthode et livrables

1. **Liste de contrôle par élément** : un tableau des 18 leçons + 10 missions + défi du jour +
   compétitions, colonnes C1–C4, statut ✅/❌, ticket si ❌.
2. **Corrections** : chaque ticket corrigé passe par tester → documenter → monter (CHANGELOG).
3. **Re-passe finale** : les éléments corrigés sont rejoués en entier avant d'être cochés.
4. **Preuves** : captures/vidéos des éléments critiques (V1 avant/après, décollages des
   défis) dans `docs/fr/preuves/` (nommage `AAAA-MM-JJ-sujet.ext`).
5. **Rendu client** : tableau complet + liste des bugs corrigés + ce qui reste ouvert.

Effort estimé : ~1 j de passe + corrections (à évaluer ticket par ticket).

## 5. Vérifications (faites à l'écriture)

- Comptes réels vérifiés dans le code : 18 leçons (`Lessons.cs:180–201`), 10 missions
  (`MissionCatalog.cs:42–51`), défi du jour (à créer, § 2 quinquies de
  `lecons-ecole-ameliorations.md`), compétitions (`CompetitionCatalog.cs`, licences
  `decollage`/`cross`/`siv`).
- Le bug V1 est signalé par le client en jeu (relief bloquant le décollage d'un défi de vol
  rasant) — pas encore reproduit ici (pas d'accès Unity dans la sandbox) : reproduction et
  diagnostic par Claude avec preuve.
