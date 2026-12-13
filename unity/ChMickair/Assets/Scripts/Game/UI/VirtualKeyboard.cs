using System;
using System.Collections.Generic;
using ChMickair.Game.Play;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Clavier à l'écran (v33, lot V33-COMMANDES-2) : affiché quand un champ de saisie (nom du pilote, code secret) a le focus
// et que la manette est le dernier périphérique utilisé (Loc.PadMode). Au même style que le kit (panneau sombre, accent
// doré) ; grille, curseur et modifications sont dans ChMickair.Sim.Hud (VirtualKeyboardModel, testés hors Unity).
//   Manette : croix ou stick = déplacer (répétition) · A = taper · B = effacer · X = majuscules · Start = valider.
//   Souris : clic sur une touche ; clic en dehors du clavier = fin de saisie.
// Le clavier lit lui-même la manette et la souris (pas le système d'événements) : les menus ne le voient pas. Le champ
// (KitInputField) ignore la validation et la navigation de l'événement système pendant qu'il est ouvert.
namespace ChMickair.Game.UI
{
    public sealed class VirtualKeyboard : MonoBehaviour
    {
        const float PanelW = 1040f, PanelH = 400f;
        const float KeyW = 72f, KeyH = 48f, Gap = 8f;
        const float NavFirstS = 0.38f, NavRepeatS = 0.12f;
        /// <summary>Après une validation, la touche A encore pressée ne doit pas rouvrir le champ (Submit du système).</summary>
        const float CloseGraceS = 0.25f;
        const int OverlayOrder = 900;
        /// <summary>v33-3 : voile derrière le clavier et panneau opaque (gris-bleu très sombre, un peu plus clair que le voile).</summary>
        static readonly Color VeilColor = new Color(0f, 0f, 0f, 0.72f);
        static readonly Color PanelColor = new Color(0.075f, 0.09f, 0.11f, 1f);

        static VirtualKeyboard _instance;

        /// <summary>Vrai tant que le clavier est ouvert : le jeu et les menus ne lisent pas la manette pour autre chose.</summary>
        public static bool Open { get; private set; }

        /// <summary>v33-3 : ouvert, ou fermé par une touche à cette image ou la précédente. L'ordre des Update n'est pas fixé :
        /// sans cela, Start (Valider) lu par le jeu après la fermeture ouvrait ou fermait aussi le menu.</summary>
        public static bool Busy => Open || (_instance != null && Time.frameCount - _instance._closedFrame <= 1);

        sealed class KeyView
        {
            public Image Bg;
            public TextMeshProUGUI Label;
            public RectTransform Rect;
            public int Row, Col;
            public VirtualKey Key;
        }

        readonly List<KeyView> _keys = new List<KeyView>();
        GameObject _root;
        RectTransform _panel;
        TextMeshProUGUI _title, _hint;
        bool _built;

        TMP_InputField _field;
        TMP_InputField _lastField;
        float _closedAt = -10f;
        int _closedFrame = -10;
        VirtualKeyboardModel _model;
        string _original = "";

        // Répétition de la croix / du stick
        int _navCode;
        float _navTimer;

        // ------------------------------------------------------------------ cycle de vie

        /// <summary>Crée le clavier s'il n'existe pas (scène courante). Appelé quand un champ de saisie est créé.</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            new GameObject("Clavier à l'écran").AddComponent<VirtualKeyboard>();
        }

        void Awake()
        {
            _instance = this;
            Open = false;
            Loc.LanguageChanged += Relabel;
        }

        void OnDestroy()
        {
            Loc.LanguageChanged -= Relabel;
            if (_instance == this) _instance = null;
            Open = false;
        }

        void Update() => Tick(Time.unscaledDeltaTime);

        /// <summary>Un pas : suit le champ focus et le dernier périphérique, lit la manette et la souris. Public pour les essais.</summary>
        public void Tick(float dt)
        {
            TrackDevice();
            var focused = UiKit.FocusedField();
            bool wanted = focused != null && Loc.PadMode;
            if (!wanted)
            {
                if (_field != null) Hide(false);
                return;
            }
            if (_field != focused)
            {
                if (_field != null) Hide(false);
                Show(focused);
            }
            Interact(dt);
            RefreshCursor();
        }

        // ------------------------------------------------------------------ aide statique (champs, play)

        /// <summary>Vrai si `field` est le champ ouvert au clavier à l'écran.</summary>
        public static bool Owns(TMP_InputField field) => _instance != null && _instance._field != null && _instance._field == field;

        /// <summary>Vrai si l'événement de validation (Submit) doit être ignoré pour ce champ : clavier ouvert, ou validation
        /// par le clavier à l'instant (la touche A reste pressée).</summary>
        public static bool SwallowsSubmit(TMP_InputField field)
        {
            if (Owns(field)) return true;
            var i = _instance;
            return i != null && i._lastField == field && Time.unscaledTime - i._closedAt < CloseGraceS;
        }

        /// <summary>Vrai si le pointeur de la souris est sur le panneau du clavier (le clic ne doit pas finir la saisie).</summary>
        public static bool PointerOverPanel()
        {
            var i = _instance;
            if (i == null || !Open || i._panel == null) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(i._panel, MousePosition(), null);
        }

        static Vector2 MousePosition()
        {
            var mouse = Mouse.current;
            return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        }

        // ------------------------------------------------------------------ périphérique

        /// <summary>Dernier périphérique : une touche de manette la rend active ; une touche du clavier ou un clic de souris
        /// en dehors du clavier la rend au clavier (libellés et clavier à l'écran suivent).</summary>
        void TrackDevice()
        {
            var pad = Gamepad.current;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (pad != null && PlayInputReader.PadTouched(pad)) Loc.SetPadMode(true);
            else if (kb != null && kb.anyKey.wasPressedThisFrame) Loc.SetPadMode(false);
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverPanel()) Loc.SetPadMode(false);
        }

        // ------------------------------------------------------------------ ouverture et fermeture

        void Show(TMP_InputField field)
        {
            Build();
            _field = field;
            _original = field.text ?? "";
            _model = new VirtualKeyboardModel(VirtualKeyboardModel.LayoutFor(Loc.Code));
            BuildKeys(_model);
            _navCode = 0;
            Open = true;
            _root.SetActive(true);
            Relabel();
            PlaceNear(field);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Ferme le clavier. `byKeys` : la saisie est terminée par une touche (validation, annulation, clic dehors).</summary>
        void Hide(bool byKeys)
        {
            if (byKeys)
            {
                _closedAt = Time.unscaledTime;
                _closedFrame = Time.frameCount;
            }
            _lastField = _field;
            _field = null;
            Open = false;
            if (_root != null) _root.SetActive(false);
        }

        void Commit()
        {
            var f = _field;
            Hide(true);
            if (f == null) return;
            // Comme la touche Entrée : l'événement de validation du champ (code secret), puis fin de saisie (nom du pilote).
            f.onSubmit.Invoke(f.text);
            f.DeactivateInputField();
        }

        void Cancel()
        {
            var f = _field;
            Hide(true);
            if (f == null) return;
            f.text = _original;
            f.DeactivateInputField();
        }

        // ------------------------------------------------------------------ saisie

        void Interact(float dt)
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 p = mouse.position.ReadValue();
                int hit = KeyAt(p);
                if (hit >= 0 && mouse.delta.ReadValue().sqrMagnitude > 0.5f)
                    _model.Select(_keys[hit].Row, _keys[hit].Col);
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (hit >= 0) Press(_keys[hit].Row, _keys[hit].Col);
                    else if (!RectTransformUtility.RectangleContainsScreenPoint(_panel, p, null)
                             && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_field.transform, p, null))
                    {
                        Commit();   // clic en dehors : fin de la saisie, comme un champ ordinaire
                        return;
                    }
                }
            }

            var pad = Gamepad.current;
            if (pad == null) return;
            if (pad.buttonSouth.wasPressedThisFrame) { Tap(); if (_field == null) return; }
            if (pad.buttonEast.wasPressedThisFrame)
            {
                var action = _model.Backspace(_field.text, out var erased);
                Apply(action, erased);
            }
            if (pad.buttonWest.wasPressedThisFrame) { _model.ToggleShift(); Relabel(); }
            if (pad.startButton.wasPressedThisFrame) { Commit(); return; }

            Vector2 d = pad.dpad.ReadValue();
            if (d.sqrMagnitude < 0.25f) d = pad.leftStick.ReadValue();
            int code = 0;
            if (Mathf.Abs(d.x) >= 0.6f && Mathf.Abs(d.x) >= Mathf.Abs(d.y)) code = d.x > 0f ? 1 : 2;
            else if (Mathf.Abs(d.y) >= 0.6f) code = d.y > 0f ? 3 : 4;
            if (code == 0)
            {
                _navCode = 0;
                return;
            }
            if (code != _navCode)
            {
                _navCode = code;
                _navTimer = NavFirstS;
                Move(code);
                return;
            }
            _navTimer -= dt;
            if (_navTimer <= 0f)
            {
                _navTimer = NavRepeatS;
                Move(code);
            }
        }

        void Move(int code)
        {
            switch (code)
            {
                case 1: _model.Move(0, 1); break;
                case 2: _model.Move(0, -1); break;
                case 3: _model.Move(-1, 0); break;   // haut : rangée précédente
                case 4: _model.Move(1, 0); break;
            }
        }

        void Tap() => Press(_model.Row, _model.Col);

        void Press(int row, int col)
        {
            _model.Select(row, col);
            var key = _model.KeyAt(row, col);
            string text = _field.text ?? "";
            var action = _model.Press(key, text, _field.characterLimit, out var result);
            Apply(action, result);
        }

        void Apply(VirtualKeyAction action, string text)
        {
            switch (action)
            {
                case VirtualKeyAction.Insert:
                case VirtualKeyAction.Backspace:
                    if (_field != null && text != _field.text)
                    {
                        _field.text = text;
                        _field.caretPosition = text.Length;
                    }
                    break;
                case VirtualKeyAction.ToggleShift:
                    Relabel();
                    break;
                case VirtualKeyAction.Ok:
                    Commit();
                    break;
                case VirtualKeyAction.Cancel:
                    Cancel();
                    break;
            }
        }

        // ------------------------------------------------------------------ construction et affichage

        void Build()
        {
            if (_built) return;
            _built = true;
            // Canevas dans un objet enfant : désactivé à la fermeture, il ne garde ni affichage ni clics (le raycaster aussi).
            _root = new GameObject("Canevas du clavier", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OverlayOrder;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)_root.transform;

            // v33-3 : voile sombre sur tout l'écran (le menu derrière ne se lit plus à travers le clavier) ; il prend aussi les
            // clics hors du panneau (ils finissent la saisie sans toucher un bouton du menu).
            var veil = UiKit.Box(root, "Voile clavier", VeilColor, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, Vector2.zero, UiKit.Pixel);
            UiKit.Stretch(veil.rectTransform);
            veil.raycastTarget = true;
            // Panneau opaque (pas de transparence), filet fin (comme Widgets.Panel), titre doré et ligne d'aide.
            _panel = UiKit.Box(root, "Panneau clavier", PanelColor, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(PanelW, PanelH)).rectTransform;
            UiKit.Box(root, "Filet clavier", UiTheme.PanelEdge, UiKit.TopLeft, UiKit.TopLeft, new Vector2(-1f, 1f), new Vector2(PanelW + 2f, PanelH + 2f)).rectTransform.SetAsFirstSibling();
            veil.transform.SetAsFirstSibling();   // voile, filet, panneau
            _panel.SetAsLastSibling();
            _title = UiKit.Label(_panel, "Titre", "", 20f, UiTheme.Accent, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                 new Vector2(22f, -14f), new Vector2(400f, 28f));
            _hint = UiKit.Label(_panel, "Aide", "", 15f, UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                new Vector2(22f, -(PanelH - 36f)), new Vector2(PanelW - 44f, 24f));

            _root.SetActive(false);
        }

        /// <summary>Touches de la disposition du moment (AZERTY, QWERTY, QWERTY + ñ) : reconstruites à chaque ouverture.</summary>
        void BuildKeys(VirtualKeyboardModel model)
        {
            foreach (var old in _keys)
                if (old.Bg != null) UnityEngine.Object.DestroyImmediate(old.Bg.gameObject);
            _keys.Clear();
            // Rangées 0 à 3 (chiffres, lettres, « _ » et « - ») centrées ; rangée 4 (commandes) en cinq parts égales.
            for (int r = 0; r < VirtualKeyboardModel.RowCount; r++)
            {
                int n = model.RowLength(r);
                bool commands = r == VirtualKeyboardModel.RowCount - 1;
                float keyW = commands ? (PanelW - 44f - 4f * Gap) / 5f : KeyW;
                float rowW = n * keyW + (n - 1) * Gap;
                float x0 = commands ? 22f : (PanelW - rowW) / 2f;
                float y = -(60f + r * (KeyH + Gap));
                for (int c = 0; c < n; c++)
                {
                    var key = model.KeyAt(r, c);
                    var bg = UiKit.Box(_panel, "Touche " + r + "." + c, UiKit.ButtonIdle, UiKit.TopLeft, UiKit.TopLeft,
                                       new Vector2(x0 + c * (keyW + Gap), y), new Vector2(keyW, KeyH), UiKit.Rounded);
                    var label = UiKit.Label(bg.rectTransform, "Libellé", "", commands ? 17f : 24f, UiKit.Soft, TextAlignmentOptions.Center,
                                            UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(keyW, KeyH), false);
                    UiKit.Stretch(label.rectTransform);
                    label.raycastTarget = false;
                    _keys.Add(new KeyView { Bg = bg, Label = label, Rect = bg.rectTransform, Row = r, Col = c, Key = key });
                }
            }
        }

        /// <summary>Textes du clavier (langue courante) ; relu à l'ouverture et au changement de langue.</summary>
        void Relabel()
        {
            if (!_built) return;
            if (_title != null) _title.text = Loc.Get("V33K2_KB_TITLE");
            if (_hint != null) _hint.text = Loc.Get("V33K2_KB_HINT");
            foreach (var k in _keys)
                k.Label.text = KeyText(k.Key, k.Row, k.Col);
        }

        string KeyText(VirtualKey key, int row, int col)
        {
            if (_model == null) return key.Char == '\0' ? "" : key.Char.ToString();
            switch (key.Kind)
            {
                case VirtualKeyKind.Letter:
                    return _model.CharFor(key).ToString();
                case VirtualKeyKind.Digit:
                case VirtualKeyKind.Symbol:
                    return key.Char.ToString();
                case VirtualKeyKind.Space: return Loc.Get("V33K2_KB_SPACE");
                case VirtualKeyKind.Shift: return Loc.Get("V33K2_KB_SHIFT");
                case VirtualKeyKind.Backspace: return Loc.Get("V33K2_KB_BACK");
                case VirtualKeyKind.Cancel: return Loc.Get("V33K2_KB_CANCEL");
                case VirtualKeyKind.Ok: return Loc.Get("V33K2_KB_OK");
            }
            return "";
        }

        /// <summary>Couleurs : curseur doré (focus du kit), majuscules actives en vert clair, Valider en vert, Annuler plus discret.</summary>
        void RefreshCursor()
        {
            if (_model == null) return;
            foreach (var k in _keys)
            {
                bool cursor = k.Row == _model.Row && k.Col == _model.Col;
                Color bg;
                if (cursor) bg = UiKit.FocusFill;
                else if (k.Key.Kind == VirtualKeyKind.Ok) bg = UiKit.PrimaryIdle;
                else if (k.Key.Kind == VirtualKeyKind.Shift && _model.Upper) bg = UiKit.ButtonHigh;
                else if (k.Key.Kind == VirtualKeyKind.Cancel) bg = UiKit.ButtonPress;
                else bg = UiKit.ButtonIdle;
                k.Bg.color = bg;
                k.Label.color = cursor ? UiKit.Ink : UiKit.Soft;
            }
        }

        /// <summary>En haut ou en bas de l'écran, selon l'endroit où est le champ (le clavier ne masque pas le champ).</summary>
        void PlaceNear(TMP_InputField field)
        {
            var corners = new Vector3[4];
            ((RectTransform)field.transform).GetWorldCorners(corners);
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var c in corners)
            {
                var s = RectTransformUtility.WorldToScreenPoint(null, c);
                minY = Mathf.Min(minY, s.y);
                maxY = Mathf.Max(maxY, s.y);
            }
            bool bottom = (minY + maxY) * 0.5f >= Screen.height * 0.5f;
            var root = (RectTransform)_root.transform;
            Vector2 anchor = bottom ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
            // Panneau centré horizontalement, collé en bas (ou en haut) : anchor x = 0.5.
            anchor.x = 0.5f;
            UiKit.Place(_panel, anchor, anchor, new Vector2(0f, bottom ? 16f : -16f), new Vector2(PanelW, PanelH));
            UiKit.Place((RectTransform)root.Find("Filet clavier"), anchor, anchor, new Vector2(0f, bottom ? 15f : -15f), new Vector2(PanelW + 2f, PanelH + 2f));
        }

        int KeyAt(Vector2 screen)
        {
            for (int i = 0; i < _keys.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(_keys[i].Rect, screen, null)) return i;
            return -1;
        }
    }
}
