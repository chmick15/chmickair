using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using ChMickair.Game.Shop;
using UnityEditor.SceneManagement;
using UnityEngine;

// v25 (accessoires) : chaque accessoire essayé (« Probar ») dans l'aperçu de la boutique, en vue Accessoires, puis un vol
// avec tous les accessoires possédés (en jeu). Une image par accessoire et par taille de texte de la boutique.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25AccessoryCaptures.Run -captureDir <dossier>
//     -captureSizes 1280x720 -captureScales 0
// Sortie : <dossier>/acc_<accessoire>_essai.png (et acc_<accessoire>_sans_essai.png), acc_vol_tous.png.
namespace ChMickair.EditorTools
{
public static class V25AccessoryCaptures
{
    static readonly string[] Accessories = { "acc_glasses", "acc_vario", "acc_gps", "acc_radio", "acc_anemo", "acc_flask" };

    public static void Run()
    {
        string root = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v25_accessoires"));
        Directory.CreateDirectory(root);
        string[] sizes = (Arg("-captureSizes") ?? "1280x720").Split(',');
        int oldScale = GameSettings.TextScaleIndex;
        int oldLang = Loc.LangIndex;
        GameSettings.SetLanguage(0);
        GameSettings.SetTextScaleIndex(0);
        foreach (var size in sizes)
        {
            var wh = size.Split('x');
            V24DefisCaptures._w = int.Parse(wh[0]);
            V24DefisCaptures._h = int.Parse(wh[1]);
            foreach (var id in Accessories)
            {
                V24DefisCaptures.ClearStaleSubscribers();
                var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
                inv.Articles.Add("wing_niko_bio_s_origine");
                var boot = Open(inv, out var game);
                game.OpenShop();
                V24DefisCaptures.Frames(boot, 0.5f);
                var shop = game.ShopWindow;
                shop.SelectGroup(ShopWindow.Group.Accessory);
                shop.Select(id);
                V24DefisCaptures.Frames(boot, 0.4f);
                V24DefisCaptures.Shot(boot.Cam, root, id + "_sans_essai_" + size);
                shop.ToggleTry();
                V24DefisCaptures.Frames(boot, 0.5f);
                V24DefisCaptures.Shot(boot.Cam, root, id + "_essai_" + size);
                shop.ToggleTry();
                V24DefisCaptures.Frames(boot, 0.2f);
            }
            // En jeu : tous les accessoires possédés, en vol, 3e personne.
            V24DefisCaptures.ClearStaleSubscribers();
            var all = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            all.Articles.Add("wing_niko_bio_s_origine");
            foreach (var id in Accessories) all.Articles.Add(id);
            foreach (var id in Accessories) all.Equip(id);
            var vb = Open(all, out var vg);
            GameSettings.SetViewMode(true, 2);
            vb.StartFlightForBench(250f, 0f);
            V24DefisCaptures.Frames(vb, 2.5f);
            V24DefisCaptures.Shot(vb.Cam, root, "acc_vol_tous_" + size);
            GameSettings.SetViewMode(true, 1);
        }
        GameSettings.SetLanguage(oldLang);
        GameSettings.SetTextScaleIndex(oldScale);
        Debug.Log("[Ch'Mickair] v25 accessoires → " + root);
    }

    static ValleyBootstrap Open(Inventory inv, out HikeFlyGame game)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
        var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
        boot.EnsureInit();
        game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v25_acc.json"));
        boot.ApplyEquipment(inv);
        boot.TeleportTo(boot.Region.Poi("deco_alpages"));
        V24DefisCaptures.Frames(boot, 0.6f);
        return boot;
    }

    static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }
}
}
