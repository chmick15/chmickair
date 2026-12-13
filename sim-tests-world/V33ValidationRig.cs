using System;
using System.Collections.Generic;
using System.Numerics;

// V33-VALIDATION : banc commun des pilotes scriptés « comme le jeu » : relief réel, décor (arbres, bâtiments), météo et heure de
// la tâche (préréglage figé, comme SetWeatherOverride), voile et sellette du joueur au moment où la tâche est proposée (voile de
// départ Bio S, inventaire neuf ; Cometa 1 pour le speedfly), poids par défaut (75 kg), incidents activés. Départ :
//  - au sol : pilote 12 m en arrière du point de décollage (ValleyBootstrap.BackOffset), voile étalée face au cap ; la course se
//    fait avec les mêmes commandes que le clavier (FlightControls : Z tenu, S pendant le gonflage si la voile monte trop vite) ;
//  - en vol : au-dessus du lieu (posé ou rive), à la hauteur de la tâche, cap face au vent (MissionController.StartLesson).
// Mêmes commandes que le joueur ensuite (freins, sellette, accélérateur, oreilles, secours).
namespace ChMickair.Sim.Tests
{
    public sealed class ValidationRig
    {
        public const float Dt = 1f / 120f;
        const float BackOffsetM = 12f;

        public readonly RegionData R;
        public readonly Weather W;
        public readonly Paraglider Pg;
        readonly FlightControls _fc = new FlightControls();
        public float T;
        /// <summary>Instant de l'envol (s), −1 avant.</summary>
        public float TakeoffS = -1f;
        public Vector3 StartPos;
        public float StartHeadingDeg;
        /// <summary>Pilote virtuel (AiPilot) prêté au pilote scripté pour le transit, l'enroulement et le posé.</summary>
        public readonly AiPilot Ai;

        public ValidationRig(string preset, float hour, WingSpec spec = null, bool rescue = false, float pilotKg = GearLoadout.DefaultPilotKg,
                             AiLevel aiLevel = AiLevel.Expert, int seed = 1)
        {
            R = TestData.Region;
            var p = WeatherPreset.ById(preset) ?? throw new ArgumentException("préréglage " + preset);
            if (hour > 0f) p.StartHour = hour;
            W = new Weather(R, p, seed) { Dynamic = false };
            var inv = new Inventory();
            Pg = new Paraglider(spec ?? ShopCatalog.WingSpecOf(ShopCatalog.DefaultWing), R.Hf, W)
            {
                LakeLevel = R.LakeLevel, Obstacles = LayoutTestData.Layout.Obstacles,
                PilotMass = GearLoadout.SimPilotMass(inv, pilotKg), IncidentsEnabled = true,
            };
            Pg.Harness = ShopCatalog.HarnessOf(inv);
            Pg.Rescue.Equipped = rescue;
            Ai = new AiPilot(aiLevel, 7UL);
        }

        /// <summary>Départ au sol (décollage : 12 m en arrière du point, face au cap), voile étalée.</summary>
        public void Ground(Poi site)
        {
            float h = site.HeadingDeg * MathF.PI / 180f;
            float back = site.Type == "takeoff" ? BackOffsetM : 0f;
            float x = site.X - MathF.Sin(h) * back, z = site.Z + MathF.Cos(h) * back;
            StartPos = new Vector3(x, R.GroundAt(x, z), z);
            StartHeadingDeg = site.HeadingDeg;
            if (!Pg.SpreadNow(StartPos, h) && !Pg.PrepareLaunch(StartPos, h)) throw new InvalidOperationException("voile non étalée à " + site.Id);
        }

        /// <summary>Départ en vol : `agl` m au-dessus du sol du lieu, cap face au vent du lieu (comme le jeu).</summary>
        public void Air(Poi site, float agl)
        {
            float g = R.GroundAt(site.X, site.Z);
            var w = W.WindAt(new Vector3(site.X, g, site.Z), (float)W.TimeS);
            float head = MathF.Atan2(-w.X, w.Z);
            if (w.X == 0f && w.Z == 0f) head = 0f;
            StartPos = new Vector3(site.X, g + agl, site.Z);
            StartHeadingDeg = head * 180f / MathF.PI;
            Pg.StartInFlight(StartPos, head);
            TakeoffS = 0f;
        }

        /// <summary>Vrai une fois en vol depuis 1,5 s (la course du décollage est finie).</summary>
        public bool Launched => TakeoffS >= 0f && T >= TakeoffS + 1.5f && Pg.CurrentState == Paraglider.State.Flying;

        /// <summary>Course et décollage au clavier (Z tenu, S pendant le gonflage si la voile monte trop vite), puis 1,5 s de course
        /// en l'air ; ensuite rien (bras hauts).</summary>
        public void LaunchKeys()
        {
            bool flying = TakeoffS >= 0f;
            bool temper = Pg.CurrentState == Paraglider.State.Inflating && Pg.InflationRate > 0.9f;
            _fc.Apply(Pg, Dt, false, new FlightInput { MoveForward = !flying || T < TakeoffS + 1.5f ? 1f : 0f, BrakesBothKey = temper });
        }

        public static void Neutral(Paraglider p)
        {
            p.RunInput = 0f; p.RaiseInput = 0f;
            p.CmdBrakeLeft = p.CmdBrakeRight = 0f;
            p.CmdSpeedbar = 0f; p.BigEars = false; p.WeightShift = 0f;
        }

        /// <summary>Un pas : `drive` fixe les commandes, puis météo et parapente avancent.</summary>
        public void Step(Action<ValidationRig> drive)
        {
            drive(this);
            W.Step(Dt);
            Pg.Step(Dt);
            T += Dt;
            if (TakeoffS < 0f && Pg.CurrentState == Paraglider.State.Flying) TakeoffS = T;
        }

        public Vector2 XZ => TaskRules.PilotXZ(Pg);
        public float Agl => Pg.HeightAboveGround();

        /// <summary>Le pilote virtuel décide (transit vers une balise avec enroulement, ou posé sur la cible) ; ses commandes sont
        /// celles du clavier (Competitor.Actuate).</summary>
        public void AiTo(Vector2 target, bool landing, float ceilingM = float.MaxValue)
        {
            var p = Pg.PilotWorldPosition();
            var wind = W.WindAt(p, (float)W.TimeS);
            float tAlt = R.GroundAt(target.X, target.Y);
            float path = float.NegativeInfinity;
            for (int k = 1; k <= 8; k++)
            {
                float f = k / 9f;
                path = MathF.Max(path, R.GroundAt(p.X + (target.X - p.X) * f, p.Z + (target.Y - p.Z) * f));
            }
            var s = new AiSense
            {
                X = p.X, Y = p.Y, Z = p.Z, HeadingDeg = Pg.HeadingDeg, Vario = Pg.Vario, AglM = Pg.HeightAboveGround(),
                TargetX = target.X, TargetZ = target.Y, TargetAltM = tAlt, Landing = landing, PathGroundM = path,
                CeilingM = ceilingM, WindX = wind.X, WindZ = wind.Z, Air = W, TimeS = (float)W.TimeS,
            };
            Competitor.Actuate(Pg, Ai.Decide(s, Dt));
        }

        /// <summary>Guidage simple vers un point : frein du côté de l'écart de cap, dosé (au plus `maxBrake`).</summary>
        public void SteerTo(Vector2 target, float maxBrake = 0.4f)
        {
            var pos = XZ;
            float want = MathF.Atan2(target.X - pos.X, -(target.Y - pos.Y)) * 180f / MathF.PI;
            SteerHeading(want, maxBrake);
        }

        public void SteerHeading(float wantDeg, float maxBrake = 0.4f)
        {
            float err = TaskRules.WrapDeg(wantDeg - Pg.HeadingDeg);
            if (MathF.Abs(err) > 5f)
            {
                float b = SimMath.Clamp(MathF.Abs(err) / 60f, 0f, maxBrake);
                if (err < 0f) Pg.CmdBrakeLeft = b; else Pg.CmdBrakeRight = b;
            }
        }

        /// <summary>Soaring de crête : allers-retours le long de la crête (axe à droite de `fwd`, ±`halfWidth` m autour de `origin`),
        /// à `depth` m devant elle ; cap calculé dans le vent mesuré, freins seuls (au plus 30 %). `dir` : sens courant (±1).</summary>
        public void RidgeLoiter(Vector2 origin, Vector2 fwd, float depth, float halfWidth, ref int dir)
        {
            var right = new Vector2(-fwd.Y, fwd.X);
            var d = XZ - origin;
            float lat = Vector2.Dot(d, right), al = Vector2.Dot(d, fwd);
            if (dir > 0 && lat > halfWidth) dir = -1;
            if (dir < 0 && lat < -halfWidth) dir = 1;
            var g = right * (dir * 4f) + fwd * SimMath.Clamp(-0.3f * (al - depth), -3f, 3f);
            var w = Wind;
            float ax = g.X - w.X, az = g.Y - w.Z;
            float want = MathF.Atan2(ax, -az) * 180f / MathF.PI;
            float err = TaskRules.WrapDeg(want - Pg.HeadingDeg);
            float f = SimMath.Clamp(MathF.Abs(err) / 30f, 0f, 1f) * 0.3f;
            Pg.CmdBrakeRight = err > 0f ? f : 0f;
            Pg.CmdBrakeLeft = err < 0f ? f : 0f;
        }

        /// <summary>Cap (degrés) d'où vient le vent au pilote (face au vent), ou NaN sans vent.</summary>
        public float IntoWindDeg()
        {
            var w = W.WindAt(Pg.PilotWorldPosition(), (float)W.TimeS);
            if (MathF.Abs(w.X) + MathF.Abs(w.Z) < 0.05f) return float.NaN;
            return MathF.Atan2(-w.X, w.Z) * 180f / MathF.PI;
        }

        /// <summary>Vent horizontal au pilote (x, z).</summary>
        public Vector3 Wind => W.WindAt(Pg.PilotWorldPosition(), (float)W.TimeS);

        /// <summary>Joue une tâche : `drive` avant chaque pas, la tâche lit le résultat après. Renvoie le statut final.</summary>
        public TaskStatus Run(IFlightTask task, Action<ValidationRig> drive, float maxS)
        {
            while (T < maxS && task.Status == TaskStatus.Running)
            {
                Step(drive);
                task.Update(Pg, Dt);
            }
            return task.Status;
        }
    }
}
