using System;
using ChMickair.Game.Audio;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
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

        /// <summary>Clé du rôle affiché sous le nom (v33) : Bruno, Flavie et Elena ont un rôle propre à la version.</summary>
        static string RoleKey(string npc)
        {
            switch (npc)
            {
                case "gardien": return "V33R_GUARDIAN_ROLE";
                case "bruno": return "V33P_ROLE_BRUNO";
                case "flavie": return "V33P_ROLE_FLAVIE";
                case "elena": return "V33P_ROLE_ELENA";
                case "aubin": return "V33Q_ROLE";   // v33 (V33-ENIGMES) : ermite conteur
                default: return "NPC_ROLE_" + npc.ToUpperInvariant();
            }
        }
        readonly RectTransform _options;
        /// <summary>v33 (V33-ENIGMES) : « Proposer une réponse » : une saisie de code et « Valider », sous les options.</summary>
        readonly RectTransform _answer;
        readonly TMP_InputField _answerField;
        string _npc = "";

        public HikeFlyDialog(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _panel = ui.Panel("Dialogue", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), 784f, 8f, 16);   // au-dessus de la ligne d'aide
            // Kit (phase 2, lot 8) : panneau sombre du kit, nom du personnage en titre doré, réponse et options au style du kit.
            _panel.GetComponent<Image>().color = UiTheme.Panel;
            _name = HikeFlyUi.Text(_panel, "", UiTheme.Size(TextSize.Heading), UiTheme.Accent);
            _text = HikeFlyUi.Paragraph(_panel, "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary);
            _options = HikeFlyUi.Column(_panel, "Options", UiTheme.Space.Tight);
            // v33 : rappel des touches du périphérique actif (clavier ou manette), mis à jour au changement de périphérique.
            _hint = HikeFlyUi.Paragraph(_panel, "", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted);
            // v33 : saisie de la réponse d'une énigme (même champ que Réglages, même code : SecretCodes via le jeu).
            _answer = HikeFlyUi.Column(_panel, "Reponse", UiTheme.Space.Tight);
            _answerField = PilotCreation.MakeNameField(_answer, Vector2.zero, new Vector2(560f, 44f), Loc.Get("V33Q_ANSWER_PLACEHOLDER"));
            var fieldLe = _answerField.gameObject.AddComponent<LayoutElement>();
            fieldLe.minHeight = 44f; fieldLe.preferredHeight = 44f; fieldLe.flexibleWidth = 1f;
            _answerField.onSubmit.AddListener(_ => SubmitAnswer());
            HikeFlyUi.MakeButton(_answer, Loc.Get("V33Q_ANSWER_OK"), SubmitAnswer, UiTheme.Size(TextSize.Body), UiTheme.TargetMin + 4f, TextAlignmentOptions.Center);
            _answer.gameObject.SetActive(false);
            UpdateHint();
            Loc.LanguageChanged += UpdateHint;
            Loc.DeviceChanged += UpdateHint;   // v33-2 : les touches suivent le dernier périphérique
            _panel.gameObject.SetActive(false);
        }

        readonly TextMeshProUGUI _hint;

        /// <summary>v33 : « ↑↓ : choisir · Entrée : valider · Échap : au revoir » au clavier ; stick, A et B à la manette.</summary>
        void UpdateHint() => _hint.text = Loc.Get("V33K_DIALOG_HINT");

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on) => _panel.gameObject.SetActive(on);

        /// <summary>Focus clavier / manette sur la première option (la fenêtre doit être ouverte).</summary>
        public void FocusFirst() => HikeFlyUi.FocusFirst(_options);

        /// <summary>Ouvre la conversation : phrase d'accueil selon l'avancement.</summary>
        public void Open(string npc)
        {
            _npc = npc;
            _answer.gameObject.SetActive(false);   // v33 : une nouvelle conversation ferme la saisie de réponse
            _text.text = _game.Text(_game.GreetingKey(npc));
            Refresh();
            UiKit.SnapTree(_panel);
        }

        /// <summary>Scène déchargée : plus d'abonnement statique vers des textes détruits.</summary>
        public void Dispose() => Loc.LanguageChanged -= UpdateHint;

        /// <summary>Recalcule le nom, les options et les libellés (langue, achat effectué).</summary>
        public void Refresh()
        {
            if (_npc == "") return;
            _name.text = HikeFlyGame.NpcName(_npc) + " · " + Loc.Get(RoleKey(_npc));
            HikeFlyUi.Clear(_options);
            foreach (var o in _game.Options(_npc))
            {
                string label = Loc.Get(o.Key);
                if (!string.IsNullOrEmpty(o.Arg))
                    label = Loc.Format(label, HikeFlyGame.ItemName(o.Arg), ItemCatalog.Get(o.Arg).Price ?? 0);
                string action = o.Action;
                // Kit : chaque option est un bouton du kit (rôle Normal) ; « Au revoir » reste discret (Ghost).
                var b = HikeFlyUi.MakeButton(_options, label, () => Perform(action), UiTheme.Size(TextSize.Body), UiTheme.TargetMin + 4f, TextAlignmentOptions.MidlineLeft);
                Widgets.Style(b, Role.Normal);
            }
            var bye = HikeFlyUi.MakeButton(_options, Loc.Get("NPC_BYE"), () => _game.CloseWindow(), UiTheme.Size(TextSize.Body), UiTheme.TargetMin + 4f, TextAlignmentOptions.MidlineLeft);
            Widgets.Style(bye, Role.Ghost);
            // Clavier et manette : le focus reste dans la liste (flèches, Entrée) ; à la souris, il ne gêne pas.
            if (_panel.gameObject.activeInHierarchy) HikeFlyUi.FocusFirst(_options);
        }

        /// <summary>Ouvre la saisie de la réponse (v33) : le champ prend le focus (clavier ou clavier à l'écran de la manette).</summary>
        void OpenAnswer()
        {
            _answer.gameObject.SetActive(true);
            _answerField.text = "";
            _text.text = Loc.Get("V33Q_ANSWER_ASK");
            HikeFlyUi.Focus(_answerField.gameObject);
        }

        /// <summary>« Valider » de la réponse (v33) : le code est donné au jeu (EnterSecretCode, comme dans Réglages). Une bonne
        /// réponse à une énigme renvoie à Aubin pour la récompense ; un code déjà trouvé ou inconnu le dit.</summary>
        void SubmitAnswer()
        {
            if (!_answer.gameObject.activeSelf) return;
            var r = _game.EnterSecretCode(_answerField.text);
            switch (r)
            {
                case SecretCodeResult.Unknown: _text.text = Loc.Get("SECRET_CODE_UNKNOWN"); _game.Cue(UiSound.Deny); break;
                case SecretCodeResult.CodeUsed:
                case SecretCodeResult.AlreadyUsed: _text.text = Loc.Get("SECRET_CODE_ALREADY"); break;
                default:
                    // Code accepté : le jeu affiche déjà son message ; ici, la suite avec Aubin.
                    _text.text = Loc.Get(IsRiddleCode(r) ? "V33Q_ANSWER_RIGHT" : "SECRET_CODE_UNKNOWN");
                    break;
            }
            _answer.gameObject.SetActive(false);
            _answerField.text = "";
            Refresh();
        }

        /// <summary>Le résultat est-il un code d'énigme (Aubin la suite) ? Les codes sans énigme ne sont pas concernés.</summary>
        static bool IsRiddleCode(SecretCodeResult r) => r == SecretCodeResult.Bicycle || r == SecretCodeResult.Coins || r == SecretCodeResult.Rainbow
                                                        || r == SecretCodeResult.Character || r == SecretCodeResult.Bus;

        /// <summary>Applique une option (achat, échange, quête) et affiche la réponse du personnage.</summary>
        public void Perform(string action)
        {
            if (action == ChMickair.Sim.Npcs.ShopAction)
            {
                _game.OpenShop();   // la boutique a sa propre fenêtre
                return;
            }
            // v33 (V33-ENIGMES) : « Proposer une réponse » ouvre la saisie ; rien n'est appliqué tant que « Valider » n'est pas pressé.
            if (action == ChMickair.Sim.RiddleRules.ActionAnswer)
            {
                OpenAnswer();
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
