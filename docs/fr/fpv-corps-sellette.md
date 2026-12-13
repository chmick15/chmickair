# FPV retravaillé — nouveau corps du pilote adapté à la sellette (chantier 10)

> **Consigne du client (2026-12-10)** : « Il faut retravailler le FPV avec nouveau corps pour
> que cela soit cohérent et bien adapté à la sellette. »

## 1. État réel vérifié (ce qui existe)

- `FirstPersonView.cs` (`Game/Paraglider/`) : caméra aux yeux, `EyeOffset` ≈ recul 26 cm
  (élévateurs visibles en V, mains et cockpit dans le bas du cadre), inclinaison de cadrage
  +8° (`ViewTiltDownDeg`), FOV réglable 75–120° (`GameSettings.FirstPersonFov`), regard libre
  souris/stick, tête du pilote masquée (ombre seule), FOV marche rétabli en quittant la vue.
- Le corps visible en FPV aujourd'hui se limite aux **poings/mains** (« FP mains », banc
  `BodyCaptures`) posés dans le cadre — **pas de corps complet**, pas de postures.
- La sellette existe et est cadrée en 3ᵉ personne depuis la v23 (`GearPreview.GearShot.Harness`,
  airbag de dos + cocon) ; le pilote porte l'identité **JIMENA JULEZ** (chantier 7, tenue
  style Kim Possible) et la machine à états du pilote (chantier 7 § 4) définit
  couché → se relève → debout → prêt.

## 2. Problème (cohérence demandée par le client)

En FPV, le corps ne correspond pas à un pilote **assis dans sa sellette** : les mains
flottent, les jambes n'existent pas dans la position assise, la posture ne change pas selon
l'état du pilote (marche / suspendu / dorsal), et le cadrage ne suit pas l'appui réel dans
la sellette (dossier, cocon, airbag). Résultat : sensation d'incohérence entre ce qu'on voit
en 3ᵉ personne (pilote assis dans la sellette) et la 1ʳᵉ personne.

## 3. Nouveau corps FPV — spécification

**F1 — Postures du corps (socle)** : un corps de pilote complet visible en 1ʳᵉ personne avec
trois postures pilotées par la machine à états du chantier 7 :
- **Debout** (marche, préparation) : jambes libres, bras au repos ;
- **Assis dans la sellette** (en vol) : jambes pliées dans le cocon, bassin calé dans
  l'assise, cuisses visibles en bas du cadre, dorsale derrière (on « sent » la sellette) ;
- **Dorsal** (figures acro F4–F6 du chantier 9) : le cadre bascule avec la vraie assiette.
Transitions animées entre postures (assis ↔ debout au décollage/atterrissage), alignées sur
les événements `PilotDown/Recover/Ready` du chantier 7.

**F2 — Bras et commandes** : les mains saisissent les élévateurs/freins au décollage et en
vol ; les **poings bougent avec l'entrée de frein** (retour visuel direct : tirer = mains
montent, relâcher = mains descendent, symétrique/asymétrique par côté) ; accélérateur visible
au pied en marche de vitesse. C'est le retour d'information le plus important du FPV : on
VOIT ce qu'on pilote.

**F3 — Sellette dans le champ** : bas du cadre = cocon/cuisses, côtés = élévateurs en V,
avant-bas = petit cockpit/poches cohérent avec la sellette équipée (boutique, `GearPreview`).
Le vêtement visible (manches, gants noirs JIMENA JULEZ, pantalon cargo kaki) correspond à
l'équipement réellement porté (couleurs `GearPreview.Outfit`).

**F4 — Cadrage cohérent avec la sellette** : position des yeux recalée sur la posture assise
réelle de la sellette (tête au dossier, pas flottante) ; `EyeOffset` et `ViewTiltDownDeg`
revus à partir du nouveau corps (banc : « FP mains » encore dans le cadre, horizon visible,
élévateurs lisibles) ; vérifier le FOV 75–120° aux deux extrêmes.

**F5 — Perf et preuves** : le corps FPV = low-poly couleurs de tenue (budget 0 €, style
procédural existant), pas de squelette lourd — animator simple à 3 postures + blend bras.
Preuves : captures FPV debout/assis/dorsal, mains au neutre / frein tiré, dans
`docs/fr/preuves/` ; banc `BodyCaptures` réactualisé.

## 4. Effort et ordre

~1,5–2 j (F1 0,75 j, F2 0,5 j, F3–F4 0,5 j, F5 inclus). Dépend du **chantier 7** (états du
pilote, identité JIMENA JULEZ) et se coordonne avec le **chantier 9** (posture dorsale des
figures) ; la passe UI/UX du chantier 2 vérifie ensuite la lisibilité (rien ne masque le HUD).

## 5. Vérifications (faites à l'écriture)

- `FirstPersonView.cs` : `EyeOffset = (0, 0.05, −0.26)`, `ViewTiltDownDeg = 8°`, FOV via
  `GameSettings.FirstPersonFov` (75–120°, slider `MainMenu.cs:1779`), tête masquée en FPV
  (`SetHeadVisible(false)`), FOV marche 68°.
- Sellette cadrée v23 : `GearPreview.cs` (`GearShot.Harness`, airbag + cocon, yaw 140°,
  pitch 8°) ; tenue = couleurs `GearPreview.Outfit` (Jacket, Glove, Helmet, Pants…).
- Aucun corps FPV complet n'existe (seuls les poings) : tout est à créer, spécifié ci-dessus.
