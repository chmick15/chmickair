# Audio : vario, vent, pas (choix et sources)

Objet : justifier les fréquences, les cadences et les seuils du son. Tout le son est **procédural** (aucun fichier
audio externe, voir `docs/CREDITS.md`). Le code : `Sim/Audio/` (loi pure, testée par `sim-tests/VarioAudioTests.cs`),
`Game/Audio/` (restitution Unity : `GameAudio`, `ProceduralTone`, `Synth`, `SoundBank`).

## 1. Ce que font les vrais varios (références)

| Point | Ce qu'on trouve dans les notices | Source |
|---|---|---|
| Seuil de bip | réglable de 0 à 0,2 m/s (0 à 20 cm/s sur le 6015 ; 0 à 40 ft/min sur le 5020) | Flytec 6015 GPS ; Flytec 5020 |
| Hauteur de base | 600 à 1 400 Hz selon réglage | Flytec 6015 GPS |
| Hauteur avec la montée | croît à peu près linéairement avec la vitesse de montée | Flytec 6000 ; Flytec 6005 (vario acoustique) |
| Pente de hauteur | réglage « Audio Pitch » de 3 à 11 m/s ; avec le réglage 5, la cadence maximale est atteinte à 5 m/s | Flytec 6000 |
| Cadence | « pitch modification » (1 faible à 5 fort) raccourcit l'intervalle par m/s de montée | Flytec 6015 GPS |
| Tonalité de chute | un son continu grave signale la descente | pratique courante ; cahier des charges (client) |

Sources (manuels publics, consultés le 16/11/2026) :
- Flytec 6000 : http://download.naviter.com/flytec/archive/Flytec6000_EN_28-04-10.pdf
- Flytec 6005, vario acoustique : https://www.manualslib.com/manual/731562/Flytec-6005.html?page=13
- Flytec 6015 GPS : https://downloads.naviter.com/flytec/archive/Flytec6015_EN_29-06-2011.pdf
- Flytec 5020 GPS : https://manualzz.com/doc/60440648/flytec-5020-user-manual

Les notices ne donnent pas de formule unique « intervalle en fonction de la montée » : la cadence retenue est un choix
documenté ci-dessous, pas une copie. Les informations ci-dessus viennent de résumés de recherche des notices, pas d'une
lecture page à page : à vérifier dans les PDF avant de citer une page.

## 2. Loi retenue (`Sim/Audio/VarioLaw.cs`)

| Paramètre | Valeur | Raison |
|---|---|---|
| Lissage de la vitesse verticale | 0,4 s (filtre du 1er ordre, exact quel que soit le pas) | demande client (0,3 à 0,5 s) ; le filtre ne dépend pas de la cadence d'images |
| Début des bips | ≥ +0,15 m/s | dans la plage des notices (0,1 à 0,2) |
| Fin des bips | < +0,10 m/s (hystérésis) | évite le va-et-vient autour du seuil |
| Hauteur | 700 Hz + 120 Hz par m/s, plafonnée à ≈ 1 500 Hz (6,67 m/s) | base dans la plage 600–1 400 Hz ; 1 300 Hz à 5 m/s |
| Intervalle entre débuts de bip | 1,0 s − 0,14 s par m/s, minimum 0,22 s | plus serré avec la montée ; plateau à forte montée |
| Durée d'un bip | 0,20 s − 0,02 s par m/s, minimum 0,08 s | durée et silence diminuent ensemble |
| Tonalité de chute | seuil −2,5 m/s (réglable de −4 à −1,5), hystérésis 0,2 m/s | demande client (−2,5 m/s) |
| Hauteur de la chute | 360 Hz au seuil, −20 Hz par m/s de chute en plus, bornée à 300–380 Hz | demande client (300–400 Hz, grave) |

Valeurs de contrôle (banc, signal mesuré sur les .wav, 44,1 kHz) :

| Profil | Bips en 10 s | Intervalle | Hauteur mesurée | Remarque |
|---|---|---|---|---|
| montée +1 m/s | 11 | 0,87 s | 817 Hz | loi : 0,86 s, 820 Hz |
| montée +3 m/s | 17 | 0,58 s | 1 059 Hz | loi : 0,58 s, 1 060 Hz ; durée 0,17 s mesurée (0,14 s de loi + fondus 8 et 15 ms, fenêtres de 10 ms) |
| descente −3 m/s | 0 | — | 350 Hz continu | loi : 350 Hz ; tonalité sans interruption |

## 3. Vent, pas, gonflage

- **Vent relatif** (`WindLaw`) : volume selon la vitesse air (2 m/s silence, pleine force à 16 m/s, +0,6 si la voile
  se replie) ; brillance (coupure du passe-bas de 350 à 3 500 Hz) et hauteur qui montent avec la vitesse ; flottement
  du tissu (modulation de volume de 0 à 40 % au-dessus de 9 m/s, deux battements à 4,7 et 7,3 Hz, non périodiques).
  Ces valeurs sont des choix de réglage, pas des mesures ; à écouter en jeu avant de les figer.
- **Souffle ambiant** : vent libre de la météo (`Weather.FreeWind`) et altitude (900 à 2 200 m).
- **Pas** : herbe (sourd), gravier et sentier (crissement), neige (feutré), **roche** (pente locale au-delà de 30°,
  claquement sec et petit tac à 1 100 Hz).
- **Spatialisation** : vent et gonflage et claquements sur le pilote ou la voile (3e personne, distance de 20 m à
  400 m, logarithmique) ; en 1re personne, le vent est à l'oreille avec un gain de +25 % et une présence accrue.

## 4. Réglages (GameSettings, PlayerPrefs)

- Volume général (`cm.master`, 100 % par défaut) : `AudioListener.volume`.
- Vario (`cm.vario`, 80 % par défaut) : groupe « Vario ». Seuil de la tonalité de chute (`cm.sinkalarm`,
  −2,5 m/s) : réglable en code et sauvegardé ; pas encore de curseur dans le menu.
- Ambiance (`cm.ambience`, 100 % = niveau d'origine) : groupe « Ambiance ».
- Menu Réglages : curseurs « Volume général » et « Ambiance » (bas à droite).
- Silence pendant les menus et les pauses (`Clock.Paused`) ; le test du vario reste audible.

## 5. Limites

- Pas de test à l'oreille dans ce lot : les niveaux relatifs et le flottement sont des choix à valider en jeu.
- Le bip est un oscillateur temps réel (`Tone`), pas un clip : sa durée suit la loi exactement.
- Le seuil de chute n'a pas encore de curseur dans le menu (réglage en code).
- La roche repose sur la pente mesurée par la simulation sur ±1,5 m : une pente très courte peut être manquée.
