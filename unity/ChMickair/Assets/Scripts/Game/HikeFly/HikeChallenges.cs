using System;
using ChMickair.Sim;
using ChMickair.Game.UI;
using SN = System.Numerics;

// Défis libres de la vallée (v32) : sommets validés en marche ou en vol, photos cadrées à la touche O. La logique (rayons,
// tranches d'altitude, cadrages, progression) est dans Sim/Missions/Challenges.cs ; ici, les paiements, les messages et la
// sauvegarde. HikeFlyGame appelle SummitStep à chaque pas de marche (CheckPlaces) et de vol (FlightStep), et Photo à la touche O.
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeChallenges
    {
        readonly RegionData _region;
        readonly Inventory _inv;
        readonly Action<string, float> _toast;
        readonly Action<string, float> _pickup;
        readonly Action _save;
        readonly Action _cue;

        /// <summary>`toast` : message en file (texte long) ; `pickup` : affichage immédiat, près des pièces (la photo réagit tout de suite).</summary>
        public HikeChallenges(RegionData region, Inventory inv, Action<string, float> toast, Action<string, float> pickup, Action save, Action cue)
        {
            _region = region;
            _inv = inv;
            _toast = toast;
            _pickup = pickup;
            _save = save;
            _cue = cue;
            Progress = new ChallengeProgress(inv.Flags);
        }

        /// <summary>Progression des défis (lecture seule pour l'onglet Défis).</summary>
        public ChallengeProgress Progress { get; }

        /// <summary>Un pas de marche ou de vol (position de la simulation, y = altitude) : valide les sommets atteints.</summary>
        public void SummitStep(SN.Vector3 pos)
        {
            foreach (var c in SummitChallenges.All())
            {
                if (Progress.SummitDone(c.Id) || !SummitChallenges.Reached(c, _region, pos.X, pos.Y, pos.Z)) continue;
                Progress.RecordSummit(c.Id);
                _inv.Add("coin", c.Coins);
                _save();
                _cue();
                _toast(Loc.F("V32D_SUMMIT_DONE", Loc.Get(c.NameKey), HikeFlyGame.CoinsText(c.Coins)), 7f);
            }
        }

        /// <summary>Touche O (appareil photo) : valide les lieux cadrés (distance et direction de visée). `cable` : gare basse du
        /// téléphérique (pour la cible « téléphérique »). Renvoie vrai si au moins un défi a été réussi.</summary>
        public bool Photo(SN.Vector3 eye, SN.Vector3 forward, SN.Vector2? cable)
        {
            bool any = false;
            foreach (var c in PhotoChallenges.All())
            {
                if (Progress.PhotoDone(c.Id) || !PhotoChallenges.Framed(c, _region, cable, eye, forward)) continue;
                Progress.RecordPhoto(c.Id);
                _inv.Add("coin", c.Coins);
                any = true;
                _pickup("+" + HikeFlyGame.CoinsText(c.Coins), 2.5f);
                _toast(Loc.F("V32D_PHOTO_OK", Loc.Get(c.NameKey), HikeFlyGame.CoinsText(c.Coins)), 6f);
            }
            if (any)
            {
                _save();
                _cue();
            }
            else _toast(Loc.Get("V32D_PHOTO_NONE"), 4f);
            return any;
        }

        /// <summary>Nom affiché de la cible d'une photo : le lieu (POI) ou la gare basse du téléphérique.</summary>
        public static string TargetName(PhotoChallenge c, RegionData region)
        {
            if (c.Target == SummitChallenges.Cable) return Loc.Get("V32D_PHOTO_TARGET_CABLE");
            var p = region.Poi(c.Target);
            return p == null ? c.Target : Loc.PlaceName(p.Id, p.Name);
        }

        /// <summary>Nom affiché du point de départ conseillé d'un sommet : l'arrêt de navette du sentier (v33).</summary>
        public static string StartName(SummitChallenge c, RegionData region)
        {
            return Loc.PlaceName(c.Start, c.StartName);
        }

        /// <summary>Durée de marche estimée (h) de l'arrêt de navette au sommet, à une décimale près.</summary>
        public static string WalkHours(SummitChallenge c, RegionData region)
        {
            var top = region.Poi(c.Poi);
            double h = WalkPace.EstimateS(region, SummitChallenges.StartPos(c), new SN.Vector2(top.X, top.Z)) / 3600.0;
            return TextFormat.Decimal(h, 1, Loc.Code);
        }
    }
}
