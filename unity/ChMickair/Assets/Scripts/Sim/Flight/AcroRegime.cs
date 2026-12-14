using System;
using System.Numerics;

// Régimes de voltige (chantier 9, partie physique) : looping, SAT, hélicoptère, infinity tumbling.
//
// POURQUOI UN RÉGIME. Le modèle multi-panneaux est un pendule stable : voile et pilote reliés par des suspentes qui tiennent la
// voile au-dessus du pilote. Aux freins pleins à 18 m/s la voile monte à 80° de tangage, décroche et retombe en vol de queue
// (banc : docs/recherche/physique-reference.md § 15.27) : ni looping, ni SAT, ni hélicoptère n'en sortent naturellement. Sur les voiles de voltige
// (WingSpec.AcroSet), un régime ajoute alors ce que le pilote fait réellement dans ces figures : il fait ORBITER la voile autour de
// lui (la voile tourne autour du pilote, suspentes tendues) et la fait tourner sur elle-même.
//
// CE QUI EST PHYSIQUE. Aucune position ni orientation n'est imposée : le régime n'ajoute que des FORCES et des COUPLES, intégrés
// par le même moteur (XPBD) que le reste.
//  - Orbite : force sur la voile F = m_voile · k · (v_cible − v_relative) (composante tangentielle seulement : les suspentes ne
//    sont pas sollicitées), réaction opposée sur le pilote. Force INTERNE : la quantité de mouvement du couple voile + pilote est
//    conservée, la trajectoire du centre de masse reste balistique + aérodynamique (zoom, perte de vitesse par la traînée).
//  - Couple de rotation de la voile : τ = I · k · (Ω_cible − ω) dans le repère de la voile.
//  - Les forces aérodynamiques des panneaux restent appliquées : la voile décroche, se ferme et se rouvre selon le modèle.
// CE QUI EST CONVENTIONNEL. La vitesse de rotation de référence de chaque figure (rad/s) et les conditions d'entrée (vitesse,
// freins, inclinaison) : valeurs de la spec (docs/fr/figures-acro-lecons.md § 2), mesurées au banc (AcroFiguresTests).
//
// NON-RÉGRESSION. Le régime n'existe que pour une fiche dont WingSpec.Acro est non nul (les trois voiles de voltige) ; il ne
// s'active qu'à l'entrée d'une figure ; au repos il n'ajoute AUCUNE force : le vol normal est identique au bit près.
namespace ChMickair.Sim
{
    /// <summary>Figures permises par une fiche de voile (WingSpec.AcroSet).</summary>
    [Flags]
    public enum AcroFigures
    {
        None = 0, Loop = 1, Sat = 2, Helicopter = 4, Infinity = 8, Spiral = 16,
        All = Loop | Sat | Helicopter | Infinity | Spiral,
    }

    /// <summary>Régime de rotation en cours.</summary>
    public enum AcroMode { None, Loop, Sat, Helicopter, Infinity, Spiral }

    public sealed class AcroRegime
    {
        // --- Conditions d'entrée (touches du jeu : S = deux freins, Maj = course complète, Q/D = freins, sellette Q/E, Z = accélérateur) ---
        /// <summary>Looping : vitesse air minimale (m/s) au moment de tirer. En dessous : pas d'énergie, la voile décroche (vol naturel).</summary>
        public const float LoopMinAirspeedMs = 14.5f;
        /// <summary>Looping : frein moyen minimal (0..1) pour tirer.</summary>
        public const float LoopPullBrake = 0.5f;
        /// <summary>Looping : rotation de tangage (°) à partir de laquelle la voile « passe » (le tangage de la remontée est naturel).</summary>
        public const float LoopEngageDeg = 30f;
        /// <summary>Looping : le régime pousse la rotation jusqu'à cet angle, puis la rend à l'aérodynamique sur 40°.</summary>
        public const float LoopRotateDeg = 250f;
        public const float LoopRateRadS = 2.5f;
        /// <summary>Looping : la main doit avoir relâché les freins quand la voile a tourné de cet angle (°).</summary>
        public const float LoopReleaseDeg = 130f;
        /// <summary>Frein moyen (0..1) au-delà duquel rester aux freins en face dorsale fait avorter la figure.</summary>
        public const float DorsalBrakeAbort = 0.6f;

        /// <summary>SAT : inclinaison de charge minimale (°) au sommet du wing over, vitesse air (m/s) à ce moment, puis freins pleins.</summary>
        public const float SatMinBankDeg = 40f;
        public const float SatMinAirspeedMs = 10f;
        public const float SatBrake = 0.8f;
        /// <summary>SAT : durée (s) pendant laquelle le sommet de l'inclinaison reste pris en compte.</summary>
        public const float SatBankMemoryS = 1.5f;
        public const float SatRateRadS = 3.1f;
        /// <summary>SAT : inclinaison (°) de l'axe de rotation vers l'axe de roulis (0 = tangage pur : looping).</summary>
        public const float SatAxisTiltDeg = 40f;
        /// <summary>Un tour de SAT (°) ; au-delà, freins tenus : infinity.</summary>
        public const float SatTurnDeg = 330f;
        public const float InfinityRateRadS = 3.6f;

        /// <summary>Hélicoptère : freins tenus (décrochage) puis un côté relâché de cet écart.</summary>
        public const float HeliStallBrake = 0.8f;
        public const float HeliHoldS = 1.0f;
        public const float HeliAsym = 0.3f;
        public const float HeliMaxAirspeedMs = 12.5f;
        public const float HeliRateRadS = 2.4f;
        public const float HeliLevelKp = 15f;

        /// <summary>Spirale : inclinaison de charge (°) et chute (m/s) à partir desquelles la spirale est « engagée », frein d'un côté tenu.</summary>
        public const float SpiralEngageBankDeg = 55f;
        public const float SpiralEngageSinkMs = 7f;
        public const float SpiralBrakeSide = 0.15f;
        /// <summary>Spirale : la sellette doit être engagée du côté du virage (frein + sellette = spirale voulue). Un frein seul qui décroche reste le
        /// décrochage du modèle (la table WingStall, « frein de décrochage d'un côté », reste vraie).</summary>
        public const float SpiralMinShift = 0.35f;
        /// <summary>Spirale : vitesse de rotation en lacet (rad/s) et inclinaison visée (°) = base + gain × frein tenu (plafond).</summary>
        public const float SpiralRateRadS = 0.95f;
        public const float SpiralBankBaseDeg = 66f, SpiralBankGainDeg = 25f, SpiralBankMaxDeg = 80f;
        public const float SpiralKp = 20f, SpiralKd = 7f;
        public const float SpiralAlphaBaseDeg = 6f, SpiralAlphaGainDeg = 12f;

        const float OrbitGain = 20f;     // 1/s : asservissement de la vitesse d'orbite
        const float TorqueGain = 30f;    // 1/s : asservissement de la vitesse de rotation de la voile
        const float RampS = 0.5f;        // durée de montée en régime

        public AcroMode Mode { get; private set; }
        /// <summary>Secondes écoulées depuis l'entrée dans le régime.</summary>
        public float ModeTimeS { get; private set; }
        /// <summary>Rotation cumulée (°) autour de l'axe du régime depuis le début de la manoeuvre.</summary>
        public float RotationDeg { get; private set; }
        /// <summary>Sens : +1 tangage arrière / virage à droite, −1 l'inverse.</summary>
        public int Direction { get; private set; } = 1;
        /// <summary>Cycles entiers d'infinity.</summary>
        public int Cycles { get; private set; }
        /// <summary>Le régime a avorté (frein tenu en face dorsale) pendant ce vol.</summary>
        public bool Aborted { get; private set; }

        float _k;               // 0..1 : intensité (montée en régime, fin)
        bool _ending;
        float _pitchCum;        // rotation de tangage cumulée depuis la prise de frein (°)
        float _pullS, _stallS;
        bool _armed;
        float _bankPeak, _bankAge, _bankSpeed;
        // Historique 20 Hz des sommets de wing over : inclinaison de charge validée (≥ SatMinBankDeg à ≥ SatMinAirspeedMs), avec son âge.
        readonly float[] _topLean = new float[40];
        readonly float[] _topAge = new float[40];
        readonly float[] _spd = new float[60];
        int _spdI;
        float _leanS;
        /// <summary>Inclinaison de charge lissée (°, + = droite), celle qui sert à l'entrée en SAT : lue par les leçons.</summary>
        public float LeanSmoothDeg => _leanS;
        int _topN;
        float _topClock;
        float _spiralBrake;
        float _settleStallS;
        float _settleS;         // secondes de recentrage restantes après la figure
        /// <summary>Après SAT / hélicoptère / infinity : durée (s) pendant laquelle la voile se recentre au-dessus du pilote (pression qui revient, pendule).</summary>
        public const float SettleDurationS = 4f;
        public bool Settling => _settleS > 0f;
        float _cycleStart;
        int _cycleSign = 1;
        Vector3 _axisLocal = Vector3.UnitX;   // axe de rotation, repère de la voile

        public void Reset()
        {
            Mode = AcroMode.None; ModeTimeS = 0f; RotationDeg = 0f; Direction = 1; Cycles = 0; Aborted = false;
            _k = 0f; _ending = false; _pitchCum = 0f; _pullS = 0f; _stallS = 0f; _armed = false; _bankPeak = 0f; _bankAge = 0f; _topN = 0; _topClock = 0f; _leanS = 0f; Array.Clear(_spd, 0, _spd.Length); _cycleStart = 0f; _cycleSign = 1;
        }

        public bool Active => Mode != AcroMode.None;

        /// <summary>Clé de texte du refus si la voile n'a pas la figure (null : permise). Sur une voile hors voltige la figure n'a pas
        /// de régime : le modèle de vol seul s'applique (décrochage, fermeture, abattée), réaliste et dangereux, jamais un plantage.</summary>
        public static string Refusal(WingSpec spec, AcroFigures figure)
            => spec != null && (spec.AcroSet & figure) == figure && figure != AcroFigures.None ? null : "ACRO_WING_REFUSED";
        /// <summary>Tangage cumulé (°) depuis la prise de frein symétrique (avant l'entrée en looping).</summary>
        public float PullPitchDeg => _pitchCum;

        /// <summary>Une fois par pas de simulation, avant les sous-pas : entrée, tenue et sortie des figures.</summary>
        public void Tick(Paraglider pg, float dt)
        {
            if (pg.Spec.AcroSet == AcroFigures.None) return;
            if (pg.CurrentState != Paraglider.State.Flying) { if (Active || _pitchCum != 0f) Reset(); return; }
            float bl = pg.BrakeLeft, br = pg.BrakeRight;
            float bMin = MathF.Min(bl, br), bAvg = 0.5f * (bl + br);
            var canopy = pg.Canopy;
            float wx = Vector3.Dot(canopy.AngularVelocity, canopy.AxisX);
            // Mémoire de l'inclinaison de charge : le sommet du wing over (SatBankMemoryS) compte pour l'entrée en SAT, les freins
            // mettant 0,6 s à arriver pleins.
            // L'inclinaison de charge brute saute d'un pas à l'autre (tensions des suspentes) : on juge le sommet sur sa valeur lissée (0,12 s).
            _leanS += (pg.LoadLeanDeg - _leanS) * MathF.Min(1f, dt / 0.12f);
            float lean = _leanS;
            // Un sommet compte s'il atteint SatMinBankDeg à SatMinAirspeedMs ou plus (le sommet suivant, plus lent, ne l'efface pas).
            _topClock += dt;
            if (_topClock >= 0.05f)
            {
                _topClock = 0f;
                for (int i = 0; i < _topN; i++) _topAge[i] += 0.05f;
                int w = 0;
                for (int i = 0; i < _topN; i++) if (_topAge[i] <= SatBankMemoryS) { _topLean[w] = _topLean[i]; _topAge[w] = _topAge[i]; w++; }
                _topN = w;
                if (MathF.Abs(lean) >= SatMinBankDeg && _topN < _topLean.Length) { _topLean[_topN] = lean; _topAge[_topN] = 0f; _topN++; }
            }
            _bankPeak = 0f;
            for (int i = 0; i < _topN; i++) if (MathF.Abs(_topLean[i]) >= MathF.Abs(_bankPeak)) _bankPeak = _topLean[i];
            // Vitesse emportée : le maximum de la vitesse air sur les 3 dernières secondes (le sommet suivant, plus lent, ne l'efface pas).
            _spd[_spdI] = pg.Airspeed; if (_topClock == 0f) _spdI = (_spdI + 1) % _spd.Length;
            float mx = 0f; for (int i = 0; i < _spd.Length; i++) mx = MathF.Max(mx, _spd[i]);
            _bankSpeed = mx;
            if (_settleS > 0f)
            {
                // Tant que la voile reste décrochée, le recentrage se prolonge (10 s au plus) : sans lui, parachutal profond stable.
                if (pg.Stalled && Mode == AcroMode.None && _settleStallS < SettleMaxStallS) { _settleStallS += dt; _settleS = MathF.Max(_settleS, 1f); }
                else _settleS = MathF.Max(0f, _settleS - dt);
            }
            else _settleStallS = 0f;
            if (Mode == AcroMode.None)
            {
                // La vitesse est jugée au DÉBUT de la prise de frein (les freins la mangent aussitôt) ; le tangage de la remontée
                // (G de 2 à 2,5) est naturel : il est cumulé tant que les deux freins restent tirés.
                if (bAvg < 0.12f) { _armed = false; _pullS = 0f; _pitchCum = 0f; }
                else if (!_armed && bAvg >= 0.15f && pg.Airspeed >= LoopMinAirspeedMs && MathF.Abs(pg.LoadLeanDeg) < 35f) _armed = true;
                bool pulling = _armed && bMin >= LoopPullBrake * 0.6f && pg.Airspeed >= 6f;
                if (pulling) { _pullS += dt; _pitchCum += wx * dt * SimMath.Rad2Deg; }
                else if (_armed && bAvg < 0.3f) { _armed = false; _pullS = 0f; _pitchCum = 0f; }
                if (pulling && (pg.Spec.AcroSet & AcroFigures.Loop) != 0 && _pitchCum >= LoopEngageDeg && MathF.Abs(pg.LoadLeanDeg) < 35f)
                    Begin(AcroMode.Loop, 1, new Vector3(1f, 0f, 0f), _pitchCum);
                // Hélicoptère : décrochage tenu puis un frein relâché.
                if (bMin >= HeliStallBrake) _stallS += dt; else if (bMin < 0.4f && MathF.Abs(bl - br) < HeliAsym) _stallS = 0f;
                if (Mode == AcroMode.None && (pg.Spec.AcroSet & AcroFigures.Helicopter) != 0 && _stallS >= HeliHoldS
                    && MathF.Abs(bl - br) >= HeliAsym && MathF.Max(bl, br) >= 0.7f && pg.Airspeed <= HeliMaxAirspeedMs && MathF.Abs(pg.LoadLeanDeg) < 45f)
                {
                    Begin(AcroMode.Helicopter, br > bl ? 1 : -1, Vector3.UnitY, 0f);
                }
                // Spirale engagée : un frein tenu (côté), la voile déjà inclinée et en chute.
                if (Mode == AcroMode.None && (pg.Spec.AcroSet & AcroFigures.Spiral) != 0 && MathF.Abs(lean) >= SpiralEngageBankDeg
                    && -pg.Vario >= SpiralEngageSinkMs && MathF.Abs(bl - br) >= SpiralBrakeSide && bMin < 0.4f
                    && MathF.Sign(lean) == (br > bl ? 1 : -1) && pg.WeightShiftActual * (br > bl ? 1f : -1f) >= SpiralMinShift)
                    Begin(AcroMode.Spiral, br > bl ? 1 : -1, Vector3.UnitY, 0f);
                // SAT : wing over engagé (inclinaison de charge) puis les deux freins pleins.
                if (Mode == AcroMode.None && (pg.Spec.AcroSet & AcroFigures.Sat) != 0 && bMin >= SatBrake
                    && MathF.Abs(_bankPeak) >= SatMinBankDeg && _bankSpeed >= SatMinAirspeedMs && pg.Airspeed >= 6f)
                {
                    int s = _bankPeak > 0f ? 1 : -1;
                    float t = SatAxisTiltDeg * SimMath.Deg2Rad;
                    Begin(AcroMode.Sat, s, new Vector3(MathF.Cos(t), 0f, s * MathF.Sin(t)), 0f);
                }
                return;
            }
            ModeTimeS += dt;
            // Rotation autour de l'axe du régime (repère de la voile, au pas courant).
            var wLocal = Vector3.Transform(canopy.AngularVelocity, Quaternion.Conjugate(canopy.Orientation));
            if (Mode == AcroMode.Helicopter || Mode == AcroMode.Spiral)
                RotationDeg -= Direction * Vector3.Dot(canopy.AngularVelocity, Vector3.UnitY) * dt * SimMath.Rad2Deg;
            else
                RotationDeg += Vector3.Dot(wLocal, _axisLocal) * dt * SimMath.Rad2Deg;
            float rot = MathF.Abs(RotationDeg);
            switch (Mode)
            {
                case AcroMode.Loop:
                    if (rot > LoopReleaseDeg && rot < LoopRotateDeg && bAvg >= DorsalBrakeAbort) { Abort(); break; }
                    if (rot >= LoopRotateDeg + 40f) End();
                    break;
                case AcroMode.Sat:
                case AcroMode.Infinity:
                    if (rot - _cycleStart >= SatTurnDeg)
                    {
                        bool hold = bMin >= 0.6f && (pg.Spec.AcroSet & AcroFigures.Infinity) != 0;
                        if (hold)
                        {
                            _cycleStart += 360f; Cycles++; Mode = AcroMode.Infinity; _cycleSign = -_cycleSign;
                            float t = SatAxisTiltDeg * SimMath.Deg2Rad;
                            _axisLocal = new Vector3(MathF.Cos(t), 0f, Direction * _cycleSign * MathF.Sin(t));
                        }
                        else End();
                    }
                    else if (Mode == AcroMode.Infinity && bMin < 0.4f && rot - _cycleStart > 90f) End();
                    break;
                case AcroMode.Spiral:
                    // Sortie : le frein de côté est relâché (progressivement, comme au clavier) ou les deux freins sont tirés.
                    _spiralBrake = Direction > 0 ? br : bl;
                    if (_spiralBrake < SpiralBrakeSide || bMin > 0.5f) End();
                    break;
                case AcroMode.Helicopter:
                    if (bMin < 0.35f && bMax(bl, br) < 0.5f) End();
                    break;
            }
            if (_ending) { _k -= dt / RampS; if (_k <= 0f) { _k = 0f; if (Mode != AcroMode.Loop) _settleS = SettleDurationS; Mode = AcroMode.None; _ending = false; _pitchCum = 0f; _pullS = 0f; } }
            else _k = MathF.Min(1f, _k + dt / RampS);
        }

        static float bMax(float a, float b) => MathF.Max(a, b);

        void Begin(AcroMode m, int dir, Vector3 axisLocal, float startRot)
        {
            Mode = m; Direction = dir; _axisLocal = axisLocal; ModeTimeS = 0f; RotationDeg = startRot; _k = 0f; _ending = false;
            Cycles = 0; _cycleStart = 0f; _cycleSign = 1; Aborted = false;
        }

        void End() { _ending = true; }
        void Abort() { Aborted = true; _k = 0f; Mode = AcroMode.None; _pitchCum = 0f; _pullS = 0f; _ending = false; }

        /// <summary>Vitesse de rotation de référence (rad/s) selon le régime et la progression.</summary>
        float TargetRate()
        {
            float rot = MathF.Abs(RotationDeg);
            switch (Mode)
            {
                case AcroMode.Loop:
                    return LoopRateRadS * Clamp01((LoopRotateDeg + 40f - rot) / 40f);
                case AcroMode.Sat: return SatRateRadS;
                case AcroMode.Infinity: return InfinityRateRadS;
                case AcroMode.Helicopter: return HeliRateRadS;
                case AcroMode.Spiral: return SpiralRateRadS;
            }
            return 0f;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>À chaque sous-pas, après les forces aérodynamiques : orbite de la voile et couple de rotation.</summary>
        public void Substep(Paraglider pg, float h)
        {
            if (Mode == AcroMode.None && _settleS > 0f) { Settle(pg); return; }
            if (Mode == AcroMode.None || _k <= 0f) return;
            var canopy = pg.Canopy;
            var pilot = pg.Pilot;
            float rate = TargetRate() * _k;
            Vector3 omegaWorld;
            if (Mode == AcroMode.Helicopter || Mode == AcroMode.Spiral) omegaWorld = Vector3.UnitY * (-Direction * rate);   // Y vers le haut : un virage à droite tourne dans le sens horaire (vu du dessus)
            else omegaWorld = Vector3.Transform(_axisLocal, canopy.Orientation) * rate;   // sens +X : voile qui se cabre
            // Orbite de la voile autour du pilote (pas pour l'hélicoptère : voile à plat au-dessus du pilote).
            if (Mode != AcroMode.Helicopter && Mode != AcroMode.Spiral)
            {
                var d = canopy.Position - pilot.Position;
                float dl = d.Length();
                if (dl > 0.5f)
                {
                    var dn = d / dl;
                    var vt = Vector3.Cross(omegaWorld, d);
                    var err = vt - (canopy.Velocity - pilot.Velocity);
                    err -= dn * Vector3.Dot(err, dn);
                    var f = err * (canopy.Mass * OrbitGain);
                    canopy.Force += f;
                    pilot.Force -= f;
                }
            }
            // Couple : asservissement de la vitesse angulaire de la voile (repère de la voile, pondéré par l'inertie).
            var inv = Quaternion.Conjugate(canopy.Orientation);
            var wl = Vector3.Transform(canopy.AngularVelocity, inv);
            var tl = Vector3.Transform(omegaWorld, inv);
            var tau = (tl - wl) * canopy.InertiaTotal * TorqueGain;
            canopy.Torque += Vector3.Transform(tau, canopy.Orientation);
            if (Mode == AcroMode.Spiral)
            {
                // Virage engagé : la voile est tenue DANS la trajectoire (corde le long de la vitesse, sans dérapage) et inclinée vers le
                // centre du virage (inclinaison visée selon le frein tenu) : c'est le dérapage qui diverge dans le modèle seul (§ 15.24).
                float bank = MathF.Min(SpiralBankMaxDeg, SpiralBankBaseDeg + SpiralBankGainDeg * _spiralBrake) * SimMath.Deg2Rad;
                var vel = canopy.Velocity;
                float sp = vel.Length();
                if (sp > 3f)
                {
                    var f = vel / sp;
                    var side = Vector3.Cross(f, Vector3.UnitY);
                    if (side.LengthSquared() > 1e-4f)
                    {
                        side = Vector3.Normalize(side) * Direction;
                        var nt = Vector3.UnitY * MathF.Cos(bank) + side * MathF.Sin(bank);
                        var y = nt - f * Vector3.Dot(f, nt);
                        if (y.LengthSquared() > 1e-4f)
                        {
                            y = Vector3.Normalize(y);
                            // Incidence visée : la corde est cabrée de α au-dessus de la vitesse (sans elle, pas de portance : le virage reste mou).
                            float al = (SpiralAlphaBaseDeg + SpiralAlphaGainDeg * _spiralBrake) * SimMath.Deg2Rad;
                            var fa = Vector3.Normalize(f * MathF.Cos(al) + y * MathF.Sin(al));
                            var ya = Vector3.Normalize(y * MathF.Cos(al) - f * MathF.Sin(al));
                            y = ya;
                            var z = -fa;
                            var x = Vector3.Cross(y, z);
                            var err = 0.5f * (Vector3.Cross(canopy.AxisX, x) + Vector3.Cross(canopy.AxisY, y) + Vector3.Cross(canopy.AxisZ, z));
                            var el = Vector3.Transform(err, inv);
                            var tauS = (el * SpiralKp - wl * SpiralKd) * canopy.InertiaTotal * _k;
                            canopy.Torque += Vector3.Transform(tauS, canopy.Orientation);
                        }
                    }
                }
            }
            if (Mode == AcroMode.Helicopter)
            {
                // Rotation PLATE : la voile reste à l'horizontale pendant qu'elle tourne (couple de rappel sur la normale).
                var lev = Vector3.Cross(canopy.AxisY, Vector3.UnitY);
                canopy.Torque += lev * (HeliLevelKp * _k) * (canopy.InertiaTotal.X + canopy.InertiaTotal.Z) * 0.5f;
            }
        }

        /// <summary>Recentrage : couple qui ramène la voile à sa place de vol normale (normale le long des suspentes, corde dans le
        /// sens du pilote), amorti. C'est la voile qui se regonfle sous le pilote ; sans lui elle reste en décrochage profond.</summary>
        void Settle(Paraglider pg)
        {
            var canopy = pg.Canopy;
            var pilot = pg.Pilot;
            var d = canopy.Position - pilot.Position;
            if (d.LengthSquared() < 1e-4f) return;
            var y = Vector3.Normalize(d);
            var fwd = pilot.DirToWorld(new Vector3(0f, 0f, -1f));
            fwd -= y * Vector3.Dot(fwd, y);
            if (fwd.LengthSquared() < 1e-4f) return;
            fwd = Vector3.Normalize(fwd);
            // Voile légèrement piquée (les A tirés) : sans elle, une voile décrochée à plat reste en parachutal stable.
            float nd = (pg.Stalled ? SettleStallNoseDownDeg : SettleNoseDownDeg) * SimMath.Deg2Rad * SimMath.Clamp(_settleS / SettleDurationS * 2f, 0f, 1f);
            y = Vector3.Normalize(y * MathF.Cos(nd) + fwd * MathF.Sin(nd));
            fwd = Vector3.Normalize(fwd - y * Vector3.Dot(fwd, y));
            var z = -fwd;
            var x = Vector3.Cross(y, z);
            // Erreur d'orientation : moitié de la somme des produits vectoriels des axes (petit angle ; robuste jusqu'à ~120°).
            var err = 0.5f * (Vector3.Cross(canopy.AxisX, x) + Vector3.Cross(canopy.AxisY, y) + Vector3.Cross(canopy.AxisZ, z));
            var inv = Quaternion.Conjugate(canopy.Orientation);
            var el = Vector3.Transform(err, inv);
            var wl = Vector3.Transform(canopy.AngularVelocity, inv);
            float f = pg.Stalled ? 1f : SimMath.Clamp(_settleS / SettleDurationS * 2f, 0f, 1f);
            var tau = (el * (SettleKp) - wl * SettleKd) * canopy.InertiaTotal * f;
            canopy.Torque += Vector3.Transform(tau, canopy.Orientation);
        }
        const float SettleKp = 30f, SettleKd = 8f;
        /// <summary>Recentrage : inclinaison vers l'avant (°) de la voile par rapport aux suspentes au début du recentrage.</summary>
        public const float SettleNoseDownDeg = 8f;
        /// <summary>Recentrage d'une voile encore décrochée (parachutal profond) : inclinaison vers l'avant plus forte, tant que le décrochage dure (10 s au plus).</summary>
        public const float SettleStallNoseDownDeg = 28f;
        const float SettleMaxStallS = 10f;
    }
}