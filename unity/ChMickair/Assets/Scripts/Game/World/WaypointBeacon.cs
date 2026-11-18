using ChMickair.Sim;
using UnityEngine;

// Balise du repère (v12) : un faisceau vertical lumineux, visible de loin, et un cercle au sol. Le faisceau garde une
// largeur constante à l'écran (quelques pixels, quelle que soit la distance) et tourne vers la caméra ; il est le même à
// pied et en vol. Sans repère, rien n'est dessiné.
namespace ChMickair.Game.World
{
    public sealed class WaypointBeacon
    {
        /// <summary>Hauteur du faisceau (m) : visible de plusieurs kilomètres.</summary>
        const float BeamHeightM = 140f;
        /// <summary>Largeur du faisceau à l'écran (px sur 900 de haut) et rayon du cercle au sol (m).</summary>
        const float BeamPx = 11f, RingRadiusM = 11f;
        /// <summary>Couleur du repère (même teinte sur la carte et le GPS).</summary>
        public static readonly Color Tint = new Color(0.35f, 1f, 0.95f, 1f);

        GameObject _root;
        Transform _beam, _ring;
        Texture2D _beamTex, _ringTex;

        /// <summary>Place la balise sur le repère (ou la cache). `ground` : relief Unity (x, z) ; `cam` : caméra de jeu.</summary>
        public void Sync(Waypoint wp, System.Func<float, float, float> ground, Camera cam)
        {
            if (!wp.IsSet || cam == null)
            {
                if (_root != null) _root.SetActive(false);
                return;
            }
            if (_root == null) Build();
            _root.SetActive(true);
            // Repère Unity : z inversé par rapport à la simulation (Conv.ToUnity).
            float gx = wp.X, gz = -wp.Z;
            float gy = ground(gx, gz);
            _root.transform.position = new Vector3(gx, gy, gz);
            _ring.localPosition = new Vector3(0f, 0.25f, 0f);

            // Faisceau : face à la caméra (autour de l'axe vertical), largeur proportionnelle à la distance.
            Vector3 toCam = cam.transform.position - _root.transform.position;
            Vector3 flat = new Vector3(toCam.x, 0f, toCam.z);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            _beam.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            float dist = toCam.magnitude;
            float worldPerPx = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(Screen.height, 1);
            _beam.localScale = new Vector3(Mathf.Max(worldPerPx * BeamPx, 0.2f), BeamHeightM, 1f);
            _beam.localPosition = new Vector3(0f, BeamHeightM * 0.5f, 0f);
        }

        void Build()
        {
            _root = new GameObject("Repere");
            _beamTex = BeamTexture();
            _ringTex = RingTexture();
            var mat = Material(_beamTex);
            var ringMat = Material(_ringTex);
            _beam = Quad("Faisceau", mat, _root.transform);
            _ring = Quad("Cercle", ringMat, _root.transform);
            _ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _ring.localScale = new Vector3(RingRadiusM * 2f, RingRadiusM * 2f, 1f);
        }

        static Transform Quad(string name, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        static Material Material(Texture2D tex)
        {
            var sh = Shader.Find("Sprites/Default");
            var m = new Material(sh) { mainTexture = tex, color = Tint };
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            return m;
        }

        /// <summary>Faisceau : colonne claire, bords fondus, s'estompe vers le haut.</summary>
        static Texture2D BeamTexture()
        {
            const int w = 16, h = 128;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float fade = Mathf.Lerp(1f, 0.12f, v * v);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float edge = Mathf.Clamp01(1f - u);
                    float a = Mathf.Pow(edge, 1.6f) * fade;
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Cercle au sol : anneau net, transparent au centre.</summary>
        static Texture2D RingTexture()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.12f);
                    float dot = Mathf.Clamp01(1f - r / 0.12f);
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Max(ring * 0.9f, dot * 0.8f) * (r <= 1f ? 1f : 0f));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Retire la balise (changement de scène).</summary>
        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }
    }
}
