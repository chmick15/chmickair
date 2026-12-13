using System;
using System.Collections.Generic;

// Chantier 11 : bilan de vol libre (pur : aucune référence à Unity). Trois pièces :
//  - FlightLog : accumulateurs au pas de simulation (durée, distance, gain, temps au ras du relief, thermiques) ;
//  - FlightSummary : valeurs mesurées d'un vol terminé ;
//  - FlightBilans : paliers atteints, pièces (plafond par vol), crash partiel.
// Les définitions suivent les missions : distance = somme des pas horizontaux en vol (la mission DistanceTask mesure l'éloignement
// maximal ; le bilan paie le chemin parcouru, « intégrale de la vitesse sol ») ; gain = GainTask (pas montant ET vario > 0, en vol).
namespace ChMickair.Sim
{
    /// <summary>Mesures d'un vol libre terminé.</summary>
    public sealed class FlightSummary
    {
        public float DurationS, DistanceM, GainM, ReliefS;
        public int Thermals;
        /// <summary>Vol fini en crash (chute, voile au sol non maîtrisée) : seuls les paliers d'altitude et de relief paient.</summary>
        public bool Crashed;
    }

    /// <summary>Accumulateurs du vol courant, avancés au pas de simulation (déterministe : aucune horloge, aucun hasard).</summary>
    public sealed class FlightLog
    {
        float _dur, _dist, _gain, _relief;
        float _px, _pz, _prevAlt;
        bool _hasPrev, _armed;
        float _lowRun;                       // durée du passage bas en cours (retirée si le vol finit dedans : c'est le posé)
        int _thermals;
        bool _inClimb;
        float _climbGain, _gap;

        public bool Active { get; private set; }
        public float DurationS => _dur;
        public float DistanceM => _dist;
        public float GainM => _gain;
        /// <summary>Temps au ras du relief déjà validé (hors passage bas en cours) (s).</summary>
        public float ReliefS => _relief;
        public int Thermals => _thermals + (_inClimb && _climbGain >= FlightRewardValues.ThermalMinGainM ? 1 : 0);

        /// <summary>Nouveau vol : tout repart de zéro.</summary>
        public void Start()
        {
            _dur = _dist = _gain = _relief = _lowRun = _climbGain = _gap = 0f;
            _hasPrev = _armed = _inClimb = false;
            _thermals = 0;
            Active = true;
        }

        /// <summary>Un pas de vol (voile gonflée, pieds décollés). x, z : position horizontale (m) ; altM : altitude absolue ;
        /// vario : m/s ; aglM : hauteur au-dessus du sol (m) ; dt : pas (borné à MaxStepS).</summary>
        public void Step(float x, float z, float altM, float vario, float aglM, float dt)
        {
            if (!Active) Start();
            if (dt <= 0f) return;
            if (dt > FlightRewardValues.MaxStepS) dt = FlightRewardValues.MaxStepS;
            _dur += dt;
            if (_hasPrev)
            {
                float dx = x - _px, dz = z - _pz;
                _dist += (float)Math.Sqrt(dx * dx + dz * dz);
                float dAlt = altM - _prevAlt;
                if (dAlt > 0f && vario > 0f) { _gain += dAlt; if (_inClimb) _climbGain += dAlt; }
            }
            _px = x; _pz = z; _prevAlt = altM; _hasPrev = true;

            // Ras du relief : armé après un premier passage haut (garde du décollage) ; un passage bas n'est validé qu'une fois
            // ressorti vers le haut (le dernier, celui du posé, est retiré par End).
            if (aglM >= FlightRewardValues.ReliefArmAglM) _armed = true;
            if (_armed && aglM < FlightRewardValues.ReliefAglM) _lowRun += dt;
            else if (aglM >= FlightRewardValues.ReliefAglM) { _relief += _lowRun; _lowRun = 0f; }

            // Ascendance : entrée à vario ≥ seuil haut, sortie après ThermalGapS sous le seuil bas ; comptée si assez de gain.
            if (!_inClimb)
            {
                if (vario >= FlightRewardValues.ThermalEnterVario) { _inClimb = true; _climbGain = 0f; _gap = 0f; }
            }
            else if (vario < FlightRewardValues.ThermalStayVario)
            {
                _gap += dt;
                if (_gap >= FlightRewardValues.ThermalGapS) CloseClimb();
            }
            else _gap = 0f;
        }

        void CloseClimb()
        {
            if (_climbGain >= FlightRewardValues.ThermalMinGainM) _thermals++;
            _inClimb = false; _climbGain = 0f; _gap = 0f;
        }

        /// <summary>Fin du vol : le passage bas final (approche, posé) est retiré ; renvoie les mesures.</summary>
        public FlightSummary End(bool crashed)
        {
            if (_inClimb) CloseClimb();
            var s = new FlightSummary { DurationS = _dur, DistanceM = _dist, GainM = _gain, ReliefS = _relief, Thermals = _thermals, Crashed = crashed };
            Active = false;
            return s;
        }
    }

    public enum MilestoneKind { Lift = 0, Duration = 1, Relief = 2, Distance = 3, Thermals = 4 }

    /// <summary>Un palier franchi : mesure, rang (1 à 3 ; 1 pour le bonus thermiques), pièces nominales.</summary>
    public sealed class MilestoneEarned
    {
        public MilestoneKind Kind;
        public int Tier;
        public int Coins;
        /// <summary>Identifiant stable pour la sauvegarde : « lift_2 », « thermals_1 »…</summary>
        public string Id => Kind.ToString().ToLowerInvariant() + "_" + Tier;
    }

    /// <summary>Bilan d'un vol : paliers franchis et pièces payées (plafonnées).</summary>
    public sealed class FlightBilan
    {
        public FlightSummary Summary;
        public readonly List<MilestoneEarned> Earned = new List<MilestoneEarned>();
        /// <summary>Somme des pièces des paliers franchis, avant plafond.</summary>
        public int RawCoins;
        /// <summary>Pièces payées (≤ CapCoins).</summary>
        public int Coins;
        public bool CapReached => RawCoins > Coins;
        /// <summary>Paliers qui existent mais ne paient pas à cause d'un crash (distance, durée, thermiques atteints).</summary>
        public int SkippedByCrash;
    }

    public static class FlightBilans
    {
        /// <summary>Nombre de paliers franchis (0 à 3) pour `value` dans `tiers`.</summary>
        public static int TiersReached(float[] tiers, float value)
        {
            int n = 0;
            for (int i = 0; i < tiers.Length; i++) if (value >= tiers[i]) n++;
            return n;
        }

        /// <summary>Vrai si la mesure paie après un crash (altitude et relief seulement).</summary>
        public static bool PaysOnCrash(MilestoneKind k) => k == MilestoneKind.Lift || k == MilestoneKind.Relief;

        /// <summary>Calcule le bilan : chaque palier franchi paie une fois ; crash = paliers d'altitude et de relief seulement ;
        /// somme plafonnée à CapCoins (les paliers sont payés dans l'ordre de la liste : mesure, puis rang croissant).</summary>
        public static FlightBilan Evaluate(FlightSummary s)
        {
            var b = new FlightBilan { Summary = s };
            Add(b, MilestoneKind.Lift, TiersReached(FlightRewardValues.LiftTiersM, s.GainM));
            Add(b, MilestoneKind.Duration, TiersReached(FlightRewardValues.DurationTiersS, s.DurationS));
            Add(b, MilestoneKind.Relief, TiersReached(FlightRewardValues.ReliefTiersS, s.ReliefS));
            Add(b, MilestoneKind.Distance, TiersReached(FlightRewardValues.DistanceTiersM, s.DistanceM));
            if (s.Thermals >= FlightRewardValues.ThermalBonusCount) AddOne(b, MilestoneKind.Thermals, 1, FlightRewardValues.ThermalBonusCoins);
            b.Coins = Math.Min(b.RawCoins, FlightRewardValues.CapCoins);
            return b;
        }

        static void Add(FlightBilan b, MilestoneKind k, int tiers)
        {
            for (int t = 1; t <= tiers; t++) AddOne(b, k, t, FlightRewardValues.TierCoins[t - 1]);
        }

        static void AddOne(FlightBilan b, MilestoneKind k, int tier, int coins)
        {
            if (b.Summary.Crashed && !PaysOnCrash(k)) { b.SkippedByCrash++; return; }
            b.Earned.Add(new MilestoneEarned { Kind = k, Tier = tier, Coins = coins });
            b.RawCoins += coins;
        }

        /// <summary>Vrai si le vol mérite un bilan à l'écran (assez long).</summary>
        public static bool Worth(FlightSummary s) => s != null && s.DurationS >= FlightRewardValues.MinFlightS;
    }
}
