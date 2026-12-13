using UnityEngine;
using UnityEngine.UI;

// Colonne auto-dimensionnée sur la grille de 8 px (lot V33) : une colonne (VerticalLayoutGroup) dont la hauteur vient de
// ses enfants (texte, cartes) sort de la grille, car la hauteur d'un texte n'est pas un multiple de 8. Ce composant
// donne à chaque enfant une hauteur préférée arrondie au multiple de 8 supérieur ; avec un padding et un espacement
// multiples de 8, la colonne reste elle aussi sur la grille. Ne touche qu'aux enfants (pas de boucle : une fois arrondie,
// la hauteur ne change plus).
namespace ChMickair.Game.UI.Kit
{
    public sealed class GridFit : MonoBehaviour
    {
        // V33-ECOLE-FLUX : hauteur préférée d'origine de chaque élément que GridFit a modifié (-1 : aucune). Avant, la hauteur
        // arrondie restait collée : un enfant ne rétrécissait plus (fenêtre de l'école après le menu : 200 px de vide sous
        // « Retour », texte d'une ligne qui gardait la hauteur de deux). On repart maintenant de la hauteur naturelle.
        readonly System.Collections.Generic.Dictionary<LayoutElement, float> _origin =
            new System.Collections.Generic.Dictionary<LayoutElement, float>();
        static readonly System.Collections.Generic.List<ILayoutElement> Elements = new System.Collections.Generic.List<ILayoutElement>();

        void LateUpdate()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var c = transform.GetChild(i) as RectTransform;
                if (c == null || !c.gameObject.activeSelf) continue;
                var le = c.GetComponent<LayoutElement>();
                float h = Natural(c, le);
                if (h <= 0.5f) continue;
                float h8 = Mathf.Ceil(h / 8f - 0.001f) * 8f;
                if (le == null)
                {
                    if (Mathf.Abs(c.rect.height - h8) < 0.5f) continue;
                    le = c.gameObject.AddComponent<LayoutElement>();
                }
                if (Mathf.Abs(le.preferredHeight - h8) < 0.5f) continue;
                if (!_origin.ContainsKey(le)) _origin[le] = le.preferredHeight;
                le.preferredHeight = h8;
            }
        }

        /// <summary>Hauteur naturelle d'un enfant : la hauteur préférée fixée par l'écran (avant arrondi), sinon la plus grande
        /// hauteur préférée de ses éléments de mise en page (texte, colonne), au moins sa hauteur minimale ; à défaut, sa hauteur.</summary>
        float Natural(RectTransform c, LayoutElement le)
        {
            float origin = -1f;
            if (le != null) origin = _origin.TryGetValue(le, out var o) ? o : le.preferredHeight;
            if (origin > 0.5f) return origin;
            float h = le != null ? le.minHeight : 0f;
            Elements.Clear();
            c.GetComponents(Elements);
            bool any = false;
            foreach (var e in Elements)
            {
                if (e is LayoutElement || e is Graphic && !(e is TMPro.TMP_Text)) continue;
                any = true;
                h = Mathf.Max(h, e.preferredHeight);
            }
            return any || h > 0.5f ? h : c.rect.height;
        }
    }
}
