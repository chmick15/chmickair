using System;
using System.Collections;
using System.Globalization;
using ChMickair.Sim;
using UnityEngine;

// Banc d'essai de la voile dans le BUILD JOUEUR : mesure le coût de ParagliderView.Refresh (voile, suspentes,
// pilote ; tissu compris, pas 1/60 s) en vol et pendant l'étalage, puis quitte.
// Lancement : <app>/Contents/MacOS/ChMickair -batchmode -nographics -logFile <journal> --bench-parapente
// Sans l'argument, rien ne se passe. Journal : « [Ch'Mickair] Banc parapente … ».
namespace ChMickair.Game.Glider
{
    public static class ParagliderBench
    {
        const string Flag = "--bench-parapente";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a == Flag)
                {
                    new GameObject("BancParapente").AddComponent<Runner>();
                    return;
                }
        }

        sealed class Runner : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return null;
                yield return null;
                Run();
                Application.Quit();
            }

            static void Run()
            {
                const float dt = 1f / 60f;
                const int frames = 1200, warm = 60;
                var pg = FlightBench.Make(WingSpec.Default(), 300f);
                var view = ParagliderView.Create(null, pg);
                view.GroundHeight = (x, z) => 0f;
                view.enabled = false;   // pas de LateUpdate : seule la mesure tourne
                var sw = new System.Diagnostics.Stopwatch();

                double vol = 0;
                for (int f = 0; f < frames + warm; f++)
                {
                    float t = f * 0.02f;
                    view.Pose = new GliderPose
                    {
                        BrakeLeft = 0.5f + 0.5f * Mathf.Sin(t),
                        BrakeRight = 0.5f + 0.5f * Mathf.Cos(t * 0.7f),
                        Speedbar = 0.5f + 0.5f * Mathf.Sin(t * 0.3f),
                        WeightShift = Mathf.Sin(t * 0.5f) * 0.6f,
                    };
                    view.StepTime = dt;
                    sw.Restart();
                    view.Refresh();
                    sw.Stop();
                    if (f >= warm) vol += sw.Elapsed.TotalMilliseconds;
                }

                double etal = 0;
                for (int f = 0; f < frames + warm; f++)
                {
                    float p = 0.5f + 0.5f * Mathf.Sin(f * 0.05f);
                    view.Pose = new GliderPose
                    {
                        WingLaidOut = true, Stowing = true, Stow = p, Standing = true,
                        Kneel = Ramp(0f, 0.12f, p) * (1f - Ramp(0.88f, 1f, p)),
                    };
                    view.StepTime = dt;
                    sw.Restart();
                    view.Refresh();
                    sw.Stop();
                    if (f >= warm) etal += sw.Elapsed.TotalMilliseconds;
                }

                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] Banc parapente (build joueur) : vol {0:F3} ms par image ; étalage et rangement {1:F3} ms par image (Refresh, tissu compris, moyenne sur {2} images)",
                    vol / frames, etal / frames, frames));
            }

            static float Ramp(float a, float b, float x)
            {
                float t = Mathf.Clamp01((x - a) / (b - a));
                return t * t * (3f - 2f * t);
            }
        }
    }
}
