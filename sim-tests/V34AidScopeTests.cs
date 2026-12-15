using System;
using NUnit.Framework;
using ChMickair.Sim.Hud;

namespace ChMickair.Sim.Tests
{
    /// V34 (retour client : conseils de sol affichés en vol) : portée des messages, purge à la bascule, table état -> aide.
    public class V34AidScopeTests
    {
        [Test]
        public void OnFootMessage_IsDroppedWhenTheContextBecomesFlight()
        {
            var q = new MessageQueue();
            q.SetContext(MessageScope.OnFoot);
            q.Post("Décollage atteint ! E : étaler", 6f, MessageKind.Toast, 0, MessageScope.OnFoot);
            Assert.AreEqual("Décollage atteint ! E : étaler", q.Text);
            q.SetContext(MessageScope.InFlight);
            Assert.AreEqual("", q.Text);
            Assert.AreEqual(0, q.Pending);
        }

        [Test]
        public void AnyMessages_SurviveTheSwitch_AndPendingOnesToo()
        {
            var q = new MessageQueue();
            q.SetContext(MessageScope.OnFoot);
            q.Post("alerte", 6f, MessageKind.Crash);
            q.Post("marche", 6f, MessageKind.Toast, 0, MessageScope.OnFoot);
            q.Post("objectif", 6f, MessageKind.Objective);
            q.SetContext(MessageScope.InFlight);
            Assert.AreEqual(1, q.Pending + (q.Current != null ? 1 : 0) - 1);   // la marche est partie, deux restent (courant + attente)
            for (int i = 0; i < 40; i++) { Assert.AreNotEqual("marche", q.Text); q.Tick(1f); }
        }

        [Test]
        public void FrozenTimer_DoesNotResurrectAToastOutOfItsContext()
        {
            // Modale : le minuteur ne tourne pas (Tick non appelé) ; la bascule purge quand même.
            var q = new MessageQueue();
            q.SetContext(MessageScope.OnFoot);
            q.Post("toast de lieu", 6f, MessageKind.Toast, 0, MessageScope.OnFoot);
            q.SetContext(MessageScope.InFlight);
            q.SetContext(MessageScope.OnFoot);   // retour à pied : il ne revient pas
            Assert.AreEqual("", q.Text);
            q.Tick(0.1f);
            Assert.AreEqual("", q.Text);
        }

        [Test]
        public void OutOfScopePost_IsRefused()
        {
            var q = new MessageQueue();
            q.SetContext(MessageScope.InFlight);
            q.Post("E : étaler la voile", 5f, MessageKind.Toast, 0, MessageScope.OnFoot);
            Assert.AreEqual("", q.Text);
            q.Post("vol", 5f, MessageKind.Toast, 0, MessageScope.InFlight);
            Assert.AreEqual("vol", q.Text);
        }

        [Test]
        public void ExistingSignature_DefaultsToAnyAndKeepsPriorityBehaviour()
        {
            var q = new MessageQueue();
            q.Post("a", 5f, MessageKind.Toast);
            q.SetContext(MessageScope.InFlight);
            Assert.AreEqual("a", q.Text);
            q.Post("b", 5f, MessageKind.Crash);
            Assert.AreEqual("b", q.Text);
        }

        [Test]
        public void ClearTransient_KeepsAlertsAndObjectives()
        {
            var q = new MessageQueue();
            q.Post("acc", 5f, MessageKind.Welcome);
            q.Post("evt", 5f, MessageKind.Event);
            q.Post("obj", 5f, MessageKind.Objective);
            q.Post("crash", 5f, MessageKind.Crash);
            q.ClearTransient();
            var seen = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 6; i++) { if (q.Text != "") seen.Add(q.Text); q.Tick(10f); }
            CollectionAssert.AreEquivalent(new[] { "obj", "crash" }, seen);
        }

        // ------------------------------------------------------------------ table état -> aide

        [Test]
        public void GliderHelp_NeverReturnsAWalkAid_ForAnyState()
        {
            foreach (Paraglider.State s in Enum.GetValues(typeof(Paraglider.State)))
                foreach (Paraglider.WingStowage w in Enum.GetValues(typeof(Paraglider.WingStowage)))
                    foreach (bool cobra in new[] { false, true })
                        foreach (bool relaunch in new[] { false, true })
                            foreach (bool lower in new[] { false, true })
                            {
                                string k = AidRules.GliderKey(s, w, cobra, relaunch, lower);
                                Assert.IsFalse(AidRules.IsOnFootKey(k), s + "/" + w + " -> " + k);
                                Assert.IsNotNull(k);
                            }
        }

        [Test]
        public void GliderHelp_FlyingIsFlightHelp_AndSpreadingFoldingHaveNone()
        {
            Assert.AreEqual("HELP_FLIGHT", AidRules.GliderKey(Paraglider.State.Flying, Paraglider.WingStowage.Spread, false, false, false));
            Assert.AreEqual("", AidRules.GliderKey(Paraglider.State.Ground, Paraglider.WingStowage.Spreading, false, false, false));
            Assert.AreEqual("", AidRules.GliderKey(Paraglider.State.Ground, Paraglider.WingStowage.Folding, false, false, false));
            Assert.AreEqual("HELP_COBRA", AidRules.GliderKey(Paraglider.State.Inflating, Paraglider.WingStowage.Spread, true, false, false));
            Assert.AreEqual("HELP_CRASH_LOWER", AidRules.GliderKey(Paraglider.State.Crashed, Paraglider.WingStowage.Spread, false, false, true));
            Assert.AreEqual("HELP_LANDED_NO", AidRules.GliderKey(Paraglider.State.Landed, Paraglider.WingStowage.Spread, false, false, false));
        }

        [Test]
        public void WalkHelp_IsOnFoot_AndNeverAFlightKey()
        {
            foreach (bool v in new[] { false, true })
                foreach (bool r in new[] { false, true })
                    Assert.IsTrue(AidRules.IsOnFootKey(AidRules.WalkKey(v, r)));
            Assert.IsFalse(AidRules.IsOnFootKey("HELP_FLIGHT"));
        }

        // ------------------------------------------------------------------ textes : pas d'invite dans un toast de lieu

        [Test]
        public void PlaceToastTexts_CarryNoActionPrompt()
        {
            string csv = System.IO.File.ReadAllText(System.IO.Path.Combine(
                System.IO.Path.GetFullPath(System.IO.Path.Combine(TestData.RegionDir, "..", "..", "..")), "StreamingAssets", "i18n", "strings.csv"));
            foreach (string line in csv.Split('\n'))
                if (line.StartsWith("TOAST_TAKEOFF_REACHED,") || line.StartsWith("TOAST_SUMMIT_REACHED,") || line.StartsWith("TOAST_ARRIVED,"))
                    StringAssert.DoesNotContain("{k:", line, "invite de touche dans un toast à durée : " + line);
        }
    }
}
