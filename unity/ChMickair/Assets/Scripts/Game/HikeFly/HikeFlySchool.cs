using System;
using System.Collections.Generic;
using ChMickair.Game.Audio;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// L'école (v16) : fenêtre du moniteur Julien, ouverte avec E devant l'école, ou seule au sol après une leçon.
// Menu : la proposition en attente (la leçon suivante après une réussite ; la reprise avec un conseil après un échec),
// les leçons (réussies, à faire, verrouillées) et les diplômes (licences nommées, avec leur date). Le contenu vient de
// ChMickair.Sim (School, MissionProgress) ; les actions (lancer une leçon, fermer) passent par HikeFlyGame.
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlySchool
    {
        enum View { Menu, Lessons, Diplomas, Result, Failure }

        readonly HikeFlyGame _game;
        readonly RectTransform _panel;
        readonly TextMeshProUGUI _name, _text;
        readonly RectTransform _options;
        /// <summary>V33-ECOLE-FLUX : liste des leçons dans une zone défilante (36 leçons : la colonne sortait de l'écran par le
        /// haut, nom du moniteur et titres de niveau compris).</summary>
        readonly RectTransform _list, _listRoot;
        readonly ScrollRect _listScroll;
        View _view = View.Menu;
        /// <summary>Résultat de la leçon, pour la fenêtre automatique au sol (v24) ; null hors de cette vue.</summary>
        SchoolResult _result;
        /// <summary>Niveau de stage ou défi raté (V33-ECOLE-FLUX) : la fenêtre propose Recommencer / Quitter.</summary>
        AttemptOutcome _failure;

        public HikeFlySchool(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _panel = ui.Panel("Ecole", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), 784f, 8f, 16);
            // Kit (phase 2, lot 8) : panneau sombre du kit, nom du moniteur en titre doré, texte et options au style du kit.
            _panel.GetComponent<Image>().color = UiTheme.Panel;
            _name = HikeFlyUi.Text(_panel, "", UiTheme.Size(TextSize.Heading), UiTheme.Accent);
            _text = HikeFlyUi.Paragraph(_panel, "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary);
            _list = HikeFlyUi.ScrollArea(_panel, "Liste", 752f, 432f, UiTheme.Space.Tight, true);
            _listScroll = _list.GetComponentInParent<ScrollRect>();
            _listRoot = (RectTransform)_listScroll.transform;
            _listRoot.gameObject.SetActive(false);
            _options = HikeFlyUi.Column(_panel, "Options", UiTheme.Space.Tight);
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on) => _panel.gameObject.SetActive(on);

        /// <summary>Focus clavier / manette sur la première option (la fenêtre doit être ouverte).</summary>
        public void FocusFirst() => HikeFlyUi.FocusFirst(_view == View.Lessons ? _list : _options);

        /// <summary>Ouvre le menu du moniteur, toujours à la première page.</summary>
        public void Open()
        {
            _view = View.Menu;
            Refresh();
            UiKit.SnapTree(_panel);
        }

        /// <summary>Fenêtre automatique après une leçon au sol (v24) : le résultat et la suite, sans passer par le menu.</summary>
        public void OpenResult(SchoolResult r)
        {
            _result = r;
            _failure = null;
            _view = View.Result;
            Refresh();
            UiKit.SnapTree(_panel);   // V33-ECOLE-FLUX : même pose sur la grille que le menu (Open)
        }

        /// <summary>V33-ECOLE-FLUX : niveau de stage ou défi raté : la cause, la consigne et Recommencer / Quitter.</summary>
        public void OpenFailure(AttemptOutcome o)
        {
            _failure = o;
            _result = null;
            _view = View.Failure;
            Refresh();
            UiKit.SnapTree(_panel);
        }

        /// <summary>La fenêtre montre un échec (leçon, stage, défi) : Échap / B y valent « Quitter », L « Recommencer ».</summary>
        /// <summary>La fenêtre montre un résultat (réussite ou échec), pas le menu du moniteur.</summary>
        public bool ShowingResult => (_view == View.Result && _result != null) || (_view == View.Failure && _failure != null);

        public bool ShowingFailure => (_view == View.Result && _result != null && !_result.Passed) || (_view == View.Failure && _failure != null);

        /// <summary>Le choix est fait : la fenêtre oublie le résultat (elle rouvrira sur le menu).</summary>
        public void ClearResult()
        {
            _result = null;
            _failure = null;
            _view = View.Menu;
        }

        /// <summary>V33-ECOLE-FLUX : changement de périphérique (clavier ↔ manette) : seul le texte (libellés de touches) est
        /// recalculé ; les boutons ne sont pas reconstruits. Avant, la fenêtre se reconstruisait au premier mouvement de la
        /// souris après la manette, entre l'appui et le relâché : le premier clic était perdu (« Quitter » sans effet).</summary>
        public void RefreshKeys()
        {
            _textOnly = true;
            try { Refresh(); }
            finally { _textOnly = false; }
        }

        bool _textOnly;

        void ClearRows(RectTransform rows)
        {
            if (!_textOnly) HikeFlyUi.Clear(rows);
        }

        /// <summary>Recalcule le texte, les options et les libellés (langue, progression).</summary>
        public void Refresh()
        {
            if (_panel == null) return;
            _name.text = HikeFlyGame.NpcName(School.MonitorId) + " · " + Loc.Get("NPC_ROLE_MONITEUR");
            _listRoot.gameObject.SetActive(_view == View.Lessons);
            switch (_view)
            {
                case View.Failure: ShowFailure(); break;
                case View.Lessons: ShowLessons(); break;
                case View.Diplomas: ShowDiplomas(); break;
                case View.Result: ShowResult(); break;
                default: ShowMenu(); break;
            }
            // v25.2 : le nom du pilote remplace « {pilote} » dans tous les textes de l'école (menu, leçons, résultat).
            _text.text = PilotProfile.Fill(_text.text, _game.Inv != null ? _game.Inv.PilotName : PilotProfile.DefaultName);
            if (_panel.gameObject.activeInHierarchy && !_textOnly) FocusFirst();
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
            // Chantier 1b (L1) : le moniteur dit aussi la voile conseillée pour la leçon proposée (taille selon le poids du pilote).
            var offered = offer != null ? School.Find(offer.LessonId, lessons) : null;
            if (offered != null)
            {
                string repeat = offer.Kind == SchoolOffer.Retry ? LessonInfo.RepeatLine(offered) : "";   // L4 : leçon ratée au moins deux fois d'affilée
                if (repeat != "") text += "\n" + repeat;
                string advice = LessonInfo.OfferAdviceLine(offer);   // L4 : voile hors plage de PTV, parakite possédé
                if (advice != "") text += "\n" + advice;
                if (!offered.AtShop) text += "\n" + LessonInfo.WingLine(offered);
            }
            _text.text = text;

            ClearRows(_options);
            if (offer != null && offer.Kind == SchoolOffer.Next)
                Button(Loc.F("SCH_BTN_YES_NEXT", LessonName(offer.LessonId)), () => StartLesson(offer.LessonId), Role.Primary);
            else if (offer != null && offer.Kind == SchoolOffer.Retry)
                Button(Loc.F("SCH_BTN_YES_RETRY", LessonName(offer.LessonId)), () => StartLesson(offer.LessonId), Role.Primary);
            if (offer != null) Button(Loc.Get("SCH_BTN_LATER"), () => _game.CloseWindow(), Role.Normal);   // même fond que les autres options
            Button(Loc.Get("SCH_BTN_LESSONS"), () => Show(View.Lessons));
            Button(Loc.Get("SCH_BTN_DIPLOMAS"), () => Show(View.Diplomas));
            Button(Loc.Get("NPC_BYE"), () => _game.CloseWindow(), Role.Ghost);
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
            ClearRows(_options);
            string text;
            if (!r.Passed)
            {
                // V33-ECOLE-FLUX : « Leçon échouée : écrasé » (la cause seule ; « la leçon est à reprendre » est dit par la question).
                string reason = CauseOf(r.FailKey);
                text = Loc.F("LS_FAILED", reason) + "\n" + Loc.F("SCH_OFFER_RETRY", LessonTitle(r.Lesson));
                if (r.Offer != null) text += "\n" + Loc.F("SCH_ADVICE", Loc.Get(r.Offer.AdviceKey));
                string repeat = LessonInfo.RepeatLine(r.Lesson);   // L4 : ratée au moins deux fois d'affilée
                if (repeat != "") text += "\n" + repeat;
                text += "\n" + Loc.Get("V33E_RESULT_KEYS");
                // V33-ECOLE-FLUX : Recommencer (même départ, état propre) ou Quitter (l'essai se ferme, plus de bandeau).
                Button(Loc.Get("V33E_BTN_RETRY"), () => _game.RetryAttempt(), Role.Primary);
                Button(Loc.Get("V33E_BTN_QUIT"), () => _game.QuitAttempt(), Role.Ghost);
            }
            else
            {
                text = Loc.F("SCH_RES_PASSED", (r.Lesson.Index + 1).ToString());
                if (r.Licence != "") text += "\n" + Loc.F("SCH_RES_LICENCE", Loc.Get(MissionText.LicenceKey(r.Licence)));
                if (r.Offer != null && r.Offer.Kind == SchoolOffer.Next)
                {
                    var next = School.Find(r.Offer.LessonId, LessonCatalog.All());
                    text += "\n" + Loc.F("SCH_RES_NEXT", LessonTitle(next), PlaceName(next));
                    string advice = LessonInfo.OfferAdviceLine(r.Offer);   // L4 : conseil lié au profil (voile hors plage, parakite)
                    if (advice != "") text += "\n" + advice;
                    if (!next.AtShop) text += "\n" + LessonInfo.WingLine(next);   // chantier 1b (L1)
                    Button(Loc.Get("SCH_BTN_GO"), () => StartLesson(r.Offer.LessonId), Role.Primary);
                    Button(Loc.Get("SCH_BTN_PLUS_TARD"), () => _game.CloseWindow(), Role.Ghost);
                }
                else
                {
                    if (r.Next == null) text += "\n" + Loc.Get("SCH_RES_END");
                    else if (r.Blocked.Kind != BlockKind.None)
                        text += "\n" + Loc.F("SCH_RES_LOCKED", LessonTitle(r.Next), MissionText.LessonBlockText(r.Blocked));
                    Button(Loc.Get("NPC_BYE"), () => _game.CloseWindow(), Role.Ghost);
                }
            }
            _text.text = text;
        }

        /// <summary>V33-ECOLE-FLUX : stage ou défi raté. Titre « Niveau raté » / « Défi raté » à la place du moniteur pour un défi,
        /// cause et consigne (« écrasé : … »), puis Recommencer / Quitter.</summary>
        void ShowFailure()
        {
            var f = _failure;
            if (f == null)
            {
                ShowMenu();
                return;
            }
            if (f.Kind == AttemptKind.Mission) _name.text = Loc.Get(AttemptFlow.FailTitleKey(f.Kind));
            else _name.text = Loc.Get(AttemptFlow.FailTitleKey(f.Kind)) + " · " + HikeFlyGame.NpcName(School.MonitorId);
            ClearRows(_options);
            string reason = CauseOf(f.FailKey);
            if (reason.Length > 0) reason = char.ToUpperInvariant(reason[0]) + reason.Substring(1) + ".";
            string text = reason;
            text += (text.Length > 0 ? "\n" : "") + Loc.F("V33E_FAIL_RETRY_Q", Loc.Get(f.NameKey));
            text += "\n" + Loc.Get("V33E_RESULT_KEYS");
            _text.text = text;
            Button(Loc.Get("V33E_BTN_RETRY"), () => _game.RetryAttempt(), Role.Primary);
            Button(Loc.Get("V33E_BTN_QUIT"), () => _game.QuitAttempt(), Role.Ghost);
        }

        /// <summary>Cause d'un échec sans sa consigne : « écrasé : la leçon est à reprendre. » → « écrasé ».</summary>
        static string CauseOf(string failKey)
        {
            if (string.IsNullOrEmpty(failKey)) return "";
            string s = Loc.Get(failKey);
            int i = s.IndexOf(':');
            return (i < 0 ? s : s.Substring(0, i)).Trim().TrimEnd('.');
        }

        /// <summary>Titre d'une leçon sans son numéro (« Décollage » pour « 3. Décollage ») : le numéro est dit à part.</summary>
        static string LessonTitle(LessonDef d) => System.Text.RegularExpressions.Regex.Replace(Loc.Get(d.NameKey), @"^\d+\.\s*", "");

        /// <summary>Lieu où le moniteur dépose le pilote pour cette leçon (nom dans la langue courante).</summary>
        string PlaceName(LessonDef d)
        {
            var site = LessonCatalog.SiteOf(d, _game.Boot.Region);
            if (d.AtShop) return LessonInfo.PlaceOf(d, site);   // L5 : « Choisir sa voile » se fait à la boutique
            return site == null ? "" : Loc.PlaceName(site.Id, site.Name);
        }

        void ShowLessons()
        {
            var progress = _game.Progress;
            var lessons = LessonCatalog.All();
            _text.text = Loc.Get("SCH_LESSONS_HINT");
            ClearRows(_options);
            ClearRows(_list);
            string tier = "";
            foreach (var d in lessons)
            {
                // v30 : un titre par niveau du parcours de pilotage (basique, normal, avancé), avant sa première leçon.
                if (d.Tier != tier)
                {
                    tier = d.Tier;
                    if (tier != "" && !_textOnly)
                    {
                        // V33-ECOLE-FLUX : hauteur réservée (le titre était réduit à rien entre deux boutons).
                        var title = HikeFlyUi.Text(_list, Loc.Get(TierTitleKey(tier)), UiTheme.Size(TextSize.Heading), UiTheme.Accent);
                        var le = title.gameObject.AddComponent<LayoutElement>();
                        le.minHeight = le.preferredHeight = 40f;
                    }
                }
                var state = School.StateOf(d, progress, lessons);
                string status = state == LessonState.Passed ? Loc.Get("MS_STATUS_DONE")
                              : state == LessonState.Available ? Loc.Get("MS_STATUS_TODO") : Loc.Get("MS_STATUS_LOCKED");
                var lesson = d;
                Button(_list, Loc.F("SCH_LESSON_ROW", Loc.Get(d.NameKey), status), () =>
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
            Button(Loc.Get("SCH_BTN_BACK"), () => Show(View.Menu), Role.Ghost);
            if (!_textOnly) _listScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Clé du titre d'un niveau du parcours de pilotage (v30).</summary>
        static string TierTitleKey(string tier) => LessonCatalog.TierTitleKey(tier);   // V33-LECONS : parcours acro, speedfly, compléments

        void ShowDiplomas()
        {
            _text.text = Loc.Get("SCH_DIPLOMAS_HINT") + "\n" + string.Join("\n", MissionText.DiplomaLines(_game.Progress));
            ClearRows(_options);
            Button(Loc.Get("SCH_BTN_BACK"), () => Show(View.Menu), Role.Ghost);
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

        /// <summary>Option de la fenêtre : bouton du kit (rôle : Primary pour l'action proposée, Ghost pour sortir).</summary>
        void Button(string label, Action onClick, Role role = Role.Normal) => Button(_options, label, onClick, role);

        void Button(RectTransform parent, string label, Action onClick, Role role = Role.Normal)
        {
            if (_textOnly) return;
            var b = HikeFlyUi.MakeButton(parent, label, onClick, UiTheme.Size(TextSize.Body), UiTheme.TargetMin + 4f, TMPro.TextAlignmentOptions.MidlineLeft);
            Widgets.Style(b, role);
            // V33-ECOLE-FLUX : libellé long (espagnol, leçons à long nom) : réduit jusqu'à 80 % plutôt que coupé.
            UiKit.Shrinkable(b.GetComponentInChildren<TextMeshProUGUI>(), 0.8f);
            if (parent == _list) UiKit.AddScrollFollow(b, _listScroll);
        }
    }
}
