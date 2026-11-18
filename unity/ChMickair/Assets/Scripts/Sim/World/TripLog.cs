using System;
using System.Collections.Generic;
using System.Numerics;

// Récompense de trajet (v25) : arriver à pied ou à vélo à un lieu (décollage, sommet, refuge, village, atterrissage…)
// depuis son point de départ rapporte des pièces, selon la distance et le dénivelé montant parcourus.
//
// Règles :
//  - le trajet part du dernier lieu atteint (ou du point de départ, ou du point où l'on a été déposé) ;
//  - un transport (navette, minibus, téléphérique) ou un vol remet le trajet à zéro : il repart du point où l'on est posé ;
//  - une téléportation (« Aller à… », « Reprendre où tu étais », carte) remet aussi le trajet à zéro, au point d'arrivée ;
//  - le lieu qu'on vient de quitter ne paie pas (pas d'aller-retour lucratif) ;
//  - un même lieu ne paie qu'une fois par heure de jeu (PlaceCooldownS) : plafond par lieu et par période ;
//  - un lieu où l'on commence (point de départ) ne paie pas, et le gain est plafonné par arrivée (MaxPerArrival).
// Barème : à pied, 1 pièce par 500 m parcourus et par 100 m de montée ; à vélo, plus bas par mètre : 1 pièce par 1 km et par
// 150 m de montée (la montée compte). Les deux se cumulent si le trajet mêle la marche et le vélo.
// Pure (sans Unity) : le moteur appelle Step à chaque pas (ou à quelques dixièmes de seconde) avec l'avance mesurée.
namespace ChMickair.Sim
{
    /// <summary>Mode de déplacement d'un pas : à pied, à vélo, ou dans un transport (navette, cabine, vol…).</summary>
    public enum TripMode { Foot, Bike, Transport }

    /// <summary>Barème et réglages des trajets (v25).</summary>
    public static class TripRewards
    {
        public const double FootDistPerCoinM = 500.0, FootAscPerCoinM = 100.0;
        public const double BikeDistPerCoinM = 1000.0, BikeAscPerCoinM = 150.0;
        /// <summary>Plafond de pièces par arrivée.</summary>
        public const int MaxPerArrival = 40;
        /// <summary>Rayon d'arrivée à un lieu (m).</summary>
        public const float ArriveRadiusM = 25f;
        /// <summary>Un lieu ne paie qu'une fois par heure de jeu (temps de jeu, s).</summary>
        public const double PlaceCooldownS = 3600.0;
        /// <summary>Trajet affiché (indicateur) à partir de ce chemin (m).</summary>
        public const double ShownFromM = 20.0;

        /// <summary>Pièces pour un trajet : foot = à pied, sinon à vélo. Ne compte que ce qui est donné (pas de négatif).</summary>
        public static int Coins(double distM, double ascM, bool bike)
        {
            double d = bike ? BikeDistPerCoinM : FootDistPerCoinM;
            double a = bike ? BikeAscPerCoinM : FootAscPerCoinM;
            return (int)Math.Floor(Math.Max(0.0, distM) / d) + (int)Math.Floor(Math.Max(0.0, ascM) / a);
        }
    }

    /// <summary>Résultat d'une arrivée à un lieu : id du lieu, pièces gagnées (0 = rien), trajet (m, m de montée), à vélo ou non.</summary>
    public struct TripArrival
    {
        public string PlaceId;
        public int Coins;
        public double DistM, AscM;
        public bool Bike;
    }

    public sealed class TripLog
    {
        readonly IList<Poi> _pois;
        /// <summary>Lieu de départ du trajet en cours (vide : aucun lieu, point de départ hors lieu).</summary>
        public string OriginId = "";
        /// <summary>Lieu quitté juste avant (ne paie pas au retour).</summary>
        public string PrevId = "";
        public double DistFootM, AscFootM, DistBikeM, AscBikeM;
        bool _inTransport;

        public TripLog(IList<Poi> pois)
        {
            _pois = pois;
        }

        /// <summary>Distance (m) et montée (m) du trajet en cours, à pied et à vélo.</summary>
        public double DistM => DistFootM + DistBikeM;
        public double AscM => AscFootM + AscBikeM;

        /// <summary>Trajet valide à afficher : marche (ou vélo) depuis le dernier lieu, sans transport, avec du chemin fait.</summary>
        public bool Valid => !_inTransport && DistM >= TripRewards.ShownFromM;

        /// <summary>Lieu le plus proche de `xz` à moins de ArriveRadiusM (null si aucun).</summary>
        public Poi PlaceAt(Vector2 xz)
        {
            Poi best = null;
            float bestD = TripRewards.ArriveRadiusM;
            foreach (var p in _pois)
            {
                float d = Vector2.Distance(new Vector2(p.X, p.Z), xz);
                if (d <= bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>Repart d'ici : le trajet part de `xz` (lieu voisin éventuel, sinon point de départ). Remise à zéro.</summary>
        public void Reset(Vector2 xz)
        {
            var p = PlaceAt(xz);
            OriginId = p != null ? p.Id : "";
            PrevId = "";
            ClearDistances();
            _inTransport = false;
        }

        void ClearDistances()
        {
            DistFootM = AscFootM = DistBikeM = AscBikeM = 0.0;
        }

        /// <summary>Un pas : `mode` du déplacement, `xz` la position, et l'avance mesurée depuis le pas précédent (distance et
        /// montée, m). `inv` : pièces, et date du dernier paiement de chaque lieu. Renvoie l'arrivée, si un lieu est atteint
        /// (Coins = 0 quand rien n'est payé, le trajet repart quand même de ce lieu).</summary>
        public TripArrival Step(TripMode mode, Vector2 xz, double dDistM, double dAscM, Inventory inv)
        {
            var none = new TripArrival { PlaceId = "" };
            if (mode == TripMode.Transport)
            {
                // Un transport efface le trajet à pied en cours : ce qu'on a marché avant d'embarquer ne compte plus.
                if (!_inTransport) { _inTransport = true; ClearDistances(); }
                return none;
            }
            if (_inTransport)
            {
                // Arrivée d'un transport ou d'un vol : le trajet repart du point où l'on est posé (l'avance de ce pas est écartée).
                Reset(xz);
                return none;
            }
            if (dDistM > 0.0 || dAscM > 0.0)
            {
                if (mode == TripMode.Bike) { DistBikeM += dDistM; AscBikeM += Math.Max(0.0, dAscM); }
                else { DistFootM += dDistM; AscFootM += Math.Max(0.0, dAscM); }
            }
            var p = PlaceAt(xz);
            if (p == null || p.Id == OriginId) return none;
            double last = inv.PaidAt(p.Id);
            bool cooled = double.IsNaN(last) || inv.PlayS - last >= TripRewards.PlaceCooldownS;
            int coins = 0;
            if (p.Id != PrevId && cooled)
            {
                coins = Math.Min(TripRewards.MaxPerArrival,
                                 TripRewards.Coins(DistFootM, AscFootM, false) + TripRewards.Coins(DistBikeM, AscBikeM, true));
                if (coins > 0) inv.SetPaidAt(p.Id, inv.PlayS);
            }
            var result = new TripArrival
            {
                PlaceId = p.Id, Coins = coins, DistM = DistM, AscM = AscM, Bike = DistBikeM > DistFootM,
            };
            PrevId = OriginId;
            OriginId = p.Id;
            ClearDistances();
            return result;
        }
    }
}
