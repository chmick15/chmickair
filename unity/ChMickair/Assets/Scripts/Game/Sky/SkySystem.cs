using System.IO;
using System.Reflection;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Installation automatique du ciel dans la scène « Vallee » (aucune modification de la scène).
// La météo vient de ValleyBootstrap.Instance.Weather ; à défaut, une météo propre est créée
// (même préréglage que le menu : journée de cross, 11 h), avancée par le temps de jeu.
namespace ChMickair.Game.Sky
{
    public sealed class SkySystem : MonoBehaviour
    {
        public SkyQuality Quality = SkyQuality.High;
        public float Coverage = 1f;          // couverture générale (0..1.5) : multiplie la carte des nuages
        public float ClockSpeed = 1f;       // vitesse de la journée quand la météo est propre à ce composant

        const string SceneName = "Vallee";
        // Carte des nuages recalculée à 2 Hz (v20 ; 4 Hz avant) : les cumulus bougent lentement.
        const float ApplyInterval = 0.5f;
        const float SearchTimeout = 1.0f;

        SkyRig _rig;
        bool _bloomOn = true;
        Weather _weather;
        bool _ownWeather;
        float _applyTimer;
        float _startTime = -1f;
        Camera _cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InstallInValley()
        {
            // v22 : la Vallée n'est plus la première scène (écran titre) : on installe aussi à chaque chargement de scène.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryInstall(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryInstall(scene);

        static void TryInstall(Scene scene)
        {
            if (scene.name != SceneName) return;
            if (FindAnyObjectByType<SkySystem>() != null) return;
            new GameObject("Ciel (SkySystem)").AddComponent<SkySystem>();
        }

        void Start()
        {
            _startTime = Time.realtimeSinceStartup;
            _cam = Camera.main;
            EnsurePostProcessing(_cam);
            // Qualité des nuages et bloom : ceux du préréglage graphique, suivis à chaque changement (v20).
            GameSettings.Changed += ApplyFromSettings;
            ApplyFromSettings();
        }

        void ApplyFromSettings()
        {
            var g = GameSettings.Gfx;
            SetGraphics((SkyQuality)g.Sky, g.Bloom);
        }

        void Update()
        {
            if (_weather == null)
            {
                _weather = FindBootstrapWeather();
                if (_weather == null && Time.realtimeSinceStartup - _startTime > SearchTimeout)
                {
                    _weather = OwnWeather();
                    _ownWeather = true;
                }
                if (_weather == null) return;
            }
            // Recette du 23/12/2026 : la météo du jeu est REMPLACÉE à chaque changement de préréglage, d'heure ou d'épreuve. Le ciel la
            // relit donc à chaque image : sinon le soleil et les cumulus restaient ceux de l'ancienne météo (nuit à 13 h 40).
            var live = ValleyBootstrap.Instance != null ? ValleyBootstrap.Instance.Weather : null;
            if (live != null && live != _weather)
            {
                _weather = live;
                _ownWeather = false;
                _applyTimer = 0f;
            }
            if (_ownWeather) _weather.Step(Time.deltaTime);
            if (_cam == null)
            {
                _cam = Camera.main;
                EnsurePostProcessing(_cam);
            }
            if (_rig == null)
            {
                _rig = SkyRig.Create(Quality, _weather.Region);
                _rig.SetBloom(_bloomOn);
                _applyTimer = 0f;   // ciel neuf : appliqué tout de suite
            }

            _applyTimer -= Time.deltaTime;
            if (_applyTimer <= 0f)
            {
                _applyTimer = ApplyInterval;
                _rig.Apply(_weather, Coverage);
            }
            if (_cam != null) _rig.Follow(_cam.transform.position);
        }

        void OnDestroy()
        {
            GameSettings.Changed -= ApplyFromSettings;
            if (_rig != null) _rig.Dispose();
            _rig = null;
        }

        /// <summary>Préréglage graphique (v20) : qualité des nuages et bloom. Changer la qualité refait le ciel au prochain
        /// image (les nuages et la carte sont reconstruits ; la météo ne change pas).</summary>
        public void SetGraphics(SkyQuality quality, bool bloom)
        {
            Quality = quality;
            _bloomOn = bloom;
            if (_rig == null) return;
            if (_rig.Quality != quality)
            {
                _rig.Dispose();
                _rig = null;          // recréé par Update avec la nouvelle qualité
                return;
            }
            _rig.SetBloom(bloom);
        }

        // ValleyBootstrap.Instance.Weather, lu par réflexion : le composant reste compilable
        // tant que ces propriétés ne sont pas publiques.
        static Weather FindBootstrapWeather()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            ValleyBootstrap boot = null;
            var inst = typeof(ValleyBootstrap).GetProperty("Instance", flags);
            if (inst != null) boot = inst.GetValue(null) as ValleyBootstrap;
            if (boot == null) boot = FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) return null;
            var prop = typeof(ValleyBootstrap).GetProperty("Weather", flags);
            if (prop != null) return prop.GetValue(boot) as Weather;
            var field = typeof(ValleyBootstrap).GetField("Weather", flags);
            return field != null ? field.GetValue(boot) as Weather : null;
        }

        Weather OwnWeather()
        {
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var w = Weather.FromSettings(region, 1, 11f, true, 1, false);
            w.DaySpeed = ClockSpeed;
            return w;
        }

        static void EnsurePostProcessing(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.requiresDepthTexture = true;   // nuages : bornés par la profondeur de la scène
        }
    }
}
