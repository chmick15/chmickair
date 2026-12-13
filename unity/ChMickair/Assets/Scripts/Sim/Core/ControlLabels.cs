using System;
using System.Collections.Generic;
using System.Text;

// Libellés des commandes dans les textes (v19, recommandation 6 des tests v18) : une phrase d'aide ou de leçon
// affiche la touche du clavier OU celle de la manette, selon le dernier périphérique utilisé (Loc.PadMode).
//
// Jetons de texte (strings.csv) :
//   {k:x}            lettre de touche : clavier (libellé de la disposition) ; manette : PadLetter(x) s'il existe ;
//   {p:x}            lettre écrite en majuscule au clavier (M, T, N…) ; manette : PadLetter(x) ;
//   {c:nom|clavier}  commande nommée : manette : PadName(nom, langue) ; clavier : le texte « clavier » (qui peut
//                    contenir des {k:x}). Sans manette, le rendu est donc celui du clavier, mot pour mot.
//                    Accolades imbriquées permises (ex. {c:move|{k:w}{k:a}{k:s}{k:d}}).
//
// Pur (sans UnityEngine) : Loc.ResolveKeys délègue ici, et les tests dotnet vérifient les textes des leçons.
namespace ChMickair.Sim
{
    public static class ControlLabels
    {
        /// <summary>Libellé manette d'une lettre de touche (jeton {k:x} ou {p:x}) ; null si la lettre n'a pas d'équivalent.
        /// Les commandes de vol suivent le pilotage à la manette (gâchettes, RB, LB, stick, X) ; Select + croix ou boutons
        /// pour les raccourcis de l'interface (PlayInput). « w » donne l'accélérateur en vol (RB) : au sol, les textes
        /// utilisent {c:up} (stick vers le haut) à la place.</summary>
        public static string PadLetter(char c)
        {
            switch (char.ToLowerInvariant(c))
            {
                case 'w': return "RB";
                case 'a': return "LT";
                case 'd': return "RT";
                case 's': return "LT + RT";
                case 'b': return "LB";
                case 'q': return "stick ←";
                case 'e': return "X";
                case 'v': return "RS";
                case 'm': return "Select";
                case 'n': return "Select + ←";
                case 't': return "Select + →";
                case 'i': return "Select + ↓";
                case 'h': return "Select + ↑";   // v33-2 : H = interface (Select + croix ↑, PlayInput) ; Start = menu
                case 'f': return "Select + RS";   // v33 : F recentre la caméra partout (Select + stick droit, PlayInput)
                case 'y': return "Select + Y";   // v33 : Y = avance rapide jusqu'à la fin (Select + Y)
                case 'g': return "Select + X";
                case 'o': return "Select + Start";   // v33 : O = appareil photo (Select + Start, PlayInput)
                case 'x': return "Select + LB";
                case 'c': return "Select + RB";
                case 'r': return "Select + A";
                case 'k': return "Select + B";   // v24 : le vélo (K, PlayInput)
                case 'l': return "LS";          // v25.5 : recommencer la leçon (L ; clic du stick gauche, PlayInput)
                case 'p': return "Select + LS"; // v29 : cobra (P ; Select + clic du stick gauche, PlayInput)
                default: return null;
            }
        }

        /// <summary>Libellés manette des commandes nommées, par langue (fr, en, es). Null si le nom est inconnu.</summary>
        public static string PadName(string name, string lang)
        {
            if (!Names.TryGetValue(name ?? "", out var row)) return null;
            switch (lang)
            {
                case "en": return row[1];
                case "es": return row[2];
                default: return row[0];
            }
        }

        // nom → (fr, en, es). Les boutons (A, B, X, Y, Start, RB…) sont les mêmes partout.
        static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]>
        {
            // Déplacements et regard
            { "move",       new[] { "stick gauche", "left stick", "stick izquierdo" } },
            { "up",         new[] { "stick gauche ↑", "left stick ↑", "stick izquierdo ↑" } },
            { "shift",      new[] { "stick gauche ← →", "left stick ← →", "stick izquierdo ← →" } },
            { "shiftL",     new[] { "stick ←", "stick ←", "stick ←" } },
            { "shiftR",     new[] { "stick →", "stick →", "stick →" } },
            { "look",       new[] { "stick droit", "right stick", "stick derecho" } },
            { "view",       new[] { "RS", "RS", "RS" } },
            { "run",        new[] { "A", "A", "A" } },
            // Freins : gâchettes (analogiques, pleine course = freins à fond)
            { "brakes",     new[] { "gâchettes", "triggers", "gatillos" } },
            { "brakeL",     new[] { "LT", "LT", "LT" } },
            { "brakeR",     new[] { "RT", "RT", "RT" } },
            { "brakesBoth", new[] { "LT + RT", "LT + RT", "LT + RT" } },
            { "fullBrakes", new[] { "gâchettes à fond", "triggers fully", "gatillos a fondo" } },
            { "killWing",   new[] { "LT+RT", "LT+RT", "LT+RT" } },   // V33-RETRY-POSE : tuer la voile (deux gâchettes à fond)
            { "speedbar",   new[] { "RB", "RB", "RB" } },
            { "ears",       new[] { "LB", "LB", "LB" } },
            // Actions et menus
            { "interact",   new[] { "X", "X", "X" } },
            { "fold",       new[] { "X", "X", "X" } },
            { "menu",       new[] { "Start", "Start", "Start" } },
            { "back",       new[] { "B", "B", "B" } },
            { "accept",     new[] { "A", "A", "A" } },
            { "groundMenu", new[] { "Y", "Y", "Y" } },
            { "skip",       new[] { "Y maintenu 1 s", "hold Y 1 s", "Y mantenido 1 s" } },   // v20 : A ne sert plus à arriver
            { "tip",        new[] { "Select + B", "Select + B", "Select + B" } },
        };

        /// <summary>Rend un texte : jetons {c:}, {k:} et {p:} selon le périphérique. `keyLabel` donne le libellé clavier
        /// d'une lettre (disposition réelle, ou lettre US en test) ; `pad` : la manette est le dernier périphérique.</summary>
        public static string Resolve(string text, bool pad, string lang, Func<char, string> keyLabel)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch != '{') { sb.Append(ch); continue; }
                // v33-2 : {kb:texte} n'existe qu'au clavier, {pad:texte} qu'à la manette (le texte de l'autre périphérique
                // disparaît). Les accolades internes sont résolues comme le reste.
                if (StartsWithAt(text, i, "{kb:") || StartsWithAt(text, i, "{pad:"))
                {
                    int end = MatchingBrace(text, i);
                    if (end > 0)
                    {
                        bool isPad = text[i + 1] == 'p';
                        int body = i + (isPad ? 5 : 4);
                        if (isPad == pad) sb.Append(Resolve(text.Substring(body, end - body), pad, lang, keyLabel));
                        i = end;
                        continue;
                    }
                }
                // {c:nom|clavier} : accolades équilibrées (le texte clavier peut contenir des {k:x}).
                if (i + 3 < text.Length && text[i + 1] == 'c' && text[i + 2] == ':')
                {
                    int end = MatchingBrace(text, i);
                    if (end > 0)
                    {
                        string inner = text.Substring(i + 3, end - i - 3);
                        int bar = inner.IndexOf('|');
                        string name = bar < 0 ? inner : inner.Substring(0, bar);
                        string kbd = bar < 0 ? inner : inner.Substring(bar + 1);
                        string padText = pad ? PadName(name, lang) : null;
                        sb.Append(padText ?? Resolve(kbd, pad, lang, keyLabel));
                        i = end;
                        continue;
                    }
                }
                // {k:x} : lettre (clavier), {p:x} : lettre en majuscule (clavier). Manette : PadLetter, sinon le clavier.
                if (i + 4 < text.Length && (text[i + 1] == 'k' || text[i + 1] == 'p') && text[i + 2] == ':'
                    && text[i + 4] == '}' && text[i + 3] >= 'a' && text[i + 3] <= 'z')
                {
                    char letter = text[i + 3];
                    string pad1 = pad ? PadLetter(letter) : null;
                    string kb = text[i + 1] == 'k' ? keyLabel(letter) : char.ToUpperInvariant(letter).ToString();
                    sb.Append(pad1 ?? kb);
                    i += 4;
                    continue;
                }
                sb.Append(ch);
            }
            return sb.ToString();
        }

        static bool StartsWithAt(string s, int at, string prefix)
            => at + prefix.Length <= s.Length && string.CompareOrdinal(s, at, prefix, 0, prefix.Length) == 0;

        /// <summary>Position de l'accolade fermante qui équilibre l'accolade ouvrante `open` ; -1 si absente.</summary>
        static int MatchingBrace(string s, int open)
        {
            int depth = 0;
            for (int i = open; i < s.Length; i++)
            {
                if (s[i] == '{') depth++;
                else if (s[i] == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }
    }
}
