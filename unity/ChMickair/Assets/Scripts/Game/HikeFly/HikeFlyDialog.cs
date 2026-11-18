using System;
using ChMickair.Game.Audio;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Conversation avec un personnage (E près de Lucie, Marcel ou Anna) : nom et rôle, phrase d'accueil,
// options (acheter, échanger, quêtes), réponse, « Au revoir ». Le contenu vient de ChMickair.Sim.Npcs.
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlyDialog
    {
        readonly HikeFlyGame _game;
        readonly RectTransform _panel;
        readonly TextMeshProUGUI _name, _text;
        readonly RectTransform _options;
        string _npc = "";

        public HikeFlyDialog(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _panel = ui.Panel("Dialogue", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), 780f, 10f, 22);   // au-dessus de la ligne d'aide
            _name = HikeFlyUi.Text(_panel, "", 22f, new Color(1f, 0.9f, 0.6f));
            _text = HikeFlyUi.Paragraph(_panel, "", 17f, UiKit.Soft);
            _options = HikeFlyUi.Column(_panel, "Options", 6f);
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on) => _panel.gameObject.SetActive(on);

        /// <summary>Focus clavier / manette sur la première option (la fenêtre doit être ouverte).</summary>
        public void FocusFirst() => HikeFlyUi.FocusFirst(_options);

        /// <summary>Ouvre la conversation : phrase d'accueil selon l'avancement.</summary>
        public void Open(string npc)
        {
            _npc = npc;
            _text.text = _game.Text(_game.GreetingKey(npc));
            Refresh();
        }

        /// <summary>Recalcule le nom, les options et les libellés (langue, achat effectué).</summary>
        public void Refresh()
        {
            if (_npc == "") return;
            _name.text = HikeFlyGame.NpcName(_npc) + " · " + Loc.Get("NPC_ROLE_" + _npc.ToUpperInvariant());
            HikeFlyUi.Clear(_options);
            foreach (var o in _game.Options(_npc))
            {
                string label = Loc.Get(o.Key);
                if (!string.IsNullOrEmpty(o.Arg))
                    label = Loc.Format(label, HikeFlyGame.ItemName(o.Arg), ItemCatalog.Get(o.Arg).Price ?? 0);
                string action = o.Action;
                HikeFlyUi.MakeButton(_options, label, () => Perform(action), 16f, 34f, TextAlignmentOptions.MidlineLeft);
            }
            HikeFlyUi.MakeButton(_options, Loc.Get("NPC_BYE"), () => _game.CloseWindow(), 16f, 34f, TextAlignmentOptions.MidlineLeft);
            // Clavier et manette : le focus reste dans la liste (flèches, Entrée) ; à la souris, il ne gêne pas.
            if (_panel.gameObject.activeInHierarchy) HikeFlyUi.FocusFirst(_options);
        }

        /// <summary>Applique une option (achat, échange, quête) et affiche la réponse du personnage.</summary>
        public void Perform(string action)
        {
            if (action == ChMickair.Sim.Npcs.ShopAction)
            {
                _game.OpenShop();   // la boutique a sa propre fenêtre
                return;
            }
            // Liste des compétitions et palmarès : textes construits côté jeu (traduction), affichés à la place de la réponse.
            if (action == "comp_list" || action == "comp_results")
            {
                _text.text = action == "comp_list" ? ChMickair.Game.Competition.CompetitionInfo.List()
                                                   : ChMickair.Game.Competition.CompetitionInfo.Palmares();
                return;
            }
            var r = _game.Apply(action);
            bool purchase = action.StartsWith("buy", StringComparison.Ordinal) || action.StartsWith("give", StringComparison.Ordinal) ||
                            action == "bell_done";
            if (!r.Ok) _game.Cue(UiSound.Deny);
            else if (purchase) _game.Cue(UiSound.Purchase);
            string msg = _game.Text(r.MessageKey);
            if (!string.IsNullOrEmpty(r.Arg) && msg.Contains("%s"))
                msg = Loc.Format(msg, ItemCatalog.Exists(r.Arg) ? HikeFlyGame.ItemName(r.Arg) : r.Arg);
            _text.text = msg;
            Refresh();
        }
    }
}
