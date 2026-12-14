# Jalon 10 (semaine 1) — Voiles, messages, bilan de vol et secours

> **Objectif du jalon.** La semaine 1 corrige ce qui gênait le plus en vol. Chaque voile a son propre plafond de frein : sans Maj, on ne décroche plus par accident, et Maj reste le geste volontaire. Les parakites Nanard n'ont plus d'oreilles fatales, et la boutique explique quelle taille choisir selon le poids. Les messages à l'écran ont une zone par rôle, et la sécurité passe toujours en premier. Le vol libre rapporte enfin des pièces, grâce à un bilan après le posé. Le secours est refait, le pilote gère les chutes couché et l'amerrissage, et quatre corrections (carte, musique, défi Vol Rasant) closent la semaine.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : ce qui change pour le joueur ou le pilote, et pourquoi.
> - 🛠️ **Pratique** : où le voir en jeu, et les touches au clavier.
> - ✏️ **Exercice** : un petit essai à faire en jeu, avec le résultat attendu.
>
> Les chiffres viennent de `docs/CHANGELOG.md` (entrées du 13 décembre 2026), du cahier de branchage des voiles, du guide des voiles, de la charte des messages, des récompenses de vol libre et des retours de vol du 10 décembre. Quand un point n'est pas tranché, c'est dit dans la partie *Limites connues*.
>
> Les touches sont données pour la disposition AZERTY, avec les libellés que le jeu affiche.

**Prérequis :** avoir suivi [jalon-09-v33-vallee-et-commandes.md](jalon-09-v33-vallee-et-commandes.md). Les tests se lancent avec `dotnet` depuis la racine du dépôt.

**Carte du dépôt (fichiers touchés par la semaine 1) :**

```
Chmickair/
├── docs/
│   ├── CHANGELOG.md                                  entrées du 13 décembre
│   ├── fr/cahier-branchage-voiles.md                 plafond de frein, oreilles, écran d'achat
│   ├── fr/guide-des-voiles.md                        § 9 : sortir d'un décrochage en parakite
│   ├── fr/ui-messages-charte.md                      zones et priorité des messages
│   ├── fr/recompenses-vol-libre.md                   bilan de vol, paliers, plafond
│   └── fr/retours-de-vol-2026-12-10.md               secours, états du pilote, lac, leçons
├── sim-tests/
│   ├── WingHandlingTests.cs, MessageChartTests.cs    voiles E1-E5, zones des messages
│   ├── FlightBilanTests.cs, RescueTests.cs           bilan de vol, secours
│   └── PilotStateTests.cs                            états du pilote
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Flight/                           WingStall, WingAdvice, RescueChute, Paraglider
    ├── Scripts/Sim/Hud/MessageZones.cs               zones et arbitrage des messages
    ├── Scripts/Sim/Items/FlightBilan.cs              accumulateurs et paliers
    └── Scripts/Game/                                 écran d'achat, bilan, carte, musique
```

---

## a. Voiles : plafond de frein, oreilles et écran d'achat

### 🧠 Explication

**Le problème.** Le frein du clavier allait jusqu'à 60 % de course pour toutes les voiles. Une Nanard Volta ne supporte que 41 cm de frein avant de décrocher : la touche suffisait donc à la faire décrocher sans que le pilote le veuille. Les oreilles posaient un problème voisin : sur les parakites, elles repliaient tant d'envergure que la voile décrochait complètement, avec une chute de 9 à 12 m/s.

**La règle.** Sans Maj, le frein clavier plafonne à **90 % du frein de décrochage de la voile portée**. Le décrochage n'arrive donc plus par erreur sur la voile que l'on a. Maj donne la course complète : le décrochage volontaire reste accessible. Le plafond suit la voile et sa taille, et s'applique aussi aux pilotes distants et aux IA.

**Un seul côté.** Tenir un seul frein décroche bien plus tôt que les deux ensemble sur 44 fiches sur 72. Un Piej Cross 5 en taille S décroche à 23 cm avec un seul frein, contre 64 cm avec les deux. Une touche seule a donc son propre plafond, plus bas.

**Les oreilles.** Sur les six Nanard et sur Pivot et Vortex 3, l'envergure repliée est réduite. Oreilles seules et oreilles avec accélérateur ne décrochent plus. La chute reste entre 2,2 et 3,5 m/s pour les parakites, et vaut environ 2,6 m/s pour les voiles standards, comme avant.

**L'écran d'achat.** La boutique indique la taille à choisir selon le **poids total volant (PTV)** :
- ✅ dans la plage de PTV ;
- ⚠️ en bord de plage (à 5 kg près) ;
- ❌ hors plage.

La fiche affiche la polaire mesurée de la taille choisie (trim, accéléré, finesse, chute minimale), le frein de décrochage en centimètres et en pourcentage, le plafond du clavier, trois lignes de caractère, l'effet de la taille par rapport à la taille M, et les avertissements durables. Un achat hors PTV reste possible, avec un avertissement fort : il faut appuyer deux fois.

**Ce qui n'est pas fait.** La suggestion par usage et le déblocage par palmarès ne sont pas encore branchés.

### 🛠️ Pratique

- **Freins** : Q et D (ou ← et →) pour les freins gauche et droit. Maintenir Q sans Maj s'arrête au plafond. Maj tenu avec Q donne la course complète.
- **Voir la fiche** : ouvrir la boutique, choisir une voile, puis la taille S, M ou L. Le statut PTV s'affiche à côté de chaque taille.
- **Achat hors PTV** : l'achat demande un second appui après l'avertissement fort.

### ✏️ Exercice

En vol libre, à plus de 150 m du sol, équipe une Nanard Volta (taille M) et maintiens Q **sans** Maj pendant 10 s.
- **Résultat attendu** : la voile ne décroche pas, et aucun message de décrochage n'apparaît. Le frein plafonne bien en dessous des 41 cm du décrochage.
- Recommence en maintenant Maj avec Q : la voile décroche, et le message de décrochage apparaît.

---

## b. Parakites Nanard : sortir d'un décrochage

### 🧠 Explication

Une Nanard a une course de frein courte, de 40 à 56 cm selon le modèle et la taille. Elle décroche tôt et vite. Une fois décrochée, elle s'enfonce à 3 à 5 m/s. Son profil épais la fait repartir dès que l'on relâche : elle pique du nez (abattée de 18 à 22°), reprend de la vitesse en moins d'une seconde, puis remonte au-dessus du pilote (ressource).

Avant la correction, les six parakites Nanard restaient en décrochage parachutal stable, à plus de 9 m/s, même après 30 s. La cause : la forte traînée de profil retenait la voile. Un léger basculement de la force décrochée vers l'avant (0,10 rad) lui permet désormais de se rattraper. Le rattrapage prend environ 1 s en taille M, et la voile vole normalement 15 s plus tard.

### 🛠️ Pratique

1. **Lâcher** : relâche Maj et les deux freins, franchement et ensemble. Ne les garde pas à moitié.
2. **Laisser piquer** : la voile part devant. Ne freine pas pendant l'abattée, sinon elle décroche une seconde fois.
3. **Amortir la ressource** : quand la voile remonte au-dessus de toi, freine à environ 30 % pendant une seconde, puis relâche.

Le détail, avec les chiffres, est dans `docs/fr/guide-des-voiles.md` § 9.

### ✏️ Exercice

Avec une Nanard Sprint en taille M, à plus de 150 m du sol, décroche-la (Maj et les deux freins), compte jusqu'à deux, puis lâche tout.
- **Résultat attendu** : le nez pique, la voile remonte et retrouve un vol normal en environ 1 s, sans second décrochage. Note aussi l'altitude perdue : elle doit rester faible.

---

## c. Messages à l'écran : une zone par rôle

### 🧠 Explication

**Le défaut.** En pliant la voile, quatre textes se disputaient le même coin : la progression, l'invite de la voile au sol, l'aide du haut et les pastilles. Résultat à l'écran : « Pliage de la Espace mainte », deux textes l'un sur l'autre et coupés. Preuve : `docs/fr/preuves/2026-12-09-ui-message-pliage-brut-centre.jpg`.

**La règle.** Chaque message a sa zone, et une seule zone par rôle :
- la **sécurité** (fermeture, décrochage, secours ouvert, oreilles, chute rapide) est en haut, et elle prime sur tout ;
- les **événements de vol** (posé, arbre, crash, leçon) ont leur zone en haut au centre ;
- la **progression** (étalage, pliage, remise) est seule en bas au centre ;
- le **ramassage** et le **conseil du moniteur** ont leur propre zone, et le conseil attend pendant une progression.

Aucun texte n'est tronqué : il n'y a plus de « … », et un message long agrandit son cadre au lieu de couper. Les textes restent dans les trois langues.

### 🛠️ Pratique

- **Plier** : au sol, maintiens Espace. Une seule ligne de progression apparaît en bas au centre. La touche « Espace maintenu : plus vite » est seule dans la rangée du bas, au-dessus des freins.
- **Aide du haut** : elle ne répète plus étalage et pliage.
- **Priorité** : une alerte de sécurité (fermeture, décrochage) remplace l'aide et le conseil, jamais l'inverse.

### ✏️ Exercice

Au sol, plie la voile en maintenant Espace.
- **Résultat attendu** : une seule progression en bas au centre, aucune aide en haut, et aucun texte superposé.
- Quand la progression s'arrête, aucun autre texte ne reste en haut ou au milieu de l'écran.

---

## d. Bilan de vol libre : des pièces pour le vol

### 🧠 Explication

Un vol libre ne rapportait rien. Désormais, après le posé, l'amerrissage ou la chute, un **bilan** indique ce que le vol a donné. Les mesures sont prises pendant le vol, au pas de simulation, et restent déterministes. Le bilan remplace les anciens paiements en vol (1 pièce par 5 km, 1 pièce par 150 m de gain), qui payaient deux fois les mêmes mesures. Le bonus de posé précis (5 pièces, une fois par terrain) reste.

Le plafond de 30 pièces par vol évite de tourner en boucle pour gagner.

### 🛠️ Pratique

Le bilan s'affiche au centre de l'écran, après le posé. Pour le fermer, appuie sur **Entrée**, **Échap**, **B** ou clique sur « Continuer ». Il disparaît aussi au décollage suivant.

| Mesure | Paliers | Pièces par palier (1 / 2 / 3) |
|---|---|---|
| Altitude gagnée | 250 / 750 / 1 500 m | 2 / 5 / 10 |
| Durée du vol | 5 / 15 / 30 min | 2 / 5 / 10 |
| Temps au ras du relief (moins de 15 m du sol) | 30 s / 2 min / 5 min | 2 / 5 / 10 |
| Distance parcourue | 2 / 5 / 10 km | 2 / 5 / 10 |
| Ascendances exploitées | 3 ou plus | +5 |

- Chaque palier n'est payé qu'une fois par vol. Un vol exceptionnel peut en cumuler plusieurs.
- **Plafond : 30 pièces par vol.**
- **Crash** : seuls les paliers d'altitude et de relief paient. Le bilan le dit.
- **Pas de bilan** sous 30 s de vol, ni pendant une leçon, une mission ou une compétition.
- Un badge « Record ! » apparaît quand une mesure bat le meilleur score.

### ✏️ Exercice

Fais un vol libre de 6 minutes, sans relief à raser, avec un gain total de 300 m, puis pose-toi.
- **Résultat attendu** : le palier 250 m (+2 pièces) et le palier 5 min (+2 pièces) s'affichent, soit **+4 pièces**. Aucun autre palier n'est atteint. Ferme le bilan avec Entrée.

---

## e. Secours, états du pilote, lac et hauteur des leçons

### 🧠 Explication

**Le secours.** Le parachute de secours est refait pour être réaliste : la coupole sort du sac, la voile principale se dégonfle et retombe derrière le pilote, puis le pilote se redresse et oscille un peu avant de se stabiliser. Le contrôle directionnel est limité. Si l'on relance le vol pendant que le secours est ouvert, il est remis à zéro, et le remballage est refusé avec une explication.

**Les états du pilote.** Une chute mène à une suite logique : couché (au moins 2,5 s), se relève, debout, prêt à gonfler. On ne peut ni gonfler ni étaler la voile tant que le pilote n'est pas debout. Une voile posée sur l'eau ramène le pilote sur la berge sèche la plus proche, 3 s plus tard. La nage est reportée.

**Les leçons.** Une leçon ne valide une étape que si le pilote est assez haut. Hauteurs minimales : fermetures provoquées 100 m, figures 70 m, oreilles 80 m, secours 30 m. Plus bas, l'étape n'est ni déclenchée ni validée, et le HUD dit « Remonte d'abord… ».

**Le pilote.** Le personnage s'appelle désormais **Jimena Julez** (au lieu de Nell Varga) ; l'âge a été retiré de la fiche. Les anciennes sauvegardes restent reconnues.

### 🛠️ Pratique

- **Lancer le secours** : maintiens **R**. Le message « Secours lancé » apparaît dès le début du maintien. Relâche R après le lancer.
- **Statut** : « SECOURS LANCÉ » puis « OUVERTURE ».
- **Remballer** : au sol, sur un secours posé. Le message explique si le remballage est refusé.
- **Couché** : on ne peut rien faire pendant au moins 2,5 s, puis le pilote se relève tout seul.
- **Leçon** : si le HUD affiche « Remonte d'abord… », monte jusqu'à la hauteur demandée sur la fiche (« Hauteur requise »).

### ✏️ Exercice

En vol, à plus de 150 m du sol, maintiens R pendant 1 s, puis relâche.
- **Résultat attendu** : le message « Secours lancé » apparaît, la coupole sort du sac, puis « OUVERTURE » s'affiche. La voile principale se dégonfle en 2 à 3 s, et le pilote se redresse en 1 à 2 s.

---

## f. Corrections : carte, musique et défi Vol Rasant

### 🧠 Explication

- **La carte ne suivait pas le pilote** en mode parapente, parce qu'elle lisait la position du marcheur, figée pendant le vol. La carte et la mini-carte suivent maintenant le pilote, sous la voile ou à pied.
- **Le volume de la musique** ne marchait pas : une musique éteinte puis rallumée restait muette. Le curseur « Volume de la musique » agit maintenant aussi sur la musique des Réglages.
- **La double musique** : dans les Réglages (où l'on change de langue), la musique d'ambiance ne se joue plus par-dessus. Le changement de langue ne crée aucun second lecteur.
- **Le défi Vol Rasant** (niveau speedfly 1) était impossible à réussir. Il est désormais prouvé faisable : décollage à pied en environ 7 s, puis 200 m entre 3 et 30 m du sol, et le niveau est réussi en environ 65 s.

### 🛠️ Pratique

- **Carte** : ouvre la carte avec M en vol. Le point « Toi » et les distances se mettent à jour.
- **Volume** : Réglages, curseur « Volume de la musique ».
- **Défi** : menu des missions, niveau speedfly 1 (Vol Rasant), décollage à pied au couloir du speedfly.

### ✏️ Exercice

En vol, ouvre la carte avec M et fais un virage de 180°.
- **Résultat attendu** : le point « Toi » tourne avec le pilote, et la distance affichée change.

---

## Tests client

Cinq tests courts, à faire dans cet ordre si possible :

1. **Pliage avec un seul message.** Au sol, plie la voile en maintenant Espace. *Doit voir* : une seule ligne de progression en bas au centre, aucune aide en haut, aucun texte superposé ni coupé.
2. **Boutique avec une voile hors PTV.** Ouvre la fiche d'une voile dont le PTV ne correspond pas au tien. *Doit voir* : le statut ❌ hors plage et un avertissement fort. L'achat est possible après un second appui, et jamais bloqué.
3. **Bilan après un vol libre.** Fais un vol libre de plus de 5 minutes, avec plus de 250 m de gain, puis pose-toi. *Doit voir* : le panneau central avec les paliers atteints et les pièces gagnées, fermé par Entrée.
4. **Lancer le secours (R maintenu).** En vol au-dessus de 150 m, maintiens R. *Doit voir* : « SECOURS LANCÉ » puis « OUVERTURE », la coupole qui sort, la voile principale qui se dégonfle. Aucun texte tronqué.
5. **Nanard décrochée puis lâchée.** Décroche une Nanard Mini (Maj et les deux freins), compte jusqu'à deux, puis lâche tout. *Doit voir* : le nez qui pique, la remontée, un vol normal en moins de 5 s, sans second décrochage.

---

## Limites connues

- **Guide et visualiseur (M4) pas encore mis à jour.** Le visualiseur applique encore l'ancien plafond de 60 %, et le guide des voiles ne décrit pas encore le plafond par famille.
- **Écran d'achat** : la suggestion par usage et le déblocage par palmarès ne sont pas faits. Les vérifications à l'écran (texte, tailles, 3 langues) restent à faire.
- **Parakites** : la cible de 4 à 6 m/s pour les oreilles n'est pas tenable de façon robuste. La chute retenue est de 2,2 à 3,5 m/s.
- **Secours** : le secours au poids (`rescue_lite`) et le son du lancer sont reportés.
- **Mobile du pilote** : Photos, Journal de vol et Options restent à brancher.
- **Bilan** : les thermiques sont mesurés au vario, sans lien encore avec la météo.
- **Lac** : la nage est reportée, le pilote est ramené à la berge.
- **Multijoueur** : le plafond de frein suit déjà la voile des pilotes distants (`pg.Spec`), mais la vérification écrite reste à faire.
