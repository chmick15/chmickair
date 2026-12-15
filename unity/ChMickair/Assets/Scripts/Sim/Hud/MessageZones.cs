using System;
using System.Collections.Generic;

// Charte des messages (chantier 2, UI/UX, 2026-12-13), pure (aucun UnityEngine) : testée hors Unity (sim-tests,
// MessageChartTests). Une seule zone par rôle de message, jamais deux textes au même endroit, priorité explicite.
//   - Progression (étalage, pliage, remise de la voile) : bas centre, SEULE dans sa zone, au-dessus de la rangée des touches.
//   - Touches (aide contextuelle de la voile au sol, F1) : en bas, au-dessus des freins.
//   - Événements de vol (MessageQueue : durée, file, priorité) : haut centre, sous le vario/GPS, une ligne à la fois.
//   - Sécurité (fermeture, décrochage, secours, chute rapide) : ligne d'état sous l'aide du haut ; remplace l'aide contextuelle.
//   - Conseil du moniteur, ramassage : leur propre zone (au-dessus de la progression / colonne basse gauche).
// Repère : pixels de la référence 1600 × 900, origine en haut à gauche (comme HudLayout). Valeurs d'espacement : grille de
// 8 px, trois valeurs seulement (8 serré, 16 défaut, 32 section) ; les positions ci-dessous sont des multiples de 8.
namespace ChMickair.Sim.Hud
{
    /// <summary>Rôle d'un message à l'écran, par priorité croissante.</summary>
    public enum MessageRole { KeyHint = 0, Tip = 1, Toast = 2, Progress = 3, FlightEvent = 4, Safety = 5, Probe = 6 }

    /// <summary>Rôles actifs à un instant (bits).</summary>
    [Flags]
    public enum ActiveRoles
    {
        None = 0, KeyHint = 1, Tip = 2, Toast = 4, Progress = 8, FlightEvent = 16, Safety = 32, Probe = 64
    }

    public static class MessageArbiter
    {
        public static int Priority(MessageRole r) => (int)r;

        public static ActiveRoles Bit(MessageRole r) => (ActiveRoles)(1 << (int)r);

        /// <summary>Vrai si le rôle `higher` fait taire le rôle `lower` quand les deux sont demandés. La sécurité remplace
        /// l'aide contextuelle (touches) et le conseil ; la progression remplace le conseil (même colonne centrale) ;
        /// jamais l'inverse. Les événements de vol et les ramassages ont leur propre zone : rien ne les fait taire.</summary>
        public static bool Suppresses(MessageRole higher, MessageRole lower)
        {
            if (Priority(higher) <= Priority(lower)) return false;
            if (higher == MessageRole.Safety) return lower == MessageRole.KeyHint || lower == MessageRole.Tip;
            if (higher == MessageRole.Progress) return lower == MessageRole.Tip;
            return false;
        }

        /// <summary>Vrai si le rôle peut s'afficher compte tenu des rôles actifs.</summary>
        public static bool Allowed(MessageRole role, ActiveRoles active)
        {
            foreach (MessageRole other in Enum.GetValues(typeof(MessageRole)))
                if (other != role && (active & Bit(other)) != 0 && Suppresses(other, role)) return false;
            return true;
        }

        /// <summary>Rôles effectivement affichés parmi ceux demandés.</summary>
        public static ActiveRoles Resolve(ActiveRoles requested)
        {
            ActiveRoles shown = ActiveRoles.None;
            foreach (MessageRole r in Enum.GetValues(typeof(MessageRole)))
                if ((requested & Bit(r)) != 0 && Allowed(r, requested)) shown |= Bit(r);
            return shown;
        }
    }

    public static class MessageZones
    {
        public const float RefW = 1600f, RefH = 900f;
        /// <summary>Espacements (grille de 8 px) : serré, défaut, section.</summary>
        public const float Tight = 8f, Default = 16f, Section = 32f;

        // --- Bas de l'écran (valeurs « depuis le bas », en vol) ---
        public const float KeysBottom = 232f, KeysHeight = 40f, KeysWidth = 896f;      // au-dessus des freins (bord haut à 192)
        public const float ProgressBottom = KeysBottom + KeysHeight + Default;         // 288
        public const float ProgressHeight = 48f, ProgressWidth = 624f;
        public const float TipBottomFlight = 296f, TipBottomHike = 192f, TipWidth = 664f, TipHeight = 64f;
        public const float ToastBottomFlight = 64f, ToastBottomHike = 296f, ToastWidth = 440f, ToastHeight = 48f;
        // --- Haut de l'écran (en vol) : pile centrale sous le vario et à gauche du GPS ---
        public const float FlightEventTop = 24f, FlightEventHeight = 48f;
        public const float StackLeft = 352f, StackRight = 1264f;
        public const float StackGap = Tight;
        public const float HelpHeight = 48f, StatusHeight = 32f;
        // --- Sonde d'air (chantier 5, P3) : lecture éphémère (3 s) de l'air à 25 m, colonne de gauche, à mi-hauteur : hors de la pile
        // centrale, du bilan de vol, des zones du bas et de la colonne de droite (vario). Sa propre zone : rien ne la fait taire.
        public const float ProbeLeft = 24f, ProbeTop = 360f, ProbeWidth = 296f, ProbeHeight = 176f;

        // --- Bilan de vol (chantier 11) : panneau après le posé, centré, entre la pile du haut (bord bas 168) et les zones du bas
        // (la plus haute, le conseil, commence à 540). Ce n'est pas un message éphémère : il reste jusqu'à « Continuer ».
        public const float BilanTop = 176f, BilanWidth = 704f, BilanHeight = 360f;

        /// <summary>Boîte du bilan de vol (repère 1600 × 900).</summary>
        public static HudBox Bilan() => new HudBox((RefW - BilanWidth) * 0.5f, BilanTop, BilanWidth, BilanHeight);

        /// <summary>Boîte de la sonde d'air (repère 1600 × 900).</summary>
        public static HudBox Probe() => new HudBox(ProbeLeft, ProbeTop, ProbeWidth, ProbeHeight);

        static HudBox FromBottom(float cx, float w, float bottom, float h) => new HudBox(cx - w * 0.5f, RefH - bottom - h, w, h);

        /// <summary>Zone de chaque rôle (en vol). Les zones d'un même mode ne se recouvrent que si l'une fait taire l'autre.</summary>
        public static List<(MessageRole Role, string Name, HudBox Box)> Flight()
        {
            float cx = RefW * 0.5f;
            float eventY = FlightEventTop;
            float helpY = HudLayout.Below(eventY, FlightEventHeight, StackGap);
            float statusY = HudLayout.Below(helpY, HelpHeight, StackGap);
            return new List<(MessageRole, string, HudBox)>
            {
                (MessageRole.FlightEvent, "Evenement", new HudBox(StackLeft, eventY, StackRight - StackLeft, FlightEventHeight)),
                (MessageRole.KeyHint, "AideHaut", new HudBox(StackLeft, helpY, StackRight - StackLeft, HelpHeight)),
                (MessageRole.Safety, "Securite", new HudBox(StackLeft, statusY, StackRight - StackLeft, StatusHeight)),
                (MessageRole.KeyHint, "Touches", FromBottom(cx, KeysWidth, KeysBottom, KeysHeight)),
                (MessageRole.Progress, "Progression", FromBottom(cx, ProgressWidth, ProgressBottom, ProgressHeight)),
                (MessageRole.Tip, "Conseil", FromBottom(cx, TipWidth, TipBottomFlight, TipHeight)),
                (MessageRole.Toast, "Ramassage", new HudBox(18f, RefH - ToastBottomFlight - ToastHeight, ToastWidth, ToastHeight)),
                (MessageRole.Probe, "Sonde", Probe()),
            };
        }

        /// <summary>Zone de chaque rôle (à pied).</summary>
        public static List<(MessageRole Role, string Name, HudBox Box)> Hike()
        {
            float cx = RefW * 0.5f;
            return new List<(MessageRole, string, HudBox)>
            {
                (MessageRole.FlightEvent, "Evenement", new HudBox(390f, 120f, 982f, FlightEventHeight)),
                (MessageRole.KeyHint, "Touches", FromBottom(cx, KeysWidth, 152f, KeysHeight)),
                (MessageRole.Tip, "Conseil", FromBottom(cx, TipWidth, TipBottomHike, TipHeight)),
                (MessageRole.Toast, "Ramassage", FromBottom(cx, ToastWidth, ToastBottomHike, ToastHeight)),
            };
        }

        /// <summary>Paires de zones qui se recouvrent sans qu'un rôle fasse taire l'autre : vide attendu.</summary>
        public static List<(string A, string B)> Conflicts(IList<(MessageRole Role, string Name, HudBox Box)> zones)
        {
            var bad = new List<(string, string)>();
            for (int i = 0; i < zones.Count; i++)
                for (int j = i + 1; j < zones.Count; j++)
                {
                    if (!HudLayout.Overlaps(zones[i].Box, zones[j].Box)) continue;
                    if (MessageArbiter.Suppresses(zones[i].Role, zones[j].Role) || MessageArbiter.Suppresses(zones[j].Role, zones[i].Role)) continue;
                    bad.Add((zones[i].Name, zones[j].Name));
                }
            return bad;
        }

        /// <summary>Rembourrage d'un texte de taille donnée : 8 px sous 24 px de police, 16 px au-delà (suit la taille du texte).</summary>
        public static float PaddingFor(float fontSize) => fontSize >= 24f ? Default : Tight;

        /// <summary>Hauteur d'un bloc de texte à retour à la ligne : texte mesuré plus le rembourrage haut et bas, bornée.</summary>
        public static float BlockHeight(float measuredText, float fontSize, float min, float max)
            => HudLayout.TextHeight(measuredText + 2f * PaddingFor(fontSize), min, max);
    }
}
