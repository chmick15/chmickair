using System;
using System.Globalization;
using System.Text;

// Chiffres tabulaires des instruments (charte graphique, bloc 1). Sora propose la fonctionnalité OpenType « tnum » (glyphes
// « zero.tf »… de chasse 676 / 1000 em), mais TextMesh Pro n'applique pas les substitutions GSUB : on obtient le même rendu
// avec la balise <mspace> de TMP, qui donne à chaque chiffre la même chasse (glyphe centré dans sa case). Seules les suites de
// chiffres sont enveloppées : la ponctuation et les unités gardent leur chasse propre, la valeur ne « danse » plus.
// Logique pure, testée hors Unity (BrandPaletteTests).
namespace ChMickair.Sim.Hud
{
    public static class TabularDigits
    {
        /// <summary>Enveloppe chaque suite de chiffres 0-9 dans &lt;mspace=…em&gt;…&lt;/mspace&gt;. Les balises existantes
        /// (&lt;color=#12AB34&gt;, &lt;size=80%&gt;) ne sont pas touchées ; un texte déjà en &lt;mspace&gt; non plus (idempotent). Chaîne vide ou nulle : rendue telle quelle.</summary>
        public static string Wrap(string text, float em = BrandTokens.TabularEm)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string open = "<mspace=" + em.ToString("0.###", CultureInfo.InvariantCulture) + "em>";
            var sb = new StringBuilder(text.Length + 24);
            bool inDigits = false, inTag = false, inMono = false;
            int tagStart = 0;
            foreach (char c in text)
            {
                if (inTag)
                {
                    sb.Append(c);
                    if (c == '>')
                    {
                        inTag = false;
                        string tag = sb.ToString(tagStart, sb.Length - tagStart);
                        if (tag.StartsWith("<mspace", StringComparison.Ordinal)) inMono = true;
                        else if (tag.StartsWith("</mspace", StringComparison.Ordinal)) inMono = false;
                    }
                    continue;
                }
                bool d = c >= '0' && c <= '9' && !inMono;
                if (d && !inDigits) { sb.Append(open); inDigits = true; }
                else if (!d && inDigits) { sb.Append("</mspace>"); inDigits = false; }
                if (c == '<') { inTag = true; tagStart = sb.Length; }
                sb.Append(c);
            }
            if (inDigits) sb.Append("</mspace>");
            return sb.ToString();
        }
    }
}
