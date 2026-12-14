using System;
using System.Collections.Generic;
using ChMickair.Game.Competition;
using ChMickair.Game.UI;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using SN = System.Numerics;

namespace ChMickair.Game.Play
{
    // Partie « PlayHud.Vol.cs » de PlayHud (découpage du lot 0 : aucun changement de comportement).
    public sealed partial class PlayHud
    {

        /// <summary>Progression de l'étalage et du pliage : « Étalage de la voile… 45 % » et une barre fine dessous.</summary>
        /// <summary>Panneau des étapes (v12, ordre v14) : 1. se relever (crash), 2. remettre la voile, 3. repartir ou ranger.
        /// Chaque étape a sa ligne clavier et, si une manette est branchée, sa ligne manette ; la première non faite est en
        /// surbrillance, une étape faite est cochée. Il reste affiché jusqu'au départ ou au rangement de la voile, mais se
        /// masque quand le menu « Au sol » est ouvert (un seul panneau à la fois).</summary>
        void BuildRecovery(Transform g)
        {
            _recPanel = UiKit.Panel(g, "Remise", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(640f, 200f), 0.9f).rectTransform;
            UiKit.Label(_recPanel, "Titre", Loc.Get("REC_TITLE"), 20f, UiKit.Gold, TextAlignmentOptions.MidlineLeft,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(600f, 28f), true);
            for (int i = 0; i < 3; i++)
            {
                var row = UiKit.Obj(_recPanel, "Etape" + (i + 1), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -46f - 58f * i), new Vector2(616f, 54f));
                _recRow[i] = row;
                _recBg[i] = UiKit.Box(row, "Fond", new Color(1f, 0.91f, 0.45f, 0.18f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(616f, 54f));
                _recMark[i] = UiKit.Box(row, "Marque", new Color(0.4f, 0.44f, 0.48f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(16f, 16f));
                _recMain[i] = UiKit.Label(row, "Texte", "", 17f, UiKit.Soft, TextAlignmentOptions.MidlineLeft,
                                          new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -8f), new Vector2(580f, 24f), true);
                _recPad[i] = UiKit.Label(row, "Manette", "", 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft,
                                         new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(340f, 20f), true);
            }
            // Barre de la remise (étape 2), à droite de la ligne manette de l'étape 2.
            _recBar = UiKit.Box(_recRow[1], "Remise", new Color(0f, 0f, 0f, 0.5f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(452f, 12f), new Vector2(150f, 8f));
            _recBarFill = UiKit.Box(_recBar.transform, "Niveau", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 8f));
            _recBarFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _recBar.gameObject.SetActive(false);
            _recPanel.gameObject.SetActive(false);
        }


        /// <summary>Étapes utiles selon l'état (RecoveryGuide) : lignes, coches, surbrillance, barre de remise.</summary>
        void RefreshRecovery(Paraglider pg)
        {
            _recovery.Update(new RecoveryGuide.Input
            {
                State = pg.CurrentState,
                Spread = pg.Stowage == Paraglider.WingStowage.Spread,
                CanopyNeedsRighting = pg.CanopyNeedsRighting,
                CanopyDown = pg.CanopyDown,
                RightingProgress = pg.RightingProgress,
            });
            // Un seul panneau à la fois : le menu « Au sol » ouvert (GroundActions) masque ce guide.
            // le résultat de compétition, et la fin de manche du joueur (v29), passent avant : la remise en vol ne s'affiche pas hors course.
            bool resultUp = _owner.Competitions != null && (_owner.Competitions.ResultVisible || _owner.Competitions.PlayerOut);
            // V33-ECOLE-FLUX : le bandeau de résultat d'une leçon, d'un stage ou d'un défi est au même endroit : le guide attend
            // qu'il disparaisse (3 s, ou Échap / B), un seul panneau à la fois.
            bool missionBanner = _owner.Missions != null && _owner.Missions.BannerVisible;
            bool visible = _recovery.Active && ModalOrder.StepsListAllowed(false, _owner.Rewards != null && _owner.Rewards.BilanShown, _owner.GroundMenuOpen) && !resultUp && !missionBanner;
            _recPanel.gameObject.SetActive(visible);
            if (!visible) return;
            bool pad = Gamepad.current != null;
            bool[] show = { _recovery.Show1, _recovery.Show2, _recovery.Show3 };
            bool[] done = { _recovery.Done1, _recovery.Done2, false };
            string[] keys = { "REC_1", "REC_2", "REC_3" };
            string[] padKeys = { "REC_1_PAD", "REC_2_PAD", "REC_3_PAD" };
            int slot = 0;
            for (int i = 0; i < 3; i++)
            {
                _recRow[i].gameObject.SetActive(show[i]);
                if (!show[i]) continue;
                // Lignes empilées : l'étape suivante remonte quand une étape n'est pas affichée.
                _recRow[i].anchoredPosition = new Vector2(12f, -46f - 58f * slot);
                slot++;
                bool current = _recovery.Current == i + 1;
                _recBg[i].gameObject.SetActive(current);
                bool isDone = done[i];
                _recMark[i].color = isDone ? new Color(0.45f, 1f, 0.55f) : current ? UiKit.Gold : new Color(0.4f, 0.44f, 0.48f);
                UiKit.SetText(_recMain[i], slot + ". " + Loc.Get(keys[i]));   // numéro d'affichage (slot déjà incrémenté), pas l'index
                _recMain[i].color = isDone ? new Color(0.7f, 0.85f, 0.75f, 0.85f) : current ? Color.white : UiKit.Muted;
                UiKit.SetText(_recPad[i], pad ? Loc.Get(padKeys[i]) : "");
                _recPad[i].gameObject.SetActive(pad);
            }
            // Barre de la remise : sous l'étape 1 tant que la voile se retourne (frein tenu).
            bool righting = pg.RightingProgress > 0f && _recovery.Current == 2;
            _recBar.gameObject.SetActive(righting);
            if (righting) _recBarFill.rectTransform.sizeDelta = new Vector2(150f * pg.RightingProgress, 8f);
            // Hauteur du panneau selon le nombre de lignes (pas de vide sous la dernière).
            int rows = slot;
            _recPanel.sizeDelta = new Vector2(640f, 56f + 58f * rows - 4f);
        }


        /// <summary>Pastille « F1 : touches » (lot 1), en bas à gauche du vol : elle ouvre la ligne complète des touches.
        /// Construite ici (appelée par Build) et enregistrée pour le contrôle des chevauchements.</summary>
        TextMeshProUGUI _helpChip;
        /// <summary>F1 a ouvert la ligne d'aide complète (en vol, essentiel) ; le mode complet la montre en permanence.</summary>
        bool _helpOpen;
        /// <summary>Charte des messages : une progression (étalage, pliage, remise) ou une alerte de sécurité (fermeture, décrochage,
        /// secours, chute rapide) est à l'écran ; le conseil et l'aide contextuelle s'effacent devant elles (MessageArbiter).</summary>
        bool _progressUp, _safetyUp;

        /// <summary>Rôles de message actifs cette image (charte, MessageArbiter).</summary>
        ActiveRoles ActiveMessageRoles()
        {
            var r = ActiveRoles.None;
            if (_progressUp) r |= ActiveRoles.Progress;
            if (_safetyUp) r |= ActiveRoles.Safety;
            return r;
        }

        void BuildProgress(Transform g)
        {
            _helpChip = UiKit.Backed(g, "AideF1", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineLeft,
                                     new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(180f, 22f), true);
            _helpChip.textWrappingMode = TextWrappingModes.NoWrap;
            _hudBlocks.Add(("AideF1", _helpChip.rectTransform));
            // Charte des messages : zone « progression » seule, au-dessus de la rangée des touches (232 + 40 + 16 px) ; elle n'a plus de doublon
            // dans l'aide du haut ni dans l'invite du bas (qui ne garde que « Espace maintenu : plus vite »).
            _progress = UiKit.Obj(g, "Progression", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, MessageZones.ProgressBottom), new Vector2(MessageZones.ProgressWidth, MessageZones.ProgressHeight));
            _progressTxt = UiKit.Backed(_progress, "Texte", "", 24f, UiKit.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                       new Vector2(0f, 0f), new Vector2(MessageZones.ProgressWidth, 32f));
            var bar = UiKit.Box(_progress, "Barre", new Color(0f, 0f, 0f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(360f, 8f));
            _progressFill = UiKit.Box(bar.transform, "Niveau", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(360f, 8f));
            _progress.gameObject.SetActive(false);
        }


        void RefreshFlight(float dt)
        {
            var pg = _owner.Parapente;
            int hud = GameSettings.HudMode;
            bool immersion = hud == HudModes.Masked;
            // Batterie du vario-poignet : elle se vide avec le temps de vol (environ 5 h), sans jamais rester figée (v17).
            if (pg.CurrentState == Paraglider.State.Flying) _flightSec += dt;
            _vario.SetBattery(Mathf.Max(0.2f, 1f - _flightSec / 18000f));
            // Max G remis à zéro au décollage (début du gonflage).
            if (pg.CurrentState == Paraglider.State.Inflating && _prevState != Paraglider.State.Inflating) _gauges.ResetMaxG();
            // Un crash ne reste pas affiché quand on revole (v18, lot A) : gonflage ou vol repris.
            bool airborne = pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Flying;
            bool wasAirborne = _prevState == Paraglider.State.Inflating || _prevState == Paraglider.State.Flying;
            if (airborne && !wasAirborne) _queue.Clear(MessageKind.Crash);
            _prevState = pg.CurrentState;
            _vario.Root.gameObject.SetActive(!immersion);
            // Vario de base (v19) : toujours là. Le vario de poignet affiche la moyenne sur 20 s (VarioAverage) ; l'un et l'autre
            // chiffrent le même vario (pg.Vario), la moyenne n'est alimentée qu'en l'air (vol, secours ouvert).
            bool wrist = GearLoadout.HasWristVario(PlayerInventory.Shared);
            bool inAir = pg.CurrentState == Paraglider.State.Flying || pg.CurrentState == Paraglider.State.Rescue;
            if (inAir) _varioAvg.Add(pg.Vario, dt);
            _vario.Connected = true;
            _vario.Averaged = wrist;
            // Vario e-ink : vario, altitude, hauteur sol et vitesse air (la vitesse sol et la finesse sont au GPS).
            _vario.Set(dt, wrist ? _varioAvg.Value : pg.Vario, (float)pg.Altitude(), pg.HeightAboveGround(), pg.Airspeed * 3.6f,
                       ((int)_owner.Weather.Hour()).ToString("00") + ":" + ((int)((_owner.Weather.Hour() % 1f) * 60f)).ToString("00"));
            string status = "";
            // Fermeture : seulement en vol. Une voile posée (Settling, Landed, Crashed) ou en étalage/pliage/remise n'est pas fermée.
            bool inFlight = pg.CurrentState == Paraglider.State.Flying && pg.Stowage == Paraglider.WingStowage.Spread;
            if (pg.CurrentState == Paraglider.State.Rescue)
                status = Loc.Get(pg.Rescue.OpenStage == RescueChute.Stage.Throw ? "FH_RESCUE_THROW"
                                 : pg.Rescue.OpenStage == RescueChute.Stage.Inflating ? "FH_RESCUE_OPENING" : "FH_RESCUE");
            else if (pg.BigEars) status = Loc.Get("FH_BIG_EARS");
            else if (inFlight && pg.CollapsedFraction > 0.1f) status = Loc.F("FH_COLLAPSED", Mathf.Round(pg.CollapsedFraction * 100f));
            else if (inFlight && pg.Stalled) status = Loc.Get("FH_STALLED");
            _safetyUp = status.Length > 0 || AccessRules.SinkAlert(pg.CurrentState == Paraglider.State.Flying, pg.Vario,
                GearLoadout.HasWristVario(PlayerInventory.Shared) ? GameSettings.SinkAlarm : ChMickair.Sim.Audio.VarioLaw.SinkAlarmDefault);
            // Lot 1 : le vent est fusionné au compas (direction d'où il vient, vitesse avec l'anémomètre), lu au pilote.
            var pilot = pg.PilotWorldPosition();
            var wind = _owner.Weather.WindAt(pilot, (float)_owner.Weather.TimeS);
            bool anemometer = _owner.AnemometerOwned != null && _owner.AnemometerOwned();
            string windSpeed = anemometer ? GameSettings.SpeedNumber(Mathf.Sqrt(wind.X * wind.X + wind.Z * wind.Z)) + " " + GameSettings.SpeedUnit : "";
            _gauges.SetWind(WindDial.FromBearingDeg(wind.X, wind.Z), true, windSpeed);
            // Compas, freins, accélérateur, sellette et G : essentiel (à la demande), complet ou masqué (HudModes).
            _gauges.Set(dt, pg.HeadingDeg, pg.BrakeLeft, pg.BrakeRight, pg.Speedbar, pg.WeightShiftActual, pg.GLoad, status, hud);
            RefreshProgress(pg);
            RefreshRecovery(pg);
            // Panneau d'approche (v21) : seulement en vol ; à pied ou au sol il est masqué.
            if (pg.CurrentState == Paraglider.State.Flying)
                _approach.Set(ApproachAdvisor.Evaluate(true, pg.HeightAboveGround(), pg.CollapsedFraction,
                                                       pg.PilotDescentMs, pg.PilotLateralMs, pg.PilotAlignedMs), immersion);
            else _approach.Hide();
            RefreshFpCollapse(pg);
            RefreshPtvHud(dt);
            RefreshFlightHelp(pg, hud, immersion);
            RefreshSinkBanner(pg);
            UiKit.SetText(_prompt, "");
            _guide.gameObject.SetActive(false);
            UiKit.SetText(_coinsTxt, "");
        }


        /// <summary>Alerte de chute (v20) : « Chute rapide » en l'air quand le vario passe sous le seuil de la tonalité de chute.
        /// Le son ne suffit pas : le mot s'affiche, dans la couleur d'alerte (palette daltonienne comprise).</summary>
        void RefreshSinkBanner(Paraglider pg)
        {
            bool wrist = GearLoadout.HasWristVario(PlayerInventory.Shared);
            float threshold = wrist ? GameSettings.SinkAlarm : ChMickair.Sim.Audio.VarioLaw.SinkAlarmDefault;
            bool inAir = pg.CurrentState == Paraglider.State.Flying;
            bool show = AccessRules.SinkAlert(inAir, pg.Vario, threshold);
            if (_sinkBanner.gameObject.activeSelf != show) _sinkBanner.gameObject.SetActive(show);
            if (!show) return;
            // v25.4 : le bandeau de résultat de mission ou de leçon est au même endroit (centre, haut) : l'alerte passe
            // sous lui, sans le recouvrir (son bord bas + 8 px, puis la hauteur de l'alerte, 44 px).
            float resultBottom = _owner.Missions != null ? _owner.Missions.ResultBottomPx : float.NaN;
            float sinkY = float.IsNaN(resultBottom) ? 190f : resultBottom - 8f - 22f;
            var sinkRt = _sinkBanner.rectTransform;
            if (!Mathf.Approximately(sinkRt.anchoredPosition.y, sinkY)) sinkRt.anchoredPosition = new Vector2(0f, sinkY);
            UiKit.SetText(_sinkBanner, Loc.Get("ALERT_SINK"));
            _sinkBanner.color = UiKit.StatusColor(AccessRules.Status.Bad);
        }


        /// <summary>Une seule aide par état (v17) : la ligne d'aide se tait quand le panneau d'étapes ou le menu « Au sol » est
        /// ouvert, et en immersion sauf sur le sol (invites essentielles). En vol, l'interface réduite n'affiche qu'une aide minimale.</summary>
        /// <summary>Rappel discret hors PTV, en vol (v18) : le texte se calcule deux fois par seconde (la masse parcourt le catalogue).</summary>
        void RefreshPtvHud(float dt)
        {
            _ptvT -= dt;
            if (_ptvT <= 0f)
            {
                _ptvT = 0.5f;
                string line = ValleyBootstrap.PtvHudLine(PlayerInventory.Shared);
                UiKit.SetText(_ptvHud, line ?? "");
                _ptvHud.gameObject.SetActive(line != null);
            }
        }


        void RefreshFlightHelp(Paraglider pg, int hud, bool immersion)
        {
            HelpLayout(false);
            // Lot 1 : F1 ouvre ou ferme la ligne complète des touches. Essentiel : la pastille seule ; complet : la ligne reste.
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) _helpOpen = !_helpOpen;
            bool hidden = _recPanel.gameObject.activeSelf || _owner.GroundMenuOpen || immersion;
            bool full = _helpOpen || hud == HudModes.Complete;
            _helpChip.gameObject.SetActive(!hidden && !Modal);
            UiKit.SetText(_helpChip, Loc.Get("UI1_HELP_CHIP"));
            _help.gameObject.SetActive(!hidden && !Modal && full);   // sous le menu ou une fenêtre, l'aide se retire (lot 7)
            if (!hidden && full) UiKit.SetText(_help, WithLessonRestart(GliderHelp(pg)));
        }


        /// <summary>v25.5 : pendant une leçon, l'aide rappelle la touche « Recommencer la leçon » (L, ou le stick gauche en manette).</summary>
        string WithLessonRestart(string help)
        {
            if (_owner.Missions == null || _owner.Missions.Lesson == null) return help;
            string restart = Loc.Get("HELP_RESTART_LESSON");
            return string.IsNullOrEmpty(help) ? restart : help + "   ·   " + restart;
        }


        /// <summary>1re personne (v17) : une fermeture dont la voile est hors champ (regard pas tourné vers le haut) est signalée
        /// par « Fermeture gauche » ou « Fermeture droite », du côté qui ferme le plus.</summary>
        void RefreshFpCollapse(Paraglider pg)
        {
            bool fp = _owner.CurrentMode == ValleyBootstrap.PlayMode.Glider && _owner.View == ValleyBootstrap.ViewMode.First;
            bool inFlight = pg.CurrentState == Paraglider.State.Flying && pg.Stowage == Paraglider.WingStowage.Spread;
            float left = 0f, right = 0f;
            int nl = 0, nr = 0;
            for (int i = 0; i < Paraglider.Panels; i++)
            {
                float closed = 1f - pg.PanelInflation[i];
                if (pg.PanelPos[i].X < 0f) { left += closed; nl++; }
                else { right += closed; nr++; }
            }
            left = nl > 0 ? left / nl : 0f;
            right = nr > 0 ? right / nr : 0f;
            bool lookingUp = _cam != null && _cam.transform.forward.y > 0.7f;   // la voile est au-dessus : visible seulement le nez en l'air
            bool show = fp && inFlight && !lookingUp && Mathf.Max(left, right) > 0.1f;
            if (_fpCollapse.gameObject.activeSelf != show) _fpCollapse.gameObject.SetActive(show);
            if (show) UiKit.SetText(_fpCollapse, Loc.Get(left >= right ? "FH_COLLAPSE_LEFT" : "FH_COLLAPSE_RIGHT"));
        }


        /// <summary>Nom du mode d'interface (lot 1) : 0 essentiel (défaut), 1 complet, 2 masqué (touche H : essentiel, complet, masqué).</summary>
        static string HudModeKey(int m) => m == HudModes.Complete ? "UI1_HUD_COMPLETE" : m == HudModes.Masked ? "UI1_HUD_MASKED" : "UI1_HUD_ESSENTIAL";


        /// <summary>Avancement de l'étalage (FoldProgress 1 → 0) ou du pliage (0 → 1), en pourcentage, sur le texte et la barre.</summary>
        void RefreshProgress(Paraglider pg)
        {
            bool spreading = pg.Stowage == Paraglider.WingStowage.Spreading;
            bool folding = pg.Stowage == Paraglider.WingStowage.Folding;
            _progressUp = spreading || folding || pg.RightingProgress > 0f;
            // Remise de la voile posée (frein tenu 3 s) : même barre, pourcentage de la remise.
            if (!spreading && !folding && pg.RightingProgress > 0f)
            {
                _progress.gameObject.SetActive(true);
                UiKit.SetText(_progressTxt, Loc.F("PROGRESS_RIGHT", Mathf.RoundToInt(pg.RightingProgress * 100f)));
                _progressFill.rectTransform.sizeDelta = new Vector2(360f * pg.RightingProgress, 8f);
                return;
            }
            _progress.gameObject.SetActive(spreading || folding);
            if (!spreading && !folding) return;
            float p = Mathf.Clamp01(spreading ? 1f - pg.FoldProgress : pg.FoldProgress);
            UiKit.SetText(_progressTxt, Loc.F(spreading ? "PROGRESS_SPREAD" : "PROGRESS_FOLD", Mathf.RoundToInt(p * 100f)));
            _progressFill.rectTransform.sizeDelta = new Vector2(360f * p, 8f);
        }


        /// <summary>Aide des commandes : en bas et sur une ligne à pied, en haut sur deux lignes en vol (le bas
        /// de l'écran porte les jauges de freins et d'accélérateur).</summary>
        void HelpLayout(bool hike)
        {
            var rt = (RectTransform)_help.transform;
            // À pied : deux lignes possibles (passage à la ligne), centrée entre la technique (gauche) et le GPS (droite).
            // v25 : position et largeur finales dans LayoutZones (zones réservées) ; ici, le sens du texte seulement.
            if (hike) UiKit.Place(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(430f, 46f));
            else
            {
                // v25.4 : même zone libre que LayoutZones (350 à 1262) ; la hauteur et la position verticale viennent de LayoutZones.
                const float helpLeft = MessageZones.StackLeft, helpRight = MessageZones.StackRight;
                UiKit.Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((helpLeft + helpRight) * 0.5f - 800f, rt.anchoredPosition.y),
                            new Vector2(helpRight - helpLeft, rt.sizeDelta.y));
            }
            _help.alignment = hike ? TextAlignmentOptions.Bottom : TextAlignmentOptions.Top;
        }


        void RefreshTech()
        {
            // Ligne IPS / qualité : masquée par défaut, réglage « Afficher les IPS » (v17).
            if (_tech.gameObject.activeSelf != GameSettings.ShowIps) _tech.gameObject.SetActive(GameSettings.ShowIps);
            if (!_textTick) return;
            string q = Loc.Get(GameSettings.QualityKeys[GameSettings.QualityMode]);
            UiKit.SetText(_tech, Loc.Get("STAT_FPS") + " " + UiKit.Num(_fps.ToString(), 3) + "   ·   " + Loc.Get("STAT_QUALITY") + " " + q + "   ·   3D " +
                                 UiKit.Num(Mathf.RoundToInt(GameSettings.RenderScale * 100f).ToString(), 3) + " %");
        }


        /// <summary>Aide de l'état courant (une seule ligne). Posé : « Haut : repartir » seulement si le verdict de décollage le
        /// permet ; crash : « tiens les freins » tant que la voile n'est pas affalée ; en vol, les fermetures X / C ne sont
        /// annoncées que si les incidents sont activés.</summary>
        static string GliderHelp(Paraglider pg)
        {
            // Charte des messages : étalage et pliage ont leur progression (centre) et leur touche (rangée du bas) ; l'aide du haut
            // ne les répète plus (avant : « Maintenir Espace : plus vite » en haut et en bas, par-dessus la progression).
            if (pg.Stowage == Paraglider.WingStowage.Spreading || pg.Stowage == Paraglider.WingStowage.Folding) return "";
            // v29 : cobra en cours (voile devant le pilote) : ce qu'il faut faire à chaque étape.
            if (pg.CobraOn && pg.CurrentState == Paraglider.State.Inflating) return Loc.Get("HELP_COBRA");
            switch (pg.CurrentState)
            {
                case Paraglider.State.Inflating:
                case Paraglider.State.Ground: return Loc.Get("HELP_FLIGHT_INFLATE");
                case Paraglider.State.Flying:
                    return Loc.Get("HELP_FLIGHT") + (GameSettings.Incidents ? "   ·   " + Loc.Get("HELP_COLLAPSES") : "")
                        + (GearLoadout.HasRescue(PlayerInventory.Shared) && !pg.Rescue.Used ? "   ·   " + Loc.Get("HELP_RESCUE_KEY") : "")
                        + "   ·   " + Loc.Get("V32U_KEY_PHOTO");   // v32 : touche O (défis photo), en vol
                case Paraglider.State.Rescue: return Loc.Get("HELP_RESCUE");
                case Paraglider.State.Landed: return Loc.Get(pg.CanRelaunchFromLanded ? "HELP_LANDED" : "HELP_LANDED_NO");
                case Paraglider.State.Settling: return Loc.Get("HELP_SETTLING");
                case Paraglider.State.Aborted: return Loc.Get("HELP_ABORTED");
                case Paraglider.State.InTree: return Loc.Get("HELP_TREE");
                case Paraglider.State.Crashed:
                    return Loc.Get(pg.CollapsedFraction < Paraglider.CanopyDownFraction ? "HELP_CRASH_LOWER" : "HELP_CRASH");
            }
            return "";
        }
    }
}
