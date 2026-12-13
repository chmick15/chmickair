using ChMickair.Game.Glider;
using ChMickair.Game.UI;
using TMPro;
using UnityEngine;

// Enseigne de la boutique : planche claire et texte sombre, lisible de loin. Le texte est « PARAPENTE · SHOP »,
// identique dans les trois langues (parapente se dit de même en français et en espagnol), donc posé une fois.
// La planche regarde vers −z (face avant du repère local, comme la façade des chalets).
namespace ChMickair.Game.Shop
{
    public static class ShopSign
    {
        public const string Text = "PARAPENTE · SHOP";

        /// <summary>Crée l'enseigne sous `parent` : planche de `size` (m, largeur × hauteur) en `localPos`, texte centré.
        /// Fonctionne hors jeu (captures, construction de la scène) comme en jeu.</summary>
        /// <summary>Lettrage seul (sans planche), sur une planche de bois déjà modelée : texte crème, centré, de `size` (m).
        /// Même mise à l'échelle que Build ; visible du côté où la planche regarde (local −z, ou +z après une rotation de 180°).</summary>
        public static GameObject Lettering(Transform parent, Vector3 localPos, Quaternion localRot, Vector2 size, string text, Color color)
        {
            var root = new GameObject("Lettrage");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;
            var tgo = new GameObject("Texte", typeof(RectTransform));
            tgo.transform.SetParent(root.transform, false);
            tgo.transform.localScale = Vector3.one * 0.01f;
            tgo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            var tmp = tgo.AddComponent<TextMeshPro>();
            tmp.font = UiKit.Font;
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 200f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(size.x * 100f * 0.9f, size.y * 100f * 0.8f);
            tmp.rectTransform.localRotation = Quaternion.identity;
            return root;
        }

        public static GameObject Build(Transform parent, Vector3 localPos, Quaternion localRot, Vector2 size, string text = Text)
        {
            var root = new GameObject("Enseigne");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;

            var board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            board.name = "Planche";
            board.transform.SetParent(root.transform, false);
            board.transform.localScale = new Vector3(size.x, size.y, 1f);
            board.transform.localPosition = Vector3.zero;
            var col = board.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            board.GetComponent<MeshRenderer>().sharedMaterial =
                GliderMaterials.Lit("ShopBoard", new Color(0.95f, 0.94f, 0.88f), 0.35f);

            var tgo = new GameObject("Texte", typeof(RectTransform));
            tgo.transform.SetParent(root.transform, false);
            // Texte en unités de 1 cm : taille de police et boîte en centimètres, mise à l'échelle 0,01.
            tgo.transform.localScale = Vector3.one * 0.01f;
            tgo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            var tmp = tgo.AddComponent<TextMeshPro>();
            tmp.font = UiKit.Font;
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.07f, 0.22f, 0.17f);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 200f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(size.x * 100f * 0.9f, size.y * 100f * 0.8f);
            tmp.rectTransform.localRotation = Quaternion.identity;
            return root;
        }
    }
}
