using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;

// Rendu des objets posés dans le monde (ChMickair.Sim.WorldItems) :
//  - pièces : disques dorés brillants, qui tournent et flottent ;
//  - utilitaires : petits sacs colorés (gourde, barre, cordelette, batterie) ;
//  - objets de collection et matériel : étoiles lumineuses.
// Un objet pris disparaît ; un utilitaire réapparaît quand la simulation le rend disponible ; un objet abandonné
// par le joueur apparaît là où il l'a laissé (Add).
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlyItemViews
    {
        sealed class View
        {
            public ItemSpawn Spawn;
            public Transform Root;
            public Transform Spin;
            public float Phase;
            public bool Coin;
            public float BaseY;
        }

        readonly WorldItems _items;
        readonly Inventory _inv;
        readonly List<View> _views = new List<View>();
        readonly Transform _root;
        readonly Mesh _coinMesh, _bagMesh, _starMesh, _beamMesh;
        readonly Material _coinMat, _specialMat, _beamMat;
        float _t;

        public HikeFlyItemViews(WorldItems items, Inventory inv)
        {
            _items = items;
            _inv = inv;
            _root = new GameObject("Objets").transform;
            _coinMesh = Cylinder(0.22f, 0.05f);
            _bagMesh = Box(new Vector3(0.175f, 0.225f, 0.125f));
            _starMesh = Sphere(0.22f);
            _coinMat = Glow("hf_coin", new Color(1f, 0.82f, 0.15f), 0.35f, 0.95f, 1f);
            // Pièce spéciale (v25) : vert citron qui brille, avec un fût de lumière visible de loin.
            _specialMat = Glow("hf_coin_special", new Color(0.65f, 1f, 0.2f), 0.9f, 0.95f, 1f);
            _beamMesh = Cylinder(0.1f, 6f);
            _beamMat = Glow("hf_beam_special", new Color(0.65f, 1f, 0.2f), 1.1f, 0.2f, 0f);
            foreach (var sp in items.Spawns) Add(sp);
        }

        /// <summary>Ajoute la vue d'un objet posé (un objet abandonné par le joueur apparaît aussitôt).</summary>
        public void Add(ItemSpawn s)
        {
            var root = new GameObject("Objet_" + s.Key).transform;
            root.SetParent(_root, false);
            root.position = Conv.ToUnity(s.Pos);
            var v = new View { Spawn = s, Root = root, Phase = _views.Count * 0.7f, BaseY = root.position.y };
            var spin = new GameObject("Corps").transform;
            spin.SetParent(root, false);
            v.Spin = spin;
            var kind = ItemCatalog.Kind(s.Id);
            if (kind == ItemKind.Coin)
            {
                v.Coin = true;
                spin.localRotation = Quaternion.Euler(90f, 0f, 0f);
                spin.localPosition = new Vector3(0f, 0.2f, 0f);
                if (s.Id == SpecialCoins.Id)
                {
                    spin.localScale = new Vector3(1.6f, 1.6f, 1.6f);
                    AddPart(spin, _coinMesh, _specialMat, "Piece");
                    var beam = AddPart(root, _beamMesh, _beamMat, "Fut");
                    beam.transform.localPosition = new Vector3(0f, 3f, 0f);
                }
                else AddPart(spin, _coinMesh, _coinMat, "Piece");
            }
            else if (kind == ItemKind.Utility)
            {
                spin.localPosition = new Vector3(0f, 0.35f, 0f);
                var c = ItemCatalog.Color(s.Id);
                AddPart(spin, _bagMesh, Glow("hf_u_" + s.Id, new Color(c.X, c.Y, c.Z), 0.15f, 0.2f, 0f), "Sac");
            }
            else
            {
                spin.localPosition = new Vector3(0f, 0.6f, 0f);
                spin.localScale = new Vector3(1f, 1.4f, 1f);
                var c = ItemCatalog.Color(s.Id);
                AddPart(spin, _starMesh, Glow("hf_c_" + s.Id, new Color(c.X, c.Y, c.Z), 0.6f, 0.4f, 0f), "Etoile");
            }
            _views.Add(v);
        }

        /// <summary>Chaque image : objets visibles selon l'état de la simulation, rotation et flottement.</summary>
        public void Render(double simTime, float dt)
        {
            _t += dt;
            foreach (var v in _views)
            {
                bool on = _items.IsAvailable(v.Spawn, simTime, _inv);
                if (v.Root.gameObject.activeSelf != on) v.Root.gameObject.SetActive(on);
                if (!on) continue;
                // La pièce spéciale change d'endroit à chaque apparition : sa vue suit la simulation.
                if (v.Spawn.Id == SpecialCoins.Id)
                {
                    v.Root.position = Conv.ToUnity(v.Spawn.Pos);
                    v.BaseY = v.Root.position.y;
                }
                v.Root.Rotate(Vector3.up, v.Coin ? 120f * dt : 40f * dt, Space.Self);
                float bob = 0.1f * Mathf.Sin(_t * 2.2f + v.Phase);
                var p = v.Root.position;
                v.Root.position = new Vector3(p.x, v.BaseY + bob, p.z);
            }
        }

        // ------------------------------------------------------------ maillages et matériaux

        static Mesh Cylinder(float r, float h)
        {
            var k = new MeshKit();
            k.Cylinder(new Vector3(0f, -h * 0.5f, 0f), new Vector3(0f, h * 0.5f, 0f), r, r, 18, true);
            return k.ToMesh();
        }

        static Mesh Box(Vector3 half)
        {
            var k = new MeshKit();
            k.Box(Vector3.zero, half, Quaternion.identity);
            return k.ToMesh();
        }

        static Mesh Sphere(float r)
        {
            var k = new MeshKit();
            k.Sphere(Vector3.zero, r, 12, 8);
            return k.ToMesh();
        }

        static Material Glow(string key, Color c, float emission, float smooth, float metal)
        {
            var m = GliderMaterials.Lit(key, c, smooth, metal);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * emission);
            return m;
        }

        static GameObject AddPart(Transform parent, Mesh mesh, Material mat, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
