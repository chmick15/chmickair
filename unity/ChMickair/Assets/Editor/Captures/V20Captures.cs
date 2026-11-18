using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v20 (bloquants 2, 4 des tests v19) : fiches de la boutique en 1280×720 et 1600×900 (voiles, sellettes,
// vêtements, marche, accessoires : rien ne sort du cadre, le détail défile), et menu « Au sol » après un posé sous
// secours (secours à remballer en première ligne). Inventaire d'essai, sauvegarde temporaire : la sauvegarde du joueur
// n'est jamais écrite.
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V20Captures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V20Captures
    {
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/v20";
            Directory.CreateDirectory(dir);
            GroundCaptures.RescueMenu(dir);
            Shop(dir);
            Debug.Log("[Ch'Mickair] Captures v20 terminées → " + dir);
        }

        static void Shop(string dir)
        {
            var inv = new Inventory { Coins = 500 };
            inv.Articles.Add("wing_niko_ecole_m_origine");
            inv.Articles.Add("jacket_alpin_rouge");
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v20.json"));
            Frames(boot, 0.5f);
            game.OpenShop();
            Frames(boot, 0.5f);

            // Une fiche de chaque famille : voiles (la plus chargée et les autres), sellette et secours, vêtements,
            // marche, accessoires. Chacune en 1280×720 (cible du bloquant) puis en 1600×900.
            var picks = new[]
            {
                "wing_piej_cross_m_origine", "wing_niko_ecole_m_origine", "wing_nanard_mini_m_origine",
                ShopCatalog.Of(ShopSlot.Harness)[0].Id, ShopCatalog.Of(ShopSlot.Rescue)[ShopCatalog.Of(ShopSlot.Rescue).Count - 1].Id,
                ShopCatalog.Of(ShopSlot.Jacket)[0].Id, ShopCatalog.Of(ShopSlot.Helmet)[0].Id, ShopCatalog.Of(ShopSlot.Gloves)[0].Id,
                ShopCatalog.Of(ShopSlot.Pants)[0].Id, ShopCatalog.Of(ShopSlot.Shoes)[0].Id,
                ShopCatalog.Of(ShopSlot.Accessory)[0].Id,
            };
            foreach (var id in picks)
            {
                game.ShopWindow.Select(id);
                Frames(boot, 1.0f);   // le temps que les vignettes de la liste arrivent (une par image)
                string name = "v20_fiche_" + id;
                Shot(boot.Cam, dir, name + "_1280x720", 1280, 720);
                Shot(boot.Cam, dir, name + "_1600x900", 1600, 900);
                Debug.Log("[Ch'Mickair] v20 fiche " + id + " : " + name + " (1280×720 et 1600×900)");
            }
            // Voile vue de dessous (v20, bouton « Dessous ») : même fiche, de l'autre côté, en 1280×720 et 1600×900.
            game.ShopWindow.Select("wing_piej_cross_m_origine");
            Frames(boot, 1.0f);
            typeof(ShopWindow).GetMethod("ToggleUnder", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game.ShopWindow, null);
            Frames(boot, 0.6f);
            Shot(boot.Cam, dir, "v20_fiche_voile_dessous_1280x720", 1280, 720);
            Shot(boot.Cam, dir, "v20_fiche_voile_dessous_1600x900", 1600, 900);
            game.CloseWindow();
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
