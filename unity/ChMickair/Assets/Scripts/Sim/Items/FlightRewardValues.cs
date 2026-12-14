namespace ChMickair.Sim
{
    /// <summary>Chantier 11 (récompenses de vol libre) : TOUTES les valeurs réglables du bilan de vol, en un seul fichier
    /// (à ajuster à la revue d'économie MS3). Paliers actés par le client le 2026-12-10 ; pièces par palier choisies
    /// (2 / 5 / 10) pour qu'un palier moyen vaille « +5 pièces » comme dans la spécification.</summary>
    public static class FlightRewardValues
    {
        // --- Paliers (seuils croissants, trois par mesure) ---
        /// <summary>Altitude totale gagnée (m) : somme des gains en vol (GainTask : montée avec vario positif).</summary>
        public static readonly float[] LiftTiersM = { 250f, 750f, 1500f };
        /// <summary>Durée de vol (s) : 5, 15, 30 min.</summary>
        public static readonly float[] DurationTiersS = { 300f, 900f, 1800f };
        /// <summary>Temps au ras du relief (s) : 30 s, 2 min, 5 min.</summary>
        public static readonly float[] ReliefTiersS = { 30f, 120f, 300f };
        /// <summary>Distance parcourue (m, intégrale de la vitesse sol) : 2, 5, 10 km.</summary>
        public static readonly float[] DistanceTiersM = { 2000f, 5000f, 10000f };

        /// <summary>Pièces de chaque palier d'une mesure (1er, 2e, 3e).</summary>
        public static readonly int[] TierCoins = { 2, 5, 10 };

        // --- Bonus thermiques ---
        /// <summary>Nombre d'ascendances exploitées donnant le bonus.</summary>
        public const int ThermalBonusCount = 3;
        /// <summary>Pièces du bonus thermiques.</summary>
        public const int ThermalBonusCoins = 5;

        // --- Plafond anti-farm ---
        /// <summary>Pièces maximales payées pour un même vol libre (acté 2026-12-10). Bonus de précision hors plafond.</summary>
        public const int CapCoins = 30;

        // --- Définitions de mesure ---
        /// <summary>Au ras du relief : hauteur sol sous laquelle le temps compte (m).</summary>
        public const float ReliefAglM = 15f;
        /// <summary>Garde décollage : le temps au ras ne compte qu'après être passé au-dessus de ce seuil (m) une fois ;
        /// la fin du vol (approche et posé) est retirée.</summary>
        public const float ReliefArmAglM = 25f;
        /// <summary>Ascendance : le vario doit dépasser ce seuil (m/s) pour entrer dans une montée…</summary>
        public const float ThermalEnterVario = 0.8f;
        /// <summary>… et rester au-dessus de ce seuil (m/s) ; sous ce seuil plus de ThermalGapS d'affilée, la montée se termine.</summary>
        public const float ThermalStayVario = 0.3f;
        /// <summary>Durée sous le seuil qui termine une montée (s).</summary>
        public const float ThermalGapS = 8f;
        /// <summary>Gain minimal d'une montée pour être comptée comme ascendance exploitée (m).</summary>
        public const float ThermalMinGainM = 50f;

        // --- Pas de double paiement (chantier 1b, MS3) ---
        /// <summary>Un vol libre ne rapporte (bilan à paliers, bonus de posé précis) que HORS leçon, mission, défi de personnage et
        /// compétition : ceux-ci paient leur propre récompense, une seule fois. Règle unique, lue par RegionRewards.Suspended.</summary>
        public static bool FreeFlightPays(bool lessonOrMissionActive, bool competitionActive) => !lessonOrMissionActive && !competitionActive;

        // --- Affichage ---
        /// <summary>Un vol plus court n'ouvre pas de bilan (décollage avorté) (s).</summary>
        public const float MinFlightS = 30f;
        /// <summary>Un pas de simulation compté est borné (comme TimeRewardRules.ClampTickS) (s).</summary>
        public const float MaxStepS = 0.25f;
    }
}
