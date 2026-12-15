using System;
using System.Collections.Generic;

// Description d'une session (socle multijoueur, partie PURE) : tout ce qu'il faut pour
// reconstruire EXACTEMENT le même monde chez tous les clients.
//
// La salle multijoueur ne transporte pas de monde : elle transporte cette description —
// région, préréglage météo, graine, heure de départ simulée, liste des pilotes (voile, taille).
// La météo est analytique, fonction de (préréglage, graine, temps) ; le relief vient des
// données cuites de la région : quelques centaines d'octets suffisent. C'est la décision déjà
// écrite dans `docs/fr/decisions-techniques.md` (« météo partageable en multijoueur »).
//
// Sérialisation en JSON (JsonWriter/MiniJson, déjà dans le Sim) : ordre des champs fixé ici,
// donc l'encodage est déterministe et comparable octet à octet entre clients.
namespace ChMickair.Sim
{
    public sealed class NetPilotEntry
    {
        public string Id = "";         // identifiant stable du pilote dans la session
        public string Name = "";       // pseudo affiché
        public string WingModel = "";  // modèle du catalogue (WingRange)
        public string Size = "M";      // S / M / L

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            { "id", Id }, { "name", Name }, { "wing", WingModel }, { "size", Size },
        };

        public static NetPilotEntry FromJson(Dictionary<string, object> d) => new NetPilotEntry
        {
            Id = MiniJson.S(d, "id"),
            Name = MiniJson.S(d, "name"),
            WingModel = MiniJson.S(d, "wing"),
            Size = MiniJson.S(d, "size", "M"),
        };
    }

    public sealed class NetSessionConfig
    {
        public string RegionId = "";       // région cuite (region.json), ex. « ceillac »
        public string WeatherPreset = "";  // préréglage météo, ex. « blue_morning »
        public int WeatherSeed = 1;        // graine de la météo et des thermiques
        public double StartSimTime;        // heure simulée au départ de la manche (s)
        public long StartTick;             // tick de simulation du départ commun (compte à rebours)
        public readonly List<NetPilotEntry> Pilots = new List<NetPilotEntry>();

        // v34 (chantier 3) : règles de la manche en ligne (docs/fr/regles-disciplines-en-ligne.md § 4). Champs absents = défauts.
        /// <summary>Nombre maximal de concurrents par salle, humains et IA de remplissage confondus (décision client § 9.3).</summary>
        public const int MaxPlayers = 6;
        /// <summary>Discipline : speedfly, altitude, slalom, soaring, precision.</summary>
        public string Discipline = "precision";
        /// <summary>Épreuve du catalogue en ligne (vide : celle de la discipline).</summary>
        public string EventId = "";
        /// <summary>Durée de la manche (s) ; 0 = défaut de la discipline.</summary>
        public int DurationS;
        public int Rounds = 1;
        public int Laps = 1;
        /// <summary>IA de remplissage : niveau (AiLevel, 0 à 2) et nombre souhaité (réduit par les humains).</summary>
        public int AiLevel;
        public int AiCount = 3;
        /// <summary>Vrai si le JSON décodé avait plus de MaxPlayers pilotes (salle refusée).</summary>
        public bool Overflow { get; private set; }

        /// <summary>Ajoute un pilote ; faux si la salle est pleine (6 max).</summary>
        public bool TryAddPilot(NetPilotEntry p)
        {
            if (Pilots.Count >= MaxPlayers) return false;
            Pilots.Add(p);
            return true;
        }

        /// <summary>Clé de texte de l'erreur de la salle, ou « » : `NET_ROOM_FULL` si plus de 6 pilotes (ou 6 humains + IA).</summary>
        public string Validate()
        {
            if (Overflow || Pilots.Count > MaxPlayers) return "NET_ROOM_FULL";
            if (Pilots.Count == 0) return "NET_CODE_INVALID";
            return "";
        }

        /// <summary>IA de remplissage réellement ajoutées : le souhait, plafonné aux places libres.</summary>
        public int FillAiCount => Math.Max(0, Math.Min(AiCount, MaxPlayers - Pilots.Count));

        public string Encode()
        {
            var pilots = new List<object>();
            foreach (var p in Pilots) pilots.Add(p.ToJson());
            return JsonWriter.Write(new Dictionary<string, object>
            {
                { "region", RegionId },
                { "preset", WeatherPreset },
                { "seed", WeatherSeed },
                { "startSimTime", StartSimTime },
                { "startTick", (double)StartTick },
                { "pilots", pilots },
                { "discipline", Discipline },
                { "event", EventId },
                { "durationS", DurationS },
                { "rounds", Rounds },
                { "laps", Laps },
                { "aiLevel", AiLevel },
                { "aiCount", AiCount },
            });
        }

        static double D(Dictionary<string, object> d, string k, double def) => d.TryGetValue(k, out var v) && v is double x ? x : def;

        public static NetSessionConfig Decode(string json)
        {
            var c = new NetSessionConfig();
            Dictionary<string, object> d;
            try { d = MiniJson.Parse(json) as Dictionary<string, object>; }
            catch (Exception) { return c; }   // JSON invalide (transport corrompu) : salle vide, la session refusera
            if (d == null) return c;
            c.RegionId = MiniJson.S(d, "region");
            c.WeatherPreset = MiniJson.S(d, "preset");
            c.WeatherSeed = (int)D(d, "seed", 1.0);   // double : une graine de 31 bits ne tient pas dans un float
            c.StartSimTime = D(d, "startSimTime", 0.0);
            c.StartTick = (long)D(d, "startTick", 0.0);
            c.Discipline = MiniJson.S(d, "discipline", "precision");
            c.EventId = MiniJson.S(d, "event");
            c.DurationS = (int)MiniJson.F(d, "durationS", 0f);
            c.Rounds = Math.Max(1, Math.Min(3, (int)MiniJson.F(d, "rounds", 1f)));
            c.Laps = Math.Max(1, Math.Min(3, (int)MiniJson.F(d, "laps", 1f)));
            c.AiLevel = Math.Max(0, Math.Min(2, (int)MiniJson.F(d, "aiLevel", 0f)));
            c.AiCount = Math.Max(0, Math.Min(MaxPlayers, (int)MiniJson.F(d, "aiCount", 3f)));
            if (d.TryGetValue("pilots", out var po) && po is List<object> list)
                foreach (var item in list)
                    if (item is Dictionary<string, object> pd)
                    {
                        if (!c.TryAddPilot(NetPilotEntry.FromJson(pd))) c.Overflow = true;   // 7e pilote : salle refusée
                    }
            return c;
        }
    }
}
