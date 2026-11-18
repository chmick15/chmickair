using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v25 (pièces) : pièce du sentier ramassée puis revenue hors de vue, pièce spéciale (message, monde, carte),
// trajet à pied (indicateur) puis arrivée avec le gain. FR ou ES, 1600×900 à 100 % ou 1280×720 à 150 %.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25CoinCaptures.Run -captureLang fr,es -captureScales 0 -captureW 1600 -captureH 900
// Images : docs/captures/jeu/v25_pieces_<écran>__<langue>_<échelle>_<largeur>x<hauteur>.png. Inventaire d'essai (pas de sauvegarde).
namespace ChMickair.EditorTools
{
    public static class V25CoinCaptures
    {
        const float Dt = 1f / 60f;
        /// <summary>Pas d'une image de marche : 0,1 s de temps simulé (12 pas, le maximum de l'horloge).</summary>
        const float WalkDt = 0.1f;
        static string _dir, _tag = "";
        static int _w, _h;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(_dir);
            var langs = (Arg("-captureLang") ?? "fr,es").Split(',');
            // Ensemble de tailles : « largeur x hauteur x réglage de texte » (0 = 100 %, 2 = 150 %), séparés par des virgules.
            var sets = (Arg("-captureSets") ?? "1600x900x0,1280x720x2").Split(',');
            int oldLang = Loc.LangIndex, oldScale = GameSettings.TextScaleIndex;
            try
            {
                foreach (var langArg in langs)
                {
                    foreach (var set in sets)
                    {
                        var parts = set.Split('x');
                        _w = int.Parse(parts[0]);
                        _h = int.Parse(parts[1]);
                        int scale = int.Parse(parts[2]);
                        V24DefisCaptures.ClearStaleSubscribers();
                        GameSettings.SetLanguage(langArg == "es" ? 2 : langArg == "en" ? 1 : 0);
                        GameSettings.SetTextScaleIndex(scale);
                        _tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                        Debug.Log("[Ch'Mickair] v25 pièces : " + _tag + " → " + _dir);
                        Coins();
                        Special();
                        Trip();
                    }
                }
            }
            finally
            {
                PlayerPrefs.SetInt("cm.lang", oldLang);
                PlayerPrefs.SetInt("cm.textscale", oldScale);
                PlayerPrefs.Save();
            }
        }

        // ------------------------------------------------------------------ scénarios

        /// <summary>Une pièce du sentier : avant, ramassée, puis revenue à sa place (dix minutes de jeu plus tard, joueur loin).</summary>
        static void Coins()
        {
            var inv = NewInventory();
            var boot = Open(inv, out var game);
            var coin = game.Objects.Spawns.First(s => s.Id == "coin" && s.Respawn && s.Key.StartsWith("coin:", StringComparison.Ordinal));
            var p = coin.Pos;
            boot.Walker.Teleport(new SN.Vector2(p.X - 4f, p.Z));
            Frames(boot, 0.5f);
            Shot(boot.Cam, "sentier_avant");
            boot.Walker.Teleport(new SN.Vector2(p.X, p.Z));
            Frames(boot, 0.4f);
            Shot(boot.Cam, "sentier_prise");
            inv.AddPlayTime(WorldItems.RespawnCoinS + 1.0);
            boot.Walker.Teleport(new SN.Vector2(p.X - 34f, p.Z));
            Frames(boot, 0.5f);
            var q = Conv.ToUnity(p);
            boot.Cam.transform.position = q + new Vector3(0f, 2.2f, -4.5f);
            boot.Cam.transform.LookAt(q + Vector3.up * 0.2f);
            Shot(boot.Cam, "sentier_revenue");
        }

        /// <summary>Pièce spéciale : son apparition (message), la pièce dans le monde, la carte avec sa catégorie.</summary>
        static void Special()
        {
            var inv = NewInventory();
            var boot = Open(inv, out var game);
            var trail = boot.Region.Trails.First(t => t.Points.Length > 40);
            var mid = trail.Points[trail.Points.Length / 2];
            boot.Walker.Teleport(mid);
            inv.AddPlayTime(SpecialCoins.FirstAtS + 1.0);
            Frames(boot, 0.4f);
            Shot(boot.Cam, "speciale_message");
            var sp = game.Objects.Spawns.First(s => s.Id == SpecialCoins.Id);
            var q = Conv.ToUnity(sp.Pos);
            boot.Cam.transform.position = q + new Vector3(0f, 3.5f, -7f);
            boot.Cam.transform.LookAt(q + Vector3.up * 0.5f);
            Shot(boot.Cam, "speciale_monde");
            boot.Hud.ShowMap();
            Frames(boot, 0.5f);
            Shot(boot.Cam, "speciale_carte");
        }

        /// <summary>Trajet à pied entre deux lieux d'un sentier : indicateur en marche, puis arrivée avec le gain.</summary>
        static void Trip()
        {
            var inv = NewInventory();
            var boot = Open(inv, out var game);
            var trail = boot.Region.Trails
                .Where(t => boot.Region.Poi(t.From) != null && boot.Region.Poi(t.To) != null && t.LengthM >= 1000f && t.LengthM <= 3000f)
                .OrderBy(t => t.LengthM).FirstOrDefault();
            if (trail == null) { Debug.LogError("[Ch'Mickair] v25 : aucun sentier entre deux lieux pour le trajet."); return; }
            boot.TeleportTo(boot.Region.Poi(trail.From));
            Frames(boot, 0.5f);
            var path = new List<SN.Vector3>();
            foreach (var p in trail.Points) path.Add(new SN.Vector3(p.X, boot.Region.Hf.HeightAt(p.X, p.Y), p.Y));
            boot.Walker.FollowRoute(path, "trip");
            // Vitesse ×16 (troisième réglage de la marche, R) : deux pressions sur T pendant le trajet.
            WalkFrames(boot, new PlayInput { TravelPressed = true }, 1);
            WalkFrames(boot, new PlayInput { TravelPressed = true }, 1);
            WalkFrames(boot, new PlayInput(), 160);
            Shot(boot.Cam, "trajet_indicateur");
            // Entrée : arrivée immédiate ; le trajet compte comme marché (distance et montée).
            WalkFrames(boot, new PlayInput { SkipPressed = true }, 1);
            Frames(boot, 0.3f);
            Shot(boot.Cam, "arrivee_arrivee");
            // Le message du gain passe après le message d'arrivée (6 s, file d'attente) : on attend son tour.
            Frames(boot, 6.5f);
            Shot(boot.Cam, "arrivee_gain");
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Inventaire d'essai : quelques pièces, pas de sauvegarde (PlayerInventory.UseForTests).</summary>
        static Inventory NewInventory()
        {
            var inv = new Inventory { Coins = 40 };
            PlayerInventory.UseForTests(inv);
            return inv;
        }

        static ValleyBootstrap Open(Inventory inv, out HikeFlyGame game)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v25_pieces.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            return boot;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        /// <summary>`n` images de marche (0,1 s de temps simulé chacune) avec l'entrée donnée (répétée).</summary>
        static void WalkFrames(ValleyBootstrap boot, PlayInput input, int n)
        {
            for (int i = 0; i < n; i++)
            {
                boot.Frame(WalkDt, input);
                input = new PlayInput();   // une pression ne vaut qu'une image
            }
        }

        static void Shot(Camera cam, string screen)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, "v25_pieces_" + screen + "__" + _tag + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static int ArgInt(string name, int fallback)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name && int.TryParse(a[i + 1], out int v)) return v;
            return fallback;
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
