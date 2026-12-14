using System;
using System.Numerics;

// Détection pure des figures de voltige (chantier 9) et lecteurs pour le HUD / les leçons : facteur de charge G lissé, énergie.
//
// Tout est MESURÉ sur la simulation (attitude, vitesses angulaires, charge), jamais déduit de l'état du régime : la détection voit
// aussi bien un wing over fait par le modèle seul qu'un looping porté par AcroRegime. Déterministe (aucun hasard), fed à chaque
// pas par Paraglider (pg.AcroDetect) ; une leçon lit simplement les rapports.
//   Wing over   : deux pics d'inclinaison de charge de signes opposés ≥ 45°, sans décrochage.
//   Looping     : épisode de culbute (vitesse angulaire hors du lacet ≥ 0,9 rad/s, voile passée à l'envers) de ≥ 270°, presque en tangage pur.
//   SAT         : même épisode avec roulis (≥ 25 % de la rotation), une seule fois à l'envers.
//   Infinity    : épisode avec roulis où la voile passe deux fois à l'envers ou plus (deux cycles).
//   Spirale     : inclinaison de charge ≥ 55° et chute ≥ 8 m/s tenues 1,5 s ; tours comptés au cap de la voile.
//   Hélicoptère : lacet ≥ 1,2 rad/s, voile à plat (normale à moins de 60° de la verticale) et décrochée ; tours comptés.
//   Sortie propre : voile non décrochée, ouverte (< 20 % fermée), debout, inclinaison < 35°, vitesse ≥ 8 m/s, 1 s de suite.
namespace ChMickair.Sim
{
    /// <summary>Énergie du couple voile + pilote, pour les briefs et le HUD (« il te manque de la vitesse pour boucler »).</summary>
    public struct EnergyReading
    {
        public float AirspeedMs;
        public float HeightAglM;
        public float MassKg;
        /// <summary>½·m·v² (J), vitesse air du pilote.</summary>
        public float KineticJ;
        /// <summary>m·g·h (J) au-dessus du sol.</summary>
        public float PotentialJ;
        public float TotalJ => KineticJ + PotentialJ;
        /// <summary>v²/2g (m) : la hauteur que la vitesse sait gagner en zoom (sans traînée).</summary>
        public float KineticHeightM;
        /// <summary>h + v²/2g (m) : hauteur d'énergie, ce qui reste à dépenser pour la figure.</summary>
        public float EnergyHeightM => HeightAglM + KineticHeightM;
        /// <summary>Vitesse (m/s) qui manque pour tirer un looping (0 : assez ; AcroRegime.LoopMinAirspeedMs).</summary>
        public float LoopSpeedShortfallMs => MathF.Max(0f, AcroRegime.LoopMinAirspeedMs - AirspeedMs);
    }

    public static class FlightEnergy
    {
        public static EnergyReading Read(Paraglider pg)
        {
            float v = pg.PilotAirspeed;
            float m = pg.Pilot.Mass + pg.Canopy.GravityMass;
            float h = pg.HeightAboveGround();
            return new EnergyReading
            {
                AirspeedMs = pg.Airspeed, HeightAglM = h, MassKg = m,
                KineticJ = 0.5f * m * v * v, PotentialJ = m * Paraglider.G * h,
                KineticHeightM = v * v / (2f * Paraglider.G),
            };
        }
    }

    /// <summary>Rapport d'une figure : entrée, tenue, sortie.</summary>
    public sealed class AcroFigureReport
    {
        /// <summary>La figure est en cours (entrée constatée, pas encore terminée).</summary>
        public bool Active;
        /// <summary>L'entrée est constatée.</summary>
        public bool Entered;
        /// <summary>La figure est tenue jusqu'à son critère (rotation, pics).</summary>
        public bool Completed;
        /// <summary>Sortie en vol normal constatée après la figure.</summary>
        public bool CleanExit;
        /// <summary>Rotation de la figure (°) : tangage cumulé, cycles de culbute, tours de cap...</summary>
        public float RotationDeg;
        /// <summary>Pic de G de la figure, sortie comprise (la ressource à la sortie compte : looping, SAT).</summary>
        public float PeakG;
        /// <summary>Pic de G PENDANT la figure seule (rotation en cours), sans la ressource de sortie ; moyenne sur la rotation.</summary>
        public float PeakGDuring, MeanGDuring;
        internal float SumG, SumS;
        public float PeakSinkMs;
        /// <summary>Hauteur perdue (m) depuis l'entrée jusqu'au point bas (sortie comprise).</summary>
        public float HeightLostM;
        public float DurationS;
        /// <summary>Sens : +1 droite / tangage arrière, −1 l'inverse.</summary>
        public int Direction;
        /// <summary>Wing over : pic d'inclinaison (°) ; autres figures : inutilisé.</summary>
        public float PeakBankDeg;
        /// <summary>Nombre de pics (wing over) ou de cycles entiers (SAT / infinity).</summary>
        public int Count;
        /// <summary>Voile décrochée vue pendant la figure.</summary>
        public bool StalledSeen;
        internal float StartHeight, MinHeight;

        internal void Begin(float height, int dir)
        {
            Active = true; Entered = true; Completed = false; CleanExit = false; RotationDeg = 0f; PeakG = 0f; PeakSinkMs = 0f; PeakGDuring = 0f; MeanGDuring = 0f; SumG = 0f; SumS = 0f;
            HeightLostM = 0f; DurationS = 0f; Direction = dir; PeakBankDeg = 0f; Count = 0; StalledSeen = false;
            StartHeight = height; MinHeight = height;
        }
        internal void Reset() { Begin(0f, 0); Active = false; Entered = false; }
    }

    public sealed class AcroDetect
    {
        // --- Seuils ---
        public const float WingOverMinBankDeg = 45f;
        public const float TumbleRateRadS = 0.9f;
        public const float TumbleEndRateRadS = 0.5f;
        public const float LoopMinDeg = 270f;
        public const float RollShareSat = 0.25f;
        public const float SpiralMinBankDeg = 55f, SpiralMinSinkMs = 8f, SpiralHoldS = 1.5f, SpiralTurnDeg = 360f;
        public const float HeliMinRateRadS = 1.2f, HeliTurnDeg = 360f;
        public const float CleanBankDeg = 35f, CleanMinAirspeedMs = 8f, CleanHoldS = 1.0f, CleanClosedMax = 0.2f;
        const float WindowAfterS = 15f;     // suivi de la sortie (G de ressource, point bas)

        public readonly AcroFigureReport WingOver = new AcroFigureReport();
        public readonly AcroFigureReport Loop = new AcroFigureReport();
        public readonly AcroFigureReport Spiral = new AcroFigureReport();
        public readonly AcroFigureReport Sat = new AcroFigureReport();
        public readonly AcroFigureReport Helicopter = new AcroFigureReport();
        public readonly AcroFigureReport Infinity = new AcroFigureReport();

        /// <summary>Facteur de charge lissé (0,15 s) et son pic depuis le dernier ResetPeaks().</summary>
        public float GSmooth { get; private set; } = 1f;
        public float GPeak { get; private set; } = 1f;
        public void ResetPeaks() { GPeak = GSmooth; }

        // --- Wing over ---
        float _woBank; int _woSign; float _woSince; int _woPeaks;
        // --- Culbute (looping / SAT / infinity) ---
        float _tumbleG, _tumbleSink, _tumbleGSum, _tumbleGDuring; int _tumbleDir; bool _tumbleInv, _tumbleUpsideDown; int _tumbleInvCount;
        bool _tumble; float _tumbleS, _tumbleRot, _tumbleRoll, _tumbleCalmS, _tumbleStartH, _tumbleSinceEnd;
        AcroFigureReport _tumbleReport, _lastTumble;
        // --- Spirale ---
        float _spHoldS; bool _spActive; float _spPrevHeading; float _spLowS;
        // --- Hélicoptère ---
        bool _heliActive; float _heliLowS;
        // --- Sortie ---
        float _cleanS;

        public void Reset()
        {
            WingOver.Reset(); Loop.Reset(); Spiral.Reset(); Sat.Reset(); Helicopter.Reset(); Infinity.Reset();
            GSmooth = 1f; GPeak = 1f; _woBank = 0f; _woSign = 0; _woSince = 0f; _woPeaks = 0;
            _tumble = false; _tumbleReport = null; _lastTumble = null; _spHoldS = 0f; _spActive = false; _heliActive = false; _cleanS = 0f; _tumbleSinceEnd = 99f;
        }

        public static bool CleanFlight(Paraglider pg)
            => !pg.Stalled && pg.CollapsedFraction < CleanClosedMax && pg.Canopy.AxisY.Y > 0.5f
               && MathF.Abs(pg.LoadLeanDeg) < CleanBankDeg && pg.Airspeed >= CleanMinAirspeedMs;

        public void Update(Paraglider pg, float dt)
        {
            if (pg.CurrentState != Paraglider.State.Flying) { if (_tumble || _spActive || _heliActive) Reset(); return; }
            float k = MathF.Min(1f, dt / 0.15f);
            GSmooth += (pg.GLoad - GSmooth) * k;
            if (GSmooth > GPeak) GPeak = GSmooth;
            float h = pg.HeightAboveGround();
            float sink = -pg.Vario;
            bool clean = CleanFlight(pg);
            _cleanS = clean ? _cleanS + dt : 0f;
            bool cleanHeld = _cleanS >= CleanHoldS;

            var c = pg.Canopy;
            var w = c.AngularVelocity;
            var up = Vector3.UnitY;
            var wPerp = w - up * Vector3.Dot(w, up);
            float wPerpLen = wPerp.Length();

            UpdateWingOver(pg, dt, h, cleanHeld);
            UpdateTumble(pg, dt, h, wPerp, wPerpLen, cleanHeld);
            // Sortie propre d'une culbute terminée (la dernière figure détectée prend la sortie tenue 1 s après la fin de l'épisode).
            if (!_tumble && cleanHeld)
            {
                if (Loop.Completed && !Loop.CleanExit && _lastTumble == Loop) Loop.CleanExit = true;
                if (Sat.Completed && !Sat.CleanExit && _lastTumble == Sat) Sat.CleanExit = true;
                if (Infinity.Completed && !Infinity.CleanExit && _lastTumble == Infinity) Infinity.CleanExit = true;
            }
            UpdateSpiral(pg, dt, h, sink, cleanHeld);
            UpdateHelicopter(pg, dt, h, sink, cleanHeld);
            // Hauteur perdue et pics des figures actives (ou en suivi de sortie).
            Track(WingOver, dt, h, sink, pg.Stalled);
            Track(Loop, dt, h, sink, pg.Stalled);
            Track(Spiral, dt, h, sink, pg.Stalled);
            Track(Sat, dt, h, sink, pg.Stalled);
            Track(Helicopter, dt, h, sink, pg.Stalled);
            Track(Infinity, dt, h, sink, pg.Stalled);
        }

        void During(AcroFigureReport r, float dt)
        {
            if (GSmooth > r.PeakGDuring) r.PeakGDuring = GSmooth;
            r.SumG += GSmooth * dt; r.SumS += dt; r.MeanGDuring = r.SumG / MathF.Max(r.SumS, 1e-3f);
        }

        void Track(AcroFigureReport r, float dt, float h, float sink, bool stalled)
        {
            if (!r.Entered || (r.CleanExit && !r.Active)) return;
            r.DurationS += dt;
            if (GSmooth > r.PeakG) r.PeakG = GSmooth;
            if (sink > r.PeakSinkMs) r.PeakSinkMs = sink;
            if (h < r.MinHeight) { r.MinHeight = h; r.HeightLostM = r.StartHeight - h; }
            if (stalled) r.StalledSeen = true;
        }

        void UpdateWingOver(Paraglider pg, float dt, float h, bool cleanHeld)
        {
            float lean = pg.LoadLeanDeg;
            int sign = lean > 0f ? 1 : -1;
            _woSince += dt;
            // Voile à l'endroit et inclinaison crédible : une culbute (looping, SAT) passe par ±180° et n'est pas un wing over.
            bool upright = pg.Canopy.AxisY.Y > 0.2f && MathF.Abs(lean) <= 120f;
            if (upright && MathF.Abs(lean) >= WingOverMinBankDeg)
            {
                if (sign == _woSign) _woBank = MathF.Max(_woBank, MathF.Abs(lean));
                else
                {
                    // changement de côté : le pic précédent compte
                    if (_woSign != 0 && _woBank >= WingOverMinBankDeg) _woPeaks++;
                    _woSign = sign; _woBank = MathF.Abs(lean);
                }
                _woSince = 0f;
                if (!WingOver.Entered || (!WingOver.Active && !WingOver.Completed)) WingOver.Begin(h, sign);
                WingOver.Active = true;
                WingOver.PeakBankDeg = MathF.Max(WingOver.PeakBankDeg, MathF.Abs(lean));
                During(WingOver, dt);
                if (_woPeaks >= 1) { WingOver.Count = _woPeaks + 1; WingOver.Completed = true; }
            }
            else if (_woSince > 6f && WingOver.Active)
            {
                WingOver.Active = false;
            }
            if (WingOver.Completed && !WingOver.CleanExit && cleanHeld && _woSince > 1f) { WingOver.CleanExit = true; WingOver.Active = false; _woPeaks = 0; _woSign = 0; _woBank = 0f; }
            if (!WingOver.Active && !WingOver.Completed && _woSince > 6f) { _woPeaks = 0; _woSign = 0; _woBank = 0f; }
        }

        /// <summary>Culbute en cours (vitesse angulaire hors du lacet ≥ 0,9 rad/s) : pour le HUD pendant la figure.</summary>
        public bool TumbleActive => _tumble;
        /// <summary>Rotation cumulée (°) de la culbute en cours, et part du roulis (0 = tangage pur, looping).</summary>
        public float TumbleRotationDeg => _tumble ? _tumbleRot : 0f;
        public float TumbleRollShare => _tumble ? _tumbleRoll / MathF.Max(_tumbleRot, 1f) : 0f;
        float _gHold = 1f;

        void UpdateTumble(Paraglider pg, float dt, float h, Vector3 wPerp, float wPerpLen, bool cleanHeld)
        {
            var c = pg.Canopy;
            _gHold = MathF.Max(GSmooth, _gHold - dt * 0.4f);
            if (!_tumble)
            {
                _tumbleSinceEnd += dt;
                if (wPerpLen >= TumbleRateRadS)
                {
                    _tumble = true; _tumbleS = 0f; _tumbleRot = 0f; _tumbleRoll = 0f; _tumbleCalmS = 0f; _tumbleStartH = h; _tumbleG = _gHold;
                    _tumbleDir = Direction(pg); _tumbleSink = 0f; _tumbleGSum = 0f; _tumbleGDuring = 0f; _tumbleInv = false; _tumbleInvCount = 0; _tumbleUpsideDown = false;
                }
            }
            if (_tumble)
            {
                _tumbleS += dt;
                float step = wPerpLen * dt * SimMath.Rad2Deg;
                _tumbleRot += step;
                float rollPart = MathF.Abs(Vector3.Dot(wPerp, c.AxisZ)), pitchPart = MathF.Abs(Vector3.Dot(wPerp, c.AxisX));
                _tumbleRoll += step * rollPart / MathF.Max(rollPart + pitchPart, 1e-4f);
                _tumbleCalmS = wPerpLen < TumbleEndRateRadS ? _tumbleCalmS + dt : 0f;
                _tumbleG = MathF.Max(_tumbleG, GSmooth);
                _tumbleSink = MathF.Max(_tumbleSink, -pg.Vario);
                _tumbleGSum += GSmooth * dt;
                if (GSmooth > _tumbleGDuring) _tumbleGDuring = GSmooth;
                if (c.AxisY.Y < -0.3f) { if (!_tumbleUpsideDown) _tumbleInvCount++; _tumbleUpsideDown = true; _tumbleInv = true; }   // passée à l'envers : une vraie culbute, pas un wing over
                else if (c.AxisY.Y > 0.3f) _tumbleUpsideDown = false;
                if (_tumbleCalmS >= 0.6f)
                {
                    // Fin de l'épisode : le classement se fait ici, sur la rotation totale et la part du roulis.
                    _tumble = false; _tumbleSinceEnd = 0f;
                    var r = _tumbleInv ? Classify(_tumbleRot, _tumbleRoll / MathF.Max(_tumbleRot, 1f), _tumbleInvCount) : null;
                    if (r != null)
                    {
                        r.Begin(_tumbleStartH, _tumbleDir);
                        r.RotationDeg = _tumbleRot;
                        r.Count = (int)(_tumbleRot / 360f);
                        r.PeakG = _tumbleG; r.PeakSinkMs = _tumbleSink; r.PeakGDuring = _tumbleGDuring; r.MeanGDuring = _tumbleGSum / MathF.Max(_tumbleS, 0.1f);
                        r.DurationS = _tumbleS;
                        r.MinHeight = MathF.Min(h, _tumbleStartH);
                        r.HeightLostM = _tumbleStartH - r.MinHeight;
                        r.Completed = _tumbleRot >= LoopMinDeg;
                        _tumbleReport = r; _lastTumble = r;
                    }
                    else _tumbleReport = null;
                }
            }
            // Suivi de la sortie après la culbute.
            if (!_tumble && _tumbleReport != null)
            {
                if (cleanHeld && !_tumbleReport.CleanExit) { _tumbleReport.CleanExit = true; _tumbleReport.Active = false; _tumbleReport = null; }
                else if (_tumbleSinceEnd > WindowAfterS) { _tumbleReport.Active = false; _tumbleReport = null; }
            }
        }

        AcroFigureReport Classify(float rot, float rollShare, int inversions)
        {
            if (rot < 90f) return null;
            if (rollShare < RollShareSat) return Loop;
            return inversions >= 2 ? Infinity : Sat;
        }

        static int Direction(Paraglider pg) => Vector3.Dot(pg.Canopy.AngularVelocity, pg.Canopy.AxisZ) >= 0f ? 1 : -1;

        void UpdateSpiral(Paraglider pg, float dt, float h, float sink, bool cleanHeld)
        {
            bool eng = MathF.Abs(pg.LoadLeanDeg) >= SpiralMinBankDeg && sink >= SpiralMinSinkMs && !_tumble;
            float heading = pg.CanopyHeadingDeg;
            if (!_spActive)
            {
                _spHoldS = eng ? _spHoldS + dt : 0f;
                if (_spHoldS >= SpiralHoldS)
                {
                    _spActive = true; _spLowS = 0f; _spPrevHeading = heading;
                    Spiral.Begin(h, pg.LoadLeanDeg > 0f ? 1 : -1);
                }
            }
            else
            {
                float d = heading - _spPrevHeading;
                if (d > 180f) d -= 360f; else if (d < -180f) d += 360f;
                Spiral.RotationDeg += MathF.Abs(d);
                _spPrevHeading = heading;
                Spiral.PeakBankDeg = MathF.Max(Spiral.PeakBankDeg, MathF.Abs(pg.LoadLeanDeg));
                During(Spiral, dt);
                if (Spiral.RotationDeg >= SpiralTurnDeg) Spiral.Completed = true;
                _spLowS = MathF.Abs(pg.LoadLeanDeg) < 40f || sink < 4f ? _spLowS + dt : 0f;
                if (_spLowS >= 1f) { _spActive = false; Spiral.Active = false; _spHoldS = 0f; }
            }
            Spiral.Active = _spActive;
            if (!_spActive && Spiral.Entered && !Spiral.CleanExit && cleanHeld) Spiral.CleanExit = true;
        }

        void UpdateHelicopter(Paraglider pg, float dt, float h, float sink, bool cleanHeld)
        {
            var c = pg.Canopy;
            float yaw = Vector3.Dot(c.AngularVelocity, Vector3.UnitY);
            bool flat = c.AxisY.Y >= 0.5f;
            bool eng = MathF.Abs(yaw) >= HeliMinRateRadS && flat && pg.Stalled;
            if (!_heliActive)
            {
                if (eng)
                {
                    _heliActive = true; _heliLowS = 0f;
                    Helicopter.Begin(h, yaw < 0f ? 1 : -1);
                }
            }
            else
            {
                Helicopter.RotationDeg += MathF.Abs(yaw) * dt * SimMath.Rad2Deg;
                During(Helicopter, dt);
                if (Helicopter.RotationDeg >= HeliTurnDeg) Helicopter.Completed = true;
                _heliLowS = eng ? 0f : _heliLowS + dt;
                if (_heliLowS >= 1f) { _heliActive = false; }
            }
            Helicopter.Active = _heliActive;
            if (!_heliActive && Helicopter.Entered && !Helicopter.CleanExit && cleanHeld) Helicopter.CleanExit = true;
        }
    }
}
