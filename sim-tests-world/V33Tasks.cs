using System;
using System.Collections.Generic;
using System.Numerics;

// V33-VALIDATION : mise en place d'une tâche du catalogue comme le jeu la lance (MissionController.StartLesson, StartExercise,
// StartMission) : lieu, météo et heure, voile, départ au sol ou en vol, repères (posé, balises).
namespace ChMickair.Sim.Tests
{
    public static class V33Tasks
    {
        /// <summary>Voile du joueur au moment où un niveau de stage est proposé : la Cometa 1 conseillée pour le speedfly
        /// (StageGear.Speedfly), sinon la voile de départ.</summary>
        public static WingSpec StageWing(StageExercise e)
            => e.StageId == StageIds.Speedfly ? WingRange.SpecOf("chmick_cometa", "M") : null;

        public static (ValidationRig Rig, LessonTask Task) Lesson(string id, int seed = 1)
        {
            var d = LessonCatalog.All().Find(x => x.Id == id) ?? throw new ArgumentException("leçon " + id);
            var r = TestData.Region;
            var rig = new ValidationRig(d.Preset, d.Hour, seed: seed);
            var site = LessonCatalog.SiteOf(d, r);
            if (d.Start == LessonStart.Air) rig.Air(site, d.StartAglM); else rig.Ground(site);
            var landing = LessonCatalog.LandingOf(d, r);
            var task = LessonCatalog.Build(d, landing == null ? (Vector2?)null : new Vector2(landing.X, landing.Z), LessonCatalog.PointsOf(d, r));
            return (rig, task);
        }

        public static (ValidationRig Rig, LessonTask Task) Stage(string id, int seed = 1)
        {
            var e = StageCatalog.Find(id) ?? throw new ArgumentException("stage " + id);
            var r = TestData.Region;
            var rig = new ValidationRig(e.Preset, e.Hour, StageWing(e), e.NeedsRescue, seed: seed);
            var site = StageCatalog.SiteOf(e, r);
            if (e.Start == LessonStart.Air) rig.Air(site, e.StartAglM); else rig.Ground(site);
            var task = StageCatalog.Build(e, StageCatalog.LandingOf(e, r), StageCatalog.PointsOf(e, r), site);
            return (rig, task);
        }

        public static (ValidationRig Rig, IFlightTask Task) Mission(string id, int seed = 1)
        {
            var m = MissionCatalog.Find(id) ?? throw new ArgumentException("mission " + id);
            var r = TestData.Region;
            var rig = new ValidationRig(m.Preset, m.Hour, seed: seed);
            rig.Ground(r.Poi(m.Launch));   // hike & fly : la marche est vérifiée à part (HikeFlyTask.UpdateOnFoot)
            var task = MissionCatalog.Build(m, r);
            if (task is HikeFlyTask h) h.UpdateOnFoot(r.Poi(m.Launch).X, r.Poi(m.Launch).Z, 0f);
            return (rig, task);
        }
    }
}
