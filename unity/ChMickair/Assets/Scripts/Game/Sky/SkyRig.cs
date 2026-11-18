using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Le ciel de la vallée : ciel physique (skybox), nuages volumétriques, soleil, ambiance,
// brume, post-traitement. Tout est piloté par une Weather (Sim) : ce script ne fait que
// traduire son état en réglages Unity. Utilisé à l'identique en jeu (SkySystem) et en
// capture éditeur (SkySetup).
namespace ChMickair.Game.Sky
{
    /// <summary>Qualité des nuages (v20) : liée au préréglage graphique (Bas, Moyen, Haut, Ultra).</summary>
    public enum SkyQuality { Low = 0, Medium = 1, High = 2, Ultra = 3 }

    public sealed class SkyRig
    {
        public const int MaxClouds = 64;
        public const float DomeRadius = 20000f;   // sphère des nuages, centrée sur la caméra (m)
        public const float SlabHeight = 1500f;    // hauteur maximale des cumulus au-dessus de la base (m)

        public SkyQuality Quality { get; }
        public Weather CurrentWeather { get; private set; }

        readonly GameObject _root;
        readonly Material _skyMat, _cloudMat, _mapMat;
        readonly RenderTexture _map;
        readonly Mesh _quad;
        readonly GameObject _dome;
        readonly Light _sun;
        readonly VolumeProfile _profile;
        readonly Bloom _bloom;
        readonly float _fogBase;
        readonly Vector4[] _cloudA = new Vector4[MaxClouds];
        readonly Vector4[] _cloudB = new Vector4[MaxClouds];

        static SkyRig _editorRig;

        SkyRig(SkyQuality q, RegionData region)
        {
            Quality = q;
            _root = new GameObject("CielChMickair");
            var p = Params(q);

            _skyMat = new Material(RequireShader("ChMickair/Sky")) { name = "ChMickair_Ciel" };
            _cloudMat = new Material(RequireShader("ChMickair/Clouds")) { name = "ChMickair_Nuages" };
            _mapMat = new Material(RequireShader("ChMickair/CloudMap")) { name = "ChMickair_CarteNuages" };

            // Carte des cumulus : couvre la zone détaillée du relief (texel ≈ 23 m en haute qualité).
            float size = region.Hf.SizeM;
            float cx = region.Hf.OriginX + size * 0.5f, cz = region.Hf.OriginZ + size * 0.5f;
            _map = new RenderTexture(p.MapRes, p.MapRes, 0, RenderTextureFormat.ARGBHalf)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ChMickairCarteNuages",
            };
            _map.Create();
            Shader.SetGlobalTexture("_ChCloudMap", _map);
            Shader.SetGlobalTexture("_ChNoise3D", CloudNoise.Get());
            Shader.SetGlobalVector("_ChMapCenter", new Vector4(cx, -cz, 0f, 0f));
            Shader.SetGlobalFloat("_ChMapSize", size);
            Shader.SetGlobalFloat("_ChMapRes", p.MapRes);
            Shader.SetGlobalFloat("_ChSlab", SlabHeight);
            Shader.SetGlobalFloat("_ChCloudSteps", p.CloudSteps);
            Shader.SetGlobalFloat("_ChLightSteps", p.LightSteps);
            Shader.SetGlobalFloat("_ChSkySamples", p.SkySamples);
            Shader.SetGlobalFloat("_ChSkyLightSamples", p.SkyLightSamples);
            Shader.SetGlobalFloat("_ChMaxDist", 22000f);
            Shader.SetGlobalFloat("_ChCloudFog", 1f / 16000f);
            Shader.SetGlobalFloat("_ChExtinction", 0.035f);
            _quad = QuadMesh();

            _mapMat.hideFlags = HideFlags.DontSave;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var sphereMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sphere);
            _dome = new GameObject("NuagesVolumetriques");
            _dome.transform.SetParent(_root.transform, false);
            _dome.transform.localScale = Vector3.one * (2f * DomeRadius);
            var mf = _dome.AddComponent<MeshFilter>();
            mf.sharedMesh = sphereMesh;
            var mr = _dome.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _cloudMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            _sun = FindSun();
            _fogBase = 0.000045f;

            // Ciel : skybox physique.
            RenderSettings.skybox = _skyMat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;

            // Post-traitement global : ACES, bloom (éblouissement du soleil), couleurs.
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "ChMickairCielPostTraitement";
            var tm = _profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var bloom = _profile.Add<Bloom>(true);
            bloom.intensity.Override(0.30f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.75f);
            _bloom = bloom;
            var ca = _profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.0f);
            ca.contrast.Override(6f);
            ca.saturation.Override(6f);
            var vol = new GameObject("CielPostTraitement");
            vol.transform.SetParent(_root.transform, false);
            var volume = vol.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = _profile;

            DynamicGI.UpdateEnvironment();
        }

        /// <summary>Crée le ciel (objets et matériaux) pour la région donnée.</summary>
        public static SkyRig Create(SkyQuality q, RegionData region) => new SkyRig(q, region);

        /// <summary>Capture éditeur : applique l'état du ciel à l'heure donnée à la scène ouverte
        /// (sans sauvegarder). Réutilise le même rig d'un appel à l'autre.</summary>
        public static SkyRig ApplyEditorState(RegionData region, float hour, float coverage, SkyQuality q = SkyQuality.High)
        {
            if (_editorRig == null) _editorRig = Create(q, region);
            _editorRig.Apply(WarmWeather(region, hour), coverage);
            return _editorRig;
        }

        /// <summary>Météo « figée » à l'heure donnée (le temps des thermiques est avancé pour que
        /// les cumulus existent) : cross de la journée type, sans faire avancer l'heure.</summary>
        public static Weather WarmWeather(RegionData region, float hour, float warmS = 900f, int seed = 1)
        {
            var w = Weather.FromSettings(region, 1, hour, true, seed, false);
            w.DaySpeed = 0f;
            for (double t = 0.0; t < warmS; t += 0.5) w.Update(t);
            return w;
        }

        /// <summary>Applique la météo : soleil, ambiance, brume, cumulus et carte des nuages.</summary>
        public void Apply(Weather w, float coverage)
        {
            CurrentWeather = w;
            float cloudBase = w.ConvectionTop();

            // Soleil : direction de la simulation, couleur et intensité selon la hauteur.
            Vector3 toSun = Conv.ToUnity(w.SunDirection()).normalized;
            float elev = toSun.y;
            float low = 1f - Smooth(0.04f, 0.40f, elev);             // soleil bas : orangé
            Color sunCol = Color.Lerp(new Color(1.00f, 0.96f, 0.90f), new Color(1.00f, 0.58f, 0.34f), low);
            float sunI = Mathf.Lerp(0.20f, 1.7f, Smooth(0.0f, 0.30f, elev));
            if (_sun != null)
            {
                _sun.color = sunCol;
                _sun.intensity = sunI;
                _sun.transform.rotation = Quaternion.LookRotation(-toSun, Mathf.Abs(toSun.y) > 0.98f ? Vector3.forward : Vector3.up);
            }
            Shader.SetGlobalVector("_ChSunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            Shader.SetGlobalColor("_ChSunColor", sunCol * Mathf.Lerp(0.2f, 1f, Smooth(0f, 0.25f, elev)));

            // Ambiance et brume : bleu de jour, orangé au couchant, sombre la nuit.
            float day = Smooth(-0.05f, 0.30f, elev);
            Color skyTop = Color.Lerp(new Color(0.05f, 0.07f, 0.13f), new Color(0.34f, 0.55f, 0.90f), day);
            Color horizon = Color.Lerp(new Color(0.12f, 0.12f, 0.16f), new Color(0.70f, 0.80f, 0.92f), day);
            horizon = Color.Lerp(horizon, new Color(0.95f, 0.68f, 0.48f), low * day);
            Color ground = Color.Lerp(new Color(0.04f, 0.04f, 0.05f), new Color(0.26f, 0.24f, 0.20f), day);
            RenderSettings.ambientSkyColor = skyTop * 0.9f;
            RenderSettings.ambientEquatorColor = horizon * 0.8f;
            RenderSettings.ambientGroundColor = ground * 0.6f;
            RenderSettings.fogColor = horizon;
            Shader.SetGlobalColor("_ChHaze", horizon);
            Shader.SetGlobalColor("_ChAmbTop", skyTop * 0.9f);
            Shader.SetGlobalColor("_ChAmbBottom", Color.Lerp(ground, horizon, 0.35f) * 0.7f);

            // Cumulus : les plus visibles d'abord, dans le repère Unity.
            var list = w.Clouds();
            list.Sort((a, b) => b.Alpha.CompareTo(a.Alpha));
            int n = Mathf.Min(list.Count, MaxClouds);
            for (int i = 0; i < MaxClouds; i++)
            {
                if (i < n)
                {
                    var c = list[i];
                    Vector3 u = Conv.ToUnityXZ(new SN.Vector2(c.X, c.Z), cloudBase);
                    _cloudA[i] = new Vector4(u.x, u.y, u.z, c.Radius);
                    _cloudB[i] = new Vector4(c.Thickness, c.Alpha, 0f, 0f);
                }
                else
                {
                    _cloudA[i] = Vector4.zero;
                    _cloudB[i] = Vector4.zero;
                }
            }
            Shader.SetGlobalVectorArray("_ChCloudA", _cloudA);
            Shader.SetGlobalVectorArray("_ChCloudB", _cloudB);
            Shader.SetGlobalFloat("_ChCloudCount", n);
            Shader.SetGlobalFloat("_ChCoverage", coverage);
            Shader.SetGlobalFloat("_ChCloudBase", cloudBase);

            // Dérive du bruit avec le vent au niveau des nuages.
            SN.Vector2 wind = w.FreeWind(cloudBase);
            float tS = (float)w.TimeS;
            Shader.SetGlobalVector("_ChWindShift", new Vector4(wind.X * tS, -wind.Y * tS, 0f, 0f));

            RebuildMap();
        }

        /// <summary>Bloom (éblouissement du soleil) : coupé par le préréglage Bas (v20).</summary>
        public void SetBloom(bool on)
        {
            if (_bloom != null) _bloom.active = on;
        }

        /// <summary>Suit la caméra : sphère des nuages et brume selon l'altitude (plus dense au fond de vallée).</summary>
        public void Follow(Vector3 camPos)
        {
            _dome.transform.position = camPos;
            float ground = CurrentWeather != null ? CurrentWeather.GroundHeight(camPos.x, -camPos.z) : 0f;
            float agl = Mathf.Max(camPos.y - ground, 0f);
            RenderSettings.fogDensity = _fogBase * (1f + 1.6f * Mathf.Exp(-agl / 700f));
        }

        /// <summary>Libère les objets, matériaux et textures (en jeu comme en éditeur).</summary>
        public void Dispose()
        {
            if (_editorRig == this) _editorRig = null;
            Destroy(_root);
            Destroy(_skyMat);
            Destroy(_cloudMat);
            Destroy(_mapMat);
            Destroy(_profile);
            Destroy(_quad);
            if (_map != null) _map.Release();
            Object.DestroyImmediate(_map);
        }

        void RebuildMap()
        {
            Graphics.SetRenderTarget(_map);
            _mapMat.SetPass(0);
            Graphics.DrawMeshNow(_quad, Matrix4x4.identity);
            Graphics.SetRenderTarget(null);
        }

        struct SkyParams
        {
            public int MapRes, CloudSteps, LightSteps, SkySamples, SkyLightSamples;
        }

        static SkyParams Params(SkyQuality q)
        {
            switch (q)
            {
                case SkyQuality.Low: return new SkyParams { MapRes = 512, CloudSteps = 20, LightSteps = 1, SkySamples = 6, SkyLightSamples = 2 };
                case SkyQuality.Medium: return new SkyParams { MapRes = 1024, CloudSteps = 32, LightSteps = 2, SkySamples = 8, SkyLightSamples = 3 };
                case SkyQuality.Ultra: return new SkyParams { MapRes = 1024, CloudSteps = 64, LightSteps = 4, SkySamples = 16, SkyLightSamples = 6 };
                default: return new SkyParams { MapRes = 1024, CloudSteps = 48, LightSteps = 3, SkySamples = 12, SkyLightSamples = 4 };
            }
        }

        static Light FindSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional) return l;
            return null;
        }

        static Shader RequireShader(string name)
        {
            var s = Shader.Find(name);
            if (s == null) Debug.LogError("[Ch'Mickair] Shader introuvable : " + name);
            return s;
        }

        static Mesh QuadMesh()
        {
            var m = new Mesh { name = "ChMickairQuadCarte" };
            m.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            return m;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static void Destroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
