using System;
using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;

// Remontées de la vallée (v33, lot V33-REFUGE) : le téléphérique, et deux télésièges qui rapprochent les sommets du
// Venturi et du Cumulus. Chaque remontée est une boucle (CableCar) décrite par un LiftSpec ; LiftNetwork les réunit pour
// que le jeu les pilote comme une seule : une seule ligne est « active » à la fois (celle où le randonneur attend, monte
// ou descend), les autres tournent sans passager.
//
// Télésièges : 2,3 m/s (vitesse réelle d'un télésiège de station, ~8,3 km/h), sièges de 2 ou 4 places, un passage
// payé en pièces (Fare, comme la navette : 2 pièces ; un télésiège est plus long, 3 pièces), ouverts de jour (8 h à
// 17 h 30). Le téléphérique reste à forfait (cable_pass), toujours ouvert.
namespace ChMickair.Sim
{
    /// <summary>Description d'une remontée : gares (xz), vitesse, espacement des sièges, prix, plage d'ouverture.</summary>
    public sealed class LiftSpec
    {
        public string Id = "", Name = "";
        /// <summary>Gares (x, z) : aval et amont. Le relief donne l'altitude (CableCar).</summary>
        public Vector2 Bottom, Top;
        /// <summary>Vitesse de la boucle (m/s).</summary>
        public float SpeedMs;
        /// <summary>Distance visée entre deux sièges ou cabines (m).</summary>
        public float CabinSpacing;
        /// <summary>Pièces par passage. 0 : forfait « cable_pass » (téléphérique).</summary>
        public int Fare;
        /// <summary>Télésiège (sièges) ou téléphérique (cabines).</summary>
        public bool Chair;
        /// <summary>Places par siège (télésiège) : 2 ou 4.</summary>
        public int Seats;
        /// <summary>Plage d'ouverture (h). OpenToH ≤ OpenFromH : toujours ouvert.</summary>
        public float OpenFromH, OpenToH;

        /// <summary>Le téléphérique Saint-Aile → Cumulus (CableCar.StationSites).</summary>
        public static LiftSpec Cable((Vector2 Bottom, Vector2 Top) sites) => new LiftSpec
        {
            Id = "cable", Name = "Téléphérique", Bottom = sites.Bottom, Top = sites.Top,
            SpeedMs = CableCar.CableSpeed, CabinSpacing = CableCar.CableCabinSpacing, Fare = 0, Chair = false,
            Seats = 0, OpenFromH = 0f, OpenToH = 0f,
        };

        /// <summary>Vrai si la remontée est ouverte à l'heure `hour` (h, 5 à 21 dans la journée jouable).</summary>
        public bool IsOpen(float hour) => OpenToH <= OpenFromH || (hour >= OpenFromH && hour < OpenToH);
    }

    /// <summary>Les deux télésièges de v33 (le téléphérique est à part, CableCar.StationSites).</summary>
    public static class ChairliftCatalog
    {
        public const string VenturiId = "telesiege_venturi", CumulusId = "telesiege_cumulus";
        /// <summary>Vitesse (m/s), espacement des sièges (m), prix (pièces) et ouverture (h) des télésièges.</summary>
        public const float SpeedMs = 2.3f, SeatSpacing = 90f, OpenFromH = 8f, OpenToH = 17.5f;
        public const int Fare = 3;

        /// <summary>Gares du télésiège du Venturi : aval à 40 m du parking (1 705 m, hors du sentier), amont à 2 476 m, sur la crête (≈ 73 min de
        /// marche jusqu'au sommet, cible ≤ 1 h 30). Le télésiège du Cumulus part du plateau du parking du Cumulus et monte
        /// à 2 660 m (≈ 102 min jusqu'au sommet, cible ≤ 2 h ; à 2 400 m, il faudrait 2 h 17). Docs : audit-defis-v33.md.</summary>
        public static LiftSpec[] All() => new[]
        {
            new LiftSpec
            {
                Id = VenturiId, Name = "Télésiège du Venturi", Bottom = new Vector2(9380f, 5130f), Top = new Vector2(11000f, 6330f),
                SpeedMs = SpeedMs, CabinSpacing = SeatSpacing, Fare = Fare, Chair = true, Seats = 4,
                OpenFromH = OpenFromH, OpenToH = OpenToH,
            },
            new LiftSpec
            {
                Id = CumulusId, Name = "Télésiège du Cumulus", Bottom = new Vector2(3370f, -3880f), Top = new Vector2(2250f, -5440f),
                SpeedMs = SpeedMs, CabinSpacing = SeatSpacing, Fare = Fare, Chair = true, Seats = 2,
                OpenFromH = OpenFromH, OpenToH = OpenToH,
            },
        };

        /// <summary>Le réseau complet : téléphérique (indice 0), puis les deux télésièges.</summary>
        public static LiftNetwork Network(RegionData region)
        {
            var lines = new List<CableCar> { new CableCar(region) };
            foreach (var spec in All()) lines.Add(new CableCar(region, spec));
            return new LiftNetwork(lines);
        }
    }

    /// <summary>Ensemble des remontées, piloté comme une seule : une ligne est active (attente, approche, cabine), les autres
    /// tournent. Même surface que CableCar pour ce que le jeu utilise (Busy, Waiting, Riding, Step, SpeedMult…).</summary>
    public sealed class LiftNetwork
    {
        /// <summary>Lignes : indice 0 = téléphérique, puis les télésièges.</summary>
        public readonly List<CableCar> Lines;
        /// <summary>Ligne sur laquelle le randonneur est engagé (attente, approche, cabine), ou null.</summary>
        public CableCar Active { get; private set; }

        public LiftNetwork(IEnumerable<CableCar> lines)
        {
            Lines = new List<CableCar>(lines);
            if (Lines.Count == 0) throw new ArgumentException("Au moins une remontée.", nameof(lines));
        }

        /// <summary>Le téléphérique (ligne 0).</summary>
        public CableCar Cable => Lines[0];
        public bool Busy => Active != null && Active.Busy;
        public bool Waiting => Active != null && Active.Waiting;
        public bool Riding => Active != null && Active.Riding;
        public CablePhase Phase => Active == null ? CablePhase.Idle : Active.Phase;
        public float Progress => Active == null ? 0f : Active.Progress;
        public float RideRemainingS => Active == null ? 0f : Active.RideRemainingS;
        /// <summary>Ouverture des portes de la cabine active (0 fermées, 1 ouvertes).</summary>
        public float DoorOpen => Active == null ? 0f : Active.DoorOpen;
        /// <summary>v33 (V33-SIEGE) : 0 debout … 1 assis sur le siège de la ligne active (CableCar.SeatedFraction).</summary>
        public float SeatedFraction => Active == null ? 0f : Active.SeatedFraction;

        /// <summary>Accélération de toutes les boucles ensemble (R, Maj).</summary>
        public float SpeedMult
        {
            get => Active == null ? 1f : Active.SpeedMult;
            set { foreach (var l in Lines) l.SpeedMult = value; }
        }

        public bool NearStation(Vector3 pos)
        {
            foreach (var l in Lines) if (l.NearStation(pos)) return true;
            return false;
        }

        /// <summary>Ligne dont une gare est à portée de pos (la première trouvée), ou null.</summary>
        public CableCar LineAt(Vector3 pos)
        {
            foreach (var l in Lines) if (l.NearStation(pos)) return l;
            return null;
        }

        /// <summary>"up" / "down" si on peut monter dans la ligne proche (raison : Refusal), "" sinon. `line` : la ligne trouvée.</summary>
        public string CanBoard(Vector3 pos, Inventory inv, float hour, out CableCar line)
        {
            line = null;
            foreach (var l in Lines)
            {
                if (!l.NearStation(pos)) continue;
                line = l;
                return l.CanBoard(pos, inv, hour);
            }
            return "";
        }

        /// <summary>Raison du refus à la gare la plus proche de pos (None si on peut monter, ou si aucune gare n'est proche).</summary>
        public LiftRefusal RefusalAt(Vector3 pos, Inventory inv, float hour)
        {
            var l = LineAt(pos);
            return l == null ? LiftRefusal.None : l.Refusal(inv, hour);
        }

        /// <summary>Demande l'embarquement sur `line`, vers le haut (up) ou le bas.</summary>
        public void Board(CableCar line, bool up)
        {
            if (Active != null) return;
            Active = line;
            line.Board(up);
        }

        /// <summary>Quitter le quai annule l'attente (sans effet une fois la cabine en approche).</summary>
        public void CancelBoard()
        {
            if (Active == null) return;
            Active.CancelBoard();
            if (Active.Phase == CablePhase.Idle) Active = null;
        }

        /// <summary>Un pas de simulation de toutes les lignes. Vrai à l'arrivée de la ligne active (une seule fois).</summary>
        public bool Step(float dt)
        {
            bool arrived = false;
            foreach (var l in Lines)
            {
                bool a = l.Step(dt);
                if (a && l == Active) arrived = true;
            }
            if (Active != null && Active.Phase == CablePhase.Idle) Active = null;
            return arrived;
        }

        public double SkipWait() => Active == null ? 0.0 : Active.SkipWait();
        public double SkipRide() => Active == null ? 0.0 : Active.SkipRide();
        public Vector3 PilotPosition() => (Active ?? Cable).PilotPosition();
        public Vector3 ArrivalPoint() => (Active ?? Cable).ArrivalPoint();

        /// <summary>Quais de toutes les lignes (hauteur du plancher au point xz, −∞ hors quai).</summary>
        public float DeckLevel(Vector2 xz)
        {
            float h = float.NegativeInfinity;
            foreach (var l in Lines) h = Math.Max(h, l.DeckLevel(xz));
            return h;
        }
    }
}
