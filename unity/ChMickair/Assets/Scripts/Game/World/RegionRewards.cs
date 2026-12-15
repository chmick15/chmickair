using ChMickair.Game.Audio;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Récompenses de vol (v12, règles v17, refondues au chantier 11) : pièces gagnées en vol, dans le sac partagé (PlayerInventory), sauvegardées à chaque gain.
//  - CHANTIER 11 : le vol libre est mesuré au pas de simulation (FlightLog : durée, distance, gain, temps au ras du relief, thermiques) ;
//    au posé (ou à la chute), le BILAN DE VOL paie les paliers franchis, une fois par palier et par vol (FlightBilans, valeurs dans
//    FlightRewardValues), plafonné à 30 pièces par vol, puis s'affiche (FlightBilanPanel). Les anciens paiements au fil du vol
//    (1 pièce par 5 km, 1 par 150 m au-dessus du record) sont SUPPRIMÉS : ce sont les mêmes mesures (distance, gain), payées désormais
//    par paliers : aucun double paiement.
//  - 5 pièces pour un atterrissage à moins de 10 m du centre d'un terrain officiel, une seule fois par terrain (FlightRewardMeter.PrecisionBonus,
//    hors plafond du bilan) : inchangé ;
//  - aucune pièce de vol pendant une leçon, une mission ou une compétition (Missions/Competitions.Active) : pas de bilan non plus
//    (leurs écrans de résultat existent déjà).
// Les pièces ramassées à pied sont gérées par le Hike &amp; Fly (HikeFlyGame).
namespace ChMickair.Game.World
{
    public sealed class RegionRewards
    {
        readonly ValleyBootstrap _o;
        readonly FlightLog _log = new FlightLog();
        readonly FlightBilanPanel _panel = new FlightBilanPanel();
        bool _freshFlight = true;   // le prochain vol en l'air commence un nouveau compte (décollage depuis le sol)
        bool _discard;              // une leçon, une mission ou une compétition a été active pendant ce vol : ni paie ni bilan

        /// <summary>Dernier bilan payé (null avant le premier vol libre) : lu par les essais en jeu.</summary>
        public FlightBilan LastBilan { get; private set; }
        /// <summary>Le panneau de bilan est à l'écran.</summary>
        public bool BilanShown => _panel.Shown;

        /// <summary>Inventaire partagé (sac et pièces).</summary>
        public Inventory Inv => PlayerInventory.Shared;

        public RegionRewards(ValleyBootstrap owner)
        {
            _o = owner;
        }

        /// <summary>« 1 pièce » ou « 5 pièces » (accord, v20).</summary>
        static string CoinsWord(int n) => ChMickair.Sim.TextFormat.Coins(n, Loc.Get);

        /// <summary>Vrai pendant une leçon, une mission ou une compétition : le vol ne rapporte alors aucune pièce.</summary>
        bool Suspended => !FlightRewardValues.FreeFlightPays(_o.Missions.Active, _o.Competitions.Active);   // MS3 : règle pure, testée

        // ------------------------------------------------------------------ en vol

        /// <summary>Chaque pas de vol : accumule les mesures du bilan ; au posé ou à la chute, paie et montre le bilan.</summary>
        public void FlightStep(Paraglider pg, float dt)
        {
            var st = pg.CurrentState;
            if (st != Paraglider.State.Flying)
            {
                // Un arbre ou le secours n'interrompent pas le vol ; poser, se crasher ou repartir du sol le terminent.
                if (st == Paraglider.State.InTree || st == Paraglider.State.Rescue) return;
                if (_log.Active) EndFlight(st == Paraglider.State.Crashed);
                _freshFlight = true;
                return;
            }
            if (_freshFlight)
            {
                _log.Start();
                _discard = Suspended;
                _freshFlight = false;
                _panel.Hide();   // le bilan du vol précédent s'efface au décollage
            }
            if (Suspended) _discard = true;
            if (_discard) return;
            var p = pg.PilotWorldPosition();
            _log.Step(p.X, p.Z, (float)pg.Altitude(), pg.Vario, pg.HeightAboveGround(), dt);
        }

        /// <summary>Fin du vol : paliers franchis payés en une fois, sauvegardés (`milestones`), puis bilan à l'écran.</summary>
        void EndFlight(bool crashed)
        {
            var summary = _log.End(crashed);
            if (_discard || !FlightBilans.Worth(summary)) return;
            var bilan = FlightBilans.Evaluate(summary);
            LastBilan = bilan;
            var records = new MissionProgress(Inv.Flags).RecordFlightBilan(bilan);
            if (bilan.Coins > 0)
            {
                Inv.Add("coin", bilan.Coins);
                GameAudio.Play(UiSound.Coin);
            }
            PlayerInventory.Save();
            _panel.Show(bilan, records);
        }

        /// <summary>Chaque image : Entrée ferme le bilan ; il se masque sous un menu ou une fenêtre.</summary>
        public void Frame(bool modal)
        {
            if (!_panel.Shown) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (!modal && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) _panel.Dismiss();
        }

        /// <summary>Échap ou B : ferme le bilan s'il est à l'écran (vrai si la touche a servi).</summary>
        public bool DismissBilan()
        {
            if (!_panel.Shown) return false;
            _panel.Dismiss();
            return true;
        }

        /// <summary>Voile posée (EVENT_LANDED) : bonus si le posé est à moins de 10 m du centre d'un terrain officiel,
        /// une seule fois par terrain (drapeau « precision_<terrain> » sauvegardé dans l'inventaire).</summary>
        public void Landed(Paraglider pg)
        {
            if (Suspended) return;
            var w = pg.PilotWorldPosition();
            ChMickair.Sim.Poi nearest = null;
            float best = float.MaxValue;
            foreach (var p in _o.Region.PoisOfType("landing"))
            {
                float d = Waypoint.Horizontal(p.X, p.Z, w.X, w.Z);
                if (d < best) { best = d; nearest = p; }
            }
            if (nearest == null) return;
            string flag = "precision_" + nearest.Id;
            int coins = FlightRewardMeter.PrecisionBonus(best, Inv.HasFlag(flag));
            if (coins == 0) return;
            Inv.Flags[flag] = true;
            Reward("REWARD_PRECISION", coins, CoinsWord(coins));
        }

        /// <summary>Ajoute des pièces gagnées en vol : message (arguments de la clé), son, sauvegarde.</summary>
        void Reward(string key, int coins, params object[] args)
        {
            Inv.Add("coin", coins);
            _o.Hud.Pickup(PlayTexts.F(key, args), PickupKind.Coin, 3.2f);   // v26 : pièces gagnées en vol : toast à l'icône de pièce
            GameAudio.Play(UiSound.Coin);
            PlayerInventory.Save();
        }

        /// <summary>Captures et essais sans pilote : montre un bilan d'exemple (rien n'est payé ni sauvegardé).</summary>
        public void ShowSampleBilanForTests(bool crashed = false)
        {
            var sample = new FlightSummary { DurationS = 1320f, DistanceM = 8400f, GainM = 1240f, ReliefS = 150f, Thermals = 3, Crashed = crashed };
            LastBilan = FlightBilans.Evaluate(sample);
            _panel.Show(LastBilan, new System.Collections.Generic.List<MilestoneKind> { MilestoneKind.Lift });
        }
    }
}
