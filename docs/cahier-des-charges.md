# Ch'Mickair — Cahier des charges complet & Guide de développement autonome

> **Décision client 15/11/2026 : une seule région.** La Vallée du Mickair est la seule région du jeu. Tous les lieux (décollages, atterrissages, personnages, maisons, gares du téléphérique, arrêts de navette) sont sur la même carte, accessibles à pied, en navette et en téléphérique : pas de chargement, pas de changement de région. La 2e région « Falaises du Mickair » est abandonnée (ADR-031). Décisions associées : marche sans vide (pente et chute limitées, ADR-032), carte avec position du pilote, personnages et lieux nommés, gares à plat.

> **Décision client 14/11/2026 : BASE jump retiré, jeu 100 % parapente.** Le saut BASE (sorties, chute libre, ouverture, discipline K, conséquences de crash) est retiré du jeu ; la 2e région « Falaises du Mickair » est abandonnée depuis la décision du 15/11/2026 (ADR-031) : voir l'entête suivant. Les passages « BASE » ci-dessous sont mis à jour ; l'historique est dans `CHANGELOG.md` et les ADR-030/031.

> **Avenant n°1 — 2026-11-12 (décision du client, ADR-027).** Le moteur passe de Godot à **Unity 6 (6000.5.8f1, pipeline URP)**. Priorité : **réalisme visuel maximal** (référence : Ridge & Thermal), **physique impeccable, documentée et vérifiée**, **vue première personne en parapente exceptionnelle**. Plateformes : **Mac/PC d'abord**, version **navigateur (Unity Web) ensuite**, allégée. Assets : **tous gratuits** (CC0, Poly Haven, ambientCG, Asset Store Unity gratuit…), listés avec leur licence dans `docs/CREDITS.md` ; budget toujours 0 €. Nouvelles exigences : **ranger son parapente** ; **collisions partout** (impossible de traverser un objet, à pied comme en vol). Le projet Godot (`game/`) reste comme référence jusqu'à la fin de la migration. Les mentions « Godot » ci-dessous sont remplacées par Unity.


> Copie de référence du document fourni par le client (12/11/2026). **Ce document fait foi.** S'il évolue, modifier ce fichier et noter la modification dans `CHANGELOG.md`.

---

## PARTIE A — LE PROJET

### A.1 En une phrase
Créer **Ch'Mickair**, un simulateur de vol libre orienté **Hike & Fly** : le joueur explore un monde ouvert à pied, gravit les sommets, trouve des objets, puis décolle en **parapente**. Le jeu est **gratuit, jouable dans le navigateur**, en **solo et en ligne (2-4 joueurs)**, avec une **physique et une météo ultra-réalistes** comme priorité absolue.

### A.2 Positionnement
| Axe | Choix |
|---|---|
| Genre | Simulation hardcore ultra-réaliste |
| Style visuel | Réaliste stylisé (lisible, beau, performant) |
| Priorité absolue | Physique et aérologie crédibles |
| Modèle économique | 100% gratuit en v1, monétisation à décider après |
| Open source | Code privé en v1, ouverture possible plus tard |
| Budget | 0 € (aucun coût serveur, aucune licence payante, aucun asset payant) |

### A.3 Environnement de développement imposé
- **Moteur : Godot 4.7.2** — `Godot Engine v4.7.2.stable.official.ed1daf0bf`, Metal 3.1, Forward+, Apple M1 Pro
- **Export Web (navigateur) obligatoire** — desktop d'abord (Chrome, Safari, Firefox), mobile ensuite (iPhone Safari, Android)
- **Uniquement des outils gratuits** pour développer, héberger et jouer
- Machine de développement et de test : **MacBook M1 Pro**
- Code versionné avec **Git** dès le début

### A.4 Références qualitatives
- **Condor** — le sérieux de la simulation de vol à voile (aérologie, compétition)
- **Ridge & Thermal** — le réalisme du parapente et des thermiques
- **Riders Republic / Steep** — l'accessibilité, le fun et le multijoueur

### A.5 Public cible
- Pilotes réels de parapente voulant s'entraîner et voler par mauvaise météo
- Simulateurs hardcore (public exigeant sur la physique)
- Joueurs curieux, grâce au mode accessible et au mode école

### A.6 Disciplines
| Discipline | Priorité |
|---|---|
| **Parapente** (dont Hike & Fly) | v1 — cœur du jeu (seule discipline) |
| Wingsuit, tracking, speedriding | Après la v1 (architecture prévue dès le début) |

Décision client du 14/11/2026 : **le BASE jump est retiré** ; le jeu est 100 % parapente.

---

## PARTIE B — CAHIER DES CHARGES DÉTAILLÉ

### B.1 Le monde ouvert
- **Plusieurs régions et environnements** (liste indicative, non exhaustive) :
  - **Montagne** (sites réels et fictifs : Annecy, Pico del Sol, La Colina del Cuervo, vallées fictives)
  - **Bord de mer** (Xagó et La Providencia à Gijón, Asturies + falaises fictives)
  - **Zone industrielle** (grues, cheminées, antennes — décor et obstacles solides)
  - **Ville** (toits, gratte-ciels — décor et obstacles solides)
- Sites **réels et fictifs** mélangés
- Échelle : grandes régions volables en cross (vallée/région complète) — **taille exacte définie par Claude** : réaliste, fluide en navigateur, futur portage mobile, **sans bug**, assez de contenu
- Optimisation stricte : streaming de terrain, LOD, occlusion
- Décor simple mais **lisible de l'air** (relief, forêts, lacs, villes, champs, lignes de pente)
- **Deux façons de jouer** : explorer le monde ouvert OU choisir directement un lieu (menu de sélection de sites)
- Jour/nuit et saisons : **non prioritaires en v1** (architecture prévue)

### B.2 Hike & Fly — la rando
- **Déplacement libre partout** + **sentiers balisés** (waypoints type traces GPX)
- **Fatigue optionnelle** selon le mode (pente, poids du sac, météo)
- **Vitesse de marche réglable** (réaliste 4-5 km/h ou accélérée)
- **Téléphérique à débloquer**
- Décollages **marqués sur la carte** + **secrets à découvrir**
- Accès : depuis les sommets atteints en rando, ou sélection directe dans le menu

### B.3 Inventaire et objets
- Trois types : **utilitaires** (vario, gourde, cordelette, batterie… — réapparaissent), **de collection** (uniques), **pièces** (débloquer du contenu)
- Usages : **améliorer le matos**, **débloquer zones/décollages/téléphériques**, **quêtes et échanges avec PNJ**
- Capacité **réglable selon le mode** (illimité OU sac à capacité/poids limités)

### B.4 Modes de jeu
**Solo** : vol libre ; **mode école** (gonflage, décollage, commandes, thermiques, atterrissage, puis SIV) ; **missions** (distances, balises, précision) ; **compétitions contre IA** (cross-country, précision, swooping, race to goal) ; **petite carrière** (progression, sponsors légers).

**Multijoueur (2-4 joueurs)** : vol libre ensemble ; défis parapente. Hébergement **gratuit**, le plus fiable possible, choisi par Claude (P2P WebRTC, relais public type PeerJS, free tier, serveur auto-hébergeable léger). Sessions **sans compte** (lien à partager). Synchronisation : état des joueurs + **aérologie partagée**. Après la v1 : ghosts, co-op, plus de joueurs.

**Modes de pilotage** : **réaliste**, **accessible**, **réglages fins d'assistance**.

### B.5 Progression
- **Mixte** : tout accessible + **défis optionnels** débloquant des compétences (type licences : décollage, cross, SIV…)
- Déblocages par compétences, objets/pièces, régions explorées
- **Économie virtuelle optionnelle** (pièces, achat de matériel, sponsors)
- v1 : classements solo ; leaderboards mondiaux après la v1

### B.6 Physique — priorité absolue
- **Ultra-réaliste**, meilleur compromis navigateur, documenté
- **Pas fixe, indépendant du framerate** ; **déterminisme** selon complexité
- Crédible pour un pilote réel

**Parapente** : polaire, incidence, taux de chute, vitesses, charge alaire ; décrochage, autorotation, fermetures frontales/asymétriques, vrilles, cravates, resserre, **procédures de récupération réelles** ; incidents **désactivables** ; déformation visuelle cohérente ; charge alaire, trim, accélérateur, sellette.

### B.7 Météo — ultra-réaliste, simulée en premier
- **Thermiques dynamiques** (formation, dérive, cycle de vie, bulles et colonnes)
- **Nuages** (cumulus liés aux thermiques, base, plafond)
- **Vent** : gradient, brises de pente et de vallée, **Venturi**, cisaillements, **Fœhn**
- **Rafales** et turbulences sous le vent et près du relief
- **Préréglages** (matinée bleue, ciel de traîne…) **+ évolution dynamique** pendant le vol
- Visible : nuages, fanions, fumées, ombres, végétation animée ; **bulletin de prévisions** en jeu
- Météo réelle importée : après la v1

### B.8 Équipement
- Tout simulé : voiles, sellettes, vario, GPS, casques, sacs
- **Marques fictives aux caractéristiques réalistes**
- **Première voile : Windastur Bio** (équivalent Windtech Bios M) — voile signature
- **10 à 15 voiles** (EN-A à EN-D, DCL, compétition)
- Mode **statique** (simple) / mode **simulation** (couleurs, trimmers, cales, charge alaire, **usure** avec impact en vol)

### B.9 Technique
| Sujet | Décision |
|---|---|
| Moteur | Godot 4.7.2 |
| Plateformes | Desktop navigateur d'abord ; mobile ensuite |
| Performance | Cible définie par Claude pour M1 Pro, qualité adaptative, réglages complets |
| Sauvegarde | localStorage + export/import de fichier |
| Terrain | Au choix de Claude (SRTM/réel + procédural), documenté |
| Assets | Les plus légers et gratuits (CC0, procédural) |
| Contrôles | Clavier/souris + manette ; tactile + gyroscope sur mobile ; vues 1re pers., 3e pers., chase, spectateur |
| Immersion | Vibrations + effets visuels (G, vertige) |
| Audio | Ultra-réaliste, spatialisé, **bips de vario réalistes** |
| Instruments | Configurables (vario, alti, GPS, vitesse, cap), dispositions style XCTrack/FlySkyHy |
| Interface | Immersion / informations, configurable |
| Langues | Interface FR + EN + ES ; documentation FR + ES |
| Multi | 2-4 joueurs, gratuit, sans compte |
| VR | Non en v1 |

### B.10 Après la v1 (architecture à prévoir)
IGC + ghost ; replay multi-caméras + télémétrie ; éditeur communautaire ; leaderboards mondiaux, export XContest ; météo réelle ; wingsuit/tracking/speedriding ; mobile natif, open source, monétisation.

---

## PARTIE C — MÉTHODE DE TRAVAIL & AUTONOMIE

### C.1 Travailler en autonomie
1. Développer une étape complète sans demander d'autorisation
2. Tester soi-même (lancer, vérifier, corriger avant de montrer)
3. Mettre à jour la documentation
4. Montrer le résultat (fait, comment lancer, changements)
5. Proposer 2 à 5 tests simples au client
6. Attendre la validation → corriger → doc à jour → étape suivante

Règles : ne jamais bloquer sur une décision mineure (choisir, documenter, signaler) ; ne demander que les décisions qui changent visiblement le jeu ; contourner les blocages techniques et documenter ; après correction, **mettre la doc à jour**.

### C.2 Documentation façon cours
Chaque étape documentée par un **sous-agent dédié** ; tutoriel complet pour reproduire le jeu de zéro ; trois blocs : **Explication pédagogique / Pratique / Exercice** ; **FR + ES** ; corrections reportées ; couvre installation, lancement, export Web, déploiement.

### C.3 Modèles
| Rôle | Modèle |
|---|---|
| Session principale | Claude Opus 5.5 |
| Corrections, petites tâches | Claude Sonnet 5.5 |
| Sous-agents de documentation | Claude Haiku 5.5 |
| Problèmes très difficiles | Claude Fable 5.2 si disponible |

### C.4 Contraintes transverses
Budget 0 € ; Git dès le début ; builds testés régulièrement dans Chrome, Safari (Mac) et iPhone Safari ; **chaque jalon se termine par une version jouable dans le navigateur**.

---

## PARTIE D — JALONS
| Jalon | Contenu | Validation client |
|---|---|---|
| **0 — Fondations** | Structure Git + `docs/`, choix justifiés, Godot configuré, 1re scène dans le navigateur | Le jeu se lance dans Chrome/Safari |
| **1 — Monde & rando** | 1re région montagne, terrain, sentiers, marche libre + sentiers, fatigue optionnelle, décollages, menu de sites | Marcher d'un point A à un point B |
| **2 — Physique parapente** | Modèle de vol (polaire, incidence, charge alaire), décollage, vol, atterrissage, incidents désactivables, vario sonore, toutes les caméras | Voler 10 min, ressentir la voile |
| **3 — Aérologie & météo** | Thermiques, vent (gradient, brises, Venturi, Fœhn), rafales, nuages, préréglages + évolution, bulletin, modes réaliste/accessible | Voler dans des thermiques réalistes |
| **4 — Hike & Fly complet** | Rando → décollage → vol → atterrissage → inventaire → objets → déblocages → téléphérique | Faire un Hike & Fly complet |
| **5 — Boutique, équipements et voiles variées** | Boutique avec vendeurs, voiles de niveaux différents dont mini-voiles et parakites, vestes, casques et gants de couleurs, argent à trouver, repère GPS | Acheter et voler avec une autre voile |
| **6 — Contenu solo** | Missions, école, compétitions IA, petite carrière, 10-15 voiles dont Windastur Bio, matos statique/simulation | Parcours école + 1 compétition |
| **7 — Multijoueur** | 2-4 joueurs, solution gratuite, vol libre + défis, sans compte, aérologie partagée | Session en ligne avec un ami |
| **8 — Polish & sauvegarde** | Sauvegarde, audio spatialisé, UI multi-modes, instruments configurables, FR/EN/ES, optimisation | Jeu complet et fluide |
| **9 — Mobile (bonus)** | iPhone Safari, tactile + gyroscope, vibrations | Jouer sur iPhone |

---

## PARTIE E — SUCCÈS & HORS PÉRIMÈTRE
**Succès v1** : physique crédible validée par un pilote réel ; multijoueur gratuit fonctionnel ; beau et fluide (Mac puis iPhone) ; **le tout simultanément**.

**Hors périmètre v1** : VR, jour/nuit et saisons, éditeur de niveaux, leaderboards mondiaux, météo temps réel, IGC/ghost/replay, wingsuit/tracking/speedriding, carrière complète, open source, monétisation.

**Priorités absolues** : physique et météo ultra-réalistes → jouable navigateur sans bug → contenu suffisant → le tout **gratuit**.
