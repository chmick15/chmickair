using System;
using System.Collections.Generic;
using ChMickair.Sim;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    // Couche pure du transport Fusion (chantier 3, étape 2) : suivi des pairs, clés de paquets, horloge commune.
    // Le transport lui-même (Game/Net/Fusion) n'a de sens qu'avec le service : voir l'autotest réel `-chmNetTest`.
    public class FusionAdapterTests
    {
        static List<NetEvent> Drain(NetPeerTracker t)
        {
            var l = new List<NetEvent>();
            while (t.Dequeue(out var e)) l.Add(e);
            return l;
        }

        [Test]
        public void JoinedWaitsForLocalPeerAndHost()
        {
            var t = new NetPeerTracker();
            t.LocalJoined(2);
            Assert.That(Drain(t), Is.Empty, "hôte encore inconnu : pas de Joined");
            t.SetMaster(1);
            var ev = Drain(t);
            Assert.That(ev.Count, Is.EqualTo(1));
            Assert.That(ev[0].Kind, Is.EqualTo(NetEventKind.Joined));
            Assert.That(ev[0].Peer, Is.EqualTo(2));
            Assert.That(t.Peers, Is.EquivalentTo(new[] { 1, 2 }), "l'hôte est un pair de la salle même si son arrivée n'a pas été annoncée");
            t.PlayerJoined(1);
            Assert.That(Drain(t), Is.Empty, "pas de PeerJoined pour un pair déjà listé dans Joined");
        }

        [Test]
        public void PeersSeenBeforeTheLocalPlayerAreInTheJoinedList()
        {
            var t = new NetPeerTracker();
            t.PlayerJoined(1); t.PlayerJoined(3);
            t.SetMaster(1);
            Assert.That(Drain(t), Is.Empty);
            t.LocalJoined(4);
            var ev = Drain(t);
            Assert.That(ev.Count, Is.EqualTo(1));
            Assert.That(t.Peers, Is.EqualTo(new[] { 1, 3, 4 }), "ordre d'arrivée");
            Assert.That(t.Host, Is.EqualTo(1));
        }

        [Test]
        public void LaterPeersProduceOneEventEachAndLeaversAreForgotten()
        {
            var t = new NetPeerTracker();
            t.LocalJoined(1); t.SetMaster(1); Drain(t);
            t.PlayerJoined(2); t.PlayerJoined(2); t.PlayerJoined(3);
            var ev = Drain(t);
            Assert.That(ev.ConvertAll(e => (e.Kind, e.Peer)), Is.EqualTo(new[] { (NetEventKind.PeerJoined, 2), (NetEventKind.PeerJoined, 3) }));
            t.PlayerLeft(2); t.PlayerLeft(2); t.PlayerLeft(9);
            ev = Drain(t);
            Assert.That(ev.Count, Is.EqualTo(1));
            Assert.That(ev[0].Kind, Is.EqualTo(NetEventKind.PeerLeft));
            Assert.That(t.Peers, Is.EqualTo(new[] { 1, 3 }));
            t.PlayerLeft(1);   // soi-même : ignoré (la sortie est une sortie de salle, pas un départ de pair)
            Assert.That(Drain(t), Is.Empty);
        }

        [Test]
        public void HostMigrationEmitsHostChangedOnceAfterTheDeparture()
        {
            var t = new NetPeerTracker();
            t.LocalJoined(2); t.PlayerJoined(1); t.PlayerJoined(3); t.SetMaster(1); Drain(t);
            t.SetMaster(1);
            Assert.That(Drain(t), Is.Empty, "même maître : rien");
            t.PlayerLeft(1);
            t.SetMaster(2);
            t.SetMaster(2);
            var ev = Drain(t);
            Assert.That(ev.ConvertAll(e => e.Kind), Is.EqualTo(new[] { NetEventKind.PeerLeft, NetEventKind.HostChanged }));
            Assert.That(ev[1].Peer, Is.EqualTo(2));
            Assert.That(t.Host, Is.EqualTo(2));
            t.SetMaster(-1);
            Assert.That(t.Host, Is.EqualTo(2), "un maître inconnu est ignoré");
        }

        [Test]
        public void ResetForgetsTheRoom()
        {
            var t = new NetPeerTracker();
            t.LocalJoined(1); t.SetMaster(1); t.PlayerJoined(2);
            t.Reset();
            Assert.That(t.Joined, Is.False);
            Assert.That(t.Peers, Is.Empty);
            Assert.That(Drain(t), Is.Empty);
            t.LocalJoined(5); t.SetMaster(5);
            Assert.That(Drain(t).Count, Is.EqualTo(1));
        }

        [Test]
        public void ChannelKeysRoundTripAndRejectForeignKeys()
        {
            foreach (int ch in new[] { 0, 1, 2, NetChannelKey.SyncChannel })
            {
                NetChannelKey.Pack(ch, 12345 + ch, 4, out int a, out int b, out int c, out int d);
                Assert.That(NetChannelKey.Unpack(a, b, c, out int ch2, out int seq, out int from), Is.True);
                Assert.That((ch2, seq, from), Is.EqualTo((ch, 12345 + ch, 4)), "canal, numéro et émetteur voyagent dans la clé");
                Assert.That(d, Is.EqualTo(0));
            }
            Assert.That(NetChannelKey.Unpack(0x12345600, 1, 2, out _, out _, out _), Is.False);
            Assert.That(NetChannelKey.Unpack(NetChannelKey.Magic | 9, 1, 2, out _, out _, out _), Is.False, "canal inexistant");
        }

        [Test]
        public void BundleRoundTripKeepsOrderAndRefusesWhenFull()
        {
            var b = new NetBundle();
            var p1 = new byte[] { 1, 2, 3, 4, 5 };
            var p2 = new byte[66];
            for (int i = 0; i < p2.Length; i++) p2[i] = (byte)(i * 3);
            Assert.That(b.Add((int)NetChannel.Command, p1, p1.Length), Is.True);
            Assert.That(b.Add((int)NetChannel.Snapshot, p2, p2.Length), Is.True);
            Assert.That(b.Add((int)NetChannel.Control, new byte[0], 0), Is.True, "paquet vide");
            Assert.That(b.Count, Is.EqualTo(3));
            Assert.That(b.Length, Is.EqualTo(3 + 5 + 3 + 66 + 3));
            int pos = 0;
            Assert.That(NetBundle.Next(b.Buffer, b.Length, ref pos, out int ch, out var d), Is.True);
            Assert.That((ch, d), Is.EqualTo(((int)NetChannel.Command, p1)));
            Assert.That(NetBundle.Next(b.Buffer, b.Length, ref pos, out ch, out d), Is.True);
            Assert.That((ch, d), Is.EqualTo(((int)NetChannel.Snapshot, p2)));
            Assert.That(NetBundle.Next(b.Buffer, b.Length, ref pos, out ch, out d), Is.True);
            Assert.That(d.Length, Is.EqualTo(0));
            Assert.That(NetBundle.Next(b.Buffer, b.Length, ref pos, out _, out _), Is.False, "fin du lot");
            int n = 0;
            b.Clear();
            while (b.Add(0, p2, p2.Length)) n++;
            Assert.That(n, Is.EqualTo(NetBundle.MaxBytes / (66 + 3)));
            // lot tronqué : refusé sans exception
            pos = 0;
            Assert.That(NetBundle.Next(b.Buffer, 10, ref pos, out _, out _), Is.False);
        }

        [Test]
        public void SyncFramesRoundTripAndRejectGarbage()
        {
            var ping = NetTimeSync.EncodePing(123.456789);
            Assert.That(NetTimeSync.Decode(ping, ping.Length, out int type, out double a, out _), Is.True);
            Assert.That((type, a), Is.EqualTo((0, 123.456789)));
            var pong = NetTimeSync.EncodePong(1.5, 99999.125);
            Assert.That(NetTimeSync.Decode(pong, pong.Length, out type, out a, out double b), Is.True);
            Assert.That((type, a, b), Is.EqualTo((1, 1.5, 99999.125)));
            Assert.That(NetTimeSync.Decode(pong, 5, out _, out _, out _), Is.False);
            Assert.That(NetTimeSync.Decode(null, 0, out _, out _, out _), Is.False);
            var bad = (byte[])pong.Clone(); bad[0] = 7;
            Assert.That(NetTimeSync.Decode(bad, bad.Length, out _, out _, out _), Is.False);
        }

        /// <summary>Deux horloges locales d'origines différentes ; le maître répond avec des trajets asymétriques bruités.</summary>
        static double Converge(double trueOffset, int exchanges, Rng rng, out NetTimeSync sync)
        {
            sync = new NetTimeSync();
            double masterT = 5000.0, clientT = masterT - trueOffset;   // horloge client + trueOffset = horloge maître
            for (int i = 0; i < exchanges; i++)
            {
                double up = 0.020 + rng.Randf() * 0.015, down = 0.020 + rng.Randf() * 0.015;
                double t0 = clientT;
                masterT += up; clientT += up;
                double tRef = masterT;
                masterT += down; clientT += down;
                sync.Observe(t0, tRef, clientT);
                masterT += 0.25; clientT += 0.25;
            }
            return sync.Shared(clientT) - masterT;
        }

        [Test]
        public void ClockConvergesWithinAFewMillisecondsUnderJitter()
        {
            var rng = new Rng(7);
            foreach (double off in new[] { 0.0, 12.3, -4000.0, 86400.0 })
            {
                double err = Converge(off, 40, rng, out var s);
                Assert.That(Math.Abs(err), Is.LessThan(0.012), $"écart résiduel {err * 1000:F1} ms pour un décalage de {off} s");
                Assert.That(s.Synced, Is.True);
            }
        }

        [Test]
        public void ClockSlewsInsteadOfJumpingAndSnapsAfterAMigration()
        {
            var s = new NetTimeSync();
            s.Observe(0, 100.0, 0.02);   // premier calage : saut direct
            double o = s.Offset;
            Assert.That(o, Is.EqualTo(100.0 - 0.01).Within(1e-9));
            s.Observe(1.0, 100.0 + 1.0 + 0.2 + 0.01, 1.02);   // la référence a 0,2 s de plus : rattrapage de 5 ms au plus
            Assert.That(s.Offset - o, Is.EqualTo(NetTimeSync.MaxStepS).Within(1e-9));
            s.Observe(2.0, 102.0 + 3.0 + 0.01, 2.02);   // nouvelle référence à + 3 s : > 0,25 s, on recale d'un coup
            Assert.That(s.Shared(2.02), Is.EqualTo(105.02).Within(1e-6));
        }

        [Test]
        public void ReferenceKeepsItsClockAcrossMigration()
        {
            var s = new NetTimeSync();
            s.Observe(0, 50.0, 0.04);
            double before = s.Shared(10.0);
            s.BecomeReference();
            Assert.That(s.Shared(10.0), Is.EqualTo(before), "devenir hôte ne fait pas sauter l'horloge commune");
            s.ReferenceChanged();
            Assert.That(s.Shared(10.0), Is.EqualTo(before));
        }
    }
}
