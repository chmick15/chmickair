using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;

// Le vélo (v22, easter egg « bicicleta ») : vélo de route procédural, sans texture. Repère : origine au sol sous le pédalier,
// +Z vers l'avant (cap du randonneur, Conv.Heading), +Y vers le haut. Cadre en tubes, fourche, roues (pneu en tore), guidon,
// selle, pédalier avec deux pédales. Les roues tournent selon la distance parcourue (2,94 rad/m) et le pédalier suit (1,7 rad/m).
// Trois positions : posé sur place (PlaceParked, v24 : il reste là où on est descendu), poussé à côté du randonneur
// (Place, riding = faux), ou sous lui, roulant (riding = vrai : le randonneur s'assoit sur la selle, ses pieds suivent les
// pédales et ses mains le guidon). Poussé et roulant, HikerView le place ; posé, HikeFlyGame.
namespace ChMickair.Game.Play
{
    public sealed class BikeView : MonoBehaviour
    {
        /// <summary>Rayon des roues (m) : 26 pouces.</summary>
        public const float WheelR = 0.34f;
        /// <summary>Hauteur du pédalier et de la selle (m) ; la selle est à SaddleX = (0, SaddleY, SaddleZ).</summary>
        public const float BottomBracketY = 0.28f, SaddleY = 0.87f, SaddleZ = -0.20f;
        /// <summary>Guidon : une poignée de chaque côté (repère du vélo).</summary>
        public const float GripX = 0.20f, GripY = 0.99f, GripZ = 0.30f;
        /// <summary>Longueur de manivelle (m) et distance des pédales à l'axe (m).</summary>
        const float CrankR = 0.172f, PedalX = 0.09f;
        /// <summary>Distance du vélo à côté du randonneur à pied (m).</summary>
        public const float SideOffset = 0.75f;
        /// <summary>Rotation des roues (rad/m) et du pédalier (rad/m).</summary>
        const float WheelRadPerM = 1f / WheelR, CrankRadPerM = 1.7f;
        const float RearZ = -0.52f, FrontZ = 0.52f;

        Transform _rear, _front;
        readonly Transform[] _crank = new Transform[2];
        float _dist;
        bool _built;

        /// <summary>Le vélo est dessiné (débloqué et hors navette) : HikeFlyGame l'allume ou l'éteint.</summary>
        public bool Shown => gameObject.activeSelf;

        /// <summary>Crée le vélo (racine de scène, sans parent), éteint tant qu'il n'est pas débloqué.</summary>
        public static BikeView Create()
        {
            var go = new GameObject("Velo");
            var v = go.AddComponent<BikeView>();
            v.Build();
            go.SetActive(false);
            return v;
        }

        void Build()
        {
            if (_built) return;
            _built = true;
            var frame = GliderMaterials.Lit("VeloCadre", new Color(0.82f, 0.22f, 0.12f), 0.35f);
            var metal = GliderMaterials.Lit("VeloMetal", new Color(0.72f, 0.74f, 0.76f), 0.7f, 1f);
            var rubber = GliderMaterials.Lit("VeloPneu", new Color(0.06f, 0.06f, 0.065f), 0.25f);
            var black = GliderMaterials.Lit("VeloSelle", new Color(0.05f, 0.05f, 0.05f), 0.3f);

            // Cadre : tubes (tête, tube horizontal, tube de selle, haubans, fourche, tube de descente).
            var k = new MeshKit(1);
            Vector3 bb = new Vector3(0f, BottomBracketY, 0f);
            Vector3 seat = new Vector3(0f, SaddleY - 0.02f, SaddleZ + 0.02f);
            Vector3 head = new Vector3(0f, 0.92f, 0.40f), headLow = new Vector3(0f, 0.84f, 0.43f);
            Vector3 rearHub = new Vector3(0f, WheelR, RearZ), frontHub = new Vector3(0f, WheelR, FrontZ);
            k.Cylinder(bb, seat, 0.017f, 0.015f, 10);                 // tube de selle
            k.Cylinder(seat, head, 0.02f, 0.02f, 10);                 // tube horizontal
            k.Cylinder(headLow, head, 0.026f, 0.026f, 10);            // tube de direction
            k.Cylinder(headLow, bb, 0.022f, 0.02f, 10);               // tube de descente
            k.Cylinder(bb, rearHub, 0.013f, 0.013f, 8);               // bases
            k.Cylinder(seat, rearHub, 0.011f, 0.011f, 8);             // haubans de selle
            k.Cylinder(headLow, frontHub, 0.013f, 0.013f, 8);         // fourche
            var frameMesh = k.ToMesh();
            frameMesh.name = "VeloCadre";
            Part("Cadre", frameMesh, frame, transform);

            // Guidon et potence.
            var b = new MeshKit(1);
            b.Cylinder(head, new Vector3(0f, 1.00f, 0.36f), 0.016f, 0.016f, 8);
            foreach (int side in new[] { -1, 1 })
            {
                b.Cylinder(new Vector3(0f, 1.00f, 0.36f), new Vector3(side * GripX, GripY + 0.02f, GripZ), 0.0135f, 0.0135f, 8);
                b.Cylinder(new Vector3(side * GripX, GripY + 0.02f, GripZ), new Vector3(side * (GripX + 0.02f), GripY - 0.04f, GripZ - 0.06f), 0.0135f, 0.0135f, 8);
            }
            Part("Guidon", b.ToMesh(), metal, transform);

            // Selle.
            var s = new MeshKit(1);
            s.RoundBox(new Vector3(0f, SaddleY + 0.03f, SaddleZ - 0.01f), new Vector3(0.065f, 0.025f, 0.12f), Quaternion.identity, 4f);
            s.Cylinder(new Vector3(0f, SaddleY - 0.02f, SaddleZ + 0.02f), new Vector3(0f, SaddleY + 0.02f, SaddleZ), 0.012f, 0.012f, 6);
            Part("Selle", s.ToMesh(), black, transform);

            // Roues : pneu (tore), jante et moyeu, tournant autour de l'axe X.
            _rear = WheelAt("RoueArriere", rearHub, rubber, metal);
            _front = WheelAt("RoueAvant", frontHub, rubber, metal);

            // Pédalier : deux manivelles qui tournent autour de l'axe X, chacune avec sa pédale.
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var c = new GameObject(i == 0 ? "ManivelleG" : "ManivelleD").transform;
                c.SetParent(transform, false);
                c.localPosition = bb;
                var m = new MeshKit(1);
                m.Cylinder(new Vector3(side * 0.05f, 0f, 0f), new Vector3(side * PedalX, 0f, 0f), 0.012f, 0.012f, 8);
                m.Cylinder(new Vector3(side * PedalX, 0f, 0f), new Vector3(side * PedalX, CrankR, 0f), 0.011f, 0.011f, 8);
                m.Box(new Vector3(side * (PedalX + 0.03f), CrankR, 0f), new Vector3(0.04f, 0.012f, 0.035f), Quaternion.identity);
                var mm = m.ToMesh();
                mm.name = "Manivelle";
                Part("Bras", mm, metal, c);
                _crank[i] = c;
            }
            gameObject.SetActive(true);
        }

        Transform WheelAt(string name, Vector3 hub, Material tyre, Material rim)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = hub;
            var t = new MeshKit(2);
            t.Sub = 0;
            t.Torus(Vector3.zero, Quaternion.Euler(0f, 90f, 0f), WheelR - 0.03f, 0.028f, 28, 6);   // pneu
            t.Sub = 1;
            t.Torus(Vector3.zero, Quaternion.Euler(0f, 90f, 0f), WheelR - 0.075f, 0.007f, 28, 4);  // jante
            t.Cylinder(new Vector3(-0.045f, 0f, 0f), new Vector3(0.045f, 0f, 0f), 0.02f, 0.02f, 8); // moyeu
            // Pas de rayons : à cette échelle, le moyeu et la jante suffisent.
            var mesh = t.ToMesh();
            mesh.name = name;
            var mr = go.AddComponent<MeshFilter>();
            mr.sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterials = new[] { tyre, rim };
            return go.transform;
        }

        static void Part(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>Repère du vélo (mètres) → monde.</summary>
        public Vector3 ToWorld(Vector3 local) => transform.TransformPoint(local);

        /// <summary>Position monde de la selle (point d'assise).</summary>
        public Vector3 SeatWorld() => ToWorld(new Vector3(0f, SaddleY, SaddleZ));

        /// <summary>Position monde de la pédale `i` (0 gauche, 1 droite), selon l'angle du pédalier.</summary>
        public Vector3 PedalWorld(int i) => _crank[i] != null ? _crank[i].TransformPoint(new Vector3(i == 0 ? -PedalX - 0.03f : PedalX + 0.03f, CrankR, 0f))
                                                              : ToWorld(new Vector3(i == 0 ? -PedalX : PedalX, BottomBracketY, 0f));

        /// <summary>Position monde de la poignée `i` (0 gauche, 1 droite) : le poignet la tient.</summary>
        public Vector3 GripWorld(int i) => ToWorld(new Vector3(i == 0 ? -GripX : GripX, GripY, GripZ));

        /// <summary>Vélo posé (v24) : il reste sur place, à l'endroit où le randonneur est descendu ou l'a fait venir. Les roues
        /// ne tournent pas. `groundPos` : le sol du point (repère Unity), `headingRad` : son cap (simulation).</summary>
        public void PlaceParked(Vector3 groundPos, float headingRad) => transform.SetPositionAndRotation(groundPos, Conv.Heading(headingRad));

        /// <summary>Place le vélo. `groundPos` : le sol sous le randonneur (repère Unity), `headingRad` : son cap. Riding : le
        /// vélo est sous le randonneur ; sinon il est à côté (poussé ou à l'arrêt). Les roues tournent avec la distance.</summary>
        public void Place(Vector3 groundPos, float headingRad, bool riding, float speed, float dt)
        {
            var rot = Conv.Heading(headingRad);
            Vector3 right = rot * Vector3.right;
            transform.SetPositionAndRotation(riding ? groundPos : groundPos + right * SideOffset, rot);
            if (dt > 0f && speed > 0f) _dist += speed * dt;
            if (_rear != null) _rear.localRotation = Quaternion.Euler(-_dist * WheelRadPerM * Mathf.Rad2Deg, 0f, 0f);
            if (_front != null) _front.localRotation = Quaternion.Euler(-_dist * WheelRadPerM * Mathf.Rad2Deg, 0f, 0f);
            float crank = _dist * CrankRadPerM * Mathf.Rad2Deg;
            for (int i = 0; i < 2; i++)
                if (_crank[i] != null) _crank[i].localRotation = Quaternion.Euler(crank + (i == 0 ? 0f : 180f), 0f, 0f);
        }
    }
}
