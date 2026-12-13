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
            });
        }

        public static NetSessionConfig Decode(string json)
        {
            var c = new NetSessionConfig();
            Dictionary<string, object> d;
            try { d = MiniJson.Parse(json) as Dictionary<string, object>; }
            catch (Exception) { return c; }   // JSON invalide (transport corrompu) : salle vide, la session refusera
            if (d == null) return c;
            c.RegionId = MiniJson.S(d, "region");
            c.WeatherPreset = MiniJson.S(d, "preset");
            c.WeatherSeed = (int)MiniJson.F(d, "seed", 1f);
            c.StartSimTime = MiniJson.F(d, "startSimTime");
            c.StartTick = (long)MiniJson.F(d, "startTick");
            if (d.TryGetValue("pilots", out var po) && po is List<object> list)
                foreach (var item in list)
                    if (item is Dictionary<string, object> pd)
                        c.Pilots.Add(NetPilotEntry.FromJson(pd));
            return c;
        }
    }
}
