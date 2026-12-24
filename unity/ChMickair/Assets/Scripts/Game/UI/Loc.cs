using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using ChMickair.Sim;

// Traduction de l'interface : StreamingAssets/i18n/strings.csv (colonnes keys, fr, en, es), la même
// table que le jeu Godot (game/i18n/strings.csv) complétée des textes propres à cette version.
// Format : « %s » (texte), « %d » (entier), « %.1f » (décimal : virgule en fr et es, point en en), « %% » — comme Godot.
// Touches : « {k:a} » … « {k:z} » sont remplacés par la lettre que porte la touche sur le clavier du joueur
// (Key.A… = positions US ; sur AZERTY, {k:a} s’affiche Q). Les touches non lettres restent traduites.
namespace ChMickair.Game.UI
{
    public static class Loc
    {
        public static readonly string[] Codes = { "fr", "en", "es" };
        public static readonly string[] Names = { "Français", "English", "Español" };

        static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>();
        static bool _loaded;
        static int _lang;

        // Libellés des touches lettres (clé = lettre minuscule), relus avec la disposition du clavier.
        static readonly Dictionary<char, string> KeyLabels = new Dictionary<char, string>();
        static string _keyLayoutSig = "";
        static string _forcedKeyLayout;     // null = disposition réelle ; « azerty » / « qwerty » (captures)
        static float _nextKeyPoll;

        /// <summary>Déclenché quand la langue change, ou quand la disposition du clavier change : les textes sont alors reconstruits.</summary>
        public static event Action LanguageChanged;

        /// <summary>Prévient chaque abonné ; l'erreur de l'un (écran détruit) n'empêche plus les autres de changer de langue.</summary>
        static void RaiseChanged()
        {
            if (LanguageChanged == null) return;
            foreach (Action a in LanguageChanged.GetInvocationList())
            {
                try { a(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        public static int LangIndex
        {
            get { Load(); return _lang; }
            set
            {
                Load();
                int v = Mathf.Clamp(value, 0, Codes.Length - 1);
                if (v == _lang) return;
                _lang = v;
                RaiseChanged();
            }
        }

        public static string Code { get { Load(); return Codes[_lang]; } }

        /// <summary>Texte pour une clé (repli : français, puis la clé elle-même).</summary>
        public static string Get(string key)
        {
            Load();
            if (key == null) return "";
            if (Table.TryGetValue(key, out var row))
            {
                if (!string.IsNullOrEmpty(row[_lang])) return ResolveKeys(row[_lang]);
                if (!string.IsNullOrEmpty(row[0])) return ResolveKeys(row[0]);
            }
            return key;
        }

        /// <summary>Dernier périphérique = manette (v18) : les jetons « {k:x} » donnent les libellés de la manette (PadLabel).
        /// Réglé par PlayInputReader à chaque lecture des commandes ; changer de périphérique relance les textes.</summary>
        public static bool PadMode { get; private set; }

        /// <summary>v33-2 : le dernier périphérique a changé (manette ↔ clavier). Les libellés se relisent, mais l'interface
        /// n'est pas reconstruite à chaque changement : une saisie en cours (champ de texte, clavier à l'écran) reste intacte.</summary>
        public static event Action DeviceChanged;

        public static void SetPadMode(bool on)
        {
            if (on == PadMode) return;
            PadMode = on;
            DeviceChanged?.Invoke();
        }

        /// <summary>Libellé manette de la lettre « c » (jeton {k:c}, {p:c}) ; null si la lettre n'a pas d'équivalent (repli : clavier).
        /// Table dans ChMickair.Sim.ControlLabels (pure, testée) : les commandes de vol suivent le pilotage à la manette.</summary>
        public static string PadLabel(char c) => ControlLabels.PadLetter(c);

        /// <summary>Remplace les jetons de touches (v19 : {k:x}, {p:x} et {c:nom|clavier}) par le libellé du périphérique
        /// courant (ControlLabels.Resolve : clavier si la dernière action vient du clavier, manette sinon).</summary>
        public static string ResolveKeys(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            return ControlLabels.Resolve(text, PadMode, Code, KeyLabel);
        }

        /// <summary>Libellé (majuscule) de la touche lettre « c » sur la disposition courante ; repli : la lettre US.</summary>
        public static string KeyLabel(char c)
        {
            Load();
            c = char.ToLowerInvariant(c);
            return KeyLabels.TryGetValue(c, out var s) ? s : char.ToUpperInvariant(c).ToString();
        }

        /// <summary>
        /// Relit la disposition du clavier (au plus toutes les 0,5 s, à appeler chaque image) : si un libellé a changé,
        /// LanguageChanged est déclenché pour reconstruire les textes.
        /// </summary>
        public static void PollKeyLayout()
        {
            if (Time.unscaledTime < _nextKeyPoll) return;
            _nextKeyPoll = Time.unscaledTime + 0.5f;
            RefreshKeyLabels();
        }

        /// <summary>Captures : force une disposition (« azerty », « qwerty ») ; null rend la disposition réelle.</summary>
        public static void ForceKeyLayout(string layout)
        {
            Load();
            _forcedKeyLayout = layout;
            RefreshKeyLabels();
        }

        /// <summary>Libellés des 26 lettres sur la disposition courante (Keyboard.current[Key.X].displayName).</summary>
        public static void RefreshKeyLabels()
        {
            var sig = new StringBuilder(26);
            for (char c = 'a'; c <= 'z'; c++)
            {
                string label = ReadKeyLabel(c);
                KeyLabels[c] = label;
                sig.Append(label);
            }
            string s = sig.ToString();
            if (s == _keyLayoutSig) return;
            bool first = _keyLayoutSig.Length == 0;
            _keyLayoutSig = s;
            if (!first) RaiseChanged();
        }

        static string ReadKeyLabel(char c)
        {
            string us = char.ToUpperInvariant(c).ToString();
            if (_forcedKeyLayout == "azerty")
            {
                // Table AZERTY : positions US → lettres françaises (A→Q, Q→A, W→Z, Z→W, M→virgule).
                switch (c)
                {
                    case 'a': return "Q";
                    case 'q': return "A";
                    case 'w': return "Z";
                    case 'z': return "W";
                    case 'm': return ",";
                }
                return us;
            }
            if (_forcedKeyLayout == null)
            {
                var kb = Keyboard.current;
                if (kb != null && System.Enum.TryParse(us, out Key key) && key != Key.None)
                {
                    string name = kb[key].displayName;
                    if (!string.IsNullOrEmpty(name)) return name.ToUpperInvariant();
                }
            }
            return us;
        }

        /// <summary>Texte formaté avec les arguments (%s, %d, %.Nf).</summary>
        public static string F(string key, params object[] args) => Format(Get(key), args);

        /// <summary>Préfixes des noms de lieux (v17), essayés dans cet ordre : POI_NAME_<id> (points de la carte),
        /// HAMLET_<id> (hameaux), SHUTTLE_<id> (arrêts de navette sans lieu propre), REGION_<id> (la vallée).</summary>
        static readonly string[] PlacePrefixes = { "POI_NAME_", "HAMLET_", "SHUTTLE_", "REGION_" };

        /// <summary>Nom d'un lieu dans la langue courante : TOUS les affichages (menu, carte, GPS, missions, compétitions,
        /// bulletin, toasts) passent par ici. `frFallback` (nom de region.json) sert si aucune clé n'existe.</summary>
        public static string PlaceName(string id, string frFallback)
        {
            Load();
            if (!string.IsNullOrEmpty(id))
                foreach (var prefix in PlacePrefixes)
                    if (Table.ContainsKey(prefix + id)) return Get(prefix + id);
            return frFallback ?? id ?? "";
        }

        /// <summary>Nom court d'un lieu (v24) : ce qui précède « · » (« Atterrissage du Soaring · manche à air » donne
        /// « Atterrissage du Soaring »). Pour les boutons et les listes à place étroite.</summary>
        public static string ShortName(string full)
        {
            if (string.IsNullOrEmpty(full)) return full ?? "";
            int cut = full.IndexOf(" · ", StringComparison.Ordinal);
            return cut > 0 ? full.Substring(0, cut) : full;
        }

        /// <summary>Clé de nom de lieu présente (POI_NAME_, HAMLET_, SHUTTLE_ ou REGION_) : pour les tests de cohérence.</summary>
        public static bool HasPlaceName(string id)
        {
            Load();
            foreach (var prefix in PlacePrefixes)
                if (Table.ContainsKey(prefix + id)) return true;
            return false;
        }

        public static string Format(string fmt, params object[] args)
        {
            if (fmt == null) return "";
            var sb = new StringBuilder(fmt.Length + 16);
            int argi = 0;
            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];
                if (c != '%' || i + 1 >= fmt.Length) { sb.Append(c); continue; }
                if (fmt[i + 1] == '%') { sb.Append('%'); i++; continue; }
                int j = i + 1;
                bool plus = false;
                if (j < fmt.Length && fmt[j] == '+') { plus = true; j++; }
                int decimals = -1;
                if (j < fmt.Length && fmt[j] == '.')
                {
                    j++;
                    decimals = 0;
                    while (j < fmt.Length && char.IsDigit(fmt[j])) { decimals = decimals * 10 + (fmt[j] - '0'); j++; }
                }
                if (j >= fmt.Length) { sb.Append(fmt, i, fmt.Length - i); break; }
                char conv = fmt[j];
                object a = argi < args.Length ? args[argi] : "";
                argi++;
                string s;
                switch (conv)
                {
                    case 'd':
                        s = Convert.ToInt64(Math.Round(Convert.ToDouble(a, CultureInfo.InvariantCulture), MidpointRounding.AwayFromZero))
                                .ToString(CultureInfo.InvariantCulture);
                        break;
                    case 'f':
                        // Virgule décimale en français et en espagnol, point en anglais (v19).
                        s = ChMickair.Sim.TextFormat.Decimal(Convert.ToDouble(a, CultureInfo.InvariantCulture), decimals < 0 ? 6 : decimals, Code);
                        break;
                    default:
                        s = Convert.ToString(a, CultureInfo.InvariantCulture);
                        break;
                }
                if (plus && conv != 's' && !s.StartsWith("-", StringComparison.Ordinal)) s = "+" + s;
                sb.Append(s);
                i = j;
            }
            return sb.ToString();
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "i18n", "strings.csv");
                ParseCsv(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception e)
            {
                Debug.LogError("[Ch'Mickair] strings.csv illisible : " + e.Message);
            }
            if (Application.systemLanguage == SystemLanguage.French) _lang = 0;
            else if (Application.systemLanguage == SystemLanguage.Spanish) _lang = 2;
            else _lang = 1;
            RefreshKeyLabels();
            // Clavier branché, débranché ou reconfiguré : les libellés sont relus tout de suite.
            InputSystem.onDeviceChange += (device, change) => RefreshKeyLabels();
        }

        // Analyseur CSV minimal : champs entre guillemets, guillemets doublés, retours à la ligne dans les champs.
        static void ParseCsv(string text)
        {
            var fields = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false;
            bool first = true;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cur.Append(c);
                    continue;
                }
                if (c == '"') { quoted = true; continue; }
                if (c == ',') { fields.Add(cur.ToString()); cur.Length = 0; continue; }
                if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString());
                    cur.Length = 0;
                    if (!first && fields.Count >= 4 && fields[0].Length > 0)
                        Table[fields[0]] = new[] { fields[1], fields[2], fields[3] };
                    fields.Clear();
                    first = false;
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0 || fields.Count > 0)
            {
                fields.Add(cur.ToString());
                if (!first && fields.Count >= 4 && fields[0].Length > 0)
                    Table[fields[0]] = new[] { fields[1], fields[2], fields[3] };
            }
        }
    }
}
