using ChMickair.Game.Buildings;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Les cabines du téléphérique : une file de cabines rouges sur la boucle du câble (montée et descente),
// qui défilent toutes ensemble à la vitesse de la simulation (CableCar.CabinAt). La cabine du joueur
// n'est pas un objet à part : c'est l'une des cabines de la boucle. Son plancher (CableCar.PoseAt) est à
// 0,63 m sous la racine de la cabine ; la suspente (pince + tige) va du toit jusqu'au câble réel, abaissement
// des gares compris. Les portes de la cabine du joueur (côté quai) s'ouvrent à l'arrêt, se referment au départ.
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlyCableCabins
    {
        /// <summary>Plancher (point de la simulation) → racine de la cabine (m).</summary>
        const float FloorDrop = 0.63f;
        /// <summary>Haut de la caisse au-dessus de la racine (m) : la tige part de là.</summary>
        const float RoofY = 2.4f;
        /// <summary>Télésiège : haut de la suspente du siège (pince), m au-dessus de la racine (v33, V33-SIEGE : au-dessus des têtes).</summary>
        const float ChairHangerY = ChairliftModel.HangerTopY;
        /// <summary>Télésiège : place du joueur (indice) ; la place côté quai (−x) la plus proche de la suspente.</summary>
        int PlayerPlace => _cable.Spec.Seats >= 4 ? 1 : 0;

        readonly CableCar _cable;
        /// <summary>Télésiège : sièges au lieu de cabines (pas de portes, pas de caisse rouge).</summary>
        readonly bool _chair;
        /// <summary>Haut de la tige (m au-dessus de la racine) : le toit des cabines, l'accroche des sièges.</summary>
        readonly float _roofY;
        readonly Transform[] _cabins;
        readonly Transform[] _grips;
        readonly Transform[][] _doors;
        readonly Mesh _body, _glass, _grip, _door;
        readonly Material _red, _dark, _steel;
        /// <summary>Télésiège (v33, V33-SIEGE) : garde-corps de chaque siège (pivote autour de sa charnière), place du joueur.</summary>
        readonly Transform[] _bars, _seats;
        readonly Mesh _barMesh, _farMesh;
        readonly Material _cushion;

        public HikeFlyCableCabins(CableCar cable)
        {
            _cable = cable;
            _chair = cable.Spec.Chair;
            var root = new GameObject(_chair ? "Sièges " + cable.Spec.Id : "Cabines").transform;
            if (_chair)
            {
                // v33 (V33-SIEGE) : télésiège ajouré — coussins fins par place, cadre tubulaire et suspente (acier), garde-corps
                // rabattable avec repose-pieds ; plaques simples vues de loin (LOD). Pas de portes.
                _body = ChairliftModel.Cushions(cable.Spec.Seats);
                _glass = ChairliftModel.Frame(cable.Spec.Seats);
                _barMesh = ChairliftModel.Bar(cable.Spec.Seats);
                _farMesh = ChairliftModel.Far(cable.Spec.Seats);
                _roofY = ChairHangerY;
            }
            else
            {
                _body = Box(new Vector3(0f, 1.3f, 0f), new Vector3(0.8f, 1.1f, 0.8f));
                _glass = Glass();
                _roofY = RoofY;
            }
            var g = new MeshKit();
            g.Cylinder(Vector3.zero, new Vector3(0f, 1f, 0f), 0.05f, 0.05f, 6, false);   // hauteur 1 m, mise à l'échelle
            _grip = g.ToMesh();
            var d = new MeshKit();
            d.Box(Vector3.zero, new Vector3(0.02f, 0.5f, 0.25f), Quaternion.identity);
            _door = d.ToMesh();
            _red = GliderMaterials.Lit("hf_cabin_red", new Color(0.8f, 0.15f, 0.12f), 0.4f);
            _dark = GliderMaterials.Lit("hf_cabin_glass", new Color(0.12f, 0.16f, 0.2f), 0.9f);
            _steel = GliderMaterials.Lit("hf_cabin_steel", new Color(0.5f, 0.52f, 0.55f), 0.6f, 0.5f);
            // Coussins : bleu ardoise (4 places, Venturi) ou rouge brique (2 places, Cumulus), mats.
            if (_chair)
                _cushion = cable.Spec.Seats >= 4
                    ? GliderMaterials.Lit("hf_chair_cushion_blue", new Color(0.16f, 0.30f, 0.48f), 0.2f)
                    : GliderMaterials.Lit("hf_chair_cushion_red", new Color(0.62f, 0.20f, 0.14f), 0.2f);
            _bars = new Transform[cable.Cabins];
            _seats = new Transform[cable.Cabins];

            _cabins = new Transform[cable.Cabins];
            _grips = new Transform[cable.Cabins];
            _doors = new Transform[cable.Cabins][];
            for (int i = 0; i < _cabins.Length; i++) Make(root, i);
        }

        /// <summary>Place chaque cabine de la boucle à la position courante du câble, et son plancher sur le point de la simulation.</summary>
        public void Render()
        {
            for (int i = 0; i < _cabins.Length; i++)
            {
                var p = _cable.CabinAt(i, out var dir);
                _cabins[i].SetPositionAndRotation(Conv.ToUnity(p) + Vector3.down * FloorDrop, Heading(dir));
                // Suspente : de la pince du toit jusqu'au câble (même xz que la cabine).
                float cableRel = _cable.HangerOnRing(_cable.Ring + i * (double)_cable.Spacing) + FloorDrop;
                _grips[i].localScale = new Vector3(1f, Mathf.Max(cableRel - _roofY, 0.1f), 1f);
                // Portes : seulement la cabine du joueur, à quai ou au débarquement (les sièges n'en ont pas).
                if (_chair)
                {
                    // Garde-corps : relevé sur les sièges vides ; baissé sur celui du joueur, une fois hors de la gare.
                    float down = _cable.IsPlayerCabin(i) ? BarDown() : 0f;
                    _bars[i].localRotation = Quaternion.Euler(Mathf.Lerp(ChairliftModel.BarUpDeg, ChairliftModel.BarDownDeg, down), 0f, 0f);
                    continue;
                }
                float open = _cable.IsPlayerCabin(i) ? _cable.DoorOpen : 0f;
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? -1f : 1f;
                    _doors[i][k].localPosition = new Vector3(-0.83f, 1.3f, s * (0.25f + 0.6f * open));
                }
            }
        }

        /// <summary>Garde-corps du joueur : se baisse sur les 6 premiers mètres du trajet, se relève 12 → 4 m avant l'arrivée
        /// (0 relevé, 1 baissé ; lissé).</summary>
        float BarDown()
        {
            if (!_cable.Riding) return 0f;
            float p = _cable.Progress;
            float t = Mathf.Clamp01((p - 1f) / 6f) * Mathf.Clamp01((_cable.Length - p - 4f) / 8f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Télésiège (v33, V33-SIEGE) : place du joueur sur son siège (bassin sur l'assise, +Z vers l'avant), quand
        /// il est assis ou s'assoit ; nul sinon (téléphérique, quai, à pied).</summary>
        public Transform PlayerSeat()
        {
            if (!_chair || _cable.SeatedFraction <= 0f) return null;
            for (int i = 0; i < _cabins.Length; i++)
                if (_cable.IsPlayerCabin(i)) return _seats[i];
            return null;
        }

        static Quaternion Heading(SN.Vector3 dir)
        {
            var f = Conv.ToUnity(dir);
            f.y = 0f;
            if (f.sqrMagnitude < 1e-6f) f = Vector3.forward;
            return Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        void Make(Transform parent, int i)
        {
            var go = new GameObject((_chair ? "Siège " : "Cabine ") + (i + 1));
            go.transform.SetParent(parent, false);
            var body = AddPart(go.transform, _body, _chair ? _cushion : _red);
            var frame = AddPart(go.transform, _glass, _chair ? _steel : _dark);
            // Tige : enfant à la hauteur du toit, étirée jusqu'au câble à chaque image.
            var grip = new GameObject("Tige");
            grip.transform.SetParent(go.transform, false);
            grip.transform.localPosition = new Vector3(0f, _roofY, 0f);
            var stem = AddPart(grip.transform, _grip, _steel);
            _grips[i] = grip.transform;
            // Portes (côté -x : vers le quai, la ligne est à +1,5 m de l'axe de la gare).
            _doors[i] = new Transform[2];
            if (_chair)
            {
                // Garde-corps (pivote autour de sa charnière), place du joueur, et LOD : détail de près, deux plaques de loin.
                var bar = new GameObject("GardeCorps");
                bar.transform.SetParent(go.transform, false);
                bar.transform.localPosition = ChairliftModel.BarPivot;
                bar.transform.localRotation = Quaternion.Euler(ChairliftModel.BarUpDeg, 0f, 0f);
                var barR = AddPart(bar.transform, _barMesh, _steel);
                _bars[i] = bar.transform;
                var seat = new GameObject("Place");
                seat.transform.SetParent(go.transform, false);
                seat.transform.localPosition = new Vector3(ChairliftModel.PlaceX(_cable.Spec.Seats, PlayerPlace), ChairliftModel.SeatTopY, ChairliftModel.HipZ);
                _seats[i] = seat.transform;
                var far = AddPart(go.transform, _farMesh, _steel);
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(0.045f, new Renderer[] { body, frame, barR, stem }),
                    new LOD(0.006f, new Renderer[] { far, stem }),
                });
                lod.RecalculateBounds();
                _cabins[i] = go.transform;
                return;
            }
            for (int k = 0; k < 2; k++)
            {
                var door = new GameObject(k == 0 ? "Porte gauche" : "Porte droite");
                door.transform.SetParent(go.transform, false);
                AddPart(door.transform, _door, _red);
                _doors[i][k] = door.transform;
            }
            _cabins[i] = go.transform;
        }

        static Renderer AddPart(Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(mesh.name == "" ? "Piece" : mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        static Mesh Box(Vector3 c, Vector3 half)
        {
            var k = new MeshKit();
            k.Box(c, half, Quaternion.identity);
            return k.ToMesh();
        }

        static Mesh Glass()
        {
            var k = new MeshKit();
            k.Box(new Vector3(0f, 1.4f, 0.82f), new Vector3(0.55f, 0.25f, 0.02f), Quaternion.identity);
            k.Box(new Vector3(0f, 1.4f, -0.82f), new Vector3(0.55f, 0.25f, 0.02f), Quaternion.identity);
            k.Box(new Vector3(0.82f, 1.4f, 0f), new Vector3(0.02f, 0.25f, 0.55f), Quaternion.identity);
            k.Box(new Vector3(-0.82f, 1.4f, 0f), new Vector3(0.02f, 0.25f, 0.55f), Quaternion.identity);
            return k.ToMesh();
        }
    }
}

namespace ChMickair.Game.HikeFly
{
    /// <summary>Vues de toutes les remontées (v33) : le téléphérique et les télésièges, chacun avec ses cabines ou sièges.</summary>
    public sealed class HikeFlyLiftViews
    {
        readonly HikeFlyCableCabins[] _views;

        public HikeFlyLiftViews(System.Collections.Generic.IList<ChMickair.Sim.CableCar> lines)
        {
            _views = new HikeFlyCableCabins[lines.Count];
            for (int i = 0; i < _views.Length; i++) _views[i] = new HikeFlyCableCabins(lines[i]);
        }

        public void Render()
        {
            foreach (var v in _views) v.Render();
        }

        /// <summary>v33 (V33-SIEGE) : place du joueur sur un télésiège (assis ou qui s'assoit), nulle sinon.</summary>
        public Transform PlayerSeat()
        {
            foreach (var v in _views)
            {
                var t = v.PlayerSeat();
                if (t != null) return t;
            }
            return null;
        }
    }
}
