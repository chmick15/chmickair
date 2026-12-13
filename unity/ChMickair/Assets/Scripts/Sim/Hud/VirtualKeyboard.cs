using System;
using System.Collections.Generic;

// Clavier à l'écran pour la saisie à la manette (v33, lot V33-COMMANDES-2). Pur (aucun UnityEngine) : la grille, le
// curseur et les modifications du texte sont testés hors Unity (sim-tests, V33K2KeyboardTests). L'affichage et la
// lecture de la manette / de la souris sont dans Game/UI/VirtualKeyboard.cs.
//
// Grille (5 rangées) :
//   0 : chiffres 1 2 3 4 5 6 7 8 9 0
//   1, 2, 3 : lettres (AZERTY en français, QWERTY en anglais, QWERTY + ñ en espagnol) ; accents usuels en rangée 3
//   (é è ç ï ô en français, á é í ó ú en espagnol) ; rangée 3 finit par « _ » et « - »
//   4 : Maj (X à la manette), Espace, Effacer (B), Annuler, Valider (Start)
// Le curseur part de la première lettre. Croix ou stick : déplacer (sans bouclage : bornes de la rangée) ; A : taper.
namespace ChMickair.Sim.Hud
{
    public enum KeyboardLayout { Azerty, Qwerty, QwertySpanish }

    public enum VirtualKeyKind { Letter, Digit, Symbol, Shift, Space, Backspace, Cancel, Ok }

    /// <summary>Résultat d'une touche : le texte change (Insert, Backspace), ou la saisie se termine (Ok, Cancel), ou rien.</summary>
    public enum VirtualKeyAction { None, Insert, Backspace, ToggleShift, Ok, Cancel }

    public readonly struct VirtualKey
    {
        public readonly VirtualKeyKind Kind;
        /// <summary>Caractère de base (minuscule pour les lettres) ; vide pour les touches de commande.</summary>
        public readonly char Char;

        public VirtualKey(VirtualKeyKind kind, char ch)
        {
            Kind = kind;
            Char = ch;
        }

        public override string ToString() => Kind + (Char != '\0' ? ":" + Char : "");
    }

    public sealed class VirtualKeyboardModel
    {
        /// <summary>Nombre de rangées de la grille (chiffres, trois de lettres, commandes).</summary>
        public const int RowCount = 5;

        static readonly Dictionary<KeyboardLayout, VirtualKey[][]> Grids = BuildGrids();

        readonly VirtualKey[][] _rows;

        /// <summary>Position du curseur (rangée, colonne).</summary>
        public int Row { get; private set; }
        public int Col { get; private set; }

        /// <summary>Maj (X à la manette) : les lettres sont tapées en majuscules.</summary>
        public bool Upper { get; private set; }

        public KeyboardLayout Layout { get; }

        public VirtualKeyboardModel(KeyboardLayout layout)
        {
            Layout = layout;
            _rows = Grids[layout];
            Row = 1;
            Col = 0;
        }

        /// <summary>Disposition pour une langue (fr → AZERTY, es → QWERTY avec ñ, sinon QWERTY).</summary>
        public static KeyboardLayout LayoutFor(string langCode)
        {
            switch (langCode)
            {
                case "fr": return KeyboardLayout.Azerty;
                case "es": return KeyboardLayout.QwertySpanish;
                default: return KeyboardLayout.Qwerty;
            }
        }

        public int RowLength(int row) => _rows[row].Length;

        public VirtualKey KeyAt(int row, int col) => _rows[row][col];

        public VirtualKey Current => _rows[Row][Col];

        /// <summary>Caractère tapé pour une lettre (majuscule si Maj) ; le caractère de base sinon.</summary>
        public char CharFor(VirtualKey key)
        {
            if (key.Kind != VirtualKeyKind.Letter || !Upper) return key.Char;
            return char.ToUpperInvariant(key.Char);
        }

        /// <summary>Déplace le curseur d'une rangée et/ou d'une colonne, dans la grille (bornes, sans bouclage). Changer de
        /// rangée garde la colonne, ramenée à la dernière case de la rangée d'arrivée si elle est plus courte.</summary>
        public void Move(int dRow, int dCol)
        {
            if (dRow != 0)
            {
                int row = Clamp(Row + dRow, 0, RowCount - 1);
                Row = row;
                Col = Clamp(Col, 0, _rows[row].Length - 1);
            }
            if (dCol != 0) Col = Clamp(Col + dCol, 0, _rows[Row].Length - 1);
        }

        /// <summary>Place le curseur sur une case (clic souris).</summary>
        public bool Select(int row, int col)
        {
            if (row < 0 || row >= RowCount || col < 0 || col >= _rows[row].Length) return false;
            Row = row;
            Col = col;
            return true;
        }

        /// <summary>A : tape la touche sous le curseur. `text` est le texte du champ ; `maxLength` borne sa longueur (0 = sans
        /// limite). Renvoie l'action ; le nouveau texte est dans `result` (inchangé si l'action n'édite pas le texte).</summary>
        public VirtualKeyAction Tap(string text, int maxLength, out string result)
        {
            return Press(Current, text, maxLength, out result);
        }

        /// <summary>Touche donnée (clic souris ou curseur) : même effet que Tap.</summary>
        public VirtualKeyAction Press(VirtualKey key, string text, int maxLength, out string result)
        {
            result = text ?? "";
            switch (key.Kind)
            {
                case VirtualKeyKind.Letter:
                case VirtualKeyKind.Digit:
                case VirtualKeyKind.Symbol:
                    result = TextEntryEdit.Insert(result, CharFor(key), maxLength);
                    return VirtualKeyAction.Insert;
                case VirtualKeyKind.Space:
                    result = TextEntryEdit.Insert(result, ' ', maxLength);
                    return VirtualKeyAction.Insert;
                case VirtualKeyKind.Backspace:
                    result = TextEntryEdit.Backspace(result);
                    return VirtualKeyAction.Backspace;
                case VirtualKeyKind.Shift:
                    Upper = !Upper;
                    return VirtualKeyAction.ToggleShift;
                case VirtualKeyKind.Ok:
                    return VirtualKeyAction.Ok;
                case VirtualKeyKind.Cancel:
                    return VirtualKeyAction.Cancel;
            }
            return VirtualKeyAction.None;
        }

        /// <summary>B : efface le dernier caractère (même si le curseur est ailleurs).</summary>
        public VirtualKeyAction Backspace(string text, out string result)
        {
            result = TextEntryEdit.Backspace(text ?? "");
            return VirtualKeyAction.Backspace;
        }

        /// <summary>X : bascule majuscules / minuscules.</summary>
        public VirtualKeyAction ToggleShift()
        {
            Upper = !Upper;
            return VirtualKeyAction.ToggleShift;
        }

        /// <summary>Start : valider la saisie.</summary>
        public static VirtualKeyAction Validate() => VirtualKeyAction.Ok;

        /// <summary>Vrai si toutes les lettres de `s` (sans casse) et les caractères « _ », « - », chiffres, sont sur la grille.</summary>
        public static bool CanType(KeyboardLayout layout, string s)
        {
            var model = new VirtualKeyboardModel(layout);
            foreach (char c in s)
            {
                char lower = char.ToLowerInvariant(c);
                bool found = false;
                for (int r = 0; r < RowCount && !found; r++)
                    for (int k = 0; k < model._rows[r].Length && !found; k++)
                        if (model._rows[r][k].Char == lower) found = true;
                if (!found) return false;
            }
            return true;
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);

        static Dictionary<KeyboardLayout, VirtualKey[][]> BuildGrids()
        {
            var grids = new Dictionary<KeyboardLayout, VirtualKey[][]>();
            grids[KeyboardLayout.Azerty] = Build("azertyuiop", "qsdfghjklm", "wxcvbnéèçïô");
            grids[KeyboardLayout.Qwerty] = Build("qwertyuiop", "asdfghjkl", "zxcvbnm");
            grids[KeyboardLayout.QwertySpanish] = Build("qwertyuiop", "asdfghjklñ", "zxcvbnmáéíóú");
            return grids;
        }

        static VirtualKey[][] Build(string row1, string row2, string row3)
        {
            var rows = new VirtualKey[RowCount][];
            var digits = new List<VirtualKey>();
            foreach (char c in "1234567890") digits.Add(new VirtualKey(VirtualKeyKind.Digit, c));
            rows[0] = digits.ToArray();
            rows[1] = Letters(row1);
            rows[2] = Letters(row2);
            var third = new List<VirtualKey>(Letters(row3));
            third.Add(new VirtualKey(VirtualKeyKind.Symbol, '_'));
            third.Add(new VirtualKey(VirtualKeyKind.Symbol, '-'));
            rows[3] = third.ToArray();
            rows[4] = new[]
            {
                new VirtualKey(VirtualKeyKind.Shift, '\0'),
                new VirtualKey(VirtualKeyKind.Space, ' '),
                new VirtualKey(VirtualKeyKind.Backspace, '\0'),
                new VirtualKey(VirtualKeyKind.Cancel, '\0'),
                new VirtualKey(VirtualKeyKind.Ok, '\0'),
            };
            return rows;
        }

        static VirtualKey[] Letters(string s)
        {
            var list = new VirtualKey[s.Length];
            for (int i = 0; i < s.Length; i++) list[i] = new VirtualKey(VirtualKeyKind.Letter, s[i]);
            return list;
        }
    }

    /// <summary>Modifications d'un champ de saisie (pures) : insertion bornée, effacement du dernier caractère.</summary>
    public static class TextEntryEdit
    {
        /// <summary>Ajoute `c` à la fin du texte, sans dépasser `maxLength` caractères (0 = sans limite).</summary>
        public static string Insert(string text, char c, int maxLength)
        {
            text = text ?? "";
            if (maxLength > 0 && text.Length >= maxLength) return text;
            return text + c;
        }

        /// <summary>Retire le dernier caractère (rien si le texte est vide).</summary>
        public static string Backspace(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Substring(0, text.Length - 1);
        }
    }
}
