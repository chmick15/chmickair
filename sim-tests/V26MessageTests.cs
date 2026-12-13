using NUnit.Framework;

// v26 : étiquette des messages (MessageQueue.Tag) : l'icône d'un toast de ramassage suit le message, même quand un message
// plus important l'interrompt puis qu'il reprend.
namespace ChMickair.Sim.Tests
{
    [Category("V26")]
    public class V26MessageTagTests
    {
        [Test]
        public void Tag_IsKeptOnTheCurrentMessage()
        {
            var q = new MessageQueue();
            q.Post("+5 pièces", 3f, MessageKind.Toast, 2);
            Assert.That(q.Current.Tag, Is.EqualTo(2));
        }

        [Test]
        public void Tag_DefaultsToZero()
        {
            var q = new MessageQueue();
            q.Post("Bienvenue", 3f, MessageKind.Toast);
            Assert.That(q.Current.Tag, Is.EqualTo(0));
        }

        [Test]
        public void Tag_SurvivesAnInterruptionAndResumes()
        {
            var q = new MessageQueue();
            q.Post("Trouvé : carnet", 3f, MessageKind.Toast, 1);
            q.Post("Crash", 2f, MessageKind.Crash);
            Assert.That(q.Current.Text, Is.EqualTo("Crash"));
            q.Tick(6.1f);   // le crash (alerte, 6 s au moins en v27) est passé : le toast reprend avec son étiquette
            Assert.That(q.Current.Text, Is.EqualTo("Trouvé : carnet"));
            Assert.That(q.Current.Tag, Is.EqualTo(1));
        }

        [Test]
        public void Tag_IsRecopiedWhenAQueuedToastStarts()
        {
            var q = new MessageQueue();
            q.Post("premier", 1f, MessageKind.Toast, 0);
            q.Post("pièce spéciale", 1f, MessageKind.Toast, 2);
            q.Tick(1.1f);
            Assert.That(q.Current.Text, Is.EqualTo("pièce spéciale"));
            Assert.That(q.Current.Tag, Is.EqualTo(2));
        }
    }
}
