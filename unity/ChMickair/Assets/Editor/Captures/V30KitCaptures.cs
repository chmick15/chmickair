using System;
using System.IO;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

// Démonstration du kit commun (refonte UI/UX, phase 1) : chaque composant de Ch'Mickair.Game.UI.Kit, en clavier et en manette,
// à 1280 × 720 et 1920 × 1080. Scène vide, sans HUD ni menu : seule la galerie est rendue.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V30KitCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V30KitCaptures
    {
        public static void Run()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/ui_kit"));
            Directory.CreateDirectory(dir);
            var sets = new[] { new[] { 1280, 720 }, new[] { 1920, 1080 } };
            foreach (var set in sets)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("CameraKit");
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.10f, 0.14f, 0.13f, 1f);
                cam.transform.position = new Vector3(0f, 0f, -10f);
                var canvas = Build(cam);
                Loc.SetPadMode(false);
                Loc.RefreshKeyLabels();
                Shot(cam, dir, "kit_clavier", set[0], set[1]);
                Loc.SetPadMode(true);
                Canvas.ForceUpdateCanvases();
                Shot(cam, dir, "kit_manette", set[0], set[1]);
                Loc.SetPadMode(false);
                UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
            Debug.Log("[Ch'Mickair] Captures kit UI → " + dir);
        }

        static Canvas Build(Camera cam)
        {
            var go = new GameObject("KitCanvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0f;
            var root = (RectTransform)go.transform;
            var fond = UiKit.Box(root, "Fond", new Color(0.10f, 0.14f, 0.13f, 1f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Stretch(fond.rectTransform);
            var tl = UiKit.TopLeft;

            // Titres et textes : cinq tailles.
            Widgets.Text(root, "Display", "Ch'Mickair : Display", TextSize.Display, tl, tl, new Vector2(40, -20), new Vector2(700, 46));
            Widgets.Text(root, "Titre", "Titre d'écran", TextSize.Title, tl, tl, new Vector2(40, -70), new Vector2(600, 34));
            Widgets.Heading(root, "Titre de section", tl, tl, new Vector2(40, -110), 520, true);
            Widgets.Text(root, "Corps", "Texte courant : décoller, freiner, poser.", TextSize.Body, tl, tl, new Vector2(40, -146), new Vector2(560, 24));
            Widgets.Text(root, "Legende", "Légende : aide et pied de page", TextSize.Caption, tl, tl, new Vector2(40, -174), new Vector2(560, 20));

            // Boutons : normal, primaire, danger, discret, désactivé ; focus = le premier (clavier).
            var b1 = Widgets.Button(root, "Normal", Role.Normal, tl, tl, new Vector2(40, -210), new Vector2(170, 40), null);
            Widgets.Button(root, "Primaire", Role.Primary, tl, tl, new Vector2(224, -210), new Vector2(170, 40), null);
            Widgets.Button(root, "Quitter", Role.Danger, tl, tl, new Vector2(408, -210), new Vector2(170, 40), null);
            Widgets.Button(root, "Discret", Role.Ghost, tl, tl, new Vector2(592, -210), new Vector2(170, 40), null);
            var off = Widgets.Button(root, "Désactivé", Role.Normal, tl, tl, new Vector2(776, -210), new Vector2(170, 40), null);
            off.interactable = false;
            UiKit.SetFocus(b1, true);

            // Onglets : six, le troisième est choisi.
            string[] tabs = { "Aller à…", "Défis", "Équipement", "Météo", "Pilotage", "Réglages" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var t = Widgets.Button(root, tabs[i], Role.Normal, tl, tl, new Vector2(40 + i * 150, -272), new Vector2(140, 40), null);
                Widgets.ToggleStyle(t, i == 2);
            }

            // Lignes de liste : une sélectionnée.
            for (int i = 0; i < 3; i++)
                Widgets.ListRow(root, "Ligne " + (i + 1) + " : Décollage des Alpages — 1250 m", i == 1, tl, tl,
                                new Vector2(40, -332 - i * 46), new Vector2(520, 38), null);

            // Cartes : information, alerte, objectif.
            Widgets.Card(root, "Carte info", "Décollage atteint", "Étale la voile face au vent, puis freine.",
                         Tone.Info, tl, tl, new Vector2(600, -332), new Vector2(330, 110));
            Widgets.Card(root, "Carte alerte", "Chute rapide", "Le vario passe sous le seuil : remonte.",
                         Tone.Alert, tl, tl, new Vector2(600, -452), new Vector2(330, 110));
            Widgets.Card(root, "Carte objectif", "Mission", "Pose-toi au centre de la cible.",
                         Tone.Objective, tl, tl, new Vector2(600, -572), new Vector2(330, 110));

            // Jauges : vario (succès), freins (alerte), énergie (info).
            var g1 = Widgets.GaugeBar(root, "Jauge succès", tl, tl, new Vector2(40, -560), new Vector2(360, 18));
            g1.Set(0.3f, Tone.Success);
            var g2 = Widgets.GaugeBar(root, "Jauge alerte", tl, tl, new Vector2(40, -596), new Vector2(360, 18));
            g2.Set(0.75f, Tone.Alert);
            var g3 = Widgets.GaugeBar(root, "Jauge info", tl, tl, new Vector2(40, -632), new Vector2(360, 18));
            g3.Set(1f, Tone.Info);

            // Badges.
            Widgets.Badge(root, "Badge nouveau", "NOUVEAU", Tone.Info, tl, tl, new Vector2(40, -676), 110);
            Widgets.Badge(root, "Badge atteint", "ATTEINT", Tone.Success, tl, tl, new Vector2(164, -676), 100);
            Widgets.Badge(root, "Badge danger", "CHUTE", Tone.Alert, tl, tl, new Vector2(278, -676), 90);
            Widgets.Badge(root, "Badge objectif", "OBJECTIF", Tone.Objective, tl, tl, new Vector2(382, -676), 110);

            // Infobulles de touche : touche clavier ou pastille manette selon le périphérique actif.
            KeyHint.Create(root, "Touche décoller", 'e', "KIT_ACT_LAUNCH", tl, tl, new Vector2(600, -700), 260);
            KeyHint.Create(root, "Touche menu", 'm', "KIT_ACT_MAP", tl, tl, new Vector2(600, -740), 260);
            // Lot 0 : panneau titré, cartes de liste à vignette, jeu d'icônes.
            Widgets.Panel(root, "Panneau titré", tl, tl, new Vector2(1150, -40), new Vector2(400, 150), Tone.Info, "Panneau titré");
            Widgets.Text(root, "Texte panneau", "Titre doré, filet d'accent, texte courant.", TextSize.Body, tl, tl,
                         new Vector2(1170, -110), new Vector2(360, 24));
            Widgets.ListCard(root, "Décollage des Alpages", "1250 m d'alt.", "Prochain", IconKind.Takeoff, UiKit.Cyan, false, tl, tl,
                             new Vector2(1150, -210), new Vector2(400, 52), null);
            Widgets.ListCard(root, "École de vol libre", "682 m d'alt.", null, IconKind.School, new Color(0.92f, 0.92f, 0.9f, 1f), true, tl, tl,
                             new Vector2(1150, -268), new Vector2(400, 52), null);
            Widgets.ListCard(root, "Compétitions", "Salle de la vallée", "Épreuve", IconKind.Trophy, UiTheme.ToneInfo, false, tl, tl,
                             new Vector2(1150, -326), new Vector2(400, 52), null);
            var kinds = (IconKind[])Enum.GetValues(typeof(IconKind));
            for (int i = 0; i < kinds.Length; i++)
                Widgets.Icon(root, kinds[i], UiTheme.TextPrimary, tl, tl, new Vector2(1150 + (i % 8) * 50, -420 - (i / 8) * 50),
                             new Vector2(36, 36));
            return canvas;
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + "__" + w + "x" + h + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
