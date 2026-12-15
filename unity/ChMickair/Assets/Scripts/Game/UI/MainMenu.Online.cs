using System;
using System.Collections.Generic;
using System.Text;
using ChMickair.Game.Net;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChMickair.Game.UI
{
    // Partie « MainMenu.Online.cs » de MainMenu (chantier 3, étape 6) : l'écran « En ligne », ouvert par le bouton du pied du menu.
    // Dialogue du kit comme le glossaire (voile, panneau, boutons par rôle) ; palette 60 / 30 / 10 (UiTheme) ; textes par Loc ;
    // Échap ou B le referment avant le menu. Trois états :
    //   - hors salle : pseudo (saisi à chaque session, jamais écrit), puis « Créer une salle » (discipline, épreuve, durée, manches, tours,
    //     IA) ou « Rejoindre » (code à 6 caractères) ;
    //   - salle (lobby) : code en grand, six places (pseudo, voile, taille, hôte, prêt), réglages, « Prêt » / « Lancer », « Quitter » ;
    //   - manche : le menu se referme (le HUD de manche prend le relais, OnlineHudView).
    // Tant que Photon Fusion ou l'AppId manquent, « En ligne » (vrai service) est désactivé avec son explication ; la salle locale
    // factice (pilotes fantômes) reste jouable pour les essais.
    public sealed partial class MainMenu
    {
        const float OnlW = 820f, OnlH = 560f;
        const float OnlColW = 372f, OnlRight = 424f;
        RectTransform _online, _onPre, _onCreate, _onJoinBox, _onLobby;
        Button _onlineBtn, _onModeCreate, _onModeJoin, _onCreateBtn, _onJoinBtn, _onReady, _onLaunch, _onLeave, _onClose;
        TMP_InputField _onPseudo, _onCode;
        UiKit.Picker _onDisc, _onEvent, _onDur, _onRounds, _onLaps, _onAiLevel, _onAiCount, _onGhosts;
        TextMeshProUGUI _onError, _onNotice, _onRoom, _onRoster, _onSettings, _onJoinInfo, _onLocalInfo, _onReadyText;
        bool _onJoinMode;
        float _onRefreshLeftS;
        TextMeshProUGUI _onLblEvent, _onLblLaps;

        /// <summary>Choix du lobby, gardés tant que le menu existe (le pseudo n'est jamais écrit sur disque).</summary>
        sealed class OnlinePick { public int Disc, Event, Dur, Rounds, Laps, AiLevel = 0, AiCount = 3, Ghosts = 2; }
        readonly OnlinePick _pick = new OnlinePick();

        void BuildOnline()
        {
            var mid = new Vector2(0.5f, 0.5f);
            if (OnlineAvailability.RealServiceReady) _pick.Ghosts = 0;   // service en ligne prêt : « Créer » ouvre une vraie salle (fantômes = salle d'essai)
            _online = UiKit.Obj(_root, "EnLigne", mid, mid, Vector2.zero, new Vector2(PanelW, PanelH));
            DialogScrim(_online);
            float dx = (PanelW - OnlW) / 2f, dy = (PanelH - OnlH) / 2f;
            DialogPanel(_online, "Dialogue", "NET_MENU_NAME", dx, dy, OnlW, OnlH, 1);
            Func<float, float, Vector2> P = (x, y) => V(dx + x, dy + y);

            // --- pseudo (toujours visible hors salle) ---
            _onPre = UiKit.Obj(_online, "HorsSalle", TL, TL, Vector2.zero, new Vector2(PanelW, PanelH));
            Lbl(_onPre, "NET_PSEUDO", P(24f, 66f), OnlColW);
            _onPseudo = PilotCreation.MakeNameField(_onPre, P(24f, 90f), new Vector2(OnlColW, 38f), Loc.Get("NET_PSEUDO"));
            _onModeCreate = DialogButton(_onPre, "NET_CREATE", Role.Normal, P(OnlRight, 90f), new Vector2(190f, 40f), () => SetOnlineMode(false));
            _onModeJoin = DialogButton(_onPre, "NET_JOIN", Role.Normal, P(OnlRight + 198f, 90f), new Vector2(174f, 40f), () => SetOnlineMode(true));

            // --- créer : réglages en deux colonnes ---
            _onCreate = UiKit.Obj(_onPre, "Creer", TL, TL, Vector2.zero, new Vector2(PanelW, PanelH));
            var disc = OnlineDisciplines.All;
            Lbl(_onCreate, "NET_DISCIPLINE", P(24f, 142f), OnlColW);
            _onDisc = new UiKit.Picker(_onCreate, TL, TL, P(24f, 166f), OnlColW, DisciplineNames(), _pick.Disc, i => { _pick.Disc = i; _pick.Event = 0; _pick.Dur = 0; RefreshOnlinePickers(); });
            _onLblEvent = Lbl(_onCreate, "NET_EVENT", P(24f, 218f), OnlColW);
            _onEvent = new UiKit.Picker(_onCreate, TL, TL, P(24f, 242f), OnlColW, EventNames(), _pick.Event, i => { _pick.Event = i; });
            Lbl(_onCreate, "NET_DURATION", P(24f, 294f), OnlColW);
            _onDur = new UiKit.Picker(_onCreate, TL, TL, P(24f, 318f), OnlColW, DurationNames(), _pick.Dur, i => { _pick.Dur = i; });
            Lbl(_onCreate, "NET_ROUNDS", P(24f, 370f), OnlColW);
            _onRounds = new UiKit.Picker(_onCreate, TL, TL, P(24f, 394f), OnlColW, new[] { "1", "2", "3" }, _pick.Rounds, i => { _pick.Rounds = i; });
            _onLblLaps = Lbl(_onCreate, "NET_LAPS", P(OnlRight, 142f), OnlColW);
            _onLaps = new UiKit.Picker(_onCreate, TL, TL, P(OnlRight, 166f), OnlColW, new[] { "1", "2", "3" }, _pick.Laps, i => { _pick.Laps = i; });
            Lbl(_onCreate, "NET_AI_LEVEL", P(OnlRight, 218f), OnlColW);
            _onAiLevel = new UiKit.Picker(_onCreate, TL, TL, P(OnlRight, 242f), OnlColW, LevelNames(), _pick.AiLevel, i => { _pick.AiLevel = i; });
            Lbl(_onCreate, "NET_AI_COUNT", P(OnlRight, 294f), OnlColW);
            _onAiCount = new UiKit.Picker(_onCreate, TL, TL, P(OnlRight, 318f), OnlColW, new[] { "0", "1", "2", "3", "4", "5" }, _pick.AiCount, i => { _pick.AiCount = i; });
            Lbl(_onCreate, "NET_GHOSTS", P(OnlRight, 370f), OnlColW);
            _onGhosts = new UiKit.Picker(_onCreate, TL, TL, P(OnlRight, 394f), OnlColW, new[] { "0", "1", "2", "3", "4", "5" }, _pick.Ghosts, i => { _pick.Ghosts = i; RefreshOnline(); });
            _onCreateBtn = DialogButton(_onCreate, "NET_CREATE_LOCAL", Role.Primary, P(24f, 466f), new Vector2(OnlColW, 48f), CreateOnlineRoom);
            _onLocalInfo = UiKit.Paragraph(_onCreate, "InfoLocale", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TL, TL, P(OnlRight, 452f), OnlColW);

            // --- rejoindre : le code ---
            _onJoinBox = UiKit.Obj(_onPre, "Rejoindre", TL, TL, Vector2.zero, new Vector2(PanelW, PanelH));
            Lbl(_onJoinBox, "NET_CODE", P(24f, 142f), OnlColW);
            _onCode = PilotCreation.MakeNameField(_onJoinBox, P(24f, 166f), new Vector2(OnlColW, 44f), "ABC234");
            _onCode.characterLimit = NetRoomCode.Length;
            _onCode.onValueChanged.AddListener(v => { string u = v.ToUpperInvariant(); if (u != v) _onCode.text = u; });
            _onJoinBtn = DialogButton(_onJoinBox, "NET_JOIN", Role.Primary, P(24f, 226f), new Vector2(OnlColW, 48f), JoinOnlineRoom);
            _onJoinInfo = UiKit.Paragraph(_onJoinBox, "InfoRejoindre", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TL, TL, P(24f, 296f), OnlW - 48f);

            // --- salle ---
            _onLobby = UiKit.Obj(_online, "Salle", TL, TL, Vector2.zero, new Vector2(PanelW, PanelH));
            _onRoom = UiKit.Label(_onLobby, "Code", "", UiTheme.Size(TextSize.Title), UiTheme.Accent, TextAlignmentOptions.MidlineLeft, TL, TL, P(24f, 70f), new Vector2(OnlW - 48f, 48f));
            UiKit.Shrinkable(_onRoom, 0.6f);
            _onRoster = UiKit.Paragraph(_onLobby, "Joueurs", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TL, TL, P(24f, 130f), OnlW - 48f);
            _onSettings = UiKit.Paragraph(_onLobby, "Reglages", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TL, TL, P(24f, 388f), OnlW - 48f);
            _onReady = DialogButton(_onLobby, "NET_READY", Role.Normal, P(24f, 466f), new Vector2(OnlColW, 48f), ToggleOnlineReady);
            _onReadyText = _onReady.GetComponentInChildren<TextMeshProUGUI>();
            _onLaunch = DialogButton(_onLobby, "NET_LAUNCH", Role.Primary, P(24f, 466f), new Vector2(OnlColW, 48f), LaunchOnlineRoom);
            _onLeave = DialogButton(_onLobby, "NET_LEAVE", Role.Normal, P(OnlRight, 466f), new Vector2(OnlColW, 48f), LeaveOnlineRoom);

            // --- pied du dialogue ---
            _onError = UiKit.Label(_online, "Erreur", "", UiTheme.Size(TextSize.Body), UiTheme.StateDanger, TextAlignmentOptions.MidlineLeft, TL, TL, P(24f, 432f), new Vector2(OnlW - 48f, 28f));
            UiKit.Shrinkable(_onError, 0.7f);
            _onNotice = UiKit.Label(_online, "Avis", "", UiTheme.Size(TextSize.Caption), UiTheme.StateWarning, TextAlignmentOptions.MidlineLeft, TL, TL, P(24f, 36f), new Vector2(OnlW - 48f, 24f));
            UiKit.Shrinkable(_onNotice, 0.7f);
            _onClose = DialogButton(_online, "GLOSS_CLOSE", Role.Ghost, P(OnlW - 200f - 24f, 2f), new Vector2(200f, 34f), () => HideOnline());
            _online.gameObject.SetActive(false);
        }

        TextMeshProUGUI Lbl(RectTransform parent, string key, Vector2 pos, float w)
        {
            var t = UiKit.Label(parent, "Libelle", "", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, TL, TL, pos, new Vector2(w, 22f));
            UiKit.Shrinkable(t, 0.7f);
            _texts.Add((t, key));
            return t;
        }

        static string[] DisciplineNames()
        {
            var a = new string[OnlineDisciplines.All.Length];
            for (int i = 0; i < a.Length; i++) a[i] = Loc.Get(OnlineDisciplines.All[i].NameKey);
            return a;
        }

        string[] EventNames()
        {
            var info = OnlineDisciplines.All[Mathf.Clamp(_pick.Disc, 0, OnlineDisciplines.All.Length - 1)];
            var a = new string[info.Events.Length];
            for (int i = 0; i < a.Length; i++)
            {
                var d = CompetitionCatalog.FindOnline(info.Events[i]);
                int arg = OnlineDisciplines.NameArg(d);
                a[i] = arg > 0 ? Loc.F(d.NameKey, arg) : Loc.Get(d.NameKey);
            }
            return a;
        }

        string[] DurationNames()
        {
            var info = OnlineDisciplines.All[Mathf.Clamp(_pick.Disc, 0, OnlineDisciplines.All.Length - 1)];
            var a = new string[info.DurationChoices.Length];
            for (int i = 0; i < a.Length; i++)
            {
                int s = info.DurationChoices[i];
                a[i] = s % 60 == 0 ? (s / 60) + " min" : s + " s";
            }
            return a;
        }

        static string[] LevelNames() => new[] { Loc.Get("CP_LEVEL_BEGINNER"), Loc.Get("CP_LEVEL_CONFIRMED"), Loc.Get("CP_LEVEL_EXPERT") };

        void RefreshOnlinePickers()
        {
            var info = OnlineDisciplines.All[Mathf.Clamp(_pick.Disc, 0, OnlineDisciplines.All.Length - 1)];
            _onDisc.SetOptions(DisciplineNames(), _pick.Disc);
            _onEvent.SetOptions(EventNames(), _pick.Event);
            _onDur.SetOptions(DurationNames(), _pick.Dur);
            _onRounds.SetOptions(new[] { "1", "2", "3" }, _pick.Rounds);
            _onLaps.SetOptions(new[] { "1", "2", "3" }, _pick.Laps);
            _onAiLevel.SetOptions(LevelNames(), _pick.AiLevel);
            _onAiCount.SetOptions(new[] { "0", "1", "2", "3", "4", "5" }, _pick.AiCount);
            _onGhosts.SetOptions(new[] { "0", "1", "2", "3", "4", "5" }, _pick.Ghosts);
            bool multiEvent = info.Events.Length > 1;
            _onEvent.Button.gameObject.SetActive(multiEvent);
            _onLblEvent.gameObject.SetActive(multiEvent);
            _onLaps.Button.gameObject.SetActive(info.HasLaps);
            _onLblLaps.gameObject.SetActive(info.HasLaps);
        }

        NetSessionConfig OnlineSettings()
        {
            var info = OnlineDisciplines.All[Mathf.Clamp(_pick.Disc, 0, OnlineDisciplines.All.Length - 1)];
            return new NetSessionConfig
            {
                Discipline = info.Id,
                EventId = info.Events[Mathf.Clamp(_pick.Event, 0, info.Events.Length - 1)],
                DurationS = info.DurationChoices[Mathf.Clamp(_pick.Dur, 0, info.DurationChoices.Length - 1)],
                Rounds = _pick.Rounds + 1,
                Laps = _pick.Laps + 1,
                AiLevel = _pick.AiLevel,
                AiCount = _pick.AiCount,
            };
        }

        void SetOnlineMode(bool join)
        {
            _onJoinMode = join;
            RefreshOnline();
        }

        void CreateOnlineRoom()
        {
            var o = _owner.Online;
            if (o == null) return;
            // Fantômes demandés (ou pas de service en ligne) : salle d'essai locale ; sinon vraie salle Fusion avec un code à partager.
            bool online = OnlineAvailability.RealServiceReady && _pick.Ghosts == 0;
            if (online) o.CreateOnlineRoom(_onPseudo.text, OnlineSettings());
            else o.CreateLocalRoom(_onPseudo.text, OnlineSettings(), _pick.Ghosts);
            RefreshOnline();
        }

        void JoinOnlineRoom()
        {
            // Rejoindre une salle d'un autre joueur demande le vrai service (Fusion + AppId) : tant qu'il manque, le bouton est
            // désactivé et RefreshOnline explique pourquoi. Le client sait déjà refuser un code mal formé (NET_CODE_INVALID).
            if (!OnlineAvailability.RealServiceReady) return;
            var o = _owner.Online;
            if (o == null) return;
            o.JoinOnlineRoom(_onPseudo.text, _onCode.text);
            RefreshOnline();
        }

        void ToggleOnlineReady()
        {
            var c = _owner.Online?.Client;
            if (c == null || c.LocalPlayer == null) return;
            c.SetReady(!c.LocalPlayer.Ready);
            RefreshOnline();
        }

        void LaunchOnlineRoom()
        {
            var c = _owner.Online?.Client;
            if (c == null) return;
            if (c.Launch()) RefreshOnline();
        }

        void LeaveOnlineRoom()
        {
            _owner.Online?.Leave();
            RefreshOnline();
        }

        void ShowOnline(bool on)
        {
            if (_online == null) return;
            if (on)
            {
                RefreshOnlinePickers();
                _online.SetAsLastSibling();
            }
            _online.gameObject.SetActive(on);
            _panelGroup.interactable = !on;
            _panelGroup.blocksRaycasts = !on;
            if (on) RefreshOnline();
            var es = UiKit.Events;
            if (es != null) es.SetSelectedGameObject(on ? FirstOnlineSelectable() : _onlineBtn.gameObject);
        }

        GameObject FirstOnlineSelectable()
        {
            var c = _owner.Online?.Client;
            if (c != null && c.Phase != NetPhase.Offline) return (c.IsHost ? _onLaunch : _onReady).gameObject;
            return _onModeCreate.gameObject;
        }

        /// <summary>Ferme l'écran « En ligne » (Fermer, Échap, B) ; faux s'il n'était pas ouvert.</summary>
        bool HideOnline()
        {
            if (_online == null || !_online.gameObject.activeSelf) return false;
            ShowOnline(false);
            return true;
        }

        /// <summary>Met l'écran à jour selon l'état du client (hors salle, salle, manche).</summary>
        void RefreshOnline()
        {
            if (_online == null || !_online.gameObject.activeSelf) return;
            var ctl = _owner.Online;
            var c = ctl?.Client;
            // Manche lancée : le menu se referme, le HUD de manche prend le relais.
            if (ctl != null && ctl.RoundRunning)
            {
                HideOnline();
                Close();
                Resumed?.Invoke();
                return;
            }
            bool inRoom = c != null && c.Phase != NetPhase.Offline;
            _onPre.gameObject.SetActive(!inRoom);
            _onLobby.gameObject.SetActive(inRoom);
            bool real = OnlineAvailability.RealServiceReady;
            string explain = OnlineAvailability.ExplainKey;
            _onNotice.text = real ? "" : Loc.Get(explain);

            string err = ctl != null ? ctl.ErrorKey : "";
            _onError.text = string.IsNullOrEmpty(err) ? "" : Loc.Get(err);

            if (!inRoom)
            {
                _onCreate.gameObject.SetActive(!_onJoinMode);
                _onJoinBox.gameObject.SetActive(_onJoinMode);
                Widgets.ToggleStyle(_onModeCreate, !_onJoinMode);
                Widgets.ToggleStyle(_onModeJoin, _onJoinMode);
                UiKit.SetInteractable(_onModeJoin, real);
                UiKit.SetInteractable(_onJoinBtn, real);
                bool onlineCreate = real && _pick.Ghosts == 0;
                _onLocalInfo.text = Loc.Get(onlineCreate ? "NET_ONLINE_INFO" : "NET_LOCAL_INFO");
                var createLabel = _onCreateBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (createLabel != null) createLabel.text = Loc.Get(onlineCreate ? "NET_CREATE_ONLINE" : "NET_CREATE_LOCAL");
                _onJoinInfo.text = real ? Loc.Get("NET_JOIN_INFO") : Loc.Get(explain) + "\n\n" + Loc.Get("NET_JOIN_NEEDS_ONLINE");
                if (_onJoinMode && !real) { _onJoinMode = false; _onCreate.gameObject.SetActive(true); _onJoinBox.gameObject.SetActive(false); }
                return;
            }

            _onRoom.text = Loc.Get("NET_CODE") + " : " + c.RoomCode;
            var sb = new StringBuilder();
            for (int i = 0; i < NetSessionConfig.MaxPlayers; i++)
            {
                if (i < c.Players.Count)
                {
                    var p = c.Players[i];
                    string wing = string.IsNullOrEmpty(p.Wing) ? "" : " · " + WingLabel(p.Wing) + " " + p.Size;
                    string tag = p.IsHost ? "  [" + Loc.Get("NET_HOST") + "]" : p.Ready ? "  [" + Loc.Get("NET_READY") + "]" : "  …";
                    sb.Append(i + 1).Append(". ").Append(p.Name).Append(wing).Append(tag).Append('\n');
                }
                else sb.Append(i + 1).Append(". —\n");
            }
            _onRoster.text = sb.ToString();
            var s = c.Settings;
            var def = OnlineDisciplines.BuildDef(s);
            string disc = Loc.Get(OnlineDisciplines.Find(s.Discipline)?.NameKey ?? "DIS_PRECISION");
            string ev = def == null ? "" : (OnlineDisciplines.NameArg(def) > 0 ? Loc.F(def.NameKey, OnlineDisciplines.NameArg(def)) : Loc.Get(def.NameKey));
            _onSettings.text = disc + " · " + ev + " · " + Loc.F("NET_ROUND_OF", 1, s.Rounds) + " · " + (def != null ? (int)def.TimeLimitS + " s" : "")
                               + " · " + Loc.Get("NET_AI_COUNT") + " " + Mathf.Min(s.AiCount, NetSessionConfig.MaxPlayers - c.Players.Count);
            bool host = c.IsHost;
            _onLaunch.gameObject.SetActive(host);
            _onReady.gameObject.SetActive(!host);
            UiKit.SetInteractable(_onLaunch, c.CanLaunch);
            if (!host)
            {
                bool ready = c.LocalPlayer != null && c.LocalPlayer.Ready;
                _onReadyText.text = Loc.Get(ready ? "NET_READY" : "NET_READY") + (ready ? " ✓" : "");
                if (c.Phase == NetPhase.Lobby && c.Players.Count > 0) _onNotice.text = Loc.Get("NET_WAITING_HOST");
            }
        }

        static string WingLabel(string model)
        {
            var m = WingRange.Find(model);
            return m == null ? model : Loc.Get(m.NameKey);
        }

        /// <summary>Appelé chaque image par Tick : l'écran « En ligne » suit l'état de la salle (quatre fois par seconde).</summary>
        void TickOnline(float dt)
        {
            if (_online == null || !_online.gameObject.activeSelf) return;
            _onRefreshLeftS -= dt;
            if (_onRefreshLeftS > 0f) return;
            _onRefreshLeftS = 0.25f;
            RefreshOnline();
        }
    }
}
