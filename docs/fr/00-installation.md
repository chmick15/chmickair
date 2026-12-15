# Installation et premiers pas

> Ce document t'explique comment préparer ton Mac pour travailler sur Ch'Mickair : installer les outils Unity, construire le jeu, lancer les tests et l'application Mac (partie A). La partie B décrit l'ancien projet Godot, conservé comme référence. Il se lit du début à la fin la première fois, ensuite tu peux y revenir comme à une fiche de référence.

Les commandes sont à taper dans le **Terminal** de macOS, depuis la racine du dépôt (le dossier qui contient `CLAUDE.md`, `game/`, `tools/`, `unity/` et `docs/`).

Le projet a deux parties. La **partie A** installe le projet **actuel**, en Unity 6 (ADR-027). La **partie B**, plus bas, décrit l'ancien projet **Godot**, conservé comme référence : elle n'est plus le point de départ du développement.

---

# Partie A — Unity 6 (projet actuel)

> Le cours du jalon R explique l'architecture (`jalon-R-refonte-unity.md`). Ici, on installe seulement ce qu'il faut pour lancer le jeu.

## A1. Les outils nécessaires

| Outil | Version | À quoi ça sert |
|---|---|---|
| **Unity Hub** | dernière | Installer et gérer les versions de Unity |
| **Unity Editor** | **6000.5.8f1** (version exacte) | Éditer, construire le jeu, lancer les tests Unity |
| Modules **Mac Build Support (Mono)** et **WebGL Build Support** | même version | Construire l'application Mac ; le module WebGL servira à la version Web (étape R-E) |
| **SDK .NET** | **10.0** (le poste de référence utilise 10.0.302) | Tests de la simulation (`dotnet test`) |
| **Git** | récent | Versionner le code |
| **Python 3** | version 3 récente | Scripts `tools/fetch_assets*.sh` (lecture des API) |
| **curl**, **unzip** | fournis avec macOS | Téléchargement et décompression des assets |

> **Pourquoi la version exacte ?** Le fichier `unity/ChMickair/ProjectSettings/ProjectVersion.txt` fixe `6000.5.8f1`, et `tools/unity_batch.sh` attend ce chemin d'installation. Une autre version peut recompiler le projet différemment.

---

## A2. Installer Unity Hub et Unity 6000.5.8f1

1. Télécharge **Unity Hub** sur le site officiel d'Unity, puis installe-le dans `Applications`.
2. Dans Unity Hub, va dans **Installs** (Installations), puis **Install Editor** (Installer un éditeur). Choisis la version **6000.5.8f1**.
3. Coche les modules **Mac Build Support (Mono)** et **WebGL Build Support**, puis installe. Les libellés exacts peuvent varier selon la version de Unity Hub.
4. Vérifie l'emplacement, qui est celui que les outils attendent :
   ```bash
   ls /Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity
   ```
   Si Unity est ailleurs, indique son chemin une fois pour toutes :
   ```bash
   export UNITY="/chemin/vers/Unity.app/Contents/MacOS/Unity"
   ```

---

## A3. Activer la licence Personal

La licence **Personal** est gratuite. Elle s'active dans Unity Hub, avec un compte Unity : ouvre les réglages de Unity Hub (icône d'engrenage), puis la rubrique **Licences**, et ajoute la licence **Personal**. Si le lancement en ligne de commande affiche une erreur de licence, c'est ici que cela se règle.

---

## A4. Installer le SDK .NET 10

1. Télécharge le **SDK .NET 10.0** pour macOS sur le site de Microsoft, puis lance l'installateur `.pkg`.
2. Vérifie l'installation :
   ```bash
   /usr/local/share/dotnet/dotnet --list-sdks
   ```
   Tu dois voir une ligne `10.0.…` suivie du chemin du SDK.

**Piège connu.** Sur le poste de référence, la commande `dotnet` n'est **pas** dans le `PATH` : `command -v dotnet` ne renvoie rien. Les scripts utilisent donc le chemin complet `/usr/local/share/dotnet/dotnet` (variable `DOTNET` pour le changer). Pour écrire simplement `dotnet`, ajoute cette ligne à ton fichier `~/.zshrc`, puis ouvre un nouveau Terminal :

```bash
export PATH="/usr/local/share/dotnet:$PATH"
```

Les exemples de ce cours écrivent `/usr/local/share/dotnet/dotnet` : ils marchent dans tous les cas.

---

## A5. Récupérer les assets tiers

Les textures, les modèles et les HDRI ne sont **pas** dans le dépôt : ils sont téléchargés par des scripts. Tous sont gratuits (CC0 ou MIT), et leurs licences sont dans `docs/CREDITS.md`. Lance-les depuis la racine du dépôt :

```bash
cd ~/Documents/Chmickair
tools/fetch_assets.sh                 # matériaux de sol, HDRI du ciel
tools/fetch_assets_vegetation.sh      # rochers, buissons, herbes, textures d'arbres
tools/fetch_assets_buildings.sh       # textures des bâtiments
```

Les scripts sont **idempotents** : un fichier déjà présent n'est pas retéléchargé, tu peux donc les relancer sans risque. Ils écrivent dans `unity/ChMickair/Assets/ThirdParty/`, dossier ignoré par Git.

Ensuite, **cuis le relief fin** (6,25 m). Le fichier `heights_hi.f32` est ignoré par Git (il pèse 59 Mo) : après un clone, il faut le recréer.

```bash
tools/bake_terrain.sh
```

Compte environ une minute. Le script écrit `heights_hi.f32` et ajoute le bloc `hi` dans `region.json`. Le cours du jalon R (partie d) explique ce que fait l'affinage.

---

## A6. Construire la scène

La scène `Assets/Scenes/Vallee.unity` se construit avec quatre commandes, dans cet ordre. Chacune lance Unity en mode batch par `tools/unity_batch.sh` :

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ProjectSetup.Run
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ValleyBuilder.Build
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Vegetation.VegetationBuilder.Build
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageBuilder.Build
```

Le premier configure le projet (rendu URP, copie de profondeur). Le deuxième construit le terrain à partir du relief fin. Le troisième pose la forêt et la végétation, le quatrième les villages et le téléphérique. Chaque commande doit se terminer par `[unity_batch] code de sortie 0`. Les dossiers `Assets/Generated/` et `Assets/ThirdParty/` ne sont pas versionnés : il faut donc refaire ces étapes après un clone.

> Les mêmes étapes sont dans le menu **Ch'Mickair** de l'éditeur (Configurer le projet, Construire la vallée, Végétation, Villages), dans cet ordre.

---

## A7. Lancer les tests

**La simulation** (hors Unity, rapide) :

```bash
/usr/local/share/dotnet/dotnet test sim-tests
/usr/local/share/dotnet/dotnet test sim-tests-flight
/usr/local/share/dotnet/dotnet test sim-tests-world
/usr/local/share/dotnet/dotnet test sim-tests-weather
```

Chaque commande doit afficher `échec : 0`. Les « ignorés » sont des critères non atteints, marqués avec leur écart (cours du jalon R, partie i).

**La couche Unity** (tests `AudioTests`, 12 vérifications) :

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run
```

Les résultats sont écrits dans `unity/ChMickair/Library/chmickair_tests.txt`. Le code de sortie vaut `0` si tout passe.

> **Attention.** `tools/run_tests.sh` lance les tests **Godot** (partie B) ; il ne teste pas le projet Unity.

---

## A8. Construire l'application Mac

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BuildMac.Build
```

L'application est écrite dans `unity/ChMickair/Builds/Mac/ChMickair.app` (dossier ignoré par Git). Le journal affiche une ligne `[Ch'Mickair] Build Mac : Succeeded, 0 erreur(s), …`, suivie des éventuels avertissements de build.

---

## A9. Lancer l'application

Double-clique sur `unity/ChMickair/Builds/Mac/ChMickair.app` dans le Finder, ou tape :

```bash
open unity/ChMickair/Builds/Mac/ChMickair.app
```

Si macOS bloque l'application au premier lancement, fais **clic droit → Ouvrir**, puis confirme.

Quelques touches pour commencer :

| Touche | Effet |
|---|---|
| **Échap** | Menu (Partir, Météo, Pilotage, Réglages) |
| **E** | À pied : interagir (parler, décoller près d'un décollage). En vol, Q et E déplacent la sellette |
| **V** | Changer de vue (première personne, poursuite, troisième personne) |
| **I** | Sac |
| **M** | Carte |
| **N** | GPS-vario |
| **T** | Bulletin météo |

Pour mesurer le parapente sur le build, lance l'application depuis le Terminal avec le drapeau de mesure :

```bash
unity/ChMickair/Builds/Mac/ChMickair.app/Contents/MacOS/ChMickair -batchmode -nographics -logFile /tmp/bench.log --bench-parapente
```

---

## A10. Ouvrir le projet dans l'éditeur

1. Dans Unity Hub, onglet **Projets**, puis **Ajouter** (ou **Add**). Sélectionne le dossier `unity/ChMickair` de ton dépôt.
2. Ouvre le projet avec la version **6000.5.8f1**.
3. Dans la fenêtre **Project**, ouvre `Assets/Scenes/Vallee.unity`, puis appuie sur le bouton **▶** (lecture).

---

## A11. Dépannage Unity

**« Unity occupé, j'attends mon tour… »** Ce n'est pas une erreur : `tools/unity_batch.sh` attend qu'une autre instance de Unity se termine. Le verrou est dans `/tmp/chmickair_unity.lock`. S'il reste après un plantage, le script le retire seul quand son processus n'existe plus.

**Erreurs de compilation C#.** Le script les affiche à la fin (lignes `error CS…`). Le journal complet est indiqué en dernière ligne (`journal : …`) ; tu peux l'ouvrir pour lire le détail.

**Le terrain est plat ou absent.** Le fichier `heights_hi.f32` manque : lance `tools/bake_terrain.sh` (section A5).

**La scène est vide ou incomplète.** Les assets tiers manquent, ou une étape de la section A6 n'a pas été faite dans l'ordre. Relance les trois scripts `tools/fetch_assets*.sh`, puis les quatre commandes de construction.

**`dotnet: command not found`.** Utilise le chemin complet (section A4).

**Le son ne marche pas.** Vérifie qu'il n'y a pas deux écouteurs audio dans la scène : le test `AudioTests` le contrôle (section A7).

## A12. Multijoueur en ligne : Photon Fusion 2 et AppId (une fois par machine)

Le jeu fonctionne sans cette section (menu « En ligne » : seule la salle d'essai locale à pilotes fantômes est alors disponible, avec un message qui explique pourquoi). Pour jouer à plusieurs par Internet, chaque machine de développement ou de build a besoin de **deux choses qui ne sont jamais dans Git** :

1. **Le SDK Photon Fusion 2.1.4** (licence Photon, ~17 Mo) dans `unity/ChMickair/Assets/Photon/` (dossier ignoré par Git).
   - Télécharger le paquet « Fusion 2 SDK » sur <https://doc.photonengine.com/fusion/current/getting-started/sdk-download> (fichier `.unitypackage`, connexion au compte photonengine.com).
   - L'importer, Unity **fermé** :
     ```bash
     /Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity -batchmode -quit \
       -projectPath unity/ChMickair -importPackage ~/Downloads/Photon-Fusion-2.1.4-Stable-XXXX.unitypackage
     ```
     (ou menu Assets → Import Package → Custom Package dans l'éditeur). Ne pas importer les exemples (`FusionDemos`, `FusionMenu`) si on n'en veut pas : seuls `Fusion`, `PhotonLibs` et `PhotonRealtime` servent.
   - **Rien d'autre à faire** : à l'ouverture du projet, `Assets/Editor/FusionSwitch/` détecte `Assets/Photon/Fusion` et écrit `Assets/Scripts/Game/Net/Fusion/csc.rsp` (`-define:CHM_FUSION`, fichier local gitignoré) ; Unity recompile une fois et l'assemblage `ChMickair.NetFusion` (transport Fusion) est actif. **Sans le dossier `Photon/`** (clone neuf), pas de `csc.rsp` : l'assemblage n'est pas compilé, le projet compile à 0 erreur, « En ligne » affiche « Fusion absent » et seule la salle d'essai locale fonctionne. `ProjectSettings.asset` ne contient aucun symbole `FUSION*` dans le dépôt : si Fusion les y réécrit en local à l'import, ne les commite pas (ils sont inoffensifs sans le SDK). Si tu retires `Photon/` d'une machine qui l'avait, supprime aussi `csc.rsp` (le script le fait au prochain chargement réussi). Menu `Ch'Mickair → Synchroniser Fusion` pour forcer.
   - Ne pas modifier `Assets/Photon/Fusion/Resources/PhotonAppSettings.asset` : il reste **vide** (l'AppId est injecté au démarrage de la session, dans une copie des réglages).
   - Réglages du SDK déjà corrects (à vérifier après import) : la topologie Shared est choisie par le code (`GameMode.Shared`), `NetworkProjectConfig.fusion` garde « Allow Client Server Modes In WebGL » désactivé (déjà le cas) ; « Run In Background » activé (`ProjectSettings.asset : runInBackground: 1`).
2. **L'AppId Photon** (36 caractères) dans `unity/ChMickair/Assets/PhotonAppId.txt` : **une seule ligne, l'AppId seul**, fichier ignoré par Git. Créer l'application sur <https://dashboard.photonengine.com> (type **Fusion**, plan gratuit Free100, région Europe), copier l'AppId, puis :
   ```bash
   printf '%s\n' 'COLLE-ICI-L-APPID' > unity/ChMickair/Assets/PhotonAppId.txt && chmod 600 unity/ChMickair/Assets/PhotonAppId.txt
   ```
   Ne le colle jamais dans un message, un fichier suivi par Git ni un réglage Photon. Le jeu le lit au runtime (`OnlineAvailability.ReadAppId`).

**Build Mac** : `BuildMac.Build` (section A8) copie `PhotonAppId.txt` dans `ChMickair.app/Contents/` (le jeu le cherche à côté de ses données). Sans ce fichier le build sort sans service en ligne. **Build WebGL** : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.BuildMac.BuildWebGL` copie l'AppId dans `Assets/StreamingAssets/PhotonAppId.txt` le temps du build puis le retire (même en cas d'échec ; le fichier est de toute façon gitignoré) — non éprouvé dans un navigateur. Le `.app` contient donc l'AppId : ne le diffuse qu'aux testeurs de confiance (l'AppId d'un jeu Photon est de toute façon lisible côté client ; le plafond de 100 joueurs simultanés limite les abus).

**Test à deux instances sans interface** (deux terminaux, même machine ou deux Mac ; l'hôte écrit le code dans un fichier, l'invité le lit) :
```bash
APP=unity/ChMickair/Builds/Mac/ChMickair.app/Contents/MacOS/ChMickair
$APP -batchmode -nographics -logFile /tmp/hote.log   -chmNetTest create -chmCodeFile /tmp/code.txt -chmPlayers 2 -chmDuration 30 &
$APP -batchmode -nographics -logFile /tmp/invite.log -chmNetTest join   -chmCodeFile /tmp/code.txt
grep NetTest /tmp/hote.log /tmp/invite.log      # RÉSULTAT classement : identique des deux côtés
```
Sur deux Mac : copier le code affiché dans le journal de l'hôte et le passer à l'invité par `-chmCode ABC234` à la place de `-chmCodeFile`.

**Test à deux fenêtres (avec interface)** : lancer le jeu deux fois (`open -n unity/ChMickair/Builds/Mac/ChMickair.app`), dans la 1re : « En ligne » → pseudo → pilotes fantômes **0** → « Créer la salle en ligne » → noter le code ; dans la 2e : « En ligne » → pseudo → « Rejoindre » → saisir le code → « Prêt » ; dans la 1re : « Lancer ».

---

---

# Partie B — Historique : le projet Godot (`game/`)

> Cette partie décrit l'ancien projet, en **Godot 4.7.2** (GDScript, renderer Compatibility, export Web). Il reste dans le dépôt comme référence des formules et des données : `game/`, `tools/run_tests.sh`, `tools/export_web.sh`, `tools/serve_web.py`. Ces outils fonctionnent toujours, mais le développement courant se fait dans `unity/`.

## 1. Les outils nécessaires

| Outil | Version | À quoi ça sert |
|---|---|---|
| **Godot Engine** | **4.7.2 stable** (version exacte) | Éditer le jeu, lancer les tests, exporter vers le Web |
| **Export templates** de Godot | 4.7.2 (même version) | Fichiers nécessaires pour fabriquer le build Web |
| **Git** | récent | Versionner le code |
| **Python 3** | toute version 3 récente | Serveur local (`tools/serve_web.py`) |
| **Chrome** et **Safari** | récents | Tester le jeu dans le navigateur |

> **Pourquoi la version exacte ?** Le cahier des charges impose Godot 4.7.2 (partie A.3). Un autre numéro peut produire des différences de rendu ou d'export. Si tu mets à jour Godot, c'est une décision à noter dans `decisions-techniques.md`.

---

## 2. Installer Godot 4.7.2

1. Va sur **godotengine.org**, rubrique téléchargement, et choisis la version **4.7.2 stable**.
2. Prends l'édition **standard** (pas la version « .NET » : le projet n'utilise pas C#, cf. ADR-001).
3. Décompresse l'archive et place **`Godot.app`** dans `~/Desktop/` (le bureau). C'est l'emplacement que cherche le script `tools/godot.sh`.
4. Au premier lancement, macOS peut bloquer l'application : fais clic droit sur `Godot.app` → **Ouvrir**, puis confirme.

### Où le script cherche Godot

Le fichier `tools/godot.sh` essaie, dans l'ordre :

1. la variable d'environnement `GODOT` si elle est définie ;
2. `~/Desktop/Godot.app/Contents/MacOS/Godot` ;
3. `/Applications/Godot.app/Contents/MacOS/Godot` ;
4. une commande `godot` présente dans le `PATH`.

Si Godot est ailleurs, indique son chemin une fois pour toutes dans ton shell (remplace le chemin par le tien) :

```bash
export GODOT="/chemin/vers/Godot.app/Contents/MacOS/Godot"
```

Vérifie ensuite que le script le trouve :

```bash
tools/godot.sh --version
```

Tu dois voir `4.7.2.stable.official...`. Si tu vois « Godot introuvable », reprends l'étape 3 ou la variable `GODOT`.

---

## 3. Installer les export templates Web

Les **export templates** sont les moteurs précompilés que Godot assemble avec ton jeu pour produire le fichier `.wasm` du navigateur. Sans eux, l'export échoue.

### Méthode A — depuis l'éditeur (recommandée)

1. Ouvre Godot 4.7.2 (le gestionnaire de projets s'affiche).
2. Menu **Éditeur → Gérer les modèles d'exportation…**
3. Clique sur **Télécharger et installer**. Godot télécharge l'archive officielle et range les fichiers au bon endroit.

### Méthode B — manuellement

1. Télécharge l'archive **`Godot_v4.7.2-stable_export_templates.tpz`** sur la page officielle de Godot (même page que l'éditeur). Un `.tpz` est un simple fichier `.zip` : tu peux le décompresser avec Finder.
2. Crée le dossier de destination, puis copie-y les fichiers `web_*.zip` et `version.txt` de l'archive :

```bash
mkdir -p ~/Library/Application\ Support/Godot/export_templates/4.7.2.stable/
# Copie ici les fichiers web_*.zip et version.txt extraits de l'archive
ls ~/Library/Application\ Support/Godot/export_templates/4.7.2.stable/
```

Le fichier `version.txt` doit contenir exactement `4.7.2.stable`. Le préréglage d'export de Ch'Mickair n'utilise **pas** les threads (ADR-003) : ce sont les fichiers `web_nothreads_release.zip` et `web_nothreads_debug.zip` qui servent. Les copier tous ne fait pas de mal.

---

## 4. Installer Git et Python 3

**Git.** Tape `git --version`. Si rien ne s'installe, macOS te propose d'installer les outils en ligne de commande : accepte. Tu peux aussi installer la dernière version depuis git-scm.com.

**Python 3.** Tape `python3 --version`. macOS fournit parfois une version ancienne ou aucune : installe Python 3 depuis python.org. Le serveur local n'utilise que la bibliothèque standard, donc aucune dépendance à installer avec `pip`.

Pour configurer ton identité Git (une seule fois) :

```bash
git config --global user.name "Ton nom"
git config --global user.email "ton.email@example.com"
```

---

## 5. Ouvrir le projet dans l'éditeur

Le projet Godot ne se trouve pas à la racine du dépôt, mais dans **`game/`** (ADR-008 : Godot ne doit pas importer la documentation ni les outils).

1. Lance Godot 4.7.2.
2. Dans le gestionnaire de projets, clique sur **Importer**.
3. Sélectionne le fichier **`game/project.godot`** et clique sur **Importer**, puis **Éditer**.

La première ouverture prend quelques secondes : Godot crée le dossier `game/.godot/` (cache d'importation, ignoré par Git) et compile les traductions depuis `game/i18n/strings.csv`.

Dans l'éditeur, la scène principale est `scenes/game/game.tscn`. Appuie sur **F5** pour lancer le jeu dans une fenêtre. Le renderer affiché doit être **Compatibility**.

---

## 5 bis. Où est le projet ?

Le projet vit dans **`Documents/Chmickair`**, dans ton dossier personnel (`~/Documents/Chmickair`). Toutes les commandes du cours se lancent **depuis ce dossier** :

```bash
cd ~/Documents/Chmickair
tools/export_web.sh          # export du jeu dans build/web/
python3 tools/serve_web.py   # serveur local sur http://localhost:8060
```

Les chemins comme `tools/export_web.sh` sont relatifs à la racine du dépôt. Le Terminal doit donc être dans `Chmickair`, et non dans ton dossier personnel (`~`).

**Erreur typique : `no such file or directory: tools/export_web.sh`.** Le Terminal est resté dans le dossier personnel. Tape `cd ~/Documents/Chmickair`, vérifie avec `pwd` que tu es bien dans `Chmickair`, puis relance la commande.

**Erreur : `Address already in use`.** Un serveur tourne déjà sur le port 8060, souvent un `serve_web.py` lancé plus tôt. Arrête l'ancien avec **Ctrl+C** dans le Terminal où il tourne, ou lance le nouveau sur un autre port : `python3 tools/serve_web.py 8061`.

---

## 6. Lancer les tests automatiques

Les tests vérifient les règles qui ne doivent jamais casser : le pas de temps fixe, le garde-fou, le déterminisme. Ils tournent **sans fenêtre** (mode `--headless`).

```bash
tools/run_tests.sh
```

Sortie attendue (les lignes exactes peuvent varier légèrement) :

```
  OK    10 s simulées = 1200 ticks quel que soit le FPS [...]
  OK    même nombre de ticks → état identique bit-à-bit
  OK    garde-fou : max 12 ticks par frame (obtenu 12)
  OK    pilote : 50 000 pas → états identiques
  OK    terrain : même graine → mêmes altitudes
  OK    terrain : sommet central crédible (...)

6 test(s), 0 échec(s)
```

Le code de sortie du script vaut `0` si tout passe, `1` sinon. C'est pratique pour un contrôle automatique : `tools/run_tests.sh && echo "tout va bien"`.

---

## 7. Exporter le jeu pour le navigateur

```bash
tools/export_web.sh
```

Le script :

1. importe les ressources (`--import`) ;
2. lance l'export avec le préréglage **« Web »** défini dans `game/export_presets.cfg` ;
3. écrit le résultat dans **`build/web/`** (ignoré par Git) et affiche la taille.

Tu dois obtenir un dossier d'environ **38 Mo**, dont le fichier `index.wasm` (environ 39 Mo non compressé) et `index.pck` (les ressources). Côté serveur, le tout se compresse à environ 10 Mo.

Pour une version de débogage, avec des messages d'erreur détaillés :

```bash
tools/export_web.sh debug
```

---

## 8. Servir le jeu en local

```bash
python3 tools/serve_web.py
```

Puis ouvre **http://localhost:8060** dans ton navigateur. Pour arrêter le serveur, tape `Ctrl+C` dans le Terminal.

Le serveur :

- sert `build/web/` avec les bons types MIME (`.wasm`, `.pck`) ;
- désactive le cache (`Cache-Control: no-store`) pour voir toujours la dernière version exportée ;
- ajoute les en-têtes COOP/COEP, inutiles pour notre export sans threads mais prêts si on active les threads un jour.

Un autre port peut être passé en argument : `python3 tools/serve_web.py 8080`.

---

## 9. Tester dans Chrome et Safari

1. Lance `python3 tools/serve_web.py`, puis ouvre **http://localhost:8060** dans **Chrome**.
2. Attends le chargement de la barre de progression : la vallée, le lac et la forêt apparaissent, et un pilote fantôme tourne en spirale.
3. Vérifie le HUD : le **titre**, l'**aide** des commandes, puis les **diagnostics** (touche **H** : l'aide et les diagnostics basculent ensemble) : IPS, rendu `Compatibility`, simulation à **120 Hz**, numéro du tick, altitude et vario.
4. Recommence dans **Safari** avec la même adresse.

Commandes à tester :

| Touche / action | Effet |
|---|---|
| Glisser la souris | Tourner autour du relief |
| Molette | Zoomer / dézoomer |
| **V** | Suivre le pilote fantôme (ou revenir à la vue libre) |
| **P** | Mettre la simulation en pause (la caméra continue de bouger) |
| **L** | Changer de langue (FR → EN → ES) |
| **H** | Afficher / masquer l'aide et les diagnostics (ils basculent ensemble) |

> **Safari** : si tu as besoin de la console pour déboguer, active le menu **Développement** dans **Safari → Réglages → Avancées**. Coche « Afficher le menu Développement dans la barre des menus ».

---

## 10. Déploiement (plus tard)

Le déploiement n'est **pas** fait au Jalon 0. Il sera fait lors de la première publication. Le choix est consigné dans **ADR-010** (`docs/fr/decisions-techniques.md`) :

- **GitHub Pages ne convient pas** tant que le dépôt est privé, car il demande un abonnement payant.
- Solutions recommandées, gratuites : **itch.io** (pensé pour les jeux Web, avec page privée ou brouillon possible) et/ou **Cloudflare Pages** (gratuit, compatible avec un dépôt privé, compression automatique).
- Ces services demandent un **compte à ton nom** : c'est le client qui le crée lorsqu'on voudra publier. D'ici là, on teste uniquement en local avec `tools/serve_web.py`.

Le principe reste le même partout : on met en ligne le contenu de `build/web/` tel quel, sans modification. Comme l'export n'utilise pas de threads (ADR-003), aucun en-tête spécial n'est nécessaire chez l'hébergeur.

---

## 11. Dépannage

**Page blanche, ou le jeu ne démarre pas.**
Ouvre le jeu **via le serveur** (`http://localhost:8060`). Ne double-clique jamais sur `build/web/index.html` : le navigateur l'ouvre en `file://`, et le chargement du `.wasm` et du `.pck` échoue. Ouvre la console du navigateur (Chrome : `Cmd+Option+J`) pour lire le message d'erreur.

**« Export templates not found » ou l'export échoue.**
Les templates ne sont pas à la bonne version ou au bon endroit. Vérifie que `version.txt` contient `4.7.2.stable` et que le dossier s'appelle bien `4.7.2.stable` (section 3).

**« Godot introuvable » quand tu lances un script.**
Définis la variable `GODOT` (section 2), ou place `Godot.app` dans `~/Desktop/`.

**Les modifications ne s'affichent pas dans le navigateur.**
Refais un export (`tools/export_web.sh`), puis vide le cache : dans Chrome, `Cmd+Maj+R` ; dans Safari, menu **Développement → Vider les caches** (ou `Cmd+Option+E`). Le serveur envoie déjà `no-store`, mais un onglet ancien peut garder une copie.

**Le port 8060 est déjà utilisé.**
Lance le serveur sur un autre port : `python3 tools/serve_web.py 8061`.

**Les tests échouent après une modification.**
Ne modifie pas la valeur de `SimClock.TICK_RATE` ou la logique de `SimClock` sans comprendre le test concerné. Un test qui échoue est une alerte : lis le nom du test, puis le document du jalon qui explique la règle.

**Git veut ajouter des fichiers `.godot/` ou `build/`.**
Ces dossiers sont dans `.gitignore`. Si tu les vois dans `git status`, vérifie que tu n'as pas déplacé le fichier `.gitignore`.
