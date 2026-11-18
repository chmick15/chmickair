# Analyses v19 — accessibilité, logique, déplacements, fonctionnalités, cohérence, affichage, présentation, ressources (17/11/2026)

Huit analyses en lecture seule (code, textes, captures), regroupées en quatre volets. Points marqués ✔ = revérifiés dans le code par le coordinateur.

## Notes
| Thème | Note |
|---|---|
| Accessibilité | 3/10 |
| Affichage correct des éléments | 5/10 |
| Compréhension et logique | 5/10 |
| Cohérence des éléments | 6/10 |
| Déplacements | 6/10 |
| Écran de présentation | 4/10 (chargement seul : 7/10) |
| Gestion des ressources graphiques | 5/10 |

## Bloquants (à corriger avant tout partage)
1. ✔ **Verrou de navette** : « Aller à… », la carte ou « Reprendre où tu étais » pendant un trajet en navette laissent `_shuttling` vrai : plus de marche ni de E jusqu'au redémarrage (HikeFlyGame.cs:265, ValleyBootstrap.cs:830-854). Même famille : Entrée au téléphérique ramène au quai de départ (CableCar.cs:426) ; « Aller à… » en cabine.
2. **Secours laissé posé** : on peut plier et repartir à pied sans remballer le secours ; il est ensuite indisponible sans explication (Paraglider.cs:996, ValleyBootstrap.cs ~772).
3. **Bouton A (manette) à trois rôles** : courir, valider, et « arriver tout de suite » pendant un trajet — taper A pour accélérer téléporte à destination (PlayInput.cs:118-128).
4. **Fiche voile de la boutique** : titre coupé et « Fermer » hors du cadre (ShopWindow.cs:73).
5. **Essais de compétition** : arrêter après le départ rend l'essai (contournement : relancer jusqu'à une météo favorable) ; fermer le jeu le consomme (CompetitionController.cs:128-136).
6. **Fuites mémoire** : chaque construction de voile (IA, boutique) crée une texture 2048×1024 et un matériau jamais libérés (WingMeshBuilder.cs:278-665) ; maillages jamais détruits (LineRig, RescueCanopyView, KinematicWing).

Écarté après vérification : « le mode accessible ne bride pas les freins » — faux, FlightControls.cs:56 limite les freins ; le libellé reste toutefois à clarifier (il ne concerne pas le handicap).

## Accessibilité (3/10)
- Texte trop petit à 1280×720 (corps ≈ 12 px réels, indications ≈ 9-10 px) ; **aucun réglage de taille de texte**.
- Contraste insuffisant des messages HUD sur l'herbe ou le ciel (2,1 à 3,4:1 ; cible 4,5:1), indicateur « Sauvegardé » ≈ 2,1:1.
- Informations portées par la couleur seule (carte, check-list, approche) ; pas de mode daltonien.
- Sons d'alerte (vario, alarme de chute) sans équivalent visuel ; pas de remappage des touches ; actions « maintenir » sans option « bascule » (secours, pliage, Maj, Select).
- Fish-eye à 50 % et bloom fixes par défaut, pas de « réduire les effets » ; interligne serré (dyslexie).
- Bien : volumes séparés, 3 interfaces, sensibilité, manette, focus clavier visible, 3 langues.

## Affichage (5/10) — un écran sur trois a un défaut
- Bandeau d'étapes qui coupe la check-list pré-vol (MissionHud.cs:61) ; vignettes grises dans les listes de la boutique ; « Bulletin météo (Select + →) » déborde ; « Sensibilité du regard » sur sa valeur ; « +0,0 » sur « m/s » au vario ; onglets Marche/Accessoires collés ; « hors sentier » coupé ; pluriels absents (« 1 articles », « +3 pièce ») ; quelques captures v19 antérieures au dernier code (à refaire).

## Compréhension, logique, cohérence (5 et 6/10)
- Bien : 1 195 textes FR/EN/ES complets ; prix, poids et caractéristiques des 10 voiles identiques entre code, docs et textes ; noms des PNJ et boutiques cohérents.
- À corriger : « l'onglet Missions » cité alors que l'onglet s'appelle « Défis » ; gains en vol libre non expliqués (distance, ascendance, plafond de 20) ; définition SIV contradictoire avec le vol libre ouvert ; guidage « Aller à… » quand on presse E loin d'un décollage jamais affiché ; quitter en vol sans prévenir de la perte du vol ; vitesse en km/h mais vent selon le réglage ; touches clavier non traduites pour la manette (Tab, Espace, Maj, Entrée, Échap) ; « R = secours » absent de l'onglet Pilotage ; erreurs de texte (ES « La de inicio », « / 2.5 », vouvoiement au téléphérique, « cierre » vs « plegada », Marron = Brun) ; clés mortes.

## Déplacements (6/10)
- Bien : marche réaliste (Tobler), glissement le long des pentes, collisions, fatigue.
- À corriger (outre le bloquant 1) : vitesse affichée de la navette ≠ vitesse simulée (×4,3) ; compteurs figés en véhicule ; champ de vision de marche modifié après une 1re personne en vol ; regard au stick dépendant des IPS ; caméra 3e personne qui peut coller la tête ; suivi d'itinéraire qui ignore le blocage des falaises sur le premier tronçon ; « Reprendre » (fermer le menu) vs « Reprendre où tu étais » (se téléporter).
- Temps estimés : Saint-Aile → Soaring 30 min à pied ; → Alpages 1 h 34 ; → Cumulus 4 h 20 (téléphérique 12 min). « Aller à… » : 0 s.

## Écran de présentation (4/10)
- Écran de chargement sobre et lisible (7/10), mais barre à 100 % avant la construction de la scène et astuces trop longues pour 3 s.
- **Pas d'écran titre** (le jeu démarre dans la vallée, menu ouvert), pas de logo, pas de musique, pas de version affichée, pas de crédits.
- Structure proposée : scène « Titre » avant le chargement, vallée en survol lent ; logo « Ch'Mickair » et « Hike & Fly · simulateur de parapente » ; boutons **Continuer** (lieu et pièces), **Nouvelle partie**, **Réglages**, **Crédits**, **Quitter** ; langue FR/EN/ES ; version en bas ; musique de titre procédurale ; fondu vers la vallée avec menu fermé.

## Fonctionnalités à apporter (classées)
| Fonction | Valeur | Effort | Avis |
|---|---|---|---|
| Journal de vol (durée, distance, D+, alt. max, par site) | haute | S-M | faire |
| Export IGC du vol | haute (pilotes) | S | faire |
| Mode photo | moyenne-haute | S | faire |
| Rapaces dans les ascendances | haute | M | faire |
| Cross déclaré (triangle, aller-retour) | haute | M | faire |
| Succès / badges, classements solo locaux | moyenne | S | faire |
| Instruments configurables, vibrations manette, effets G | moyenne-haute | S-M | faire |
| Défi quotidien, fantôme du meilleur vol | moyenne | S-M | plus tard |
| Multijoueur 2-4 (cahier jalon 7) | haute | L | prototype plus tard |
| Usure du matériel, carrière/sponsors, jour/nuit, météo réelle, classements mondiaux | moyenne | M-L | plus tard |
| Version navigateur | — | M-L | non (choix client : téléchargement) |

## Ressources graphiques (5/10)
- Poids : build Mac 563 Mo (archive ≈ 456 Mo) dont **≈ 470 Mo de terrain** (25 tuiles 1025² + splatmaps 1024² RGBA32) ; relief brut 59 Mo en float32 (copié deux fois en mémoire au chargement).
- Rendu : ombres à 1 500 m sur 4 cascades (le relief est dessiné 4 fois), **double anticrénelage** (MSAA ×4 + SMAA), copie opaque inutile, ciel volumétrique figé en qualité haute ; forêt reconstruite deux fois par image pendant un aperçu 3D (caméra d'aperçu non typée « Preview ») ; 343 balises en appels de tirage séparés ; rochers de détail à 2 500 triangles sans LOD ; 6 couches de terrain (au-delà de 4 : passe supplémentaire).
- Mémoire : fuites des voiles et maillages (bloquant 6), vignettes libérées sans Destroy.
- Bien : textures 2K compressées avec mips, LOD et instancing de la forêt, bench 3,6-6,2 ms par image (M1 Pro), chargement ≈ 3 s.
- Recommandé : corriger les fuites ; caméra d'aperçu en Preview (1 ligne) ; ombres 600-800 m / 3 cascades ; un seul anticrénelage ; relief en 16 bits ; **vrais préréglages graphiques** (ombres, AA, distance de forêt, nuages, résolution, VSync, limite d'IPS) ; test sur Mac Intel et PC modeste.

## Ordre recommandé
1. Bloquants 1 à 6.
2. Écran titre + version + crédits.
3. Accessibilité de base (taille du texte, contraste HUD, réduire les effets, daltonisme) et défauts d'affichage.
4. Ressources (préréglages, ombres, AA, relief 16 bits).
5. Fonctionnalités : journal de vol + IGC, mode photo, rapaces, cross déclaré.
