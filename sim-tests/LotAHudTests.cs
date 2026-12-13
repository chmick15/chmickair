using ChMickair.Sim;
using NUnit.Framework;

// Lot A de la v18 (retours des tests joueurs) : file de messages unique et navette du premier trajet offert.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class MessageQueueTests
    {
        [Test]
        public void FirstMessageShowsAtOnceAndExpires()
        {
            var q = new MessageQueue();
            q.Post("accueil", 20f, MessageKind.Welcome);
            Assert.AreEqual("accueil", q.Text);
            q.Tick(19.5f);
            Assert.AreEqual("accueil", q.Text);
            q.Tick(0.6f);
            Assert.AreEqual("", q.Text);
        }

        [Test]
        public void OnlyOneMessageAtATimeAndFifoWithinAKind()
        {
            var q = new MessageQueue();
            q.Post("a", 3f, MessageKind.Toast);
            q.Post("b", 3f, MessageKind.Toast);
            Assert.AreEqual("a", q.Text);
            Assert.AreEqual(1, q.Pending);
            q.Tick(3.1f);
            Assert.AreEqual("b", q.Text);
            Assert.AreEqual(0, q.Pending);
        }

        [Test]
        public void HigherKindInterruptsAndTheInterruptedMessageResumes()
        {
            var q = new MessageQueue();
            q.Post("accueil", 20f, MessageKind.Welcome);
            q.Tick(5f);                                  // il reste 15 s à l'accueil
            q.Post("crash", 4f, MessageKind.Crash);
            Assert.AreEqual("crash", q.Text);
            q.Tick(6.1f);   // v27 : un « crash » (alerte) dure au moins 6 s
            Assert.AreEqual("accueil", q.Text, "l'accueil reprend après l'événement");
            q.Tick(14.5f);
            Assert.AreEqual("accueil", q.Text, "il lui reste environ 0,5 s");
            q.Tick(0.6f);
            Assert.AreEqual("", q.Text);
        }

        [Test]
        public void LowerKindWaitsBehindTheCurrentOne()
        {
            var q = new MessageQueue();
            q.Post("crash", 4f, MessageKind.Crash);
            q.Post("toast", 3f, MessageKind.Toast);
            Assert.AreEqual("crash", q.Text);
            Assert.AreEqual(1, q.Pending);
        }

        [Test]
        public void CrashIsRemovedWhenFlyingAgain()
        {
            var q = new MessageQueue();
            q.Post("Crash : voile pliée", 10f, MessageKind.Crash);
            q.Post("Accélère pour repartir", 4f, MessageKind.Toast);
            q.Clear(MessageKind.Crash);
            Assert.AreNotEqual("Crash : voile pliée", q.Text, "le crash ne reste pas affiché");
            Assert.AreEqual("Accélère pour repartir", q.Text, "le message suivant passe");
        }

        [Test]
        public void DuplicatesAreIgnored()
        {
            var q = new MessageQueue();
            q.Post("x", 3f, MessageKind.Toast);
            q.Post("x", 3f, MessageKind.Toast);
            q.Post("y", 3f, MessageKind.Toast);
            q.Post("y", 3f, MessageKind.Toast);
            Assert.AreEqual(1, q.Pending);
        }

        [Test]
        public void QueuedMessagesWaitTheirTurn()
        {
            // v27 : plus de péremption. Le message courant dure 30 s ; celui en attente passe ensuite, sur toute sa durée.
            var q = new MessageQueue();
            q.Post("long", 30f, MessageKind.Toast);
            q.Post("attente", 3f, MessageKind.Toast);
            q.Tick(9f);
            Assert.AreEqual("long", q.Text);
            Assert.AreEqual(1, q.Pending, "le message en attente n'est pas perdu");
            q.Tick(21.1f);
            Assert.AreEqual("attente", q.Text);
        }

        [Test]
        public void QueueIsBounded()
        {
            var q = new MessageQueue();
            q.Post("first", 30f, MessageKind.Toast);
            for (int i = 0; i < 20; i++) q.Post("t" + i, 3f, MessageKind.Toast);
            Assert.LessOrEqual(q.Pending, MessageQueue.MaxQueued);
        }

        [Test]
        public void ClearAllEmptiesEverything()
        {
            var q = new MessageQueue();
            q.Post("a", 3f, MessageKind.Event);
            q.Post("b", 3f, MessageKind.Toast);
            q.ClearAll();
            Assert.AreEqual("", q.Text);
            Assert.AreEqual(0, q.Pending);
        }
    }

    [TestFixture]
    public class ShuttleFareTests
    {
        [Test]
        public void FirstRideIsFreeThenTheFareApplies()
        {
            Assert.AreEqual(0, Shuttle.FareFor(true));
            Assert.AreEqual(Shuttle.Price, Shuttle.FareFor(false));
            Assert.Greater(Shuttle.Price, 0);
        }
    }
}
