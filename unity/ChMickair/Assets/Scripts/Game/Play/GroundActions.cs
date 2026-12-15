using System;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Menu « Au sol » (v14, retours client) : après un posé raté ou un crash, le menu s'ouvre seul ; Tab (ou Y à la manette)
// l'ouvre à tout moment au sol. Il propose, selon l'état de la voile et du pilote (GroundMenu, Sim/Flight/RecoveryGuide.cs),
// dans l'ordre des étapes :
//   1. Se relever : le pilote couché se relève dès qu'il est immobile, voile affalée (même à l'envers) ;
//   2. Remettre la voile : la voile se retourne seule (3 s), sans frein tenu ;
//   3. Repartir (gonfler) : pilote debout, voile à plat et bien placée, et du vent ou une pente ;
//      ou Ranger la voile : une fois le pilote debout.
// Les lignes impossibles sont grisées, avec la raison pour la ligne choisie. Navigation : flèches ou stick (haut / bas),
// Entrée ou A pour valider, Échap ou B pour fermer, clic à la souris. Le menu fait pause (comme les autres menus).
// Un seul panneau à la fois : tant que ce menu est ouvert, le guide des étapes (PlayHud) se masque.
namespace ChMickair.Game.Play
{
    public sealed class GroundActions
    {
        const int Slots = 4;
        const float PanelW = 540f, PanelH = 452f;
        // Lot UI-2 : lignes en cartes du kit (icône, libellé), raison d'un choix impossible en Légende sous la ligne.
        const float RowH = 48f, RowGap = 8f, RowStep = RowH + RowGap, RowsTop = 80f, ReasonLineH = 24f, ReasonCharsPerLine = 52f;

        /// <summary>Déclenché quand le joueur valide une ligne : l'action est exécutée par ValleyBootstrap.</summary>
        readonly Action<GroundAction> _choose;
        GameObject _canvasGo;
        RectTransform _panel;
        readonly Button[] _buttons = new Button[Slots];
        readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[Slots];
        readonly GroundItem[] _items = new GroundItem[Slots];
        int _count, _sel;
        // Pastille « Conseillé » de chaque ligne et UNE seule raison pour les lignes grisées (retours client 2026-12-14).
        readonly TextMeshProUGUI[] _badges = new TextMeshProUGUI[Slots];
        TextMeshProUGUI _reason;
        // v23 : « Fermer » est la dernière case du cycle ↑↓ (indice _count) ; Entrée ou clic le ferment.
        Button _close;
        Paraglider _pg;
        bool _open, _autoDone;

        /// <summary>Vrai tant que le menu est ouvert (il met le jeu en pause et prend les touches de navigation).</summary>
        public bool IsOpen => _open;

        public GroundActions(Action<GroundAction> choose)
        {
            _choose = choose;
            Build();
        }

        void Build()
        {
            _canvasGo = new GameObject("MenuAuSol");
            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)_canvasGo.transform;

            // Bas de l'écran, au centre : la voile (au-dessus du pilote) reste visible. Hauteur selon le nombre de lignes (Refresh).
            // Panneau du kit, titré (or) ; chaque ligne est une carte avec une icône selon le geste.
            // Sans le filet de Widgets.Panel : la hauteur change avec les lignes (le filet resterait à l'ancienne taille).
            _panel = UiKit.Box(root, "Panneau", UiTheme.Panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f),
                               new Vector2(PanelW, PanelH)).rectTransform;
            Widgets.Text(_panel, "Titre", Loc.Get("GA_TITLE"), TextSize.Heading, UiKit.TopLeft, UiKit.TopLeft, new Vector2(UiTheme.Space.Default, -UiTheme.Space.Default),
                         new Vector2(PanelW - 2f * UiTheme.Space.Default, 32f), TextAlignmentOptions.MidlineLeft, UiTheme.Accent);
            UiKit.Box(_panel, "Filet d'accent", UiTheme.Accent, UiKit.TopLeft, UiKit.TopLeft, new Vector2(UiTheme.Space.Default, -(UiTheme.Space.Default + 32f + UiTheme.Space.Tight)),
                      new Vector2(PanelW - 2f * UiTheme.Space.Default, 2f), UiKit.Pixel);
            for (int i = 0; i < Slots; i++)
            {
                int slot = i;
                // Valeur " " : réserve la pastille « Conseillé » à droite (affichée sur la ligne recommandée seulement).
                var b = Widgets.ListCard(_panel, "", null, " ", IconKind.Arrow, UiTheme.Accent, false, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                         new Vector2(0f, -RowsTop - RowStep * i), new Vector2(PanelW - 48f, RowH), () => Choose(slot));
                _buttons[i] = b;
                // Le titre est le texte « Titre » de la carte (à droite de l'icône) : le « Texte » du bouton, en dessous, reste vide.
                // Avant, on écrivait dans « Texte » (marge 12 px) et le chevron recouvrait la première lettre.
                _labels[i] = b.transform.Find("Titre").GetComponent<TextMeshProUGUI>();
                _badges[i] = b.transform.Find("Valeur").GetComponent<TextMeshProUGUI>();
            }
            // Une seule ligne d'explication pour tout le menu, sous les lignes (position et hauteur dans Refresh).
            _reason = Widgets.Paragraph(_panel, "Raison", TextSize.Caption, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                        new Vector2(0f, -RowsTop), PanelW - 2f * UiTheme.Space.Section, UiTheme.TextSecondary);
            _reason.gameObject.SetActive(false);
            Widgets.Text(_panel, "Aide", Loc.Get("GA_HINT"), TextSize.Caption, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f),
                         new Vector2(PanelW - 32f, 22f), TextAlignmentOptions.Center);
            _close = Widgets.Button(_panel, Loc.Get("GA_CLOSE"), Role.Ghost, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                                    new Vector2(0f, 18f), new Vector2(PanelW - 48f, 40f), () => Close());
            _canvasGo.SetActive(false);
        }

        /// <summary>Pilote au sol : ouvre le menu s'il a des lignes, sinon le ferme ; à chaque image.
        /// S'ouvre seul une fois par épisode (crash, posé raté, posé à remettre) ; Échap le ferme sans le rouvrir.</summary>
        public void Update(Paraglider pg)
        {
            int count = GroundMenu.Items(pg).Count;
            if (count == 0)
            {
                _autoDone = false;
                if (_open) Close();
                return;
            }
            if (_open) { Refresh(pg); return; }
            if (!_autoDone && GroundMenu.AutoOpens(pg))
            {
                _autoDone = true;
                Open(pg);
            }
        }

        /// <summary>Tab / Y : ouvre le menu s'il a des lignes au sol, ou le ferme.</summary>
        public void Toggle(Paraglider pg)
        {
            if (_open) { Close(); return; }
            if (GroundMenu.Items(pg).Count > 0) Open(pg);
        }

        public void Open(Paraglider pg)
        {
            _open = true;
            _sel = 0;
            _canvasGo.SetActive(true);
            Refresh(pg);
        }

        /// <summary>Une autre modale passe devant (bilan de vol, résultat, moniteur) : le menu se ferme et pourra se rouvrir seul ensuite.</summary>
        public void Suspend()
        {
            _autoDone = false;
            Close();
        }

        public void Close()
        {
            _open = false;
            _canvasGo.SetActive(false);
        }

        /// <summary>Navigation clavier et manette (une image) : haut / bas choisissent, Entrée ou A valident, Échap ou B ferment.</summary>
        public void Handle(PlayInput input)
        {
            if (!_open) return;
            if (input.MenuCancelPressed || input.GroundMenuPressed) { Close(); return; }
            // v23 : le cadre et le fond doré du focus s'affichent dès qu'on navigue au clavier ou à la manette.
            if (input.MenuUpPressed || input.MenuDownPressed || input.MenuAcceptPressed) UiKit.KeyboardNav = true;
            if (input.MenuUpPressed) Move(-1);
            if (input.MenuDownPressed) Move(1);
            if (input.MenuAcceptPressed) Accept();
        }

        void Refresh(Paraglider pg)
        {
            _pg = pg;
            var items = GroundMenu.Items(pg);
            _count = Math.Min(items.Count, Slots);
            // Lignes empilées (grille de 8 px), la recommandée marquée ; une seule raison sous la dernière ligne.
            int reco = GroundMenu.Recommended(items);
            for (int i = 0; i < Slots; i++)
            {
                bool shown = i < _count;
                _buttons[i].gameObject.SetActive(shown);
                if (!shown) continue;
                _items[i] = items[i];
                UiKit.SetText(_labels[i], Loc.Get(LabelKey(items[i].Action)));
                UiKit.SetText(_badges[i], i == reco ? Loc.Get("GA_NEXT") : "");
                UiKit.SetInteractable(_buttons[i], items[i].Enabled);
                // Couleur du texte : pas pendant le focus (le texte y est sombre sur fond doré, v23).
                var fl = _buttons[i].GetComponent<UiKit.FocusLabel>();
                if (fl == null || !fl.IsOn) _labels[i].color = items[i].Enabled ? UiTheme.TextPrimary : UiTheme.TextMuted;
            }
            float y = RowsTop + Mathf.Max(_count, 1) * RowStep;
            string whyKey = GroundMenu.SingleReasonKey(pg, items);
            _reason.gameObject.SetActive(whyKey != null);
            if (whyKey != null)
            {
                string why = Loc.Get(whyKey);
                int lines = Mathf.Clamp(Mathf.CeilToInt(why.Length / ReasonCharsPerLine), 1, 3);
                UiKit.SetText(_reason, why);
                var rr = (RectTransform)_reason.transform;
                rr.anchoredPosition = new Vector2(0f, -y);
                rr.sizeDelta = new Vector2(PanelW - 2f * UiTheme.Space.Section, lines * ReasonLineH);
                y += lines * ReasonLineH + UiTheme.Space.Tight;
            }
            // Hauteur du panneau selon les lignes et la raison (pas de vide) ; aide et bouton Fermer en bas.
            _panel.sizeDelta = new Vector2(PanelW, y + 112f);
            if (_count == 0) return;
            // Sélection : la première ligne possible si la sélection courante n'est plus valable (_count = « Fermer »).
            if (_sel > _count || (_sel < _count && !_items[_sel].Enabled)) _sel = FirstEnabled();
            ShowSelection();
        }

        int FirstEnabled()
        {
            for (int i = 0; i < _count; i++) if (_items[i].Enabled) return i;
            return 0;
        }

        /// <summary>Monte (−1) ou descend (+1) la sélection parmi les lignes possibles, avec retour en boucle.</summary>
        void Move(int dir)
        {
            if (_count == 0) return;
            int n = _count + 1;   // lignes possibles, puis « Fermer »
            for (int k = 1; k <= n; k++)
            {
                int i = ((_sel + dir * k) % n + n) % n;
                if (i < _count && !_items[i].Enabled) continue;
                _sel = i;
                break;
            }
            ShowSelection();
        }

        /// <summary>Focus de la ligne choisie (fond doré, texte sombre, cadre : même rendu que partout, v23).
        /// La raison d'une ligne grisée est déjà affichée sous elle (Refresh).</summary>
        void ShowSelection()
        {
            for (int i = 0; i < _count; i++)
                UiKit.SetFocus(_buttons[i], i == _sel);
            UiKit.SetFocus(_close, _sel == _count);
            UiKit.FocusFrame.SyncAll();   // le cadre suit tout de suite (aussi hors image de jeu)
        }

        void Accept()
        {
            if (_sel == _count) { Close(); return; }
            if (_count == 0 || !_items[_sel].Enabled) return;
            Choose(_sel);
        }

        void Choose(int slot)
        {
            if (slot < 0 || slot >= _count || !_items[slot].Enabled) return;
            _sel = slot;
            var action = _items[slot].Action;
            Close();
            _choose?.Invoke(action);
        }

        static string LabelKey(GroundAction a)
        {
            switch (a)
            {
                case GroundAction.Righting: return "GA_RIGHT";
                case GroundAction.StandUp: return "GA_STAND";
                case GroundAction.Pack: return "GA_PACK";
                case GroundAction.Rescue: return "GA_RESCUE";
                default: return "GA_RELAUNCH";
            }
        }
    }
}
