using System.Collections.Generic;
using ChMickair.Sim.Hud;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class RecetteNotesTests
    {
        [Test]
        public void MarkdownFormat()
        {
            var md = RecetteNotes.ToMarkdown("Recette", new List<RecetteNote> { new RecetteNote { Status = "problem", Text = "bug", Context = "Heure : 11:00" } });
            StringAssert.Contains("# Recette", md);
            StringAssert.Contains("## 1. ✘ Problème", md);
            StringAssert.Contains("- Heure : 11:00", md);
            StringAssert.DoesNotContain("![capture]", md);
        }

        [Test]
        public void CaptureLinks()
        {
            var md = RecetteNotes.ToMarkdown("R", new List<RecetteNote> { new RecetteNote { Capture = 1 }, new RecetteNote(), new RecetteNote { Capture = 2 } });
            StringAssert.Contains("![capture](capture-1.jpg)", md);
            StringAssert.Contains("![capture](capture-2.jpg)", md);
            StringAssert.DoesNotContain("capture-3", md);
        }

        [Test]
        public void EscapesText()
        {
            string e = RecetteNotes.Escape("# titre\n*gras* [x](y)");
            StringAssert.StartsWith("\\# titre", e);
            StringAssert.Contains("\\*gras\\*", e);
            StringAssert.Contains("\\[x]", e);
        }
    }
}
