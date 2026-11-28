using ChMickair.Game.Audio;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Récompenses de vol (v12, règles v17) : pièces gagnées en l'air, dans le sac partagé (PlayerInventory), sauvegardées à chaque gain.
//  - une pièce par 5 km parcourus ;
//  - une pièce par 150 m de gain d'altitude AU-DESSUS DU RECORD du vol (pas de repaiement d'une même ascendance) ;
//  - plafond de 20 pièces de vol par vol (distance et altitude) ;
//  - 5 pièces pour un atterrissage à moins de 10 m du centre d'un terrain officiel, une seule fois par terrain ;
//  - aucune pièce de vol pendant une leçon, une mission ou une compétition (Missions/Competitions.Active).
// Les pièces ramassées à pied sont gérées par le Hike &amp; Fly (HikeFlyGame).
namespace ChMickair.Game.World
{
    public sealed class RegionRewards
    {
        readonly ValleyBootstrap _o;
        readonly FlightRewardMeter _meter = new FlightRewardMeter();
        SN.Vector3 _prevPos;
        bool _hasPrev;
        bool _freshFlight = true;   // le prochain vol en l'air commence un nouveau compte (décollage depuis le sol)
        bool _capNoted;
        float _flownM;

        /// <summary>Inventaire partagé (sac et pièces).</summary>
        public Inventory Inv => PlayerInventory.Shared;

        public RegionRewards(ValleyBootstrap owner)
        {
            _o = owner;
        }

        /// <summary>« 1 pièce » ou « 5 pièces » (accord, v20).</summary>
        static string CoinsWord(int n) => ChMickair.Sim.TextFormat.Coins(n, Loc.Get);

        /// <summary>Vrai pendant une leçon, une mission ou une compétition : le vol ne rapporte alors aucune pièce.</summary>
        bool Suspended => _o.Missions.Active || _o.Competitions.Active;

        // ------------------------------------------------------------------ en vol

        /// <summary>Chaque pas de vol : distance parcourue et gain d'altitude au-dessus du record du vol.</summary>
        public void FlightStep(Paraglider pg)
        {
            var st = pg.CurrentState;
            if (st != Paraglider.State.Flying)
            {
                _hasPrev = false;
                // Un arbre n'interrompt pas le vol ; poser, se crasher ou repartir du sol en commence un autre.
                if (st != Paraglider.State.InTree) _freshFlight = true;
                return;
            }
            if (_freshFlight)
            {
                _meter.StartFlight();
                _flownM = 0f;
                _capNoted = false;
                _freshFlight = false;
            }
            var p = pg.PilotWorldPosition();
            float alt = (float)pg.Altitude();
            if (!_hasPrev)
            {
                _prevPos = p;
                _meter.NoteAltitude(alt);
                _hasPrev = true;
                return;
            }
            float dh = Waypoint.Horizontal(p.X, p.Z, _prevPos.X, _prevPos.Z);
            _prevPos = p;
            if (Suspended)
            {
                _meter.NoteAltitude(alt);
                return;
            }
            _flownM += dh;
            int coins = _meter.AddDistance(dh);
            if (coins > 0) Reward("REWARD_DISTANCE", coins, Mathf.FloorToInt(_flownM / 1000f), CoinsWord(coins));

            coins = _meter.AddAltitude(alt);
            if (coins > 0) Reward("REWARD_LIFT", coins, Mathf.RoundToInt(_meter.LiftM), CoinsWord(coins));
            if (_meter.FlightCapReached && !_capNoted)
            {
                _capNoted = true;
                _o.Hud.Message(PlayTexts.F("REWARD_CAP", CoinsWord(FlightRewardMeter.FlightCapCoins)), 5f);
            }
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

        /// <summary>Mesure des récompenses de vol (captures : tests sans pilote).</summary>
        public void AddFlightDistanceForTests(float m)
        {
            _flownM += m;
            int coins = _meter.AddDistance(m);
            if (coins > 0) Reward("REWARD_DISTANCE", coins, Mathf.FloorToInt(_flownM / 1000f), CoinsWord(coins));
        }
    }
}
