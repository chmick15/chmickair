using ChMickair.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Écran de chargement (v19), habillé au kit (lot 10 de la refonte UI, docs/fr/ui-guide.md) : fond sombre uni, titre et ligne
// du lieu, puis un panneau du kit (Widgets.Panel) avec l'étape en cours, la barre de progression (Widgets.GaugeBar) et un
// conseil précédé d'une icône. Affiché par la scène « Chargement » (LoadingScreen) dès la première image ; il survit au
// chargement de la scène « Vallee » (DontDestroyOnLoad) : la Vallée, une fois construite (ValleyBootstrap.Awake), appelle Hide,
// et l'écran se dissipe en fondu. Sans scène « Chargement » (lancement direct de la Vallée dans l'éditeur), rien ne s'affiche.
namespace ChMickair.Game.UI
{
    public sealed class LoadingVeil : MonoBehaviour
    {
        /// <summary>Nombre d'astuces (clés LOAD_TIP_1 … LOAD_TIP_n dans strings.csv).</summary>
        public const int TipCount = 12;
        const float FadeS = 0.5f;          // durée du fondu vers le jeu
        const float MaxLifeS = 25f;        // filet de sécurité : l'écran se retire seul si la Vallée ne le fait pas
        const float PanelW = 720f, PanelH = 172f;
        const float BarW = 640f;
        const float LogoW = 520f;
        static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        static readonly Vector2 TL = UiKit.TopLeft;

        static LoadingVeil _instance;
        CanvasGroup _group;
        Widgets.Gauge _gauge;
        TextMeshProUGUI _title, _sub, _loading, _tip;
        RawImage _montage;
        GameObject _logo;
        int _fitW = -1, _fitH = -1;
        float _target, _life, _fadeT = -1f;

        /// <summary>Vrai tant que l'écran est affiché (ou en fondu).</summary>
        public static bool IsShown => _instance != null;

        /// <summary>Affiche l'écran (une seule fois ; il persiste entre les scènes). v29 : pour une épreuve, `title` est son nom
        /// (grand titre), `site` la ligne du lieu et `tip` le conseil de la compétition ; sans eux, l'écran de la vallée.</summary>
        public static void Show(string title = null, string site = null, string tip = null)
        {
            if (_instance != null) return;
            var go = new GameObject("EcranChargement");
            if (Application.isPlaying) DontDestroyOnLoad(go);   // hors jeu (captures d'éditeur) : pas de DontDestroyOnLoad
            _instance = go.AddComponent<LoadingVeil>();
            _instance.Build();
            var v = _instance;
            if (!string.IsNullOrEmpty(title) && v._title != null)
            {
                v._title.text = title;
                v._title.gameObject.SetActive(true);
                if (v._logo != null) v._logo.SetActive(false);
            }
            if (!string.IsNullOrEmpty(site) && v._sub != null) v._sub.text = site;
            if (!string.IsNullOrEmpty(tip) && v._tip != null) v._tip.text = tip;
        }

        /// <summary>Libellé de l'étape en cours du chargement (v29) : ce que l'écran est en train de préparer.</summary>
        public static void SetStatus(string text)
        {
            if (_instance != null && _instance._loading != null) _instance._loading.text = text ?? "";
        }

        /// <summary>Progression (0 à 1) de la barre (la barre suit tout de suite : LoadingScreen l'avance déjà en douceur).</summary>
        public static void SetProgress(float p)
        {
            if (_instance != null) _instance.Bar(Mathf.Clamp01(p));
        }

        /// <summary>Retire l'écran tout de suite, sans fondu (captures d'éditeur, où les images ne défilent pas).</summary>
        public static void Discard()
        {
            if (_instance == null) return;
            // Hors jeu, Destroy attend la fin de l'image : DestroyImmediate retire l'écran tout de suite.
            if (Application.isPlaying) Destroy(_instance.gameObject);
            else DestroyImmediate(_instance.gameObject);
            _instance = null;
        }

        void Bar(float p)
        {
            _target = p;
            if (_gauge != null) _gauge.Set(p, Tone.Info);
        }

        /// <summary>La Vallée est prête : fondu vers le jeu. Sans effet si l'écran n'est pas affiché.</summary>
        public static void Hide()
        {
            if (_instance != null && _instance._fadeT < 0f)
            {
                _instance.Bar(1f);
                _instance._fadeT = 0f;
            }
        }

        /// <summary>Position en px de référence (y vers le bas, depuis le coin haut gauche du parent).</summary>
        static Vector2 P(float x, float y) => new Vector2(x, -y);

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10000;   // au-dessus de tout (menus, HUD de la Vallée)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            _group = gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)transform;

            var bgColor = UiTheme.Panel;
            bgColor.a = 1f;   // fond plein (repli sans montage)
            var bg = UiKit.Box(root, "Fond", bgColor, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, UiKit.Pixel);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            // Bloc 4 : même imagerie que l'écran titre (montage pilote + voile + vallée), sous un voile Nuit de plus (texte centré).
            var montage = BrandArt.Montage((float)Screen.width / Mathf.Max(1, Screen.height));
            if (montage != null)
            {
                var m = UiKit.Obj(root, "Montage", Mid, Mid, Vector2.zero, Vector2.zero);
                UiKit.Stretch(m);
                _montage = m.gameObject.AddComponent<RawImage>();
                _montage.texture = montage;
                _montage.raycastTarget = false;
                FitMontage();
                var veil = UiKit.Box(root, "Voile", new Color(UiTheme.Scrim.r, UiTheme.Scrim.g, UiTheme.Scrim.b, 0.5f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, UiKit.Pixel);
                UiKit.Stretch(veil.rectTransform);
                veil.raycastTarget = false;
            }

            // Titre (grand, doré) et ligne du lieu, au-dessus du panneau.
            _title = UiKit.Label(root, "Titre", Loc.Get("TITLE"), UiTheme.Size(TextSize.Display) * 1.5f, UiTheme.Accent, TextAlignmentOptions.Center,
                                 Mid, Mid, new Vector2(0f, 200f), new Vector2(1000f, 80f));
            _title.raycastTarget = false;
            var logoTex = BrandArt.Logo;
            if (logoTex != null)
            {
                // Logo horizontal de la charte à la place du titre texte (une épreuve, qui a son propre titre, garde le texte : voir Show).
                var lr = UiKit.Obj(root, "Logo", Mid, Mid, new Vector2(0f, 250f), new Vector2(LogoW, LogoW / BrandArt.LogoAspect));
                _logo = lr.gameObject;
                var li = lr.gameObject.AddComponent<RawImage>();
                li.texture = logoTex;
                li.raycastTarget = false;
                _title.gameObject.SetActive(false);
            }
            _sub = UiKit.Label(root, "Sous-titre", Loc.Get("LOAD_SUBTITLE"), UiTheme.Size(TextSize.Body), UiTheme.TextSecondary,
                               TextAlignmentOptions.Center, Mid, Mid, new Vector2(0f, 112f), new Vector2(1000f, 30f));
            _sub.raycastTarget = false;

            // Panneau du kit : étape, barre, conseil.
            var panel = Widgets.Panel(root, "Panneau de chargement", Mid, Mid, new Vector2(0f, -10f), new Vector2(PanelW, PanelH));
            var pr = (RectTransform)panel.transform;
            _loading = Widgets.Text(pr, "Chargement", Loc.Get("LOADING"), TextSize.Body, TL, TL, P(0f, 22f), new Vector2(PanelW, 28f),
                                    TextAlignmentOptions.Center, UiTheme.TextPrimary);
            _loading.raycastTarget = false;
            _gauge = Widgets.GaugeBar(pr, "Barre", TL, TL, P((PanelW - BarW) * 0.5f, 66f), new Vector2(BarW, 10f));
            var icon = Widgets.Icon(pr, IconKind.School, UiTheme.Accent, TL, TL, P(40f, 104f), new Vector2(28f, 28f));
            icon.raycastTarget = false;
            int tip = BrandArt.NextTip(TipCount);   // jamais l'une des dernières déjà vues
            _tip = Widgets.Paragraph(pr, "Conseil", TextSize.Body, TL, TL, P(84f, 100f), PanelW - 84f - 40f, UiTheme.TextSecondary);
            UiKit.SetText(_tip, Loc.Get("LOAD_TIP_" + tip));
            _tip.raycastTarget = false;
            Bar(0f);
        }

        /// <summary>Montage en plein cadre sans déformation (recadré) ; recalculé au changement de fenêtre.</summary>
        void FitMontage()
        {
            if (_montage == null || (Screen.width == _fitW && Screen.height == _fitH)) return;
            _fitW = Screen.width; _fitH = Screen.height;
            float screen = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            float img = (float)_montage.texture.width / _montage.texture.height;
            var size = screen > img ? new Vector2(1f, img / screen) : new Vector2(screen / img, 1f);
            _montage.uvRect = new Rect((1f - size.x) / 2f, (1f - size.y) / 2f, size.x, size.y);
        }

        void Update()
        {
            FitMontage();
            float dt = Time.unscaledDeltaTime;
            _life += dt;
            if (_fadeT < 0f && _life > MaxLifeS) Hide();
            if (_loading != null)
            {
                var c = _loading.color;
                c.a = 0.6f + 0.4f * Mathf.Sin(_life * 3f) * 0.5f + 0.2f;   // léger pouls : l'écran n'est pas figé
                _loading.color = c;
            }
            if (_fadeT >= 0f)
            {
                _fadeT += dt;
                _group.alpha = Mathf.Clamp01(1f - _fadeT / FadeS);
                if (_fadeT >= FadeS)
                {
                    _instance = null;
                    Destroy(gameObject);
                }
            }
        }
    }
}
