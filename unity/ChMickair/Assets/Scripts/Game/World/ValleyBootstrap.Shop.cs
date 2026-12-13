using System;
using System.Globalization;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Sim;

// Équipement de la boutique (partie de ValleyBootstrap) : le parapente simulé prend la voile équipée, la vue
// reprend son dessin. Changer de voile ne se fait qu'à pied, voile rangée (la simulation fixe la voile à sa
// construction : on en fabrique une nouvelle, comme au départ de la scène).
namespace ChMickair.Game
{
    public sealed partial class ValleyBootstrap
    {
        /// <summary>Voile et sellette simulées (pour savoir si le parapente doit être refait : la sellette cocon change la traînée).</summary>
        string _gliderArticle = ShopCatalog.DefaultWing + "|" + ShopCatalog.DefaultHarness;

        /// <summary>Le parapente peut changer de voile : à pied, voile rangée dans le sac.</summary>
        public bool CanChangeWing => CurrentMode == PlayMode.Hike && Parapente != null && Parapente.Stowage == Paraglider.WingStowage.Packed;

        /// <summary>Parapente simulé pour une voile : mêmes réglages que le premier lancement de la scène.</summary>
        Paraglider MakeGlider(WingSpec spec, Inventory inv)
        {
            _gliderArticle = GliderSignature(inv);
            var pg = new Paraglider(spec, Region.Hf, Weather)
            {
                Obstacles = _obstacles,
                LakeLevel = Region.LakeLevel,
                PilotMass = GearLoadout.SimPilotMass(inv, GameSettings.PilotKg),
            };
            pg.Rescue.Equipped = GearLoadout.HasRescue(inv);   // secours porté (v19)
            pg.Harness = ShopCatalog.HarnessOf(inv);            // sellette (v30) : bascule, roulis, protection
            return pg;
        }

        /// <summary>Avertissement « voile au-dessus de ton niveau » (v30) : la voile demande plus que le brevet du pilote ;
        /// null si elle convient. wingArticle : voile comptée à la place de la voile portée (aperçu d'achat).</summary>
        public static string WingLevelWarning(Inventory inv, string wingArticle = null)
        {
            string wing = wingArticle ?? inv.Worn(ShopSlot.Wing);
            if (!ShopCatalog.Exists(wing)) return null;
            return GearLevels.WingWarning(ShopCatalog.Get(wing).ModelKey, GearLevels.PilotLevel(inv), Loc.Get);
        }

        /// <summary>Masse du pilote confiée au simulateur (Paraglider.PilotMass) : pilote nu, équipement porté et accessoires,
        /// voile exclue (le simulateur ajoute la voile). Affectée avant l'étalage : ApplyMasses la lit à chaque
        /// étalage et à chaque mise en vol directe. Sans effet sur un vol en cours (on n'équipe qu'à pied).</summary>
        void SyncPilotMass(Inventory inv)
        {
            if (Parapente != null)
            {
                Parapente.PilotMass = GearLoadout.SimPilotMass(inv, GameSettings.PilotKg);
                Parapente.Rescue.Equipped = GearLoadout.HasRescue(inv);   // secours porté ou remisé (v19)
                Parapente.Harness = ShopCatalog.HarnessOf(inv);            // sellette portée (v30)
            }
        }

        static string GliderSignature(Inventory inv) => inv.Worn(ShopSlot.Wing) + "|" + inv.Worn(ShopSlot.Harness);

        /// <summary>Plage de PTV de la voile et masse en vol, en clair : « Ta voile vole bien entre 75 et 95 kg ; toi + matériel :
        /// 85,5 kg (pilote 75 kg, réglable dans Réglages) ». wingArticle : voile comptée à la place de la voile portée (aperçu
        /// d'achat) ; null : la voile portée.</summary>
        public static string MassLine(Inventory inv, string wingArticle = null)
        {
            var spec = WingSpecFor(inv, wingArticle);
            float pilot = GameSettings.PilotKg;
            return Loc.F("INV_MASS_PTV", (int)spec.PtvMin, (int)spec.PtvMax,
                         Kg(GearLoadout.FlightMass(inv, pilot, wingArticle)), (int)pilot);
        }

        /// <summary>« Hors PTV : voile sous-chargée (…) » ou « surchargée (…) » si la masse en vol sort de la plage de PTV de la
        /// voile, suivi de la taille qui corrige (« Une taille S conviendrait. ») quand une taille du même modèle convient ; null
        /// si la masse est dans la plage. wingArticle : voile comptée à la place de la voile portée (aperçu d'achat).</summary>
        public static string PtvWarning(Inventory inv, string wingArticle = null)
        {
            var spec = WingSpecFor(inv, wingArticle);
            float pilot = GameSettings.PilotKg;
            float total = GearLoadout.FlightMass(inv, pilot, wingArticle);
            var state = GearLoadout.PtvCheck(total, spec);
            if (state == PtvState.InRange) return null;
            string key = state == PtvState.Under ? "PTV_UNDER" : "PTV_OVER";
            string fix = WingFit.FixSize(inv, wingArticle ?? inv.Worn(ShopSlot.Wing), pilot);
            return Loc.F(key, (int)Math.Round(total), (int)spec.PtvMin, (int)spec.PtvMax)
                   + (fix != null ? Loc.F("PTV_FIX_SIZE", fix) : "");
        }

        /// <summary>Rappel court en vol, tant qu'on est hors PTV (le HUD le montre en permanence, pas seulement au décollage) ;
        /// null si la voile équipée est dans sa plage.</summary>
        public static string PtvHudLine(Inventory inv)
        {
            var spec = ShopCatalog.EquippedWing(inv);
            float total = GearLoadout.FlightMass(inv, GameSettings.PilotKg);
            var state = GearLoadout.PtvCheck(total, spec);
            if (state == PtvState.InRange) return null;
            return Loc.F(state == PtvState.Under ? "PTV_HUD_UNDER" : "PTV_HUD_OVER", (int)Math.Round(total), (int)spec.PtvMin, (int)spec.PtvMax);
        }

        static WingSpec WingSpecFor(Inventory inv, string wingArticle)
            => wingArticle != null ? ShopCatalog.WingSpecOf(wingArticle) : ShopCatalog.EquippedWing(inv);

        /// <summary>Nombre à une décimale, à la langue de l'interface (virgule en français et en espagnol).</summary>
        public static string Kg(float v)
        {
            string s = v.ToString("F1", CultureInfo.InvariantCulture);
            return Loc.Code == "en" ? s : s.Replace('.', ',');
        }

        /// <summary>Applique l'équipement de l'inventaire : couleurs (pilote, randonneur) et voile simulée. Une voile
        /// différente ne remplace le parapente qu'à pied (CanChangeWing) ; la vue repart avec le dessin du coloris.</summary>
        public void ApplyEquipment(Inventory inv)
        {
            GearLook.Apply(inv);
            SyncPilotMass(inv);
            if (Parapente != null && GliderSignature(inv) != _gliderArticle && CanChangeWing)
            {
                Parapente = MakeGlider(ShopCatalog.SimulatedWing(inv), inv);
                Parapente.IncidentsEnabled = GameSettings.Incidents;
                Parapente.Atmosphere = Weather;
                WingBackInBag();
            }
            DestroyWing();
        }
    }
}
