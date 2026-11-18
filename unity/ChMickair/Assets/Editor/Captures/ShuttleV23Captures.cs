using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ChMickair.Game;
using ChMickair.Game.Audio;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v23 (navette, code secret, vélo) et banc sonore du pliage.
//   Captures : tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ShuttleV23Captures.Run -captureDir <dossier>
//   Son      : tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.ShuttleV23Captures.Sound -captureDir <dossier>
// Captures : navette en mouvement sur la route (3 images), carte « Code secret » (code inconnu, puis accepté), vélo à pied.
// Son : écrit les WAV du froissement et du gonflage (boucles répétées 3 fois, pour voir les raccords) et affiche les mesures
// (crête, RMS, plus grand saut d'échantillon, nombre de sauts > 0,5 = clics). Les sons sont ceux du jeu (Synth).
namespace ChMickair.EditorTools
{
    public static class ShuttleV23Captures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        static string _dir;
        static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../scratchpad/v23b"));
            Directory.CreateDirectory(_dir);

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v23.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
            var cam = boot.Cam;
            var hud = boot.Hud;
            var stop = boot.Shuttle.Stops["saint_aile"].Pos;
            boot.Walker.Teleport(SimMath.XZ(stop));
            Frames(boot, 0.6f);

            // Réglages : carte « Code secret ». Code inconnu, puis le code du vélo (sans casse ni accents).
            hud.OpenMenu(MainMenu.Tab.Settings);
            Frames(boot, 0.5f);
            ScrollSettingsToBottom();
            Frames(boot, 0.2f);
            Shot(cam, "reglages_code_secret_vide");
            var menu = Field<MainMenu>(hud, "_menu");
            TypeCode(menu, "bonjour");
            Frames(boot, 0.3f);
            Shot(cam, "reglages_code_inconnu");
            TypeCode(menu, "Bicícletà");
            Frames(boot, 0.3f);
            Shot(cam, "reglages_code_accepte");
            hud.CloseOverlays();
            Frames(boot, 0.5f);

            // Vélo débloqué : message du jeu, puis vélo à pied.
            Debug.Log("[Ch'Mickair] Vélo débloqué : " + inv.BikeUnlocked);
            Frames(boot, 0.6f);
            Shot(cam, "velo_message");
            boot.Walker.Teleport(SimMath.XZ(boot.Region.PoiPosition("saint_aile")));
            Frames(boot, 2.5f);
            Shot(cam, "velo_a_pied");

            // Navette : départ de Saint-Aile (premier trajet offert), trois images successives sur la route.
            boot.Walker.Teleport(SimMath.XZ(stop));
            Frames(boot, 0.3f);
            game.DepartShuttle("saint_aile", "port_thermique");
            Frames(boot, 4f);
            Shot(cam, "navette_1_depart");
            Frames(boot, 10f);
            Shot(cam, "navette_2_route");
            Frames(boot, 10f);
            Shot(cam, "navette_3_route");
            Debug.Log("[Ch'Mickair] Captures v23 terminées → " + _dir);
        }

        /// <summary>Fait défiler la page des Réglages (contenu de 850 px à 100 %) jusqu'en bas : la carte du code est visible.</summary>
        static void ScrollSettingsToBottom()
        {
            foreach (var sr in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None))
                if (sr.name == "Zone défilante" && sr.content != null && Mathf.Abs(sr.content.sizeDelta.y - 850f) < 1f)
                    sr.verticalNormalizedPosition = 0f;
        }

        /// <summary>Saisit `text` dans le champ de code de la carte, puis « Valider » (même chemin que le bouton).</summary>
        static void TypeCode(MainMenu menu, string text)
        {
            var field = Field<TMP_InputField>(menu, "_secretField");
            if (field != null) field.text = text;
            typeof(MainMenu).GetMethod("CommitSecretCode", Priv)?.Invoke(menu, null);
        }

        static T Field<T>(object o, string name) where T : class
            => o?.GetType().GetField(name, Priv)?.GetValue(o) as T;

        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Backpack };
            var rescue = ShopCatalog.Of(ShopSlot.Rescue).First(a => a.Id != ShopCatalog.DefaultRescue).Id;
            string[] items = {
                "wing_niko_ecole_m_origine", "harness_light_gris", "jacket_alpin_rouge", "helmet_pro_bleu", "gloves_cuir_noir", rescue
            };
            foreach (var id in items) inv.Articles.Add(id);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("harness_light_gris");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            inv.Equip(rescue);
            return inv;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string name)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            string path = Path.Combine(_dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] Capture " + path);
        }

        // ------------------------------------------------------------------
        // Banc sonore
        // ------------------------------------------------------------------

        /// <summary>Pliage (froissement, boucle de 1,9 s) et gonflage : WAV dans le dossier et mesures dans le journal.</summary>
        public static void Sound()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../scratchpad/v23b"));
            Directory.CreateDirectory(_dir);
            Bench("pliage_froissement", Synth.Rustle(2f, 31));
            Bench("gonflage", Synth.Loop(Synth.Flapping(2f, 2), 0.1f));
            Bench("etalage_froissement_lent", Synth.Rustle(2f, 47));
        }

        static void Bench(string name, float[] loop)
        {
            // Trois répétitions : un raccord de boucle qui claque apparaîtrait à chaque jointure.
            var x = new float[loop.Length * 3];
            for (int r = 0; r < 3; r++) Array.Copy(loop, 0, x, r * loop.Length, loop.Length);
            float peak = 0f, sum = 0f, maxJump = 0f;
            int clicks = 0;
            for (int i = 0; i < x.Length; i++)
            {
                peak = Mathf.Max(peak, Mathf.Abs(x[i]));
                sum += x[i] * x[i];
                if (i > 0)
                {
                    float j = Mathf.Abs(x[i] - x[i - 1]);
                    maxJump = Mathf.Max(maxJump, j);
                    if (j > 0.5f) clicks++;
                }
            }
            float seam = Mathf.Abs(loop[loop.Length - 1] - loop[0]);
            float rms = Mathf.Sqrt(sum / x.Length);
            WriteWav(Path.Combine(_dir, name + ".wav"), x);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Ch'Mickair] Son {0} : durée {1:0.00} s, crête {2:0.000}, RMS {3:0.000}, plus grand saut {4:0.000}, sauts > 0,5 : {5}, raccord {6:0.000}, {7}",
                name, loop.Length / (float)Synth.Rate, peak, rms, maxJump, clicks, seam,
                peak < 0.9f && clicks == 0 ? "OK" : "À REVOIR"));
        }

        static void WriteWav(string path, float[] x)
        {
            using (var fs = File.Create(path))
            using (var bw = new BinaryWriter(fs))
            {
                int dataBytes = x.Length * 2;
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);                 // PCM
                bw.Write((short)1);                 // mono
                bw.Write(Synth.Rate);
                bw.Write(Synth.Rate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                foreach (float v in x) bw.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
            }
        }

        static int ArgInt(string name, int fallback)
        {
            string s = Arg(name);
            return s != null && int.TryParse(s, out int v) ? v : fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
