using System;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Adaptateur simulation → vue du parapente (couche Game uniquement).
// Lit la géométrie et l'état de ChMickair.Sim.Paraglider À CHAQUE CONSTRUCTION
// (rien n'est recopié en dur) : si la voile change (Windtech Bios S, nombre de
// panneaux, loi de corde…), les maillages suivent.
//
// Repères : tout ce qui sort d'ici est en repère Unity (voir Conv.cs).
//   - « repère pilote » : origine au centre de masse du pilote (Pilot.Position),
//     +y haut, +z avant ;
//   - « repère voile »  : origine au centre de masse de la voile.
namespace ChMickair.Game.Glider
{
    /// <summary>Géométrie de la voile, en repère voile Unity.</summary>
    public sealed class WingShape
    {
        public int Cells = 46;
        public float FlatSpan = 11f;
        public float ArcRadius = 5f;
        public float ArcHalfAngle = 1.1f;
        public float RootChord = 2.65f;
        public float LineLength = 6.9f;
        public float Thickness = 0.14f;          // épaisseur relative du profil (t/c de la simulation)
        public float LineAChord = 0.12f, LineBChord = 0.42f, LineCChord = 0.72f;   // attaches sur la corde
        public float BrakeHandTravelCm = 80f, BrakeFreePlayCm = 10f;               // course des mains, garde
        public float SpeedbarACm = 15f;                                             // raccourcissement des A à fond
        public float BigEarsSpan = 0.32f;                                           // part de demi-envergure repliée aux oreilles
        public Vector3 ArcCenter;                // centre de l'arc, repère voile Unity
        public Vector3 CarabinerLeft = new Vector3(-0.21f, 0.42f, 0f);   // repère pilote Unity
        public Vector3 CarabinerRight = new Vector3(0.21f, 0.42f, 0f);
        public Vector3 FeetLocal = new Vector3(0f, -0.95f, 0.15f);
        // Corde : on interpole le rapport corde / loi de base aux centres des panneaux de la simulation.
        float[] _panelEta = { 0f };
        float[] _chordRatio = { 2.65f };
        float[] _inflation = { 1f };
        float _figure, _figureT; float _heli;   // voile tenue ouverte par une figure de voltige (0..1), temps de la dernière mise à jour
        Func<float, Pose> _restPose;

        public struct Pose
        {
            public Vector3 Position;
            public Quaternion Rotation;
        }

        static float BaseLaw(float eta) => Mathf.Sqrt(Mathf.Max(1f - 0.82f * eta * eta, 0.05f));

        /// <summary>Corde (m) à la position d'envergure eta (−1 bout gauche … +1 bout droit).</summary>
        public float ChordAt(float eta) => BaseLaw(eta) * Interp(_panelEta, _chordRatio, eta);

        /// <summary>Taux de gonflage (1 = gonflé) interpolé depuis les panneaux de la simulation.</summary>
        public float InflationAt(float eta) => Interp(_panelEta, _inflation, eta);

        /// <summary>Repli des oreilles à l'envergure eta, interpolé depuis les panneaux de la simulation (0 si la liste
        /// ne correspond pas aux panneaux : le repli uniforme de la vue prend alors le relais).</summary>
        public float EarsAt(float eta, float[] perPanel)
        {
            if (perPanel == null || perPanel.Length != _panelEta.Length || perPanel.Length < 2) return -1f;
            return Interp(_panelEta, perPanel, eta);
        }

        static float Interp(float[] xs, float[] ys, float x)
        {
            if (xs.Length == 1) return ys[0];
            if (x <= xs[0]) return ys[0];
            for (int i = 1; i < xs.Length; i++)
                if (x <= xs[i]) return Mathf.Lerp(ys[i - 1], ys[i], (x - xs[i - 1]) / (xs[i] - xs[i - 1]));
            return ys[ys.Length - 1];
        }

        /// <summary>Pose de repos de la voile dans le repère pilote (calage + tangage additionnel en rad).</summary>
        public Pose RestPose(float extraPitch)
        {
            if (_restPose != null) return _restPose(extraPitch);
            return new Pose { Position = new Vector3(0f, LineLength + 0.42f + 0.6f, 0.4f), Rotation = Quaternion.identity };
        }

        /// <summary>Pose de repos pour un état de l'accélérateur (même calage que la simulation :
        /// les A raccourcis font tourner la voile autour des attaches C).</summary>
        public Pose RestPoseSpeedbar(float speedbar)
        {
            float dzAC = Mathf.Max(0.1f, (LineCChord - LineAChord) * RootChord);
            return RestPose(-(speedbar * SpeedbarACm * 0.01f) / dzAC);
        }

        /// <summary>Lit la géométrie d'une instance de la simulation.</summary>
        public static WingShape FromSim(Paraglider pg)
        {
            var s = new WingShape
            {
                Cells = Mathf.Max(8, pg.Spec.Cells),
                FlatSpan = pg.Spec.FlatSpan,
                ArcRadius = pg.ArcRadius,
                ArcHalfAngle = pg.ArcHalfAngle,
                RootChord = pg.Spec.RootChord,
                LineLength = pg.Spec.LineLength,
                ArcCenter = Conv.ToUnity(pg.ArcCenter),
                Thickness = pg.Spec.ThicknessRatio,
                LineAChord = pg.Spec.LineAChord,
                LineBChord = pg.Spec.LineBChord,
                LineCChord = pg.Spec.LineCChord,
                BrakeHandTravelCm = pg.Spec.BrakeHandTravelCm,
                BrakeFreePlayCm = pg.Spec.BrakeFreePlayCm,
                SpeedbarACm = pg.Spec.SpeedbarACm,
                BigEarsSpan = pg.Spec.BigEarsSpan,
                FeetLocal = Conv.ToUnity(pg.FeetLocal),
            };
            if (pg.CarabinerLocal != null && pg.CarabinerLocal.Length >= 2)
            {
                s.CarabinerLeft = Conv.ToUnity(pg.CarabinerLocal[0]);
                s.CarabinerRight = Conv.ToUnity(pg.CarabinerLocal[1]);
            }
            int n = pg.PanelEta.Length;
            if (n > 0)
            {
                s._panelEta = new float[n];
                s._chordRatio = new float[n];
                s._inflation = new float[n];
                for (int i = 0; i < n; i++)
                {
                    s._panelEta[i] = pg.PanelEta[i];
                    s._chordRatio[i] = pg.PanelChord[i] / BaseLaw(pg.PanelEta[i]);
                }
            }
            s.RefreshState(pg);
            s._restPose = pitch =>
            {
                var p = pg.RestCanopyTransform(pitch);
                return new Pose { Position = Conv.ToUnity(p.Origin), Rotation = Conv.ToUnity(p.Rotation) };
            };
            return s;
        }

        /// <summary>Met à jour l'état variable (gonflage des panneaux).</summary>
        public void RefreshState(Paraglider pg)
        {
            int n = Mathf.Min(_inflation.Length, pg.PanelInflation.Length);
            // v26 : un caisson décroché (sim : PanelStall) se vide en partie : le bord d'attaque se creuse, la voile se déforme.
            // Rendu seulement : la simulation (portance, polaire) n'en dépend pas.
            // Looping, SAT, infinity, spirale : la force centrifuge garde la voile ouverte et chargée. La simulation y vide des caissons (freins à fond) :
            // affichés tels quels, ils chiffonnaient toute la voile en boule. Rendu seulement.
            // Hélicoptère : la voile tourne à plat, au bord du décrochage mais ouverte d'un bout à l'autre ; elle garde un peu plus de creux que dans les autres figures.
            var mode = pg.Acro.Mode;
            bool loaded = mode == AcroMode.Loop || mode == AcroMode.Sat || mode == AcroMode.Infinity || mode == AcroMode.Spiral;
            float dt = Mathf.Clamp((float)pg.TimeS - _figureT, 0f, 0.1f);
            _figureT = (float)pg.TimeS;
            _figure = Mathf.MoveTowards(_figure, loaded ? 1f : 0f, dt * (loaded ? 6f : 0.8f));
            _heli = Mathf.MoveTowards(_heli, mode == AcroMode.Helicopter ? 1f : 0f, dt * (mode == AcroMode.Helicopter ? 2.5f : 0.8f));
            float floor = pg.CurrentState == Paraglider.State.Flying ? Mathf.Max(0.92f * Mathf.SmoothStep(0f, 1f, _figure), 0.86f * Mathf.SmoothStep(0f, 1f, _heli)) : 0f;
            for (int i = 0; i < n; i++)
            {
                float stall = i < pg.PanelStall.Length ? pg.PanelStall[i] : 0f;
                _inflation[i] = Mathf.Max(floor, pg.PanelInflation[i] * (1f - StallDeflation * Mathf.Clamp01(stall)));
            }
        }

        /// <summary>Part du gonflage perdue par un caisson complètement décroché (visuel du décrochage, v26).</summary>
        public const float StallDeflation = 0.45f;

        /// <summary>Force un gonflage (captures, tests) : une valeur par panneau de la simulation.</summary>
        public void SetInflation(Func<float, float> byEta)
        {
            for (int i = 0; i < _inflation.Length; i++) _inflation[i] = byEta(_panelEta[i]);
        }
    }

    /// <summary>Commandes et attitude du pilote pour la vue (fractions 0..1, comme la simulation).
    /// Quand la simulation aura un état « pilote » en cm (freins, accélérateur, sellette),
    /// seul <see cref="GliderSimAdapter.ReadPose"/> sera à adapter.</summary>
    [Serializable]
    public struct GliderPose
    {
        public float BrakeLeft, BrakeRight;   // course des mains : 0 = bras hauts, 1 = course totale (Spec.BrakeHandTravelCm, sous l'assise)
        public float Speedbar;                // 0..1 (jambes : pliées → tendues)
        public float WeightShift;             // −1 gauche … +1 droite (position réelle de la sellette)
        public float TorsoLeanDeg;            // buste / sellette (+ = droite) ; NaN = déduit du déport
        public float BigEars;                 // 0..1 (A' tirés)
        public bool Standing;                 // au sol, debout
        public bool WingLaidOut;              // voile au sol (étalée, en cours d'étalage / de rangement)
        public bool LaidBehind;               // v25 : voile posée et remise, à plat derrière le pilote (repère pilote tourné de 180°)
        public float LaidDistance;            // v25 : distance (m) de la voile posée et remise au pilote ; 0 = défaut
        public bool HoldRisers;               // gonflage : voile qui se lève, le pilote tient les élévateurs A
        public float Stow;                    // rangement 0 = étalée en croissant … 1 = rangée (sim : FoldProgress)
        public bool Stowing;                  // étalage ou rangement en cours (pilote agenouillé, voile manipulée)
        public float Kneel;                   // 0..1 : agenouillé face à la voile (pendant l'étalage / le rangement)
        public bool WingPacked;               // voile dans le sac : non dessinée
        public bool Lying;                    // crash : pilote couché au sol (corps posé sur le relief)
        public float LyingFraction;           // crash : 0 debout … 1 couché (sim : PilotState.LyingFraction, en 1 s)
        public float[] EarsFold;              // oreilles par panneau (sim : PanelEarsFold, 0..1) ; nul : BigEars uniforme
        public float LookYaw, LookPitch;      // regard (degrés), relatif au buste

        public const float BrakeTravelM = 0.80f;   // course des mains (Spec.BrakeHandTravelCm)
        public static float SpeedbarShortenA = 0.15f;  // m, mis à jour depuis la simulation
        public static float SpeedbarShortenB = 0.10f;
    }

    public static class GliderSimAdapter
    {
        /// <summary>Rampe lissée de a à b (0 avant a, 1 après b).</summary>
        static float Ramp(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Commandes lues dans la simulation.</summary>
        public static GliderPose ReadPose(Paraglider pg, float lookYaw = 0f, float lookPitch = 0f)
        {
            var st = pg.CurrentState;
            bool ground = st == Paraglider.State.Inflating || st == Paraglider.State.Ground ||
                          st == Paraglider.State.Landed || st == Paraglider.State.Aborted;
            var ps = pg.PilotState;
            var stowage = pg.Stowage;
            bool stowing = stowage == Paraglider.WingStowage.Folding || stowage == Paraglider.WingStowage.Spreading;
            bool packed = stowage == Paraglider.WingStowage.Packed;
            float stow = Mathf.Clamp01(pg.FoldProgress);
            float travel = Mathf.Max(1f, pg.Spec.BrakeHandTravelCm);
            GliderPose.SpeedbarShortenA = pg.Spec.SpeedbarACm * 0.01f;
            GliderPose.SpeedbarShortenB = pg.Spec.SpeedbarACm * 0.01f * 2f / 3f;
            // v25 : voile posée et remise à plat au sol (sim) : vue étalée derrière le pilote, comme la sim.
            bool laidFlat = pg.CanopyLaidFlat && (st == Paraglider.State.Landed || st == Paraglider.State.Crashed);
            return new GliderPose
            {
                BrakeLeft = Mathf.Clamp01(ps.HandLeftCm / travel),
                BrakeRight = Mathf.Clamp01(ps.HandRightCm / travel),
                Speedbar = Mathf.Clamp01(ps.LegExtension),
                WeightShift = Mathf.Clamp(ps.HarnessShift, -1f, 1f),
                TorsoLeanDeg = ps.TorsoLeanDeg,
                BigEars = Mathf.Clamp01(pg.EarsPull),
                // Pilote couché : le corps est monté debout puis posé sur le relief par la vue (sinon assis).
                Standing = ground || ps.Standing || stowing || (st == Paraglider.State.Crashed && ps.LyingFraction > 0f),
                // Voile posée ou crashée à plat : suspentes détendues (chaînette), comme au départ.
                // Posée ou crashée, la voile reste PHYSIQUE (pose de la simulation, tissu qui se couche sur le relief) :
                // l'étalage « en croissant » ne sert qu'à l'étalage / au rangement. Le croissant calé sur le pilote
                // suivait le basculement du corps et déchirait le tissu quand CanopyDown clignotait (retour client v12).
                WingLaidOut = stowing || packed || (st == Paraglider.State.Inflating && pg.InflationAngle < 0.05f) || laidFlat,
                LaidBehind = laidFlat,
                LaidDistance = laidFlat ? pg.LaidDistance : 0f,
                HoldRisers = st == Paraglider.State.Inflating && pg.InflationAngle >= 0.05f && !stowing,
                Stow = stow,
                Stowing = stowing,
                // Agenouillé pendant les manipulations (ni debout au début, ni rangé à la fin) : tourné vers la voile.
                Kneel = stowing ? Ramp(0f, 0.12f, stow) * (1f - Ramp(0.88f, 1f, stow)) : 0f,
                WingPacked = packed,
                // V33-RETRY-POSE : couché seulement pendant un crash (la vue n'incline plus le corps au départ suivant).
                Lying = st == Paraglider.State.Crashed && ps.Lying,
                LyingFraction = st == Paraglider.State.Crashed ? Mathf.Clamp01(ps.LyingFraction) : 0f,
                EarsFold = pg.PanelEarsFold,
                LookYaw = lookYaw,
                LookPitch = lookPitch,
            };
        }

        /// <summary>Pose monde du pilote (repère Unity).</summary>
        public static void PilotWorld(Paraglider pg, out Vector3 pos, out Quaternion rot)
        {
            pos = Conv.ToUnity(pg.PilotWorldPosition());
            rot = Conv.ToUnity(pg.Pilot.Orientation);
        }

        /// <summary>Rotation faite en `s` secondes à la vitesse de rotation w (rad/s, repère monde de la simulation), en repère Unity.</summary>
        public static Quaternion Turned(System.Numerics.Vector3 w, float s)
        {
            float a = w.Length() * s;
            if (a < 1e-6f) return Quaternion.identity;
            return Conv.ToUnity(System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.Normalize(w), a));
        }

        /// <summary>Pose de la voile RELATIVE au pilote (repère pilote Unity).</summary>
        public static void CanopyRelative(Paraglider pg, out Vector3 pos, out Quaternion rot)
        {
            PilotWorld(pg, out var pp, out var pr);
            Vector3 cp;
            Quaternion cr;
            if (pg.CurrentState == Paraglider.State.Inflating)
            {
                var p = pg.InflationCanopyTransform();
                cp = Conv.ToUnity(p.Origin);
                cr = Conv.ToUnity(p.Rotation);
            }
            else
            {
                cp = Conv.ToUnity(pg.CanopyWorldPosition());
                cr = Conv.ToUnity(pg.Canopy.Orientation);
            }
            var inv = Quaternion.Inverse(pr);
            pos = inv * (cp - pp);
            rot = inv * cr;
        }

        /// <summary>Instancie une voile de la simulation pour l'affichage seul (pas d'aérologie).</summary>
        public static Paraglider CreateDisplayGlider()
        {
            WingSpec spec = null;
            // Fabrique « Default » de WingSpec, sinon la première fabrique statique sans argument
            // (le nom évolue avec la voile choisie).
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            var def = typeof(WingSpec).GetMethod("Default", flags, null, Type.EmptyTypes, null);
            if (def != null && def.ReturnType == typeof(WingSpec)) spec = (WingSpec)def.Invoke(null, null);
            if (spec == null)
                foreach (var m in typeof(WingSpec).GetMethods(flags))
                {
                    if (m.ReturnType == typeof(WingSpec) && m.GetParameters().Length == 0)
                    {
                        spec = (WingSpec)m.Invoke(null, null);
                        break;
                    }
                }
            return new Paraglider(spec ?? new WingSpec(), null, null);
        }
    }
}
