using System;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Éblouissement du soleil (accessoire « lunettes de soleil »), posé sur la caméra de jeu. À chaque image (après le
// déplacement de la caméra), il calcule l'angle entre le regard et le soleil (même direction que le ciel) et règle
// le volume de post-traitement URP du ciel (« CielPostTraitement », créé par SkyRig) : bloom, exposition et teinte.
// Les règles (niveau, lunettes, 3e personne) sont dans Sim/Items/SunGlareRules. Sans lunettes, l'effet est fort ; avec,
// il est réduit et une légère teinte apparaît. Sans soleil visible (regard opposé, soleil couché), rien ne change.
namespace ChMickair.Game.Sky
{
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Camera))]
    public sealed class SunGlareEffect : MonoBehaviour
    {
        public const string VolumeName = "CielPostTraitement";

        /// <summary>Météo de la partie (donne la direction du soleil) ; null tant qu'elle n'existe pas.</summary>
        public Func<ChMickair.Sim.Weather> WeatherSource;

        /// <summary>Dernier niveau d'éblouissement calculé (0 à 1), pour les captures et les tests.</summary>
        public float Level { get; private set; }

        Bloom _bloom;
        ColorAdjustments _adjust;
        FirstPersonView _fp;

        void LateUpdate() => Refresh();

        /// <summary>Calcule le niveau d'éblouissement de la vue courante et règle le volume. Appelée à chaque image ;
        /// les captures d'éditeur (qui n'ont pas la boucle Unity) l'appellent après avoir posé la caméra.</summary>
        public void Refresh()
        {
            if (!Bind()) return;
            var w = WeatherSource != null ? WeatherSource() : null;
            if (w == null) return;
            if (_fp == null) _fp = GetComponent<FirstPersonView>();

            Vector3 toSun = Conv.ToUnity(w.SunDirection()).normalized;
            float angle = Vector3.Angle(transform.forward, toSun);
            float elevation = Mathf.Asin(Mathf.Clamp(toSun.y, -1f, 1f)) * Mathf.Rad2Deg;
            bool glasses = GearLoadout.HasSunglasses(PlayerInventory.Shared);
            bool firstPerson = _fp != null && _fp.isActiveAndEnabled;

            Level = SunGlareRules.Level(angle, elevation, glasses, firstPerson);
            // « Réduire les effets » (v20) : éblouissement et bloom ramenés à 30 %.
            float glare = AccessRules.GlareFactor(ChMickair.Game.UI.GameSettings.ReduceEffects);
            _bloom.intensity.Override(SunGlareRules.BloomIntensity(Level) * glare);
            _adjust.postExposure.Override(SunGlareRules.PostExposure(Level * glare));
            var tint = SunGlareRules.Tint(glasses, firstPerson);
            _adjust.colorFilter.Override(new Color(tint.X, tint.Y, tint.Z, 1f));
        }

        /// <summary>Trouve le volume du ciel et ses réglages (bloom, couleurs). Faux tant que le ciel n'existe pas.</summary>
        bool Bind()
        {
            if (_bloom != null && _adjust != null) return true;
            var go = GameObject.Find(VolumeName);
            var volume = go != null ? go.GetComponent<Volume>() : null;
            if (volume == null || volume.sharedProfile == null) return false;
            volume.sharedProfile.TryGet(out _bloom);
            volume.sharedProfile.TryGet(out _adjust);
            return _bloom != null && _adjust != null;
        }
    }
}
