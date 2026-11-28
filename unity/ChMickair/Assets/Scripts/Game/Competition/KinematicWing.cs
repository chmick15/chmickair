using ChMickair.Game.Glider;
using UnityEngine;

// Voile et pilote d'une IA en modèle de vol simplifié (polaire, ou IA lointaine) : pas de physique, une mise en scène
// cinématique suivie de la trajectoire (jalon 16). La voile est un arc à deux faces, de la couleur de son modèle ;
// elle s'incline selon le virage (tan φ = V·ω/g, ω déduit du cap), tangue légèrement, se cabre à l'arrondi (freins
// visuels) ; le pilote est assis en vol, se redresse après le posé, et la voile retombe derrière lui.
namespace ChMickair.Game.Competition
{
    public sealed class KinematicWing
    {
        const float Span = 11f;
        const int Cells = 10;
        const float PilotHeightM = 1.75f;
        const float CanopyAboveM = 5.5f;
        const float Gravity = 9.81f;
        const float MaxBankDeg = 50f;
        const float LandFallS = 1.6f;
        const float StandS = 1.0f;

        readonly GameObject _root;
        readonly Transform _wing, _pilot, _body;
        Mesh _arc;   // maillage de l'arc de la voile, libéré par Destroy (v20)
        readonly Color _main;
        float _lastHeading, _lastT;
        bool _hasLast;
        float _landT = -1f;
        float _bankDeg;

        public KinematicWing(string name, Color main, Transform parent)
        {
            _main = main;
            _root = new GameObject("IA voile " + name);
            _root.transform.SetParent(parent, false);
            _root.transform.localScale = Vector3.one;

            _wing = new GameObject("Voile").transform;
            _wing.SetParent(_root.transform, false);
            var wingGo = new GameObject("Arc");
            wingGo.transform.SetParent(_wing, false);
            _arc = BuildArc();
            var mf = wingGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _arc;
            var mr = wingGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GliderMaterials.Lit("kin_wing_" + ColorKey(main), main, 0.3f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _pilot = new GameObject("Pilote").transform;
            _pilot.SetParent(_root.transform, false);
            _body = new GameObject("Corps").transform;
            _body.SetParent(_pilot, false);
            AddPart(_body, PrimitiveType.Capsule, new Vector3(0f, PilotHeightM * 0.5f, 0f), new Vector3(0.45f, PilotHeightM * 0.5f, 0.45f),
                    GliderMaterials.Lit("kin_pilot", new Color(0.12f, 0.13f, 0.16f), 0.2f));
            AddPart(_body, PrimitiveType.Sphere, new Vector3(0f, PilotHeightM + 0.12f, 0f), Vector3.one * 0.3f,
                    GliderMaterials.Lit("kin_head", new Color(0.85f, 0.7f, 0.58f), 0.3f));
        }

        static void AddPart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            var col = go.GetComponent<Collider>();
            if (col != null) { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static string ColorKey(Color c) => ((int)(c.r * 255f)) + "_" + ((int)(c.g * 255f)) + "_" + ((int)(c.b * 255f));

        /// <summary>Arc de voile : bord d'attaque bombé, bord de fuite en arrière, deux faces (visible d'en dessous et
        /// d'au-dessus). Repère local : x latéral, y haut, z avant.</summary>
        static Mesh BuildArc()
        {
            var verts = new Vector3[(Cells + 1) * 2];
            for (int i = 0; i <= Cells; i++)
            {
                float x = (i / (float)Cells - 0.5f) * Span;
                float arch = 1.6f * (1f - Mathf.Pow(2f * x / Span, 2f));
                verts[2 * i] = new Vector3(x, arch, 0.9f);          // bord d'attaque
                verts[2 * i + 1] = new Vector3(x, arch - 0.5f, -0.9f); // bord de fuite
            }
            var tris = new int[Cells * 12];
            int k = 0;
            for (int i = 0; i < Cells; i++)
            {
                int a = 2 * i, b = 2 * i + 1, c = 2 * i + 2, d = 2 * i + 3;
                // Deux faces : chaque quad en deux triangles, dans les deux sens.
                tris[k++] = a; tris[k++] = c; tris[k++] = d;
                tris[k++] = a; tris[k++] = d; tris[k++] = b;
                tris[k++] = d; tris[k++] = c; tris[k++] = a;
                tris[k++] = b; tris[k++] = d; tris[k++] = a;
            }
            var m = new Mesh { name = "KinematicWing" };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Met la voile et le pilote à jour (une image). `pos` = pilote (Unity), `headingDeg` = cap (Unity yaw),
        /// `airspeed` = vitesse air (m/s), `aglM` = hauteur au-dessus du sol, `landed` = posé (ou tombé), `t` = temps (s).</summary>
        public void Update(Vector3 pos, float headingDeg, float airspeed, float aglM, bool landed, float t)
        {
            _root.SetActive(true);
            float dt = _hasLast ? Mathf.Max(t - _lastT, 1e-3f) : 1f;
            float omega = 0f;
            if (_hasLast) omega = Mathf.DeltaAngle(_lastHeading, headingDeg) / dt * Mathf.Deg2Rad;
            _lastHeading = headingDeg;
            _lastT = t;
            _hasLast = true;
            // Virage stationnaire : tan φ = V·ω / g (lissé pour ne pas trembler).
            float target = Mathf.Clamp(Mathf.Atan(airspeed * omega / Gravity) * Mathf.Rad2Deg, -MaxBankDeg, MaxBankDeg);
            _bankDeg = Mathf.Lerp(_bankDeg, target, 0.15f);
            float flare = aglM < 3f ? Mathf.Clamp01((3f - aglM) / 2.5f) : 0f;   // freins visuels à l'arrondi
            float tangage = -3f - 10f * flare;

            _root.transform.position = pos;
            _pilot.localRotation = Quaternion.Euler(0f, headingDeg, 0f);

            if (landed && _landT < 0f) _landT = t;
            if (!landed) _landT = -1f;
            if (_landT < 0f)
            {
                // En vol : le pilote est assis (buste penché en arrière), la voile au-dessus de lui.
                _body.localRotation = Quaternion.Euler(20f, 0f, 0f);
                _wing.localPosition = new Vector3(0f, CanopyAboveM, 0f);
                _wing.localRotation = Quaternion.Euler(tangage, 0f, -_bankDeg);
                _wing.localScale = Vector3.one;
            }
            else
            {
                // Posé : le pilote se redresse, la voile retombe derrière lui (au sol, couchée).
                float u = Mathf.Clamp01((t - _landT) / LandFallS);
                float s = Mathf.Clamp01((t - _landT) / StandS);
                _body.localRotation = Quaternion.Euler(Mathf.Lerp(20f, 0f, s), 0f, 0f);
                Vector3 flying = new Vector3(0f, CanopyAboveM, 0f);
                Vector3 lying = new Vector3(0f, 0.25f, -4.5f);
                _wing.localPosition = Vector3.Lerp(flying, lying, EaseOut(u));
                _wing.localRotation = Quaternion.Lerp(Quaternion.Euler(tangage, 0f, -_bankDeg), Quaternion.Euler(-88f, 0f, 0f), EaseOut(u));
            }
        }

        static float EaseOut(float x) => 1f - (1f - x) * (1f - x);

        /// <summary>Retire la voile et le pilote de la scène, et libère l'arc de la voile (v20).</summary>
        public void Destroy()
        {
            if (_root != null)
            {
                if (Application.isPlaying) Object.Destroy(_root);
                else Object.DestroyImmediate(_root);
            }
            if (_arc == null) return;
            if (Application.isPlaying) Object.Destroy(_arc);
            else Object.DestroyImmediate(_arc);
            _arc = null;
        }

        /// <summary>Masque la voile (la physique complète prend le relais).</summary>
        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        /// <summary>Affiche la voile (v26 : une voile gardée d'une manche à l'autre est réaffichée, pas reconstruite).</summary>
        public void Show()
        {
            if (_root != null) _root.SetActive(true);
        }

        /// <summary>Remet l'état cinématique à zéro (nouvelle manche, v26) : cap, temps et posé oubliés.</summary>
        public void Reset()
        {
            _hasLast = false;
            _landT = -1f;
            _bankDeg = 0f;
        }
    }
}
