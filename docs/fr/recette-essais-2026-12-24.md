# Essais du 24/12/2026 : sections 5, 6, 7 et 13 de la recette

Joués dans le jeu par un pilote scripté (`RecettePlayTest`), avec les touches du joueur et les réglages par défaut.
Relancer : `tools/unity_playtest.sh LOG -executeMethod ChMickair.EditorTools.RecettePlayTest.Run -captureDir DOSSIER [-recette vol,acro,boutique,missions,compet]`

## Résultat

| Section | Essayé | Résultat |
|---|---|---|
| 5. Missions et défis du jour | départ à pied, étalage, envol, 15 s de vol (18 missions, 6 défis) | 23 sur 24, puis 24 sur 24 après la correction du Cross |
| 5. Compétitions | inscription, départ, 25 s de course, abandon (11) | 11 sur 11, après correction de « Durée au soaring » |
| 6. Boutique | 24 voiles en S, M, L (essai, achat, débit), vente, bourse vide, code Kim Possible, 33 vêtements homme et femme, 3 langues à 100 et 150 % | tout passe, après correction des textes et de l'aperçu |
| 7. Vol | fermeture gauche et droite, posé précis, posé raté et relance, amerrissage | tout passe |
| 13. Voltige | wing-over (33), looping (51), spirale (52), SAT (53), hélicoptère (54), infinity (55), décrochage Nanard | tout passe |

## Défauts ouverts

1. ~~Posé de précision du Cross~~ **corrigé le 24/12** : décollage déplacé de 100 m vers l’est, cap 200°, relief recuit ; décollage vérifié à 9 h, 12 h et 15 h par les cinq météos favorables.
2. ~~Montée de la crête du Soaring~~ **corrigé le 24/12** : le classement suit l'horaire de chacun (à pied, en vol, puis temps d'arrivée à l'heure dite).
3. ~~Tour de cou et bonnet à pompon~~ **corrigé le 24/12** : casque retiré pendant l'essai, tour de cou porté par-dessus le col, tête cadrée de près (aperçu et vignettes).
4. ~~Posé raté~~ **corrigé le 24/12** : pendant une épreuve, le message dit « Posé : 0,2 m/s vertical… » ; seule l'épreuve dit si c'est réussi.
5. ~~Montée de la crête du Soaring, arrivée~~ **corrigé le 24/12** : la course finissait dès l'envol (balise de 400 m de rayon, terrain à 315 m) ; il faut maintenant se poser à moins de 100 m de la manche à air. Jouée jusqu'au résultat : posé à 27 m, 1er, 30 pièces ; posé à 114 m, hors course (marche et trajet en vol abrégés).

## Non couvert par ces essais

- Missions jouées jusqu'au bout avec récompense : seul le posé de précision à Saint-Aile l'est ici ; `sim-tests-world` en vole 6 autres jusqu'au bout, sans la récompense.
- Compétitions terminées (sauf la montée du Soaring), filtres et tri de la boutique, double appui hors PTV, défi « Vol rasant suivi », rotation de l'aperçu à la souris.
- Tout ce qui se juge à la main : sensations, sons, fluidité.
