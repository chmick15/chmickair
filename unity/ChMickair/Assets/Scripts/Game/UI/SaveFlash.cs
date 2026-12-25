using ChMickair.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Indicateur discret de sauvegarde (v19, recommandation 2) : « Sauvegardé » dans le coin bas droit pendant 1 s après
// chaque écriture réussie de progress.json (PlayerInventory.Saved). Pas de son, pas de fenêtre : il ne gêne pas le vol.
namespace ChMickair.Game.UI
{
    public sealed class SaveFlash : MonoBehaviour
    {
        const float Show = 1f, Fade = 0.3f;
        const float Margin = 18f;

        TextMeshProUGUI _text;
        RectTransform _row;
        CanvasGroup _group;
        float _t = -1f;
        float _show = Show;
        static SaveFlash _current;
        /// <summary>Indicateur courant (contrôle des chevauchements, PlayHud) ; nul hors scène de jeu.</summary>
        public static SaveFlash Current => _current;
        /// <summary>Cadre de la confirmation (v25) : bas, entre les barres et le GPS.</summary>
        public RectTransform Row => _row;   // v22 : la sauvegarde manuelle y écrit sa confirmation (ShowMessage)

        /// <summary>Crée l'indicateur (une seule fois par scène).</summary>
        public static SaveFlash Create()
        {
            var go = new GameObject("SaveFlash");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            var flash = go.AddComponent<SaveFlash>();
            flash.Build(canvas.transform);
            _current = flash;
            return flash;
        }

        void Build(Transform parent)
        {
            // v25 : bas, entre les barres du vol (x 1016) et le GPS (x 1210) : ne recouvre plus le GPS à pied.
            var row = UiKit.Obj(parent, "Sauvegarde", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1030f, 6f), new Vector2(170f, 26f));
            _row = row;
            _group = row.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            // Lot 10 : bulle du kit (fond de panneau, plein cadre, suit la largeur du texte), point vert, texte du corps.
            var bg = UiKit.Box(row, "Fond", UiTheme.Panel, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero, UiKit.Rounded);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            UiKit.Box(row, "Point", UiTheme.ToneSuccess, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(8f, 8f), UiKit.Pixel);
            _text = UiKit.Label(row, "Texte", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f),
                                new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(150f, 24f), false);
            _text.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
            _group.alpha = 0f;
            gameObject.SetActive(true);
        }

        void OnEnable()
        {
            PlayerInventory.Saved += OnSaved;
        }

        void OnDestroy()
        {
            PlayerInventory.Saved -= OnSaved;
            if (_current == this) _current = null;
        }

        /// <summary>Captures : affiche « Sauvegardé » maintenant.</summary>
        public void ShowNow() => OnSaved();

        void OnSaved() => ShowText(Loc.Get("SAVED_FLASH"), Show);

        /// <summary>Affiche `text` pendant `seconds` (v22 : « Partie sauvegardée à 14:32 » ; la sauvegarde manuelle). La bulle
        /// s'élargit au texte, sans coupure. Sans indicateur (scène sans HUD), rien.</summary>
        public static void ShowMessage(string text, float seconds)
        {
            if (_current != null) _current.ShowText(text, seconds);
        }

        void ShowText(string text, float seconds)
        {
            if (_text == null || _row == null) return;
            _text.text = text;
            // Largeur du texte mesurée sans retour à la ligne, puis la bulle la suit (ancrée à droite, comme avant).
            _text.rectTransform.sizeDelta = new Vector2(600f, 24f);
            _text.ForceMeshUpdate();
            float w = Mathf.Ceil(_text.preferredWidth) + 4f;
            _text.rectTransform.sizeDelta = new Vector2(w, 24f);
            // Message court : à sa place, avant le GPS. Message long : centré en bas et, au besoin, sur plusieurs lignes (il sortait de l'écran).
            float canvasW = ((RectTransform)_row.parent).rect.width;
            float x = 1030f, h = 24f;
            if (x + w + 44f > canvasW - 18f)
            {
                w = Mathf.Min(w, canvasW - 160f);
                h = Mathf.Max(24f, Mathf.Ceil(_text.GetPreferredValues(text, w, 0f).y));
                x = (canvasW - w - 44f) * 0.5f;
            }
            _text.textWrappingMode = h > 24f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            _text.rectTransform.sizeDelta = new Vector2(w, h);
            _row.anchoredPosition = new Vector2(x, 6f);
            _row.sizeDelta = new Vector2(w + 44f, h + 4f);   // point (12 px à gauche) et marge du texte (12 px à droite)
            _show = Mathf.Max(seconds, Show);
            _t = 0f;
            _group.alpha = 1f;   // visible tout de suite ; le fondu suit dans Update
        }

        void Update()
        {
            if (_t < 0f || _group == null) return;
            _t += Time.unscaledDeltaTime;
            float a = _t < _show ? 1f : Mathf.Clamp01(1f - (_t - _show) / Fade);
            _group.alpha = a;
            if (_t >= _show + Fade)
            {
                _t = -1f;
                _group.alpha = 0f;
            }
        }
    }
}
