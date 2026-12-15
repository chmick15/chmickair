using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;

// Voile prêtée par l'école (lot V33-LECONS) : les leçons du parcours speedfly se volent avec la Cometa 1 (LessonCatalog.
// LentWingModel). La simulation fixe la voile à sa construction : au départ de la leçon, à pied et voile au sac (après PutAt),
// le parapente est refait avec la voile prêtée ; la voile du joueur revient dès qu'aucune leçon ne la prête plus et que le
// pilote est à pied, voile rangée (ReturnLentWingIfIdle, chaque image). L'inventaire n'est jamais modifié.
namespace ChMickair.Game
{
    public sealed partial class ValleyBootstrap
    {
        /// <summary>Modèle de voile prêtée en ce moment (« » : la voile du joueur).</summary>
        string _lentWing = "", _lentSize = "";

        /// <summary>Voile prêtée en ce moment, ou « ».</summary>
        public string LentWing => _lentWing;

        /// <summary>Comme PlaceForLesson, avec la voile de la leçon : `model` prêté (« » : la voile du joueur). Le parapente est
        /// refait à pied, voile au sac, avant l'étalage.</summary>
        public bool PlaceForLessonWithWing(ChMickair.Sim.Poi p, WingStart start, string model, string size = "")
        {
            if (!TeleportAllowedNow()) return false;
            PutAt(p);
            SwapLentWing(model ?? "", size ?? "");
            _hud.Teleported(p);
            if (start == WingStart.Spread) SpreadAt(Walker.Position, p.HeadingDeg * Mathf.Deg2Rad, true);
            return true;
        }

        /// <summary>Voile prêtée rendue : à pied, voile rangée, sans leçon qui la prête (appelé chaque image).</summary>
        public void ReturnLentWingIfIdle(bool lessonNeedsIt)
        {
            if (_lentWing == "" || lessonNeedsIt || !CanChangeWing) return;
            SwapLentWing("", "");
        }

        /// <summary>Manche en ligne (speedfly : mini-voile imposée) : prête la voile `model` (« » : la voile du joueur revient). Le parapente est
        /// refait (le joueur est ensuite replacé en vol par StartFlightAt) ; la voile du joueur revient dès qu'il est posé et à pied.</summary>
        public void SetOnlineWing(string model) => SwapLentWing(model ?? "", "");

        void SwapLentWing(string model, string size)
        {
            if ((model == _lentWing && size == _lentSize) || Parapente == null) return;
            var inv = PlayerInventory.Shared;
            WingSpec spec = model == "" ? ShopCatalog.SimulatedWing(inv) : WingRange.SpecOf(model, size != "" ? size : LentSize(model, inv));
            bool incidents = Parapente.IncidentsEnabled;
            bool rescue = Parapente.Rescue.Equipped;
            Parapente = MakeGlider(spec, inv);
            Parapente.IncidentsEnabled = incidents;
            Parapente.Rescue.Equipped = rescue;
            Parapente.Atmosphere = Weather;
            _lentWing = model;
            _lentSize = size;
            WingBackInBag();
            DestroyWing();
            if (model != "")
            {
                var m = WingRange.Find(model);
                _hud.Message(model == ChMickair.Sim.LessonCatalog.SpeedflyWingModel || m == null ? Loc.Get("V33N2_WING_LENT")
                             : Loc.F("V33N4_WING_LENT", Loc.Get(m.NameKey), size), 5f);   // chantier 9 : voile de voltige prêtée, taille M
            }
        }

        /// <summary>Taille de la voile prêtée : celle dont la plage de PTV contient la masse en vol du pilote (M à défaut).</summary>
        static string LentSize(string model, Inventory inv)
        {
            float mass = GearLoadout.FlightMass(inv, GameSettings.PilotKg);
            foreach (var size in WingRange.Sizes)
            {
                var s = WingRange.SpecOf(model, size);
                if (mass >= s.PtvMin && mass <= s.PtvMax) return size;
            }
            return "M";
        }
    }
}
