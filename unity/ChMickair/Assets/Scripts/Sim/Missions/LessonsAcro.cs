using System;
using System.Collections.Generic;

// École, parcours « Acro au-dessus du lac » (lot V33-LECONS, index 37 à 42). Départ en vol à 150 m au-dessus de la rive du lac
// (même point que le stage SIV), air calme du matin (« blue_morning »), secours prêté par le moniteur. Ouvert après le brevet
// SIV (leçon 12, « siv_frontale ») ; les leçons s'ouvrent l'une après l'autre. Chaque figure se valide par une MESURE sur la
// simulation (inclinaison de charge `LoadLeanDeg`, assiette `LinePitchDeg`, cap cumulé, taux de chute), jamais sous 40 m.
// Seules les figures que le modèle de vol produit de façon sûre (mesures du lot, docs/fr/stages-siv-speedfly-soaring.md) :
//  - roulis à la sellette (±45° d'inclinaison de charge à 2 s par côté), tangage aux freins (±10° d'assiette) ;
//  - wing-over aux freins + sellette, cadence 2 s : 70° d'inclinaison, sortie propre ; à 3 s par côté, la voile part en
//    vrille (> 100°) : c'est l'échec « trop engagé » ;
//  - 360° engagés au frein seul (chute 3 à 4 m/s, sortie franche) : la spirale avec sellette (20 m/s puis chaos) est écartée ;
//  - abattée provoquée (freins à mi-course puis relâchés : +30° d'assiette) et amortie aux freins.
namespace ChMickair.Sim
{
    public static partial class LessonCatalog
    {
        /// <summary>Inclinaison de charge (°) au-delà de laquelle une figure est « trop engagée » (la voile part en vrille).</summary>
        public const float OverbankDeg = 100f;
        /// <summary>Wing-overs enchaînés : délai maximal (s) entre deux balancements (au-delà, la série repart de zéro).</summary>
        public const float SwingRhythmS = 6f;

        static IEnumerable<LessonDef> AcroLessons()
        {
            yield return Acro("acro_roulis", 37, "V33N2_ACRO_ROULIS", 4, "siv_frontale");
            yield return Acro("acro_tangage", 38, "V33N2_ACRO_TANGAGE", 4);
            yield return Acro("acro_wingover", 39, "V33N2_ACRO_WINGOVER", 4);
            yield return Acro("acro_wingover_serie", 40, "V33N2_ACRO_SERIE", 5);
            yield return Acro("acro_360", 41, "V33N2_ACRO_360", 5);
            yield return Acro("acro_abattee", 42, "V33N2_ACRO_ABATTEE", 5);
        }

        static LessonDef Acro(string id, int index, string key, int coins, string requires = null) => new LessonDef
        {
            Id = id, Index = index, Tier = TierAcro, Start = LessonStart.Air, Site = AcroSiteId, StartAglM = StageCatalog.SivStartAglM,
            Preset = "blue_morning", NameKey = key + "_NAME", BriefKey = key + "_BRIEF", RewardCoins = coins,
            Requires = requires == null ? Array.Empty<string>() : new[] { requires },
        };

        static bool BuildAcro(LessonDef d, List<LessonStep> steps)
        {
            if (BuildAcroFigure(d, steps)) return true;   // chantier 9 : figures à régime (LessonsAcroFigures.cs)
            switch (d.Id)
            {
                case "acro_roulis":
                    // Six balancements alternés à la sellette seule (≥ 20° d'inclinaison de charge), puis vol à plat 3 s.
                    steps.Add(SwingStep("V33N2_ACRO_ROULIS_SWING", 6, 20f, 0f, (pg, s) => pg.WeightShift * s > 0.5f && pg.BrakeLeft < 0.2f && pg.BrakeRight < 0.2f));
                    steps.Add(LevelStep("V33N2_ACRO_LEVEL", 3f));
                    return true;
                case "acro_tangage":
                {
                    // Quatre mouvements de tangage aux deux freins (voile derrière : freins ≥ 30 % ; voile devant : freins relâchés),
                    // à ±8° de l'assiette de départ, sans décrocher ; puis assiette stabilisée à ±5° pendant 3 s.
                    var pitch = new PitchRef();
                    steps.Add(PitchSwingStep("V33N2_ACRO_TANGAGE_SWING", pitch, 4, 8f));
                    steps.Add(DampStep("V33N2_ACRO_DAMP", pitch, 5f, 3f));
                    return true;
                }
                case "acro_wingover":
                    // Deux wing-overs (≥ 35° d'inclinaison), frein ET sellette du même côté, puis sortie à plat.
                    steps.Add(SwingStep("V33N2_ACRO_WO_SWING", 2, 35f, 0f, (pg, s) => (s < 0 ? pg.BrakeLeft : pg.BrakeRight) >= 0.3f));
                    steps.Add(LevelStep("V33N2_ACRO_LEVEL", 3f));
                    return true;
                case "acro_wingover_serie":
                    // Six wing-overs enchaînés (≥ 40°), en rythme (6 s au plus entre deux), sans dépasser 100°, puis sortie propre.
                    steps.Add(SwingStep("V33N2_ACRO_SERIE_SWING", 6, 40f, SwingRhythmS, (pg, s) => (s < 0 ? pg.BrakeLeft : pg.BrakeRight) >= 0.3f));
                    steps.Add(LevelStep("V33N2_ACRO_EXIT", 3f));
                    return true;
                case "acro_360":
                    // Deux tours engagés (720°) au frein droit seul (≥ 40 %, sellette neutre), chute d'au moins 2,5 m/s atteinte,
                    // jamais plus de 5 m/s (spirale qui pique : échec) ; puis sortie : vol droit 3 s, voile à plat.
                    steps.Add(EngagedStep("V33N2_ACRO_360_TURN", 1, 720f, 0.4f, 2.5f));
                    steps.Add(LevelStep("V33N2_ACRO_EXIT", 3f));
                    return true;
                case "acro_abattee":
                {
                    // Abattée contrôlée : ralentir (freins ≥ 50 %, 3 s, sans décrocher), relâcher (la voile plonge devant, +15°
                    // au moins) et l'amortir (freins ≥ 30 % tant qu'elle est devant), puis assiette stable à ±5° pendant 3 s.
                    var pitch = new PitchRef();
                    var slow = new Hold(3f);
                    steps.Add(new LessonStep
                    {
                        TextKey = "V33N2_ACRO_ABATTEE_SLOW",
                        Enter = pg => pitch.Take(pg),
                        Fatal = pg => AcroGuard(pg) ?? (TaskRules.Flying(pg) && pg.Stalled ? FailStall : null),
                        Measure = HoldMeasure(slow), Done = (pg, dt) => slow.Update(TaskRules.Flying(pg) && pg.BrakeLeft >= 0.5f && pg.BrakeRight >= 0.5f, dt),
                    });
                    steps.Add(SurgeStep("V33N2_ACRO_ABATTEE_SURGE", pitch, 15f, 8f));
                    steps.Add(DampStep("V33N2_ACRO_DAMP", pitch, 5f, 3f));
                    return true;
                }
            }
            return false;
        }

        /// <summary>Garde des figures : sous 40 m (« trop bas »), au-delà de 100° d'inclinaison (« trop engagé »), décrochage tenu
        /// (« voile décrochée »).</summary>
        static string AcroGuard(Paraglider pg)
        {
            if (!TaskRules.Flying(pg)) return null;
            if (pg.HeightAboveGround() < AcroMinAglM) return "LS_FAIL_LOW";
            if (MathF.Abs(pg.LoadLeanDeg) > OverbankDeg) return FailOverbank;
            return null;
        }

        /// <summary>Assiette de référence (°, `LinePitchDeg`) prise à l'entrée d'une étape : le vol droit de départ.</summary>
        sealed class PitchRef
        {
            public float Deg;
            bool _has;
            public void Take(Paraglider pg) { Deg = pg.LinePitchDeg; _has = true; }
            public float Rel(Paraglider pg) { if (!_has) Take(pg); return pg.LinePitchDeg - Deg; }
        }

        /// <summary>Balancements alternés : `count` passages à ≥ `minLeanDeg` d'inclinaison de charge, chacun du côté opposé au
        /// précédent, l'action `action(pg, côté)` (côté −1 gauche, +1 droite) ayant été faite de ce côté dans les `PullWindowS`
        /// secondes précédentes (l'inclinaison suit la commande avec un retard d'une demi-oscillation). `rhythmS` > 0 : au-delà de
        /// ce délai sans balancement, la série repart de zéro. Échec : AcroGuard.</summary>
        static LessonStep SwingStep(string key, int count, float minLeanDeg, float rhythmS, Func<Paraglider, int, bool> action)
        {
            int n = 0, last = 0;
            float since = 0f, sinceL = 99f, sinceR = 99f;
            return new LessonStep
            {
                TextKey = key,
                Fatal = AcroGuard,
                Measure = pg => new LessonProgress(n, count, MeasureUnit.Count),
                Enter = pg => { n = 0; last = 0; since = 0f; sinceL = sinceR = 99f; },
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) return false;
                    since += dt;
                    sinceL = action(pg, -1) ? 0f : sinceL + dt;
                    sinceR = action(pg, 1) ? 0f : sinceR + dt;
                    if (rhythmS > 0f && n > 0 && since > rhythmS) { n = 0; last = 0; }
                    float lean = pg.LoadLeanDeg;
                    int side = lean >= minLeanDeg ? 1 : lean <= -minLeanDeg ? -1 : 0;
                    if (side != 0 && side != last && (side < 0 ? sinceL : sinceR) <= PullWindowS)
                    {
                        n++;
                        last = side;
                        since = 0f;
                    }
                    return n >= count;
                },
            };
        }

        /// <summary>Délai (s) pendant lequel une commande d'un côté compte pour le balancement qui suit.</summary>
        public const float PullWindowS = 2.5f;

        /// <summary>Vol à plat : inclinaison < 10°, freins relâchés (< 10 %), sellette au neutre, voile ouverte, `seconds` s.</summary>
        static LessonStep LevelStep(string key, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Fatal = AcroGuard,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && MathF.Abs(pg.LoadLeanDeg) < 10f && pg.BrakeLeft < 0.1f && pg.BrakeRight < 0.1f
                                            && MathF.Abs(pg.WeightShift) < 0.3f && pg.CollapsedFraction < 0.05f && !pg.Stalled, dt),
            };
        }

        /// <summary>Tangage : `count` mouvements alternés à ±`ampDeg` de l'assiette de référence (prise à l'entrée) ; voile derrière
        /// (cabré) avec les deux freins ≥ 30 %, voile devant (abattée) freins relâchés (< 20 %).</summary>
        static LessonStep PitchSwingStep(string key, PitchRef pitch, int count, float ampDeg)
        {
            int n = 0, last = 0;
            return new LessonStep
            {
                TextKey = key,
                Fatal = AcroGuard,
                Measure = pg => new LessonProgress(n, count, MeasureUnit.Count),
                Enter = pg => { pitch.Take(pg); n = 0; last = 0; },
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) return false;
                    float rel = pitch.Rel(pg);
                    int side = 0;
                    if (rel <= -ampDeg && pg.BrakeLeft >= 0.3f && pg.BrakeRight >= 0.3f) side = -1;
                    else if (rel >= ampDeg && pg.BrakeLeft < 0.2f && pg.BrakeRight < 0.2f) side = 1;
                    if (side != 0 && side != last) { n++; last = side; }
                    return n >= count;
                },
            };
        }

        /// <summary>Assiette amortie : à ±`tolDeg` de la référence, freins ≤ 50 %, voile ouverte, sans décrochage, `seconds` s.</summary>
        static LessonStep DampStep(string key, PitchRef pitch, float tolDeg, float seconds)
        {
            var h = new Hold(seconds);
            return new LessonStep
            {
                TextKey = key,
                Fatal = AcroGuard,
                Measure = HoldMeasure(h), Done = (pg, dt) => h.Update(TaskRules.Flying(pg) && MathF.Abs(pitch.Rel(pg)) <= tolDeg && pg.BrakeLeft <= 0.5f && pg.BrakeRight <= 0.5f
                                            && pg.CollapsedFraction < 0.05f && !pg.Stalled && MathF.Abs(pg.LoadLeanDeg) < 15f, dt),
            };
        }

        /// <summary>Abattée amortie : la voile passe à ≥ `surgeDeg` devant la référence (freins relâchés), et le pilote freine
        /// (≥ 30 % des deux côtés) pendant au moins 0,25 s tant qu'elle est à ≥ `dampFromDeg` devant. Décrochage : échec.</summary>
        static LessonStep SurgeStep(string key, PitchRef pitch, float surgeDeg, float dampFromDeg)
        {
            bool surged = false;
            float damped = 0f;
            return new LessonStep
            {
                TextKey = key,
                Fatal = pg => AcroGuard(pg) ?? (TaskRules.Flying(pg) && pg.Stalled ? FailStall : null),
                Enter = pg => { surged = false; damped = 0f; },
                Done = (pg, dt) =>
                {
                    if (!TaskRules.Flying(pg)) return false;
                    float rel = pitch.Rel(pg);
                    if (rel >= surgeDeg) surged = true;
                    if (surged && rel >= dampFromDeg && pg.BrakeLeft >= 0.3f && pg.BrakeRight >= 0.3f) damped += dt;
                    return surged && damped >= 0.25f;
                },
            };
        }

        /// <summary>Tours engagés : `deg` degrés cumulés du côté `side` au frein de ce côté (≥ `minBrake`, sellette neutre ou du
        /// même côté au plus à 30 %), une chute d'au moins `sinkMs` atteinte pendant l'étape. Au-delà de 5 m/s de chute : spirale
        /// qui pique (échec) ; sous 40 m : trop bas.</summary>
        static LessonStep EngagedStep(string key, int side, float deg, float minBrake, float sinkMs)
        {
            float prev = 0f, acc = 0f;
            bool sank = false;
            return new LessonStep
            {
                TextKey = key,
                Fatal = pg =>
                {
                    var g = AcroGuard(pg);
                    if (g != null) return g;
                    return TaskRules.Flying(pg) && pg.Vario < -SpiralSinkMs ? "LS_FAIL_SPIRAL" : null;
                },
                Measure = pg => new LessonProgress(MathF.Min(acc, deg), deg, MeasureUnit.Degrees),
                Enter = pg => { prev = pg.HeadingDeg; acc = 0f; sank = false; },
                Done = (pg, dt) =>
                {
                    float h = pg.HeadingDeg;
                    float dd = TaskRules.WrapDeg(h - prev);
                    prev = h;
                    if (!TaskRules.Flying(pg)) return false;
                    float b = side < 0 ? pg.BrakeLeft : pg.BrakeRight;
                    bool ok = b >= minBrake && pg.WeightShift * side < 0.35f && pg.WeightShift * side > -0.35f;
                    if (ok && dd * side > 0f) acc += MathF.Abs(dd);
                    if (ok && pg.Vario <= -sinkMs) sank = true;
                    return acc >= deg && sank;
                },
            };
        }
    }
}
