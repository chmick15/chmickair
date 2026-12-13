using UnityEngine;
using UnityEngine.UI;

// Grille de contrôle (lot V33) : une trame de 8 px de référence (traits or tous les 32 px) superposée à chaque canevas racine, pour les captures
// d'éditeur. Elle est centrée sur le canevas (référence 1600 × 896), comme le vérificateur (V33SpacingAudit). Activée seulement pendant
// les captures « grille » : jamais dans le jeu.
namespace ChMickair.EditorTools
{
    public static class V33GridOverlay
    {
        const string Name = "Grille 8 px (contrôle)";
        static Texture2D _tex;

        /// <summary>Affiche (`on`) ou retire la trame sur chaque canevas racine actif.</summary>
        public static void Set(bool on)
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                var existing = c.transform.Find(Name);
                if (!on)
                {
                    if (existing != null) Object.DestroyImmediate(existing.gameObject);
                    continue;
                }
                if (existing != null) continue;
                if (c.transform as RectTransform == null) continue;
                var go = new GameObject(Name, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(c.transform, false);
                // Trame de la référence 1600 × 896, centrée sur le canevas : même repère que le vérificateur.
                var r = (RectTransform)go.transform;
                r.anchorMin = new Vector2(0.5f, 0.5f);
                r.anchorMax = new Vector2(0.5f, 0.5f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(ChMickair.Sim.Hud.UiGrid.RefWidth, ChMickair.Sim.Hud.UiGrid.RefHeight);
                var img = go.GetComponent<RawImage>();
                img.texture = Texture();
                img.raycastTarget = false;
                // Un tour de texture = 32 px de référence (4 mailles de 8) : width / 32 et height / 32 tours sur le canevas.
                img.uvRect = new Rect(0f, 0f, ChMickair.Sim.Hud.UiGrid.RefWidth / 32f, ChMickair.Sim.Hud.UiGrid.RefHeight / 32f);
                go.transform.SetAsLastSibling();
            }
        }

        // Texture 32 × 32 (1 texel = 1 px de référence) : traits fins tous les 8 px, plus marqués tous les 32 px.
        static Texture2D Texture()
        {
            if (_tex != null) return _tex;
            _tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var minor = new Color(0.2f, 0.95f, 1f, 0.30f);
            var major = new Color(1f, 0.85f, 0.2f, 0.55f);
            var clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    Color c = clear;
                    if (x % 8 == 0 || y % 8 == 0) c = minor;
                    if (x == 0 || y == 0) c = major;
                    _tex.SetPixel(x, y, c);
                }
            _tex.Apply();
            return _tex;
        }
    }
}
