using System;
using ChMickair.Game.Glider;
using ChMickair.Game.Shop;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Écran « Ton pilote » (v22) : choix Homme / Femme (aperçu 3D du pilote debout, comme la boutique) et saisie du nom
// (16 caractères au plus, nom par défaut « Pilote »). Ouvert par l'écran titre à une nouvelle partie (ou à « Recommencer »,
// après confirmation). Panneau construit dans le dialogue de l'écran titre (TitleScreen.MakeDialog).
// Le nom et le sexe sont écrits dans la progression par TitleScreen (PlayerInventory.Save) seulement à « Commencer » :
// Retour ne change rien. Le clavier tape dans le champ (Entrée ou Tab valide le champ) ; le focus suit la manette.
namespace ChMickair.Game.UI
{
    public sealed class PilotCreation
    {
        static readonly Vector2 TL = UiKit.TopLeft;
        static readonly Vector3 StageOrigin = new Vector3(600f, -4000f, 0f);   // aperçu hors de la vallée, comme le menu
        const int StageW = 440, StageH = 520;
        const int NameLimit = PilotProfile.MaxNameLength;

        readonly Button _man, _woman, _start, _back;
        readonly TMP_InputField _name;
        readonly TextMeshProUGUI _manText, _womanText, _startText, _backText, _hint, _error;
        readonly RawImage _preview;
        readonly GearPreview _stage;
        readonly RectTransform _panel;
        PilotSex _sex = PilotSex.Man;
        bool _shown;

        /// <summary>Textes fixes à traduire (clé, cible) : rafraîchis au changement de langue.</summary>
        public readonly TextMeshProUGUI Title, SexLabel, NameLabel;

        /// <summary>Appelé à « Commencer ».</summary>
        public event Action Confirmed;
        /// <summary>Appelé à « Retour ».</summary>
        public event Action Cancelled;

        /// <summary>Panneau construit dans `panel` (taille 760 × 560 du dialogue).</summary>
        public PilotCreation(RectTransform panel, Func<string, string> tr, Action back)
        {
            _panel = panel;
            // Lot 10 : panneau du kit (fond sombre translucide), titre doré, libellés et boutons du kit.
            var frame = panel.GetComponent<Image>();
            if (frame != null) frame.color = UiTheme.Panel;
            Title = UiKit.Label(panel, "Titre", tr("TITLE_PILOT"), UiTheme.Size(TextSize.Title), UiTheme.Accent, TextAlignmentOptions.Center, TL, TL, new Vector2(0f, -22f), new Vector2(760f, 36f));

            // Aperçu 3D à gauche (glisser pour tourner, molette pour zoomer).
            _stage = GearPreview.Get("pilote", StageOrigin, StageW, StageH, null);
            _preview = GearPreviewInput.Create(panel, _stage, "Apercu pilote");
            var pr = (RectTransform)_preview.transform;
            UiKit.Place(pr, TL, TL, new Vector2(40f, -76f), new Vector2(300f, 380f));

            // Colonne de droite : sexe, nom.
            float x = 384f;
            SexLabel = UiKit.Label(panel, "Sexe", tr("PILOT_SEX"), UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL, new Vector2(x, -86f), new Vector2(340f, 26f));
            _man = UiKit.Button(panel, "", UiTheme.Size(TextSize.Body), TL, TL, new Vector2(x, -124f), new Vector2(164f, 48f), () => SetSex(PilotSex.Man), TextAlignmentOptions.Center);
            _manText = _man.GetComponentInChildren<TextMeshProUGUI>();
            _manText.text = tr("PILOT_MAN");
            _woman = UiKit.Button(panel, "", UiTheme.Size(TextSize.Body), TL, TL, new Vector2(x + 176f, -124f), new Vector2(164f, 48f), () => SetSex(PilotSex.Woman), TextAlignmentOptions.Center);
            _womanText = _woman.GetComponentInChildren<TextMeshProUGUI>();
            _womanText.text = tr("PILOT_WOMAN");

            NameLabel = UiKit.Label(panel, "NomLibelle", tr("PILOT_NAME"), UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL, new Vector2(x, -206f), new Vector2(340f, 26f));
            _name = MakeNameField(panel, new Vector2(x, -240f), new Vector2(340f, 50f), tr("PILOT_NAME_PLACEHOLDER"));
            _hint = UiKit.Paragraph(panel, "Conseil", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TL, TL, new Vector2(x, -302f), 340f);
            _hint.text = tr("PILOT_NAME_HINT");
            _error = UiKit.Paragraph(panel, "Erreur", UiTheme.Size(TextSize.Caption), UiTheme.ToneAlert, TL, TL, new Vector2(x, -372f), 340f);
            _error.text = "";

            // Boutons du bas.
            _back = UiKit.Button(panel, "", UiTheme.Size(TextSize.Body), TL, TL, new Vector2(40f, -(560f - 40f - 46f)), new Vector2(180f, 46f), back ?? Cancel, TextAlignmentOptions.Center);
            Widgets.Style(_back, Role.Normal);
            _backText = _back.GetComponentInChildren<TextMeshProUGUI>();
            _backText.text = tr("PILOT_BACK");
            _start = UiKit.Button(panel, "", UiTheme.Size(TextSize.Body), TL, TL, new Vector2(760f - 40f - 260f, -(560f - 40f - 46f)), new Vector2(260f, 46f), () => Confirmed?.Invoke(), TextAlignmentOptions.Center);
            Widgets.Style(_start, Role.Primary);
            _startText = _start.GetComponentInChildren<TextMeshProUGUI>();
            _startText.text = tr("PILOT_START");
            UiKit.LinkSide(_back, _start);
            SetSex(PilotSex.Man, false);
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Champ du nom (une ligne, 16 caractères au plus, indice en italique) : partagé avec les Réglages.</summary>
        public static TMP_InputField MakeNameField(RectTransform parent, Vector2 pos, Vector2 size, string placeholder)
        {
            var go = new GameObject("Nom", typeof(RectTransform), typeof(Image), typeof(KitInputField));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            UiKit.Place(rt, TL, TL, pos, size);
            var bg = go.GetComponent<Image>();
            bg.sprite = UiKit.Rounded;
            bg.type = Image.Type.Sliced;
            Widgets.FieldSkin(bg);   // bloc 3, lot 2 : contour fin Brume 45 % + fond Nuit 80 %
            var zone = UiKit.Obj(rt, "Zone", new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
            UiKit.Stretch(zone);
            zone.offsetMin = new Vector2(14f, 4f);
            zone.offsetMax = new Vector2(-14f, -4f);
            zone.gameObject.AddComponent<RectMask2D>();
            var text = UiKit.Label(zone, "Texte", "", 24f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, TL, TL, Vector2.zero, size);
            UiKit.Stretch(text.rectTransform);
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            var ph = UiKit.Label(zone, "Indice", placeholder, 24f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, Vector2.zero, size);
            UiKit.Stretch(ph.rectTransform);
            ph.fontStyle = FontStyles.Italic;
            ph.enableWordWrapping = false;
            ph.raycastTarget = false;
            var field = go.GetComponent<KitInputField>();
            field.targetGraphic = bg;
            UiKit.FocusFrame.Add(bg, field);   // bloc 3 : cadre de focus (clavier / manette) comme les boutons
            field.textViewport = zone;
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = NameLimit;
            // v25.3 : la sélection au clavier ne lance pas la saisie (Entrée ou clic) : les flèches restent au menu.
            field.shouldActivateOnSelect = false;
            UiKit.RegisterField(field);
            field.contentType = TMP_InputField.ContentType.Standard;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.caretWidth = 2;
            field.caretColor = UiKit.Gold;
            field.selectionColor = new Color(1f, 0.91f, 0.45f, 0.35f);
            return field;
        }

        /// <summary>Sexe choisi : le bouton choisi est doré (état « choisi » du kit), l'aperçu est refait avec cette apparence.</summary>
        void SetSex(PilotSex sex, bool refresh = true)
        {
            _sex = sex;
            bool man = sex == PilotSex.Man;
            Widgets.ToggleStyle(_man, man);
            Widgets.ToggleStyle(_woman, !man);
            if (refresh) ShowPreview();
        }

        /// <summary>Aperçu : pilote debout dans la tenue de départ, avec l'apparence choisie.</summary>
        void ShowPreview()
        {
            if (_stage == null || !_stage.Alive) return;
            // Couleurs et formes portées d'abord : un pilote construit avant elles reste sombre. Puis l'apparence choisie.
            GearLook.Apply(PlayerInventory.Shared);
            PilotRig.SetSex(_sex);
            _stage.Show(GearLook.PreviewLook(PlayerInventory.Shared, null), GearShot.Pilot);
        }

        /// <summary>Ouvre le panneau, avec le sexe et le nom de la progression (ou ceux de départ).</summary>
        public void Open(PilotSex sex, string name)
        {
            _name.text = name ?? "";
            _error.text = "";
            _panel.gameObject.SetActive(true);
            _stage.SetVisible(true);
            SetSex(sex, false);
            ShowPreview();
            _shown = true;
        }

        /// <summary>Ferme le panneau (l'aperçu n'est plus rendu).</summary>
        public void Close()
        {
            if (!_shown) return;
            _shown = false;
            _stage.SetVisible(false);
            _panel.gameObject.SetActive(false);
        }

        void Cancel() => Cancelled?.Invoke();

        /// <summary>Sexe choisi.</summary>
        public PilotSex Sex => _sex;

        /// <summary>Nom saisi, nettoyé (vide : nom par défaut).</summary>
        public string Name => PilotProfile.SanitizeName(_name.text);

        /// <summary>Message d'erreur affiché sous le champ (écriture impossible…) ; vide : rien.</summary>
        public void ShowError(string text) => _error.text = text ?? "";

        /// <summary>Premier élément à recevoir le focus : le champ du nom (clavier) ou le bouton Homme/Femme (manette).</summary>
        public Selectable FirstFocus => _name;

        /// <summary>Boutons de navigation (Homme, Femme, Retour, Commencer), pour le focus.</summary>
        public Selectable Man => _man;
        public Selectable Woman => _woman;
        public Selectable Back => _back;
        public Selectable Start => _start;

        /// <summary>Textes rafraîchis au changement de langue.</summary>
        public void Retranslate(Func<string, string> tr)
        {
            Title.text = tr("TITLE_PILOT");
            SexLabel.text = tr("PILOT_SEX");
            NameLabel.text = tr("PILOT_NAME");
            _manText.text = tr("PILOT_MAN");
            _womanText.text = tr("PILOT_WOMAN");
            _backText.text = tr("PILOT_BACK");
            _startText.text = tr("PILOT_START");
            _hint.text = tr("PILOT_NAME_HINT");
        }

        public bool IsOpen => _shown;
    }
}
