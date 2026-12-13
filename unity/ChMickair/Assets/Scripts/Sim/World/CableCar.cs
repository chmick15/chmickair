using System;
using System.Collections.Generic;
using System.Numerics;

// Téléphérique Saint-Aile → Cumulus : un raccourci de ~1 360 m de dénivelé,
// à débloquer avec le forfait (boutique de Lucie).
//
// v33 (lot V33-REFUGE) : la même classe sert aux télésièges (LiftSpec.Chair : sièges au lieu de cabines, vitesse de
// 2,3 m/s, passage payé en pièces, plage d'ouverture). Une « ligne » = une boucle ; LiftNetwork réunit les lignes de la
// vallée (téléphérique compris) pour que le jeu les pilote comme une seule.
//
// Explication
// -----------
// Les cabines forment UNE boucle : la voie montante et la voie descendante sont
// les deux moitiés d'un même anneau de longueur 2 × Length. Une position « u »
// de l'anneau est soit sur la montée (u = distance depuis la gare aval), soit sur
// la descente (u = 2 × Length − distance). Toutes les cabines sont à des positions
// fixes de l'anneau, espacées de Spacing (~200 m) : elles tournent ensemble, à la
// même vitesse. La cabine du joueur n'est pas un objet à part, c'est l'une des
// cabines de la boucle (CableCar.CabinPosition).
//
// Cycle d'un passage (phases, CablePhase) :
//   Attente   → le joueur est sur le quai (zone d'embarquement) ; la boucle tourne.
//   Approche  → la cabine à embarquer arrive : la boucle ralentit jusqu'à la gare.
//   Embarquement → la boucle est à l'arrêt, les portes s'ouvrent, le randonneur
//               marche jusqu'à la cabine, les portes se referment (BoardTime).
//   Trajet    → la boucle repart (démarrage progressif), la cabine emporte le joueur.
//   Arrivée   → approche de la gare d'arrivée, arrêt, portes, débarquement (AlightTime).
// Toute la boucle est arrêtée pendant qu'une cabine est à quai : c'est le même
// anneau pour toutes les cabines, on ne peut pas en freiner une seule.
// Le plancher de la cabine à quai est à la hauteur du quai (StationDip) : le
// randonneur passe du quai dans la cabine sans marche.
namespace ChMickair.Sim
{
    /// <summary>Étape du téléphérique (voir l'explication ci-dessus).</summary>
    public enum CablePhase { Idle, Waiting, Docking, Boarding, Riding, Arriving, Alighting }

    /// <summary>Raison pour laquelle on ne peut pas monter dans une ligne (v33) : None = on peut monter.</summary>
    public enum LiftRefusal { None, Pass, Closed, Money }

    public sealed class CableCar
    {
        /// <summary>Vitesse du téléphérique (m/s), vitesse réelle d'une grande télécabine. Les télésièges ont la leur (LiftSpec).</summary>
        public const float CableSpeed = 8f;
        /// <summary>Espacement des cabines du téléphérique (m) ; les autres lignes ont le leur (LiftSpec.CabinSpacing).</summary>
        public const float CableCabinSpacing = 200f;
        public const float BoardRadius = 6f;
        public const float PylonSpacing = 700f;
        /// <summary>Hauteur minimale du câble au-dessus du relief.</summary>
        public const float Clearance = 25f;
        /// <summary>Deux câbles parallèles écartés de LineGap : montée à droite, descente à gauche.</summary>
        public const float LineGap = 3f;
        /// <summary>Hauteur du quai au-dessus du sol de la gare (m) : on y monte par la rampe.</summary>
        public const float PlatformHeight = 0.5f;
        /// <summary>Hauteur (m) dont les cabines s'abaissent aux gares, et longueur de la portion concernée (m).
        /// Près de la gare, le plancher de la cabine est au niveau du quai : 3 m de suspente + 4,5 m d'abaissement
        /// sous le câble à 8 m (Path) → plancher à +0,5 m.</summary>
        public const float StationDip = 4.5f, DipLength = 40f;
        /// <summary>Distance (m) avant une gare à laquelle la boucle commence à ralentir pour s'arrêter.</summary>
        public const float DockDistance = 40f;
        /// <summary>s : durée de l'embarquement à quai (portes, montée à bord) et du débarquement.</summary>
        public const float BoardTime = 4f, AlightTime = 4f;
        /// <summary>s : durée du démarrage de la boucle après un arrêt à quai.</summary>
        public const float AccelTime = 4f;
        /// <summary>Vitesse minimale d'approche, en fraction de la vitesse de croisière (pour atteindre l'arrêt).</summary>
        const float MinDockFraction = 0.12f;

        public readonly RegionData Region;
        /// <summary>Description de la ligne (nom, gares, vitesse, prix, ouverture). Téléphérique : LiftSpec.Cable.</summary>
        public readonly LiftSpec Spec;
        /// <summary>Vitesse de la boucle (m/s, sans SpeedMult), selon la ligne.</summary>
        public readonly float SpeedMs;
        /// <summary>Gare aval (sol).</summary>
        public Vector3 Bottom;
        /// <summary>Gare amont (sol).</summary>
        public Vector3 Top;
        /// <summary>Points du câble (gares + sommets de pylônes).</summary>
        public List<Vector3> Path = new List<Vector3>();
        /// <summary>Longueur d'une voie (m).</summary>
        public float Length;
        /// <summary>Nombre de cabines sur la boucle (pair : une moitié par voie) et écart entre elles (m).</summary>
        public readonly int Cabins;
        public readonly float Spacing;

        /// <summary>Quais des gares (pour le marcheur) : hauteur du quai au point xz, −∞ hors quai.</summary>
        public float DeckLevel(Vector2 xz)
        {
            float h = float.NegativeInfinity;
            foreach (var d in _decks) h = MathF.Max(h, d.Level(xz));
            return h;
        }

        /// <summary>Position de la boucle (m), avance à Speed × SpeedMult à chaque pas de simulation.</summary>
        public double Ring;
        /// <summary>Accélération de la boucle entière (R, Maj : toutes les cabines ensemble).</summary>
        public float SpeedMult = 1f;

        // État du joueur
        /// <summary>Étape courante du passage du joueur.</summary>
        public CablePhase Phase { get; private set; } = CablePhase.Idle;
        /// <summary>Le joueur attend la prochaine cabine sur le quai (la boucle tourne).</summary>
        public bool Waiting => Phase == CablePhase.Waiting;
        /// <summary>Le joueur est dans la cabine et elle roule (ou ralentit vers la gare d'arrivée).</summary>
        public bool Riding => Phase == CablePhase.Riding || Phase == CablePhase.Arriving;
        /// <summary>Le joueur a pris la main sur la boucle : pas de marche, la cabine ou le quai commandent.</summary>
        public bool Busy => Phase != CablePhase.Idle && Phase != CablePhase.Waiting;
        /// <summary>Sens du trajet : true = montée (depuis la gare aval).</summary>
        public bool GoingUp = true;
        /// <summary>Vitesse courante de la boucle (m/s, sans SpeedMult).</summary>
        float _v;
        double _stop;          // anneau de l'arrêt en cours (approche ou arrivée)
        double _rideStart;     // anneau de la gare de départ du trajet
        double _phaseT;        // s écoulées dans l'étape (embarquement, débarquement)

        readonly List<StationDeck> _decks = new List<StationDeck>();

        /// <summary>Emplacements (xz) des gares : aval (près de Saint-Aile) et amont (sous le Cumulus). Ne dépendent que des
        /// lieux, pas du relief : le relief des gares (StationFlatten) peut donc être cuit après coup.</summary>
        public static (Vector2 Bottom, Vector2 Top) StationSites(RegionData region)
        {
            var a = region.PoiPosition("saint_aile");
            var b = region.PoiPosition("deco_cumulus");
            var d = SimMath.SafeNormalize(new Vector2(b.X - a.X, b.Z - a.Z));
            return (new Vector2(a.X, a.Z) + d * 140f + new Vector2(-d.Y, d.X) * 60f, new Vector2(b.X, b.Z) - d * 90f);
        }

        /// <summary>Le téléphérique Saint-Aile → Cumulus (gares de StationSites).</summary>
        public CableCar(RegionData region) : this(region, LiftSpec.Cable(StationSites(region))) { }

        /// <summary>Une ligne quelconque (télésiège de v33) : gares aux positions de `spec`, sur le relief de `region`.</summary>
        public CableCar(RegionData region, LiftSpec spec)
        {
            Region = region;
            Spec = spec;
            SpeedMs = spec.SpeedMs;
            Bottom = Ground(spec.Bottom);
            Top = Ground(spec.Top);
            BuildPath();
            int k = Math.Max(1, (int)Math.Round(Length / spec.CabinSpacing));
            Cabins = 2 * k;
            Spacing = 2f * Length / Cabins;
            // Quais : la gare aval reçoit le câble vers l'amont, la gare amont celui vers l'aval.
            var dirUp = DirAt(0f);
            var dirDown = -DirAt(Length);
            _decks.Add(new StationDeck(region.Hf, Bottom, new Vector2(dirUp.X, dirUp.Z)));
            _decks.Add(new StationDeck(region.Hf, Top, new Vector2(dirDown.X, dirDown.Z)));
        }

        Vector3 Ground(Vector2 xz) => new Vector3(xz.X, Region.Hf.HeightAt(xz.X, xz.Y), xz.Y);

        /// Pylônes : on part du câble tendu entre les deux gares ; tant qu'une portée
        /// passe à moins de Clearance du relief, on plante un pylône au point le plus
        /// critique (assez haut pour dégager le sol) et on recommence sur chaque moitié.
        void BuildPath()
        {
            // Pylônes réguliers d'abord (une portée de plusieurs km serait irréaliste)…
            Path = new List<Vector3> { Bottom + new Vector3(0, 8, 0) };
            float total = new Vector2(Top.X - Bottom.X, Top.Z - Bottom.Z).Length();
            int n = Math.Max((int)(total / PylonSpacing), 1);
            for (int k = 1; k < n; k++)
            {
                float t = (float)k / n;
                var xz = Vector2.Lerp(SimMath.XZ(Bottom), SimMath.XZ(Top), t);
                float straight = SimMath.Lerp(Bottom.Y, Top.Y, t) + 8f;
                Path.Add(new Vector3(xz.X, MathF.Max(straight, Region.Hf.HeightAt(xz.X, xz.Y) + Clearance + 12f), xz.Y));
            }
            Path.Add(Top + new Vector3(0, 8, 0));
            // … puis des pylônes supplémentaires là où une portée frôle le relief.
            int seg = 0;
            while (seg < Path.Count - 1 && Path.Count < 40)
            {
                var a = Path[seg];
                var b = Path[seg + 1];
                float worst = 0f;
                float worstT = -1f;
                for (int k = 1; k < 40; k++)
                {
                    float t = k / 40f;
                    var p = Vector3.Lerp(a, b, t);
                    // Près des gares, le câble est forcément bas : marge réduite.
                    float near = MathF.Min(new Vector2(p.X - Bottom.X, p.Z - Bottom.Z).Length(), new Vector2(p.X - Top.X, p.Z - Top.Z).Length());
                    float need = Clearance * SimMath.Clamp(near / 200f, 0f, 1f);
                    float lack = Region.Hf.HeightAt(p.X, p.Z) + need - (p.Y - 3f);
                    if (lack > worst)
                    {
                        worst = lack;
                        worstT = t;
                    }
                }
                if (worstT < 0f)
                {
                    seg++;
                    continue;
                }
                var q = Vector3.Lerp(a, b, worstT);
                Path.Insert(seg + 1, new Vector3(q.X, Region.Hf.HeightAt(q.X, q.Z) + Clearance + 12f, q.Z));
            }
            Length = 0f;
            for (int i = 1; i < Path.Count; i++) Length += Vector3.Distance(Path[i], Path[i - 1]);
        }

        /// <summary>"up" / "down" si on peut embarquer ici, "" sinon (voir Refusal pour la raison).</summary>
        public string CanBoard(Vector3 pos, Inventory inv, float hour = 12f)
        {
            if (Refusal(inv, hour) != LiftRefusal.None) return "";
            if (Vector3.Distance(pos, BoardPoint(true)) < BoardRadius) return "up";
            if (Vector3.Distance(pos, BoardPoint(false)) < BoardRadius) return "down";
            return "";
        }

        /// <summary>Pourquoi on ne peut pas monter maintenant (v33) : forfait absent (téléphérique), fermé (heure hors de la
        /// plage d'ouverture), pièces insuffisantes (télésiège). None : on peut monter.</summary>
        public LiftRefusal Refusal(Inventory inv, float hour)
        {
            if (Spec.Fare == 0) return inv.HasGear("cable_pass") ? LiftRefusal.None : LiftRefusal.Pass;
            if (!Spec.IsOpen(hour)) return LiftRefusal.Closed;
            return inv.Coins >= Spec.Fare ? LiftRefusal.None : LiftRefusal.Money;
        }

        /// <summary>Prend le prix du passage (télésiège : pièces). Vrai si payé ou gratuit ; faux si les pièces manquent.</summary>
        public bool Charge(Inventory inv) => Spec.Fare == 0 || inv.Spend(Spec.Fare);

        public bool NearStation(Vector3 pos)
            => Vector3.Distance(pos, BoardPoint(true)) < BoardRadius || Vector3.Distance(pos, BoardPoint(false)) < BoardRadius;

        /// <summary>Gare de la ligne la plus proche de pos (au sol) : Bottom ou Top, selon la distance (v33).</summary>
        public Vector3 NearestStationPoint(Vector3 pos)
            => Vector3.Distance(pos, BoardPoint(true)) <= Vector3.Distance(pos, BoardPoint(false)) ? BoardPoint(true) : BoardPoint(false);

        /// <summary>Point d'embarquement : centre du quai (au niveau du plancher des cabines).</summary>
        public Vector3 BoardPoint(bool bottom) => (bottom ? Bottom : Top) + new Vector3(0f, PlatformHeight, 0f);

        /// <summary>Demande l'embarquement : le joueur monte à bord de la prochaine cabine qui passe à la gare.</summary>
        public void Board(bool up)
        {
            if (Phase != CablePhase.Idle) return;
            Phase = CablePhase.Waiting;
            GoingUp = up;
        }

        /// <summary>Renonce à attendre la cabine (le joueur a quitté le quai). Sans effet une fois la cabine en approche.</summary>
        public void CancelBoard()
        {
            if (Phase == CablePhase.Waiting) Phase = CablePhase.Idle;
        }

        /// <summary>Prochain arrêt de la boucle à la gare (multiple de Spacing).</summary>
        double NextStation() => (Math.Floor(Ring / Spacing) + 1.0) * Spacing;

        /// <summary>Un pas de simulation : la boucle tourne (ralentie ou arrêtée aux gares) ; étapes du passage.
        /// Renvoie true à l'arrivée (une seule fois : la cabine est à quai, les portes s'ouvrent).</summary>
        public bool Step(float dt)
        {
            float vmax = SpeedMs * SpeedMult;
            bool arrived = false;
            // Approche : la cabine à embarquer est à DockDistance de la gare.
            if (Phase == CablePhase.Waiting && NextStation() - Ring <= DockDistance)
            {
                Phase = CablePhase.Docking;
                _stop = NextStation();
            }
            // Vitesse visée : croisière, ou ralentissement vers l'arrêt (vitesse ∝ √distance restante).
            bool stopping = Phase == CablePhase.Docking || Phase == CablePhase.Arriving;
            float target;
            if (Phase == CablePhase.Boarding || Phase == CablePhase.Alighting) target = 0f;
            else if (stopping)
            {
                double rem = Math.Max(_stop - Ring, 0.0);
                float frac = (float)Math.Sqrt(Math.Min(1.0, rem / DockDistance));
                target = vmax * Math.Max(frac, MinDockFraction);
            }
            else target = vmax;
            // Accélération limitée, freinage immédiat (la vitesse visée décroît déjà en douceur).
            if (target >= _v) _v = Math.Min(target, _v + vmax * dt / AccelTime);
            else _v = target;
            if (vmax <= 0f) _v = 0f;

            double step = _v * dt;
            if (stopping && step >= _stop - Ring)
            {
                Ring = _stop;
                _v = 0f;
                if (Phase == CablePhase.Docking)
                {
                    Phase = CablePhase.Boarding;
                    _rideStart = Ring;
                    _phaseT = 0.0;
                }
                else
                {
                    Phase = CablePhase.Alighting;
                    _phaseT = 0.0;
                    arrived = true;
                }
            }
            else Ring += step;

            switch (Phase)
            {
                case CablePhase.Boarding:
                    _phaseT += dt;
                    if (_phaseT >= BoardTime) { Phase = CablePhase.Riding; _phaseT = 0.0; }
                    break;
                case CablePhase.Riding:
                    if (Ring - _rideStart >= Length - DockDistance)
                    {
                        Phase = CablePhase.Arriving;
                        _stop = _rideStart + Length;
                    }
                    break;
                case CablePhase.Alighting:
                    _phaseT += dt;
                    if (_phaseT >= AlightTime) { Phase = CablePhase.Idle; _phaseT = 0.0; }
                    break;
            }
            return arrived;
        }

        /// <summary>Temps de jeu (s) restant à la cabine du joueur, à la vitesse de croisière de la boucle (0 hors trajet) (v29).</summary>
        public float RideRemainingS
        {
            get
            {
                if (!Riding) return 0f;
                double rem = Math.Max(0.0, _rideStart + Length - Ring);
                return (float)(rem / Math.Max(SpeedMs * SpeedMult, 1e-3f));
            }
        }

        /// <summary>Avancement du trajet (m) depuis la gare de départ (0 hors trajet).</summary>
        public float Progress => Phase == CablePhase.Riding || Phase == CablePhase.Arriving || Phase == CablePhase.Alighting
            ? (float)Math.Min(Ring - _rideStart, Length) : 0f;

        /// <summary>Entrée pendant l'attente ou l'approche : la cabine est à quai, on monte tout de suite. Renvoie le temps (s).</summary>
        public double SkipWait()
        {
            if (Phase != CablePhase.Waiting && Phase != CablePhase.Docking) return 0.0;
            double crossing = Phase == CablePhase.Docking ? _stop : NextStation();
            double t = (crossing - Ring) / Math.Max(SpeedMs * SpeedMult, 1e-3f);
            Ring = crossing;
            _rideStart = crossing;
            _v = 0f;
            Phase = CablePhase.Riding;
            return t;
        }

        /// <summary>Entrée pendant le trajet : arrivée immédiate (le temps passe, la boucle avance avec nous).
        /// Renvoie le temps écoulé (s). Le joueur est alors débarqué (étape Idle).</summary>
        public double SkipRide()
        {
            if (Phase != CablePhase.Riding && Phase != CablePhase.Arriving) return 0.0;
            double end = _rideStart + Length;
            double t = (end - Ring) / Math.Max(SpeedMs * SpeedMult, 1e-3f);
            Ring = end;
            _v = 0f;
            Phase = CablePhase.Idle;
            return t;
        }

        /// <summary>Position u de l'anneau (0 ≤ u < 2 × Length) : point du plancher de la cabine et sens de marche.</summary>
        public Vector3 PoseAt(double u, out Vector3 heading)
        {
            double ring = 2.0 * Length;
            u = ((u % ring) + ring) % ring;
            bool up = u < Length;
            float d = (float)(up ? u : ring - u);
            var dir = DirAt(d);
            heading = up ? dir : -dir;
            return LinePoint(d, up);
        }

        /// <summary>Anneau de la cabine du joueur : gare de départ (0 ou L) + avancement.</summary>
        public double PlayerRing => (GoingUp ? 0.0 : Length) + Progress;

        /// <summary>Position du plancher de la cabine du joueur (même calcul que les autres cabines).</summary>
        public Vector3 CabinPosition() => PoseAt(PlayerRing, out _);

        /// <summary>Vrai si la cabine d'indice i est celle du joueur (sur le quai ou à bord).
        /// Pendant l'approche, c'est la cabine qui arrive à la gare de départ.</summary>
        public bool IsPlayerCabin(int i)
        {
            double ring = 2.0 * Length;
            double u = Ring + i * (double)Spacing;
            double diff = ((u - PlayerRing) % ring + ring) % ring;
            return diff < 1e-3 || ring - diff < 1e-3;
        }

        /// <summary>Position de la cabine d'indice i (0 ≤ i < Cabins) à l'instant courant de la boucle.</summary>
        public Vector3 CabinAt(int i, out Vector3 heading)
            => PoseAt(Ring + i * (double)Spacing, out heading);

        /// <summary>Point du plancher d'une cabine sur la voie montante (up) ou descendante, à d m de la gare aval.</summary>
        public Vector3 LinePoint(float d, bool up)
        {
            var dir = DirAt(d);
            var right = SimMath.SafeNormalize(new Vector3(-dir.Z, 0f, dir.X));
            return PointAt(d) + right * (LineGap * 0.5f * (up ? 1f : -1f));
        }

        /// <summary>Hauteur de la suspente au point d (m) : câble − plancher, abaissement des gares compris.</summary>
        public float HangerAt(float d)
        {
            float near = MathF.Min(d, Length - d);
            return 3f + StationDip * (1f - SimMath.Smoothstep(0f, DipLength, near));
        }

        /// <summary>Hauteur de suspente (m) de la cabine à l'anneau u (même correspondance que PoseAt).</summary>
        public float HangerOnRing(double u)
        {
            double ring = 2.0 * Length;
            u = ((u % ring) + ring) % ring;
            return HangerAt((float)(u < Length ? u : ring - u));
        }

        /// <summary>Point du câble au-dessus d'une cabine (même xz que son plancher), pour la suspente.</summary>
        public Vector3 CableAbove(float d, bool up) => LinePoint(d, up) + new Vector3(0, HangerAt(d), 0);

        /// <summary>Direction du câble (de la gare aval vers l'amont) à la distance d.</summary>
        public Vector3 DirAt(float d)
        {
            float acc = 0f;
            for (int i = 1; i < Path.Count; i++)
            {
                float seg = Vector3.Distance(Path[i], Path[i - 1]);
                if (acc + seg >= d || i == Path.Count - 1) return SimMath.SafeNormalize(Path[i] - Path[i - 1]);
                acc += seg;
            }
            return new Vector3(0, 0, -1);   // Vector3.FORWARD de Godot
        }

        /// <summary>Point de la voie à la distance d : le câble, moins la hauteur de suspente, et
        /// moins l'abaissement des cabines près des gares (elles arrivent au niveau du quai).</summary>
        public Vector3 PointAt(float d) => CablePointAt(d) - new Vector3(0, HangerAt(d), 0);

        Vector3 CablePointAt(float d)
        {
            float acc = 0f;
            for (int i = 1; i < Path.Count; i++)
            {
                float seg = Vector3.Distance(Path[i], Path[i - 1]);
                if (acc + seg >= d) return Vector3.Lerp(Path[i - 1], Path[i], (d - acc) / seg);
                acc += seg;
            }
            return Path[Path.Count - 1];
        }

        /// <summary>Où l'on descend de la cabine.</summary>
        public Vector3 Arrival() => GoingUp ? Top : Bottom;

        /// <summary>Quai d'arrivée (au niveau du plancher) : où le randonneur se retrouve après un passage, Entrée comprise
        /// (v20 : Entrée pendant le trajet posait le randonneur au quai de départ, PilotPosition renvoyant le quai de départ à l'arrêt).</summary>
        public Vector3 ArrivalPoint() => BoardPoint(!GoingUp);

        /// <summary>Abaissement (m) des pieds du randonneur assis sur un siège de télésiège : le siège est à 0,35 m au-dessus du
        /// plancher de référence, la hauteur de hanche d'un pilote est d'environ 0,9 m : les pieds pendent de 0,55 m.</summary>
        public const float SeatedFeetDropM = 0.55f;

        /// <summary>Position des pieds du randonneur dans la cabine ou sur le siège (télésiège : assis, pieds pendants).</summary>
        Vector3 Aboard() => Spec.Chair ? CabinPosition() - new Vector3(0f, SeatedFeetDropM, 0f) : CabinPosition();

        /// <summary>Position du randonneur pendant son passage : sur le quai (attente, approche), qui marche jusqu'à la
        /// cabine (embarquement), dans la cabine ou sur le siège (trajet), puis sur le quai d'arrivée (débarquement).</summary>
        public Vector3 PilotPosition()
        {
            switch (Phase)
            {
                case CablePhase.Boarding:
                {
                    // v33 (V33-SIEGE) : au télésiège, on marche jusque devant le siège (au niveau du quai), puis on s'assoit.
                    float p = Clamp01((float)(_phaseT / BoardTime));
                    if (Spec.Chair)
                        return Vector3.Lerp(Vector3.Lerp(BoardPoint(GoingUp), CabinPosition(), Smooth(Clamp01((p - 0.1f) / 0.45f))),
                                            Aboard(), SeatedFraction);
                    return Vector3.Lerp(BoardPoint(GoingUp), Aboard(), Smooth(Clamp01((p - 0.25f) / 0.5f)));
                }
                case CablePhase.Riding:
                case CablePhase.Arriving:
                    return Aboard();
                case CablePhase.Alighting:
                {
                    float p = Clamp01((float)(_phaseT / AlightTime));
                    if (Spec.Chair)
                        return Vector3.Lerp(Vector3.Lerp(Aboard(), CabinPosition(), 1f - SeatedFraction),
                                            BoardPoint(!GoingUp), Smooth(Clamp01((p - 0.4f) / 0.45f)));
                    return Vector3.Lerp(Aboard(), BoardPoint(!GoingUp), Smooth(Clamp01((p - 0.3f) / 0.5f)));
                }
                default:
                    return BoardPoint(GoingUp);
            }
        }

        /// <summary>v33 (V33-SIEGE) : 0 debout … 1 assis sur le siège (télésiège seulement ; 0 pour le téléphérique).
        /// Embarquement : on marche jusqu'au siège (jusqu'à 55 % de BoardTime), on se retourne et on s'assoit (55 → 100 %).
        /// Trajet : assis. Débarquement : on se relève (0 → 35 % d'AlightTime), puis on marche sur le quai.</summary>
        public float SeatedFraction
        {
            get
            {
                if (!Spec.Chair) return 0f;
                switch (Phase)
                {
                    case CablePhase.Boarding:
                        return Smooth(Clamp01(((float)(_phaseT / BoardTime) - 0.55f) / 0.45f));
                    case CablePhase.Riding:
                    case CablePhase.Arriving:
                        return 1f;
                    case CablePhase.Alighting:
                        return 1f - Smooth(Clamp01((float)(_phaseT / AlightTime) / 0.35f));
                    default:
                        return 0f;
                }
            }
        }

        /// <summary>Ouverture des portes de la cabine du joueur (0 fermées, 1 ouvertes) : s'ouvrent à l'arrêt, se referment au départ.</summary>
        public float DoorOpen
        {
            get
            {
                float p;
                if (Phase == CablePhase.Boarding) p = Clamp01((float)(_phaseT / BoardTime));
                else if (Phase == CablePhase.Alighting) p = Clamp01((float)(_phaseT / AlightTime));
                else return 0f;
                return Smooth(Clamp01(p / 0.2f)) * (1f - Smooth(Clamp01((p - 0.8f) / 0.2f)));
            }
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        static float Smooth(float t) => t * t * (3f - 2f * t);
    }

    /// <summary>Quai d'une gare : plateforme de 16 × 18 m à 0,5 m au-dessus du sol de la gare, et une rampe de 3 m
    /// (4 m de large) côté câble. La rampe suit le relief à son pied (pas de marche au bas) et rejoint le quai
    /// à sa hauteur. Repère : fwd = sens du câble depuis la gare.</summary>
    public sealed class StationDeck
    {
        // Mêmes cotes que le modèle de la gare (CableCarModel.Station) : quai z ∈ [−8, 10], rampe z ∈ [10, 13].
        const float HalfAcross = 8f, PlatformBack = -8f, PlatformFront = 10f, RampEnd = 13f, RampHalfAcross = 2f;

        readonly Heightfield _hf;
        readonly Vector2 _origin;
        readonly Vector2 _fwd, _side;
        readonly float _level, _edgeGround;

        public StationDeck(Heightfield hf, Vector3 station, Vector2 fwd)
        {
            _hf = hf;
            _origin = SimMath.XZ(station);
            _fwd = SimMath.SafeNormalize(fwd);
            _side = new Vector2(-_fwd.Y, _fwd.X);
            _level = station.Y + CableCar.PlatformHeight;
            var edge = _origin + _fwd * PlatformFront;
            _edgeGround = hf.HeightAt(edge.X, edge.Y);
        }

        /// <summary>Hauteur du plancher du quai ou de la rampe au point xz (−∞ hors du quai).</summary>
        public float Level(Vector2 xz)
        {
            var d = xz - _origin;
            float across = Vector2.Dot(d, _side);
            float along = Vector2.Dot(d, _fwd);
            if (MathF.Abs(across) <= HalfAcross && along >= PlatformBack && along <= PlatformFront) return _level;
            if (MathF.Abs(across) <= RampHalfAcross && along > PlatformFront && along <= RampEnd)
            {
                float t = (RampEnd - along) / (RampEnd - PlatformFront);   // 0 au pied (sol), 1 au bord du quai
                return _hf.HeightAt(xz.X, xz.Y) + (_level - _edgeGround) * t;
            }
            return float.NegativeInfinity;
        }
    }
}
