using UnityEngine;
using UnityEngine.Rendering.Universal;

// Image composée de la vallée et de l'interface, pour les captures d'éditeur.
// Le HUD est en superposition d'écran dans le jeu ; pour une image fixe, il est dessiné par une caméra
// placée à l'origine du monde (précision flottante exacte), dans sa propre texture, puis posé sur la scène.
// Le lissage SMAA et les effets de la caméra de jeu ne touchent que la scène.
namespace ChMickair.EditorTools
{
    public static class HudCapture
    {
        static Camera _hud;

        static Camera EnsureHud()
        {
            if (_hud != null) return _hud;
            var go = new GameObject("CaptureHUD");
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _hud = go.AddComponent<Camera>();
            _hud.fieldOfView = 68f;
            _hud.nearClipPlane = 0.05f;
            _hud.farClipPlane = 10f;
            _hud.clearFlags = CameraClearFlags.SolidColor;
            _hud.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _hud.cullingMask = LayerMask.GetMask("UI");
            _hud.depth = -10f;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            return _hud;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        /// <summary>Rend la scène par `cam` puis l'interface par la caméra d'origine ; renvoie la texture RGB.</summary>
        /// <summary>`postProcessing` : garde le post-traitement de la caméra (bloom, exposition : éblouissement du soleil).
        /// Faux par défaut, comme les autres captures.</summary>
        /// <summary>Appelé pendant la capture, canevas à la taille de l'image (contrôle des chevauchements du HUD).</summary>
        public static System.Action AfterLayout;

        public static Texture2D Frame(Camera cam, int w, int h, bool postProcessing = false)
        {
            // Toutes les interfaces en superposition d'écran (HUD, menus, fenêtres Hike & Fly…) sont
            // rendues par la caméra d'interface à l'origine, dans leur ordre d'affichage.
            var hud = EnsureHud();
            var canvases = new System.Collections.Generic.List<Canvas>();
            foreach (var c in Object.FindObjectsByType<Canvas>())
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.gameObject.activeInHierarchy) canvases.Add(c);
            foreach (var canvas in canvases)
            {
                SetLayer(canvas.transform, LayerMask.NameToLayer("UI"));
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = hud;
                canvas.planeDistance = 0.1f;
            }
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            var aa = data != null ? data.antialiasing : AntialiasingMode.None;
            bool pp = data != null && data.renderPostProcessing;
            if (data != null) { data.antialiasing = AntialiasingMode.None; if (!postProcessing) data.renderPostProcessing = false; }

            var scene = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var ui = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture;
            // Premier passage : TMP ajoute les glyphes à l'atlas et les envoie au GPU ; le second est l'image.
            for (int pass = 0; pass < 2; pass++)
            {
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = scene;
                cam.Render();
                cam.targetTexture = prevT;
                hud.targetTexture = ui;
                // v25 : contrôle des chevauchements mesuré dans le canevas de la capture (w × h), pas dans la fenêtre du
                // mode batch (640×480, 4:3), qui donnait des paires fausses.
                if (pass == 1)
                {
                    Canvas.ForceUpdateCanvases();
                    if (AfterLayout != null) AfterLayout();
                    else
                    {
                        var boot = Object.FindAnyObjectByType<ChMickair.Game.ValleyBootstrap>();
                        if (boot != null && boot.Hud != null) boot.Hud.HudOverlapCount("capture " + w + "x" + h);
                    }
                }
                hud.Render();
                hud.targetTexture = null;
            }

            // Composition : scène (opaque) puis interface (alpha), pixel à pixel.
            RenderTexture.active = scene;
            var sceneTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            sceneTex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = ui;
            var uiTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            uiTex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null;
            var sp = sceneTex.GetPixels32();
            var up = uiTex.GetPixels32();
            for (int k = 0; k < sp.Length; k++)
            {
                byte a = up[k].a;
                if (a == 0) continue;
                float f = a / 255f;
                sp[k] = new Color32(
                    (byte)(up[k].r * f + sp[k].r * (1f - f)),
                    (byte)(up[k].g * f + sp[k].g * (1f - f)),
                    (byte)(up[k].b * f + sp[k].b * (1f - f)), 255);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels32(sp);
            tex.Apply();
            Object.DestroyImmediate(sceneTex);
            Object.DestroyImmediate(uiTex);

            if (data != null) { data.antialiasing = aa; data.renderPostProcessing = pp; }
            foreach (var canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
            }
            scene.Release(); ui.Release();
            Object.DestroyImmediate(scene); Object.DestroyImmediate(ui);
            return tex;
        }
    }
}
