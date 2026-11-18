# Partager Ch'Mickair sur itch.io

Choix (client, 16/11/2026) : versions **à télécharger** Mac et Windows, hébergées gratuitement sur **itch.io**, page privée accessible par lien secret. Pas de version navigateur pour l'instant : le jeu est lourd (~560 Mo compressé) et la physique de la voile s'exécute sur plusieurs cœurs, ce que le navigateur gère mal.

## 1. Fabriquer les fichiers
```bash
tools/package_release.sh
```
Résultat dans `build/release/` : `ChMickair-mac-<date>.zip` et `ChMickair-windows-<date>.zip`.

## 2. Créer la page (à faire par vous)
1. Créer un compte sur itch.io (gratuit). Claude ne crée pas de compte et ne saisit pas de mot de passe.
2. Tableau de bord → **Create new project**.
   - *Kind of project* : **Downloadable**.
   - *Pricing* : **No payments** (ou « $0 or donate »).
   - *Uploads* : envoyer les deux .zip, cocher **macOS** pour l'un et **Windows** pour l'autre.
3. *Visibility & access* : **Restricted** (ou Draft) → onglet **Secret URL** : c'est le lien à partager.
4. Coller le texte de présentation ci-dessous.

## 3. Texte de la page (FR)
**Ch'Mickair — Hike & Fly**
Simulateur de vol libre en parapente : marchez jusqu'au décollage, gonflez la voile, décollez et exploitez thermiques et vent de pente dans la Vallée du Mickair.

- Physique de voile réaliste (fermetures, spirales, décrochage), météo simulée, bulletin de vol.
- Gammes de voiles Niko, Piej, Nanard (parakite) et Ch'Mick (acro), boutique, sac et matériel.
- Clavier et souris ou manette. Français, English, Español.

**Installation**
- *Mac* : dézippez, glissez ChMickair dans Applications. Première ouverture : **clic droit → Ouvrir → Ouvrir** (l'app n'est pas signée par Apple). Si macOS bloque encore : Réglages Système → Confidentialité et sécurité → « Ouvrir quand même ».
- *Windows* : dézippez tout le dossier, lancez **ChMickair.exe**. Si Windows affiche « Windows a protégé votre ordinateur » : **Informations complémentaires → Exécuter quand même** (l'app n'est pas signée).

Configuration conseillée : Mac Apple Silicon ou PC avec carte graphique dédiée, 8 Go de mémoire.

## Pourquoi « non signée »
Signer l'app coûte 99 $/an chez Apple et un certificat payant sous Windows : hors budget (0 €). Les avertissements à la première ouverture sont normaux.

## 4. Version et captures (v1.0)
- Écran titre au lancement : **Continuer** (lieu et pièces, si une progression existe), **Nouvelle partie**, **Réglages**, **Crédits**, **Quitter**. Langue FR, EN, ES ; en bas à droite, « v1.0 · date de build ».
- Le menu de jeu (Échap) propose **Retour au titre** (la progression est sauvegardée avant).
- Chargement : la barre n'atteint 100 % que lorsque la vallée est prête ; une astuce reste affichée 3 s au minimum.
- Captures : `docs/captures/menu/v20_titre_*.png` (titre FR et ES, avec et sans progression, réglages, crédits, « Recommencer », transition), `v20_chargement.png` (chargement) et `v20_menu_jeu_pied.png` (menu Échap).
