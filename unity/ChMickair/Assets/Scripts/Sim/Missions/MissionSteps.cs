using System;
using System.Collections.Generic;
using System.Numerics;

// MS5 : étapes guidées de mission (jalons) et défi du jour. Une mission ne montrait qu'un objectif brut et une barre : le joueur n'avait
// aucune action intermédiaire à faire. Les jalons sont calqués sur les étapes des leçons (LessonStep : consigne, condition lue sur la
// simulation, repère, mesure en direct ; mêmes composants d'affichage : LessonPreview, LessonProgress) mais ne sont JAMAIS fatals : la
// mission reste réussie même si un jalon est ignoré, et la validation officielle (la tâche, MissionCatalog.Build) ne change pas.
// Chaque jalon se valide indépendamment des autres (une fois validé, il le reste) : un pilote qui vole bien les valide tous, un
// pilote passif n'en valide aucun de ceux qui demandent un geste (rester en vol propre, trouver l'ascendance, passer une balise).
// Le suivi ne remplace pas la tâche : le contrôleur la fait avancer, puis fait avancer le suivi (MissionController.OnFlightStep).
// Pur : aucune référence à Unity.
namespace ChMickair.Sim
{
    /// <summary>Suivi des jalons d'une mission ou d'un défi : liste de LessonStep (consigne, `Done`, `Measure`, `Aim`), validés
    /// chacun une fois pour toutes. Les `FootSteps` premiers jalons peuvent se valider à pied (hike & fly : monter au décollage).</summary>
    public sealed class MissionStepper
    {
        readonly List<LessonStep> _steps;
        readonly bool[] _done;
        readonly int _footSteps;

        public MissionStepper(IList<LessonStep> steps, int footSteps = 0)
        {
            _steps = new List<LessonStep>(steps);
            _done = new bool[_steps.Count];
            _footSteps = footSteps;
        }

        public IReadOnlyList<LessonStep> Steps => _steps;
        public int Count => _steps.Count;
        public bool IsDone(int i) => i >= 0 && i < _done.Length && _done[i];

        /// <summary>Nombre de jalons validés.</summary>
        public int DoneCount
        {
            get { int n = 0; foreach (var d in _done) if (d) n++; return n; }
        }

        public bool AllDone => DoneCount == _steps.Count;

        /// <summary>Premier jalon non validé (l'objectif courant) ; Count quand tout est validé.</summary>
        public int Index
        {
            get { for (int i = 0; i < _done.Length; i++) if (!_done[i]) return i; return _done.Length; }
        }

        /// <summary>Repère du jalon courant, ou null.</summary>
        public LessonAim? Aim { get { int i = Index; return i < _steps.Count ? _steps[i].Aim : null; } }

        /// <summary>Mesure en direct du jalon courant (« 18/50 m »), ou rien.</summary>
        public LessonProgress CurrentMeasure(Paraglider pg)
        {
            int i = Index;
            return i < _steps.Count && _steps[i].Measure != null && pg != null ? _steps[i].Measure(pg) : default;
        }

        /// <summary>Un pas en vol : chaque jalon non validé lit la simulation.</summary>
        public void Update(Paraglider pg, float dt)
        {
            for (int i = 0; i < _steps.Count; i++)
                if (!_done[i] && _steps[i].Done(pg, dt)) _done[i] = true;
        }

        /// <summary>Un pas à pied (hike & fly) : seuls les jalons de marche lisent la tâche (pas de parapente).</summary>
        public void UpdateOnFoot(float dt)
        {
            for (int i = 0; i < _footSteps && i < _steps.Count; i++)
                if (!_done[i] && _steps[i].Done(null, dt)) _done[i] = true;
        }
    }

    public static class MissionSteps
    {
        /// <summary>Durée du vol propre (s), seuil de vario de l'ascendance (m/s) et durée à le tenir (s).</summary>
        public const float CleanFlightS = 8f, ThermalVarioMs = 0.5f, ThermalHoldS = 3f;
        /// <summary>Posé de précision : rayon de la zone (m), de l'approche (m), de la finale (m) ; hauteurs de l'approche et de la finale (m).</summary>
        public const float ZoneM = 400f, ApproachM = 200f, FinalM = 120f, ApproachMinAglM = 15f, ApproachMaxAglM = 150f, FinalMaxAglM = 40f, FinalHeadingDeg = 50f;

        /// <summary>Jalons de la mission (ou du défi) `m`, lus sur la tâche `task` construite par MissionCatalog.Build.</summary>
        public static MissionStepper For(MissionDef m, IFlightTask task, RegionData region)
        {
            var steps = new List<LessonStep>();
            int foot = 0;
            switch (m.Kind)
            {
                case MissionKind.Distance when task is DistanceTask d:
                {
                    // Quart et moitié du parcours : le jalon « ascendance » du tableau d'origine est écarté ici (pas réalisable de bout en
                    // bout par un pilote scripté sur ces distances : le vol droit suffit) ; il reste sur les gains d'altitude.
                    steps.Add(CleanFlight());
                    steps.Add(Fraction("MS_STEP_QUARTER", d.TargetM * 0.25f, () => d.MaxM));
                    steps.Add(Fraction("MS_STEP_HALF", d.TargetM * 0.5f, () => d.MaxM));
                    break;
                }
                case MissionKind.Gates when task is GatesTask g:
                    steps.Add(CleanFlight());
                    AddGates(steps, g, MissionCatalog.GatesOf(m, region));
                    break;
                case MissionKind.HikeFly when task is HikeFlyTask hf && hf.Flight is GatesTask hg:
                {
                    var lp = region.Poi(m.Launch);
                    steps.Add(new LessonStep
                    {
                        TextKey = "MS_STEP_WALK",
                        Done = (pg, dt) => hf.Walked,
                        Aim = lp == null ? (LessonAim?)null : new LessonAim(new Vector2(lp.X, lp.Z), 0, 1, true),
                    });
                    foot = 1;
                    steps.Add(CleanFlight());
                    AddGates(steps, hg, MissionCatalog.GatesOf(m, region), "MS_STEP_GOAL");
                    break;
                }
                case MissionKind.Precision when task is PrecisionTask:
                {
                    var t = region.Poi(m.Target);
                    if (t == null) break;
                    var tp = new Vector2(t.X, t.Z);
                    steps.Add(Zone("MS_STEP_ZONE", tp, ZoneM, 0f, float.MaxValue, false, true));
                    steps.Add(Zone("MS_STEP_APPROACH", tp, ApproachM, ApproachMinAglM, ApproachMaxAglM, false, false));
                    steps.Add(Zone("MS_STEP_FINAL", tp, FinalM, 0f, FinalMaxAglM, true, false));
                    break;
                }
                case MissionKind.Altitude when task is AltitudeTask a:
                    steps.Add(Thermal());
                    steps.Add(Fraction("MS_STEP_GAIN_HALF", a.TargetM * 0.5f, () => a.GainM));
                    steps.Add(Fraction("MS_STEP_GAIN_75", a.TargetM * 0.75f, () => a.GainM));
                    break;
                case MissionKind.Duration when task is DurationTask du:
                    steps.Add(CleanFlight());
                    steps.Add(Seconds("MS_STEP_TIME_HALF", du.TargetS * 0.5f, () => du.FlownS));
                    steps.Add(Seconds("MS_STEP_TIME_75", du.TargetS * 0.75f, () => du.FlownS));
                    break;
            }
            return new MissionStepper(steps, foot);
        }

        /// <summary>Vol propre : tenir `CleanFlightS` s en vol sans fermeture ni décrochage.</summary>
        static LessonStep CleanFlight()
        {
            var h = new Hold(CleanFlightS);
            return new LessonStep
            {
                TextKey = "MS_STEP_CLEAN",
                Done = (pg, dt) => h.Update(pg != null && TaskRules.Flying(pg) && pg.CollapsedFraction < 0.2f && !pg.Stalled, dt),
                Measure = LessonCatalog.HoldMeasure(h),
            };
        }

        /// <summary>Trouver l'ascendance : vario au-dessus de `ThermalVarioMs` pendant `ThermalHoldS` s.</summary>
        static LessonStep Thermal()
        {
            var h = new Hold(ThermalHoldS);
            return new LessonStep
            {
                TextKey = "MS_STEP_THERMAL",
                Done = (pg, dt) => h.Update(pg != null && TaskRules.Flying(pg) && pg.Vario > ThermalVarioMs, dt),
                Measure = LessonCatalog.HoldMeasure(h),
            };
        }

        /// <summary>Jalon chiffré en mètres : la valeur lue (plus grande distance, gain) doit atteindre `targetM`.</summary>
        static LessonStep Fraction(string key, float targetM, Func<float> read)
            => new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) => read() >= targetM,
                Measure = pg => new LessonProgress(read(), targetM, MeasureUnit.Meters),
            };

        static LessonStep Seconds(string key, float targetS, Func<float> read)
            => new LessonStep
            {
                TextKey = key,
                Done = (pg, dt) => read() >= targetS,
                Measure = pg => new LessonProgress(read(), targetS, MeasureUnit.Seconds),
            };

        /// <summary>Une balise de plus par jalon, dans l'ordre : « Franchis la balise (1/2) » ; la dernière reçoit `lastKey`
        /// quand il est donné. Le repère donne le rang (1/2, 2/2) ; le guidage vers la balise est celui de GatesTask.</summary>
        static void AddGates(List<LessonStep> steps, GatesTask g, IList<Gate> gates, string lastKey = null)
        {
            for (int i = 0; i < gates.Count; i++)
            {
                int k = i;
                var gt = gates[i];
                bool last = i == gates.Count - 1;
                steps.Add(new LessonStep
                {
                    TextKey = last && lastKey != null ? lastKey : "MS_STEP_GATE",
                    Done = (pg, dt) => g.Course.Passed > k,
                    Aim = new LessonAim(new Vector2(gt.X, gt.Z), k + 1, gates.Count, last),
                    Measure = pg =>
                    {
                        if (pg == null) return default;
                        var p = TaskRules.PilotXZ(pg);
                        return new LessonProgress(TaskRules.Horizontal(p.X, p.Y, gt.X, gt.Z), gt.RadiusM, MeasureUnit.Meters, true);
                    },
                });
            }
        }

        /// <summary>Jalon d'approche d'un posé de précision : en vol, à moins de `radiusM` de la cible, entre `minAgl` et `maxAgl`
        /// de hauteur ; `facing` : cap vers la cible (finale). Le repère n'est donné qu'à la zone (guidage vers le posé).</summary>
        static LessonStep Zone(string key, Vector2 target, float radiusM, float minAgl, float maxAgl, bool facing, bool aim)
            => new LessonStep
            {
                TextKey = key,
                Aim = aim ? new LessonAim(target, 0, 1, true) : (LessonAim?)null,
                Done = (pg, dt) =>
                {
                    if (pg == null || !TaskRules.Flying(pg)) return false;
                    var p = TaskRules.PilotXZ(pg);
                    if (TaskRules.Horizontal(p.X, p.Y, target.X, target.Y) > radiusM) return false;
                    float agl = pg.HeightAboveGround();
                    if (agl < minAgl || agl > maxAgl) return false;
                    if (!facing) return true;
                    float want = MathF.Atan2(target.X - p.X, -(target.Y - p.Y)) * 180f / MathF.PI;
                    return MathF.Abs(TaskRules.WrapDeg(want - pg.HeadingDeg)) <= FinalHeadingDeg;
                },
                Measure = pg =>
                {
                    if (pg == null) return default;
                    var p = TaskRules.PilotXZ(pg);
                    return new LessonProgress(TaskRules.Horizontal(p.X, p.Y, target.X, target.Y), radiusM, MeasureUnit.Meters, true);
                },
            };

        /// <summary>Textes des jalons avant le départ (fiche du menu) : les mêmes que ceux du vol (LessonPreview.ObjectiveText).</summary>
        public static List<string> Objectives(MissionStepper s, Func<string, string> get)
        {
            var list = new List<string>(s.Count);
            foreach (var st in s.Steps) list.Add(LessonPreview.ObjectiveText(st, get));
            return list;
        }
    }
}
