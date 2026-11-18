# Tests utilisateurs simulés — v17 (17/11/2026)

Quatre profils de joueurs simulés ont évalué le jeu à partir des vrais écrans (captures v15 à v17), des textes affichés (FR, EN, ES) et des règles du code. Ils n'ont pas joué en temps réel : les ressentis de pilotage sont déduits des mesures documentées.

| Profil | Langue | Note générale | Points forts | Principales déceptions |
|---|---|---|---|---|
| **Léa**, débutante, jamais volé | FR | **6/10** | Julien et ses propositions, leçons pas à pas avec la touche à presser, panneau d'approche, conseils après un posé raté | Ne sait pas par où commencer (menu ouvert sur la Météo), jargon (sellette, oreilles, temporise, PTV, AGL), messages qui se chevauchent, 0 pièce et navette payante, consigne « face au vent » non expliquée, HUD complet trop chargé |
| **Javier**, pilote réel EN-B | ES | **5/10** | Décollage et ses messages, bulletin et fœhn, alerte PTV, polaire Bios crédible, virage 30 %, bips de vario | Spirale et fermetures irréalistes, posé encore dur, deux varios qui affichent des valeurs différentes, « FINESSE » ambiguë, vario payant, pas de parachute de secours ni de vrai pré-vol, matériel sans effet, IA trop régulières en précision |
| **Tom**, joueur de défis | EN | **5/10** | Guidage vers la balise (distance, altitude requise), conseils d'échec, fiches de mission claires | Aucune pièce pendant l'école (mais son de pièce joué), condition « 3 vols » invisible, inscription à refaire à chaque tentative, niveau des IA sans effet sur la récompense, météo et IA identiques à chaque essai, manette incomplète (carte, GPS, sac, avance rapide) |
| **Camille**, collectionneuse | FR | **5,5/10** | Gammes → modèles lisibles, « Essayer » sans acheter, seulement les coloris possédés dans Équipement, petits achats rapides | Menu Équipement : l'aperçu montre la sélection mais les stats montrent ce qui est porté, sans repère ; matériel peu visible en vol, accessoires invisibles, voile jamais essayée sur le pilote ; pastilles de coloris sans nom ; 2ᵉ taille payante sans différence visible ; « Origine » identique pour tous les modèles ; bugs de texte du sac |

**Moyenne : 5,4/10.** Le socle plaît (école guidée, guidage, boutique, réalisme du décollage et du bulletin) ; les points qui font décrocher sont l'accueil, la lisibilité, les récompenses, la cohérence aperçu/équipement et le réalisme des incidents.

## Recommandations consolidées (par priorité)

### A. Accueil et clarté (les 4 profils)
1. **Premier lancement guidé** : le menu s'ouvre sur un bouton « Aller voir Julien » (ou « Aller à… > École ») ; premier trajet en navette offert ; message d'accueil sous le HUD, 20 s.
2. **Une seule file de messages** : plus de chevauchement (accueil, crash, approche, barre de touches) ; pas de « Crash » qui reste affiché en vol.
3. **Parler simple** : glossaire au survol ou mots simples (sellette → « siège », oreilles, temporiser, SIV, PTV, AGL…) ; un seul mot pour brevet.
4. **Interface adaptée à l'école** : interface « réduite » pendant les leçons 1-6.
5. **Carte lisible** : étiquettes de PNJ qui ne se chevauchent pas, un seul « vol libre » par lieu, un seul nom pour la boutique (Boutique Vol Libre / Mickair Shop / Lucie).

### B. Récompenses et progression (Tom, Léa, Camille)
6. **Payer dès l'école** : 2-3 pièces par leçon, bonus à chaque brevet ; son de pièce seulement s'il y a une pièce.
7. **Objectifs visibles** : « Brevet : 3 vols (2/3) » au lieu de « Réussis d'abord la précédente » ; « il te manque N pièces pour la Piej Cross » ; « ≈ N vols » sous les prix.
8. **Compétitions** : inscription valable plusieurs tentatives ; récompense et record par niveau d'IA ; météo/graine variable d'un essai à l'autre ; dispersion des IA réaliste (débutants à ±25 m visibles).
9. **Manette complète** : carte, GPS, bulletin, sac, avance rapide, fermetures ; glyphes manette dans les aides.

### C. Équipement et personnalisation (Camille)
10. **Menu Équipement cohérent** : nom, description et stats suivent la ligne sélectionnée, ligne sélectionnée marquée, « Équipé » distinct.
11. **Voir son pilote** : vue « tenue » rapprochée, voile essayée sur le pilote à la boutique, accessoires visibles (lunettes, vario, GPS) ou mention « non visible ».
12. **Coloris et tailles** : nom et « possédé » sur chaque pastille ; « Origine » propre à chaque modèle ; 2ᵉ taille expliquée ou moins chère.
13. **Textes à corriger** : « Marche : …, , », « Aucun » répété, « Aucune de tes voiles ne convient » avec la voile de départ, « vario pas encore branché » (il l'est).

### D. Réalisme pour les pilotes (Javier)
14. **Instruments** : une seule valeur de vario partout ; « FINESSE AIR » / « FINESSE SOL » ; vario de base gratuit (le vario de poignet = mieux) ; vent dans une seule unité.
15. **Sécurité** : parachute de secours (achat + lancer), pré-vol en vraie checklist (sellette, mousquetons, casque, freins, secours, bulletin), un peu de théorie avant le brevet.
16. **Matériel avec effet** : casque/airbag qui réduisent la gravité d'un crash, veste utile par mauvais temps (ou retirer ces promesses).
17. **Incidents et spirale** : chantier physique en cours (§ 15.19-15.21 : sur-inclinaison, Clr à sourcer) ; puis leçons « spirale » et « contre-braquage ».
18. **Distance libre** : déclarer un triangle ou un aller-retour, ou la renommer « ligne droite ».

## Ordre conseillé
A (accueil, clarté) → B (récompenses, objectifs) → C (équipement) → D14-D16 (instruments, sécurité, matériel) → D17 (physique, chantier long).
