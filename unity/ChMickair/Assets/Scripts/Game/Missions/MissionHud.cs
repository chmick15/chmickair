using ChMickair.Game.UI.Kit;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Affichage des missions et des leçons (jalon 6) : un canevas à part, sous celui du jeu (les menus le recouvrent).
//  - Panneau de mission (haut à droite) : nom, objectif, valeur (distance, balise, gain, distance à la cible), barre.
//  - Panneau de leçon (dessous) : étape courante en clair (touches réelles), progression par étape (vert fait,
//    doré en cours, gris à venir).
//  - Résultat (au centre, haut) : réussi ou échoué avec sa raison et son score, jusqu'à l'arrêt de la tâche.
namespace ChMickair.Game.Missions
{
    public sealed class MissionHud
    {
        static readonly Color Good = UiTheme.ToneSuccess;
        static readonly Color Bad = UiTheme.StateDanger;
        static readonly Color Todo = new Color(0.4f, 0.44f, 0.48f, 1f);
        /// <summary>Couleurs des lignes de la check-list (texte riche : validé, en cours, à venir) et de la mesure en direct.</summary>
        static readonly string GoodHex = ColorUtility.ToHtmlStringRGB(UiTheme.ToneSuccess),
                               TodoHex = ColorUtility.ToHtmlStringRGB(new Color(0.55f, 0.6f, 0.65f, 1f)),
                               MeasureHex = ColorUtility.ToHtmlStringRGB(UiTheme.ToneObjective);
        /// <summary>Objectifs à venir montrés sous la consigne en vol (le reste est compté) ; à pied, toute la liste.</summary>
        const int NextShown = 2;

        readonly GameObject _go;
        readonly RectTransform _mission, _lesson, _result;
        readonly TextMeshProUGUI _title, _objective, _detail, _header, _instruction, _resultTitle, _resultLine, _resultNext;
        /// <summary>Centre vertical du bandeau de résultat, en pixels au-dessus du centre de l'écran (v25.4).</summary>
        const float ResultY = 170f;
        const float ResultW = 620f;
        readonly Image _bar, _barFill, _resultBg, _ring;
        /// <summary>MS5 : liste des jalons guidés sous la barre de la mission (à pied : tous ; en vol : le jalon courant est sur la ligne d'objectif).</summary>
        readonly TextMeshProUGUI _stepList;
        bool _glider;
        /// <summary>Panneau de leçon : objectifs à venir (en vol) et barre d'avancement (étapes faites + mesure de l'étape).</summary>
        readonly TextMeshProUGUI _list;
        readonly Image _lessonBar, _lessonFill;
        // Infobulle du panneau de leçon (v18, lot A) : mots du vol utiles, affichée au survol du panneau.
        readonly RectTransform _tip;
        readonly TextMeshProUGUI _tipText;
        bool _shown;

        public MissionHud()
        {
            _go = new GameObject("MissionCanvas");
            var canvas = _go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9;
            var scaler = _go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            Transform r = _go.transform;

            // Mission et leçon : à droite à pied (sous le compteur de pièces), à gauche en vol (le vario et le GPS sont à droite).
            var top = new Vector2(1f, 1f);
            _mission = UiKit.Panel(r, "Mission", top, top, new Vector2(FootX, FootY), new Vector2(440f, 124f), 0.85f).rectTransform;
            // v26 : objectif = anneau doré devant le titre (style propre : ni cadre de toast, ni bandeau de conseil).
            _title = UiKit.Label(_mission, "Titre", "", 19f, UiKit.Gold, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(42f, -12f), new Vector2(382f, 26f), true);
            _title.overflowMode = TextOverflowModes.Ellipsis;   // lot 1 : en vol, titre et valeur tiennent sur une ligne
            _ring = UiKit.Box(_mission, "Anneau", UiKit.Gold, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -16f), new Vector2(18f, 18f), UiKit.RingOf(0.2f));
            _ring.raycastTarget = false;
            _objective = UiKit.Label(_mission, "Objectif", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -40f), new Vector2(408f, 22f), true);
            _detail = UiKit.Label(_mission, "Valeur", "", 17f, UiTheme.ToneObjective, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -66f), new Vector2(408f, 24f), true);
            // V33-ECOLE-FLUX : objectif et valeur réduits jusqu'à 80 % plutôt que de déborder (espagnol : 439 px pour 408).
            UiKit.Shrinkable(_objective, 0.8f);
            UiKit.Shrinkable(_detail, 0.8f);
            _bar = UiKit.Box(_mission, "Barre", new Color(0f, 0f, 0f, 0.5f), UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -100f), new Vector2(408f, 8f));
            _barFill = UiKit.Box(_bar.transform, "Niveau", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(408f, 8f));
            _barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _stepList = UiKit.Paragraph(_mission, "Jalons", 16f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -116f), 408f);

            // Leçon : sous le panneau de mission.
            _lesson = UiKit.Panel(r, "Lecon", top, top, new Vector2(FootX, FootY), new Vector2(440f, 150f), 0.85f).rectTransform;
            _glider = false;
            _header = UiKit.Label(_lesson, "Entete", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(42f, -10f), new Vector2(382f, 20f), true);
            UiKit.Box(_lesson, "Anneau", UiKit.Gold, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -12f), new Vector2(18f, 18f), UiKit.RingOf(0.2f)).raycastTarget = false;
            _instruction = UiKit.Paragraph(_lesson, "Consigne", UiTheme.Size(TextSize.Body), UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -34f), 408f);
            _list = UiKit.Paragraph(_lesson, "Objectifs", 16f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -80f), 408f);
            _lessonBar = UiKit.Box(_lesson, "Barre", new Color(0f, 0f, 0f, 0.5f), UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -124f), new Vector2(408f, 8f));
            _lessonFill = UiKit.Box(_lessonBar.transform, "Niveau", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
            _lessonFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            _tip = UiKit.Panel(_lesson, "Infobulle", UiKit.TopLeft, UiKit.TopLeft, new Vector2(0f, -158f), new Vector2(440f, 196f), 0.94f).rectTransform;
            _tipText = UiKit.Paragraph(_tip, "Texte", 15f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(12f, -10f), 416f);
            _tip.gameObject.SetActive(false);

            // Résultat : centre, haut de l'écran (au-dessus de la mi-hauteur, hors des instruments). v25.4 : titre, puis cause,
            // puis consigne, empilés ; la hauteur du bandeau suit le texte mesuré (aucun chevauchement).
            var mid = new Vector2(0.5f, 0.5f);
            _result = UiKit.Panel(r, "Resultat", mid, mid, new Vector2(0f, ResultY), new Vector2(ResultW, 96f), 0.9f).rectTransform;
            _resultBg = _result.GetComponent<Image>();
            _resultTitle = UiKit.Label(_result, "Titre", "", 26f, UiKit.Gold, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -12f), new Vector2(ResultW - 20f, 36f), true);
            _resultLine = UiKit.Paragraph(_result, "Cause", 17f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -52f), ResultW - 20f);
            _resultLine.alignment = TextAlignmentOptions.Top;
            _resultNext = UiKit.Paragraph(_result, "Consigne", 17f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -52f), ResultW - 20f);
            _resultNext.alignment = TextAlignmentOptions.Top;
            _resultNext.gameObject.SetActive(false);

            _go.SetActive(false);
        }

        /// <summary>Canevas des missions (le guidage vers la balise s'y ajoute).</summary>
        public Transform Canvas => _go.transform;

        /// <summary>Affiche ou masque l'ensemble (sous les menus : masqué).</summary>
        public void Show(bool on)
        {
            if (_go.activeSelf != on) _go.SetActive(on);
            _shown = on;
            UiKit.SnapTree(_mission);
        }

        public void Hide()
        {
            _go.SetActive(false);
            _shown = false;
        }

        /// <summary>Remet à zéro le bandeau de résultat, l'infobulle et les cases d'étapes (v25.4) : au redémarrage d'une
        /// leçon ou d'une mission, rien de la tentative précédente ne reste à l'écran.</summary>
        public void Reset()
        {
            _result.gameObject.SetActive(false);
            _tipPinned = false;
            _tip.gameObject.SetActive(false);
        }

        /// <summary>Bord bas du bandeau de résultat, en pixels au-dessus du centre de l'écran (repère 1600 × 900), ou NaN s'il
        /// n'est pas affiché. Le bandeau d'alerte de chute se place dessous (PlayHud).</summary>
        public float ResultBottomPx => _go.activeSelf && _result.gameObject.activeSelf ? _result.anchoredPosition.y - _result.sizeDelta.y * 0.5f : float.NaN;

        /// <summary>Bord droit (px) du panneau de mission ou de leçon en vol, 0 s'il n'y en a pas : l'aide et le guidage se placent à sa droite.</summary>
        public float FlightPanelRightPx
        {
            get
            {
                var p = _glider ? ShownPanel : null;
                return p != null ? p.anchoredPosition.x + p.sizeDelta.x : 0f;
            }
        }

        /// <summary>Panneau de mission ou de leçon affiché (null sinon) : contrôle des chevauchements.</summary>
        public RectTransform ShownPanel => !_go.activeSelf ? null : _mission.gameObject.activeSelf ? _mission : _lesson.gameObject.activeSelf ? _lesson : null;

        /// <summary>Place les panneaux : à droite à pied, en haut à gauche en vol (les instruments du vol occupent la droite).
        /// Lot 1 : en vol, le panneau de mission ou de leçon est haut à gauche, sous les messages (même place que le classement).</summary>
        void Place(bool glider, bool besideMap)
        {
            if (glider == _glider && besideMap == _besideMap) return;
            _glider = glider;
            _besideMap = besideMap;
            var top = new Vector2(1f, 1f);
            var left = new Vector2(0f, 1f);
            var a = glider ? left : top;
            // V33-RETRY-POSE : au sol en mode parapente (gonflage, course), la mini-carte est en haut à gauche (18 à 228 px) : le
            // panneau se met à sa droite (248) ; elle recouvrait la consigne (« …coller et dépasser 5 m. »).
            float x = glider ? (besideMap ? GliderBesideMapX : 18f) : FootX;
            Place(_mission, a, new Vector2(x, glider ? -120f : FootY));
            Place(_lesson, a, new Vector2(x, glider ? -120f : FootY));
        }

        /// <summary>v24 : à pied, les panneaux (mission ou leçon, jamais les deux) sont sous la mini-carte (210 px à -84) :
        /// ils ne la recouvrent plus (la check-list était coupée à droite).</summary>
        /// V33-ECOLE-FLUX : sous la mini-carte, la check-list pré-vol (9 cases) descendait sur le GPS : à pied, les panneaux
        /// sont à gauche de la colonne mini-carte / GPS (210 px + marges), sous la ligne des messages.
        const float FootY = -184f;
        /// <summary>Bord gauche des panneaux en mode parapente quand la mini-carte est à gauche (18 + 210 + 20, grille de 8).</summary>
        const float GliderBesideMapX = 248f;
        bool _besideMap;
        const float FootX = -248f;

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
        }

        /// <summary>Met à jour les textes et les barres (chaque image).</summary>
        public void Update(MissionController ctl, bool glider, Paraglider pg, float distToTarget, float dt)
        {
            var task = ctl.Task;
            if (task == null) return;
            bool onGround = pg != null && (pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Ground);
            Place(glider, glider && onGround && GameSettings.MiniMapOn);
            bool lesson = ctl.Lesson != null;
            bool finished = task.Status != TaskStatus.Running;
            _mission.gameObject.SetActive(!lesson);
            _lesson.gameObject.SetActive(lesson);
            if (!lesson) UpdateMission(ctl, glider, pg, distToTarget);   // y règle le titre (une ligne en vol)
            else { UiKit.SetText(_title, ctl.Title); UpdateLesson(ctl, (LessonTask)task, glider, pg); }

            // V33-ECOLE-FLUX : le bandeau ne reste pas : renvoyé (Échap / B, choix), expiré ou remplacé par la fenêtre de résultat.
            if (!finished || !ctl.BannerVisible) _result.gameObject.SetActive(false);
            else UpdateResult(ctl);
            UpdateTip(lesson);
        }

        /// <summary>Infobulle des leçons (v18, lot A) : au survol du panneau de leçon, les mots du vol utiles (sellette, oreilles,
        /// temporiser, accélérateur, vario) ; masquée ailleurs.</summary>
        void UpdateTip(bool lesson)
        {
            // Manette (v19) : Select + B épingle l'infobulle (ouverte sans survol) ; un second appui la referme.
            var pad = Gamepad.current;
            if (pad != null && pad.selectButton.isPressed && pad.buttonEast.wasPressedThisFrame) _tipPinned = !_tipPinned;
            if (!lesson) _tipPinned = false;
            var mouse = Mouse.current;
            bool hover = lesson && _lesson.gameObject.activeInHierarchy && mouse != null
                         && RectTransformUtility.RectangleContainsScreenPoint(_lesson, mouse.position.ReadValue(), null);
            bool show = lesson && (hover || _tipPinned);
            if (show && !_tip.gameObject.activeSelf) UiKit.SetText(_tipText, Glossary.LessonTooltip());
            if (_tip.gameObject.activeSelf != show) _tip.gameObject.SetActive(show);
        }

        bool _tipPinned;

        void UpdateMission(MissionController ctl, bool glider, Paraglider pg, float distToTarget)
        {
            var task = ctl.Task;
            // Le défi du jour est une famille à part : anneau et barre au ton « épreuve » (cyan des objectifs), titre « Défi du jour : … ».
            bool daily = ctl.Mission != null && ctl.Mission.Daily;
            _ring.color = daily ? UiTheme.ToneObjective : UiKit.Gold;
            _barFill.color = daily ? UiTheme.ToneObjective : UiKit.Gold;
            UiKit.SetText(_objective, glider || task.Status != TaskStatus.Running ? Loc.Get(task.ObjectiveKey) : Loc.Get("MS_HUD_NEED_LAUNCH"));
            string detail = "";
            switch (task)
            {
                case DistanceTask d:
                    detail = MissionText.F("MS_HUD_DISTANCE", d.MaxM / 1000f, d.TargetM / 1000f);
                    break;
                case GatesTask g:
                    int n = g.Course.Gates.Count;
                    detail = MissionText.F("MS_HUD_GATE", System.Math.Min(g.Course.Passed + 1, n), n) + "   ·   " + MissionText.F("MS_HUD_TIME", g.TimeS);
                    break;
                case AltitudeTask q:
                    // Indicateur d'altitude cible : le décollage plus le gain demandé (MS4 : gain maximal atteint).
                    detail = MissionText.F("MS_HUD_GAIN", Mathf.RoundToInt(q.GainM), Mathf.RoundToInt(q.TargetM))
                           + "   ·   " + MissionText.F("MS_HUD_TARGET_ALT", Mathf.RoundToInt(ctl.LaunchAltM + q.TargetM));
                    break;
                case GainTask q:
                    detail = MissionText.F("MS_HUD_GAIN", Mathf.RoundToInt(q.GainM), Mathf.RoundToInt(q.TargetM))
                           + "   ·   " + MissionText.F("MS_HUD_TARGET_ALT", Mathf.RoundToInt(ctl.LaunchAltM + q.TargetM));
                    break;
                case DurationTask t:
                    // v30 : temps de vol cumulé sur la durée demandée.
                    detail = MissionText.F("MS_HUD_TIME", t.FlownS);
                    break;
                case HikeFlyTask hf:
                    // v30 : chronomètre total (marche puis vol).
                    detail = MissionText.F("MS_HUD_TIME", hf.ClockS);
                    break;
                case PrecisionTask p:
                    if (!float.IsNaN(distToTarget)) detail = MissionText.F("MS_HUD_PRECISION", Mathf.RoundToInt(distToTarget));
                    break;
            }
            // Lot 1 : en vol, l'objectif tient en une ligne (titre · valeur) ; à pied, le panneau complet (objectif, valeur, barre).
            bool single = glider;
            // MS5 : jalons guidés. À pied : liste complète sous la barre ; en vol : le jalon courant, sur la ligne dessous le titre.
            var steps = ctl.Steps;
            bool running = task.Status == TaskStatus.Running;
            bool showSteps = steps != null && steps.Count > 0 && running;
            _objective.gameObject.SetActive(!single || showSteps);
            _detail.gameObject.SetActive(!single);
            _bar.gameObject.SetActive(!single);
            _stepList.gameObject.SetActive(!single && showSteps);
            float panelH = single ? (showSteps ? 78f : 50f) : 124f;
            if (single && showSteps)
            {
                UiKit.SetText(_objective, StepLine(steps, pg));
                // 24/12/2026 : un jalon sur deux lignes agrandit le panneau au lieu de remonter sur le titre (texte à 150 %).
                float h = Mathf.Max(22f, Mathf.Ceil(_objective.GetPreferredValues(_objective.text, 508f, 0f).y));
                _objective.rectTransform.sizeDelta = new Vector2(508f, h);
                panelH = 40f + h + 16f;
            }
            else if (!single)
            {
                _objective.rectTransform.sizeDelta = new Vector2(408f, 22f);
                if (showSteps)
                {
                    UiKit.SetText(_stepList, StepList(steps, pg));
                    float h = Mathf.Ceil(_stepList.preferredHeight);
                    _stepList.rectTransform.sizeDelta = new Vector2(408f, h);
                    panelH = 116f + h + 16f;
                }
            }
            // En vol, « titre · Cible à N m » tient sur une ligne : le panneau s'élargit (la distance reste entière).
            _mission.sizeDelta = new Vector2(single ? 540f : 440f, panelH);
            _title.rectTransform.sizeDelta = new Vector2(single ? 480f : 382f, 26f);
            UiKit.SetText(_title, single && detail != "" ? ctl.Title + "  ·  " + detail : ctl.Title);
            UiKit.SetText(_detail, detail);
            _barFill.rectTransform.sizeDelta = new Vector2(408f * Mathf.Clamp01(task.Progress), 8f);
        }

        /// <summary>MS5, à pied : tous les jalons (cochés [x], courant &gt;, à venir [ ]), la mesure en direct sur le jalon courant. Mêmes
        /// couleurs et même présentation que la liste d'objectifs d'une leçon ; l'en-tête rappelle qu'ils sont facultatifs.</summary>
        static string StepList(MissionStepper st, Paraglider pg)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#").Append(TodoHex).Append(">").Append(Loc.Get("MS_HUD_STEPS_HEAD")).Append("</color>");
            int cur = st.Index;
            string meas = LessonInfo.MeasureText(st.CurrentMeasure(pg));
            for (int i = 0; i < st.Count; i++)
            {
                string text = LessonInfo.ObjectiveText(st.Steps[i]);
                sb.Append('\n');
                if (st.IsDone(i)) sb.Append("<color=#").Append(GoodHex).Append(">[x] ").Append(text).Append("</color>");
                else if (i == cur)
                {
                    sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(UiKit.Gold)).Append(">> ").Append(text).Append("</color>");
                    if (meas != "") sb.Append("  <color=#").Append(MeasureHex).Append(">").Append(meas).Append("</color>");
                }
                else sb.Append("<color=#").Append(TodoHex).Append(">[ ] ").Append(text).Append("</color>");
            }
            return sb.ToString();
        }

        /// <summary>MS5, en vol : une ligne, « Jalon 2 sur 3 : consigne  18/50 m », ou « tous les jalons sont validés ».</summary>
        static string StepLine(MissionStepper st, Paraglider pg)
        {
            if (st.AllDone) return Loc.Get("MS_HUD_STEPS_DONE");
            int cur = st.Index;
            string meas = LessonInfo.MeasureText(st.CurrentMeasure(pg));
            string text = MissionText.F("MS_HUD_STEP", cur + 1, st.Count, LessonInfo.ObjectiveText(st.Steps[cur]));
            return meas == "" ? text : text + "  <color=#" + MeasureHex + ">" + meas + "</color>";
        }

        /// <summary>Panneau de leçon (chantier 1b, prévisualisation des objectifs, décision client) : à pied, TOUTES les objectifs de la
        /// leçon (cochés [x], en cours &gt;, à venir [ ]) avec la mesure en direct sur l'objectif chiffré (« 18/30 m ») ; en vol, la
        /// consigne courante et sa mesure, les deux prochains objectifs, le compte des validés (la liste complète reste au sol, ui-guide § 4).</summary>
        void UpdateLesson(MissionController ctl, LessonTask lt, bool glider, Paraglider pg)
        {
            int n = lt.Count;
            bool done = lt.Status == TaskStatus.Succeeded;
            // Le rappel de l'infobulle (Survol / Select + B) suit l'étape : clavier ou manette, selon le dernier périphérique (v19).
            UiKit.SetText(_header, MissionText.F("LS_HUD_STEP", Mathf.Min(lt.Index + 1, n), n) + "   ·   " + Loc.Get("LESSON_TIP_HINT"));
            var measure = lt.CurrentMeasure(pg);
            string meas = LessonInfo.MeasureText(measure);
            string rest = "";
            if (done) UiKit.SetText(_instruction, Loc.Get("LS_PASSED"));
            else if (!glider)
            {
                // À pied : la liste complète, une ligne par objectif (la check-list du pré-vol en fait partie).
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < n; i++)
                {
                    string text = LessonInfo.ObjectiveText(lt.Steps[i]);
                    if (i < lt.Index) sb.Append("<color=#").Append(GoodHex).Append(">[x] ").Append(text).Append("</color>");
                    else if (i == lt.Index)
                    {
                        sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(UiKit.Gold)).Append(">> ").Append(text).Append("</color>");
                        if (meas != "") sb.Append("  <color=#").Append(MeasureHex).Append(">").Append(meas).Append("</color>");
                    }
                    else sb.Append("<color=#").Append(TodoHex).Append(">[ ] ").Append(text).Append("</color>");
                    if (i < n - 1) sb.Append('\n');
                }
                UiKit.SetText(_instruction, sb.ToString());
            }
            else
            {
                // § 5 : trop bas pour l'étape : « remonte d'abord » à la place de la consigne (une seule zone de texte).
                string main = lt.NeedHeight ? Loc.F("LS_NEED_HEIGHT", Mathf.RoundToInt(lt.NeedHeightM), Mathf.RoundToInt(lt.NeedHeightNowM))
                            : LessonInfo.ObjectiveText(lt.Steps[Mathf.Min(lt.Index, n - 1)]);
                if (!lt.NeedHeight && meas != "") main += "\n<color=#" + MeasureHex + ">" + meas + "</color>";
                // Chantier 9 : leçons de figures : G, rotation, hauteur et rappel de sortie en direct.
                string live = ctl.Lesson != null ? LessonInfo.AcroLiveText(ctl.Lesson, lt.Index, pg) : "";
                if (live != "") main += "\n<color=#" + MeasureHex + ">" + live + "</color>";
                UiKit.SetText(_instruction, main);
                rest = CompactList(lt);
            }
            // Taille à la taille du texte du thème (Body, 18) en vol ; 16 px pour la liste complète à pied (V33-RETRY-POSE : par le kit).
            UiKit.SetBaseSize(_instruction, !glider && !done ? 16f : UiTheme.Size(TextSize.Body));
            _instruction.color = done ? Good : lt.NeedHeight ? UiKit.Gold : UiKit.Soft;
            // v20 : la liste et la barre se placent SOUS le texte (hauteur calculée) et le panneau les contient : aucune hauteur fixe.
            float textH = Mathf.Ceil(_instruction.preferredHeight);
            _instruction.rectTransform.sizeDelta = new Vector2(_instruction.rectTransform.sizeDelta.x, textH);
            float y = 34f + textH + 8f;
            UiKit.SetText(_list, rest);
            _list.gameObject.SetActive(rest != "");
            if (rest != "")
            {
                float listH = Mathf.Ceil(_list.preferredHeight);
                _list.rectTransform.anchoredPosition = new Vector2(16f, -y);
                _list.rectTransform.sizeDelta = new Vector2(_list.rectTransform.sizeDelta.x, listH);
                y += listH + 8f;
            }
            _lessonBar.rectTransform.anchoredPosition = new Vector2(16f, -y);
            _lesson.sizeDelta = new Vector2(440f, y + 8f + 16f);
            _tip.anchoredPosition = new Vector2(0f, -(_lesson.sizeDelta.y + 8f));   // l'infobulle suit le bas du panneau (liste haute)
            // Avancement global : étapes validées + part de l'objectif chiffré en cours (jamais un posé, dont la distance fluctue).
            float within = measure.Has && !measure.Within ? measure.Fraction : 0f;
            float frac = done ? 1f : n > 0 ? Mathf.Clamp01((lt.Index + within) / n) : 0f;
            _lessonFill.rectTransform.sizeDelta = new Vector2(408f * frac, 8f);
            _lessonFill.color = done ? Good : UiKit.Gold;
        }

        /// <summary>Sous la consigne en vol : le compte des objectifs validés, les `NextShown` suivants, puis le nombre restant.</summary>
        static string CompactList(LessonTask lt)
        {
            var sb = new System.Text.StringBuilder();
            int n = lt.Count;
            if (lt.Index > 0)
                sb.Append("<color=#").Append(GoodHex).Append(">[x] ").Append(MissionText.F("V33N3_HUD_DONE_MORE", lt.Index, n)).Append("</color>");
            int last = Mathf.Min(n, lt.Index + 1 + NextShown);
            for (int i = lt.Index + 1; i < last; i++)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("<color=#").Append(TodoHex).Append(">[ ] ").Append(LessonInfo.ObjectiveText(lt.Steps[i])).Append("</color>");
            }
            if (last < n)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("<color=#").Append(TodoHex).Append(">[ ] ").Append(MissionText.F("V33N3_HUD_MORE_TODO", n - last)).Append("</color>");
            }
            return sb.ToString();
        }

        void UpdateResult(MissionController ctl)
        {
            var task = ctl.Task;
            bool ok = task.Status == TaskStatus.Succeeded;
            _result.gameObject.SetActive(true);
            _resultBg.color = ok ? new Color(0.05f, 0.14f, 0.1f, 0.92f) : new Color(0.16f, 0.07f, 0.06f, 0.92f);
            string title, cause, next = "";
            if (ctl.Exercise != null)
            {
                // v30 : un niveau de stage a son propre titre (pas de brevet à annoncer).
                title = ok ? Loc.Get("ST_PASSED_TITLE") : Loc.Get("LS_FAILED_TITLE");
                if (ok) cause = Loc.Get("ST_RESULT_LINE");
                else SplitFailure(Loc.Get(task.FailKey), out cause, out next);
            }
            else if (ctl.Lesson != null)
            {
                title = ok ? Loc.Get("LS_PASSED") : Loc.Get("LS_FAILED_TITLE");
                string lic = ctl.Lesson.Licence;
                if (ok) cause = lic == "" ? "" : MissionText.F("MS_FACT_LICENCE", Loc.Get(MissionText.LicenceKey(lic)));
                else SplitFailure(Loc.Get(task.FailKey), out cause, out next);
            }
            else
            {
                bool daily = ctl.Mission != null && ctl.Mission.Daily;
                title = ok ? Loc.Get(daily ? "DAILY_RESULT_TITLE" : "MS_RESULT_OK") : Loc.Get(daily ? "DAILY_FAILED_TITLE" : "MS_FAILED_TITLE");
                cause = ok ? ScoreLine(ctl) + (daily && ctl.DailyLine != "" ? "  ·  " + ctl.DailyLine : "") : Loc.Get(task.FailKey);
            }
            UiKit.SetText(_resultTitle, title);
            _resultTitle.color = ok ? Good : Bad;
            UiKit.SetText(_resultLine, string.IsNullOrEmpty(cause) ? cause : char.ToUpper(cause[0]) + cause.Substring(1));   // « Posé trop loin… » : une phrase
            UiKit.SetText(_resultNext, next);
            _resultNext.gameObject.SetActive(next != "");
            LayoutResult();
        }

        /// <summary>v25.4 : titre, puis cause, puis consigne, empilés selon leur hauteur mesurée ; le fond s'ajuste dessous.</summary>
        void LayoutResult()
        {
            const float top = 52f, gap = 6f, pad = 14f;
            float causeH = Mathf.Ceil(_resultLine.preferredHeight);
            _resultLine.rectTransform.sizeDelta = new Vector2(ResultW - 20f, Mathf.Max(24f, causeH));
            float total = top + Mathf.Max(24f, causeH) + pad;
            if (_resultNext.gameObject.activeSelf)
            {
                float nextH = Mathf.Ceil(_resultNext.preferredHeight);
                _resultNext.rectTransform.anchoredPosition = new Vector2(10f, -(top + Mathf.Max(24f, causeH) + gap));
                _resultNext.rectTransform.sizeDelta = new Vector2(ResultW - 20f, Mathf.Max(24f, nextH));
                total += gap + Mathf.Max(24f, nextH);
            }
            _result.sizeDelta = new Vector2(ResultW, total);
        }

        /// <summary>v25.4 : « écrasé : la leçon est à reprendre. » → cause « Écrasé » et consigne « La leçon est à reprendre. »
        /// (la première « : » sépare les deux ; un texte sans « : » reste une cause seule).</summary>
        static void SplitFailure(string text, out string cause, out string next)
        {
            int i = text.IndexOf(':');
            if (i < 0)
            {
                cause = Capitalize(text.Trim());
                next = "";
                return;
            }
            cause = Capitalize(text.Substring(0, i).Trim());
            next = Capitalize(text.Substring(i + 1).Trim());
        }

        static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>Score lisible d'une mission réussie (distance, temps, points, gain).</summary>
        static string ScoreLine(MissionController ctl)
        {
            switch (ctl.Task)
            {
                case DistanceTask d: return MissionText.F("MS_SCORE_DISTANCE", d.Score / 1000f);
                case GatesTask g: return MissionText.F("MS_SCORE_TIME", g.Score);
                case PrecisionTask p: return MissionText.F("MS_SCORE_PRECISION", Mathf.RoundToInt(p.Score), Mathf.RoundToInt(p.DistanceM));
                case GainTask q: return MissionText.F("MS_SCORE_GAIN", Mathf.RoundToInt(q.Score));
                case AltitudeTask a: return MissionText.F("MS_SCORE_GAIN", Mathf.RoundToInt(a.Score));
                case DurationTask t: return MissionText.F("MS_UNIT_S", t.Score);
                case HikeFlyTask hf: return MissionText.F("MS_UNIT_S", hf.Score);
            }
            return "";
        }
    }
}
