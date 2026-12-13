using System.Collections.Generic;
using System.Linq;
using System.Text;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Vérificateur d'espacement (lot V33) : parcourt les canevas racines actifs et liste
//   1. les bords hors grille de 8 px (gauche, droite, bas, haut, mesurés depuis le centre du canevas, en px de référence) ;
//   2. les espacements entre frères hors de l'échelle 8 / 16 / 32 (écarts positifs de 128 px au plus, qui se lisent
//      comme un espacement et non comme une zone libre).
// Exceptions justifiées : les filets et bordures fines (nom contenant « filet »), les jauges en cours de remplissage
// (« Niveau »), les barres d'accent de 4 px (bordure de 1 à 4 px, voir UiTheme.AccentBar), et les fonds étirés sur tout
// leur parent (leurs bords sont ceux de l'écran). Les objets sans graphisme
// (conteneurs) ne sont pas audités sur leurs bords, seulement comme frères d'espacement.
// Usage : V33SpacingAudit.AuditAll() renvoie un rapport ; les captures l'écrivent à côté des images.
namespace ChMickair.EditorTools
{
    public static class V33SpacingAudit
    {
        public sealed class Result
        {
            public int Canvases, Objects, EdgeErrors, GapErrors;
            public readonly StringBuilder Lines = new StringBuilder();
            public override string ToString() =>
                $"canevas {Canvases}, objets audités {Objects}, bords hors grille {EdgeErrors}, espacements hors échelle {GapErrors}";
        }

        struct Box
        {
            public RectTransform Rt;
            public float X0, X1, Y0, Y1;
            public bool Visible;
            public string Path;
        }

        public static Result AuditAll()
        {
            var res = new Result();
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || !c.isActiveAndEnabled) continue;
                var root = c.transform as RectTransform;
                if (root == null) continue;
                res.Canvases++;
                AuditCanvas(root, res);
            }
            return res;
        }

        static void AuditCanvas(RectTransform root, Result res)
        {
            // Repère : centre du canevas, en px de référence. Les positions de l'interface sont écrites dans ce repère (UiKit.Place
            // pose les bords sur la grille depuis le rectangle de référence 1600 × 896 centré) : on mesure sans rééchelonner.
            float sx = 1f, sy = 1f;
            var kids = new List<Box>();
            Collect(root, root, sx, sy, kids, res, "");
            // Frères : écarts entre voisins qui se recouvrent sur l'autre axe.
            foreach (var group in kids.GroupBy(b => b.Rt.parent))
                CheckGaps(group.ToList(), res);
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            string sc = scaler != null ? $" échelle {scaler.scaleFactor:0.####}, référence {scaler.referenceResolution}" : "";
            res.Lines.AppendLine($"[{root.name}] rect {root.rect.width:0.###} x {root.rect.height:0.###}{sc}; " + res);
        }

        static void Collect(RectTransform rt, RectTransform root, float sx, float sy, List<Box> outList, Result res, string path)
        {
            for (int i = 0; i < rt.childCount; i++)
            {
                var ch = rt.GetChild(i) as RectTransform;
                if (ch == null || !ch.gameObject.activeInHierarchy) continue;
                if (IsHidden(ch)) continue;
                var corners = new Vector3[4];
                ch.GetWorldCorners(corners);
                var p0 = root.InverseTransformPoint(corners[0]);
                var p2 = root.InverseTransformPoint(corners[2]);
                var b = new Box
                {
                    Rt = ch,
                    X0 = Mathf.Min(p0.x, p2.x) * sx,
                    X1 = Mathf.Max(p0.x, p2.x) * sx,
                    Y0 = Mathf.Min(p0.y, p2.y) * sy,
                    Y1 = Mathf.Max(p0.y, p2.y) * sy,
                    Visible = HasGraphic(ch),
                    Path = path + "/" + ch.name,
                };
                res.Objects++;
                if (b.Visible && !Exempt(ch))
                {
                    foreach (var (label, v) in new[] { ("gauche", b.X0), ("droite", b.X1), ("bas", b.Y0), ("haut", b.Y1) })
                    {
                        if (!UiGrid.OnGrid(v))
                        {
                            res.EdgeErrors++;
                            res.Lines.AppendLine($"  bord {label} {v:0.0} : {b.Path}");
                        }
                    }
                }
                if (b.Visible) outList.Add(b);
                Collect(ch, root, sx, sy, outList, res, b.Path);
            }
        }

        static void CheckGaps(List<Box> sibs, Result res)
        {
            foreach (var a in sibs)
            {
                if (Exempt(a.Rt)) continue;
                // Voisin de droite qui se recouvre en hauteur, et voisin du dessous qui se recouvre en largeur.
                var right = sibs.Where(b => b.X0 >= a.X1 && b.X0 - a.X1 <= 128f && Overlap(a.Y0, a.Y1, b.Y0, b.Y1) && !Exempt(b.Rt))
                                .OrderBy(b => b.X0).FirstOrDefault();
                if (!string.IsNullOrEmpty(right.Path) && !IsScale(right.X0 - a.X1))
                {
                    res.GapErrors++;
                    res.Lines.AppendLine($"  écart horizontal {right.X0 - a.X1:0.0} : {a.Path} -> {right.Path}");
                }
                var below = sibs.Where(b => b.Y1 <= a.Y0 && a.Y0 - b.Y1 <= 128f && Overlap(a.X0, a.X1, b.X0, b.X1) && !Exempt(b.Rt))
                                .OrderByDescending(b => b.Y1).FirstOrDefault();
                if (!string.IsNullOrEmpty(below.Path) && !IsScale(a.Y0 - below.Y1))
                {
                    res.GapErrors++;
                    res.Lines.AppendLine($"  écart vertical {a.Y0 - below.Y1:0.0} : {below.Path} -> {a.Path}");
                }
            }
        }

        static bool IsScale(float gap) => gap <= 0.5f || UiGrid.IsScaleGap(gap);

        static bool Overlap(float a0, float a1, float b0, float b1) => Mathf.Min(a1, b1) - Mathf.Max(a0, b0) > 0.5f;

        static bool HasGraphic(Transform t) => t.GetComponent<Graphic>() != null;

        static bool Exempt(Transform t)
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("filet") || n.Contains("niveau") || n.Contains("accent") || n.Contains("grille")) return true;
            // Fonds et voiles étirés sur tout le parent : leurs bords sont ceux de l'écran, pas une mise en page.
            var rt = t as RectTransform;
            if (rt != null && rt.anchorMin != rt.anchorMax) return true;
            // Filets et bordures de 1 à 2 px (exception prévue par le cahier : bordures de 1-2 px) : leur écart n'est pas un espacement.
            if (rt != null && (rt.sizeDelta.x <= 2.5f || rt.sizeDelta.y <= 2.5f)) return true;
            // Cadrans et graduations (vario, boussole) : dessinés géométriquement, hors mise en page (exception justifiée).
            string path = PathOf(t);
            return path.Contains("/VarioEInk") || path.Contains("/Compas/Disque");
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        static bool IsHidden(RectTransform rt)
        {
            var cg = rt.GetComponentInParent<CanvasGroup>();
            return cg != null && cg.alpha <= 0.001f;
        }
    }
}
