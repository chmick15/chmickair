using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChMickair.Game.Audio;
using ChMickair.Game.UI.Kit;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Écran titre (v20), première scène du build (Titre → Chargement → Vallee). Fond : la vallée en image fixe
// (StreamingAssets/Titre/fond_vallee.jpg, générée par Editor/Captures/V20TitleCaptures.Background), voile sombre à 36 %,
// logo « Ch'Mickair » et sous-titre, puis cinq boutons :
//   Continuer      actif s'il existe une progression : « Continuer · <lieu> · N pièces » ; reprend la position enregistrée ;
//   Nouvelle partie  sans progression ; avec une progression, ce bouton dit « Recommencer » et demande confirmation (archivage) ;
//   Réglages       sous-ensemble du panneau de jeu (langue, qualité, volumes, sensibilité) ; le reste est dans le menu Échap ;
//   Crédits        Unity, TextMesh Pro, polices, Poly Haven et ambientCG (CC0), son procédural, équipe ;
//   Quitter        après confirmation.
// Sélecteur de langue en haut à droite ; version et date de build en bas à droite ; aide clavier ou manette en bas à gauche.
// Clavier et manette : flèches et Entrée (A) ; Échap (B) ferme un dialogue ou demande à quitter.
// Un choix (Continuer, Nouvelle partie) fond vers le noir, puis charge « Chargement » ; StartIntent transmet le choix à la Vallée.
// La construction est idempotente (Build) : les captures d'éditeur l'appellent elles-mêmes, sans lecture en jeu.
namespace ChMickair.Game.UI
{
    public sealed class TitleScreen : MonoBehaviour
    {
        /// <summary>Nom de la scène (première du build).</summary>
        public const string SceneName = "Titre";
        const string NextScene = "Chargement";
        const string BackgroundFile = "Titre/fond_vallee.jpg";
        const float FadeInS = 0.8f, FadeOutS = 0.6f, LoadAfterS = 1.2f;
        const float VeilAlpha = 0f;                   // bloc 4 : le voile Nuit (≥ 60 % à gauche) est déjà dans le montage ; repli : image de la vallée + 36 %
        const float FallbackVeil = 0.36f;
        const float LogoW = 560f;                      // largeur du logo horizontal (référence 1920 × 1080)
        const float ColX = 144f, BtnW = 520f, BtnH = 56f, BtnGap = 16f, BtnY = 372f;   // v24 : colonne élargie (sous-ligne de « Continuer »)
        const float ContH = 92f;                       // v24 : « Continuer » sur deux lignes (titre, puis nom · lieu · pièces)
        const float RowH = 62f;                        // ligne de réglage / de crédit
        static readonly Vector2 TL = UiKit.TopLeft;
        static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        /// <summary>Logo : la taille du titre du thème, agrandie (lot 10, écran titre).</summary>
        static float LogoSize => UiTheme.Size(TextSize.Display) * 3.6f;

        /// <summary>Dialogues de l'écran titre (un seul ouvert à la fois).</summary>
        public enum TitleDialog { None, Settings, Credits, Quit, Restart, Pilot }

        static string _buildDate;

        readonly List<(TMP_Text Text, string Key)> _texts = new List<(TMP_Text, string)>();
        readonly List<Selectable> _column = new List<Selectable>();
        readonly Button[] _lang = new Button[3];
        readonly RectTransform[] _dialogs = new RectTransform[6];
        RectTransform _root;
        CanvasGroup _mainGroup;
        RawImage _bg;
        Image _fade;
        float _fadeA = 1f;
        int _fitW = -1, _fitH = -1;
        bool _built, _leaving, _padMode;
        float _leaveT;
        TitleMusic _music;       // nappe de synthèse : Web seulement (pas de fil de calcul)
        TitleTheme _theme;       // « Ciel Bémol »
        TitleDialog _open;
        Button _returnTo;
        /// <summary>Écran « Ton pilote » (v22) : nouvelle partie, ou « Recommencer » après confirmation (archivage à « Commencer »).</summary>
        PilotCreation _pilot;
        bool _pilotRestart;

        Button _continue, _newGame, _settings, _credits, _quit;
        TextMeshProUGUI _continueText, _continueSub, _newGameText, _help, _version;
        RectTransform _colBox;
        Button _quitNo, _quitYes, _restartNo, _restartYes, _settingsClose, _creditsClose;
        TextMeshProUGUI _restartText;
        UiKit.Picker _setLang, _setQuality, _setTextSize;
        UiKit.Slider01 _setMaster, _setAmbience, _setSens;
        TextMeshProUGUI _masterValue, _ambienceValue, _sensValue;

        /// <summary>Vrai s'il existe une progression : « Continuer » est actif, « Nouvelle partie » demande confirmation.</summary>
        public static bool HasProgress => PlayerInventory.HasProgress;

        /// <summary>Date de build (build.txt écrit par BuildMac) ; à défaut, la date du jour (éditeur).</summary>
        public static string BuildDate
        {
            get
            {
                if (_buildDate != null) return _buildDate;
                var d = DateTime.Now;
                try
                {
                    string p = Path.Combine(Application.streamingAssetsPath, "build.txt");
                    if (File.Exists(p) && DateTime.TryParse(File.ReadAllText(p).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var b)) d = b;
                }
                catch (Exception) { }
                _buildDate = d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                return _buildDate;
            }
        }

        void Awake()
        {
            Build();
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                _music = gameObject.AddComponent<TitleMusic>();
                _music.Play();
            }
            else _theme = gameObject.AddComponent<TitleTheme>();
            // Lancement de test (« --direct ») : entre directement dans la vallée (reprise si une progression existe).
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--direct") >= 0)
                Leave(HasProgress ? StartIntent.Kind.Continue : StartIntent.Kind.NewGame);
        }

        void Update() => Frame(Time.unscaledDeltaTime);

        void OnDestroy()
        {
            if (!_built) return;
            GameSettings.Changed -= OnSettingsChanged;
            Loc.LanguageChanged -= OnLanguageChanged;
            Loc.DeviceChanged -= OnLanguageChanged;
        }

        /// <summary>Construit l'interface (une fois). Appelé à l'éveil et par les captures d'éditeur.</summary>
        public void Build()
        {
            if (_built) return;
            _built = true;
            EnsureEventSystem();
            // Abonnements en fin de construction : GameSettings.Load peut changer la langue (événement) avant que l'interface existe.
            AudioListener.volume = Mathf.Clamp01(GameSettings.MasterVolume);

            var canvasGo = new GameObject("Interface titre");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)canvasGo.transform;

            // Fond : la vallée (image fixe) ; sans image, un fond uni sombre.
            var bgRect = UiKit.Obj(_root, "Fond", Mid, Mid, Vector2.zero, Vector2.zero);
            UiKit.Stretch(bgRect);
            _bg = bgRect.gameObject.AddComponent<RawImage>();
            _bg.raycastTarget = false;
            var tex = BrandArt.Montage((float)Screen.width / Mathf.Max(1, Screen.height));
            bool montage = tex != null;
            if (!montage) tex = LoadBackground();
            _bg.texture = tex;
            _bg.color = tex != null ? Color.white : new Color(0.1f, 0.14f, 0.17f, 1f);
            FitBackground();
            var veil = UiKit.Box(_root, "Voile", new Color(UiTheme.Scrim.r, UiTheme.Scrim.g, UiTheme.Scrim.b, montage ? VeilAlpha : FallbackVeil), Mid, Mid, Vector2.zero, Vector2.zero, UiKit.Pixel);
            UiKit.Stretch(veil.rectTransform);
            veil.raycastTarget = false;

            var main = UiKit.Obj(_root, "Accueil", Mid, Mid, Vector2.zero, Vector2.zero);
            UiKit.Stretch(main);
            _mainGroup = main.gameObject.AddComponent<CanvasGroup>();

            // Bloc 4 : le logo horizontal de la charte (symbole, nom, slogan ; zone de protection comprise) remplace le texte « Ch'Mickair ».
            var logoTex = BrandArt.Logo;
            if (logoTex != null)
            {
                var logoRect = UiKit.Obj(main, "Logo", TL, TL, V(ColX - 36f, 36f), new Vector2(LogoW, LogoW / BrandArt.LogoAspect));
                var logoImg = logoRect.gameObject.AddComponent<RawImage>();
                logoImg.texture = logoTex;
                logoImg.raycastTarget = false;
            }
            else
            {
                var logo = UiKit.Label(main, "Logo", "Ch'Mickair", LogoSize, UiTheme.Accent, TextAlignmentOptions.MidlineLeft, TL, TL, V(ColX - 4f, 110f), new Vector2(1100f, 150f));
                logo.raycastTarget = false;
            }
            // Sous-titre : taille « Corps » du thème, en gris clair, sous le logo (plus de filet : le slogan est dans le logo).
            var sub = UiKit.Label(main, "Sous-titre", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL,
                                  V(ColX, 262f), new Vector2(1000f, 36f));
            _texts.Add((sub, "LOAD_SUBTITLE"));

            // Fond opaque derrière la colonne de boutons (v21) : « Quitter » reste lisible sur la vallée, quelle que soit la lumière.
            var colImg = UiKit.Box(main, "FondColonne", new Color(0.03f, 0.04f, 0.05f, 0.9f), TL, TL, V(ColX - 24f, BtnY - 22f),
                      new Vector2(BtnW + 48f, 5f * BtnH + 4f * BtnGap + 44f), UiKit.Rounded);
            colImg.raycastTarget = false;
            _colBox = colImg.rectTransform;

            float y = BtnY;
            _continue = UiKit.Button(main, "", UiTheme.Size(TextSize.Body), TL, TL, V(ColX, y), new Vector2(BtnW, ContH), OnContinue, TextAlignmentOptions.MidlineLeft);
            // v24 : libellé principal « Continuer » en haut, sous-ligne « nom · lieu · pièces » en plus petit, en bas.
            _continueText = _continue.GetComponentInChildren<TextMeshProUGUI>();
            var mainRt = (RectTransform)_continueText.transform;
            mainRt.anchorMin = new Vector2(0f, 1f);
            mainRt.anchorMax = new Vector2(1f, 1f);
            mainRt.pivot = new Vector2(0f, 1f);
            UiKit.Resize(mainRt, new Vector2(0f, 38f));
            UiKit.Move(mainRt, new Vector2(0f, -10f));
            // Recette du 23/12/2026 : le bouton principal se distingue (titre de la charte, plus grand et gras).
            UiKit.Fixed(_continueText, UiTheme.Size(TextSize.Heading));
            _continueText.fontStyle = FontStyles.Bold;
            _continueSub = UiKit.Label(_continue.transform, "Sous-ligne", "", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                                       TL, TL, new Vector2(12f, 0f), new Vector2(BtnW - 24f, 28f));
            _continueSub.rectTransform.anchorMin = new Vector2(0f, 0f);
            _continueSub.rectTransform.anchorMax = new Vector2(1f, 0f);
            _continueSub.rectTransform.pivot = new Vector2(0f, 0f);
            UiKit.Resize(_continueSub.rectTransform, new Vector2(-24f, 28f));
            UiKit.Move(_continueSub.rectTransform, new Vector2(12f, 8f));
            _continueSub.raycastTarget = false;
            UiKit.Shrinkable(_continueSub, 0.7f);   // se réduit jusqu'à 70 % pour tenir (noms et lieux longs, 150 %)
            y += ContH + BtnGap;
            _newGame = MenuButton(main, "TITLE_NEW", y, OnNewGame);
            _newGameText = _newGame.GetComponentInChildren<TextMeshProUGUI>();
            y += BtnH + BtnGap;
            _settings = MenuButton(main, "TITLE_SETTINGS", y, () => ShowDialog(TitleDialog.Settings, _settings)); y += BtnH + BtnGap;
            _credits = MenuButton(main, "TITLE_CREDITS", y, () => ShowDialog(TitleDialog.Credits, _credits)); y += BtnH + BtnGap;
            _quit = MenuButton(main, "TITLE_QUIT", y, () => ShowDialog(TitleDialog.Quit, _quit));
            Widgets.Style(_quit, Role.Danger);

            // Langue : trois boutons en haut à droite (FR, EN, ES) ; le choisi est doré.
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                _lang[i] = UiKit.Button(main, Loc.Names[i], UiTheme.Size(TextSize.Caption), new Vector2(1f, 1f), new Vector2(0f, 1f),
                                        new Vector2(-600f + i * 156f, -40f), new Vector2(148f, 40f), () => GameSettings.SetLanguage(idx));
                // V33-LISIBILITE : la langue choisie porte une coche (la couleur dorée n'est plus seule à le dire).
                var tick = Widgets.Icon(_lang[i].transform, IconKind.Check, UiTheme.Ink, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(14f, 14f));
                tick.name = "Coche";
                tick.raycastTarget = false;
            }

            _version = UiKit.Label(main, "Version", "", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TextAlignmentOptions.MidlineRight,
                                   new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-140f, 28f), new Vector2(600f, 24f));
            _help = UiKit.Label(main, "Aide", "", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TextAlignmentOptions.MidlineLeft,
                                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(ColX, 28f), new Vector2(900f, 24f));

            BuildQuit();
            BuildRestart();
            BuildSettings();
            BuildCredits();
            BuildPilot();

            // Fondu d'ouverture, par-dessus tout (noir → vallée).
            var fadeRect = UiKit.Obj(_root, "Fondu", Mid, Mid, Vector2.zero, Vector2.zero);
            UiKit.Stretch(fadeRect);
            _fade = fadeRect.gameObject.AddComponent<Image>();
            _fade.color = Color.black;
            _fade.raycastTarget = false;
            SetFade(_fadeA);

            Refresh();
            Select(FirstColumn());
            GameSettings.Changed += OnSettingsChanged;
            Loc.LanguageChanged += OnLanguageChanged;
            Loc.DeviceChanged += OnLanguageChanged;   // v33-2 : libellés de touches selon le dernier périphérique
            UiKit.SnapTree(_root);
        }

        // ------------------------------------------------------------------
        // Textes et états
        // ------------------------------------------------------------------

        /// <summary>Met à jour les textes, la progression (Continuer), la colonne de navigation et la langue choisie.</summary>
        public void Refresh()
        {
            if (!_built) return;
            RefreshTexts();
            bool progress = HasProgress;
            // v22 : sans progression, « Continuer » n'apparaît pas (ni grisé) : les autres boutons remontent d'une case.
            _continue.gameObject.SetActive(progress);
            // v24 : la colonne se recale sur la hauteur réelle de chaque ligne (« Continuer » est plus haut) ; le fond suit.
            float y = BtnY;
            if (progress) { UiKit.Move((RectTransform)_continue.transform, V(ColX, y)); y += ContH + BtnGap; }
            foreach (var b in new[] { _newGame, _settings, _credits, _quit })
            {
                UiKit.Move(((RectTransform)b.transform), V(ColX, y));
                y += BtnH + BtnGap;
            }
            float rows = (progress ? ContH + BtnGap : 0f) + 4f * BtnH + 3f * BtnGap;
            UiKit.Resize(_colBox, new Vector2(BtnW + 48f, rows + 44f));
            UiKit.SetText(_continueText, Loc.Get("TITLE_CONTINUE"));
            UiKit.SetText(_continueSub, progress ? ContinueSub() : "");
            // v21 : avec une progression, le bouton propose de recommencer (archivage) ; sans, c'est une nouvelle partie.
            // Lot 10 : le bouton principal (Role.Primary) est « Continuer », ou « Jouer » sans progression ; les autres sont normaux.
            UiKit.SetText(_newGameText, Loc.Get(progress ? "TITLE_RESTART" : "UI5_TITLE_PLAY"));
            Widgets.Style(_continue, progress ? Role.Primary : Role.Normal);
            Widgets.Style(_newGame, progress ? Role.Normal : Role.Primary);
            _column.Clear();
            if (progress) _column.Add(_continue);
            _column.Add(_newGame);
            _column.Add(_settings);
            _column.Add(_credits);
            _column.Add(_quit);
            int li = Loc.LangIndex;
            UiKit.Column(_column, _lang[li]);
            for (int i = 0; i < _lang.Length; i++)
            {
                UiKit.Link(_lang[i], null, _column[0], i > 0 ? _lang[i - 1] : null, i < _lang.Length - 1 ? _lang[i + 1] : null);
                bool on = i == li;
                Widgets.ToggleStyle(_lang[i], on);
                var tick = _lang[i].transform.Find("Coche");
                if (tick != null) tick.gameObject.SetActive(on);
                var label = _lang[i].GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.margin = on ? new Vector4(26f, 0f, 0f, 0f) : Vector4.zero;   // la coche ne touche plus le nom
                if (label != null) label.color = on ? UiTheme.Ink : UiTheme.TextPrimary;   // encre sur l'or (contraste), blanc sur l'ardoise
            }
            UiKit.SetText(_version, Loc.F("TITLE_VERSION", Application.version, BuildDate));
            RefreshHelp();
        }

        void RefreshTexts()
        {
            foreach (var (text, key) in _texts) UiKit.SetText(text, Loc.Get(key));
            _pilot?.Retranslate(Loc.Get);
            if (_setQuality != null) _setQuality.SetOptions(QualityNames(), GameSettings.QualityMode);
            if (_setLang != null) _setLang.SetOptions(Loc.Names, Loc.LangIndex);
        }

        void RefreshHelp() => UiKit.SetText(_help, Loc.Get(_padMode ? "TITLE_HELP_PAD" : "TITLE_HELP_KEY"));

        /// <summary>Sous-ligne de « Continuer » (v24) : « <nom> · <lieu court> · N pièces » (lieu : dernière position à pied ;
        /// pièces au singulier pour une seule). Le libellé « Continuer » est au-dessus, sur sa propre ligne.</summary>
        static string ContinueSub()
        {
            var parts = new List<string>();
            string name = PlayerInventory.Shared.PilotName;
            if (!string.IsNullOrEmpty(name)) parts.Add(name);
            if (ResumePoint.TryRead(PlayerInventory.Shared, out var spot)) parts.Add(ShortPlaceName(spot));
            int coins = PlayerInventory.Shared.Coins;
            parts.Add(coins == 1 ? Loc.Get("TITLE_COIN_ONE") : Loc.F("TITLE_COINS", coins));
            return string.Join(" · ", parts);
        }

        static string PlaceName(ResumePoint.Spot spot)
        {
            if (!string.IsNullOrEmpty(spot.Poi)) return Loc.PlaceName(spot.Poi, spot.Poi);
            return Loc.PlaceName(ValleyBootstrap.RegionDirName, "Vallée du Mickair");
        }

        /// <summary>Nom court du lieu (v24) : le nom sans sa précision après « · » (« Atterrissage du Soaring · manche à air »
        /// devient « Atterrissage du Soaring »).</summary>
        static string ShortPlaceName(ResumePoint.Spot spot) => Loc.ShortName(PlaceName(spot));

        static string[] QualityNames()
        {
            var names = new string[GameSettings.QualityKeys.Length];
            for (int i = 0; i < names.Length; i++) names[i] = Capitalize(Loc.Get(GameSettings.QualityKeys[i]));
            return names;
        }

        static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();

        static string Pct(float v) => Mathf.RoundToInt(v * 100f).ToString(CultureInfo.InvariantCulture) + " %";

        // ------------------------------------------------------------------
        // Transition et fondu
        // ------------------------------------------------------------------

        /// <summary>Fondu (0 = vallée visible, 1 = noir). Les captures s'en servent pour la transition.</summary>
        public void SetFade(float alpha)
        {
            _fadeA = Mathf.Clamp01(alpha);
            if (_fade != null) _fade.color = new Color(0f, 0f, 0f, _fadeA);
        }

        /// <summary>Quitte l'écran titre pour la scène suivante : fondu vers le noir, musique coupée, puis « Chargement ».
        /// Le choix est remis à la Vallée (StartIntent).</summary>
        void Leave(StartIntent.Kind kind)
        {
            if (_leaving) return;
            _leaving = true;
            _leaveT = 0f;
            StartIntent.Next = kind;
            _mainGroup.interactable = false;
            _mainGroup.blocksRaycasts = false;
            _music?.FadeOut(LoadAfterS);
            _theme?.FadeOut(LoadAfterS);
        }

        // ------------------------------------------------------------------
        // Boucle (image par image) : fondu, clavier, manette, focus
        // ------------------------------------------------------------------

        /// <summary>Une image : fondu d'ouverture ou de sortie, Échap / B, focus clavier et manette.</summary>
        public void Frame(float dt)
        {
            if (!_built) return;
            if (_leaving)
            {
                _leaveT += dt;
                SetFade(_leaveT / FadeOutS);
                if (_leaveT >= LoadAfterS)
                {
                    enabled = false;
                    SceneManager.LoadScene(NextScene);
                }
                return;
            }
            if (_fadeA > 0f) SetFade(_fadeA - dt / FadeInS);
            FitBackground();
            // Volume général relu à chaque image : la Vallée quittée remet le volume d'écoute à 1 à sa destruction.
            AudioListener.volume = Mathf.Clamp01(GameSettings.MasterVolume);

            bool pad = Gamepad.current != null;
            if (pad != _padMode)
            {
                _padMode = pad;
                RefreshHelp();
            }
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            if (UiKit.Picker.AnyOpen && kb != null && kb.escapeKey.wasPressedThisFrame && UiKit.Picker.ConsumeCancel()) return;   // Échap ferme d'abord la liste
            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame && !VirtualKeyboard.Busy);   // v33-2 : B efface au clavier à l'écran
            if (back)
            {
                if (_open != TitleDialog.None) CloseDialog();
                else ShowDialog(TitleDialog.Quit, _quit);
            }
            UpdateInputMode();
            UiKit.FocusFrame.SyncAll();
            var es = UiKit.Events;
            if (es != null && es.currentSelectedGameObject == null && _open == TitleDialog.None) Select(FirstColumn());
        }

        // ------------------------------------------------------------------
        // Actions des boutons
        // ------------------------------------------------------------------

        void OnContinue()
        {
            if (HasProgress) Leave(StartIntent.Kind.Continue);
        }

        void OnNewGame()
        {
            if (HasProgress) ShowDialog(TitleDialog.Restart, _newGame);
            else
            {
                _pilotRestart = false;
                ShowDialog(TitleDialog.Pilot, _newGame);
            }
        }

        /// <summary>« Oui, archiver et recommencer » : on choisit d'abord le pilote ; l'archivage se fait à « Commencer ».</summary>
        void ConfirmRestart()
        {
            _pilotRestart = true;
            ShowDialog(TitleDialog.Pilot, _restartYes);
        }

        /// <summary>« Commencer » sur l'écran « Ton pilote » : archivage si l'on recommence, puis nom et sexe écrits dans la
        /// progression (une nouvelle sauvegarde), et la partie commence.</summary>
        void OnPilotConfirmed()
        {
            try
            {
                if (_pilotRestart) PlayerInventory.Restart();
                var inv = PlayerInventory.Shared;
                inv.PilotName = _pilot.Name;
                inv.PilotSex = _pilot.Sex;
                PlayerInventory.Save();
            }
            catch (Exception e)
            {
                _pilot.ShowError(Loc.F("SAVE_WRITE_FAILED", e.Message));
                return;
            }
            CloseDialog(false);
            Leave(StartIntent.Kind.NewGame);
        }

        /// <summary>Écran « Ton pilote » (v22) : construit une fois, ouvert avec le nom et le sexe en cours.</summary>
        void BuildPilot()
        {
            var root = MakeDialog("Dialogue pilote", null, 760f, 560f, out var p);
            _dialogs[(int)TitleDialog.Pilot] = root;
            _pilot = new PilotCreation(p, Loc.Get, () => CloseDialog());
            _pilot.Confirmed += OnPilotConfirmed;
        }

        // ------------------------------------------------------------------
        // Dialogues
        // ------------------------------------------------------------------

        /// <summary>Ouvre un dialogue ; le bouton `returnTo` reçoit le focus à sa fermeture. `None` ferme celui qui est ouvert.</summary>
        public void ShowDialog(TitleDialog d, Button returnTo = null)
        {
            if (!_built) return;
            CloseDialog(false);
            if (d == TitleDialog.None) return;
            _open = d;
            _returnTo = returnTo;
            if (d == TitleDialog.Settings) RefreshSettings();
            if (d == TitleDialog.Restart) SetRestartText();
            if (d == TitleDialog.Pilot)
            {
                var cur = PlayerInventory.Shared;
                _pilot.Open(cur.PilotSex, cur.PilotName);
            }
            var root = _dialogs[(int)d];
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            _mainGroup.interactable = false;
            _mainGroup.blocksRaycasts = false;
            Select(FirstOf(d));
            UiKit.SnapTree(_root);
        }

        /// <summary>Ferme le dialogue ouvert (Non, Fermer, Échap, B) et rend le focus au bouton d'origine.</summary>
        void CloseDialog(bool refocus = true)
        {
            if (_open == TitleDialog.None) return;
            if (_open == TitleDialog.Pilot) _pilot.Close();
            _dialogs[(int)_open].gameObject.SetActive(false);
            _open = TitleDialog.None;
            _mainGroup.interactable = true;
            _mainGroup.blocksRaycasts = true;
            if (refocus) Select(_returnTo != null && _returnTo.interactable ? _returnTo : FirstColumn());
            _returnTo = null;
        }

        Selectable FirstOf(TitleDialog d)
        {
            switch (d)
            {
                case TitleDialog.Settings: return _setLang.Button;
                case TitleDialog.Credits: return _creditsClose;
                case TitleDialog.Quit: return _quitNo;
                case TitleDialog.Restart: return _restartNo;
                case TitleDialog.Pilot: return _pilot.Man;
            }
            return null;
        }

        Selectable FirstColumn() => _column.Count > 0 ? _column[0] : _newGame;

        void SetRestartText()
        {
            var s = SaveFile.Summarize(PlayerInventory.Shared);
            UiKit.SetText(_restartText, Loc.F("SAVE_ASK_RESTART", ChMickair.Sim.TextFormat.Coins(s.Coins, Loc.Get), ChMickair.Sim.TextFormat.Plural(s.Articles, Loc.Get, "ITEM_ONE", "ITEM_MANY"), ChMickair.Sim.TextFormat.Plural(s.Licences, Loc.Get, "CERT_ONE", "CERT_MANY")));
        }

        /// <summary>Quitter : « Quitter le jeu ? », Non par défaut.</summary>
        void BuildQuit()
        {
            var root = MakeDialog("Dialogue quitter", "TITLE_QUIT", 520f, 210f, out var p);
            _dialogs[(int)TitleDialog.Quit] = root;
            var q = UiKit.Label(p, "Question", "", UiTheme.Size(TextSize.Heading), UiTheme.TextPrimary, TextAlignmentOptions.Center, TL, TL, V(0f, 64f), new Vector2(520f, 32f));
            _texts.Add((q, "MENU_QUIT_ASK"));
            _quitNo = DialogButton(p, "MENU_NO", 40f, 130f, 200f, false, () => CloseDialog());
            _quitYes = DialogButton(p, "MENU_YES", 520f - 40f - 200f, 130f, 200f, true, () => Application.Quit());
            UiKit.LinkSide(_quitNo, _quitYes);
        }

        /// <summary>Recommencer : ce qui sera archivé (pièces, articles, brevets) ; Non par défaut.</summary>
        void BuildRestart()
        {
            var root = MakeDialog("Dialogue recommencer", "TITLE_RESTART", 680f, 316f, out var p);
            _dialogs[(int)TitleDialog.Restart] = root;
            _restartText = Widgets.Paragraph(p, "Question", TextSize.Body, TL, TL, V(40f, 84f), 600f);
            _restartNo = DialogButton(p, "MENU_NO", 40f, 238f, 180f, false, () => CloseDialog());
            _restartYes = DialogButton(p, "SAVE_YES_RESTART", 680f - 40f - 340f, 238f, 340f, true, ConfirmRestart);
            UiKit.LinkSide(_restartNo, _restartYes);
        }

        /// <summary>Réglages : langue, qualité, volumes et sensibilité (mêmes réglages que le menu de jeu).</summary>
        void BuildSettings()
        {
            var root = MakeDialog("Dialogue réglages", "TITLE_SETTINGS", 700f, 600f, out var p);
            _dialogs[(int)TitleDialog.Settings] = root;

            float y = 96f;
            Row(p, "MENU_LANGUAGE", y);
            _setLang = new UiKit.Picker(p, TL, TL, V(300f, y + 10f), 360f, Loc.Names, Loc.LangIndex, i => GameSettings.SetLanguage(i));
            y += RowH;
            Row(p, "STAT_QUALITY", y);
            _setQuality = new UiKit.Picker(p, TL, TL, V(300f, y + 10f), 360f, QualityNames(), GameSettings.QualityMode, i => GameSettings.SetQuality(i));
            y += RowH;
            Row(p, "MENU_VOL_MASTER", y);
            _masterValue = ValueLabel(p, y);
            _setMaster = UiKit.Slider(p, TL, new Vector2(0f, 0.5f), V(300f, y + 26f), new Vector2(240f, 22f), GameSettings.MasterVolume,
                                      v => { GameSettings.SetMasterVolume(v); RefreshSettingValues(); });
            y += RowH;
            Row(p, "MENU_VOL_AMBIENCE", y);
            _ambienceValue = ValueLabel(p, y);
            _setAmbience = UiKit.Slider(p, TL, new Vector2(0f, 0.5f), V(300f, y + 26f), new Vector2(240f, 22f), GameSettings.AmbienceVolume,
                                        v => { GameSettings.SetAmbienceVolume(v); RefreshSettingValues(); });
            y += RowH;
            Row(p, "MENU_SENSITIVITY", y);
            _sensValue = ValueLabel(p, y);
            _setSens = UiKit.Slider(p, TL, new Vector2(0f, 0.5f), V(300f, y + 26f), new Vector2(240f, 22f), (GameSettings.LookSensitivity - 0.5f) / 1.5f,
                                    v => { GameSettings.SetLookSensitivity(0.5f + v * 1.5f); RefreshSettingValues(); });
            y += RowH;

            // Taille du texte (v20) : 100, 125 ou 150 %, toute l'interface suit.
            Row(p, "MENU_TEXT_SIZE", y);
            _setTextSize = new UiKit.Picker(p, TL, TL, V(300f, y + 10f), 360f, new[] { "100 %", "125 %", "150 %" }, GameSettings.TextScaleIndex, i => GameSettings.SetTextScaleIndex(i));
            y += RowH;

            var note = Widgets.Paragraph(p, "Note", TextSize.Caption, TL, TL, V(40f, y + 8f), 620f, UiTheme.TextMuted);
            _texts.Add((note, "TITLE_NOTE_SETTINGS"));
            _settingsClose = DialogButton(p, "TITLE_CLOSE", (700f - 200f) / 2f, 540f, 200f, false, () => CloseDialog());
            UiKit.Column(new List<Selectable> { _setLang.Button, _setQuality.Button, _setMaster, _setAmbience, _setSens, _setTextSize.Button, _settingsClose }, null);
            RefreshSettings();
        }

        /// <summary>Crédits : sources des assets et du moteur, équipe ; une ligne par rubrique.</summary>
        void BuildCredits()
        {
            var root = MakeDialog("Dialogue crédits", "TITLE_CREDITS", 720f, 600f, out var p);
            _dialogs[(int)TitleDialog.Credits] = root;
            string[][] rows =
            {
                new[] { "CREDITS_H_TEAM", "CREDITS_V_TEAM" },
                new[] { "CREDITS_H_ENGINE", "CREDITS_V_ENGINE" },
                new[] { "CREDITS_H_UI", "CREDITS_V_UI" },
                new[] { "CREDITS_H_FONT", "CREDITS_V_FONT" },
                new[] { "CREDITS_H_TEX", "CREDITS_V_TEX" },
                new[] { "CREDITS_H_GROUND", "CREDITS_V_GROUND" },
                new[] { "CREDITS_H_SOUND", "CREDITS_V_SOUND" },
            };
            float y = 84f;
            foreach (var r in rows)
            {
                UiKit.Box(p, "Carte", UiTheme.Inset, TL, TL, V(24f, y), new Vector2(672f, 54f));
                var h = UiKit.Label(p, "Rubrique", "", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TextAlignmentOptions.MidlineLeft, TL, TL, V(40f, y + 13f), new Vector2(230f, 26f));
                _texts.Add((h, r[0]));
                var v = Widgets.Paragraph(p, "Valeur", TextSize.Body, TL, TL, V(290f, y + 8f), 390f);
                _texts.Add((v, r[1]));
                y += RowH;
            }
            _creditsClose = DialogButton(p, "TITLE_CLOSE", (720f - 200f) / 2f, 530f, 200f, false, () => CloseDialog());
        }

        void RefreshSettings()
        {
            if (_setLang == null) return;
            _setLang.SetOptions(Loc.Names, Loc.LangIndex);
            _setQuality.SetOptions(QualityNames(), GameSettings.QualityMode);
            _setTextSize.SetOptions(new[] { "100 %", "125 %", "150 %" }, GameSettings.TextScaleIndex);
            RefreshSettingValues();
        }

        void RefreshSettingValues()
        {
            if (_setMaster == null) return;
            _setMaster.Set(GameSettings.MasterVolume);
            UiKit.SetText(_masterValue, Pct(GameSettings.MasterVolume));
            _setAmbience.Set(GameSettings.AmbienceVolume);
            UiKit.SetText(_ambienceValue, Pct(GameSettings.AmbienceVolume));
            _setSens.Set((GameSettings.LookSensitivity - 0.5f) / 1.5f);
            UiKit.SetText(_sensValue, Pct(GameSettings.LookSensitivity));
        }

        void OnSettingsChanged()
        {
            AudioListener.volume = Mathf.Clamp01(GameSettings.MasterVolume);
            RefreshSettingValues();
        }

        void OnLanguageChanged()
        {
            if (!_built || _continue == null) return;
            Refresh();
            if (_open == TitleDialog.Restart) SetRestartText();
        }

        // ------------------------------------------------------------------
        // Outils de mise en page
        // ------------------------------------------------------------------

        static Vector2 V(float x, float y) => new Vector2(x, -y);

        /// <summary>Dialogue plein écran au style du kit (v32) : voile, panneau sombre du thème (Widgets.Panel) et, si `titleKey`,
        /// titre doré relu au changement de langue. Les éléments se placent en haut à gauche du panneau.</summary>
        RectTransform MakeDialog(string name, string titleKey, float w, float h, out RectTransform panel)
        {
            var root = UiKit.Obj(_root, name, Mid, Mid, Vector2.zero, Vector2.zero);
            UiKit.Stretch(root);
            var scrim = UiKit.Box(root, "Voile", new Color(0.01f, 0.02f, 0.03f, 0.82f), TL, TL, Vector2.zero, Vector2.zero, UiKit.Pixel);
            UiKit.Stretch(scrim.rectTransform);
            scrim.raycastTarget = true;
            var img = Widgets.Panel(root, "Dialogue", Mid, Mid, Vector2.zero, new Vector2(w, h), null, titleKey != null ? Loc.Get(titleKey) : null);
            panel = img.rectTransform;
            if (titleKey != null)
            {
                var title = img.transform.Find("Titre");
                if (title != null) _texts.Add((title.GetComponent<TextMeshProUGUI>(), titleKey));
            }
            root.gameObject.SetActive(false);
            return root;
        }

        Button MenuButton(RectTransform parent, string key, float y, Action onClick)
        {
            var b = UiKit.Button(parent, "", UiTheme.Size(TextSize.Body), TL, TL, V(ColX, y), new Vector2(BtnW, BtnH), onClick, TextAlignmentOptions.MidlineLeft);
            Widgets.Style(b, Role.Normal);
            _texts.Add((b.GetComponentInChildren<TextMeshProUGUI>(), key));
            return b;
        }

        Button DialogButton(RectTransform parent, string key, float x, float y, float w, bool danger, Action onClick)
        {
            var b = Widgets.Button(parent, "", danger ? Role.Danger : Role.Normal, TL, TL, V(x, y), new Vector2(w, 46f), onClick, TextSize.Body);
            var dl = b.GetComponentInChildren<TextMeshProUGUI>();
            dl.margin = new Vector4(10f, 0f, 10f, 0f);
            UiKit.Shrinkable(dl, 0.7f);   // v24 : « Oui, archiver et recommencer » tient dans le bouton à 125-150 %
            _texts.Add((dl, key));
            return b;
        }

        /// <summary>Ligne de réglage : fond de carte et libellé à gauche (la commande se pose à droite, x = 300).</summary>
        void Row(RectTransform p, string key, float y)
        {
            UiKit.Box(p, "Carte", UiTheme.Inset, TL, TL, V(24f, y), new Vector2(652f, 52f));
            var t = UiKit.Label(p, "Libellé", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL, V(40f, y + 13f), new Vector2(250f, 26f));
            UiKit.Shrinkable(t, 0.8f);   // v24 : libellé de réglage qui tient dans sa case (toutes langues)
            _texts.Add((t, key));
        }

        static TextMeshProUGUI ValueLabel(RectTransform p, float y) =>
            UiKit.Label(p, "Valeur", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineRight, TL, TL, V(552f, y + 13f), new Vector2(100f, 26f));   // v24 : place pour « 100 % » à 150 %

        // ------------------------------------------------------------------
        // Fond, focus, système d'événements
        // ------------------------------------------------------------------

        static Texture2D LoadBackground()
        {
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, BackgroundFile);
                if (!File.Exists(path)) return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path))) return null;
                tex.wrapMode = TextureWrapMode.Clamp;
                return tex;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ch'Mickair] fond de l'écran titre illisible : " + e.Message);
                return null;
            }
        }

        /// <summary>Image en plein cadre sans déformation (recadrée sur le côté ou en haut-bas) ; recalculée au changement de fenêtre.</summary>
        void FitBackground()
        {
            if (_bg == null || _bg.texture == null) return;
            // Cadre réel de l'image (fenêtre, ou taille de la capture), pas Screen : il fait foi pour le recadrage.
            var frame = _bg.rectTransform.rect;
            int w = Mathf.RoundToInt(frame.width), h = Mathf.RoundToInt(frame.height);
            if (w < 2 || h < 2) { w = Mathf.Max(1, Screen.width); h = Mathf.Max(1, Screen.height); }
            if (w == _fitW && h == _fitH) return;
            _fitW = w;
            _fitH = h;
            FitBackgroundTo((float)w / h);
        }

        /// <summary>Recadre le fond pour un écran de rapport largeur / hauteur `screen` (essais et captures : taille imposée).</summary>
        public void FitBackgroundTo(float screen)
        {
            if (_bg == null || _bg.texture == null) return;
            float img = (float)_bg.texture.width / _bg.texture.height;
            var size = screen > img ? new Vector2(1f, img / screen) : new Vector2(screen / img, 1f);
            // Écran moins large que l'image (16:10) : on rogne le côté menu, jamais la voile à droite.
            _bg.uvRect = new Rect(1f - size.x, (1f - size.y) / 2f, size.x, size.y);
        }

        void Select(Selectable s)
        {
            var es = UiKit.Events;
            if (es != null && s != null && s.interactable && s.gameObject.activeInHierarchy) es.SetSelectedGameObject(s.gameObject);
        }

        /// <summary>Souris, clavier ou manette : le cadre de focus n'apparaît qu'avec le clavier ou la manette.</summary>
        static void UpdateInputMode()
        {
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 0.5f))
                UiKit.KeyboardNav = false;
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) UiKit.KeyboardNav = true;
            var pad = Gamepad.current;
            if (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame
                                || pad.dpad.right.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame))
                UiKit.KeyboardNav = true;
        }

        static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }
    }
}
