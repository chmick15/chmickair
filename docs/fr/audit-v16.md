# Audit global du jeu — v16 (16/11/2026)

## Statut par lot (après v17, 16/11/2026)

Vérifié dans le code et les entrées v17 de `docs/CHANGELOG.md`. « Corrigé » : le point est traité et vérifié ; « partiel » : une partie reste ; « reste » : non traité.

| Lot | Sujet | Statut | Détail |
|---|---|---|---|
| 1 | Failles et bugs | **Corrigé** | 1.1 téléportation refusée en vol ; 1.2 mode test réservé aux builds de développement ; 1.3 plafond de 20 pièces par vol, bonus de posé une fois par terrain, pas de gains de vol en mission ou compétition, batterie à usage unique ; 1.4 listes défilantes ; 1.5 départ au signal, inscription rendue à l'abandon, « Commencer » grisé sans inscription ; 1.6 fœhn (v17) ; 1.7 G n'est plus une avance rapide ; 1.8 proposition du moniteur conservée. |
| 2 | Sol et atterrissage | **Corrigé** | Indicateur d'approche sous 3 m, « Repartir » selon le verdict de décollage, une aide par état, seuils uniques (`LaunchSite`), conseils de posé raté cohérents. |
| 3 | HUD en vol | **Partiel** | Doublons supprimés, vitesse air, mode immersion, batterie, max G, aide des freins, X / C conditionnels, champ de vision réglable. **Reste** : effets légers de secousse caméra (optionnels), « mode accessible » limité à deux interrupteurs. |
| 4 | Premier lancement, école, progression | **Corrigé** | Accueil au premier lancement, moniteur à l'école, cursus de 12 leçons, missions recalibrées et faisables, précision : le brevet requis inclut désormais le posé (leçon 7). |
| 5 | Monde, sites, carte | **Corrigé** | Fœhn, vent au sol de la Crête du Soaring, accès par navette, fiche de site avec vent idéal, noms de lieux traduits, boutique de Lucie, secret à 80 m, Corniche, compétition renommée. |
| 6 | Économie et matériel | **Corrigé** | Prix par modèle, masse réelle et hors PTV, vario de poignet branché, conseil de voile limité à la plage de vent, sac à 18 kg, textes de la boutique. Les objets de collection restent sans effet, assumé (vitrine). |
| 7 | Textes, manette, lisibilité | **Corrigé** (à valider à l'écran pour la manette) | Vocabulaire (brevet, « Aller à… », Arnés, Accessoires, tutoiement, « wing »), B revient d'un cran et ferme au premier niveau, pieds de menu avec les touches manette, onglet Pilotage complet par contexte (zone à défilement), fiches Missions sans débordement, polices du pied et des libellés à 15 px, aide masquée sous le menu, ALT / AGL / max / D+ / D− traduits, 13 clés mortes supprimées, T ne s'ouvre pas sous le menu, résultat de compétition affiché une seule fois. |
| 8 | Ressenti de vol | **Partiel** | Virage au frein (30 % en 18,7 s) et arrondi porteur corrigés (§ 15.19). **Reste** : fermetures trop peu dangereuses (chute max 2,4 m/s), trente tests de physique en attente, chantier de fond sur le modèle de voile. |
| 9 | Documentation | **Corrigé** | Contradictions des jalons 6 (compétitions : sept compétitions, physique complète sous 500 m ; missions : compétitions hors cadre, règles de récompense v17), § 15.19 traduit en espagnol, captures du menu v17 FR et ES (Aller à…, Pilotage, Missions), anciennes captures « Partir » et touches retirées. |


Analyse en lecture seule, menée en 5 axes (menus et textes ; économie et matériel ; école, missions, compétitions ; monde, sites, carte ; vol et phases au sol), puis recoupée dans le code. Aucun constat **bloquant** de progression : tout le contenu est atteignable. En revanche, plusieurs **failles** (triche, argent infini, téléportation en vol) et beaucoup de **frictions** de compréhension.

Gravité : 🔴 à corriger avant de partager le jeu · 🟠 gênant · ⚪ mineur.

---

## Ce qui fonctionne bien
- 951 textes FR/EN/ES complets, aucune clé vide, placeholders cohérents, aucune chaîne française en dur dans le code.
- Tous les décollages officiels permettent de rejoindre un atterrissage avec la voile de départ ; réseau de sentiers connexe ; navette et téléphérique rendent la boucle Hike & Fly praticable.
- Achats sûrs : revente à 50 %, pas d'achat/revente en boucle, missions et sommets payés une seule fois.
- Les 9 leçons et les 3 diplômes s'obtiennent dans l'ordre ; aucune mission impossible à cause d'un diplôme.

---

## Lot 1 — Failles et bugs à corriger d'abord 🔴
| # | Constat | Où | Recommandation |
|---|---|---|---|
| 1.1 | **« Aller à… » marche en vol** : Échap → Aller à… pose le pilote sur n'importe quel décollage, voile détruite. Marche, navette et téléphérique deviennent inutiles. | `ValleyBootstrap.TeleportTo` (aucune garde), `PlayHud.cs:164` | Onglet grisé en vol (« Pose-toi d'abord »). |
| 1.2 | **Bouton « Mode test : +50 pièces »** visible dans Réglages : argent illimité. | `MainMenu.cs:783`, `HikeFlyGame.cs:651` | Réservé aux builds de développement. |
| 1.3 | **Pièces de vol sans plafond** : chaque montée repaye 1 pièce / 150 m (même ascendance plusieurs fois) ; posé précis = +5 pièces à chaque fois ; ces gains tournent aussi pendant missions et compétitions (contourne « on ne paie que l'amélioration »). Batterie d'Anna : 4 pièces répétables (réapparaît après 15 min). | `RegionRewards.cs:59-75`, `Npcs.cs:221` | Gain au-dessus du record d'altitude du vol, plafond par vol, bonus de posé une fois par terrain, pas de gains de vol en mission/compétition, batterie à usage unique. |
| 1.4 | **Listes plafonnées à 4** : la 5ᵉ voile/veste/casque possédée n'apparaît ni dans Équipement ni dans le sac ; l'onglet Divers cache 2 accessoires sur 6. | `MainMenu.cs:433`, `HikeFlyBag.cs:240` | Liste qui défile. |
| 1.5 | **Compétitions** : le joueur vole 5 s pendant le compte à rebours sans que son chrono tourne (jusqu'à 5 s gagnées) ; l'inscription est consommée et pas rendue à l'abandon ; « Commencer » actif sans inscription (« Inscris-toi d'abord » affiché en même temps). | `CompetitionRun.cs:183-221`, `CompetitionController.cs:86-135`, `MissionsMenu.cs:243` | Départ au signal ; inscription rendue si abandon ; bouton grisé sans inscription. |
| 1.6 | **Fœhn « À ne pas voler »** : rien n'empêche de décoller, et le bulletin conseille même Alpages et Cumulus (≈10 m/s de face). | `WeatherBulletin`, `RecommendedTakeoffs` | Aucun décollage conseillé + avertissement fort (ou refus) au décollage. |
| 1.7 | Touche **G** : qualité graphique ET avance rapide en compétition. | `PlayHud.cs:518`, `CompetitionController.cs:226` | Qualité seulement dans Réglages. |
| 1.8 | La proposition du moniteur est **effacée si on abandonne** la leçon. | `MissionController.cs:74,102-143` | La conserver. |

## Lot 2 — Comprendre quoi faire au sol et à l'atterrissage 🟠
- **Approche invisible** : les règles du bon posé (sous 3 m : descente ≤ 2,5 m/s, dérive ≤ 2 m/s, vitesse ≤ 7 m/s) ne s'affichent nulle part ; on les découvre en se crashant. → Indicateur d'approche sous 3 m (vert/orange/rouge + « freine », « face au vent »).
- **Après un posé**, rien ne dit qu'on peut **repartir** (seul le menu Tab le propose). → « Haut : repartir · Tab : menu » dans l'aide du posé.
- **Touches sans effet ni raison** (W refusé en silence si le pilote n'est pas immobile) ; **plusieurs aides superposées** pendant la remise de la voile ; aucune aide quand la voile retombe. → Une seule aide par état, refus toujours expliqué.
- **« Repartir » proposé alors que l'envol est impossible** (menu actif dès 2 m/s ou 4,6° de pente, l'envol sur plat demande ~6,2 m/s). → Mêmes règles que le verdict de décollage.
- **Conseils contradictoires** au posé raté (« arrondis plus haut » vs « arrondis plus tard »).
- **Seuils de vent contradictoires** : anémomètre « vent arrière » dès 1,5 m/s, décollage refusé à 3 m/s ; en-tête de code « 2,5 m/s » alors que la règle vaut 7.
- Crash par vent fort : rien ne dit de **tenir les freins pour affaler la voile** avant de se relever.

## Lot 3 — HUD en vol 🟠
- **Doublons** : vario, altitude et vitesse affichés 2 fois (vario e-ink + GPS + boussole).
- **Manque la vitesse air** (texte prêt, jamais affiché) ; la « finesse » du GPS est une finesse sol (dépend du vent).
- **Pas de mode immersion** (cahier B.9) : pas de masquage du HUD, pas de vibrations ni d'effets G.
- Infos fausses : batterie toujours à 80 %, « max G » jamais remis à zéro ; ligne IPS/Qualité toujours visible.
- **Freins clavier plafonnés à 60 %**, Maj = 100 % n'est écrit nulle part ; **X/C (fermetures)** annoncés même quand les incidents sont coupés (sans effet).
- « Mode accessible » = 2 interrupteurs seulement (pas de vraies aides : cap, arrondi, récupération).
- 1re personne : la voile est hors champ, une fermeture ne se voit qu'en levant la tête ; champ de vision non réglable.

## Lot 4 — Premier lancement, école et progression 🟠
- **Aucun accueil** : on démarre à Saint-Aile, à ~2 km de l'école, sans repère ni invitation ; météo par défaut = journée de cross (thermiques forts). → Invite « Va voir Julien à l'école » + repère, météo calme au premier lancement.
- Le **moniteur répond partout** (pas besoin d'être à l'école) et les leçons se lancent aussi depuis l'onglet Missions. → Décider : moniteur seulement à l'école, l'onglet Missions renvoie vers lui.
- **Cursus trop court** : Brevet de pilote après un posé à 60 m et une seule ascendance de 30 m ; Brevet initial après 5 m de vol. Manquent : gonflage face voile, pré-vol et analyse du vent, pente-école douce (les leçons 1-5 sont sur une pente de 25°), premiers grands vols. → Cursus plus proche du réel.
- **Missions trop dures ou sans guidage** : « Balises de la Brise » 14 km demande une finesse de 13,6 sans thermique ; distance et gain n'ont aucun repère 3D/carte ; le test « atteignable » vérifie seulement que la balise est dans la carte. → Test de faisabilité, missions recalibrées, repères.
- Compétitions : la « Précision » demande le diplôme Décollage alors que le posé s'apprend en leçon 7 ; la fiche affiche « Diplôme obtenu à la réussite » pour un diplôme **requis**.

## Lot 5 — Monde, sites, carte 🟠
- **Crête du Soaring (école) probablement sous le vent** l'après-midi : la brise de vallée y arrive par l'arrière (à vérifier au banc) ; la compétition « Durée au soaring » tombe à 13 h.
- **Accès** : pas de navette, 2,8 km de marche depuis Saint-Aile, sentier qui fait un détour de ~630 m.
- **Fiche de site sans « vent idéal »** ; le bulletin conseille les décollages selon le vent à 1500 m, pas le vent au sol du site.
- **Noms de lieux en français dans l'interface espagnole/anglaise** (« Décollage des Alpages », « Les Granges ») ; « Maison de Lucie » sur la carte alors que la boutique s'appelle « Mickair Shop ».
- Divers : secret signalé à 80 m mais visible sur la carte à 30 m ; Corniche décrite « au-dessus de Saint-Aile » (6,6 km) ; compétition « precision_alpages » qui part du Soaring.

## Lot 6 — Économie et matériel 🟠
- **Prix par exemplaire** : chaque taille × coloris coûte le prix plein (posséder S puis M = 2× le prix) ; la doc dit « prix par modèle, tailles et coloris compris ». → Trancher.
- **Le matériel ne pèse rien en vol** : masse pilote fixe 80,8 kg ; le PTV (S/M/L) est affiché mais jamais vérifié ; sellette, vestes, accessoires sans effet sur la charge alaire. → Masse réelle + avertissement hors PTV.
- **Promesses sans effet** : vario de poignet vendu 30 pièces sans effet ; « revente N » affichée sur des objets invendables ; le conseil de voile équipe même une voile hors plage de vent ; 12 objets de collection sans usage.
- **Mode sac limité** : la tenue la plus lourde (~17,5 kg) dépasse la limite de 16 kg → plus rien ne se ramasse ; les achats ne vérifient pas le poids.
- Textes : « prends l'école » (30 pièces) alors qu'on démarre avec 0 pièce ; « Tu as la mini-voile » pour toute voile de niveau 3 ; « Revente revente 0 pièces » ; « accident BASE » ; marque « Altivol » dans le code.

## Lot 7 — Textes, vocabulaire, manette, lisibilité ⚪/🟠
- Un seul mot par notion : **brevet / diplôme / licence** (3 mots pour la même chose) ; « Aller à… » vs « Partir de… » ; ES « Silla » vs « Arnés » ; « Divers » vs « Accessoires » ; un vouvoiement isolé.
- **Manette** : B ne ferme pas le menu ; aucune touche manette affichée.
- Onglet **Pilotage incomplet** (Tab, Maj, Entrée, M, I, T, Start, F/G manquent) ; « Haut pour courir » dans le bloc En vol (Haut = accélérateur).
- **Onglet Missions** : texte qui déborde, « Niveau des IA » qui chevauche le pied de page.
- Petites polices grises (13-14 px) peu lisibles en 1280×720 ; ALT/AGL/GS, « max », D+/D− non traduits ; clés mortes (P pause, L langue, H aide : ces touches n'existent pas).

## Lot 8 — Ressenti de vol (physique) 🟠
- **Virage lent et plat** : 360° en 28 s à 30 % de frein (réel 15-20 s), inclinaison 13° (réel 15-25°).
- **Fermetures peu dangereuses** : chute max 2,4 m/s (réel 15-24 en cas sévère).
- **Posé dur** : 1,7 m/s au toucher (cible < 1), arrondi sans vraie portance ; marge de 0,8 m/s avant le crash → crashs fréquents probables.
- 30 tests de physique encore en attente. Deux passes par agent n'ont rien pu corriger sans casser la polaire : c'est un chantier qui demande un travail de fond sur le modèle de voile.

## Lot 9 — Documentation
Contradictions dans `jalon-06-competitions.md` (« même physique que le joueur », « cinq formats ») et `jalon-06-missions-ecole.md` (« pas d'IA », règles de récompense) ; captures v12 obsolètes (onglet « Partir »).

---

## Recommandation d'ordre
1. **Lot 1** (failles) — court, indispensable avant de partager sur itch.io.
2. **Lots 2 + 3** (sol, posé, HUD) — c'est là que le joueur décroche.
3. **Lot 4** (accueil et école) — premier contact du nouveau joueur.
4. **Lot 8** (ressenti de vol) — cœur du simulateur, chantier long.
5. **Lots 5, 6, 7, 9** — cohérence et finition.
