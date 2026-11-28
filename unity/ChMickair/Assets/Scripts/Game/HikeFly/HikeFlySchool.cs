using System;
using System.Collections.Generic;
using ChMickair.Game.Audio;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;

// L'école (v16) : fenêtre du moniteur Julien, ouverte avec E devant l'école, ou seule au sol après une leçon.
// Menu : la proposition en attente (la leçon suivante après une réussite ; la reprise avec un conseil après un échec),
// les leçons (réussies, à faire, verrouillées) et les diplômes (licences nommées, avec leur date). Le contenu vient de
// ChMickair.Sim (School, MissionProgress) ; les actions (lancer une leçon, fermer) passent par HikeFlyGame.
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlySchool
    {
        enum View { Menu, Lessons, Diplomas, Result }

        readonly HikeFlyGame _game;
        readonly RectTransform _panel;
        readonly TextMeshProUGUI _name, _text;
        readonly RectTransform _options;
        View _view = View.Menu;
        /// <summary>Résultat de la leçon, pour la fenêtre automatique au sol (v24) ; null hors de cette vue.</summary>
        SchoolResult _result;

        public HikeFlySchool(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _panel = ui.Panel("Ecole", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), 780f, 10f, 22);
            _name = HikeFlyUi.Text(_panel, "", 22f, new Color(1f, 0.9f, 0.6f));
            _text = HikeFlyUi.Paragraph(_panel, "", 17f, UiKit.Soft);
            _options = HikeFlyUi.Column(_panel, "Options", 6f);
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on) => _panel.gameObject.SetActive(on);

        /// <summary>Focus clavier / manette sur la première option (la fenêtre doit être ouverte).</summary>
        public void FocusFirst() => HikeFlyUi.FocusFirst(_options);

        /// <summary>Ouvre le menu du moniteur, toujours à la première page.</summary>
        public void Open()
        {
            _view = View.Menu;
            Refresh();
        }

        /// <summary>Fenêtre automatique après une leçon au sol (v24) : le résultat et la suite, sans passer par le menu.</summary>
        public void OpenResult(SchoolResult r)
        {
            _result = r;
            _view = View.Result;
            Refresh();
        }

        /// <summary>Recalcule le texte, les options et les libellés (langue, progression).</summary>
        public void Refresh()
        {
            if (_panel == null) return;
            _name.text = HikeFlyGame.NpcName(School.MonitorId) + " · " + Loc.Get("NPC_ROLE_MONITEUR");
            switch (_view)
            {
                case View.Lessons: ShowLessons(); break;
                case View.Diplomas: ShowDiplomas(); break;
                case View.Result: ShowResult(); break;
                default: ShowMenu(); break;
            }
            // v25.2 : le nom du pilote remplace « {pilote} » dans tous les textes de l'école (menu, leçons, résultat).
            _text.text = PilotProfile.Fill(_text.text, _game.Inv != null ? _game.Inv.PilotName : PilotProfile.DefaultName);
            if (_panel.gameObject.activeInHierarchy) HikeFlyUi.FocusFirst(_options);
        }

        void ShowMenu()
        {
            var progress = _game.Progress;
            var lessons = LessonCatalog.All();
            var offer = progress.Offer;
            string text;
            if (offer != null && offer.Kind == SchoolOffer.Next)
            {
                // Première rencontre (aucune leçon réussie) : le moniteur propose la leçon 1 ; ensuite, la suivante.
                bool first = !lessons.Exists(l => progress.LessonPassed(l.Id));
                text = Loc.F(first ? "SCH_OFFER_FIRST" : "SCH_OFFER_NEXT", LessonName(offer.LessonId));
            }
            else if (offer != null && offer.Kind == SchoolOffer.Retry)
                text = Loc.F("SCH_OFFER_RETRY", LessonName(offer.LessonId)) + "\n" + Loc.F("SCH_ADVICE", Loc.Get(offer.AdviceKey));
            else
                text = _game.Text(AllPassed(progress, lessons) ? "SCH_HELLO_DONE" : "SCH_HELLO");
            _text.text = text;

            HikeFlyUi.Clear(_options);
            if (offer != null && offer.Kind == SchoolOffer.Next)
                Button(Loc.F("SCH_BTN_YES_NEXT", LessonName(offer.LessonId)), () => StartLesson(offer.LessonId));
            else if (offer != null && offer.Kind == SchoolOffer.Retry)
                Button(Loc.F("SCH_BTN_YES_RETRY", LessonName(offer.LessonId)), () => StartLesson(offer.LessonId));
            if (offer != null) Button(Loc.Get("SCH_BTN_LATER"), () => _game.CloseWindow());
            Button(Loc.Get("SCH_BTN_LESSONS"), () => Show(View.Lessons));
            Button(Loc.Get("SCH_BTN_DIPLOMAS"), () => Show(View.Diplomas));
            Button(Loc.Get("NPC_BYE"), () => _game.CloseWindow());
        }

        /// <summary>Fenêtre automatique après une leçon (v24). Réussite : la leçon réussie, le brevet obtenu s'il y a lieu, puis la
        /// suite proposée (« Oui, on y va » / « Plus tard »), ou la suite verrouillée et sa raison, ou la fin de l'école (« Au
        /// revoir »). Échec : le résultat, la reprise et son conseil (« Recommencer » / « Plus tard »).</summary>
        void ShowResult()
        {
            var r = _result;
            if (r == null)
            {
                ShowMenu();
                return;
            }
            HikeFlyUi.Clear(_options);
            string text;
            if (!r.Passed)
            {
                string reason = string.IsNullOrEmpty(r.FailKey) ? "" : Loc.Get(r.FailKey);
                text = Loc.F("LS_FAILED", reason) + "\n" + Loc.F("SCH_OFFER_RETRY", LessonTitle(r.Lesson));
                if (r.Offer != null) text += "\n" + Loc.F("SCH_ADVICE", Loc.Get(r.Offer.AdviceKey));
                Button(Loc.Get("SCH_BTN_RETRY"), () => StartLesson(r.Lesson.Id));
                Button(Loc.Get("SCH_BTN_PLUS_TARD"), () => _game.CloseWindow());
            }
            else
            {
                text = Loc.F("SCH_RES_PASSED", (r.Lesson.Index + 1).ToString());
                if (r.Licence != "") text += "\n" + Loc.F("SCH_RES_LICENCE", Loc.Get(MissionText.LicenceKey(r.Licence)));
                if (r.Offer != null && r.Offer.Kind == SchoolOffer.Next)
                {
                    var next = School.Find(r.Offer.LessonId, LessonCatalog.All());
                    text += "\n" + Loc.F("SCH_RES_NEXT", LessonTitle(next), PlaceName(next));
                    Button(Loc.Get("SCH_BTN_GO"), () => StartLesson(r.Offer.LessonId));
                    Button(Loc.Get("SCH_BTN_PLUS_TARD"), () => _game.CloseWindow());
                }
                else
                {
                    if (r.Next == null) text += "\n" + Loc.Get("SCH_RES_END");
                    else if (r.Blocked.Kind != BlockKind.None)
                        text += "\n" + Loc.F("SCH_RES_LOCKED", LessonTitle(r.Next), MissionText.LessonBlockText(r.Blocked));
                    Button(Loc.Get("NPC_BYE"), () => _game.CloseWindow());
                }
            }
            _text.text = text;
        }

        /// <summary>Titre d'une leçon sans son numéro (« Décollage » pour « 3. Décollage ») : le numéro est dit à part.</summary>
        static string LessonTitle(LessonDef d) => System.Text.RegularExpressions.Regex.Replace(Loc.Get(d.NameKey), @"^\d+\.\s*", "");

        /// <summary>Lieu où le moniteur dépose le pilote pour cette leçon (nom dans la langue courante).</summary>
        string PlaceName(LessonDef d)
        {
            var site = LessonCatalog.SiteOf(d, _game.Boot.Region);
            return site == null ? "" : Loc.PlaceName(site.Id, site.Name);
        }

        void ShowLessons()
        {
            var progress = _game.Progress;
            var lessons = LessonCatalog.All();
            _text.text = Loc.Get("SCH_LESSONS_HINT");
            HikeFlyUi.Clear(_options);
            foreach (var d in lessons)
            {
                var state = School.StateOf(d, progress, lessons);
                string status = state == LessonState.Passed ? Loc.Get("MS_STATUS_DONE")
                              : state == LessonState.Available ? Loc.Get("MS_STATUS_TODO") : Loc.Get("MS_STATUS_LOCKED");
                var lesson = d;
                Button(Loc.F("SCH_LESSON_ROW", Loc.Get(d.NameKey), status), () =>
                {
                    if (state == LessonState.Locked)
                    {
                        // v18 : la vraie condition manquante, avec sa progression (« Brevet : 3 vols (2/3) »).
                        _game.Cue(UiSound.Deny);
                        var why = MissionText.LessonBlockText(School.BlockOf(lesson, progress, lessons));
                        _text.text = why != "" ? why : Loc.Get("MS_LOCKED_LESSON");
                        return;
                    }
                    StartLesson(lesson.Id);
                });
            }
            Button(Loc.Get("SCH_BTN_BACK"), () => Show(View.Menu));
        }

        void ShowDiplomas()
        {
            _text.text = Loc.Get("SCH_DIPLOMAS_HINT") + "\n" + string.Join("\n", MissionText.DiplomaLines(_game.Progress));
            HikeFlyUi.Clear(_options);
            Button(Loc.Get("SCH_BTN_BACK"), () => Show(View.Menu));
        }

        void Show(View v)
        {
            _view = v;
            Refresh();
        }

        void StartLesson(string id)
        {
            var d = School.Find(id, LessonCatalog.All());
            if (d == null) return;
            _game.StartSchoolLesson(d);
        }

        static bool AllPassed(MissionProgress p, List<LessonDef> lessons)
        {
            foreach (var d in lessons) if (!p.LessonPassed(d.Id)) return false;
            return true;
        }

        static string LessonName(string id)
        {
            var d = School.Find(id, LessonCatalog.All());
            return d == null ? id : Loc.Get(d.NameKey);
        }

        void Button(string label, Action onClick)
            => HikeFlyUi.MakeButton(_options, label, onClick, 16f, 34f, TMPro.TextAlignmentOptions.MidlineLeft);
    }
}
