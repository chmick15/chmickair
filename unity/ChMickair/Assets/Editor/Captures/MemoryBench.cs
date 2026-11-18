using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Banc mémoire des voiles (v20, bloquant 6 des tests v19) : construit puis détruit des voiles et compte les textures,
// maillages et matériaux de la scène avant/après. Deux passes : 20 voiles du même design (le cache doit servir),
// puis 20 designs différents (un coloris chacun). Sortie : lignes « [Ch'Mickair] MemoryBench … » dans le journal.
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.MemoryBench.Run
namespace ChMickair.EditorTools
{
    public static class MemoryBench
    {
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Report("départ");
            Pass("même design x20", i => GearLook.DesignFromMain(new Color(0.9f, 0.14f, 0.10f)));
            Pass("20 designs différents", i => GearLook.DesignFromMain(Color.HSVToRGB(i / 20f, 0.7f, 0.9f)));
            Pass("même design x20 (après)", i => GearLook.DesignFromMain(new Color(0.9f, 0.14f, 0.10f)));
            Report("fin");
        }

        static void Pass(string label, System.Func<int, WingDesign> design)
        {
            int t0 = Count<Texture2D>(), m0 = Count<Mesh>(), mat0 = Count<Material>();
            var before = Ids<Mesh>();
            var beforeMat = Ids<Material>();
            for (int i = 0; i < 20; i++)
            {
                var sim = GliderSimAdapter.CreateDisplayGlider();
                var view = ParagliderView.Create(null, sim, design(i));
                view.ReleaseAssets();   // comme OnDestroy à l'exécution (absent en édition)
                Object.DestroyImmediate(view.gameObject);
            }
            Debug.Log($"[Ch'Mickair] MemoryBench {label} : textures {Count<Texture2D>()} ({Signed(Count<Texture2D>() - t0)}), " +
                      $"maillages {Count<Mesh>()} ({Signed(Count<Mesh>() - m0)}), matériaux {Count<Material>()} ({Signed(Count<Material>() - mat0)})");
            // Diagnostic : noms des objets restés en mémoire (aide à trouver une fuite).
            var names = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) if (!before.Contains(m)) Tally(names, "Mesh " + m.name);
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) if (!beforeMat.Contains(m)) Tally(names, "Material " + m.name);
            foreach (var kv in names) Debug.Log($"[Ch'Mickair] MemoryBench   {kv.Key} x{kv.Value}");
        }

        static System.Collections.Generic.HashSet<Object> Ids<T>() where T : Object
        {
            var set = new System.Collections.Generic.HashSet<Object>();
            foreach (var o in Resources.FindObjectsOfTypeAll<T>()) set.Add(o);
            return set;
        }

        static void Tally(System.Collections.Generic.Dictionary<string, int> d, string key)
        {
            d.TryGetValue(key, out int n);
            d[key] = n + 1;
        }

        static void Report(string label)
        {
            Debug.Log($"[Ch'Mickair] MemoryBench {label} : textures {Count<Texture2D>()}, maillages {Count<Mesh>()}, matériaux {Count<Material>()}");
        }

        static string Signed(int n) => n >= 0 ? "+" + n : n.ToString();

        static int Count<T>() where T : Object => Resources.FindObjectsOfTypeAll<T>().Length;
    }
}
