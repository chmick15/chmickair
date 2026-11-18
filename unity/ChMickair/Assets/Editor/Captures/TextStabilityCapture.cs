using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Sim;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Contrôle de stabilité des textes du HUD : pour trois situations (à pied immobile, à pied en marche,
// en vol), enregistre 30 images consécutives du même `Frame` que le jeu et, pour chaque TextMesh Pro
// visible du canevas « PlayCanvas », sa boîte à l'écran (en pixels 1600×900), son texte, sa
// largeur préférée et son ancrage. Puis compare d'une image à l'autre :
//  - « tremble » : la boîte bouge alors que le texte est identique (instabilité pure) ;
//  - « bouge avec la valeur » : le texte change et son point d'ancrage (gauche, droite ou centre
//    selon l'alignement) se déplace.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.TextStabilityCapture.Run -captureDir <dossier>
// Écrit <dossier>/stabilite_<scénario>.csv (une ligne par texte et par image) et imprime le résumé.
namespace ChMickair.EditorTools
{
    public static class TextStabilityCapture
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;
        const int FrameCount = 30;
        const float TrembleTol = 0.05f;   // px : en dessous, c'est du bruit numérique
        const float AnchorTol = 0.5f;     // px : déplacement du point d'ancrage quand la valeur change

        struct Item
        {
            public string Path, Text, Align;
            public float MinX, MaxX, MinY, MaxY;   // boîte du texte, pixels écran (origine en bas à gauche)
            public float PrefW, RectX, RectY, RectW, RectH;
        }

        sealed class Stat
        {
            public int Tremble, Changes, AnchorMoves;
            public float TrembleMax, AnchorMax;
            public string Align = "";
        }

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/stabilite";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var cam = boot.Cam;
            Debug.Log("[Ch'Mickair] Contrôle de stabilité des textes → " + dir);

            // 1. À pied, immobile (la caméra ne bouge pas).
            Frames(boot, 1.0f, new PlayInput());
            var a = Sequence(boot, cam, new PlayInput());
            Report(cam, dir, "marche_immobile", a);

            // 2. À pied, en marche avant (la caméra suit le randonneur).
            Frames(boot, 1.0f, new PlayInput { Move = new Vector2(0f, 1f) });
            var b = Sequence(boot, cam, new PlayInput { Move = new Vector2(0f, 1f) });
            Report(cam, dir, "marche_en_avancant", b);

            // 3. Décollage, gonflage, vol (comme PlayCaptures), puis 30 images en vol droit et en virage.
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 1.0f, new PlayInput());
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 7.0f, new PlayInput());
            var run = new PlayInput { Flight = new FlightInput { MoveForward = 1f, SpeedbarKey = true } };
            float t = 0f;
            while (boot.Parapente.CurrentState != Paraglider.State.Flying && t < 40f)
            {
                Frames(boot, 0.5f, run);
                t += 0.5f;
            }
            Frames(boot, 4.0f, new PlayInput());
            var c = Sequence(boot, cam, new PlayInput());
            Report(cam, dir, "vol_droit", c);

            var brake = new PlayInput { Flight = new FlightInput { BrakeLeftKey = true } };
            Frames(boot, 1.0f, brake);
            var d = Sequence(boot, cam, brake);
            Report(cam, dir, "vol_virage", d);
            Debug.Log("[Ch'Mickair] Contrôle de stabilité terminé.");
        }

        // ------------------------------------------------------------------
        // Enregistrement
        // ------------------------------------------------------------------


        static List<List<Item>> Sequence(ValleyBootstrap boot, Camera cam, PlayInput input)
        {
            var frames = new List<List<Item>>();
            var root = GameObject.Find("PlayCanvas");
            // Le canevas « Screen Space – Camera » se recale sur la caméra quand la caméra est rendue
            // (comme en jeu, à chaque image) : on rend donc la caméra avant chaque mesure.
            for (int i = 0; i < FrameCount; i++)
            {
                boot.Frame(Dt, input);
                frames.Add(Snap(cam, root.transform));
            }
            return frames;
        }

        static List<Item> Snap(Camera mainCam, Transform root)
        {
            Canvas.ForceUpdateCanvases();
            // Canevas en superposition d'écran : les points sont déjà en pixels d'écran (pas de caméra).
            var canvas = root.GetComponent<Canvas>();
            bool overlay = canvas.renderMode == RenderMode.ScreenSpaceOverlay;
            var cam = overlay ? null : (canvas.worldCamera ?? mainCam);
            var list = new List<Item>();
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
            {
                if (!t.isActiveAndEnabled) continue;
                t.ForceMeshUpdate();
                var item = new Item
                {
                    Path = PathOf(t.transform, root),
                    Text = t.text ?? "",
                    Align = AlignOf(t.alignment),
                    PrefW = t.preferredWidth,
                };
                var r = t.rectTransform;
                item.RectX = r.anchoredPosition.x;
                item.RectY = r.anchoredPosition.y;
                item.RectW = r.rect.width;
                item.RectH = r.rect.height;
                if (string.IsNullOrEmpty(item.Text))
                {
                    item.MinX = item.MaxX = item.MinY = item.MaxY = float.NaN;
                }
                else
                {
                    var b = t.textBounds;
                    Vector3 c = b.center, e = b.extents;
                    float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                    for (int k = 0; k < 8; k++)
                    {
                        var local = c + new Vector3((k & 1) == 0 ? -e.x : e.x, (k & 2) == 0 ? -e.y : e.y, (k & 4) == 0 ? -e.z : e.z);
                        var wp = t.transform.TransformPoint(local);
                        var s = cam == null ? wp : cam.WorldToScreenPoint(wp);
                        minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x);
                        minY = Mathf.Min(minY, s.y); maxY = Mathf.Max(maxY, s.y);
                    }
                    item.MinX = minX; item.MaxX = maxX; item.MinY = minY; item.MaxY = maxY;
                }
                list.Add(item);
            }
            return list;
        }

        // ------------------------------------------------------------------
        // Analyse et rapport
        // ------------------------------------------------------------------

        static void Report(Camera cam, string dir, string scenario, List<List<Item>> frames)
        {
            var csv = new StringBuilder();
            csv.AppendLine("image;chemin;texte;alignement;minX;maxX;minY;maxY;largeurPreferee;rectX;rectY;rectW;rectH");
            for (int i = 0; i < frames.Count; i++)
                foreach (var it in frames[i])
                    csv.AppendLine(string.Join(";", i, it.Path, Quote(it.Text), it.Align,
                        F(it.MinX), F(it.MaxX), F(it.MinY), F(it.MaxY), F(it.PrefW), F(it.RectX), F(it.RectY), F(it.RectW), F(it.RectH)));
            File.WriteAllText(Path.Combine(dir, "stabilite_" + scenario + ".csv"), csv.ToString(), Encoding.UTF8);

            var stats = new Dictionary<string, Stat>();
            for (int i = 1; i < frames.Count; i++)
            {
                var prevByPath = new Dictionary<string, Item>();
                foreach (var p in frames[i - 1]) prevByPath[p.Path] = p;
                foreach (var it in frames[i])
                {
                    if (!prevByPath.TryGetValue(it.Path, out var pv)) continue;
                    if (float.IsNaN(it.MinX) || float.IsNaN(pv.MinX)) continue;
                    if (!stats.TryGetValue(it.Path, out var st)) stats[it.Path] = st = new Stat { Align = it.Align };
                    float dL = Mathf.Abs(it.MinX - pv.MinX), dR = Mathf.Abs(it.MaxX - pv.MaxX);
                    float dC = Mathf.Abs((it.MinX + it.MaxX) * 0.5f - (pv.MinX + pv.MaxX) * 0.5f);
                    float dB = Mathf.Abs(it.MinY - pv.MinY), dT = Mathf.Abs(it.MaxY - pv.MaxY);
                    if (it.Text == pv.Text)
                    {
                        float m = Mathf.Max(Mathf.Max(dL, dR), Mathf.Max(dB, dT));
                        if (m > TrembleTol) { st.Tremble++; st.TrembleMax = Mathf.Max(st.TrembleMax, m); }
                    }
                    else
                    {
                        st.Changes++;
                        // Point d'ancrage selon l'alignement : ce qui ne doit pas bouger quand seule la valeur change.
                        float anchor = it.Align.StartsWith("Droite") ? dR : it.Align.StartsWith("Centre") ? dC : dL;
                        float vert = Mathf.Max(dB, dT);
                        float m = Mathf.Max(anchor, vert);
                        if (m > AnchorTol) { st.AnchorMoves++; st.AnchorMax = Mathf.Max(st.AnchorMax, m); }
                    }
                }
            }

            int tremblers = 0, movers = 0;
            var sb = new StringBuilder();
            sb.AppendLine("[Ch'Mickair] === Stabilité « " + scenario + " » (" + frames.Count + " images) ===");
            foreach (var kv in stats)
            {
                var s = kv.Value;
                if (s.Tremble > 0) tremblers++;
                if (s.AnchorMoves > 0) movers++;
                if (s.Tremble == 0 && s.AnchorMoves == 0) continue;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0} [{1}] : tremble {2} img (max {3:0.00} px) · valeur change {4} fois, ancrage bouge {5} fois (max {6:0.0} px)",
                    kv.Key, s.Align, s.Tremble, s.TrembleMax, s.Changes, s.AnchorMoves, s.AnchorMax));
            }
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  textes suivis : {0} · qui tremblent : {1} · qui bougent avec la valeur : {2}",
                stats.Count, tremblers, movers));
            Debug.Log(sb.ToString());
            Debug.Log("[Ch'Mickair] Canevas en superposition : mesures en pixels d'écran.");
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var p = t; p != null && p != root; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static string AlignOf(TextAlignmentOptions a)
        {
            switch (a)
            {
                case TextAlignmentOptions.Left:
                case TextAlignmentOptions.TopLeft:
                case TextAlignmentOptions.MidlineLeft:
                case TextAlignmentOptions.BottomLeft:
                case TextAlignmentOptions.CaplineLeft:
                case TextAlignmentOptions.BaselineLeft:
                    return "Gauche";
                case TextAlignmentOptions.Right:
                case TextAlignmentOptions.TopRight:
                case TextAlignmentOptions.MidlineRight:
                case TextAlignmentOptions.BottomRight:
                case TextAlignmentOptions.CaplineRight:
                case TextAlignmentOptions.BaselineRight:
                    return "Droite";
                default:
                    return "Centre";
            }
        }

        static string Quote(string s) => "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\n", " / ") + "\"";
        static string F(float v) => float.IsNaN(v) ? "" : v.ToString("0.000", CultureInfo.InvariantCulture);

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, input);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
