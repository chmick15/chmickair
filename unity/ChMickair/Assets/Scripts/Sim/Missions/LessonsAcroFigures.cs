using System;
using System.Collections.Generic;

// Chantier 9, partie LEÇONS (2026-12-14) : les cinq figures de voltige à régime (looping, spirale asymétrique, SAT, hélicoptère,
// infinity) enseignées au-dessus du lac, à la suite du parcours « Acro » (le wing over, F1, est déjà enseigné par les leçons
// acro_wingover et acro_wingover_serie). Spec : docs/fr/figures-acro-lecons.md § 2 et § 3.
//
// Chaque leçon suit le déroulé en 4 phases : PRÉPARER (hauteur minimale de la figure, vitesse ou inclinaison à atteindre) →
// ENTRER (l'action d'entrée, validée par le régime ou la détection) → TENIR (rotation mesurée en direct) → SORTIR (sortie
// propre mesurée : 1 s de vol normal, AcroDetect.CleanExit). Toute validation lit AcroDetect, Paraglider.Acro ou FlightEnergy
// (lecture seule, déterministe) : un pilote passif, ou qui fait autre chose, n'avance jamais.
//
// Voile : les régimes n'existent que sur les voiles de voltige (WingSpec.AcroSet) et les bancs sont mesurés en taille M ; l'école
// PRÊTE donc la Ch'Mick Acro taille M pour ces cinq leçons (LentWingModel / LentWingSize), quelle que soit la voile du joueur.
// La Niko Bio (« Bio SIV » de la spec) n'a pas de régime : décision client à venir, elle n'est pas activée.
// Départs en vol : la hauteur de départ laisse la hauteur minimale de la figure PLUS la perte mesurée au banc (infinity : 112 m).
namespace ChMickair.Sim
{
    public static partial class LessonCatalog
    {
        /// <summary>Voile prêtée pour les leçons de figures (Ch'Mick Acro) et sa taille (celle des bancs).</summary>
        public const string AcroLentModel = "chmick_acro", AcroLentSize = "M";

        /// <summary>Hauteurs minimales des figures (spec § 2), m au-dessus du sol : la première étape ne s'arme qu'au-dessus.</summary>
        public const float LoopMinM = 150f, SpiralMinM = 300f, SatMinM = 250f, HeliMinM = 250f, InfinityMinM = 400f;

        /// <summary>Hauteur de départ (m) : la hauteur minimale + la perte mesurée au banc + la marge des 40 m du sol.</summary>
        public const float LoopStartM = 240f, SpiralStartM = 400f, SatStartM = 340f, HeliStartM = 340f, InfinityStartM = 500f;

        /// <summary>Clés d'échec : voile sans régime (AcroRegime.Refusal), pas assez de vitesse au looping, freins gardés en
        /// dorsal, sortie sans accélérateur (parachutal), freins relâchés avant la fin des cycles (infinity).</summary>
        public const string FailWingRefused = "ACRO_WING_REFUSED", FailLoopSpeed = "V33N4_FAIL_LOOP_SPEED", FailDorsal = "V33N4_FAIL_DORSAL",
                            FailParachutal = "V33N4_FAIL_PARACHUTAL", FailEarlyRelease = "V33N4_FAIL_EARLY_RELEASE";

        /// <summary>Rotations demandées (°) : looping 270 (AcroDetect.LoopMinDeg), spirale 360 (un tour tenu, bancs 390 à 470 en 9 s :
        /// deux tours coûteraient près de 200 m), SAT 330 (un cycle), hélicoptère 720 (deux tours à plat, bancs 774 à 790), infinity 700
        /// (deux cycles de SAT, bancs 1 020 à 1 100).</summary>
        public const float LoopTurnDeg = 270f, SpiralTurnDeg = 360f, SatTurnDeg = 330f, HeliTurnDeg = 720f, InfinityTurnDeg = 700f;

        /// <summary>Inclinaison de charge (°) du sommet de wing over qui permet d'entrer en SAT (AcroRegime.SatMinBankDeg).</summary>
        public const float SatBankDeg = AcroRegime.SatMinBankDeg;

        /// <summary>Rotation de culbute (°) qui constate l'entrée en SAT ou en infinity.</summary>
        public const float SatEnterDeg = 60f;

        /// <summary>Figure enseignée par la leçon (AcroFigures.None pour les autres leçons). Un seul drapeau.</summary>
        public static AcroFigures FigureOf(string lessonId)
        {
            switch (lessonId)
            {
                case "acro_looping": return AcroFigures.Loop;
                case "acro_spirale": return AcroFigures.Spiral;
                case "acro_sat": return AcroFigures.Sat;
                case "acro_helico": return AcroFigures.Helicopter;
                case "acro_infinity": return AcroFigures.Infinity;
                default: return AcroFigures.None;
            }
        }

        /// <summary>Préfixe des textes de la fiche de la leçon (« V33N4_ACRO_LOOP » : _BRIEF, _PHYS, _MISTAKES), « » hors figures.</summary>
        public static string FigureTextKey(string lessonId)
        {
            switch (FigureOf(lessonId))
            {
                case AcroFigures.Loop: return "V33N4_ACRO_LOOP";
                case AcroFigures.Spiral: return "V33N4_ACRO_SPIRAL";
                case AcroFigures.Sat: return "V33N4_ACRO_SAT";
                case AcroFigures.Helicopter: return "V33N4_ACRO_HELI";
                case AcroFigures.Infinity: return "V33N4_ACRO_INF";
                default: return "";
            }
        }

        /// <summary>Hauteur minimale (m) de la figure enseignée par la leçon ; 0 si la leçon n'enseigne pas de figure.</summary>
        public static float FigureMinM(string lessonId)
        {
            switch (FigureOf(lessonId))
            {
                case AcroFigures.Loop: return LoopMinM;
                case AcroFigures.Spiral: return SpiralMinM;
                case AcroFigures.Sat: return SatMinM;
                case AcroFigures.Helicopter: return HeliMinM;
                case AcroFigures.Infinity: return InfinityMinM;
                default: return 0f;
            }
        }

        static IEnumerable<LessonDef> AcroFigureLessons()
        {
            // Index 50 à 54, après le speedfly (les index 35 à 49 ne bougent pas : sauvegardes) ; le parcours reste dans l'ordre
            // pédagogique de la spec (les leçons s'ouvrent l'une après l'autre dans le parcours : PreviousInTrack).
            yield return Figure("acro_looping", 50, "V33N4_ACRO_LOOP", LoopStartM, 5);
            yield return Figure("acro_spirale", 51, "V33N4_ACRO_SPIRAL", SpiralStartM, 5);
            yield return Figure("acro_sat", 52, "V33N4_ACRO_SAT", SatStartM, 5);
            yield return Figure("acro_helico", 53, "V33N4_ACRO_HELI", HeliStartM, 5);
            yield return Figure("acro_infinity", 54, "V33N4_ACRO_INF", InfinityStartM, 5);
        }

        static LessonDef Figure(string id, int index, string key, float startM, int coins) => new LessonDef
        {
            Id = id, Index = index, Tier = TierAcro, Start = LessonStart.Air, Site = AcroSiteId, StartAglM = startM,
            Preset = "blue_morning", NameKey = key + "_NAME", BriefKey = key + "_BRIEF", RewardCoins = coins,
        };

        /// <summary>Garde des figures à régime : voile sans régime (refusée tout de suite), sous 40 m (« trop bas »). Pas de garde
        /// d'inclinaison : un looping ou un SAT passe par ±180° d'inclinaison de charge.</summary>
        static string FigureGuard(Paraglider pg, AcroFigures fig)
        {
            if (!TaskRules.Flying(pg)) return null;
            string refused = AcroRegime.Refusal(pg.Spec, fig);
            if (refused != null) return refused;
            if (pg.HeightAboveGround() < AcroMinAglM) return "LS_FAIL_LOW";
            return null;
        }

        /// <summary>Sortie ratée : voile décrochée, hors régime et hors recentrage, avec les deux freins relâchés, plus de `afterS`
        /// secondes (parachutal profond : l'accélérateur de la sortie manquait). `Update` à chaque pas ; `Failed` ensuite.</summary>
        sealed class ParachutalWatch
        {
            readonly float _afterS;
            float _t;
            public ParachutalWatch(float afterS) { _afterS = afterS; }
            public bool Failed => _t >= _afterS;
            public void Update(Paraglider pg, float dt)
            {
                var det = pg.AcroDetect;
                bool deep = TaskRules.Flying(pg) && pg.Stalled && !pg.Acro.Active && !pg.Acro.Settling && !det.TumbleActive
                            && !det.Helicopter.Active && !det.Spiral.Active && pg.BrakeLeft < 0.35f && pg.BrakeRight < 0.35f
                            && pg.Speedbar < ParachutalSpeedbar;
                _t = deep ? _t + dt : 0f;
            }
        }

        /// <summary>Une voile décrochée, sans rotation, mains relâchées et sans accélérateur (moins de 30 %) pendant 4 s est en parachutal
        /// profond : l'accélérateur de la sortie (Z) n'a pas été donné. Avec l'accélérateur, la voile se regonfle en ~3 s (bancs).</summary>
        const float ParachutalToleranceS = 4f, ParachutalSpeedbar = 0.3f;

        static bool BuildAcroFigure(LessonDef d, List<LessonStep> steps)
        {
            switch (d.Id)
            {
                case "acro_looping": BuildLoop(steps); return true;
                case "acro_spirale": BuildSpiral(steps); return true;
                case "acro_sat": BuildSat(steps, false); return true;
                case "acro_infinity": BuildSat(steps, true); return true;
                case "acro_helico": BuildHelicopter(steps); return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ F2 looping

        static void BuildLoop(List<LessonStep> steps)
        {
            const AcroFigures fig = AcroFigures.Loop;
            // 1. PRÉPARER : accélérateur, vitesse air ≥ 14,5 m/s tenue 1 s, à plat, freins relâchés (FlightEnergy.LoopSpeedShortfallMs).
            var fast = new Hold(1f);
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_LOOP_SPEED",
                Fatal = pg => FigureGuard(pg, fig),
                Measure = pg => new LessonProgress(MathF.Min(pg.Airspeed, AcroRegime.LoopMinAirspeedMs), AcroRegime.LoopMinAirspeedMs, MeasureUnit.MetersPerSecond),
                Done = (pg, dt) => fast.Update(TaskRules.Flying(pg) && FlightEnergy.Read(pg).LoopSpeedShortfallMs <= 0f
                                               && pg.BrakeLeft < 0.15f && pg.BrakeRight < 0.15f && MathF.Abs(pg.LoadLeanDeg) < 20f, dt),
            });
            // 2. ENTRER : les deux freins à fond (S + Maj) ; entrée constatée quand le régime tourne. Freins tirés sans la vitesse du
            //    départ de prise de frein : « pas assez de vitesse » (ou décrochage si la vitesse était bonne).
            float v0 = 99f, pull = 0f;
            string fail = null;
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_LOOP_PULL",
                Enter = pg => { v0 = pg.Airspeed; pull = 0f; fail = null; },
                Fatal = pg => FigureGuard(pg, fig) ?? fail,
                Measure = pg => new LessonProgress(MathF.Min(MathF.Max(pg.BrakeLeft, pg.BrakeRight), 0.5f) * 100f, 50f, MeasureUnit.Count),
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) return false;
                    float avg = 0.5f * (pg.BrakeLeft + pg.BrakeRight);
                    if (avg < 0.12f) { v0 = pg.Airspeed; pull = 0f; }
                    else if (pg.Acro.Mode == AcroMode.None) pull += dt;
                    if (pg.Acro.Mode == AcroMode.Loop) return true;
                    if (pull >= 1.5f && (v0 < AcroRegime.LoopMinAirspeedMs || pg.Stalled)) fail = v0 < AcroRegime.LoopMinAirspeedMs ? FailLoopSpeed : FailStall;
                    return false;
                },
            });
            // 3. TENIR : un tour de tangage (270° au moins mesurés), mains relâchées dès que la voile repasse devant (freins gardés
            //    en dorsal : le régime s'avorte, échec « freins gardés »).
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_LOOP_TURN",
                Fatal = pg => FigureGuard(pg, fig) ?? (pg.Acro.Aborted ? FailDorsal : null),
                Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.TumbleRotationDeg, LoopTurnDeg), LoopTurnDeg, MeasureUnit.Degrees),
                Done = (pg, dt) => pg.AcroDetect.Loop.Completed && !pg.AcroDetect.TumbleActive,
            });
            // 4. SORTIR : vol normal 1 s (voile ouverte, debout, inclinaison < 35°, vitesse ≥ 8 m/s).
            var park = new ParachutalWatch(ParachutalToleranceS);
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_LOOP_EXIT",
                Fatal = pg => FigureGuard(pg, fig) ?? (park.Failed ? FailParachutal : null),
                Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.GPeak, 3f), 3f, MeasureUnit.G),
                Done = (pg, dt) => { park.Update(pg, dt); return pg.AcroDetect.Loop.CleanExit; },
            });
        }

        // ------------------------------------------------------------------ F3 spirale asymétrique

        static void BuildSpiral(List<LessonStep> steps)
        {
            const AcroFigures fig = AcroFigures.Spiral;
            // 1. PRÉPARER : accélérateur, vitesse ≥ 11 m/s tenue 1 s, à plat, freins relâchés.
            var fast = new Hold(1f);
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_SPIRAL_PREP",
                Fatal = pg => FigureGuard(pg, fig),
                Measure = pg => new LessonProgress(MathF.Min(pg.Airspeed, SpiralPrepMs), SpiralPrepMs, MeasureUnit.MetersPerSecond),
                Done = (pg, dt) => fast.Update(TaskRules.Flying(pg) && pg.Airspeed >= SpiralPrepMs && pg.BrakeLeft < 0.15f && pg.BrakeRight < 0.15f
                                               && MathF.Abs(pg.LoadLeanDeg) < 20f, dt),
            });
            // 2. ENTRER : frein de côté + sellette du même côté (≥ 0,35) + accélérateur ; spirale engagée (régime + détection :
            //    inclinaison ≥ 55° et chute ≥ 8 m/s tenues 1,5 s).
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_SPIRAL_ENTER",
                Fatal = pg => FigureGuard(pg, fig) ?? SpiralDive(pg),
                Measure = pg => new LessonProgress(MathF.Min(MathF.Abs(pg.LoadLeanDeg), AcroRegime.SpiralEngageBankDeg), AcroRegime.SpiralEngageBankDeg, MeasureUnit.Degrees),
                Done = (pg, dt) => TaskRules.Flying(pg) && pg.AcroDetect.Spiral.Active,
            });
            // 3. TENIR : un tour tenu (360° de cap de la voile, G et chute lus en direct).
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_SPIRAL_TURN",
                Fatal = pg => FigureGuard(pg, fig) ?? SpiralDive(pg),
                Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.Spiral.RotationDeg, SpiralTurnDeg), SpiralTurnDeg, MeasureUnit.Degrees),
                Done = (pg, dt) => pg.AcroDetect.Spiral.Completed,
            });
            // 4. SORTIR : frein de côté relâché progressivement (ou freins symétriques), puis vol normal 1 s.
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_SPIRAL_EXIT",
                Fatal = pg => FigureGuard(pg, fig) ?? SpiralDive(pg),
                Measure = pg => new LessonProgress(MathF.Min(MathF.Max(0f, -pg.Vario), 20f), 20f, MeasureUnit.MetersPerSecond),
                Done = (pg, dt) => pg.AcroDetect.Spiral.CleanExit && !pg.AcroDetect.Spiral.Active,
            });
        }

        /// <summary>Vitesse air visée (m/s) à la préparation de la spirale (l'accélérateur ajoute de la vitesse à l'engagement).</summary>
        public const float SpiralPrepMs = 14f;
        /// <summary>Chute (m/s) au-delà de laquelle la spirale s'emballe (bancs : 14 à 19,6 ; la spec : 12 à 20).</summary>
        public const float SpiralRunawayMs = 26f;

        static string SpiralDive(Paraglider pg) => TaskRules.Flying(pg) && pg.Vario < -SpiralRunawayMs ? "LS_FAIL_SPIRAL" : null;

        // ------------------------------------------------------------------ F4 SAT, F6 infinity

        /// <summary>SAT (`infinity` faux) : wing over jusqu'à 40° d'inclinaison lissée, S + Maj au sommet, un tour dorsal (330°), mains
        /// relâchées, accélérateur sur la sortie. Infinity : même entrée, mais les deux freins RESTENT tenus (deux cycles), puis sortie.</summary>
        static void BuildSat(List<LessonStep> steps, bool infinity)
        {
            AcroFigures fig = infinity ? AcroFigures.Infinity : AcroFigures.Sat;
            string k = infinity ? "V33N4_ACRO_INF" : "V33N4_ACRO_SAT";
            // 1. PRÉPARER : un wing over jusqu'à 40° d'inclinaison lissée de charge, vitesse ≥ 10 m/s, voile à l'endroit.
            steps.Add(new LessonStep
            {
                TextKey = k + "_SWING",
                Fatal = pg => FigureGuard(pg, fig),
                Measure = pg => new LessonProgress(MathF.Min(MathF.Abs(pg.Acro.LeanSmoothDeg), SatBankDeg), SatBankDeg, MeasureUnit.Degrees),
                Done = (pg, dt) => TaskRules.Flying(pg) && MathF.Abs(pg.Acro.LeanSmoothDeg) >= SatBankDeg && pg.Airspeed >= AcroRegime.SatMinAirspeedMs
                                   && pg.Canopy.AxisY.Y > 0.2f && !pg.Stalled,
            });
            // 2. ENTRER : les deux freins à fond au sommet (1,2 s de mémoire du sommet) ; entrée constatée par la détection (culbute en
            //    cours avec du roulis) : le décrochage fait partie de la figure, il n'est pas une faute ici.
            steps.Add(new LessonStep
            {
                TextKey = k + "_ENTER",
                Fatal = pg => FigureGuard(pg, fig),
                Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.TumbleRotationDeg, SatEnterDeg), SatEnterDeg, MeasureUnit.Degrees),
                Done = (pg, dt) => TaskRules.Flying(pg) && pg.AcroDetect.TumbleActive && pg.AcroDetect.TumbleRotationDeg >= SatEnterDeg
                                   && pg.AcroDetect.TumbleRollShare >= AcroDetect.RollShareSat * 0.5f,
            });
            var park = new ParachutalWatch(ParachutalToleranceS);
            if (!infinity)
            {
                // 3. TENIR : un tour dorsal (330° mesurés).
                steps.Add(new LessonStep
                {
                    TextKey = k + "_TURN",
                    Fatal = pg => FigureGuard(pg, fig) ?? (SecondCycle(pg) ? FailDorsal : null),
                    Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.TumbleRotationDeg, SatTurnDeg), SatTurnDeg, MeasureUnit.Degrees),
                    Done = (pg, dt) => TaskRules.Flying(pg) && pg.AcroDetect.TumbleRotationDeg >= SatTurnDeg,
                });
                // 4. SORTIR : relâcher puis accélérateur ; les freins gardés enchaînent un second cycle (infinity) : échec.
                steps.Add(new LessonStep
                {
                    TextKey = k + "_EXIT",
                    Fatal = pg => FigureGuard(pg, fig) ?? (SecondCycle(pg) ? FailDorsal : park.Failed ? FailParachutal : null),
                    Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.GPeak, 3f), 3f, MeasureUnit.G),
                    Done = (pg, dt) => { park.Update(pg, dt); return pg.AcroDetect.Sat.CleanExit || pg.AcroDetect.Infinity.CleanExit; },
                });
            }
            else
            {
                // 3. TENIR : deux cycles de SAT freins tenus (700° mesurés) ; relâcher avant la fin : échec « relâché trop tôt ».
                steps.Add(new LessonStep
                {
                    TextKey = k + "_TURN",
                    Fatal = pg => FigureGuard(pg, fig) ?? (pg.AcroDetect.Sat.Completed && !pg.AcroDetect.TumbleActive
                                                         && pg.AcroDetect.Infinity.RotationDeg < InfinityTurnDeg ? FailEarlyRelease : null),
                    Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.TumbleRotationDeg, InfinityTurnDeg), InfinityTurnDeg, MeasureUnit.Degrees),
                    Done = (pg, dt) => TaskRules.Flying(pg) && pg.AcroDetect.TumbleActive && pg.AcroDetect.TumbleRotationDeg >= InfinityTurnDeg,
                });
                // 4. SORTIR : relâcher puis accélérateur, vol normal 1 s.
                steps.Add(new LessonStep
                {
                    TextKey = k + "_EXIT",
                    Fatal = pg => FigureGuard(pg, fig) ?? (park.Failed ? FailParachutal : null),
                    Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.GPeak, 4f), 4f, MeasureUnit.G),
                    Done = (pg, dt) => { park.Update(pg, dt); return pg.AcroDetect.Infinity.CleanExit; },
                });
            }
        }

        /// <summary>SAT : un second cycle est en route (infinity) PARCE QUE les freins sont gardés (≥ 60 %). Un SAT mesure au banc 480 à
        /// 580° de culbute, mains relâchées ; au-delà de 700° avec les deux freins tenus, c'est un deuxième tour.</summary>
        static bool SecondCycle(Paraglider pg)
            => pg.Acro.Mode == AcroMode.Infinity || pg.AcroDetect.Infinity.Entered
               || pg.AcroDetect.TumbleActive && pg.AcroDetect.TumbleRotationDeg > SatSecondCycleDeg && pg.BrakeLeft >= 0.6f && pg.BrakeRight >= 0.6f;

        /// <summary>Rotation de culbute (°) au-delà de laquelle un SAT est devenu un infinity.</summary>
        public const float SatSecondCycleDeg = 700f;

        // ------------------------------------------------------------------ F5 hélicoptère

        static void BuildHelicopter(List<LessonStep> steps)
        {
            const AcroFigures fig = AcroFigures.Helicopter;
            // 1. PRÉPARER : décrocher la voile à plat (les deux freins ≥ 80 % tenus 1,5 s, vitesse sous 12,5 m/s : le régime l'exige).
            var stall = new Hold(1.5f);
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_HELI_STALL",
                Fatal = pg => FigureGuard(pg, fig),
                Measure = HoldMeasure(stall),
                Done = (pg, dt) => stall.Update(TaskRules.Flying(pg) && pg.BrakeLeft >= AcroRegime.HeliStallBrake && pg.BrakeRight >= AcroRegime.HeliStallBrake
                                                && pg.Airspeed <= AcroRegime.HeliMaxAirspeedMs, dt),
            });
            // 2. ENTRER : relâcher UN frein (Q + Maj : le gauche reste tenu) ; la voile décrochée se met à tourner à plat. Tout relâcher
            //    ici sans la rotation : parachutal.
            var park = new ParachutalWatch(ParachutalToleranceS + 1f);
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_HELI_ENTER",
                Fatal = pg => FigureGuard(pg, fig) ?? (park.Failed ? FailParachutal : null),
                Measure = pg => new LessonProgress(MathF.Min(MathF.Abs(pg.BrakeLeft - pg.BrakeRight), AcroRegime.HeliAsym) * 100f, AcroRegime.HeliAsym * 100f, MeasureUnit.Count),
                Done = (pg, dt) => { park.Update(pg, dt); return TaskRules.Flying(pg) && pg.Acro.Mode == AcroMode.Helicopter; },
            });
            // 3. TENIR : deux tours à plat (720° mesurés au lacet), freins asymétriques tenus.
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_HELI_TURN",
                Fatal = pg => FigureGuard(pg, fig) ?? (park.Failed ? FailParachutal : null),
                Measure = pg => new LessonProgress(MathF.Min(pg.AcroDetect.Helicopter.RotationDeg, HeliTurnDeg), HeliTurnDeg, MeasureUnit.Degrees),
                Done = (pg, dt) => { park.Update(pg, dt); return pg.AcroDetect.Helicopter.RotationDeg >= HeliTurnDeg; },
            });
            // 4. SORTIR : tout relâcher puis accélérateur ~3 s (sinon parachutal profond), vol normal 1 s.
            steps.Add(new LessonStep
            {
                TextKey = "V33N4_ACRO_HELI_EXIT",
                Fatal = pg => FigureGuard(pg, fig) ?? (park.Failed ? FailParachutal : null),
                Measure = pg => new LessonProgress(MathF.Min(MathF.Max(0f, -pg.Vario), 16f), 16f, MeasureUnit.MetersPerSecond),
                Done = (pg, dt) => { park.Update(pg, dt); return pg.AcroDetect.Helicopter.CleanExit && !pg.AcroDetect.Helicopter.Active; },
            });
        }
    }
}
