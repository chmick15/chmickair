using System;
using System.Numerics;

// Pilote virtuel des compétitions (jalon 6) : une décision par pas de simulation, à partir de ce que voit un pilote
// (position, cap, vario, hauteur, point visé, vent et ascendance sondés autour de lui). Il ne triche pas : ses sorties
// sont les commandes du joueur (freins, sellette, accélérateur), appliquées au même parapente. Le niveau ne change que
// ses réglages (seuils de vario, frein en virage, erreur de visée, marge de finesse).
//   - transit : cap sur la balise suivante ; s'enroule quand le vario lissé dépasse le seuil d'entrée (sous le plafond
//     de la manche), recentre son enroulement sur le côté où l'air monte le plus (sondage à 25 m), quitte la thermique
//     quand elle faiblit ou au plafond ; accélérateur seulement en ligne droite ;
//   - approche de posé : visée de la cible compensée du vent pendant la descente ; freinage résolu sur la polaire du
//     modèle (finesse = distance / hauteur à perdre) ; spirale seulement si la hauteur est trop grande pour la finesse
//     maximale ; arrondi à 3 m avec la loi de freins du posé du joueur.
namespace ChMickair.Sim
{
    public enum AiLevel { Beginner = 0, Confirmed = 1, Expert = 2 }

    /// <summary>Réglages d'un niveau de pilote virtuel.</summary>
    public readonly struct AiTuning
    {
        public readonly float EnterVario;   // m/s (vario lissé) : seuil pour s'enrouler
        public readonly float LeaveVario;   // m/s : seuil pour quitter la thermique (plus bas que l'entrée)
        public readonly float CircleBrake;  // course de frein de l'enroulage (0..1)
        public readonly float AimErrorM;    // erreur de visée maximale sur le posé (m) ; nulle au sol
        public readonly float SpeedbarMax;  // accélérateur maximal en transit (0..1)
        public readonly float ReserveM;     // hauteur gardée en réserve sur le plan de vol (m)

        public AiTuning(float enterVario, float leaveVario, float circleBrake, float aimErrorM, float speedbarMax, float reserveM)
        {
            EnterVario = enterVario; LeaveVario = leaveVario; CircleBrake = circleBrake;
            AimErrorM = aimErrorM; SpeedbarMax = speedbarMax; ReserveM = reserveM;
        }
    }

    public static class AiLevels
    {
        /// <summary>Réglages du niveau : débutant (seuils hauts, peu de virage, visée large), confirmé, expert.</summary>
        public static AiTuning Of(AiLevel level)
        {
            switch (level)
            {
                case AiLevel.Beginner: return new AiTuning(0.9f, 0.3f, 0.40f, 25f, 0f, 150f);
                case AiLevel.Expert: return new AiTuning(0.35f, -0.2f, 0.55f, 3f, 0.8f, 40f);
                default: return new AiTuning(0.6f, 0f, 0.5f, 10f, 0.5f, 80f);
            }
        }

        /// <summary>Dispersion des posés du niveau (m) : l'erreur de visée maximale annoncée au menu (v18).</summary>
        public static float SpreadM(AiLevel level) => Of(level).AimErrorM;

        /// <summary>Clé de texte du niveau (Loc).</summary>
        public static string KeyOf(AiLevel level)
        {
            switch (level)
            {
                case AiLevel.Beginner: return "CP_LEVEL_BEGINNER";
                case AiLevel.Expert: return "CP_LEVEL_EXPERT";
                default: return "CP_LEVEL_CONFIRMED";
            }
        }
    }

    /// <summary>Ce que voit le pilote à l'instant (repère de la simulation ; cap en degrés, 0 = −z, 90 = +x).</summary>
    public struct AiSense
    {
        public float X, Y, Z;
        public float HeadingDeg;
        /// <summary>Vario instantané (m/s).</summary>
        public float Vario;
        /// <summary>Hauteur au-dessus du sol (m).</summary>
        public float AglM;
        /// <summary>Point visé (balise suivante, ou cible du posé) et altitude du sol à ce point.</summary>
        public float TargetX, TargetZ, TargetAltM;
        /// <summary>Vrai : approche de posé sur le point visé ; faux : transit vers une balise.</summary>
        public bool Landing;
        /// <summary>Plus haut sol le long du trajet jusqu'au point visé (m) : le plan de vol garde 15 m au-dessus.</summary>
        public float PathGroundM;
        /// <summary>Plafond visé de la manche (m) : au-delà, on ne s'enroule plus et on quitte la thermique.</summary>
        public float CeilingM;
        /// <summary>Vent local (m/s, x et z) : compensé à l'approche de posé.</summary>
        public float WindX, WindZ;
        /// <summary>Air (pour sonder l'ascendance autour du pilote) et temps de l'air ; null = pas de sondage.</summary>
        public Atmosphere Air;
        public float TimeS;
    }

    /// <summary>Commandes d'un pas (−1 gauche … +1 droite pour les virages) : Turn = frein de virage (enroulement, un
    /// côté seulement) ; Shift = sellette (virage doux, sans frein : pas de piqué) ; Flare = freins aux deux mains (0..1) ;
    /// Speedbar = accélérateur (0..1).</summary>
    public struct AiCommand
    {
        public float Turn, Shift, Flare, Speedbar;
    }

    public sealed class AiPilot
    {
        /// <summary>Finesse de transit (m parcourus par m perdu) : sert à garder la hauteur nécessaire à l'arrivée.</summary>
        public const float GlideRatio = 8f;
        /// <summary>Constante de temps du vario lissé (s).</summary>
        public const float VarioTauS = 1.5f;
        /// <summary>Sellette maximale pour un virage de guidage : au-delà, la voile risque la spirale (mesuré).</summary>
        public const float MaxShift = 0.5f;
        /// <summary>Freinage maximal pour descendre sur l'approche (0..1, les deux mains) : 0,45 ; au-delà la voile pique (mesuré).</summary>
        public const float MaxLandingFlare = 0.45f;
        /// <summary>Tolérance latérale de l'approche de posé (m) : écart toléré entre la route et la cible.</summary>
        public const float LandingLateralM = 1.5f;
        /// <summary>Distance des sondes de recentrage en thermique (m) de part et d'autre du pilote.</summary>
        public const float RecentreM = 25f;
        /// <summary>Sinus moyen supposé pendant la descente (m/s) : sert à estimer le temps de chute pour le vent.</summary>
        public const float DescentSinkMs = 1.4f;
        /// <summary>Frein de la spirale d'approche (mesuré : 0,5 part en piqué au bout d'une minute).</summary>
        public const float SpiralBrake = 0.3f;

        public readonly AiLevel Level;
        public readonly AiTuning Tuning;
        readonly float _aimDx, _aimDz;
        /// <summary>Rythme propre au pilote (0,9 à 1,1) : accélérateur et enroulement, pour que deux pilotes d'un même niveau ne soient pas identiques.</summary>
        public readonly float Pace;
        float _vario;
        bool _hasVario;
        bool _circling;
        float _circleSign = 1f;
        bool _spiraling;
        float _spiralSign = 1f;

        /// <summary>Pilote d'un niveau ; la graine tire son erreur de visée (propre à chaque pilote, reproductible).</summary>
        public AiPilot(AiLevel level, ulong seed)
        {
            Level = level;
            Tuning = AiLevels.Of(level);
            var rng = new Rng(seed);
            float r = Tuning.AimErrorM * MathF.Sqrt(rng.Randf());
            float a = rng.RandfRange(0f, 2f * MathF.PI);
            _aimDx = r * MathF.Cos(a);
            _aimDz = r * MathF.Sin(a);
            Pace = rng.RandfRange(0.9f, 1.1f);
        }

        /// <summary>Vrai pendant un enroulement en thermique.</summary>
        public bool Circling => _circling;
        /// <summary>Vario lissé (m/s) : celui que le pilote « entend ».</summary>
        public float SmoothedVario => _vario;

        /// <summary>Remet le pilote à zéro (nouvelle manche).</summary>
        public void Reset()
        {
            _hasVario = false;
            _circling = false;
            _spiraling = false;
        }

        /// <summary>Une décision pour le pas (dt en s).</summary>
        public AiCommand Decide(in AiSense s, float dt)
        {
            float k = 1f - MathF.Exp(-dt / VarioTauS);
            if (!_hasVario) { _vario = s.Vario; _hasVario = true; }
            else _vario += (s.Vario - _vario) * k;
            return s.Landing ? Landing(s) : Transit(s);
        }

        AiCommand Transit(in AiSense s)
        {
            var c = new AiCommand();
            float err = TaskRules.WrapDeg(Bearing(s.X, s.Z, s.TargetX, s.TargetZ) - s.HeadingDeg);
            UpdateCircling(s, err);
            if (_circling)
            {
                c.Turn = CircleTurn(s);
                return c;
            }
            c.Shift = SimMath.Clamp(Deadband(err, 4f) / 30f, -MaxShift, MaxShift);
            float dist = Horizontal(s.X, s.Z, s.TargetX, s.TargetZ);
            // Hauteur à garder : au-dessus du relief du trajet (+ marge), pas seulement au-dessus de la balise.
            float floorM = MathF.Max(s.TargetAltM, s.PathGroundM + 15f);
            float excess = s.Y - floorM - dist / GlideRatio - Tuning.ReserveM;
            // Accélérateur seulement en ligne droite, sellette au neutre, et au plus 0,6 : accélérer en virage, ou avec la
            // sellette qui bouge, fait piquer la voile (mesuré : vario −2,8 m/s à 13,9 m/s).
            bool straight = MathF.Abs(err) < 4f && MathF.Abs(c.Shift) < 0.05f;
            c.Speedbar = straight && excess > 60f && _vario < 0.5f ? MathF.Min(0.6f, Tuning.SpeedbarMax * Pace) : 0f;
            return c;
        }

        /// <summary>Entrée et sortie de l'enroulement : entrée si l'air monte (sous le plafond), sortie quand il faiblit ou au
        /// plafond visé (hystérésis du vario, pas d'enroulement au-dessus de la hauteur voulue).</summary>
        void UpdateCircling(in AiSense s, float err)
        {
            if (_circling)
            {
                if (_vario < Tuning.LeaveVario || s.AglM < 25f || s.Y >= s.CeilingM) _circling = false;
            }
            else if (_vario >= Tuning.EnterVario && s.AglM > 30f && s.Y < s.CeilingM)
            {
                _circling = true;
                _circleSign = err >= 0f ? 1f : -1f;   // on s'enroule du côté de la cible
            }
        }

        /// <summary>Frein de l'enroulement, recentré : on sonde l'ascendance à 25 m à droite et à gauche ; si l'air monte plus du
        /// côté où l'on tourne, on serre le virage (on reste dans le noyau), sinon on l'ouvre. Sans sondage, frein nominal.</summary>
        float CircleTurn(in AiSense s)
        {
            float magnitude = Tuning.CircleBrake;
            if (s.Air != null)
            {
                float h = s.HeadingDeg * SimMath.Deg2Rad;
                float rx = MathF.Cos(h), rz = MathF.Sin(h);   // côté droit du pilote (repère de la simulation)
                float right = s.Air.WindAt(new Vector3(s.X + rx * RecentreM, s.Y, s.Z + rz * RecentreM), s.TimeS).Y;
                float left = s.Air.WindAt(new Vector3(s.X - rx * RecentreM, s.Y, s.Z - rz * RecentreM), s.TimeS).Y;
                float bias = SimMath.Clamp((right - left) / 0.6f, -1f, 1f);
                magnitude = SimMath.Clamp(Tuning.CircleBrake * (1f + 0.3f * bias * _circleSign), 0.2f, 0.8f);
            }
            return _circleSign * magnitude;
        }

        AiCommand Landing(in AiSense s)
        {
            var c = new AiCommand();
            float agl = s.AglM;
            // Hauteur à perdre au-dessus du plan (relief du trajet compris, marge de 15 m tant qu'on est loin du point).
            // La finesse se calcule sur la hauteur réelle au-dessus du sol visé (une marge ici fausserait la finesse) ; le
            // relief du trajet n'agit qu'en garde-fou : au-dessus de lui, on ne plafonne jamais la hauteur à perdre.
            float hAbove = s.Y - MathF.Max(s.TargetAltM, s.PathGroundM);
            // Visée : la cible décalée de l'erreur de visée du pilote (qui s'annule près du sol), puis compensée du vent : le
            // pilote avance dans l'air, le vent le pousse pendant la chute (temps de chute = hauteur / sinus moyen).
            // v18 : l'erreur de visée tient jusqu'à l'arrondi (elle ne s'efface qu'entre 8 m et 3 m du sol) : sinon la
            // dispersion annoncée (±25, ±10, ±3 m) disparaissait avant le posé.
            float fade = SimMath.Clamp((agl - 3f) / 5f, 0f, 1f);
            float tDesc = MathF.Max(hAbove, 0f) / DescentSinkMs;
            float ax = s.TargetX + _aimDx * fade - s.WindX * tDesc;
            float az = s.TargetZ + _aimDz * fade - s.WindZ * tDesc;
            float dist = Horizontal(s.X, s.Z, ax, az);
            float err = TaskRules.WrapDeg(Bearing(s.X, s.Z, ax, az) - s.HeadingDeg);
            // Arrondi : loi de freins du posé du joueur, de 3 m à 0,4 m du sol.
            if (agl < 3f)
            {
                c.Flare = SimMath.Clamp((3f - agl) / 2.6f, 0f, 1f);
                c.Shift = 0f;   // pas de sellette dans l'arrondi (mesuré : elle fait perdre la voile au posé)
                return c;
            }
            // Cap très décalé près du point (après un dépassement) : la sellette tourne trop lentement, on corrige au frein.
            if (dist > 60f && dist < 150f && MathF.Abs(err) > 30f && agl >= 5f)
            {
                c.Turn = (err >= 0f ? 1f : -1f) * 0.3f;
                return c;
            }
            // Finesse ajustée aux freins : la finesse nécessaire est la distance divisée par la hauteur à perdre ; on prend le
            // freinage qui la donne sur la polaire du modèle. Si même le freinage maximal est trop peu (trop haut), spirale.
            // Trop haut même au freinage maximal : on spirale sur place (sens verrouillé) jusqu'à ce que la finesse
            // redevienne atteignable ; hystérésis de 10 % pour ne pas osciller.
            float need = hAbove > 0.5f ? dist / hAbove : float.MaxValue;
            float fMax = Ratio(MaxLandingFlare);
            if (!_spiraling && need < fMax && dist > 3f) { _spiraling = true; _spiralSign = err >= 0f ? 1f : -1f; }
            else if (_spiraling && (need > 1.1f * fMax || dist <= 3f)) _spiraling = false;
            if (_spiraling)
            {
                c.Turn = _spiralSign * SpiralBrake;
                c.Flare = MaxLandingFlare;
                return c;
            }
            c.Flare = FlareForRatio(need);
            // Zone morte du cap : une tolérance latérale de 1,5 m (v18), pas 4° fixes : à 100 m, 4° font 7 m de dérive, et
            // c'est elle qui fixait le plancher de dispersion des pilotes experts (≈ 6 m au lieu de ±3 m annoncés).
            float band = SimMath.Clamp(MathF.Atan2(LandingLateralM, MathF.Max(dist, 1f)) * SimMath.Rad2Deg, 0.5f, 4f);
            c.Shift = dist < 3f ? 0f : SimMath.Clamp(Deadband(err, band) / 30f, -MaxShift, MaxShift);
            return c;
        }

        /// <summary>Finesse du vol au freinage `f` (vitesse air / chute, sur la polaire du modèle).</summary>
        static float Ratio(float f)
        {
            float v = PolarFlight.TargetSpeed(0f, f, 0f);
            float sink = PolarFlight.SinkAt(v) * (1f + PolarFlight.FlareSinkK * f);
            return v / sink;
        }

        /// <summary>Freinage (0..MaxLandingFlare) dont la finesse vaut `need` : la finesse baisse quand on freine. Au-dessus de la
        /// finesse sans freins, pas de freinage ; en dessous de la finesse freinée maximale, le freinage maximal.</summary>
        public static float FlareForRatio(float need)
        {
            if (need >= Ratio(0f)) return 0f;
            if (need <= Ratio(MaxLandingFlare)) return MaxLandingFlare;
            float lo = 0f, hi = MaxLandingFlare;
            for (int i = 0; i < 30; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (Ratio(mid) > need) lo = mid; else hi = mid;
            }
            return 0.5f * (lo + hi);
        }

        /// <summary>Zone morte d'un écart de cap (degrés) : évite de pomper la sellette autour de la bonne route.</summary>
        static float Deadband(float err, float band) => MathF.Abs(err) <= band ? 0f : err - MathF.Sign(err) * band;

        /// <summary>Cap (degrés, 0 = −z, sens horaire vu d'en haut) vers le point (tx, tz) depuis (x, z).</summary>
        public static float Bearing(float x, float z, float tx, float tz) => MathF.Atan2(tx - x, -(tz - z)) * SimMath.Rad2Deg;

        /// <summary>Distance horizontale (m).</summary>
        public static float Horizontal(float x, float z, float tx, float tz) => TaskRules.Horizontal(x, z, tx, tz);
    }
}
