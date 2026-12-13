using System;
using System.Collections.Generic;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Balises et cible en 3D (jalon 6) : cylindres translucides de la mission (rayon de la balise, 320 m de haut), la
// balise suivante en cyan, les franchies en vert pâle, les autres en blanc léger ; pour un posé de précision, un disque
// doré de 35 m sur la cible. Repères de la carte et du GPS : balises numérotées et cible. Coordonnées : simulation
// (x, z), converties en Unity (z inversé) ; le relief vient de la région.
namespace ChMickair.Game.Missions
{
    public sealed class MissionScene
    {
        const float GateHeightM = 320f;
        static readonly Color GateNext = new Color(0.35f, 1f, 0.95f, 0.5f);
        static readonly Color GateFuture = new Color(1f, 1f, 1f, 0.22f);
        static readonly Color GatePassed = new Color(0.55f, 1f, 0.6f, 0.14f);
        static readonly Color GateFinish = new Color(1f, 0.85f, 0.4f, 0.42f);
        static readonly Color TargetTint = new Color(1f, 0.91f, 0.45f, 0.5f);
        static readonly Color GoalTint = new Color(1f, 0.85f, 0.4f, 0.45f);
        static readonly Color RingWhite = new Color(1f, 1f, 1f, 0.8f);
        static readonly Color RingRed = new Color(0.9f, 0.2f, 0.15f, 0.85f);
        static readonly Color MarkerGate = new Color(0.35f, 1f, 0.95f, 1f);
        static readonly Color MarkerTarget = new Color(1f, 0.91f, 0.45f, 1f);
        /// <summary>Points du cercle de distance sur la carte (mission de distance).</summary>
        const int RingDots = 24;

        GameObject _root;
        readonly List<Renderer> _gates = new List<Renderer>();
        readonly List<Vector2> _gatePos = new List<Vector2>();   // simulation (x, z)
        Renderer _target;
        /// <summary>Clé du nom du posé sur la carte (mission de précision : « Cible de la mission » ; leçon : « Posé visé »).</summary>
        string _targetKey = "MS_MAP_TARGET";
        readonly List<Material> _mats = new List<Material>();
        Vector2 _targetPos;
        bool _hasTarget;
        /// <summary>Décollage d'une mission de distance : son repère de carte (cercle de la distance demandée).</summary>
        Vector2 _launchPos;
        float _ringM;
        bool _hasRing;

        /// <summary>Met en place les balises (et la cible de précision) de la mission.</summary>
        public void ShowMission(MissionDef m, RegionData region, Func<float, float, float> ground)
        {
            Clear();
            _root = new GameObject("MissionBalises");
            if (m.Kind == MissionKind.Distance)
            {
                var l = region.Poi(m.Launch);
                if (l != null) { _launchPos = new Vector2(l.X, l.Z); _ringM = m.TargetM; _hasRing = true; }
            }
            // v27 : la liste des balises est calculée une seule fois (elle servait deux fois, à l'arrivée).
            var gates = MissionCatalog.GatesOf(m, region);
            foreach (var g in gates)
            {
                var r = Cylinder(new Vector3(g.X, ground(g.X, g.Z) + GateHeightM * 0.5f, -g.Z),
                                 new Vector3(2f * g.RadiusM, GateHeightM * 0.5f, 2f * g.RadiusM), GateFuture, own: true);
                _gates.Add(r);
                _gatePos.Add(new Vector2(g.X, g.Z));
            }
            // Ligne d'arrivée : un disque doré au sol sous la dernière balise, visible de loin (comme le posé cible).
            if (_gates.Count > 0)
            {
                var last = gates[gates.Count - 1];
                Cylinder(new Vector3(last.X, ground(last.X, last.Z) + 0.3f, -last.Z), new Vector3(2f * last.RadiusM, 0.3f, 2f * last.RadiusM), GoalTint);
            }
            if (m.Kind == MissionKind.Precision)
            {
                var t = region.Poi(m.Target);
                if (t != null)
                {
                    float r = PrecisionTask.SuccessRadiusM;
                    _target = Cylinder(new Vector3(t.X, ground(t.X, t.Z) + 0.2f, -t.Z), new Vector3(2f * r, 0.2f, 2f * r), TargetTint);
                    _targetPos = new Vector2(t.X, t.Z);
                    _hasTarget = true;
                    // Cible en cercles concentriques (2,5 m à 10 m, blanc et rouge) et pastille de 10 cm au centre, comme un vrai
                    // terrain de précision. La pastille est au sol : le posé est jugé au centre de la pastille.
                    float gy = ground(t.X, t.Z) + 0.25f;
                    for (int k = 1; k <= 4; k++)
                    {
                        float rk = 2.5f * k;
                        Cylinder(new Vector3(t.X, gy, -t.Z), new Vector3(2f * rk, 0.1f, 2f * rk), k % 2 == 1 ? RingWhite : RingRed);
                    }
                    Cylinder(new Vector3(t.X, gy + 0.05f, -t.Z), new Vector3(0.1f, 0.06f, 0.1f), RingRed);
                }
            }
        }

        /// <summary>Repères d'une leçon (v26) : balises du parcours (cylindres, comme les missions) et posé visé, disque doré
        /// au sol au rayon de la réussite (bord blanc). La carte et le GPS reçoivent les mêmes repères.</summary>
        public void ShowLesson(LessonDef d, IList<SN.Vector2> points, Poi landing, Func<float, float, float> ground)
        {
            Clear();
            _root = new GameObject("LeconReperes");
            for (int i = 0; i < points.Count; i++)
            {
                var g = points[i];
                var r = Cylinder(new Vector3(g.X, ground(g.X, g.Y) + GateHeightM * 0.5f, -g.Y),
                                 new Vector3(2f * d.PointRadiusM, GateHeightM * 0.5f, 2f * d.PointRadiusM), GateFuture, own: true);
                _gates.Add(r);
                _gatePos.Add(new Vector2(g.X, g.Y));
            }
            // Le posé visé : même repère qu'une cible de précision, mais au rayon de la leçon (25 ou 30 m).
            if (landing != null)
            {
                DrawZone(landing.X, landing.Z, d.LandingRadiusM, ground);
                _targetKey = "LS_MAP_LANDING";
                _targetPos = new Vector2(landing.X, landing.Z);
                _hasTarget = true;
            }
        }

        /// <summary>Disque doré au sol, de rayon `radiusM`, bordé de blanc (le cercle se lit de loin), pastille au centre.</summary>
        void DrawZone(float x, float z, float radiusM, Func<float, float, float> ground)
        {
            float gy = ground(x, z);
            Cylinder(new Vector3(x, gy + 0.2f, -z), new Vector3(2f * (radiusM + 1.5f), 0.12f, 2f * (radiusM + 1.5f)), RingWhite);
            Cylinder(new Vector3(x, gy + 0.3f, -z), new Vector3(2f * radiusM, 0.12f, 2f * radiusM), TargetTint);
            Cylinder(new Vector3(x, gy + 0.4f, -z), new Vector3(0.6f, 0.08f, 0.6f), RingRed);
        }

        /// <summary>Retire tout (fin de la mission).</summary>
        public void Clear()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
            foreach (var mat in _mats) if (mat != null) UnityEngine.Object.Destroy(mat);
            _mats.Clear();
            _gates.Clear();
            _gatePos.Clear();
            _target = null;
            _hasTarget = false;
            _hasRing = false;
            _targetKey = "MS_MAP_TARGET";
        }

        /// <summary>Couleurs des balises selon leur passage (la prochaine en cyan). Ne change que si l'état a changé.</summary>
        public void Refresh(IFlightTask task)
        {
            if (_gates.Count == 0) return;
            int passed = task is GatesTask gt ? gt.Course.Passed : task is LessonTask lt ? LessonGatesPassed(lt) : 0;
            for (int i = 0; i < _gates.Count; i++)
            {
                var c = Premul(i < passed ? GatePassed : i == passed ? GateNext : GateFuture);
                var mat = _gates[i].sharedMaterial;
                if (mat.color != c) mat.color = c;
            }
        }

        /// <summary>Balises d'une leçon déjà passées (v26) : les étapes de passage de balise achevées avant l'étape courante.</summary>
        static int LessonGatesPassed(LessonTask lt)
        {
            int n = 0;
            for (int i = 0; i < lt.Index && i < lt.Steps.Count; i++)
                if (lt.Steps[i].Aim.HasValue && lt.Steps[i].Aim.Value.Count > 0) n++;
            return n;
        }

        /// <summary>Couleurs des balises d'une compétition (course) : `passed` balises validées ; la dernière (l'arrivée) en or.
        /// Ne change que si l'état a changé (appel à chaque image).</summary>
        public void RefreshPassed(int passed)
        {
            if (_gates.Count == 0) return;
            for (int i = 0; i < _gates.Count; i++)
            {
                bool last = i == _gates.Count - 1;
                var c = Premul(i < passed ? GatePassed : i == passed ? (last ? GateFinish : GateNext) : GateFuture);
                var mat = _gates[i].sharedMaterial;
                if (mat.color != c) mat.color = c;
            }
        }

        /// <summary>Repères de la carte et du GPS : balises numérotées dans l'ordre, cible du posé.</summary>
        public IList<MapMarker> Markers(MissionDef m)
        {
            var list = new List<MapMarker>();
            for (int i = 0; i < _gatePos.Count; i++)
                list.Add(new MapMarker(_gatePos[i].x, _gatePos[i].y, MarkerGate, MissionText.F("MS_MAP_GATE", i + 1), MapIcon.Disc, false, MapCategory.Waypoint));
            if (_hasTarget) list.Add(new MapMarker(_targetPos.x, _targetPos.y, MarkerTarget, Loc.Get(_targetKey), MapIcon.Disc, false, MapCategory.Waypoint));
            // Distance : un cercle de points autour du décollage, au rayon à atteindre (carte et GPS ; la 3D reste sobre).
            if (_hasRing)
                for (int k = 0; k < RingDots; k++)
                {
                    double a = 2.0 * Math.PI * k / RingDots;
                    float x = _launchPos.x + (float)Math.Cos(a) * _ringM, z = _launchPos.y + (float)Math.Sin(a) * _ringM;
                    list.Add(new MapMarker(x, z, MarkerTarget, k == 0 ? MissionText.F("MS_HUD_RING", _ringM / 1000f) : "", MapIcon.Disc, false, MapCategory.Waypoint));
                }
            return list;
        }

        /// <summary>Sprites/Default mélange en couleur prémultipliée (One, 1 − alpha) : sans cela, un alpha de 0,24 reste
        /// presque opaque. La couleur est donc multipliée par son alpha.</summary>
        static Color Premul(Color c) => new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);

        /// <summary>Shader des repères, cherché une seule fois (v27 : Shader.Find coûte à chaque balise sinon).</summary>
        static Shader _spriteShader;
        static Shader SpriteShader => _spriteShader != null ? _spriteShader : (_spriteShader = Shader.Find("Sprites/Default"));

        /// <summary>Matériaux partagés par couleur (v27) : les repères qui ne changent jamais (anneaux, cible, arrivée) s'y
        /// rangent ; ils ne sont pas détruits à Clear (le préchargement les laisse au départ).</summary>
        readonly Dictionary<Color, Material> _shared = new Dictionary<Color, Material>();

        /// <summary>Cylindre translucide (primitive Unity sans collision), centré en `pos`, de taille `scale` (diamètre, hauteur/2…).
        /// `own` : la balise a son propre matériau (ses couleurs changent au passage, voir RefreshPassed).</summary>
        Renderer Cylinder(Vector3 pos, Vector3 scale, Color color, bool own = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Cylindre";
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = own ? OwnMaterial(color) : SharedMaterial(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        Material OwnMaterial(Color color)
        {
            var mat = new Material(SpriteShader) { color = Premul(color) };
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;
            _mats.Add(mat);
            return mat;
        }

        Material SharedMaterial(Color color)
        {
            var key = Premul(color);
            if (_shared.TryGetValue(key, out var mat) && mat != null) return mat;
            mat = new Material(SpriteShader) { color = key };
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;
            _shared[key] = mat;
            return mat;
        }
    }
}
