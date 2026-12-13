using System;
using System.Collections.Generic;

// L'horloge de la journée (v29) : l'heure avance en jeu, à la vitesse choisie dans les réglages (figée, ×1, ×10, ×30, ×60).
// Quand la journée se termine (21 h), elle reprend le lendemain à 5 h : le soleil, les thermiques et le vent suivent.
// Pur : les réglages et la sauvegarde passent par un dictionnaire (les drapeaux de l'inventaire, progress.json).
namespace ChMickair.Sim
{
    public static class WorldClock
    {
        /// <summary>Début et fin de la journée jouable (h). Le soir, les thermiques s'éteignent vers 19 h 30 ; la nuit n'est pas jouée.</summary>
        public const float DayStartH = 5f, DayEndH = 21f;
        /// <summary>Clé de l'heure dans les drapeaux de l'inventaire.</summary>
        public const string FlagKey = "clock";

        /// <summary>Heure dans la journée (5 h à 21 h) : une heure au-delà de 21 h reprend à 5 h (même décalage). Sous 5 h : 5 h.</summary>
        public static float Wrap(float h)
        {
            if (float.IsNaN(h) || h < DayStartH) return DayStartH;
            if (h < DayEndH) return h;
            return DayStartH + (h - DayStartH) % (DayEndH - DayStartH);
        }

        /// <summary>Numéro du jour (0 le premier, 1 après le premier passage à 21 h…) pour une heure non ramenée.</summary>
        public static int DayIndex(double rawH)
        {
            if (double.IsNaN(rawH) || rawH < DayStartH) return 0;
            return (int)Math.Floor((rawH - DayStartH) / (DayEndH - DayStartH));
        }

        /// <summary>Écrit l'heure dans les drapeaux (sauvegardée avec la progression).</summary>
        public static void Record(Dictionary<string, object> flags, float hour)
        {
            if (flags == null || float.IsNaN(hour)) return;
            flags[FlagKey] = new Dictionary<string, object> { { "h", (double)Wrap(hour) } };
        }

        /// <summary>Relit l'heure sauvegardée ; faux s'il n'y en a pas, ou si elle est illisible.</summary>
        public static bool TryRead(Dictionary<string, object> flags, out float hour)
        {
            hour = 0f;
            if (flags == null || !flags.TryGetValue(FlagKey, out var o) || !(o is Dictionary<string, object> d)) return false;
            if (!d.TryGetValue("h", out var v) || !(v is double dh)) return false;
            if (double.IsNaN(dh) || double.IsInfinity(dh) || dh < DayStartH || dh > DayEndH) return false;
            hour = (float)dh;
            return true;
        }
    }
}
