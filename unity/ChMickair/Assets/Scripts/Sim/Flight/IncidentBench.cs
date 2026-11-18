using System;
using System.Collections.Generic;
using System.Numerics;

// Scénarios d'essais en vol (EN 926-2, essais DHV) en air calme, 1 000 m ISA,
// PTV 85 kg. Chaque scénario renvoie les grandeurs mesurées par les critères
// du § 12 du dossier docs/recherche/physique-reference.md.
//
// Conventions de mesure :
//   - « abattée » EN (I1, I2, I6, I8, D3) = angle maximal de l'axe pilote → voile
//     DEVANT la verticale, compté à partir de sa valeur de vol droit au trim ;
//   - « bascule arrière » = même angle, voile DERRIÈRE ;
//   - « abattée » DHV (I4) = assiette piquée maximale de la voile (corde sous l'horizon) ;
//   - « fermeture » = Paraglider.CollapsedFraction (part d'envergure fermée).
namespace ChMickair.Sim
{
    public static class IncidentBench
    {
        const float Dt = FlightBench.Dt;

        static Paraglider Trimmed(WingSpec spec, float settleS = 10f, Atmosphere atm = null)
        {
            var pg = FlightBench.Make(spec, atmosphere: atm);
            Run(pg, settleS);
            return pg;
        }

        static void Run(Paraglider pg, float seconds, Action<Paraglider, float> each = null)
        {
            int n = (int)MathF.Round(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                each?.Invoke(pg, i * Dt);
                pg.Step(Dt);
            }
        }

        /// <summary>Retour en vol normal : écoulement recollé, voile gonflée, vitesse air de vol.</summary>
        public static bool Flying(Paraglider p) => !p.Stalled && p.Airspeed > 7.5f && p.CollapsedFraction < 0.1f;

        /// <summary>Angle de l'axe des suspentes au trim (référence des abattées EN).</summary>
        public static float TrimLinePitch(WingSpec spec)
        {
            var pg = Trimmed(spec, 30f);
            float s = 0f;
            Run(pg, 5f, (p, t) => s += p.LinePitchDeg);
            return s / (5f / Dt);
        }

        // ---------------------------------------------------------------------
        public struct StallResult
        {
            public bool Stalled, Recovered;
            public float RecoveryS, EntryBackDeg, SurgeDeg, MaxCollapseAfter, StalledSink, MaxG;
            public override string ToString() => $"décroché {Stalled} (chute {StalledSink:F1} m/s), bascule arrière {EntryBackDeg:F0}°, abattée {SurgeDeg:F0}°, fermeture après {MaxCollapseAfter:P0}, sortie {RecoveryS:F2} s, G max {MaxG:F2}";
        }

        /// <summary>Décrochage complet (EN 4.1.13) : freins enfoncés à `brakeCm` en 3 s, tenus
        /// `holdS`, puis relâchés symétriquement en `releaseS`.</summary>
        public static StallResult FullStall(WingSpec spec, float brakeCm = 80f, float holdS = 8f, float releaseS = 2f)
        {
            float trim = TrimLinePitch(spec);
            var pg = Trimmed(spec);
            var r = new StallResult { RecoveryS = -1f };
            float frac = brakeCm / spec.BrakeHandTravelCm;
            float tRel = 3f + holdS, tEnd = tRel + releaseS;
            bool reinflated = false;
            double sinkSum = 0; int sinkN = 0;
            Run(pg, tEnd + 20f, (p, t) =>
            {
                float b = t < 3f ? frac * t / 3f : t < tRel ? frac : t < tEnd ? frac * (tEnd - t) / releaseS : 0f;
                p.CmdBrakeLeft = b; p.CmdBrakeRight = b;
                float lp = p.LinePitchDeg - trim;
                if (t < tRel)
                {
                    r.EntryBackDeg = MathF.Max(r.EntryBackDeg, -lp);
                    if (t > tRel - 3f) { sinkSum += -p.Vario; sinkN++; }
                }
                else
                {
                    r.SurgeDeg = MathF.Max(r.SurgeDeg, lp);
                    r.MaxG = MathF.Max(r.MaxG, p.GLoad);
                    if (!reinflated && p.CollapsedFraction < 0.1f && t > tEnd) reinflated = true;
                    if (reinflated) r.MaxCollapseAfter = MathF.Max(r.MaxCollapseAfter, p.CollapsedFraction);
                    if (t > tEnd && r.RecoveryS < 0f && Flying(p)) r.RecoveryS = t - tEnd;
                }
            });
            r.StalledSink = sinkN > 0 ? (float)(sinkSum / sinkN) : 0f;
            r.Stalled = r.StalledSink > 5f;
            r.Recovered = r.RecoveryS >= 0f;
            return r;
        }

        // ---------------------------------------------------------------------
        public struct SpiralResult
        {
            public float MaxSink, MaxG, LastTurnS, Bank, ExitDeg, MaxCollapseExit, EntryS;
            public bool Exited;
            public override string ToString() => $"chute max {MaxSink:F1} m/s, {MaxG:F2} G, 360° en {LastTurnS:F2} s, inclinaison {Bank:F0}°, entrée {EntryS:F1} s ; sortie {(Exited ? $"en {ExitDeg:F0}°" : "NON")}, fermeture {MaxCollapseExit:P0}";
        }

        /// <summary>Spirale engagée : frein droit `brakeCm` + sellette `shift` jusqu'à une chute
        /// ≥ `targetSink` (protocole EN : 14 m/s), tenue `holdS`, puis mains hautes et sellette
        /// neutre ; on mesure la rotation jusqu'au retour en vol normal.</summary>
        public static SpiralResult Spiral(WingSpec spec, float brakeCm, float shift = 1f, float targetSink = 14f,
                                          float maxEntryS = 40f, float holdS = 4f, float releaseS = 1f)
        {
            var pg = Trimmed(spec);
            var r = new SpiralResult { EntryS = -1f };
            float frac = brakeCm / spec.BrakeHandTravelCm;
            float t = 0f, hold = 0f;
            float prevH = pg.CanopyHeadingDeg, turnAcc = 0f, turnStart = 0f;
            while (t < maxEntryS + holdS)
            {
                pg.CmdBrakeRight = frac * SimMath.Clamp(t / 2f, 0f, 1f);
                pg.WeightShift = shift * SimMath.Clamp(t / 1f, 0f, 1f);
                pg.Step(Dt);
                t += Dt;
                float d = FlightBench.WrapF(pg.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = pg.CanopyHeadingDeg;
                turnAcc += MathF.Abs(d);
                if (turnAcc >= 360f) { r.LastTurnS = t - turnStart; turnStart = t; turnAcc -= 360f; }
                r.MaxSink = MathF.Max(r.MaxSink, -pg.Vario);
                r.MaxG = MathF.Max(r.MaxG, pg.GLoad);
                r.Bank = MathF.Max(r.Bank, MathF.Abs(pg.BankDeg));
                if (-pg.Vario >= targetSink && r.EntryS < 0f) r.EntryS = t;
                if (r.EntryS >= 0f) { hold += Dt; if (hold >= holdS) break; }
            }
            // Sortie : mains relevées (en releaseS), sellette neutre.
            float b0 = pg.CmdBrakeRight;
            float exitTurn = 0f, te = 0f, calm = 0f;
            while (te < 40f)
            {
                pg.CmdBrakeRight = b0 * SimMath.Clamp(1f - te / releaseS, 0f, 1f);
                pg.WeightShift = 0f;
                pg.Step(Dt);
                te += Dt;
                float d = FlightBench.WrapF(pg.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = pg.CanopyHeadingDeg;
                if (!r.Exited) exitTurn += MathF.Abs(d);
                r.MaxCollapseExit = MathF.Max(r.MaxCollapseExit, pg.CollapsedFraction);
                bool normal = -pg.Vario < 3f && MathF.Abs(pg.TurnRateDeg) < 30f && MathF.Abs(pg.BankDeg) < 25f;
                calm = normal ? calm + Dt : 0f;
                if (!r.Exited && calm > 1f) { r.Exited = true; r.ExitDeg = exitTurn; }
            }
            if (!r.Exited) r.ExitDeg = exitTurn;
            return r;
        }

        // ---------------------------------------------------------------------
        public struct CollapseResult
        {
            public float TurnBeforeReopenDeg, TotalTurnDeg, ReopenS, MaxSink, SurgeDeg, DiveDeg, AltLoss, MaxG, BackDeg;
            public bool StableAfter;
            public float SinkAfter;
            public override string ToString() => $"virage avant réouverture {TurnBeforeReopenDeg:F0}°, total {TotalTurnDeg:F0}°, réouverture {ReopenS:F2} s, chute max {MaxSink:F1} m/s, abattée EN {SurgeDeg:F0}°, piqué {DiveDeg:F0}°, bascule arr. {BackDeg:F0}°, perte {AltLoss:F0} m, G max {MaxG:F2}, chute après {SinkAfter:F2}";
        }

        /// <summary>Fermeture asymétrique provoquée (côté gauche) d'une part `amount` de
        /// l'envergure totale, au trim ou accéléré (accélérateur relâché à la fermeture).</summary>
        public static CollapseResult Collapse(WingSpec spec, float amount = 0.5f, bool accelerated = false)
        {
            float trim = TrimLinePitch(spec);
            var pg = FlightBench.Make(spec);
            Run(pg, 15f, (p, t) => p.CmdSpeedbar = accelerated ? 1f : 0f);
            double alt0 = pg.Altitude();
            float h0 = pg.CanopyHeadingDeg;
            pg.ProvokeCollapse(-1, amount);
            pg.CmdSpeedbar = 0f;
            var r = new CollapseResult { ReopenS = -1f };
            float signedTurn = 0f, prevH = h0;
            double altRecovered = double.NaN;
            float calm = 0f;
            Run(pg, 20f, (p, t) =>
            {
                float d = FlightBench.WrapF(p.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = p.CanopyHeadingDeg;
                signedTurn += d;
                r.TotalTurnDeg = MathF.Max(r.TotalTurnDeg, MathF.Abs(signedTurn));
                if (r.ReopenS < 0f && t > 0.05f)
                {
                    r.TurnBeforeReopenDeg = MathF.Max(r.TurnBeforeReopenDeg, MathF.Abs(signedTurn));
                    if (p.CollapsedFraction < 0.03f) r.ReopenS = t;
                }
                r.MaxSink = MathF.Max(r.MaxSink, -p.Vario);
                r.SurgeDeg = MathF.Max(r.SurgeDeg, p.LinePitchDeg - trim);
                r.BackDeg = MathF.Max(r.BackDeg, trim - p.LinePitchDeg);
                r.DiveDeg = MathF.Max(r.DiveDeg, -p.PitchDeg);
                r.MaxG = MathF.Max(r.MaxG, p.GLoad);
                bool normal = -p.Vario < 2f && MathF.Abs(p.TurnRateDeg) < 20f && p.CollapsedFraction < 0.03f;
                calm = normal ? calm + Dt : 0f;
                if (calm > 1f && double.IsNaN(altRecovered)) altRecovered = p.Altitude();
            });
            if (double.IsNaN(altRecovered)) altRecovered = pg.Altitude();
            r.AltLoss = (float)(alt0 - altRecovered) - 1.1f * 2f;   // moins la chute normale pendant ~2 s
            float sinks = 0f;
            Run(pg, 5f, (p, t) => sinks += -p.Vario);
            r.SinkAfter = sinks / (5f / Dt);
            r.StableAfter = r.SinkAfter < 2f;
            return r;
        }

        /// <summary>Fermeture frontale provoquée (part de corde `amount`) au trim.</summary>
        public static CollapseResult Frontal(WingSpec spec, float amount = 0.5f)
        {
            float trim = TrimLinePitch(spec);
            var pg = Trimmed(spec, 15f);
            float h0 = pg.CanopyHeadingDeg;
            pg.ProvokeFrontalCollapse(amount);
            var r = new CollapseResult { ReopenS = -1f };
            float signedTurn = 0f, prevH = h0;
            bool reopened = false;
            Run(pg, 15f, (p, t) =>
            {
                float d = FlightBench.WrapF(p.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = p.CanopyHeadingDeg;
                signedTurn += d;
                r.TotalTurnDeg = MathF.Max(r.TotalTurnDeg, MathF.Abs(signedTurn));
                if (!reopened && t > 0.05f && p.CollapsedFraction < 0.03f) { reopened = true; r.ReopenS = t; }
                if (!reopened) r.BackDeg = MathF.Max(r.BackDeg, trim - p.LinePitchDeg);
                else r.SurgeDeg = MathF.Max(r.SurgeDeg, p.LinePitchDeg - trim);
                r.MaxSink = MathF.Max(r.MaxSink, -p.Vario);
                r.MaxG = MathF.Max(r.MaxG, p.GLoad);
            });
            r.TurnBeforeReopenDeg = r.TotalTurnDeg;
            float sinks = 0f;
            Run(pg, 5f, (p, t) => sinks += -p.Vario);
            r.SinkAfter = sinks / (5f / Dt);
            r.StableAfter = r.SinkAfter < 2f;
            return r;
        }

        // ---------------------------------------------------------------------
        public struct HeldCollapseResult
        {
            public float CounterBrakeCm, StallBrakeCm, DriftDegPer10s, Turn180S;
            public bool Straight;
            public override string ToString() => $"contre au frein droit {CounterBrakeCm:F0} cm (décrochage {StallBrakeCm:F0} cm, marge {1f - CounterBrakeCm / StallBrakeCm:P0}), dérive {DriftDegPer10s:F0}°/10 s, 180° côté ouvert en {Turn180S:F1} s";
        }

        /// <summary>Fermeture 50 % tenue à gauche (EN 4.1.15) : le pilote contre au frein droit
        /// (recherche du freinage qui tient le cap), puis vire de 180° côté ouvert.</summary>
        public static HeldCollapseResult HeldCollapse(WingSpec spec, float stallBrakeCm)
        {
            float Drift(float cm, out Paraglider pgOut)
            {
                var pg = Trimmed(spec);
                pg.ProvokeCollapse(-1, 0.5f, hold: true);
                Run(pg, 4f, (p, t) => { p.SetBrakesCm(0f, cm * SimMath.Clamp(t / 1f, 0f, 1f)); p.WeightShift = 0.5f * SimMath.Clamp(t, 0f, 1f); });
                float h0 = pg.CanopyHeadingDeg, prev = h0, acc = 0f;
                Run(pg, 10f, (p, t) => { p.SetBrakesCm(0f, cm); float d = FlightBench.WrapF(p.CanopyHeadingDeg - prev, -180f, 180f); prev = p.CanopyHeadingDeg; acc += d; });
                pgOut = pg;
                return acc;   // < 0 : vire à gauche (côté fermé)
            }
            float lo = 0f, hi = stallBrakeCm * 0.9f;
            Paraglider best = null;
            float bestDrift = 0f, bestCm = 0f;
            for (int it = 0; it < 7; it++)
            {
                float mid = 0.5f * (lo + hi);
                float d = Drift(mid, out var pgm);
                if (best == null || MathF.Abs(d) < MathF.Abs(bestDrift)) { best = pgm; bestDrift = d; bestCm = mid; }
                if (d < 0f) lo = mid; else hi = mid;
            }
            var r = new HeldCollapseResult { CounterBrakeCm = bestCm, StallBrakeCm = stallBrakeCm, DriftDegPer10s = MathF.Abs(bestDrift), Straight = MathF.Abs(bestDrift) < 45f, Turn180S = -1f };
            // Virage de 180° côté ouvert (droite) : frein droit jusqu'à 85 % de la course de décrochage + sellette.
            float turned = 0f, prevH = best.CanopyHeadingDeg, tt = 0f;
            float target = 0.85f * stallBrakeCm;
            while (tt < 30f && turned < 180f)
            {
                best.SetBrakesCm(0f, SimMath.Lerp(bestCm, target, SimMath.Clamp(tt / 1f, 0f, 1f)));
                best.WeightShift = 1f;
                best.Step(Dt);
                tt += Dt;
                float d = FlightBench.WrapF(best.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = best.CanopyHeadingDeg;
                turned += d;
            }
            if (turned >= 180f) r.Turn180S = tt;
            return r;
        }

        // ---------------------------------------------------------------------
        /// <summary>Oreilles (EN 4.1.20, DHV) : vol stabilisé, avec ou sans accélérateur.</summary>
        public static FlightBench.SteadyResult BigEars(WingSpec spec, bool speedbar)
        {
            var pg = FlightBench.Make(spec);
            Run(pg, 30f, (p, t) => { p.BigEars = t > 1f; p.CmdSpeedbar = speedbar && t > 3f ? 1f : 0f; });
            return FlightBench.Measure(pg, 15f);
        }

        public struct ExitResult
        {
            public float SteadySink, SteadyKmh, ExitS, SurgeDeg, TurnDeg, MaxCollapseAfter;
            public bool Exited;
            public override string ToString() => $"chute {SteadySink:F2} m/s, {SteadyKmh:F1} km/h ; sortie {(Exited ? $"{ExitS:F2} s" : "NON")}, abattée {SurgeDeg:F0}°, virage {TurnDeg:F0}°, fermeture après {MaxCollapseAfter:P0}";
        }

        /// <summary>Décrochage aux B (EN 4.1.19) : B tirés `holdS` s, puis relâchés.</summary>
        public static ExitResult BLineStall(WingSpec spec, float holdS = 8f)
        {
            float trim = TrimLinePitch(spec);
            var pg = Trimmed(spec);
            double s = 0, v = 0; int n = 0;
            Run(pg, holdS, (p, t) => { p.BStall = true; if (t > holdS - 3f) { s += -p.Vario; v += p.Airspeed; n++; } });
            var r = new ExitResult { SteadySink = (float)(s / n), SteadyKmh = (float)(v / n * 3.6), ExitS = -1f };
            Exit(pg, trim, ref r, p => p.BStall = false);
            return r;
        }

        /// <summary>Parachutale (EN 4.1.11) : élévateurs arrière tirés symétriquement de
        /// `riserCm` jusqu'à la parachutale, tenue `holdS`, puis relâchés.</summary>
        public static ExitResult Parachutal(WingSpec spec, float riserCm = 20f, float holdS = 6f)
        {
            float trim = TrimLinePitch(spec);
            var pg = Trimmed(spec);
            double s = 0, v = 0; int n = 0;
            Run(pg, holdS, (p, t) => { p.SetRearRisersCm(riserCm, riserCm); if (t > holdS - 2f) { s += -p.Vario; v += p.Airspeed; n++; } });
            var r = new ExitResult { SteadySink = (float)(s / n), SteadyKmh = (float)(v / n * 3.6), ExitS = -1f };
            Exit(pg, trim, ref r, p => p.SetRearRisersCm(0f, 0f));
            return r;
        }

        static void Exit(Paraglider pg, float trim, ref ExitResult r, Action<Paraglider> release)
        {
            float prevH = pg.CanopyHeadingDeg, turn = 0f;
            bool reinflated = false;
            var rr = r;
            Run(pg, 15f, (p, t) =>
            {
                release(p);
                float d = FlightBench.WrapF(p.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = p.CanopyHeadingDeg;
                turn += d;
                rr.TurnDeg = MathF.Max(rr.TurnDeg, MathF.Abs(turn));
                rr.SurgeDeg = MathF.Max(rr.SurgeDeg, p.LinePitchDeg - trim);
                if (!reinflated && p.CollapsedFraction < 0.1f) reinflated = true;
                if (reinflated) rr.MaxCollapseAfter = MathF.Max(rr.MaxCollapseAfter, p.CollapsedFraction);
                if (rr.ExitS < 0f && Flying(p)) rr.ExitS = t;
            });
            r = rr;
            r.Exited = r.ExitS >= 0f;
        }

        // ---------------------------------------------------------------------
        public struct SpinResult
        {
            public bool Spun;
            public float MaxYawRate, RotationAfterReleaseDeg;
            public override string ToString() => $"vrille {Spun}, lacet max {MaxYawRate:F0}°/s, rotation après relâché {RotationAfterReleaseDeg:F0}°";
        }

        /// <summary>Vrille : le bout d'aile intérieur RECULE dans la masse d'air (écoulement inversé
        /// au bout) et la voile tourne vite sur elle-même.</summary>
        static bool Spinning(Paraglider pg)
        {
            int inner = pg.TurnRateDeg >= 0f ? Paraglider.Panels - 1 : 0;
            return MathF.Abs(pg.PanelAlpha[inner]) > 1.75f && MathF.Abs(pg.TurnRateDeg) > 60f;
        }

        /// <summary>Tendance à la vrille (EN 4.1.16) : au trim, frein droit tiré à `brakeCm` en 2 s, tenu 20 s.</summary>
        public static SpinResult SpinTendency(WingSpec spec, float brakeCm)
        {
            var pg = Trimmed(spec);
            var r = new SpinResult();
            Run(pg, 22f, (p, t) =>
            {
                p.SetBrakesCm(0f, brakeCm * SimMath.Clamp(t / 2f, 0f, 1f));
                r.MaxYawRate = MathF.Max(r.MaxYawRate, MathF.Abs(p.TurnRateDeg));
                if (t > 2f && Spinning(p)) r.Spun = true;
            });
            return r;
        }

        /// <summary>Vrille provoquée (EN 4.1.18) : vol lent (freins `slowCm`), puis frein droit
        /// à fond et gauche relevé en 0,5 s ; tenue `holdS` ; puis mains hautes. Rotation
        /// mesurée après le relâché jusqu'à l'arrêt de la vrille.</summary>
        public static SpinResult ProvokedSpin(WingSpec spec, float slowCm = 50f, float holdS = 3f)
        {
            var pg = Trimmed(spec);
            Run(pg, 6f, (p, t) => p.SetBrakesCm(slowCm * SimMath.Clamp(t / 2f, 0f, 1f), slowCm * SimMath.Clamp(t / 2f, 0f, 1f)));
            var r = new SpinResult();
            Run(pg, holdS, (p, t) =>
            {
                float k = SimMath.Clamp(t / 0.5f, 0f, 1f);
                p.SetBrakesCm(slowCm * (1f - k), SimMath.Lerp(slowCm, spec.BrakeHandTravelCm, k));
                r.MaxYawRate = MathF.Max(r.MaxYawRate, MathF.Abs(p.TurnRateDeg));
                if (Spinning(p)) r.Spun = true;
            });
            float prevH = pg.CanopyHeadingDeg, rot = 0f;
            bool stopped = false;
            Run(pg, 10f, (p, t) =>
            {
                p.SetBrakesCm(0f, 0f);
                float d = FlightBench.WrapF(p.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = p.CanopyHeadingDeg;
                if (!stopped)
                {
                    rot += MathF.Abs(d);
                    if (!Spinning(p) && MathF.Abs(p.TurnRateDeg) < 60f) stopped = true;
                }
            });
            r.RotationAfterReleaseDeg = rot;
            return r;
        }

        // ---------------------------------------------------------------------
        /// <summary>Pilotage aux élévateurs arrière (EN 4.1.23) : élévateur C droit tiré de
        /// `riserCm` ; durée d'un virage de 180° (−1 si non atteint en 40 s).</summary>
        public static (float seconds, bool stalled) RearRiserTurn(WingSpec spec, float riserCm = 15f)
        {
            var pg = Trimmed(spec);
            float prevH = pg.CanopyHeadingDeg, turned = 0f, t = 0f;
            bool stalled = false;
            while (t < 40f && MathF.Abs(turned) < 180f)
            {
                pg.SetRearRisersCm(0f, riserCm);
                pg.Step(Dt);
                t += Dt;
                float d = FlightBench.WrapF(pg.CanopyHeadingDeg - prevH, -180f, 180f);
                prevH = pg.CanopyHeadingDeg;
                turned += d;
                stalled |= pg.Stalled;
            }
            return (MathF.Abs(turned) >= 180f ? t : -1f, stalled);
        }

        public struct ReleaseResult
        {
            public float SurgeDeg, BackDeg, MaxCollapse, MaxNodeSpeed, MaxLineTensionG;
            public override string ToString() => $"abattée {SurgeDeg:F1}°, cabré {BackDeg:F1}°, fermeture {MaxCollapse:P0}, nœud max {MaxNodeSpeed:F1} m/s, tension max {MaxLineTensionG:F2} G";
        }

        /// <summary>Sortie d'accéléré (EN 4.1.5) : accélérateur à fond, relâché en ~0,3 s
        /// (vitesse limitée du pied). Mesure aussi la robustesse numérique (D6).</summary>
        public static ReleaseResult SpeedbarRelease(WingSpec spec)
        {
            float trim = TrimLinePitch(spec);
            var pg = FlightBench.Make(spec);
            Run(pg, 20f, (p, t) => p.CmdSpeedbar = 1f);
            return Watch(pg, trim, 10f, p => p.CmdSpeedbar = 0f);
        }

        /// <summary>Freins à 50 cm tenus puis relâchés d'un coup (main ~0,3 s) : robustesse (D6).</summary>
        public static ReleaseResult BrakeRelease(WingSpec spec, float cm = 50f)
        {
            float trim = TrimLinePitch(spec);
            var pg = Trimmed(spec);
            Run(pg, 8f, (p, t) => p.SetBrakesCm(cm, cm));
            return Watch(pg, trim, 10f, p => p.SetBrakesCm(0f, 0f));
        }

        static ReleaseResult Watch(Paraglider pg, float trim, float seconds, Action<Paraglider> cmd)
        {
            var r = new ReleaseResult();
            float w = (pg.PilotMass + pg.Spec.CanopyMass) * Paraglider.G;
            Run(pg, seconds, (p, t) =>
            {
                cmd(p);
                r.SurgeDeg = MathF.Max(r.SurgeDeg, p.LinePitchDeg - trim);
                r.BackDeg = MathF.Max(r.BackDeg, trim - p.LinePitchDeg);
                r.MaxCollapse = MathF.Max(r.MaxCollapse, p.CollapsedFraction);
                for (int i = 0; i < Paraglider.Panels; i++)
                {
                    r.MaxNodeSpeed = MathF.Max(r.MaxNodeSpeed, p.Canopy.PointVelocity(p.Canopy.ToWorld(p.LeadingEdge[i])).Length());
                    r.MaxNodeSpeed = MathF.Max(r.MaxNodeSpeed, p.Canopy.PointVelocity(p.Canopy.ToWorld(p.TrailingEdge[i])).Length());
                }
                foreach (var ln in p.Lines) r.MaxLineTensionG = MathF.Max(r.MaxLineTensionG, ln.Tension / w);
                r.MaxLineTensionG = MathF.Max(r.MaxLineTensionG, p.LineTension / w);
            });
            return r;
        }

        // ---------------------------------------------------------------------
        /// <summary>Roulis après une impulsion de frein (EN 4.1.7) : frein droit `cm` pendant
        /// 1 s puis relâché ; renvoie les amplitudes successives des pics d'inclinaison.</summary>
        public static List<float> RollImpulse(WingSpec spec, float cm = 40f)
        {
            var pg = Trimmed(spec, 20f);
            Run(pg, 1.5f, (p, t) => p.SetBrakesCm(0f, t < 1f ? cm : 0f));
            return Peaks(pg, 20f, p => p.BankDeg, out _);
        }

        /// <summary>Balancement longitudinal (phugoïde induite) : freins 40 cm pendant 3 s puis
        /// relâchés ; amplitudes et période de l'axe des suspentes.</summary>
        public static List<float> PitchOscillation(WingSpec spec, out float periodS, float cm = 40f)
        {
            var pg = Trimmed(spec, 20f);
            Run(pg, 3f, (p, t) => p.SetBrakesCm(cm, cm));
            pg.SetBrakesCm(0f, 0f);
            Run(pg, 0.5f);
            return Peaks(pg, 40f, p => p.LinePitchDeg, out periodS);
        }

        /// <summary>Amplitudes des extremums successifs (|x − moyenne finale|) et période moyenne
        /// entre maximums.</summary>
        public static List<float> Peaks(Paraglider pg, float seconds, Func<Paraglider, float> f, out float period)
        {
            int n = (int)(seconds / Dt);
            var xs = new float[n];
            for (int i = 0; i < n; i++) { pg.Step(Dt); xs[i] = f(pg); }
            float mean = 0f;
            int tail = n / 4;
            for (int i = n - tail; i < n; i++) mean += xs[i];
            mean /= tail;
            var amps = new List<float>();
            var maxT = new List<float>();
            for (int i = 2; i < n - 2; i++)
            {
                float x = xs[i] - mean;
                bool isMax = xs[i] > xs[i - 1] && xs[i] >= xs[i + 1] && xs[i] > xs[i - 2] && xs[i] >= xs[i + 2];
                bool isMin = xs[i] < xs[i - 1] && xs[i] <= xs[i + 1] && xs[i] < xs[i - 2] && xs[i] <= xs[i + 2];
                if ((isMax && x > 0.05f) || (isMin && x < -0.05f)) amps.Add(MathF.Abs(x));
                if (isMax && x > 0.05f) maxT.Add(i * Dt);
            }
            period = maxT.Count >= 2 ? (maxT[maxT.Count - 1] - maxT[0]) / (maxT.Count - 1) : -1f;
            if (maxT.Count >= 3) period = (maxT[2] - maxT[0]) / 2f;
            return amps;
        }

        // ---------------------------------------------------------------------
        /// <summary>Atmosphère de banc : rafale verticale en échelon (montée en `rampS`) à t0.</summary>
        public sealed class GustAtmosphere : Atmosphere
        {
            public float T0 = 1e9f, W = 2f, RampS = 0.2f;
            public override Vector3 WindAt(Vector3 worldPos, float timeS)
                => new Vector3(0f, W * SimMath.Clamp((timeS - T0) / RampS, 0f, 1f), 0f);
        }

        /// <summary>Courte période (incidence) : rafale verticale de 2 m/s, série d'incidence au
        /// centre de la voile. Renvoie période (s) et amortissement ζ estimé (décrément logarithmique),
        /// ζ = 1 si la réponse est apériodique.</summary>
        public static (float period, float zeta, float peakDeg) ShortPeriod(WingSpec spec)
        {
            var atm = new GustAtmosphere();
            var pg = FlightBench.Make(spec, atmosphere: atm);
            Run(pg, 20f);
            atm.T0 = (float)pg.TimeS;
            int n = (int)(8f / Dt);
            var a = new float[n];
            for (int i = 0; i < n; i++) { pg.Step(Dt); a[i] = pg.AngleOfAttackDeg; }
            float final = 0f;
            for (int i = n - 120; i < n; i++) final += a[i];
            final /= 120f;
            // Extremums de α − α_final après la rafale.
            var ext = new List<(int i, float v)>();
            for (int i = 2; i < n - 2; i++)
            {
                float x = a[i] - final;
                bool mx = a[i] > a[i - 1] && a[i] >= a[i + 1];
                bool mn = a[i] < a[i - 1] && a[i] <= a[i + 1];
                if ((mx || mn) && MathF.Abs(x) > 0.02f) ext.Add((i, x));
            }
            float peak = ext.Count > 0 ? ext[0].v : 0f;
            if (ext.Count < 3) return (-1f, 1f, peak);
            float period = 2f * (ext[1].i - ext[0].i) * Dt;
            if (ext.Count >= 3) period = (ext[2].i - ext[0].i) * Dt;
            float ratio = MathF.Abs(ext[1].v / ext[0].v);
            float delta = -MathF.Log(MathF.Max(ratio, 1e-4f)) * 2f;   // décrément par période
            float zeta = delta / MathF.Sqrt(4f * MathF.PI * MathF.PI + delta * delta);
            return (period, zeta, peak);
        }
    }
}
