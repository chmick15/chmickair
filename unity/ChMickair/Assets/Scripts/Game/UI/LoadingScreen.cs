using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Scène « Chargement » (v19) : affiche l'écran de chargement (LoadingVeil) puis charge la scène « Vallee » en arrière-plan.
// La Vallée se construit à son réveil (ValleyBootstrap.Awake) et appelle LoadingVeil.Hide : l'écran se dissipe alors en
// fondu vers le jeu. La barre suit la durée minimale (3 s, pour lire l'astuce) et l'avancement réel du chargement ; elle
// reste sous 100 % (plafond 95 %) jusqu'à la construction de la Vallée (v20) : 100 % n'est atteint qu'à Hide.
namespace ChMickair.Game.UI
{
    public sealed class LoadingScreen : MonoBehaviour
    {
        public const string NextScene = "Vallee";
        const float MinShowS = 3f;

        IEnumerator Start()
        {
            LoadingVeil.Show();
            var op = SceneManager.LoadSceneAsync(NextScene);
            op.allowSceneActivation = false;   // la scène s'active quand l'écran est plein
            float t = 0f;
            while (t < MinShowS || op.progress < 0.9f)
            {
                t += Time.unscaledDeltaTime;
                float byTime = Mathf.Clamp01(t / MinShowS);
                float byLoad = Mathf.Clamp01(op.progress / 0.9f);
                LoadingVeil.SetProgress(0.95f * Mathf.Min(byTime, byLoad));
                yield return null;
            }
            // Pas de 100 % ici : la barre se remplit quand la Vallée est construite (LoadingVeil.Hide).
            yield return null;
            op.allowSceneActivation = true;
        }
    }
}
