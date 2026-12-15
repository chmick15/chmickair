using System;
using System.Collections.Generic;

// Pilote amélioré (proposition v27, portée sur le code v34) : réglages d'apparence PURS (aucune dépendance à Unity).
//   - PilotMorphology : carrure et longueur des bras (SetMorphology) ;
//   - PilotHair / PilotHairPlan : coiffure indépendante du sexe (SetHairStyle) ;
//   - KeyedCache : cache générique « même configuration → même objet » (maillages partagés de PilotRig, testable hors Unity).
namespace ChMickair.Sim
{
    /// <summary>Morphologie du pilote : carrure (0,85 à 1,20 : épaules, buste, rayons des bras) et longueur relative des bras
    /// (0,94 à 1,06). Les jambes gardent leur longueur : les pieds restent ancrés au sol (hauteur fixée par la simulation).</summary>
    public struct PilotMorphology
    {
        public const float BuildMin = 0.85f, BuildMax = 1.20f, LimbsMin = 0.94f, LimbsMax = 1.06f;
        public float Build, Limbs;
        public static PilotMorphology Default => new PilotMorphology { Build = 1f, Limbs = 1f };
        public PilotMorphology Clamped() => new PilotMorphology
        {
            Build = Math.Min(BuildMax, Math.Max(BuildMin, Build)),
            Limbs = Math.Min(LimbsMax, Math.Max(LimbsMin, Limbs)),
        };
        public bool Same(PilotMorphology o) => Build == o.Build && Limbs == o.Limbs;
        /// <summary>Clé texte stable (cache de maillages).</summary>
        public string Key => Build.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "," + Limbs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Coiffure : FromSex = comportement d'origine (Femme : longue chevelure ; Homme : cheveux courts sous le casque).</summary>
    public enum PilotHair { FromSex, Short, Mid, Long }

    public static class PilotHairPlan
    {
        /// <summary>Coiffure effective (jamais FromSex).</summary>
        public static PilotHair Resolve(PilotHair h, bool woman) => h != PilotHair.FromSex ? h : woman ? PilotHair.Long : PilotHair.Short;

        /// <summary>Courte : calotte seule (nuque). Mi-longue : chevelure jusqu'aux épaules. Longue : jusqu'au milieu du dos.</summary>
        public static bool HasDrape(PilotHair h, bool woman) => Resolve(h, woman) != PilotHair.Short;

        /// <summary>Bas de la chevelure dans le repère de la tête (m) ; NaN sans chevelure.</summary>
        public static float DrapeBottomY(PilotHair h, bool woman)
        {
            switch (Resolve(h, woman))
            {
                case PilotHair.Mid: return -0.20f;
                case PilotHair.Long: return -0.39f;
                default: return float.NaN;
            }
        }
    }

    /// <summary>Cache « même clé → même objet » : une seule construction par configuration. Compte les accès (mesures et tests).</summary>
    public sealed class KeyedCache<T> where T : class
    {
        readonly Dictionary<string, T> _map = new Dictionary<string, T>();
        public int Hits { get; private set; }
        public int Misses { get; private set; }
        public int Count => _map.Count;

        /// <summary>L'objet de la clé, construit par <paramref name="make"/> au premier accès. <paramref name="isAlive"/> (facultatif)
        /// écarte un objet détruit (un Mesh Unity détruit n'est pas null au sens C#).</summary>
        public T Get(string key, Func<T> make, Func<T, bool> isAlive = null)
        {
            if (_map.TryGetValue(key, out var v) && v != null && (isAlive == null || isAlive(v))) { Hits++; return v; }
            Misses++;
            v = make();
            _map[key] = v;
            return v;
        }

        public void Clear(Action<T> dispose = null)
        {
            if (dispose != null) foreach (var v in _map.Values) dispose(v);
            _map.Clear();
            Hits = Misses = 0;
        }
    }
}
