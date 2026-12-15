using System;
using System.IO;
using System.Text;
using ChMickair.Sim;
using UnityEngine;

// Autotest RÉEL du transport Fusion, sans interface : un build lancé avec `-chmNetTest create|join` crée ou rejoint une salle, joue une
// manche courte avec un pilote fantôme (IA) et journalise les résultats. Deux processus (un « create », un « join ») prouvent la
// connexion, le code de salle, la manche partagée et l'identité des classements. Ne touche ni à la progression ni à l'interface.
//
//   ChMickair -batchmode -nographics -logFile a.log -chmNetTest create -chmCodeFile code.txt -chmPlayers 2
//   ChMickair -batchmode -nographics -logFile b.log -chmNetTest join   -chmCodeFile code.txt
//
// Options : -chmName <pseudo>, -chmCode <XXXXXX> (sinon lu dans -chmCodeFile), -chmPlayers <n> (hôte : attend n pilotes), -chmDuration <s>
// (manche, défaut 30), -chmTimeout <s> (défaut 240), -chmAi <n> (IA de remplissage, défaut 1). Les lignes utiles portent « [NetTest] ».
// Cas particuliers : `-chmNetTest join` avec un code inconnu journalise le refus ; `-chmNetTest leaveEarly` (hôte qui part après le lobby).
namespace ChMickair.Game.Net
{
    public sealed class OnlineSelfTest : MonoBehaviour
    {
        string _mode, _name, _codeFile, _code = "";
        int _players = 2, _durationS = 30, _ai = 1;
        double _timeout = 240, _t0, _nextReport, _launchAt = -1, _quitAt = -1;
        FusionNetTransport _tx;
        NetRoomClient _client;
        bool _created, _reported, _started;
        long _lastTick;
        double _lastBytesAt; long _lastBytes;

        static string Arg(string name, string def = null)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Arg("-chmNetTest") == null) return;
            var go = new GameObject("OnlineSelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<OnlineSelfTest>();
        }

        void Log(string s) => Debug.Log("[Ch'Mickair][NetTest] " + s);

        void Start()
        {
            _mode = Arg("-chmNetTest");
            _name = Arg("-chmName", _mode == "join" ? "Invite" : "Hote");
            _codeFile = Arg("-chmCodeFile");
            _code = Arg("-chmCode", "");
            int.TryParse(Arg("-chmPlayers", "2"), out _players);
            int.TryParse(Arg("-chmDuration", "30"), out _durationS);
            int.TryParse(Arg("-chmAi", "1"), out _ai);
            double.TryParse(Arg("-chmTimeout", "240"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _timeout);
            _t0 = Time.realtimeSinceStartupAsDouble;
            Log($"démarrage mode={_mode} pseudo={_name} fusion={OnlineAvailability.FusionInstalled} appId={(OnlineAvailability.HasAppId ? "présent" : "absent")} " +
                $"plateforme={Application.platform} version={Application.unityVersion}");
            if (!OnlineAvailability.RealServiceReady) { Log("ÉCHEC : service indisponible"); Quit(2); return; }
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions", "vallee_mickair"));
            _tx = new FusionNetTransport();
            uint seed = (uint)(_name.GetHashCode() ^ 0x5bd1e995);
            _client = new NetRoomClient(_tx, region, (round, pilot) => new AiPilotSource(round, pilot, AiLevel.Confirmed, seed));
            _client.Notice += (k, a) => Log("avis " + k + " " + a);
        }

        void Update()
        {
            if (_client == null) return;
            double now = Time.realtimeSinceStartupAsDouble - _t0;
            if (now > _timeout && _quitAt < 0) { Log("ÉCHEC : délai dépassé (phase " + _client.Phase + ")"); Quit(3); }
            if (_quitAt >= 0) { if (now >= _quitAt) Application.Quit(_exit); return; }

            if (!_created)
            {
                if (_mode == "create" || _mode == "leaveEarly")
                {
                    var cfg = new NetSessionConfig { Discipline = Arg("-chmDisc", "precision"), EventId = Arg("-chmEvent", Arg("-chmDisc", "precision")), DurationS = _durationS, Rounds = 1, AiCount = _ai, AiLevel = 1 };
                    _created = _client.CreateRoom(_name, "niko_ecole", "M", cfg);
                    Log("création demandée, code " + _client.RoomCode);
                    if (_codeFile != null && _created) File.WriteAllText(_codeFile, _client.RoomCode);
                }
                else
                {
                    if (_code == "" && _codeFile != null && File.Exists(_codeFile)) _code = File.ReadAllText(_codeFile).Trim();
                    if (_code == "") return;   // attend le code de l'hôte
                    _created = _client.JoinRoom(_code, _name, "niko_ecole", "M");
                    Log("entrée demandée dans la salle " + _code);
                }
                return;
            }

            _client.Update();
            if (!_started && _client.Phase == NetPhase.Lobby) { _started = true; Log($"dans la salle {_client.RoomCode} : pair {_tx.LocalPeer}, hôte {_tx.HostPeer}, moi hôte={_tx.IsHost}"); }
            if (_client.Phase == NetPhase.Offline && _created && _started) { Log("ÉCHEC : sortie de salle imprévue (" + _client.ErrorKey + ")"); Quit(4); return; }
            if (_client.Phase == NetPhase.Offline && _created && !_started && _client.ErrorKey != "")
            { Log("REFUS : " + _client.ErrorKey); Quit(_mode == "join" && Arg("-chmExpectRefusal") != null ? 0 : 5); return; }

            if (_client.Phase == NetPhase.Lobby)
            {
                if (!_tx.IsHost && _client.LocalPlayer != null && !_client.LocalPlayer.Ready) { _client.SetReady(true); Log("prêt"); }
                if (_tx.IsHost && _mode == "leaveEarly" && _client.Players.Count >= _players) { Log("hôte quitte avant le lancement"); _client.Leave(); Quit(0, 2); return; }
                if (_tx.IsHost && _mode == "create" && _client.Players.Count >= _players && _client.CanLaunch)
                {
                    if (_launchAt < 0) _launchAt = now + 1.0;
                    else if (now >= _launchAt && _client.Launch()) Log($"manche lancée avec {_client.Players.Count} humain(s), tick de départ {(_client.Round != null ? _client.Round.Tick : 0)}");
                }
            }

            if (_client.Round == null && now >= _nextReport) { _nextReport = now + 4; Log("lobby : phase " + _client.Phase + ", joueurs " + _client.Players.Count + " ; " + _tx.Diagnostics()); }
            if (_client.Round != null && (_client.Phase == NetPhase.InRound || _client.Phase == NetPhase.Starting) && now >= _nextReport)
            {
                _nextReport = now + 5;
                var r = _client.Round;
                double rate = (_tx.BytesSent - _lastBytes) / Math.Max(0.1, now - _lastBytesAt);
                _lastBytes = _tx.BytesSent; _lastBytesAt = now;
                Log($"manche : tick {r.Tick}, phase {r.Run.Phase}, pairs {_tx.Peers.Count}, horloge écart {_tx.Sync.Offset:F4} s (rtt {_tx.Sync.LastRttS * 1000:F0} ms, {_tx.Sync.Samples} mesures), partagée−UTC {(_tx.SharedTimeS - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0):F4} s, " +
                    $"émis {_tx.BytesSent} o ({rate:F0} o/s), reçus {_tx.BytesReceived} o");
            }

            if (!_reported && (_client.Phase == NetPhase.MatchEnd || _client.Phase == NetPhase.RoundEnd) && _client.Round != null)
            {
                _reported = true;
                var rank = _client.Round.Run.Ranking();
                var sb = new StringBuilder();
                foreach (var s in rank) sb.Append(s.Entrant.Name).Append('=').Append(s.Value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)).Append(" | ");
                Log("RÉSULTAT classement : " + sb);
                var sp = new StringBuilder();
                foreach (var pl in _client.Round.Pilots)
                {
                    var wp = pl.Glider != null ? pl.Glider.PilotWorldPosition() : default;
                    sp.Append(pl.Entry != null ? pl.Entry.Name : pl.Id).Append(string.Format(System.Globalization.CultureInfo.InvariantCulture, "=({0:F1};{1:F1};{2:F1}) ", wp.X, wp.Y, wp.Z));
                }
                Log("RÉSULTAT positions finales (m, repère monde) : " + sp);
                var fin = _client.Round.Board.Final();
                var sf = new StringBuilder();
                foreach (var f in fin) sf.Append(f.Name).Append(':').Append(f.Total).Append(' ');
                Log("RÉSULTAT points : " + sf);
                double dur = Math.Max(1.0, Time.realtimeSinceStartupAsDouble - _t0);
                Log($"MESURES : charge utile émise {_tx.BytesSent} o en {_tx.PacketsSent} paquets ; reçue {_tx.BytesReceived} o en {_tx.PacketsReceived} paquets ; " +
                    $"lots envoyés {_tx.BundlesSent}, octets réellement envoyés (lots + synchro, sans en-têtes Fusion) {_tx.WireBytesSent} ; paquets de synchro {_tx.SyncPackets} ; durée totale {dur:F0} s ; moyenne émise {_tx.BytesSent / dur:F0} o/s");
                Quit(0, 4);   // laisse l'autre pair finir et lire nos derniers paquets
            }
        }

        int _exit;
        void Quit(int code, double delayS = 0.2)
        {
            _exit = code;
            _quitAt = Time.realtimeSinceStartupAsDouble - _t0 + delayS;
            Log("sortie code " + code);
        }

        void OnDestroy() { try { _client?.Leave(); } catch (Exception) { } }
        void OnApplicationQuit() { try { _client?.Leave(); } catch (Exception) { } }
    }
}
