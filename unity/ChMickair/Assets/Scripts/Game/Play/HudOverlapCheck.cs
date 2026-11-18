using System.Collections.Generic;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Contrôle des chevauchements du HUD (v25, exigence client « aucun chevauchement d'éléments »). Les éléments visibles du HUD
// sont enregistrés par PlayHud ; ici on calcule leurs rectangles dans le repère du canevas (haut à gauche) et on compare les
// paires (calcul pur : HudLayout).
//  - les points sont ramenés dans le repère du canevas racine du HUD (même échelle que la mise en page) ;
//  - un texte TMP se mesure à sa taille préférée, alignée comme le texte et bornée par son cadre (une étiquette large compte
//    pour son texte) ; un cadre sans texte se mesure à son rectangle ; un élément inactif, sans texte ou masqué par fondu est ignoré.
// Journal : « [HUD] chevauchement : A × B ». PlayHud.HudOverlapCount renvoie le nombre de paires (0 attendu) ; en éditeur,
// le contrôle tourne chaque seconde et ne journalise qu'une fois chaque paire.
namespace ChMickair.Game.Play
{
    public static class HudOverlapCheck
    {
                static readonly Vector3[] Corners = new Vector3[4];
        static readonly HashSet<string> Logged = new HashSet<string>();

        /// <summary>Point monde → repère du canevas racine du HUD (haut à gauche, unités du canevas). Les recouvrements ne
        /// dépendent pas de l'échelle du canevas : pas de normalisation (elle faussait les boîtes quand le canevas n'avait
        /// pas encore reçu son échelle).</summary>
        static Vector2 ToRef(Vector3 world, RectTransform root)
        {
            Vector3 l = root.InverseTransformPoint(world);
            return new Vector2(l.x - root.rect.xMin, root.rect.height - (l.y - root.rect.yMin));
        }

        /// <summary>Boîte de référence d'un élément. False si inactif, vide ou masqué.</summary>
        public static bool TryBox(RectTransform rt, RectTransform root, out HudBox box)
        {
            box = default;
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;
            // Composant désactivé (ex. bandeau radio masqué par enabled = false) : rien n'est affiché.
            var gr = rt.GetComponent<Graphic>();
            if (gr != null && !gr.enabled) return false;
            var group = rt.GetComponent<CanvasGroup>();
            if (group != null && group.alpha <= 0f) return false;   // masqué par fondu (confirmation de sauvegarde)
            // Non visible : couleur transparente (un bandeau qui se referme ne compte pas).
            var img = rt.GetComponent<Image>();
            if (img != null && img.color.a <= 0.01f) return false;
            var txt = rt.GetComponent<TMP_Text>();
            if (txt != null && txt.color.a <= 0.01f) return false;
            float x0, x1, y0, y1;
            var tmp = rt.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                if (string.IsNullOrEmpty(tmp.text)) return false;
                Vector2 pref = tmp.GetPreferredValues();
                Rect r = rt.rect;
                string al = tmp.alignment.ToString();
                float pw = Mathf.Min(pref.x, r.width), ph = Mathf.Min(pref.y, r.height);
                float lx0, ly0;
                if (al == "Left" || al.EndsWith("Left")) lx0 = r.xMin;
                else if (al == "Right" || al.EndsWith("Right")) lx0 = r.xMax - pw;
                else lx0 = r.center.x - pw * 0.5f;
                if (al == "Top" || al.StartsWith("Top")) ly0 = r.yMax - ph;
                else if (al == "Bottom" || al.StartsWith("Bottom")) ly0 = r.yMin;
                else ly0 = r.center.y - ph * 0.5f;
                // Quatre coins du texte, en monde, puis en référence.
                Vector3 a = rt.TransformPoint(new Vector3(lx0, ly0, 0f)), b = rt.TransformPoint(new Vector3(lx0 + pw, ly0 + ph, 0f));
                Vector2 pa = ToRef(a, root), pb = ToRef(b, root);
                x0 = Mathf.Min(pa.x, pb.x); x1 = Mathf.Max(pa.x, pb.x);
                y0 = Mathf.Min(pa.y, pb.y); y1 = Mathf.Max(pa.y, pb.y);
            }
            else
            {
                rt.GetWorldCorners(Corners);
                Vector2 c0 = ToRef(Corners[0], root), c2 = ToRef(Corners[2], root);
                x0 = Mathf.Min(c0.x, c2.x); x1 = Mathf.Max(c0.x, c2.x);
                y0 = Mathf.Min(c0.y, c2.y); y1 = Mathf.Max(c0.y, c2.y);
            }
            box = new HudBox(x0, y0, x1 - x0, y1 - y0);
            return !box.Empty;
        }

        static string Describe(List<(string, HudBox)> items, string name)
        {
            foreach (var it in items)
                if (it.Item1 == name) return "[" + it.Item2.X.ToString("0") + "," + it.Item2.Y.ToString("0") + " " + it.Item2.W.ToString("0") + "×" + it.Item2.H.ToString("0") + "]";
            return "";
        }

        /// <summary>Compte les paires qui se recouvrent parmi les éléments enregistrés. `onlyNew` : ne journalise qu'une fois
        /// chaque paire (contrôle en continu). Renvoie le nombre de paires.</summary>
        public static int Check(IList<(string Name, RectTransform Rt)> blocks, RectTransform root, string tag, bool onlyNew)
        {
            Canvas.ForceUpdateCanvases();   // tailles et échelle du canevas à jour avant la mesure
            var items = new List<(string, HudBox)>();
            foreach (var blk in blocks)
                if (TryBox(blk.Rt, root, out var box)) items.Add((blk.Name, box));
            var pairs = HudLayout.FindOverlaps(items);
            foreach (var p in pairs)
            {
                if (onlyNew && !Logged.Add(p.A + "|" + p.B)) continue;
                Debug.Log("[HUD] chevauchement : " + p.A + " × " + p.B + " (" + tag + ") " + Describe(items, p.A) + " / " + Describe(items, p.B));
            }
            Debug.Log("[HUD] contrôle " + tag + " : " + pairs.Count + " chevauchement(s), " + items.Count + " élément(s) visible(s)");
            return pairs.Count;
        }
    }
}
