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

        readonly CableCar _cable;
        readonly Transform[] _cabins;
        readonly Transform[] _grips;
        readonly Transform[][] _doors;
        readonly Mesh _body, _glass, _grip, _door;
        readonly Material _red, _dark, _steel;

        public HikeFlyCableCabins(CableCar cable)
        {
            _cable = cable;
            var root = new GameObject("Cabines").transform;
            _body = Box(new Vector3(0f, 1.3f, 0f), new Vector3(0.8f, 1.1f, 0.8f));
            _glass = Glass();
            var g = new MeshKit();
            g.Cylinder(Vector3.zero, new Vector3(0f, 1f, 0f), 0.05f, 0.05f, 6, false);   // hauteur 1 m, mise à l'échelle
            _grip = g.ToMesh();
            var d = new MeshKit();
            d.Box(Vector3.zero, new Vector3(0.02f, 0.5f, 0.25f), Quaternion.identity);
            _door = d.ToMesh();
            _red = GliderMaterials.Lit("hf_cabin_red", new Color(0.8f, 0.15f, 0.12f), 0.4f);
            _dark = GliderMaterials.Lit("hf_cabin_glass", new Color(0.12f, 0.16f, 0.2f), 0.9f);
            _steel = GliderMaterials.Lit("hf_cabin_steel", new Color(0.5f, 0.52f, 0.55f), 0.6f, 0.5f);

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
                _grips[i].localScale = new Vector3(1f, Mathf.Max(cableRel - RoofY, 0.1f), 1f);
                // Portes : seulement la cabine du joueur, à quai ou au débarquement.
                float open = _cable.IsPlayerCabin(i) ? _cable.DoorOpen : 0f;
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? -1f : 1f;
                    _doors[i][k].localPosition = new Vector3(-0.83f, 1.3f, s * (0.25f + 0.6f * open));
                }
            }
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
            var go = new GameObject("Cabine " + (i + 1));
            go.transform.SetParent(parent, false);
            AddPart(go.transform, _body, _red);
            AddPart(go.transform, _glass, _dark);
            // Tige : enfant à la hauteur du toit, étirée jusqu'au câble à chaque image.
            var grip = new GameObject("Tige");
            grip.transform.SetParent(go.transform, false);
            grip.transform.localPosition = new Vector3(0f, RoofY, 0f);
            AddPart(grip.transform, _grip, _steel);
            _grips[i] = grip.transform;
            // Portes (côté -x : vers le quai, la ligne est à +1,5 m de l'axe de la gare).
            _doors[i] = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                var door = new GameObject(k == 0 ? "Porte gauche" : "Porte droite");
                door.transform.SetParent(go.transform, false);
                AddPart(door.transform, _door, _red);
                _doors[i][k] = door.transform;
            }
            _cabins[i] = go.transform;
        }

        static void AddPart(Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(mesh.name == "" ? "Piece" : mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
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
