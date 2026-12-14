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
        static readonly Color Good = new Color(0.6f, 1f, 0.7f, 1f);
        static readonly Color Bad = new Color(1f, 0.6f, 0.5f, 1f);
        static readonly Color Todo = new Color(0.4f, 0.44f, 0.48f, 1f);
        const int MaxSteps = 4;

        readonly GameObject _go;
        readonly RectTransform _mission, _lesson, _result;
        readonly TextMeshProUGUI _title, _objective, _detail, _header, _instruction, _resultTitle, _resultLine, _resultNext;
        /// <summary>Centre vertical du bandeau de résultat, en pixels au-dessus du centre de l'écran (v25.4).</summary>
        const float ResultY = 170f;
        const float ResultW = 620f;
        readonly Image _bar, _barFill, _resultBg;
        bool _glider;
        readonly RectTransform _stepRow;
        // Infobulle du panneau de leçon (v18, lot A) : mots du vol utiles, affichée au survol du panneau.
        readonly RectTransform _tip;
        readonly TextMeshProUGUI _tipText;
        readonly Image[] _steps = new Image[MaxSteps];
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
            UiKit.Box(_mission, "Anneau", UiKit.Gold, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -16f), new Vector2(18f, 18f), UiKit.RingOf(0.2f)).raycastTarget = false;
            _objective = UiKit.Label(_mission, "Objectif", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -40f), new Vector2(408f, 22f), true);
            _detail = UiKit.Label(_mission, "Valeur", "", 17f, new Color(0.55f, 0.9f, 1f), TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -66f), new Vector2(408f, 24f), true);
            // V33-ECOLE-FLUX : objectif et valeur réduits jusqu'à 80 % plutôt que de déborder (espagnol : 439 px pour 408).
            UiKit.Shrinkable(_objective, 0.8f);
            UiKit.Shrinkable(_detail, 0.8f);
            _bar = UiKit.Box(_mission, "Barre", new Color(0f, 0f, 0f, 0.5f), UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -100f), new Vector2(408f, 8f));
            _barFill = UiKit.Box(_bar.transform, "Niveau", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(408f, 8f));
            _barFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            // Leçon : sous le panneau de mission.
            _lesson = UiKit.Panel(r, "Lecon", top, top, new Vector2(FootX, FootY), new Vector2(440f, 150f), 0.85f).rectTransform;
            _glider = false;
            _header = UiKit.Label(_lesson, "Entete", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(42f, -10f), new Vector2(382f, 20f), true);
            UiKit.Box(_lesson, "Anneau", UiKit.Gold, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -12f), new Vector2(18f, 18f), UiKit.RingOf(0.2f)).raycastTarget = false;
            _instruction = UiKit.Paragraph(_lesson, "Consigne", UiTheme.Size(TextSize.Body), UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -34f), 408f);
            _stepRow = UiKit.Obj(_lesson, "Etapes", UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -124f), new Vector2(408f, 10f));
            for (int i = 0; i < MaxSteps; i++)
                _steps[i] = UiKit.Box(_stepRow, "Etape" + (i + 1), Todo, UiKit.TopLeft, UiKit.TopLeft, new Vector2(i * 104f, 0f), new Vector2(98f, 10f));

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
            for (int i = 0; i < MaxSteps; i++) _steps[i].color = Todo;
        }

        /// <summary>Bord bas du bandeau de résultat, en pixels au-dessus du centre de l'écran (repère 1600 × 900), ou NaN s'il
        /// n'est pas affiché. Le bandeau d'alerte de chute se place dessous (PlayHud).</summary>
        public float ResultBottomPx => _go.activeSelf && _result.gameObject.activeSelf ? _result.anchoredPosition.y - _result.sizeDelta.y * 0.5f : float.NaN;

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
            if (!lesson) UpdateMission(ctl, glider, distToTarget);   // y règle le titre (une ligne en vol)
            else { UiKit.SetText(_title, ctl.Title); UpdateLesson(ctl, (LessonTask)task, glider); }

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

        void UpdateMission(MissionController ctl, bool glider, float distToTarget)
        {
            var task = ctl.Task;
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
                case GainTask q:
                    // Indicateur d'altitude cible : le décollage plus le gain demandé.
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
            _objective.gameObject.SetActive(!single);
            _detail.gameObject.SetActive(!single);
            _bar.gameObject.SetActive(!single);
            // En vol, « titre · Cible à N m » tient sur une ligne : le panneau s'élargit (la distance reste entière).
            _mission.sizeDelta = new Vector2(single ? 540f : 440f, single ? 50f : 124f);
            _title.rectTransform.sizeDelta = new Vector2(single ? 480f : 382f, 26f);
            UiKit.SetText(_title, single && detail != "" ? ctl.Title + "  ·  " + detail : ctl.Title);
            UiKit.SetText(_detail, detail);
            _barFill.rectTransform.sizeDelta = new Vector2(408f * Mathf.Clamp01(task.Progress), 8f);
        }

        void UpdateLesson(MissionController ctl, LessonTask lt, bool glider)
        {
            int n = lt.Count;
            bool done = lt.Status == TaskStatus.Succeeded;
            // Le rappel de l'infobulle (Survol / Select + B) suit l'étape : clavier ou manette, selon le dernier périphérique (v19).
            UiKit.SetText(_header, MissionText.F("LS_HUD_STEP", Mathf.Min(lt.Index + 1, n), n) + "   ·   " + Loc.Get("LESSON_TIP_HINT"));
            // Check-list pré-vol (v19) : toutes les cases, cochées une à une ; la case en cours est marquée « > ».
            bool checklist = false;
            foreach (var st in lt.Steps) if (st.Manual) checklist = true;
            if (checklist && !done && !glider)   // la check-list pré-vol se lit au sol ; en vol, la consigne tient en une ligne
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < lt.Count; i++)
                {
                    sb.Append(i < lt.Index ? "[x] " : i == lt.Index ? "> " : "[ ] ").Append(Loc.Get(lt.Steps[i].TextKey));
                    if (i < lt.Count - 1) sb.Append('\n');
                }
                UiKit.SetText(_instruction, sb.ToString());
                UiKit.SetBaseSize(_instruction, 16f);   // V33-RETRY-POSE : par le kit (suit « Taille du texte », sans le contourner)
            }
            else
            {
                // § 5 : trop bas pour l'étape : « remonte d'abord » à la place de la consigne (une seule zone de texte).
                UiKit.SetText(_instruction, done ? Loc.Get("LS_PASSED")
                              : lt.NeedHeight ? Loc.F("LS_NEED_HEIGHT", Mathf.RoundToInt(lt.NeedHeightM), Mathf.RoundToInt(lt.NeedHeightNowM))
                              : Loc.Get(lt.ObjectiveKey));
                // V33-RETRY-POSE : consigne à la taille du texte du thème (Body, 18) ; avant 19 px, 28,5 à 150 % (« énorme »).
                UiKit.SetBaseSize(_instruction, UiTheme.Size(TextSize.Body));
            }
            _instruction.color = done ? Good : lt.NeedHeight ? UiKit.Gold : UiKit.Soft;
            // v20 : le bandeau d'étapes se place SOUS le texte (hauteur calculée) et le panneau le contient ; plus de
            // bande qui coupe la check-list (huit cases) ni de hauteur fixe qui laisse un vide ou déborde.
            float textH = Mathf.Ceil(_instruction.preferredHeight);
            // V33-ECOLE-FLUX : le cadre du texte suit sa hauteur (il gardait la hauteur d'une ligne : texte « coupé » à la mesure).
            _instruction.rectTransform.sizeDelta = new Vector2(_instruction.rectTransform.sizeDelta.x, textH);
            float barY = -(34f + textH + 12f);
            _stepRow.anchoredPosition = new Vector2(16f, barY);
            _lesson.sizeDelta = new Vector2(440f, -barY + 10f + 14f);
            float w = n > 0 ? (408f - 6f * (n - 1)) / n : 408f;
            for (int i = 0; i < MaxSteps; i++)
            {
                bool on = i < n;
                _steps[i].gameObject.SetActive(on);
                if (!on) continue;
                var rt = _steps[i].rectTransform;
                rt.sizeDelta = new Vector2(w, 10f);
                rt.anchoredPosition = new Vector2(i * (w + 6f), 0f);
                _steps[i].color = done || i < lt.Index ? Good : i == lt.Index ? UiKit.Gold : Todo;
            }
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
                title = ok ? Loc.Get("MS_RESULT_OK") : Loc.Get("MS_FAILED_TITLE");
                cause = ok ? ScoreLine(ctl) : Loc.Get(task.FailKey);
            }
            UiKit.SetText(_resultTitle, title);
            _resultTitle.color = ok ? Good : Bad;
            UiKit.SetText(_resultLine, cause);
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
                case DurationTask t: return MissionText.F("MS_UNIT_S", t.Score);
                case HikeFlyTask hf: return MissionText.F("MS_UNIT_S", hf.Score);
            }
            return "";
        }
    }
}
