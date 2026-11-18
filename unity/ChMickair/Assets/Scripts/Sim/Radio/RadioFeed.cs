using System;

// Messages radio en vol (accessoire « radio »). Partie PURE, testée hors Unity : la décision « quel message, quand »
// est ici ; le texte (Loc) et le bandeau « Radio : … » sont dans Game/UI/RadioBanner.
//
// Règles (pas de spam) :
//  - sans radio emportée (GearLoadout.HasRadio), aucun message ; hors vol, aucun message ;
//  - un message au plus toutes les MinGapS secondes ;
//  - bulletin météo : une première fois 20 s après le décollage, puis toutes les BulletinEveryS secondes ;
//    il donne le vent au sol et son évolution depuis le bulletin précédent (en hausse, en baisse, stable) ;
//  - alertes sur front seulement (pas à chaque image) : le vent au sol qui franchit WindUpKmh en montant, un
//    risque d'orage qui apparaît ; chacune a son délai de répétition ;
//  - direction de course : quand la consigne de la tâche de vol change (mission, compétition).
namespace ChMickair.Sim
{
    public enum RadioKind { Bulletin, BulletinOverdev, WindUp, Storm, Race }

    /// <summary>Un message : clé de texte (Loc), valeur (km/h) et tendance (+1 en hausse, 0 stable, −1 en baisse),
    /// ou, pour la direction de course, la clé de la consigne (ArgKey).</summary>
    public struct RadioLine
    {
        public RadioKind Kind;
        public float Kmh;
        public int Trend;
        public string ArgKey;
    }

    /// <summary>Ce que la radio sait de la partie à l'instant t (secondes de simulation).</summary>
    public struct RadioSnapshot
    {
        public double T;
        public bool InFlight;
        /// <summary>Vent au sol au point du pilote (km/h), sans les thermiques.</summary>
        public float GroundKmh;
        /// <summary>Risque de surdéveloppement (bulletin).</summary>
        public bool OverdevRisk;
        /// <summary>Risque d'orage : cumulus qui grossissent en fin de journée.</summary>
        public bool StormRisk;
        /// <summary>Consigne de la tâche de vol en cours (clé de texte), vide hors mission ou compétition.</summary>
        public string RaceObjectiveKey;
    }

    public sealed class RadioFeed
    {
        public const double MinGapS = 40.0;
        public const double FirstBulletinDelayS = 20.0;
        public const double BulletinEveryS = 150.0;
        public const double WindUpRepeatS = 300.0;
        public const double StormRepeatS = 480.0;
        public const double RaceRepeatS = 60.0;
        /// <summary>Vent au sol (km/h) au-dessus duquel la radio annonce qu'il forcit.</summary>
        public const float WindUpKmh = 14f;
        /// <summary>Hystérésis : le vent doit retomber sous WindUpKmh − WindUpHystKmh pour réarmer l'alerte.</summary>
        public const float WindUpHystKmh = 3f;
        /// <summary>Écart (km/h) sous lequel la tendance du vent est « stable ».</summary>
        public const float StableKmh = 2f;

        /// <summary>Radio emportée ? (GearLoadout.HasRadio, mis à jour à chaque image). Sans elle : silence.</summary>
        public bool Equipped;

        bool _flying;
        double _flightStartT;
        double _lastMessageT = double.NegativeInfinity;
        double _nextBulletinT = double.PositiveInfinity;
        float _lastBulletinKmh = float.NaN;
        bool _groundHigh;
        bool _stormSeen;
        bool _pendingWindUp, _pendingStorm;
        double _windUpReadyT = double.NegativeInfinity, _stormReadyT = double.NegativeInfinity, _raceReadyT = double.NegativeInfinity;
        string _raceKey = "";
        string _pendingRace = "";

        /// <summary>Overdevelopment du bulletin : même seuil que WeatherBulletin (Overdevelop &gt; 0,2).</summary>
        public static bool OverdevRisk(float overdevelop) => overdevelop > 0.2f;

        /// <summary>Orage possible : surdéveloppement marqué, cumulus humides, fin d'après-midi (16 h ou plus).</summary>
        public static bool StormRisk(float overdevelop, bool humid, float hourH) => humid && overdevelop > 0.2f && hourH >= 16f;

        /// <summary>Avance la radio d'une image. Renvoie le message à afficher, ou null.</summary>
        public RadioLine? Update(RadioSnapshot s)
        {
            if (!Equipped) return null;
            if (!s.InFlight)
            {
                _flying = false;
                return null;
            }
            if (!_flying)
            {
                _flying = true;
                _flightStartT = s.T;
                _nextBulletinT = s.T + FirstBulletinDelayS;
            }
            NoteState(s);

            if (s.T - _lastMessageT < MinGapS) return null;
            if (_pendingWindUp && s.T >= _windUpReadyT)
            {
                _pendingWindUp = false;
                _windUpReadyT = s.T + WindUpRepeatS;
                _lastMessageT = s.T;
                return new RadioLine { Kind = RadioKind.WindUp, Kmh = s.GroundKmh, Trend = 0, ArgKey = "" };
            }
            if (_pendingStorm && s.T >= _stormReadyT)
            {
                _pendingStorm = false;
                _stormReadyT = s.T + StormRepeatS;
                _lastMessageT = s.T;
                return new RadioLine { Kind = RadioKind.Storm, Kmh = 0f, Trend = 0, ArgKey = "" };
            }
            if (_pendingRace.Length > 0 && s.T >= _raceReadyT)
            {
                string key = _pendingRace;
                _pendingRace = "";
                if (key == s.RaceObjectiveKey)
                {
                    _raceReadyT = s.T + RaceRepeatS;
                    _lastMessageT = s.T;
                    return new RadioLine { Kind = RadioKind.Race, Kmh = 0f, Trend = 0, ArgKey = key };
                }
            }
            if (s.T >= _nextBulletinT)
            {
                int trend = Trend(s.GroundKmh);
                var kind = s.OverdevRisk ? RadioKind.BulletinOverdev : RadioKind.Bulletin;
                _lastBulletinKmh = s.GroundKmh;
                _nextBulletinT = s.T + BulletinEveryS;
                _lastMessageT = s.T;
                return new RadioLine { Kind = kind, Kmh = s.GroundKmh, Trend = trend, ArgKey = "" };
            }
            return null;
        }

        /// <summary>Met à jour les fronts (vent qui forcit, orage, consigne de course) sans rien émettre.</summary>
        void NoteState(RadioSnapshot s)
        {
            if (!_groundHigh && s.GroundKmh >= WindUpKmh)
            {
                _groundHigh = true;
                _pendingWindUp = true;
            }
            else if (_groundHigh && s.GroundKmh < WindUpKmh - WindUpHystKmh) _groundHigh = false;

            if (s.StormRisk && !_stormSeen) _pendingStorm = true;
            _stormSeen = s.StormRisk;

            if (s.RaceObjectiveKey != _raceKey)
            {
                _raceKey = s.RaceObjectiveKey ?? "";
                if (_raceKey.Length > 0) _pendingRace = _raceKey;
            }
        }

        int Trend(float kmh)
        {
            if (float.IsNaN(_lastBulletinKmh)) return 0;
            float d = kmh - _lastBulletinKmh;
            if (Math.Abs(d) < StableKmh) return 0;
            return d > 0f ? 1 : -1;
        }

    }
}
