using System;
using System.Globalization;

// Petites mises en forme de texte, sans moteur (portées de ui_kit.gd) :
// accord singulier/pluriel des pièces, distances, durées.
// La traduction reste côté moteur : on passe ici les gabarits déjà traduits.
namespace ChMickair.Sim
{
    public static class TextFormat
    {
        /// <summary>Clé de texte pour n pièces : « COIN_ONE » si |n| = 1, sinon « COIN_MANY ».</summary>
        public static string CoinKey(int n) => Math.Abs(n) == 1 ? "COIN_ONE" : "COIN_MANY";

        /// <summary>« 1 pièce », « 2 pièces » (accord en nombre, dans les trois langues).
        /// `translate` traduit une clé en gabarit contenant « %d » (ex. « %d pièce »).</summary>
        public static string Coins(int n, Func<string, string> translate) => FormatInt(translate(CoinKey(n)), n);

        /// <summary>Clé de texte pour un nombre d'éléments : `oneKey` si |n| = 1, sinon `manyKey` (articles, brevets…).
        /// Même principe que <see cref="Coins"/> : le gabarit traduit contient « %d ».</summary>
        public static string Plural(int n, Func<string, string> translate, string oneKey, string manyKey)
            => FormatInt(translate(Math.Abs(n) == 1 ? oneKey : manyKey), n);

        /// <summary>Unité de vitesse choisie dans les Réglages : « km/h » ou « m/s ». Le vario reste toujours en m/s.</summary>
        public static string SpeedUnit(bool kmh) => kmh ? "km/h" : "m/s";

        /// <summary>Valeur de vitesse (m/s en entrée) dans l'unité choisie : km/h à `kmhDigits` décimales, ou m/s à 0,1 près.
        /// Sans unité : pour les étiquettes où l'unité est déjà écrite à côté (« %s km/h » devient « %s » + SpeedUnit).</summary>
        public static string SpeedNumber(float ms, bool kmh, string langCode, int kmhDigits = 0)
            => kmh ? Decimal(ms * 3.6, kmhDigits, langCode) : Decimal(ms, 1, langCode);

        /// <summary>Vitesse complète : « 12 km/h » ou « 3,4 m/s » (unité et décimales selon le réglage et la langue).</summary>
        public static string Speed(float ms, bool kmh, string langCode, int kmhDigits = 0)
            => SpeedNumber(ms, kmh, langCode, kmhDigits) + " " + SpeedUnit(kmh);

        /// <summary>Message de posé (v21) : « %.1f » reçoit la vitesse verticale (m/s, à 0,1 près, virgule selon la langue) et
        /// « %s » la vitesse sol dans l'unité choisie (« 18 km/h » ou « 5,0 m/s »). Remplace le « %d km/h » figé d'avant.</summary>
        public static string Touchdown(string template, float verticalMs, float groundMs, bool kmh, string langCode)
        {
            string s = template.Replace("%.1f", Decimal(Math.Abs(verticalMs), 1, langCode));
            return s.Replace("%s", Speed(groundMs, kmh, langCode));
        }

        /// <summary>Numéro de leçon (v21) : « 1. Pré-vol et vent » devient « 1 · Pré-vol et vent » (ligne de la leçon démarrée).</summary>
        public static string LessonNumber(string title)
        {
            if (string.IsNullOrEmpty(title)) return title;
            return System.Text.RegularExpressions.Regex.Replace(title, @"^(\d+)\. ", "$1 · ");
        }

        /// <summary>Remplace « %d » par l'entier (équivalent de l'opérateur % de GDScript).</summary>
        public static string FormatInt(string template, int n)
            => template.Replace("%d", n.ToString(CultureInfo.InvariantCulture));

        /// <summary>Nombre à `digits` décimales dans la langue (v19) : virgule en français et en espagnol (« 1,2 »), point en
        /// anglais (« 1.2 »). `langCode` = « fr », « en » ou « es » (Loc.Code) ; toute autre valeur donne le point.</summary>
        public static string Decimal(double v, int digits, string langCode)
        {
            string s = v.ToString("F" + Math.Max(0, digits), CultureInfo.InvariantCulture);
            return langCode == "en" ? s : s.Replace('.', ',');
        }

        /// <summary>« 850 m » ou « 1.2 km » (point), ou « 1,2 km » selon la langue (v19).</summary>
        public static string Km(float m, string langCode)
            => m >= 1000f
                ? Decimal(m / 1000f, 1, langCode) + " km"
                : ((int)MathF.Round(m, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + " m";

        /// <summary>« 850 m » ou « 1.2 km ».</summary>
        public static string Km(float m)
            => m >= 1000f
                ? (m / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km"
                : ((int)MathF.Round(m, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + " m";

        /// <summary>« h:mm:ss ».</summary>
        public static string Duration(double seconds)
        {
            int s = (int)seconds;
            return (s / 3600) + ":" + ((s / 60) % 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
    }
}
