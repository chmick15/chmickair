using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Écran de chargement (v19) : fond sobre, titre, « Chargement de la vallée… », barre de progression et une astuce tirée
// au hasard. Affiché par la scène « Chargement » (LoadingScreen) dès la première image ; il survit au chargement de la
// scène « Vallee » (DontDestroyOnLoad) : la Vallée, une fois construite (ValleyBootstrap.Awake), appelle Hide, et l'écran
// se dissipe en fondu. Sans scène « Chargement » (lancement direct de la Vallée dans l'éditeur), rien ne s'affiche.
namespace ChMickair.Game.UI
{
    public sealed class LoadingVeil : MonoBehaviour
    {
        /// <summary>Nombre d'astuces (clés LOAD_TIP_1 … LOAD_TIP_n dans strings.csv).</summary>
        public const int TipCount = 12;
        const float FadeS = 0.5f;          // durée du fondu vers le jeu
        const float MaxLifeS = 25f;        // filet de sécurité : l'écran se retire seul si la Vallée ne le fait pas
        const float BarW = 420f;
        static readonly Color Head = new Color(1f, 0.9f, 0.62f, 1f);
        static readonly Color Bg = new Color(0.02f, 0.03f, 0.04f, 1f);

        static LoadingVeil _instance;
        CanvasGroup _group;
        RectTransform _fill;
        TextMeshProUGUI _loading;
        float _target, _life, _fadeT = -1f;

        /// <summary>Vrai tant que l'écran est affiché (ou en fondu).</summary>
        public static bool IsShown => _instance != null;

        /// <summary>Affiche l'écran (une seule fois ; il persiste entre les scènes). `caption` (v26) remplace « Chargement de la
        /// vallée… » : le nom de l'épreuve à préparer.</summary>
        public static void Show(string caption = null)
        {
            if (_instance != null) return;
            var go = new GameObject("EcranChargement");
            if (Application.isPlaying) DontDestroyOnLoad(go);   // hors jeu (captures d'éditeur) : pas de DontDestroyOnLoad
            _instance = go.AddComponent<LoadingVeil>();
            _instance.Build();
            if (!string.IsNullOrEmpty(caption) && _instance._loading != null) _instance._loading.text = caption;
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
            if (_fill != null) _fill.sizeDelta = new Vector2(BarW * p, 4f);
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

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10000;   // au-dessus de tout (menus, HUD de la Vallée)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)transform;

            var bg = UiKit.Box(root, "Fond", Bg, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, UiKit.Pixel);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;

            var mid = new Vector2(0.5f, 0.5f);
            var title = UiKit.Label(root, "Titre", Loc.Get("TITLE"), 72f, Head, TextAlignmentOptions.Center,
                                    mid, mid, new Vector2(0f, 90f), new Vector2(900f, 96f));
            title.raycastTarget = false;
            var sub = UiKit.Label(root, "Sous-titre", Loc.Get("LOAD_SUBTITLE"), 20f, UiKit.Muted, TextAlignmentOptions.Center,
                                  mid, mid, new Vector2(0f, 26f), new Vector2(900f, 28f));
            sub.raycastTarget = false;

            _loading = UiKit.Label(root, "Chargement", Loc.Get("LOADING"), 22f, UiKit.Soft, TextAlignmentOptions.Center,
                                   mid, mid, new Vector2(0f, -40f), new Vector2(900f, 30f));
            _loading.raycastTarget = false;

            // Barre centrée ; la progression part du bord gauche (pivot à gauche) et s'allonge.
            var track = UiKit.Box(root, "Barre", new Color(1f, 1f, 1f, 0.12f), mid, mid, new Vector2(0f, -84f), new Vector2(BarW, 4f), UiKit.Pixel);
            track.raycastTarget = false;
            var fill = UiKit.Box(root, "Progression", UiKit.Gold, mid, new Vector2(0f, 0.5f), new Vector2(-BarW / 2f, -84f), new Vector2(0f, 4f), UiKit.Pixel);
            fill.raycastTarget = false;
            _fill = fill.rectTransform;

            int tip = Random.Range(1, TipCount + 1);
            var astuce = UiKit.Label(root, "Astuce", Loc.Get("LOAD_TIP_" + tip), 18f, UiKit.Muted, TextAlignmentOptions.Center,
                                     mid, mid, new Vector2(0f, -190f), new Vector2(1000f, 60f));
            astuce.raycastTarget = false;
        }

        void Update()
        {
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
