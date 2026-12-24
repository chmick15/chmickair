using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Oiseaux en thermique (chantier 5, P2) : 3 à 5 rapaces procéduraux par colonne active proche (au plus 8 colonnes, 3 km) qui
// tournent à 35 à 65 % du rayon autour du centre de la colonne et montent avec elle. Les positions viennent UNIQUEMENT de
// ThermalField (ThermalBirds.Pose : fonction pure de la graine, de la colonne et du temps) : lecture seule, rien n'est écrit
// dans la simulation, aucun hasard hors graine. Un seul maillage dynamique (une commande de dessin, ~200 sommets au plus) :
// pas de texture, pas d'asset ; silhouette sombre en vol plané (deux ailes et un corps), agrandie pour se lire de loin.
// Les oiseaux de la scène n'existent que tant qu'il y a des thermiques actifs (journée, préréglage thermique).
namespace ChMickair.Game.World
{
    public sealed class ThermalBirdsView
    {
        /// <summary>Envergure rendue (m) : un rapace réel fait 1,5 m ; très agrandie, car à 4,5 m personne ne les voyait (recette du 23/12/2026).</summary>
        const float Span = 9f;
        static readonly Color32 Body = new Color32(26, 22, 18, 255);
        static readonly Color32 Tip = new Color32(244, 236, 214, 255);   // bout d'aile clair : visible sur la forêt comme sur le ciel

        readonly Mesh _mesh;
        readonly GameObject _go;
        readonly List<Vector3> _v = new List<Vector3>(256);
        readonly List<Color32> _c = new List<Color32>(256);
        readonly List<int> _t = new List<int>(384);
        readonly List<BirdPose> _poses = new List<BirdPose>(64);

        /// <summary>Oiseaux dessinés à la dernière image (essais).</summary>
        public int Count { get; private set; }
        public IReadOnlyList<BirdPose> Poses => _poses;

        public ThermalBirdsView()
        {
            _mesh = new Mesh { name = "ThermalBirds" };
            _mesh.MarkDynamic();
            _go = new GameObject("ThermalBirds", typeof(MeshFilter), typeof(MeshRenderer));
            _go.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = _go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 6 };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _go.SetActive(false);
        }

        /// <summary>Une image : recalcule les poses (fonction pure du temps réel d'animation) et reconstruit le maillage.</summary>
        public void Tick(ChMickair.Sim.Weather weather, SN.Vector3 viewerSim, bool visible)
        {
            if (!visible || weather == null || weather.Thermals == null || weather.Thermals.Active.Count == 0)
            {
                Count = 0;
                _poses.Clear();
                if (_go.activeSelf) _go.SetActive(false);
                return;
            }
            ThermalBirds.Poses(weather.Thermals, weather.Thermals.Seed, Time.timeAsDouble, viewerSim, _poses);
            _v.Clear(); _c.Clear(); _t.Clear();
            foreach (var p in _poses) Bird(p);
            Count = _poses.Count;
            if (Count == 0) { _go.SetActive(false); return; }
            _go.SetActive(true);
            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetTriangles(_t, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));
        }

        /// <summary>Oiseau : deux ailes (triangles) et un corps, incliné vers l'intérieur du virage (BankRad).</summary>
        void Bird(BirdPose b)
        {
            Vector3 pos = Conv.ToUnity(b.Pos);
            // Direction du vol dans le plan de la simulation (cos, sin) -> Unity (x, -z).
            Vector3 f = new Vector3(Mathf.Cos(b.YawRad), 0f, -Mathf.Sin(b.YawRad));
            Vector3 right = Vector3.Cross(Vector3.up, f).normalized;   // à droite de la direction de vol
            Vector3 up = Quaternion.AngleAxis(-b.BankRad * Mathf.Rad2Deg, f) * Vector3.up;
            right = Vector3.Cross(up, f).normalized;
            float s = Span * 0.5f;
            float flap = 0.14f + 0.16f * Mathf.Max(0f, Mathf.Sin((float)(Time.timeAsDouble * 1.3) + b.YawRad * 2f)) * Mathf.Sin((float)(Time.timeAsDouble * 9.0));   // plané, quelques battements
            Vector3 nose = pos + f * (s * 0.55f);
            Vector3 tail = pos - f * (s * 0.45f);
            Vector3 wl = pos - right * s - f * (s * 0.12f) + up * (s * flap);
            Vector3 wr = pos + right * s - f * (s * 0.12f) + up * (s * flap);
            Vector3 tl = pos - right * (s * 0.14f) - f * (s * 0.55f);
            Vector3 tr = pos + right * (s * 0.14f) - f * (s * 0.55f);
            int a = _v.Count;
            _v.Add(nose); _v.Add(wl); _v.Add(tl); _v.Add(wr); _v.Add(tr); _v.Add(tail);
            for (int i = 0; i < 6; i++) _c.Add(i == 1 || i == 3 ? Tip : Body);
            // aile gauche, aile droite, corps (nez, queue gauche, queue droite)
            _t.Add(a); _t.Add(a + 1); _t.Add(a + 2);
            _t.Add(a); _t.Add(a + 4); _t.Add(a + 3);
            _t.Add(a); _t.Add(a + 2); _t.Add(a + 4);
            _t.Add(a + 2); _t.Add(a + 5); _t.Add(a + 4);
        }

        public void Dispose()
        {
            if (_go != null) Object.Destroy(_go);
            if (_mesh != null) Object.Destroy(_mesh);
        }
    }
}
