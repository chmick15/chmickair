using System.IO;
using ChMickair.Game;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v33 (lots V33-SPEEDFLY, V33-SPEEDFLY-2 puis V33-SPEEDFLY-DECO) : le Couloir du Speedfly avec graphismes, depuis le départ, à mi-couloir,
// vue haute et vers le posé. Pilote équipé comme le conseil du stage (Cometa 1, sellette légère, casque intégral). Repère : le
// couloir suit la ligne de pente du lieu du stage (StageCatalog.SpeedflySiteId, « deco_couloir_speedfly » depuis V33-SPEEDFLY-2 :
// pente raide au-dessus du hameau de la Brise) (« along » = m dans la pente, « lat » = m à droite).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33SpeedflyCaptures.Run
// Rendu GPU requis (sans --nographics). Sortie : unity/ChMickair/Captures/v33_speedfly2/*.png, 1600 × 900 (ou -captureDir <dossier>).
// V33-SPEEDFLY-DECO : départ descendu de 232 m (juste au-dessus de la barre à 45-50°) ; vue de côté du départ ajoutée (1b) ;
// mi-couloir et vue haute ramenés au milieu du nouveau tracé (843 m).
namespace ChMickair.EditorTools
{
    public static class V33SpeedflyCaptures
    {
        static string _dir;

        public static void Run()
        {
            int w = 1600, h = 900;
            _dir = SchoolCaptures.Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_speedfly2"));
            Directory.CreateDirectory(_dir);
            GameSettings.SetLanguage(0);
            var inv = new Inventory { PilotName = "Zoé", Coins = 30 };
            foreach (var art in new[] { "chmick_cometa", "harness_light", "helmet_pro" }) { inv.GrantArticle(art); inv.Equip(art); }
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var cam = boot.Cam;
            var site = boot.Region.Poi(StageCatalog.SpeedflySiteId);
            float landAlong = StageCatalog.SpeedflyTargetM;
            float h0 = site.HeadingDeg * Mathf.Deg2Rad;
            var fwd = new Vector2(Mathf.Sin(h0), -Mathf.Cos(h0));
            var right = new Vector2(-fwd.y, fwd.x);
            Vector2 At(float along, float lat) => new Vector2(site.X, site.Z) + fwd * along + right * lat;
            SN.Vector3 Air(float along, float lat, float aglM)
            {
                var p = At(along, lat);
                return new SN.Vector3(p.x, boot.Region.GroundAt(p.x, p.y) + aglM, p.y);
            }
            Debug.Log($"[Ch'Mickair] v33 speedfly : décollage ({site.X:F0}, {site.Z:F0}) cap {site.HeadingDeg:F1}, sol {boot.Region.GroundAt(site.X, site.Z):F1} m");

            // 1. Au départ : le pilote au décollage, regard vers la pente.
            boot.TeleportTo(site);
            SchoolCaptures.Frames(boot, 1.0f);
            SchoolCaptures.Shot(cam, _dir, "v33_speedfly2_1_depart", w, h);

            // 1b. Le départ vu de côté : caméra 70 m à gauche de la ligne, 20 m au-dessus du sol du départ, regard sur la course
            //     (pente régulière de 27°) et la barre à 45-50° qui suit.
            Vector3 ToUnity(Vector2 xz, float y) => new Vector3(xz.x, y, -xz.y);   // Unity : z = −z simulation
            var sideEye = At(10f, -70f);
            var sideLook = At(25f, 0f);
            float g0 = boot.Region.GroundAt(site.X, site.Z);
            var eye1 = ToUnity(sideEye, g0 + 20f);
            var look1 = ToUnity(sideLook, boot.Region.GroundAt(sideLook.x, sideLook.y));
            cam.transform.SetPositionAndRotation(eye1, Quaternion.LookRotation(look1 - eye1));
            SchoolCaptures.Shot(cam, _dir, "v33_speedfly2_1b_depart_de_cote", w, h);

            // 2. Mi-couloir : en vol à 25 m au-dessus du sol, au cœur de la partie la plus raide, cap sur la pente (vue de suivi).
            boot.StartFlightAt(Air(300f, 0f, 25f), site.HeadingDeg);
            SchoolCaptures.Frames(boot, 1.5f);
            SchoolCaptures.Shot(cam, _dir, "v33_speedfly2_2_mi_couloir", w, h);

            // 3. Vue haute du couloir (de profil) : caméra posée à la main, 700 m à gauche du tracé et 250 m au-dessus du relief, regard
            //    sur le milieu du couloir : on voit la pente, le décollage en haut et le replat du posé en bas.
            var eyeXz = At(420f, -700f);
            var lookXz = At(420f, 0f);
            var eye = ToUnity(eyeXz, boot.Region.GroundAt(lookXz.x, lookXz.y) + 250f);
            var look = ToUnity(lookXz, boot.Region.GroundAt(lookXz.x, lookXz.y));
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            SchoolCaptures.Shot(cam, _dir, "v33_speedfly2_3_vue_haute", w, h);

            // 4. Vers le posé : en vol à 20 m, 130 m avant le posé (dans le replat au pied du couloir).
            boot.StartFlightAt(Air(landAlong - 130f, 0f, 20f), site.HeadingDeg);
            SchoolCaptures.Frames(boot, 1.5f);
            SchoolCaptures.Shot(cam, _dir, "v33_speedfly2_4_vers_pose", w, h);
            Debug.Log("[Ch'Mickair] v33 speedfly captures : " + _dir);
        }
    }
}
