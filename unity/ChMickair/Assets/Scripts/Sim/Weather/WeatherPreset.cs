using System.Collections.Generic;

// Situation météo de la journée (préréglage). Toutes les grandeurs sont
// celles d'un vrai bulletin de vol libre ; le modèle (Weather.cs) les fait
// évoluer au fil de la journée.
namespace ChMickair.Sim
{
    public sealed class WeatherPreset
    {
        public string Id = "";
        public string NameKey = "";              // Clé de traduction du nom
        public string SummaryKey = "";           // Clé de traduction du résumé du bulletin
        // --- Vent synoptique (au-dessus de la couche limite) ---
        public float WindDirDeg = 0f;            // D'où vient le vent (convention météo : 0 = nord, 90 = est)
        public float WindKmh3000 = 10f;          // Vent à 3 000 m
        public float WindKmhGround = 5f;         // Vent « météo » à 10 m sur terrain dégagé
        public float VeerDegPerKm = 10f;         // Rotation du vent avec l'altitude (cisaillement directionnel)
        // --- Convection ---
        public float ThermalMs = 2f;             // Force des thermiques au cœur, au meilleur de la journée (m/s)
        public float ThermalDensity = 1f;        // Nombre relatif de déclencheurs actifs
        public float CloudBaseM = 2600f;         // Base des cumulus en milieu d'après-midi (m)
        public bool Humid = true;                // true = cumulus au sommet des thermiques ; false = « thermiques bleus »
        public float Overdevelop = 0f;           // 0..1 : tendance à surdévelopper en fin d'après-midi
        // --- Brises et stabilité ---
        public float ValleyBreezeMs = 3f;        // Brise de vallée maximale (après-midi)
        public float Turbulence = 1f;            // Intensité de la turbulence (1 = normale)
        public bool Foehn = false;               // Fœhn : vent fort, chaud et sec, rabattant sous le vent
        public float StartHour = 11f;
        /// <summary>Hauteur de décroissance de la portance dynamique de crête (m) : exp(−hauteur / RidgeDecayM).
        /// 180 m par défaut ; 260 m pour le soaring (dune de 150 m, bande d'ascendance jusqu'à ~200 m).</summary>
        public float RidgeDecayM = 180f;

        /// <summary>Les six préréglages, dans l'ordre du menu (index = Settings.weather_index).
        /// Chaque appel renvoie des instances neuves (on peut les modifier sans effet de bord).</summary>
        public static List<WeatherPreset> All()
        {
            return new List<WeatherPreset>
            {
                Make("blue_morning", 30f, 12f, 6f, 8f, 1.6f, 0.8f, 2300f, false, 0f, 2.5f, 0.7f, false, 10f),
                Make("cross_day", 300f, 15f, 6f, 10f, 2.8f, 1.0f, 2900f, true, 0.15f, 3.0f, 1.0f, false, 11f),
                Make("post_frontal", 320f, 28f, 14f, 15f, 3.4f, 1.2f, 2200f, true, 0.3f, 2.0f, 1.7f, false, 11.5f),
                Make("valley_breeze", 90f, 6f, 3f, 5f, 1.8f, 0.7f, 2500f, true, 0f, 5.0f, 0.8f, false, 12f),
                Make("foehn", 190f, 55f, 22f, 5f, 0.6f, 0.3f, 3800f, false, 0f, 1.0f, 2.6f, true, 11f),
                Make("calm", 0f, 3f, 0f, 0f, 0f, 0f, 3000f, false, 0f, 0f, 0.3f, false, 9f),
                // Soaring (v15) : vent de nord de 22 km/h au sol (≈ 9-10 m/s sur la dune), air sans thermique ni cumulus,
                // pour voler le long de la dune « Crête du Soaring ». Ajouté en fin de liste : index des autres inchangés.
                SoaringPreset(),
            };
        }

        /// <summary>Préréglage « soaring » : vent de pente face à la dune (vent de nord, 9-10 m/s sur la crête), sans thermique.</summary>
        static WeatherPreset SoaringPreset()
        {
            var p = Make("soaring", 0f, 28f, 22f, 5f, 0f, 0f, 3000f, false, 0f, 0f, 0.8f, false, 10f);
            p.RidgeDecayM = 260f;
            return p;
        }

        /// <summary>Préréglage par identifiant (instance neuve), ou null.</summary>
        public static WeatherPreset ById(string id) => All().Find(p => p.Id == id);

        static WeatherPreset Make(string id, float dir, float w3000, float wground, float veer, float therm, float dens,
            float cloudBase, bool humid, float overdev, float breeze, float turb, bool foehn, float hour)
        {
            return new WeatherPreset
            {
                Id = id,
                NameKey = "WX_" + id.ToUpperInvariant(),
                SummaryKey = "WX_" + id.ToUpperInvariant() + "_SUMMARY",
                WindDirDeg = dir,
                WindKmh3000 = w3000,
                WindKmhGround = wground,
                VeerDegPerKm = veer,
                ThermalMs = therm,
                ThermalDensity = dens,
                CloudBaseM = cloudBase,
                Humid = humid,
                Overdevelop = overdev,
                ValleyBreezeMs = breeze,
                Turbulence = turb,
                Foehn = foehn,
                StartHour = hour,
            };
        }
    }
}
