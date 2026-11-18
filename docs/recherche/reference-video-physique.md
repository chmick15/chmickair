# Référence : vidéo « Paragliding simulator in progress » (physique)

> Source : youtube.com/watch?v=UxqJnQ93LpU (GabriGlider, 40 s), analysée le 13/11/2026 image par image (t = 2, 8, 14, 20, 24, 28, 32, 37 s), plus les captures 9 à 12 fournies par le client. Résumé ; rien n'est repris.

## Ce que montre la vidéo
- **Voile souple** : la voile n'est pas un bloc rigide ; elle est faite de nombreuses cellules reliées, son arc se déforme en continu (aplatissement en virage, extrémités qui « travaillent », torsion), et elle peut se replier partiellement (t = 37 s : voile tordue/repliée sur elle-même, puis qui se regonfle).
- **Suspentage complet** : toutes les suspentes sont tracées individuellement, en cascades, colorées par rangée ; elles restent tendues sous charge et se détendent quand la voile se replie.
- **Dynamique pendulaire marquée** : en virage serré, la voile s'incline très fortement (60-90°, t = 14-20 s) et le pilote est projeté vers l'extérieur par la force centrifuge ; à la ressource, il revient sous la voile en se balançant (t = 28-32 s) — wingovers, virages engagés.
- **Ombre de la voile** au sol (t = 24 s) : la voile projette une grande ombre réaliste.
- **Repères** : sol gris-vert quadrillé (scène de test), pas de décor : la vidéo sert à montrer la physique.

## Captures du client (9 à 12)
- 9 : au sol, voile bleue partiellement gonflée, couchée sur l'herbe en arc, suspentes tendues vers le pilote debout qui tient les élévateurs — **gestion de voile au sol** (la voile se déforme au contact du sol, sans « crash »).
- 10 : 1re personne, voile au-dessus, suspentes colorées fines, élévateurs.
- 11, 12 : 1re personne, **mains gantées hautes** tenant les poignées accrochées aux élévateurs, élévateurs détaillés (sangles, maillons, poulies, étiquettes rouges).

## Exigences pour Ch'Mickair
1. Rendu de voile **déformable** : couche visuelle « tissu » (masses-ressorts par cellule + suspentes en contraintes) pilotée par la simulation de vol, qui se plie, se tord, se dégonfle et **se déforme au contact du sol** au lieu de provoquer un crash.
2. Physique : virages et spirale conformes à une EN-B (inclinaison forte possible, pilote projeté vers l'extérieur, sortie avec ressource), wingovers possibles.
3. Au sol : si la voile touche le sol, pas de crash (elle se déforme) ; si on touche le sol en vol avec assez de vitesse et la voile au-dessus, on peut **redécoller** ; sinon la voile retombe et on peut la ranger.
4. Ombre de la voile au sol.
