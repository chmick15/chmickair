# Essais du 24/12/2026 : sections 5, 6, 7 et 13 de la recette

Joués dans le jeu par un pilote scripté (`RecettePlayTest`), avec les touches du joueur et les réglages par défaut.
Relancer : `tools/unity_playtest.sh LOG -executeMethod ChMickair.EditorTools.RecettePlayTest.Run -captureDir DOSSIER [-recette vol,acro,boutique,missions,compet]`

## Résultat

| Section | Essayé | Résultat |
|---|---|---|
| 5. Missions et défis du jour | départ à pied, étalage, envol, 15 s de vol (18 missions, 6 défis) | 23 sur 24 ; « Posé de précision du Cross » ne décolle pas |
| 5. Compétitions | inscription, départ, 25 s de course, abandon (11) | 11 sur 11, après correction de « Durée au soaring » |
| 6. Boutique | 24 voiles en S, M, L (essai, achat, débit), vente, bourse vide, code Kim Possible, 33 vêtements homme et femme, 3 langues à 100 et 150 % | tout passe, après correction des textes et de l'aperçu |
| 7. Vol | fermeture gauche et droite, posé précis, posé raté et relance, amerrissage | tout passe |
| 13. Voltige | wing-over (33), looping (51), spirale (52), SAT (53), hélicoptère (54), infinity (55), décrochage Nanard | tout passe |

## Défauts ouverts

1. **Posé de précision du Cross** : le Grand Décollage du Cross ne permet de décoller par aucune des 7 météos, de 9 h à 17 h (pente de 10° qui s'aplatit, voile qui retouche, ou arbres). Il faut déplacer le point de 40 m vers l'est (pente de 22°) et recuire le relief.
2. **Montée de la crête du Soaring** : le classement montre dès le départ les temps d'arrivée des adversaires (56 min à 1 h 02).
3. **Tour de cou** : caché par le casque dans l'aperçu ; on ne voit pas ce qu'on achète. Vignette « Bonnet à pompon » trop petite pour la pilote.
4. **Posé raté** : « Atterrissage réussi ! » et « Mission échouée » s'affichent ensemble.

## Non couvert par ces essais

- Missions jouées jusqu'au bout avec récompense : seul le posé de précision à Saint-Aile l'est ici ; `sim-tests-world` en vole 6 autres jusqu'au bout, sans la récompense.
- Compétitions terminées, filtres et tri de la boutique, double appui hors PTV, défi « Vol rasant suivi », rotation de l'aperçu à la souris.
- Tout ce qui se juge à la main : sensations, sons, fluidité.
