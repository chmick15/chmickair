using System;
using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;

// Le vent au décollage : anémomètre (vent moyen, rafales, direction), verdict « peut-on décoller ici avec la voile
// équipée » et recommandation d'équipement (voile, sellette, vêtements) selon le vent et l'altitude.
// Fonctions pures, testées dans sim-tests (sans Unity). Repère de la simulation : vent en (x, z) m/s, cap en rad
// (0 = nord, fwd = (sin h, −cos h)) ; direction annoncée = d'où vient le vent (0° = nord, sens horaire).
namespace ChMickair.Sim
{
    /// <summary>Verdict de décollage selon le vent (les refus du terrain sont regroupés en Blocked).</summary>
    public enum LaunchAdviceVerdict { Ok, Downwind, TooStrong, TooWeak, Blocked }

    public static class LaunchAdvice
    {
        const float KmhPerMs = 3.6f;

        /// <summary>Verdict au point `pos` (repère de la simulation) pour une voile dont la plage est [minKmh, maxKmh]
        /// (vent moyen). Le terrain ET le vent (vent de dos, vent de face minimal sur plat) sont ceux de LaunchSite, le même
        /// jeu de seuils que le décollage réel ; ici ne restent que les plages de la voile.
        /// headingRad : cap de décollage (ligne de plus grande pente, ou face au vent sur terrain plat).</summary>
        public static LaunchAdviceVerdict Evaluate(Heightfield hf, IObstacles obstacles, float lakeLevel, Vector3 pos,
                                                   Vector2 wind, float minKmh, float maxKmh, out float headingRad)
        {
            var terrain = LaunchSite.Evaluate(hf, obstacles, lakeLevel, pos, new Vector3(wind.X, 0f, wind.Y), out float h);
            headingRad = h;
            switch (terrain)
            {
                case LaunchVerdict.OutOfMap:
                case LaunchVerdict.Water:
                case LaunchVerdict.Building:
                case LaunchVerdict.Encumbered:
                case LaunchVerdict.TooSteep:
                    return LaunchAdviceVerdict.Blocked;
                case LaunchVerdict.Downwind:
                    return LaunchAdviceVerdict.Downwind;
                case LaunchVerdict.TooFlat:
                    return LaunchAdviceVerdict.TooWeak;   // terrain plat : vent de face d'au moins 7 m/s (LaunchSite.FlatWindMs)
            }
            float kmh = wind.Length() * KmhPerMs;
            if (kmh > maxKmh) return LaunchAdviceVerdict.TooStrong;
            if (kmh < minKmh) return LaunchAdviceVerdict.TooWeak;
            return LaunchAdviceVerdict.Ok;
        }

        /// <summary>Libellé de verdict : clé de texte (Loc) pour l'interface.</summary>
        public static string Key(LaunchAdviceVerdict v)
        {
            switch (v)
            {
                case LaunchAdviceVerdict.Ok: return "WIND_OK";
                case LaunchAdviceVerdict.Downwind: return "WIND_DOWNWIND";
                case LaunchAdviceVerdict.TooStrong: return "WIND_TOO_STRONG";
                case LaunchAdviceVerdict.TooWeak: return "WIND_TOO_WEAK";
                default: return "WIND_BLOCKED";
            }
        }
    }

    /// <summary>Anémomètre : vent moyen (5 s), rafales (max sur 10 s) et direction d'où il vient.</summary>
    public sealed class Anemometer
    {
        public const double MeanWindowS = 5.0, GustWindowS = 10.0;

        readonly List<double> _t = new List<double>();
        readonly List<Vector2> _w = new List<Vector2>();

        public bool HasReading => _t.Count > 0;

        /// <summary>Ajoute une mesure (vent en m/s, horloge de la simulation).</summary>
        public void Add(double t, Vector2 wind)
        {
            _t.Add(t);
            _w.Add(wind);
            while (_t.Count > 0 && t - _t[0] > GustWindowS) { _t.RemoveAt(0); _w.RemoveAt(0); }
        }

        /// <summary>Vrai si une mesure date de moins de MeanWindowS secondes. Sinon la moyenne est vide (0) : le conseil de
        /// voile ne doit alors pas lire 0 km/h comme un vent réel (on prend le vent instantané).</summary>
        public bool HasRecent(double now)
        {
            for (int i = _t.Count - 1; i >= 0; i--)
                if (now - _t[i] <= MeanWindowS) return true;
            return false;
        }

        /// <summary>Vent moyen (km/h) sur les dernières secondes.</summary>
        public float MeanKmh(double now)
        {
            float sum = 0f; int n = 0;
            for (int i = 0; i < _t.Count; i++)
                if (now - _t[i] <= MeanWindowS) { sum += _w[i].Length(); n++; }
            return n == 0 ? 0f : sum / n * KmhPerMsF;
        }

        /// <summary>Rafale (km/h) : vent le plus fort sur les dernières secondes.</summary>
        public float GustKmh(double now)
        {
            float max = 0f;
            for (int i = 0; i < _t.Count; i++)
                if (now - _t[i] <= GustWindowS) max = Math.Max(max, _w[i].Length());
            return max * KmhPerMsF;
        }

        /// <summary>Direction d'où vient le vent (degrés, 0 = nord, sens horaire), moyenne vectorielle sur 5 s.</summary>
        public float BearingDeg(double now)
        {
            var m = Vector2.Zero; int n = 0;
            for (int i = 0; i < _t.Count; i++)
                if (now - _t[i] <= MeanWindowS) { m += _w[i]; n++; }
            if (n == 0 || m.Length() < 1e-3f) return 0f;
            double deg = Math.Atan2(-m.X, m.Y) * 180.0 / Math.PI;
            return (float)(deg < 0 ? deg + 360.0 : deg);
        }

        const float KmhPerMsF = 3.6f;

        /// <summary>Rose des vents à 8 directions : 0 = N, 1 = NE, … 7 = NO (clés COMPASS_0 … COMPASS_7).</summary>
        public static int Point(float bearingDeg)
        {
            double b = bearingDeg % 360.0;
            if (b < 0) b += 360.0;
            return (int)Math.Floor((b + 22.5) / 45.0) % 8;
        }
    }

    /// <summary>Recommandation d'équipement pour le vent et l'altitude : voile dont la plage contient le vent (la plus
    /// grande quand il est faible, la plus chargée — la plus petite — quand il est fort), vêtements selon le ressenti.
    /// Ne recommande que ce qu'on possède ; sinon le meilleur possédé.</summary>
    public sealed class GearAdvice
    {
        /// <summary>Vent moyen au-dessus duquel on prend la voile la plus chargée.</summary>
        public const float StrongKmh = 15f;
        /// <summary>Ressenti (°C) sous lesquels on s'habille plus chaudement.</summary>
        public const float ChillC = 10f, ColdC = 4f;

        public string Wing, Harness, Jacket, Helmet, Gloves, Pants, Shoes, Softshell;
        /// <summary>Vent moyen (km/h) et sa voile dans la plage : false si aucune voile possédée ne convient.</summary>
        public bool WingFits;
        /// <summary>Voile de la boutique qui convient à ce vent (v21), proposée quand aucune voile possédée ne convient ;
        /// la plus proche de la plage si aucune ne couvre le vent. null si la recommandation possède une voile qui convient.</summary>
        public string ShopWing;
        public float MeanKmh, FeelsC;

        /// <summary>Température estimée (gradient de 0,65 °C par 100 m depuis 14 °C à 500 m), ressentie avec le vent.</summary>
        public static float FeelsLike(float altitudeM, float meanKmh)
        {
            float t = 14f - 0.0065f * (altitudeM - 500f);
            return t - 0.12f * Math.Max(0f, meanKmh - 5f);
        }

        public static GearAdvice For(Inventory inv, float meanKmh, float altitudeM)
        {
            var adv = new GearAdvice { MeanKmh = meanKmh, FeelsC = FeelsLike(altitudeM, meanKmh) };
            adv.Wing = ChooseWing(inv, meanKmh, out bool fits);
            adv.WingFits = fits;
            if (!fits) adv.ShopWing = ShopWingFor(meanKmh, inv);
            float feels = adv.FeelsC;
            adv.Harness = inv.OwnsModel("harness_cocoon") && meanKmh < StrongKmh ? Pick(inv, "harness_cocoon")
                : inv.OwnsModel("harness_light") ? Pick(inv, "harness_light") : Pick(inv, "harness_std");
            adv.Jacket = Best(inv, feels < ColdC ? new[] { "jacket_pro", "jacket_alpin", "jacket_std" }
                                   : feels < ChillC ? new[] { "jacket_alpin", "jacket_pro", "jacket_std" }
                                   : new[] { "jacket_std", "jacket_alpin", "jacket_pro" });
            adv.Helmet = Best(inv, new[] { "helmet_pro", "helmet_std" });
            adv.Gloves = Best(inv, feels < ColdC ? new[] { "gloves_thermo", "gloves_cuir", "gloves_std" }
                                   : new[] { "gloves_std", "gloves_cuir", "gloves_thermo" });
            adv.Softshell = feels < ColdC ? Best(inv, new[] { "softshell_doudoune", "softshell_std", "softshell_coupevent", "softshell_none" })
                : feels < ChillC ? Best(inv, new[] { "softshell_std", "softshell_coupevent", "softshell_none" })
                : Best(inv, new[] { "softshell_none" });
            adv.Pants = Best(inv, new[] { "pants_rando", "pants_tech", "pants_std" });
            adv.Shoes = Best(inv, new[] { "shoes_hike", "shoes_std" });
            return adv;
        }

        /// <summary>Met l'équipement recommandé (possédé) ; la voile seulement à pied, voile rangée. Renvoie le nombre d'articles changés.</summary>
        public int Apply(Inventory inv, bool canChangeWing)
        {
            int n = 0;
            foreach (var id in new[] { Harness, Jacket, Helmet, Gloves, Pants, Shoes, Softshell })
            {
                if (id == null || !inv.Owns(id) || inv.Worn(ShopCatalog.SlotOf(id)) == id) continue;
                inv.Equip(id);
                n++;
            }
            // Une voile n'est équipée que si elle convient au vent (WingFits) : sinon aucune voile n'est changée.
            if (Wing != null && WingFits && inv.Owns(Wing) && inv.Worn(ShopSlot.Wing) != Wing && canChangeWing)
            {
                inv.Equip(Wing);
                n++;
            }
            return n;
        }

        /// <summary>Voile de la boutique (tous modèles, à l'achat) dont la plage de vent couvre `v` ; sinon la plus proche.
        /// Même règle que le choix parmi les voiles possédées : vent faible, la plus grande ; vent fort, la plus petite.
        /// v25 : une voile déjà possédée (donc aussi celle qu'on porte) n'est jamais proposée ; sans voile neuve
        /// utile, renvoie null (le sac dit alors seulement qu'aucune voile ne convient).</summary>
        public static string ShopWingFor(float v, Inventory inv)
        {
            string best = null, near = null; float bestArea = 0f, nearDist = float.PositiveInfinity;
            bool windy = v >= StrongKmh;
            foreach (var a in ShopCatalog.All)
            {
                if (!a.IsWing || inv.Owns(a.Id)) continue;
                float area = ShopCatalog.WingSpecOf(a.Id).FlatArea;
                if (v >= a.WindMinKmh && v <= a.WindMaxKmh)
                {
                    bool better = best == null || (windy ? area < bestArea : area > bestArea);
                    if (better) { best = a.Id; bestArea = area; }
                }
                float d = v < a.WindMinKmh ? a.WindMinKmh - v : v > a.WindMaxKmh ? v - a.WindMaxKmh : 0f;
                if (d < nearDist) { nearDist = d; near = a.Id; }
            }
            return best ?? near;
        }

        static string ChooseWing(Inventory inv, float v, out bool fits)
        {
            string best = null; float bestArea = 0f; bool windy = v >= StrongKmh;
            string near = null; float nearDist = float.PositiveInfinity;
            // V33-LISIBILITE : la voile portée compte toujours, même hors boutique (voile Rufus du personnage spécial).
            var owned = GearLoadout.OwnedOf(inv, ShopSlot.Wing);
            string worn = inv.Worn(ShopSlot.Wing);
            if (worn != null && ShopCatalog.Exists(worn) && !owned.Contains(worn)) owned.Insert(0, worn);
            foreach (var id in owned)
            {
                var a = ShopCatalog.Get(id);
                float area = ShopCatalog.WingSpecOf(id).FlatArea;
                if (v >= a.WindMinKmh && v <= a.WindMaxKmh)
                {
                    // Vent faible : la plus grande ; vent fort : la plus petite (plus chargée).
                    bool better = best == null || (windy ? area < bestArea : area > bestArea);
                    if (better) { best = id; bestArea = area; }
                }
                float d = v < a.WindMinKmh ? a.WindMinKmh - v : v > a.WindMaxKmh ? v - a.WindMaxKmh : 0f;
                if (d < nearDist) { nearDist = d; near = id; }
            }
            fits = best != null;
            return best ?? near ?? ShopCatalog.DefaultWing;
        }

        /// <summary>Article possédé d'un modèle : celui qu'on porte si c'en est un, sinon le premier coloris possédé ; null
        /// si aucun coloris n'est possédé.</summary>
        static string Pick(Inventory inv, string model)
        {
            var clothing = ClothingRange.Find(model);
            if (clothing == null) return null;
            string worn = inv.Worn(clothing.Slot);
            foreach (var id in ShopCatalog.ArticlesOfModel(model)) if (id == worn && inv.Owns(id)) return id;
            foreach (var id in ShopCatalog.ArticlesOfModel(model)) if (inv.Owns(id)) return id;
            return null;
        }

        /// <summary>Premier modèle possédé de la liste (par ordre de préférence), sinon le premier article du premier modèle
        /// (non possédé : Apply l'ignore).</summary>
        static string Best(Inventory inv, string[] prefs)
        {
            foreach (var m in prefs) { string id = Pick(inv, m); if (id != null) return id; }
            return ShopCatalog.ArticlesOfModel(prefs[0])[0];
        }
    }
}
