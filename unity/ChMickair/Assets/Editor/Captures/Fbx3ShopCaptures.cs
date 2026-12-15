using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Agent 3/3 du pilote FBX : écran RÉEL de la boutique (fenêtre, liste, aperçu 3D du pilote FBX) avec une tenue, des couvre-chefs et un tour de cou.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Fbx3ShopCaptures.Run -captureDir <dossier> [-sex woman]
// Rendu GPU requis (sans --nographics). Inventaire d'essai ; la sauvegarde du joueur n'est jamais écrite.
namespace ChMickair.EditorTools
{
    public static class Fbx3ShopCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = ParagliderCaptures.Arg("-captureDir") ?? "Captures/boutique_fbx3";
            bool woman = ParagliderCaptures.Arg("-sex") == "woman";
            string sx = woman ? "femme" : "homme";
            Directory.CreateDirectory(dir);
            var inv = new Inventory { Coins = 400, PilotSex = woman ? PilotSex.Woman : PilotSex.Man };
            foreach (var a in new[] { "jacket_pull_noir", "pants_rando_kaki", "shoes_basses_noir", "cap_std_rouge", "neck_gaiter_bleu" }) inv.Articles.Add(a);
            foreach (var a in new[] { "jacket_pull_noir", "pants_rando_kaki", "shoes_basses_noir" }) inv.Equip(a);
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_capture3.json"));
            var cam = boot.Cam;
            for (int i = 0; i < 30; i++) boot.Frame(Dt, new PlayInput());
            game.OpenShop();
            Frames(boot, 0.6f);
            foreach (var (slot, art, name) in new (ShopSlot, string, string)[]
            {
                (ShopSlot.Jacket, "jacket_pull_lilas", "01_pull_lilas"),
                (ShopSlot.Pants, "pants_pantacourt_sable", "02_pantacourt"),
                (ShopSlot.Headwear, "cap_std_rouge", "03_casquette_rouge"),
                (ShopSlot.Headwear, "beanie_pompon_orange", "04_bonnet_pompon"),
                (ShopSlot.Neck, "neck_gaiter_bleu", "05_tour_de_cou"),
                (ShopSlot.Neck, "neck_fleece_olive", "06_tour_de_cou_polaire"),
                (ShopSlot.Helmet, "helmet_pro_noir", "07_casque_integral"),
            })
            {
                game.ShopWindow.SelectSlot(slot);
                Frames(boot, 0.3f);
                game.ShopWindow.Select(art);
                Frames(boot, 0.6f);
                var tex = HudCapture.Frame(cam, W, H);
                File.WriteAllBytes(Path.Combine(dir, "boutique_" + sx + "_" + name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            Debug.Log("[Ch'Mickair] Captures boutique fbx3 → " + dir);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }
    }
}
