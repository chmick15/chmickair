# Tests utilisateurs simulés — v18 (17/11/2026)

Mêmes quatre profils qu'en v17, critères élargis : compréhension globale, textes explicatifs, premier lancement et chargement, sauvegarde et reprise, recommencer de zéro, réglages et accessibilité. Évaluation sur captures, textes (FR, EN, ES) et code ; pas de partie jouée en temps réel. Mesures de l'équipe : scène chargée en **≈ 3 s** (Mac M1 Pro, 2 essais : 2,9 et 2,6 s), sauvegarde réelle dans `~/Library/Application Support/com.Ch-Mickair.Ch-Mickair/progress.json`.

## Notes

| Profil | v17 | **v18** | Ce qui a progressé | Ce qui bloque encore |
|---|---|---|---|---|
| Léa, débutante (FR) | 6 | **7** | accueil « Aller voir Julien », objectifs lisibles, pièces dès l'école, messages sans chevauchement | sauvegarde invisible, recommencer impossible, pas d'écran de chargement, jargon restant, 2 boutiques homonymes |
| Javier, pilote (ES) | 5 | **6** | accueil, file de messages, glossaire, virage 30 % juste, un seul vario | vario payant (leçon 7 bloquante), pas de sécurité (secours, check-list), spirale/fermetures, français résiduel en ES, virgule décimale |
| Tom, compétiteur (EN) | 5 | **6** | objectifs, pièces dès l'école, 3 essais et niveaux, combinaisons manette | libellés manette FAUX (leçons 2, 3, 5 bloquantes à la manette), contournement des essais, récompenses mal expliquées |
| Camille, collectionneuse (FR) | 5,5 | **5,5** | menu cohérent sélection/équipé, vues Pilote/Tenue/Voile, coloris nommés, taille conseillée | effets d'accessoires affichés « aucun » à tort, aperçu de voile peu lisible, pas de compteur de collection, sauvegarde fragile |

**Moyenne : 6,1/10 (v17 : 5,4).** Notes communes basses : **sauvegarde et reprise (4/10)**, **recommencer de zéro (1/10)**, **manette (4/10)**.

## Constats vérifiés dans le code
- **Sauvegarde** : un seul fichier `progress.json` (pièces, sac, matériel, tenue, leçons, brevets, lieux), écrit à chaque gain/achat/leçon/mission, toutes les 20 s à pied et à la fermeture. **Aucun message « sauvegardé ».** Écriture non atomique ; **un fichier illisible est ignoré sans message puis écrasé** sous 20 s par un inventaire vide (perte silencieuse). Pas de copie de secours, pas d'export/import (cahier B.9), pas de profils.
- **Reprise** : la position n'est pas sauvée ; on redémarre toujours à Saint-Aile.
- **Recommencer de zéro** : n'existe pas (seule voie : supprimer le fichier à la main).
- **Chargement** : ≈ 3 s sans écran de chargement (le texte « Chargement de la vallée… » existe mais n'est jamais affiché) ; « Qualité auto » ne réduit pas la résolution si l'image est lente.
- **Manette** : les aides affichent des touches fausses pour marcher, courir/gonfler (« RB » au lieu du stick) et la sellette (« X ») ; Shift/Esc/Tab/Espace/Entrée non traduits ; infobulle du glossaire à la souris seulement.
- **Effets** : lunettes, radio et GPS affichent « Effet : aucun » alors qu'ils agissent ; casque intégral (« protection renforcée ») et gants cuir (« meilleure prise ») sans effet réel.

## Recommandations détaillées (par priorité)

### P0 — Sauvegarde, reprise, recommencer (4 profils)
1. **Sauvegarde sûre** : écrire `progress.json.tmp` puis renommer ; garder `progress.json.bak` ; si la lecture échoue, mettre le fichier de côté (`progress.corrompu-<date>.json`), charger la copie de secours et prévenir : « Ta sauvegarde était illisible : la copie de secours du <date> a été chargée. »
2. **Sauvegarde visible** : petit indicateur discret (icône 1 s) après chaque écriture ; « Dernière sauvegarde : 14:32 » dans Réglages.
3. **Recommencer de zéro** : Réglages → « Recommencer depuis le début », dialogue (Non par défaut) : « Effacer ta progression : N pièces, N articles, N brevets ? Tes réglages sont conservés. » [Non] [Oui, tout effacer] ; le fichier est archivé, pas supprimé.
4. **Exporter / importer** la progression (cahier B.9) et « Ouvrir le dossier des sauvegardes ».
5. **Reprise** : sauver la position (et le lieu) à la fermeture ; au lancement, « Reprendre où tu étais » ou « Aller à… ».

### P0 — Manette (Tom)
6. Libellés manette justes : marche = stick gauche, courir/gonfler = stick gauche vers le haut, sellette = stick gauche ←/→ ; équivalents manette de Maj, Échap, Tab, Espace, Entrée ; infobulle du glossaire accessible à la manette ; vérifier les leçons 2, 3 et 5 au pad.

### P1 — Chargement et performance
7. Écran de chargement (fond + « Chargement de la vallée… » + astuce), fondu vers le menu ; « Qualité auto » qui baisse la résolution si l'image ralentit ; vignettes de la boutique rendues une par image et rafraîchies après achat/équipement.

### P1 — Textes et compréhension
8. Expliquer le but du jeu en 3 lignes à l'accueil (« Hike & Fly : marcher, décoller, voler, progresser ») ; renommer ou scinder l'onglet « Missions » (École / Missions / Compétitions).
9. Glossaire complété : fermeture, décrochage, suspentes (A), manche à air, arrondi, contre-braquer, balise, trim, chute mini, charge alaire, allongement, norme EN, Hike & Fly ; infobulles sur les fiches d'articles.
10. Récompenses expliquées : « une seule fois » sur les missions, « seule l'amélioration de rang paie » en compétition, « reste à gagner : N pièces » ; corriger le texte des astuces (illisible) et « +2 pièces » (c'est 5).
11. Deux boutiques, deux noms : « Boutique de vol libre · Théo » et « Matériel de marche · Lucie ».
12. Espagnol : relecture par un pilote (Crash → impacto, manche → manga, Port-Thermique → Puerto Térmico, forfait, plegada/cierre, SUELO, Planeo/Finura) ; **virgule décimale** en FR et ES (vario, approche, GPS, bulletin).

### P1 — Équipement (Camille)
13. Effets exacts : lunettes, radio, GPS décrits avec leur vrai effet ; casque/gants sans effet → texte corrigé (ou effet réel) ; règle de prix des tailles écrite une seule fois.
14. Aperçu de voile lisible : vue de dessus par défaut, toute la toile dans le cadre, nom et boutons hors de l'image ; motif d'origine visible sur la pastille.
15. Collection : compteur global (« 12 / 270 exemplaires »), « ≈ N vols » sous les prix ; libellés tronqués et chevauchements corrigés (« Pilote entier », onglets Marche/Accessoires, libellé de sellette sur le casque, liste sous « S'équiper »).

### P1 — Réalisme pilote (Javier)
16. Vario de base gratuit (prêté pendant l'école), vario de poignet = mieux ; parachute de secours et vraie check-list pré-vol ; résumé du préréglage soaring aligné sur la mesure.

### P2 — Réglages et accessibilité
17. Taille du texte (3 niveaux), mode contraste/daltonisme, fish-eye à 0 par défaut, interface « réduite » par défaut jusqu'au brevet, unités au choix (km/h ou m/s pour vitesse et vario), réinitialiser les réglages.

### P2 — Compétitions
18. Arrêter après le départ consomme l'essai (plus de relance jusqu'à une météo favorable) ; graine liée à l'inscription ; « Glossaire » et ligne de renouvellement sans chevauchement en 1280×720.

## Ordre conseillé
P0 sauvegarde/recommencer + manette → P1 chargement, textes, équipement, réalisme → P2 réglages et compétitions.

---

## Suivi des notes (v20 → v21, 17/11/2026)

| Profil | v17 | v18 | v20 | **v21** |
|---|---|---|---|---|
| Léa, débutante | 6 | 7 | 7,5 | **7,5** |
| Javier, pilote | 5 | 6 | 6,5 | **6,5** |
| Tom, compétiteur | 5 | 6 | 7 | **7** |
| Camille, collectionneuse | 5,5 | 5,5 | 6,5 | **7** |
| Moyenne | 5,4 | 6,1 | 6,9 | **7,0** |

Restes pour atteindre 8 (v21) :
- **Bug v21** : « Brevet requis : brevet de pilote (leçon 10) » écrit pour les 7 compétitions (MissionsMenu.cs l.413 et 571) alors que 3 demandent un autre brevet (leçon 8 ou 12).
- Compétitions : bouton Départ et niveau des IA sous le pli de la fiche ; prix sans le niveau.
- Boutique : barre de défilement toujours visible (jusque sur « Fermer »), vignettes de vêtements/sellettes/accessoires toutes identiques, « Accessoires »/« Dessous » collés, fiche secours à 150 % (police, « Revente » coupée), « ≈ N vol(s) en moyenne · M au mieux » peu clair.
- HUD et carte à 150 % : « PLANEO SU… », « VELOC. SUE… », « échell… » coupés ; étiquettes de la carte serrées (PNJ près de l'école, « Décollage des Alpages » au bord) ; « G max » peu contrasté.
- Textes : « click » en manette (carte, GPS), « none » pour la dernière sauvegarde, « record du vol » non défini, « Pente-école » non traduite, aide ES « peso », raison Au sol répétée, invite qui répète le refus de décollage, « Continuer » grisé fantôme au titre sans progression, jargon (dérive, remballer, finesse).
- Captures à refaire en jeu : approche en vol, refus de décollage, sauvegarde avec fichier réel, sac FR, HUD et boutique EN.
- **Javier** : plafonné par la physique (virage 50 % à 12 s au lieu de 7-10 s, spirale qui part en sur-inclinaison, § 15.21) : chantier physique dédié nécessaire pour dépasser ~7.

### v22 (17/11/2026)
| Profil | v21 | **v22** |
|---|---|---|
| Léa | 7,5 | **8,0** |
| Javier | 6,5 | **7,0** |
| Tom | 7 | **7,5** |
| Camille | 7 | **7,5** |
| Moyenne | 7,0 | **7,5** |

Restes : physique de vol (spirale, virage 50 % en 12 s, posé, dispersion des IA en précision) ; HUD ES « PLANEO AIRE / VIENTO » serré ; mini-carte sans touche manette ; météo identique à chaque relance de compétition (à expliquer ou varier) ; « Origine » → « Coloris d'origine » ; « Revente » hors vue à 150 % (fiche secours) ; ES « 1 colores » ; différence homme/femme peu visible ; jargon FR (sellette, direction indicative, Qualification SIV). Corrigé depuis : « Dernière sauvegarde » mise à jour après une sauvegarde manuelle.

### v24 (17/11/2026)

Évaluation sur captures v24 (menu, défis, boutique, sac, HUD, vélo, leçons), textes `strings.csv` et CHANGELOG v23-v24. Pas de partie jouée ; manette non vérifiée sur les nouveautés. Les captures viennent de plusieurs sauvegardes (pilote « Pilote » ou « Maximilienne-Ka », 40, 122 ou 150 pièces) : comparaisons prudentes.

Gains constatés : proposition de leçon suivante en réussite comme en échec (`SCH_RES_*`, FR/ES) ; « Recommencer » qui archive sans effacer (titre, dialogue ES vérifié) ; focus doré identique partout (v23) ; défis, sac, boutique et compétitions lisibles à 150 % ; compteur « Collection : N / 353 » ; sellettes aux formes distinctes et visibles en vol ; vélo : « K : faire venir ton vélo », Maj à 26 km/h.

| Profil | v22 | **v24** |
|---|---|---|
| Léa | 8,0 | **8,5** |
| Javier | 7,0 | **7,0** |
| Tom | 7,5 | **8,0** |
| Camille | 7,5 | **8,0** |
| Moyenne | 7,5 | **7,9** |

Justifications : Léa gagne sur ses deux blocages de v18 (apprendre quoi faire ensuite, recommencer) ; Tom sur le focus manette et les défis lisibles ; Camille sur le compteur et les sellettes, mais « Origine » et les coloris sans nom traînent depuis v17. Javier reste à 7 : rien en v23-v24 ne touche la physique (spirale, virage 50 % en 12 s) ni le vario, la check-list ou la sécurité.

Restes, par priorité :
1. **Physique (Javier : 7 → 8).** Spirale qui part en sur-inclinaison, virage 50 % en 12 s (cible 7-10 s), posé dur. Sans ce chantier, Javier ne dépasse pas 7 ; le reste ne suffit pas.
2. **Textes faux (Léa, Camille, Javier).**
   - `SHOP_BOUGHT` (`strings.csv` l. 363) : « Veste de vol imperméable (Bleu) acheté. Équipe-le… » (`v24_boutique_apres_achat_fr_100`). Accord fautif (veste féminine) : formule neutre, par exemple « Achat validé : %s. Tu peux l'équiper quand tu veux. »
   - Conseil de sac contradictoire (`v24_sac_fr_150_1280x720`, `v24_sac_en_150_1600x900`) : « aucune ne convient — essaie la Niko École 2 à la boutique » alors que la Niko École 2 est équipée. Cause : `WindAdvice.ShopWingFor` (`Sim/Items/WindAdvice.cs` l. 197) ne regarde pas les voiles possédées. Exclure la voile déjà possédée, ou écrire « ta voile actuelle ne convient pas à ce vent ».
   - `CP_LIST_LINE` (`brevet %s`) : « brevet Brevet initial » dans la liste de Hélène (`v24_defis_pnj_organisateur_liste_fr_100`) ; « Qualification SIV » reste du jargon.
3. **Lisibilité 150 % (Tom, Léa).** Bouton « Commencer » d'une mission sous le pli, à moitié visible (`v24_defis_missions_fiche_fr_150`) : fixer le bouton au pied de la fiche comme sur l'école et les compétitions. « Niveau des IA » en 11 px (`v24_defis_competition_fr_150`, connu). Onglet « Voile » plus petit que ses voisins (`v24_menu_equipement_fr_1280_150`).
4. **Placeholder et « Origine » (Camille, Léa).** « Reprendre où tu étais (pas encore de position) » (`RESUME_NONE`, l. 1215) s'affiche à chaque ouverture de « Aller à… » (`v24_menu_aller_fr_1600_100`) : le masquer tant que la position n'est pas sauvée. « Origine » reste dans les fiches et l'Équipement (`SHOP_WCOL_ORIGINE`, l. 430) : « Coloris d'origine ». Pastilles de coloris toujours sans nom (`v24_boutique_apres_achat_fr_100`).
5. **Navette et HUD (Léa, Javier).** Liste de la navette : « 643 m · 904 m » sans libellé (altitude ? distance ?) puis « 1.9 km » : unités et colonnes à expliciter (`v24_defis_navette_saint_aile_fr_100`). HUD ES : « PLANEO AIRE / VIENTO » toujours serré (`v24_hud_vol_complete_es_150_1600x900`). Aide du HUD à 150 % sur deux lignes avec « oreilles » seul (`v24_hud_vol_complete_fr_150_1280x720`).

Pour atteindre 8 par profil : Javier, point 1 ; Tom, points 3 et une vérification manette des leçons et du menu ; Camille, points 2 et 4 ; Léa, points 2 et 4 (texte) et « Prochaine leçon : … (ton siège) (…) » à aérer.

Captures à refaire : résultats de leçon et de mission à 150 % ; sellette au sol et en 1re personne ; « avant apparition » du vélo (le pilote y est déjà monté, la capture ne montre pas l'état avant) ; vélo posé en pente (`v24_velo_pose_loin_invite_faire_venir`, inclinaison à vérifier, la doc dit « debout ») ; passage manette.
