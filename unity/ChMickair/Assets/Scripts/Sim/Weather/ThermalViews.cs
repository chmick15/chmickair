using System;
using System.Collections.Generic;
using System.Numerics;

// Lecture de l'air (chantier 5, propositions P1, P2, P3, P7), pure (aucun UnityEngine) : testée hors Unity
// (sim-tests-weather, ThermalAirTests). RÈGLE : tout est une LECTURE de ThermalField (Active, CenterAt, VerticalAt) :
// rien n'est écrit dans la simulation, aucune donnée que la simulation ne connaît pas, aucun hasard hors graine.
//   P1 : ThermalMarks.Active      -> colonnes actives de la carte (pied, force, dérive, montée / coupée).
//   P2 : ThermalBirds             -> oiseaux qui tournent dans les colonnes actives et montent avec elles.
//   P3 : AirProbe                 -> sonde d'air : l'air thermique en 4 points à 25 m (la même sonde que l'IA).
//   P7 : ThermalVizMode / Policy  -> modes d'affichage des colonnes en vol (réglage local, jamais transmis).
namespace ChMickair.Sim
{
    /// <summary>Une colonne active, telle que l'interface la lit (copie : la simulation n'est jamais modifiée).</summary>
    public readonly struct ThermalMark
    {
        public readonly int Id;
        public readonly float X, Z;               // pied de la colonne (déclencheur)
        public readonly float Base, Bottom, Top, Ceiling;
        public readonly float Strength;           // m/s au cœur
        public readonly float Rise;               // vitesse de montée de la bulle (m/s)
        public readonly float Radius0;            // rayon au sol (m)
        public readonly float DriftX, DriftZ;     // dérive (m/s)
        public readonly bool Cut;                 // coupée du sol (EndAge > 0) : bulle détachée
        public readonly bool AtCeiling;           // a atteint le plafond (CloudAge > 0)

        public ThermalMark(Thermal t)
        {
            Id = t.Id; X = t.X; Z = t.Z; Base = t.Base; Bottom = t.Bottom; Top = t.Top; Ceiling = t.Ceiling;
            Strength = t.Strength; Rise = t.Rise; Radius0 = t.Radius0; DriftX = t.Drift.X; DriftZ = t.Drift.Y;
            Cut = t.EndAge > 0f; AtCeiling = t.CloudAge > 0f;
        }

        /// <summary>Centre de la colonne à l'altitude h : même formule que ThermalField.CenterAt (la colonne penche avec la dérive).</summary>
        public Vector2 CenterAt(float h)
        {
            float climb = MathF.Max((h - Base) / Rise, 0f);
            return new Vector2(X + DriftX * climb, Z + DriftZ * climb);
        }
    }

    /// <summary>Colonne choisie pour l'affichage en vol (P7), avec sa distance au pilote.</summary>
    public readonly struct ThermalColumn
    {
        public readonly ThermalMark Mark;
        public readonly float DistM;              // distance horizontale pilote -> centre de la colonne à l'altitude du pilote
        public readonly float CenterX, CenterZ;   // centre à l'altitude du pilote (borné à la colonne)
        public readonly float CenterY;            // altitude à laquelle le centre est lu

        public ThermalColumn(ThermalMark m, float dist, float cx, float cy, float cz) { Mark = m; DistM = dist; CenterX = cx; CenterY = cy; CenterZ = cz; }
    }

    public static class ThermalMarks
    {
        /// <summary>Longueur de la flèche de dérive sur la carte : le chemin parcouru en 4 minutes, borné (m).</summary>
        public const float ArrowSeconds = 240f, ArrowMinM = 120f, ArrowMaxM = 700f;

        /// <summary>Toutes les colonnes actives à l'instant courant de la simulation (la carte = ThermalField.Active).</summary>
        public static List<ThermalMark> Active(ThermalField f)
        {
            var list = new List<ThermalMark>(f.Active.Count);
            foreach (var t in f.Active) list.Add(new ThermalMark(t));
            return list;
        }

        /// <summary>Nombre maximal de colonnes dessinées sur la carte (les plus fortes) : la carte reste lisible.</summary>
        public const int MapMax = 48;

        /// <summary>Les `n` colonnes les plus fortes (ordre décroissant, puis par identifiant) : sous-ensemble de la liste donnée.</summary>
        public static List<ThermalMark> Strongest(List<ThermalMark> all, int n)
        {
            var sorted = new List<ThermalMark>(all);
            sorted.Sort((a, b) => a.Strength != b.Strength ? b.Strength.CompareTo(a.Strength) : a.Id.CompareTo(b.Id));
            if (sorted.Count > n) sorted.RemoveRange(n, sorted.Count - n);
            return sorted;
        }

        /// <summary>Longueur (m) de la flèche de dérive d'une colonne : nulle sans dérive, sinon bornée.</summary>
        public static float ArrowLengthM(float driftX, float driftZ)
        {
            float v = MathF.Sqrt(driftX * driftX + driftZ * driftZ);
            if (v < 0.05f) return 0f;
            return SimMath.Clamp(v * ArrowSeconds, ArrowMinM, ArrowMaxM);
        }

        /// <summary>Rayon du marqueur sur la carte (px) : croît avec la force (m/s), borné.</summary>
        public static float MarkerRadiusPx(float strength) => SimMath.Clamp(4f + 1.3f * strength, 5f, 12f);
    }

    // ---------------------------------------------------------------------------------------------- P7 : modes

    /// <summary>Visualisation des colonnes en vol (P7). Off par défaut : la lecture de l'air reste une compétence.</summary>
    public enum ThermalVizMode { Off = 0, Markers = 1, Columns = 2, Full = 3 }

    public static class ThermalVizPolicy
    {
        /// <summary>Clé du réglage (PlayerPrefs, comme les autres réglages). Local : jamais transmis en multijoueur.</summary>
        public const string PrefKey = "cm.thermviz";
        public const int ModeCount = 4;
        /// <summary>Colonnes cherchées dans ce rayon (m), plafond de colonnes affichées, et rayon des colonnes complètes
        /// (au-delà : marqueur seul).</summary>
        public const float RangeM = 3000f, ColumnRangeM = 2000f;
        public const int MaxColumns = 8;

        public static ThermalVizMode Clamp(int m) => (ThermalVizMode)Math.Max(0, Math.Min(ModeCount - 1, m));

        /// <summary>Mode en vigueur : le vol accessible active « Complet » automatiquement (TurbulenceScale &lt; 1).</summary>
        public static ThermalVizMode Effective(ThermalVizMode chosen, bool accessible) => accessible ? ThermalVizMode.Full : chosen;

        public static bool ShowsMarkers(ThermalVizMode m) => m != ThermalVizMode.Off;
        public static bool ShowsColumns(ThermalVizMode m) => m == ThermalVizMode.Columns || m == ThermalVizMode.Full;
        /// <summary>Anneau au sol et bord en surbrillance : seulement en « Complet ».</summary>
        public static bool ShowsRingAndEdge(ThermalVizMode m) => m == ThermalVizMode.Full;
        /// <summary>« Complet » montre aussi les bulles coupées du sol ; les autres modes les écartent.</summary>
        public static bool ShowsCut(ThermalVizMode m) => m == ThermalVizMode.Full;

        /// <summary>Niveau de détail d'une colonne à cette distance : marqueur seul au-delà de ColumnRangeM.</summary>
        public static bool ColumnAt(ThermalVizMode m, float distM) => ShowsColumns(m) && distM <= ColumnRangeM;

        /// <summary>Colonnes à afficher : actives, dans RangeM, triées par distance croissante, au plus MaxColumns ; les bulles
        /// coupées du sol ne sont gardées que si `includeCut`. Lecture pure de ThermalField.</summary>
        public static List<ThermalColumn> Select(ThermalField f, Vector3 pilot, bool includeCut, float rangeM = RangeM, int max = MaxColumns)
        {
            var all = new List<ThermalColumn>();
            foreach (var t in f.Active)
            {
                if (t.EndAge > 0f && !includeCut) continue;
                float h = SimMath.Clamp(pilot.Y, t.Bottom, t.Top);
                Vector2 c = ThermalField.CenterAt(t, h);
                float d = MathF.Sqrt((c.X - pilot.X) * (c.X - pilot.X) + (c.Y - pilot.Z) * (c.Y - pilot.Z));
                if (d > rangeM) continue;
                all.Add(new ThermalColumn(new ThermalMark(t), d, c.X, h, c.Y));
            }
            all.Sort((a, b) => a.DistM != b.DistM ? a.DistM.CompareTo(b.DistM) : a.Mark.Id.CompareTo(b.Mark.Id));
            if (all.Count > max) all.RemoveRange(max, all.Count - max);
            return all;
        }
    }

    // ---------------------------------------------------------------------------------------------- P2 : oiseaux

    /// <summary>Pose d'un oiseau (position Sim, cap de vol en rad dans le plan, inclinaison).</summary>
    public readonly struct BirdPose
    {
        public readonly int ColumnId, Index;
        public readonly Vector3 Pos;
        public readonly float YawRad;    // direction du vol : 0 = +x, π/2 = +z (plan xz de la simulation)
        public readonly float BankRad;
        public BirdPose(int col, int idx, Vector3 pos, float yaw, float bank) { ColumnId = col; Index = idx; Pos = pos; YawRad = yaw; BankRad = bank; }
    }

    public static class ThermalBirds
    {
        /// <summary>Colonnes cherchées dans ce rayon (m), au plus MaxColumns colonnes, 3 à 5 oiseaux par colonne.</summary>
        public const float RangeM = 3000f;
        public const int MaxColumns = 8, MinBirds = 3, MaxBirdsPerColumn = 5;
        /// <summary>Force minimale d'une colonne pour attirer des oiseaux (m/s) et marge verticale (m) aux extrémités.</summary>
        public const float MinStrength = 0.9f, EdgeM = 30f;

        static ulong H(int seed, int id, int k) => ThermalField.CycleSeed(seed, id, 70000 + k);
        static float U(ulong h, int shift) => ((h >> shift) & 0xFFFF) / 65536f;

        /// <summary>Une colonne attire-t-elle des oiseaux ? Active, nourrie par le sol, assez forte et assez haute.</summary>
        public static bool Attracts(Thermal t) => t.EndAge <= 0f && t.Strength >= MinStrength && (t.Top - 30f) - (t.Bottom + EdgeM) > 20f;

        /// <summary>Nombre d'oiseaux d'une colonne (3 à 5, fonction de la graine et de la colonne).</summary>
        public static int CountFor(int seed, int id) => MinBirds + (int)(H(seed, id, -1) % (ulong)(MaxBirdsPerColumn - MinBirds + 1));

        /// <summary>Pose de l'oiseau `k` de la colonne à l'instant d'animation `t` (s). Fonction pure de (graine, colonne, t) :
        /// l'oiseau tourne à 35 à 65 % du rayon autour du centre (CenterAt) et monte avec le sommet de la bulle.</summary>
        public static BirdPose Pose(Thermal th, int seed, int k, double t)
        {
            ulong h = H(seed, th.Id, k);
            float lo = th.Bottom + EdgeM, hi = th.Top - EdgeM;
            float span = MathF.Max(hi - lo, 1f);
            // Hauteur : sous le sommet de la bulle (qui monte à Rise m/s tant que le plafond n'est pas atteint), l'oiseau la suit.
            float lag = 0.05f * span + U(h, 0) * 0.6f * span;
            float bob = 3f * MathF.Sin((float)(t * 0.35) + U(h, 16) * 6.2832f);
            float y = SimMath.Clamp(hi - lag + bob, lo, hi);
            Vector2 c = ThermalField.CenterAt(th, y);
            float radius = th.Radius0 + 0.1f * (y - th.Base);
            float r = radius * (0.35f + 0.3f * U(h, 32));
            // Sens de rotation commun à la colonne (les oiseaux d'un même thermique tournent dans le même sens).
            float dir = (H(seed, th.Id, -2) & 1UL) == 0UL ? 1f : -1f;
            float period = 15f + 7f * U(h, 48);
            float a = U(h, 8) * 6.2832f + dir * (float)(t * 6.2832 / period);
            var pos = new Vector3(c.X + r * MathF.Cos(a), y, c.Y + r * MathF.Sin(a));
            float yaw = a + dir * 1.5708f;
            return new BirdPose(th.Id, k, pos, yaw, dir * 0.35f);
        }

        /// <summary>Tous les oiseaux des colonnes proches du spectateur (au plus MaxColumns colonnes, les plus proches).</summary>
        public static List<BirdPose> Poses(ThermalField f, int seed, double t, Vector3 viewer, List<BirdPose> into = null)
        {
            var list = into ?? new List<BirdPose>();
            list.Clear();
            var cand = new List<(float D, Thermal T)>();
            foreach (var th in f.Active)
            {
                if (!Attracts(th)) continue;
                Vector2 c = ThermalField.CenterAt(th, SimMath.Clamp(viewer.Y, th.Bottom, th.Top));   // là où sont les oiseaux, pas le pied
                float dx = c.X - viewer.X, dz = c.Y - viewer.Z;
                float d = MathF.Sqrt(dx * dx + dz * dz);
                if (d > RangeM) continue;
                cand.Add((d, th));
            }
            cand.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.T.Id.CompareTo(b.T.Id));
            for (int i = 0; i < cand.Count && i < MaxColumns; i++)
            {
                int n = CountFor(seed, cand[i].T.Id);
                for (int k = 0; k < n; k++) list.Add(Pose(cand[i].T, seed, k, t));
            }
            return list;
        }
    }

    // ---------------------------------------------------------------------------------------------- P3 : sonde d'air

    public enum ProbeDir { Front = 0, Back = 1, Left = 2, Right = 3 }

    /// <summary>Résultat d'une sonde : l'air thermique (m/s, arrondi au dixième) en 4 points à 25 m et ici.</summary>
    public readonly struct ProbeReading
    {
        public readonly float Here, Front, Back, Left, Right;
        public readonly ProbeDir Best;
        public readonly float BestValue;
        /// <summary>Une direction vaut mieux qu'ici d'au moins MinGain et monte (BestValue &gt; 0,2).</summary>
        public readonly bool Worth;

        public ProbeReading(float here, float front, float back, float left, float right)
        {
            Here = here; Front = front; Back = back; Left = left; Right = right;
            Best = ProbeDir.Front; BestValue = front;
            if (back > BestValue) { Best = ProbeDir.Back; BestValue = back; }
            if (left > BestValue) { Best = ProbeDir.Left; BestValue = left; }
            if (right > BestValue) { Best = ProbeDir.Right; BestValue = right; }
            Worth = BestValue > 0.2f && BestValue - here >= AirProbe.MinGain - 1e-4f;
        }

        public float Value(ProbeDir d) => d == ProbeDir.Front ? Front : d == ProbeDir.Back ? Back : d == ProbeDir.Left ? Left : Right;
    }

    public static class AirProbe
    {
        /// <summary>Même distance de sonde que l'IA (AiPilot : 25 m de part et d'autre) ; pas de portée magique.</summary>
        public const float RadiusM = 25f;
        /// <summary>Une sonde toutes les 2 s au plus ; le résultat reste affiché 3 s.</summary>
        public const double CooldownS = 2.0, DisplayS = 3.0;
        public const float MinGain = 0.2f;

        static float R1(float v) => MathF.Round(v, 1, MidpointRounding.AwayFromZero);

        /// <summary>Vecteur « devant » d'un cap (rad, 0 = nord, π/2 = est) dans le repère de la simulation (nord = −z).</summary>
        public static Vector2 Forward(float headingRad) => new Vector2(MathF.Sin(headingRad), -MathF.Cos(headingRad));
        /// <summary>Vecteur « à droite » (est quand le cap est le nord).</summary>
        public static Vector2 Right(float headingRad) => new Vector2(MathF.Cos(headingRad), MathF.Sin(headingRad));

        /// <summary>Point sondé dans une direction relative au cap.</summary>
        public static Vector3 PointOf(Vector3 pilot, float headingRad, ProbeDir d)
        {
            Vector2 f = Forward(headingRad), r = Right(headingRad);
            Vector2 o = d == ProbeDir.Front ? f : d == ProbeDir.Back ? -f : d == ProbeDir.Left ? -r : r;
            return new Vector3(pilot.X + o.X * RadiusM, pilot.Y, pilot.Z + o.Y * RadiusM);
        }

        /// <summary>Air thermique en un point : la composante verticale de ThermalField.VerticalAt (celle que lit l'IA).</summary>
        public static float ThermalAt(ThermalField f, Vector3 p, bool humid) => f.VerticalAt(p, humid).X;

        public static ProbeReading Sample(ThermalField f, Vector3 pilot, float headingRad, bool humid)
            => new ProbeReading(R1(ThermalAt(f, pilot, humid)),
                                R1(ThermalAt(f, PointOf(pilot, headingRad, ProbeDir.Front), humid)),
                                R1(ThermalAt(f, PointOf(pilot, headingRad, ProbeDir.Back), humid)),
                                R1(ThermalAt(f, PointOf(pilot, headingRad, ProbeDir.Left), humid)),
                                R1(ThermalAt(f, PointOf(pilot, headingRad, ProbeDir.Right), humid)));
    }

    /// <summary>Cadence et durée d'affichage de la sonde : horloge fournie par l'appelant (aucun temps réel ici).</summary>
    public sealed class AirProbeState
    {
        double _last = double.NegativeInfinity;
        public ProbeReading Reading { get; private set; }
        public bool Has { get; private set; }

        /// <summary>Demande une sonde : refusée tant que CooldownS ne s'est pas écoulé depuis la précédente.</summary>
        public bool TryProbe(double now, ThermalField f, Vector3 pilot, float headingRad, bool humid)
        {
            if (now - _last < AirProbe.CooldownS) return false;
            _last = now;
            Reading = AirProbe.Sample(f, pilot, headingRad, humid);
            Has = true;
            return true;
        }

        /// <summary>Le résultat est affiché pendant DisplayS secondes.</summary>
        public bool Visible(double now) => Has && now - _last < AirProbe.DisplayS;

        public void Reset() { _last = double.NegativeInfinity; Has = false; }
    }

    // ---------------------------------------------------------------------------------------------- V34 : disponibilité

    /// <summary>Pourquoi on voit (ou non) des thermiques maintenant. NoSun : le soleil n'a pas chauffé le sol (avant 9 h, ou le soir) ;
    /// TooWeak : la convection existe mais reste sous le seuil (matinée, préréglage faible) ; NoneNearby : il y en a, mais pas à moins de
    /// 3 km ; Active : au moins une colonne dans le rayon.</summary>
    public enum ThermalAvail { Active = 0, NoSun = 1, TooWeak = 2, NoneNearby = 3 }

    public static class ThermalAvailability
    {
        /// <summary>Seuil de ThermalField.Update : sous cette force du jour, aucun thermique n'est produit.</summary>
        public const float MinDayStrength = 0.2f;

        /// <summary>Lecture pure (heure, force du jour, colonnes actives) : même logique que ThermalField.Update.</summary>
        public static ThermalAvail Of(Weather w, Vector3 pilot, float rangeM = ThermalVizPolicy.RangeM)
        {
            if (w == null) return ThermalAvail.NoSun;
            if (w.Diurnal() <= 0.001f) return ThermalAvail.NoSun;
            if (w.ThermalStrengthNow() < MinDayStrength) return ThermalAvail.TooWeak;
            if (ThermalVizPolicy.Select(w.Thermals, pilot, true, rangeM, 1).Count > 0) return ThermalAvail.Active;
            return w.Thermals.Active.Count == 0 ? ThermalAvail.TooWeak : ThermalAvail.NoneNearby;
        }

        /// <summary>Clé de texte qui explique l'absence de thermique ; "" si Active.</summary>
        public static string KeyOf(ThermalAvail a)
            => a == ThermalAvail.NoSun ? "THERMAV_NOSUN" : a == ThermalAvail.TooWeak ? "THERMAV_WEAK" : a == ThermalAvail.NoneNearby ? "THERMAV_NONE" : "";
    }

    /// <summary>Limiteur du message « pas de thermique » quand la visualisation est activée : une fois par vol, puis pas avant MinGapS.
    /// Horloge fournie par l'appelant.</summary>
    public sealed class ThermalNotice
    {
        public const double MinGapS = 60.0;
        double _last = double.NegativeInfinity;
        bool _toldThisFlight;

        /// <summary>Vrai (une fois) si le message doit être posé maintenant.</summary>
        public bool ShouldTell(double now, bool flying, bool vizOn, ThermalAvail avail)
        {
            if (!flying) { _toldThisFlight = false; return false; }
            if (!vizOn || avail == ThermalAvail.Active || _toldThisFlight || now - _last < MinGapS) return false;
            _toldThisFlight = true;
            _last = now;
            return true;
        }
    }
}
