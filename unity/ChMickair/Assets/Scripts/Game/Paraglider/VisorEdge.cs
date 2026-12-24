using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.UI;

// Bord du casque (ou monture des lunettes) à la limite du champ, en vue pilote (lot 4). Flou et sombre, comme tout objet à quelques centimètres des yeux : on le devine
// sans le regarder. Il bouge d'un rien avec les mouvements de la tête. Sous le HUD, qui reste entièrement lisible.
namespace ChMickair.Game.Glider
{
    public sealed class VisorEdge : MonoBehaviour
    {
        FirstPersonView _fp;
        Canvas _canvas;
        RawImage _img;
        Texture2D _helmet, _glasses;

        public static VisorEdge Attach(FirstPersonView fp)
        {
            var v = fp.gameObject.GetComponent<VisorEdge>();
            if (v == null) v = fp.gameObject.AddComponent<VisorEdge>();
            v._fp = fp;
            return v;
        }

        void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
            if (_helmet != null) Destroy(_helmet);
            if (_glasses != null) Destroy(_glasses);
        }

        void LateUpdate() => Refresh();

        public void Refresh()
        {
            bool on = _fp != null && _fp.isActiveAndEnabled && GameSettings.VisorEdge && _fp.Target != null && !_fp.Target.Pose.WingLaidOut;
            if (!on) { if (_canvas != null && _canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(false); return; }
            if (_canvas == null) Build();
            if (!_canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(true);
            bool glasses = GearLoadout.HasSunglasses(PlayerInventory.Shared);
            var tex = glasses ? (_glasses != null ? _glasses : _glasses = Make(true)) : (_helmet != null ? _helmet : _helmet = Make(false));
            if (_img.texture != tex) _img.texture = tex;
            // La tête bouge dans le casque de quelques millimètres : le bord se déplace un peu, à l'opposé.
            var h = _fp.Head;
            var rt = _img.rectTransform;
            rt.anchoredPosition = new Vector2(Mathf.Clamp(-h.Offset.X * 260f, -10f, 10f), Mathf.Clamp(-h.Offset.Y * 320f, -14f, 14f));
        }

        /// <summary>Films : la couche passe par la caméra donnée (une image filmée ne contient pas les couches d'écran) ; null : retour à l'écran.</summary>
        public void FilmWith(Camera cam)
        {
            Refresh();
            if (_canvas == null) return;
            _canvas.renderMode = cam != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = cam;
            if (cam != null) { _canvas.planeDistance = cam.nearClipPlane + 0.002f; Canvas.ForceUpdateCanvases(); }
        }

        void Build()
        {
            var go = new GameObject("Bord du casque");
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = -50;   // sous le HUD
            var im = new GameObject("Image");
            im.transform.SetParent(go.transform, false);
            _img = im.AddComponent<RawImage>();
            _img.raycastTarget = false;
            var rt = _img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-24f, -24f); rt.offsetMax = new Vector2(24f, 24f);   // déborde : ses petits mouvements ne découvrent pas le bord de l'écran
        }

        /// <summary>Dessin du bord : arc du casque en haut, retombant sur les côtés ; lunettes : monture plus fine tout autour, plus présente aux tempes.</summary>
        static Texture2D Make(bool glasses)
        {
            const int w = 320, h = 180;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;          // v : 0 en bas, 1 en haut
                float au = Mathf.Abs(u);
                float a;
                if (glasses)
                {
                    float top = Edge(1f - v, 0.030f + 0.030f * au * au, 0.045f), side = Edge((1f - au) * 0.5f, 0.012f, 0.040f), low = Edge(v, 0.015f * au, 0.050f) * au;
                    a = Mathf.Max(0.62f * top, Mathf.Max(0.60f * side, 0.35f * low));
                }
                else
                {
                    float top = Edge(1f - v, 0.028f + 0.075f * Mathf.Pow(au, 2.6f), 0.070f), side = Edge((1f - au) * 0.5f, 0.004f, 0.045f) * Mathf.SmoothStep(0f, 1f, (v - 0.15f) / 0.6f);
                    a = Mathf.Max(0.70f * top, 0.45f * side);
                }
                px[y * w + x] = new Color32(9, 10, 12, (byte)(Mathf.Clamp01(a) * 255f));
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = glasses ? "BordLunettes" : "BordCasque", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>1 au bord, 0 à l'intérieur : `d` distance au bord, `full` largeur pleine, `blur` largeur du flou.</summary>
        static float Edge(float d, float full, float blur) { float k = Mathf.Clamp01((d - full) / blur); return 1f - k * k * (3f - 2f * k); }
    }
}
