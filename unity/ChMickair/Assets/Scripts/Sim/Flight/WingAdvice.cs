using System;
using System.Collections.Generic;

// Conseil d'achat d'une voile (chantier voiles, M3), fonctions PURES testées dans sim-tests : statut de chaque taille selon le
// poids total volant (PTV), famille de comportement (caractère affiché à la boutique), avertissements durables et effet de la
// taille choisie (dérivé des polaires mesurées, WingStall). Aucun texte ici : seulement des clés (SHOP_CHAR_*, SHOP_WARN_*…),
// traduites par l'interface (Loc). L'achat hors PTV n'est JAMAIS bloqué : il est autorisé avec un avertissement fort qui explique
// le comportement (décision client 2026-12-10).
namespace ChMickair.Sim
{
    /// <summary>Statut d'une taille pour une masse en vol : dans la plage, en bord de plage (à moins de 5 kg d'une limite,
    /// dedans), hors plage.</summary>
    public enum FitStatus { Inside, Edge, Outside }

    /// <summary>Famille de comportement des commandes (E3 du cahier voiles) : sert aux trois lignes de caractère.</summary>
    public enum WingFamily { Gentle, Lively, Biplace, Parakite, Acro }

    /// <summary>Effet de la taille sur le vol, par rapport à la taille M du même modèle.</summary>
    public readonly struct SizeEffect
    {
        /// <summary>Écart de charge alaire par rapport à la M (pour cent, S positif : plus chargée).</summary>
        public readonly int LoadingPct;
        /// <summary>Écart de vitesse bras hauts (km/h) et de frein de décrochage (cm) par rapport à la M.</summary>
        public readonly float TrimDeltaKmh, StallDeltaCm;
        public readonly float StallCm;

        public SizeEffect(int loadingPct, float trimDeltaKmh, float stallDeltaCm, float stallCm)
        { LoadingPct = loadingPct; TrimDeltaKmh = trimDeltaKmh; StallDeltaCm = stallDeltaCm; StallCm = stallCm; }
    }

    public static class WingAdvice
    {
        /// <summary>Marge (kg) du « bord de plage ».</summary>
        public const float EdgeKg = 5f;

        public static FitStatus Fit(float totalKg, WingSpec spec)
        {
            if (totalKg < spec.PtvMin || totalKg > spec.PtvMax) return FitStatus.Outside;
            return totalKg - spec.PtvMin < EdgeKg || spec.PtvMax - totalKg < EdgeKg ? FitStatus.Edge : FitStatus.Inside;
        }

        public static string FitKey(FitStatus s)
            => s == FitStatus.Inside ? "SHOP_FIT_OK" : s == FitStatus.Edge ? "SHOP_FIT_EDGE" : "SHOP_FIT_OUT";

        public static WingFamily FamilyOf(WingModel m)
        {
            if (m.Gamme == "Nanard") return WingFamily.Parakite;
            if (m.Key == "niko_duo") return WingFamily.Biplace;
            string cert = m.Spec("M").Certification;
            if (!cert.StartsWith("EN-", StringComparison.Ordinal)) return WingFamily.Acro;
            return cert == "EN-C" || cert == "EN-D" ? WingFamily.Lively : WingFamily.Gentle;
        }

        /// <summary>Clé de la ligne de caractère (1 : frein, 2 : oreilles, 3 : usage) de la famille.</summary>
        public static string CharacterKey(WingFamily f, int line) => "SHOP_CHAR_" + f.ToString().ToUpperInvariant() + "_" + line;

        /// <summary>Avertissements durables de la fiche : parakites (freins courts, pas d'oreilles), EN-D (terrain et niveau),
        /// hors EN ou non homologuée (mention explicite). Liste de clés, vide si rien à dire.</summary>
        public static List<string> DurableWarnings(WingModel m)
        {
            var list = new List<string>();
            string cert = m.Spec("M").Certification;
            if (FamilyOf(m) == WingFamily.Parakite) list.Add("SHOP_WARN_PARAKITE");
            if (cert == "EN-D") list.Add("SHOP_WARN_END");
            if (!cert.StartsWith("EN-", StringComparison.Ordinal)) list.Add("SHOP_WARN_NOEN");
            return list;
        }

        /// <summary>Taille choisie contre la taille M (références mesurées au banc).</summary>
        public static SizeEffect EffectOfSize(WingModel m, string size)
        {
            var spec = m.Spec(size);
            var med = m.Spec("M");
            var p = WingStall.Polar(spec);
            var pm = WingStall.Polar(med);
            int load = (int)Math.Round((med.FlatArea / spec.FlatArea - 1f) * 100f);
            return new SizeEffect(load, p.TrimKmh - pm.TrimKmh, p.StallCm - pm.StallCm, p.StallCm);
        }
    }
}
