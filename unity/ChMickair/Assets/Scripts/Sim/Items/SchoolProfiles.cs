using System;

// Chantier 1b (L4) : profil du pilote lu dans l'inventaire pour le moniteur (SchoolCoach). Dans Sim/Items parce qu'il lit l'inventaire
// et la boutique ; SchoolProfile et SchoolCoach (Sim/Missions) n'en dépendent pas.
namespace ChMickair.Sim
{
    public static class SchoolProfiles
    {
        /// <summary>Plage de PTV de la voile équipée avec le poids du pilote (matériel porté compris), et parakites possédés.</summary>
        public static SchoolProfile From(Inventory inv, float pilotKg)
        {
            var p = new SchoolProfile();
            if (inv == null) return p;
            var spec = ShopCatalog.EquippedWing(inv);
            p.WingOutOfPtv = GearLoadout.PtvCheck(GearLoadout.FlightMass(inv, pilotKg), spec) != PtvState.InRange;
            foreach (var m in WingRange.Models)
                if (WingAdvice.FamilyOf(m) == WingFamily.Parakite && inv.OwnsModel(m.Key)) { p.OwnsParakite = true; break; }
            return p;
        }
    }
}
