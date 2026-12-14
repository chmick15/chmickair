using System;
using System.Collections.Generic;

// « Dale Tiempo al Tiempo » (chantier 6 c) : progressive house cinématique, 124 BPM, 84 mesures (2 min 43 s), La mineur
// sur Am7 – Fmaj7 – Cmaj7 – G6, deux drops. Composition originale, transcrite de la maquette Strudel validée par le client
// (docs/fr/musique-ambiances.md, section « Dale ») : aucun fichier audio, aucune œuvre existante.
// Neuf sections (en mesures) : intro 4, montée 12, premier drop 16, breakdown 8, fragments 8, pré-drop 4, second drop 16,
// outro 8, atmosphère finale 8. Douze couches : accords (supersaw / triangle, enveloppes lentes attack/release), thème
// (triangle), réponse et couche aiguë (sine), sub, mid bass (pan animé), grosse caisse, clap, charleston, arpège « cristal »,
// cliquetis (pan animé) et shakers (pan animé).
//
// RENDU PAR BLOCS (⚠️ perf, P3 du doc) : 84 mesures en stéréo flottant ≈ 62 Mo ; on ne les rend jamais d'un coup en jeu.
// Renderer.RenderBars(débutMesure, nbMesures, tampon) calcule une plage quelconque de mesures ; Blocks = 7 blocs de 12 mesures
// (≈ 23 s, ≈ 9 Mo). Chaque son porte sa propre queue (release, délais, « room ») : un bloc rend aussi les sons commencés dans
// les mesures précédentes (retour arrière de LookbackBars, avec bouclage 84 → 0), donc le rendu est identique quel que soit le
// découpage (test) et la fin se raccorde au début de la boucle sans clic. Tout est déterministe : bruits par hachage entier
// (aucun état), oscillateurs à phase analytique, filtres amorcés quelques milliers d'échantillons avant la fenêtre.
// Aucune allocation pendant le rendu : seuls le tampon de travail et les tables de motifs sont alloués à la construction.
namespace ChMickair.Sim.Audio
{
    public static class DaleMusic
    {
        public const int Rate = 48000;
        public const double Bpm = 124.0;
        public const int BeatsPerBar = 4;
        public const int Bars = 84;
        public const int BlockBars = 12;
        public const int Blocks = Bars / BlockBars;               // 7 blocs
        public const float Peak = 0.45f;                           // plafond doux (limiteur), comme les autres pistes
        public const int LookbackBars = 6;                         // queue la plus longue : release 6 s + délais ≈ 8 s ≈ 4,2 mesures
        public const int MaxBlockFrames = 1200000;

        /// <summary>Échantillons par mesure (non entier : 92 903,2…) ; les positions sont arrondies depuis le temps exact, sans dérive.</summary>
        public static double BarSamplesExact => BeatsPerBar * 60.0 * Rate / Bpm;

        public static int BarStartSample(int bar) => (int)Math.Round(bar * BarSamplesExact);
        public static int TotalSamples => BarStartSample(Bars);
        public static int BlockStartBar(int block) => block * BlockBars;
        public static int BlockFrames(int block) => BarStartSample((block + 1) * BlockBars) - BarStartSample(block * BlockBars);
        public static double DurationSeconds => TotalSamples / (double)Rate;

        /// <summary>Balance stéréo animée « sine.slow(n).range(lo, hi) » à l'instant donné (en mesures depuis le début) : toujours dans [lo, hi].</summary>
        public static double PanAt(double bars, double periodBars, double lo, double hi)
            => lo + (hi - lo) * (0.5 + 0.5 * Math.Sin(2.0 * Math.PI * bars / periodBars));

        // ————————————————————————————————————— partition —————————————————————————————————————

        static readonly int[] SecStart = { 0, 4, 16, 32, 40, 48, 52, 68, 76 };
        static readonly int[] SecLen = { 4, 12, 16, 8, 8, 4, 16, 8, 8 };

        enum Kind { Pad, Note, Kick, Clap, Hat, Rim, Shaker }
        enum Wave { Sine, Tri, Saw }

        sealed class Part
        {
            public int Sec;
            public Kind Kind;
            public Wave Wave;
            public string Pat = "";
            public int Span = 1;                 // .slow(n) : nombre de mesures que dure un tour du motif
            public double[] Gains;               // un gain, ou un gain par pas (".25 .5 …")
            public double Lpf = 20000, Att = 0.004, Rel = 0.06, Delay, Room;
            public double PanPeriod, PanLo = 0.5, PanHi = 0.5;
            // Table des pas, remplie à la construction du moteur.
            public double[] StepT, StepD;
            public int[] StepMidi;
        }

        static Part P(int sec, Kind kind, string pat, double gain, Wave wave = Wave.Sine, int span = 1, double lpf = 20000,
            double delay = 0, double room = 0, double att = 0.004, double rel = 0.06, double panPeriod = 0, double panLo = 0.5, double panHi = 0.5,
            double[] gains = null)
            => new Part { Sec = sec, Kind = kind, Pat = pat, Gains = gains ?? new[] { gain }, Wave = wave, Span = span, Lpf = lpf, Delay = delay,
                Room = room, Att = att, Rel = rel, PanPeriod = panPeriod, PanLo = panLo, PanHi = panHi };

        const string Am7 = "Am7";
        // Voicings (notes MIDI) de Am7 Fmaj7 Cmaj7 G6 : un accord par mesure, tour de quatre mesures redémarré à chaque section.
        static readonly int[][] Chords =
        {
            new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 55, 59, 60, 64 }, new[] { 55, 59, 62, 64 },
        };

        static readonly Part[] Layers = BuildLayers();

        static Part[] BuildLayers()
        {
            var L = new List<Part>();
            // 1. Harmonie (gain, filtre, attack, release en secondes)
            void Pad(int s, Wave w, double lpf, double att, double rel, double g) => L.Add(P(s, Kind.Pad, Am7, g, w, 1, lpf, 0, 0, att, rel));
            Pad(0, Wave.Tri, 700, 2, 4, .10); Pad(1, Wave.Saw, 1200, 2, 4, .14); Pad(2, Wave.Saw, 1800, 1, 3, .19);
            Pad(3, Wave.Tri, 750, 3, 5, .09); Pad(4, Wave.Tri, 1100, 2, 4, .12); Pad(5, Wave.Saw, 1700, 1, 3, .15);
            Pad(6, Wave.Saw, 2400, 1, 3, .23); Pad(7, Wave.Tri, 1100, 3, 5, .11); Pad(8, Wave.Tri, 650, 4, 6, .08);

            // 2. Thème principal (triangle)
            const string t8 = "a4 c5 e5 g5 e5 d5 c5 e5";
            const string t16 = "a4 c5 e5 g5 e5 d5 c5 e5 g5 e5 d5 c5 b4 d5 g5 e5";
            L.Add(P(0, Kind.Note, t8, .17, Wave.Tri, 2, 2600, .25, .3));
            L.Add(P(1, Kind.Note, t16, .19, Wave.Tri, 4, 2800, .25, .3));
            L.Add(P(2, Kind.Note, t16, .24, Wave.Tri, 4, 3400, .22, .3));
            L.Add(P(4, Kind.Note, "a4 ~ c5 ~ e5 ~ g5 ~ e5 ~ d5 ~ c5 ~ e5 ~", .15, Wave.Tri, 4, 2500, .35, .45));
            L.Add(P(5, Kind.Note, "b4 d5 e5 g5", .19, Wave.Tri, 2, 3000, .3, .4));
            L.Add(P(6, Kind.Note, "a4 c5 e5 g5 a5 g5 e5 d5 c5 e5 g5 e5 d5 c5 b4 a4", .27, Wave.Tri, 4, 3800, .25, .35));
            L.Add(P(7, Kind.Note, t8, .14, Wave.Tri, 2, 2400, .4, .5));
            L.Add(P(8, Kind.Note, "a4 ~ e5 ~ c5 ~ a4 ~", .09, Wave.Tri, 2, 1800, .5, .6));

            // 3. Mélodie de réponse (sine)
            L.Add(P(2, Kind.Note, "~ ~ e5 ~ g5 ~ e5 ~ d5 ~ c5 ~ b4 ~ d5 ~", .065, Wave.Sine, 4, 3500, 0, .4));
            L.Add(P(3, Kind.Note, "e5 ~ ~ ~ g5 ~ ~ ~ e5 ~ ~ ~ d5 ~ ~ ~", .055, Wave.Sine, 4, 3000, 0, .5));
            L.Add(P(4, Kind.Note, "~ ~ e5 ~ g5 ~ a5 ~ g5 ~ e5 ~ d5 ~ c5 ~", .075, Wave.Sine, 4, 3600, 0, .5));
            L.Add(P(5, Kind.Note, "e5 ~ g5 ~", .08, Wave.Sine, 2, 4000, 0, .4));
            L.Add(P(6, Kind.Note, "e5 ~ g5 ~ a5 ~ g5 ~ e5 ~ d5 ~ c5 ~ b4 ~", .105, Wave.Sine, 4, 4200, .3, .4));
            L.Add(P(7, Kind.Note, "e5 ~ g5 ~ e5 ~ d5 ~", .065, Wave.Sine, 2, 3000, 0, .5));

            // 4. Couche aiguë
            L.Add(P(6, Kind.Note, "a5 ~ c6 ~ e6 ~ g6 ~ e6 ~ d6 ~ c6 ~ b5 ~", .07, Wave.Sine, 4, 5200, .3, .5));
            L.Add(P(7, Kind.Note, "a5 ~ e6 ~ c6 ~ a5 ~", .055, Wave.Sine, 2, 4500, .4, .6));

            // 5. Sub bass (centre)
            const string subA = "a1 ~ ~ ~ f1 ~ ~ ~ c2 ~ ~ ~ g1 ~ ~ ~";
            const string subB = "a1 ~ a1 ~ f1 ~ f1 ~ c2 ~ c2 ~ g1 ~ g1 ~";
            void Sub(int s, string pat, double g) => L.Add(P(s, Kind.Note, pat, g, Wave.Sine, 1, 120, 0, 0, 0.006, 0.08));
            Sub(1, subA, .22); Sub(2, subB, .31); Sub(3, subA, .18); Sub(4, subA, .22);
            Sub(5, "a1 ~ f1 ~", .24); Sub(6, subB, .34); Sub(7, subA, .18); Sub(8, subA, .12);

            // 6. Mid bass (rebond, pan animé)
            const string midA = "a2 ~ a2 ~ f2 ~ f2 ~ c3 ~ c3 ~ g2 ~ g2 ~";
            void Mid(int s, string pat, double lpf, double g, double per, double lo, double hi)
                => L.Add(P(s, Kind.Note, pat, g, Wave.Tri, 1, lpf, 0, 0, 0.006, 0.06, per, lo, hi));
            Mid(1, midA, 350, .075, 8, .35, .65);
            Mid(2, "a2 ~ a2 a2 f2 ~ f2 ~ c3 ~ c3 c3 g2 ~ g2 ~", 450, .12, 6, .3, .7);
            Mid(4, midA, 320, .065, 8, .4, .6);
            Mid(5, "a2 ~ f2 ~ c3 ~ g2 ~", 400, .08, 4, .35, .65);
            Mid(6, "a2 ~ a2 a2 f2 ~ f2 f2 c3 ~ c3 c3 g2 ~ g2 g2", 520, .15, 4, .3, .7);
            Mid(7, midA, 350, .075, 8, .35, .65);

            // 7. Grosse caisse
            L.Add(P(0, Kind.Kick, "bd ~ ~ ~", .35));
            L.Add(P(1, Kind.Kick, "bd ~ ~ ~ bd ~ ~ ~", .48));
            L.Add(P(2, Kind.Kick, "bd ~ ~ ~ bd ~ ~ ~", .75));
            L.Add(P(4, Kind.Kick, "bd ~ ~ ~", .35));
            L.Add(P(5, Kind.Kick, "bd ~ ~ ~", .48));
            L.Add(P(6, Kind.Kick, "bd ~ ~ ~ bd ~ ~ ~", .86));
            L.Add(P(7, Kind.Kick, "bd ~ ~ ~", .35));

            // 8. Clap
            const string cp = "~ cp ~ cp";
            L.Add(P(1, Kind.Clap, cp, .14)); L.Add(P(2, Kind.Clap, cp, .26)); L.Add(P(4, Kind.Clap, cp, .10));
            L.Add(P(5, Kind.Clap, cp, .16)); L.Add(P(6, Kind.Clap, cp, .31)); L.Add(P(7, Kind.Clap, cp, .12));

            // 9. Charleston
            L.Add(P(0, Kind.Hat, "~ hh ~ hh", .045)); L.Add(P(1, Kind.Hat, "hh*4", .075)); L.Add(P(2, Kind.Hat, "hh*8", .12));
            L.Add(P(3, Kind.Hat, "hh*4", .045)); L.Add(P(4, Kind.Hat, "hh*4", .065)); L.Add(P(5, Kind.Hat, "hh*8", .08));
            L.Add(P(6, Kind.Hat, "hh*8", .15)); L.Add(P(7, Kind.Hat, "hh*4", .06));

            // 10. Arpège « cristal » (sine)
            const string ar8 = "a5 e5 c6 e5 g5 d5 b5 d5";
            L.Add(P(0, Kind.Note, "a5 ~ e5 ~", .045, Wave.Sine, 1, 20000, .3, .5));
            L.Add(P(1, Kind.Note, "a5 e5 c6 e5", .06, Wave.Sine, 2, 20000, .3, .5));
            L.Add(P(2, Kind.Note, ar8, .085, Wave.Sine, 2, 20000, .3, .5));
            L.Add(P(3, Kind.Note, "a5 ~ e5 ~ c6 ~ e5 ~", .045, Wave.Sine, 1, 20000, .4, .6));
            L.Add(P(4, Kind.Note, "a5 ~ e5 ~ c6 ~ e5 ~", .06, Wave.Sine, 1, 20000, .4, .6));
            L.Add(P(5, Kind.Note, "e5 g5 a5 c6", .075, Wave.Sine, 1, 20000, .3, .5));
            L.Add(P(6, Kind.Note, ar8, .10, Wave.Sine, 2, 20000, .25, .5));
            L.Add(P(7, Kind.Note, "a5 ~ e5 ~ c6 ~ e5 ~", .055, Wave.Sine, 1, 20000, .4, .6));
            L.Add(P(8, Kind.Note, "a5 ~ e5 ~", .035, Wave.Sine, 1, 20000, .5, .6));

            // 11. Cliquetis (pan animé sur toute la largeur)
            L.Add(P(3, Kind.Rim, "~ rim ~ ~ rim ~ rim ~", .12, panPeriod: 3, panLo: 0, panHi: 1));
            L.Add(P(4, Kind.Rim, "~ rim ~ rim ~ ~ rim ~", .14, panPeriod: 2, panLo: 0, panHi: 1));
            L.Add(P(5, Kind.Rim, "~ rim ~ rim ~ ~ rim ~", .12, panPeriod: 2, panLo: 0, panHi: 1));
            L.Add(P(6, Kind.Rim, "~ rim ~ [rim rim] ~ rim ~ rim", .17, panPeriod: 3, panLo: 0, panHi: 1));
            L.Add(P(7, Kind.Rim, "~ rim ~ ~ rim ~ ~ ~", .075, panPeriod: 4, panLo: 0, panHi: 1));

            // 12. Shakers (pan animé)
            L.Add(P(3, Kind.Shaker, "~ sh ~ ~ sh ~ ~ sh", .065, panPeriod: 4, panLo: 0, panHi: 1));
            L.Add(P(4, Kind.Shaker, "~ sh ~ sh ~ ~ sh ~", .085, panPeriod: 3, panLo: 0, panHi: 1));
            L.Add(P(5, Kind.Shaker, "~ sh ~ sh ~ sh ~ sh", .10, panPeriod: 3, panLo: 0, panHi: 1));
            L.Add(P(6, Kind.Shaker, "sh*8", 0, panPeriod: 5, panLo: 0, panHi: 1, gains: new[] { .25, .5, .2, .4, .3, .6, .2, .4 }));
            L.Add(P(7, Kind.Shaker, "~ sh ~ sh ~ ~ sh ~", .075, panPeriod: 4, panLo: 0, panHi: 1));

            var parts = L.ToArray();
            foreach (var p in parts) if (p.Kind != Kind.Pad) ParsePattern(p);
            return parts;
        }

        // Mini-notation minimale : jetons séparés par des espaces, « ~ » silence, « x*n » répétition, « [a b] » sous-division.
        static void ParsePattern(Part p)
        {
            var slots = new List<string>();
            var toks = p.Pat.Split(' ');
            for (int i = 0; i < toks.Length; i++)
            {
                if (toks[i].Length == 0) continue;
                if (toks[i][0] == '[')
                {
                    string g = toks[i].TrimStart('[');
                    while (!toks[i].EndsWith("]")) { i++; g += " " + toks[i].TrimEnd(']'); }
                    slots.Add("[" + g.TrimEnd(']') + "]");
                }
                else slots.Add(toks[i]);
            }
            var ts = new List<double>(); var ds = new List<double>(); var ms = new List<int>();
            for (int s = 0; s < slots.Count; s++)
            {
                double t0 = s / (double)slots.Count, dt = 1.0 / slots.Count;
                string tk = slots[s];
                if (tk[0] == '[')
                {
                    var sub = tk.Trim('[', ']').Split(' ');
                    for (int j = 0; j < sub.Length; j++) AddStep(sub[j], t0 + dt * j / sub.Length, dt / sub.Length, ts, ds, ms);
                }
                else if (tk.Contains("*"))
                {
                    var q = tk.Split('*');
                    int n = int.Parse(q[1]);
                    for (int j = 0; j < n; j++) AddStep(q[0], t0 + dt * j / n, dt / n, ts, ds, ms);
                }
                else AddStep(tk, t0, dt, ts, ds, ms);
            }
            p.StepT = ts.ToArray(); p.StepD = ds.ToArray(); p.StepMidi = ms.ToArray();
        }

        static void AddStep(string tok, double t, double d, List<double> ts, List<double> ds, List<int> ms)
        {
            if (tok == "~") return;
            ts.Add(t); ds.Add(d); ms.Add(Midi(tok));
        }

        static int Midi(string name)
        {
            if (name.Length != 2 || !char.IsLetter(name[0]) || !char.IsDigit(name[1])) return 0;   // bd, cp, hh, sh, rim : sans hauteur
            int semi;
            switch (name[0]) { case 'c': semi = 0; break; case 'd': semi = 2; break; case 'e': semi = 4; break; case 'f': semi = 5; break;
                case 'g': semi = 7; break; case 'a': semi = 9; break; default: semi = 11; break; }
            return 12 * (name[1] - '0' + 1) + semi;
        }

        // ————————————————————————————————————— moteur —————————————————————————————————————

        public sealed class Renderer
        {
            const int Warm = 6144;                  // amorçage des filtres avant la fenêtre demandée
            const int ScratchLen = 520000;          // plus longue voix : accord de 1 mesure + release 6 s ≈ 8 s
            readonly float[] _scratch = new float[ScratchLen + Warm + 16];
            // Prises de la queue (délai/room) d'une voix : décalage en échantillons et gains gauche/droite.
            readonly int[] _tapOff = new int[12];
            readonly float[] _tapL = new float[12], _tapR = new float[12];
            int _taps;
            static readonly int[] RoomOff = { 1800, 2900, 4300, 6300, 8700, 11600 };
            static readonly double[] DelayGain = { 1.0, 0.55, 0.30 };
            static readonly double[] RoomGain = { .30, .26, .22, .18, .14, .10 };

            /// <summary>Rend `nBars` mesures à partir de `startBar` en stéréo entrelacée (L R L R…) dans `dest`, renvoie le nombre d'images.
            /// `dest` doit contenir au moins 2 × images ; il est entièrement écrit.</summary>
            public int RenderBars(int startBar, int nBars, float[] dest)
            {
                if (startBar < 0 || nBars <= 0 || startBar + nBars > Bars) throw new ArgumentOutOfRangeException(nameof(startBar));
                int origin = BarStartSample(startBar);
                int frames = BarStartSample(startBar + nBars) - origin;
                if (dest.Length < frames * 2) throw new ArgumentException("tampon trop court", nameof(dest));
                Array.Clear(dest, 0, frames * 2);
                double barLen = BarSamplesExact;
                for (int b = startBar - LookbackBars; b < startBar + nBars; b++)
                {
                    int wb = ((b % Bars) + Bars) % Bars;
                    int sec = SectionOf(wb);
                    for (int li = 0; li < Layers.Length; li++)
                    {
                        var p = Layers[li];
                        if (p.Sec != sec) continue;
                        int sb = wb - SecStart[sec];
                        if (p.Kind == Kind.Pad) EmitPad(p, b, wb, sb, origin, frames, dest, barLen);
                        else EmitSteps(p, b, wb, sb, origin, frames, dest, barLen);
                    }
                }
                // Limiteur doux (sans état, donc indépendant du découpage en blocs) : jamais d'écrêtage, linéaire en dessous de ≈ 0,3.
                for (int i = 0; i < frames * 2; i++)
                    dest[i] = (float)(Peak * Math.Tanh(dest[i] * MasterGain / Peak));
                return frames;
            }

            public int RenderBlock(int block, float[] dest) => RenderBars(BlockStartBar(block), BlockBars, dest);

            static int SectionOf(int bar)
            {
                for (int s = SecStart.Length - 1; s >= 0; s--) if (bar >= SecStart[s]) return s;
                return 0;
            }

            void EmitPad(Part p, int b, int wb, int sb, int origin, int frames, float[] dest, double barLen)
            {
                int start = (int)Math.Round(b * barLen) - origin;
                int gate = (int)Math.Round((b + 1) * barLen) - (int)Math.Round(b * barLen);
                int rel = (int)(p.Rel * Rate);
                double lvl = Math.Min(1.0, gate / (p.Att * Rate));            // niveau atteint à la fin de la porte
                var chord = Chords[sb % Chords.Length];
                int total = Math.Min(gate + rel, ScratchLen);
                SetTaps(0, 0, 0.5, 0.5, p.Gains[0] * PadScale);
                if (!Range(start, total, frames, out int lo, out int hi)) return;
                FillPad(p, chord, gate, rel, lvl, lo, hi);
                Mix(dest, frames, start, lo, hi);
            }

            void EmitSteps(Part p, int b, int wb, int sb, int origin, int frames, float[] dest, double barLen)
            {
                int j = sb % p.Span;                                       // mesure courante dans un tour du motif
                for (int i = 0; i < p.StepT.Length; i++)
                {
                    double bars = p.StepT[i] * p.Span;
                    if (bars < j - 1e-9 || bars >= j + 1 - 1e-9) continue;
                    double posBars = b + (bars - j);
                    int start = (int)Math.Round(posBars * barLen) - origin;
                    int absStart = (int)Math.Round((wb + (bars - j)) * barLen);
                    int gate = Math.Max(1, (int)Math.Round(p.StepD[i] * p.Span * barLen));
                    double gain = p.Gains[p.Gains.Length == 1 ? 0 : i % p.Gains.Length];
                    double pan = 0.5;
                    if (p.PanPeriod > 0) pan = PanAt(wb + (bars - j), p.PanPeriod, p.PanLo, p.PanHi);
                    int len = VoiceLength(p, gate);
                    double dly = p.Delay, room = p.Room;
                    SetTaps(dly, room, pan, 0.5, gain * KindScale(p.Kind));
                    int tailMax = 0;
                    for (int q = 0; q < _taps; q++) tailMax = Math.Max(tailMax, _tapOff[q]);
                    if (!Range(start, len, frames, out int lo, out int hi, tailMax)) continue;
                    FillVoice(p, i, gate, len, lo, hi, absStart);
                    Mix(dest, frames, start, lo, hi);
                }
            }

            static int VoiceLength(Part p, int gate)
            {
                switch (p.Kind)
                {
                    case Kind.Kick: return Rate * 45 / 100;
                    case Kind.Clap: return Rate * 25 / 100;
                    case Kind.Hat: return Rate * 12 / 100;
                    case Kind.Rim: return Rate * 8 / 100;
                    case Kind.Shaker: return Rate * 20 / 100;
                    default: return Math.Min(ScratchLen, gate + (int)(p.Rel * Rate));
                }
            }

            // Plage utile de la voix dans la fenêtre [0, frames), prises de queue comprises : indices locaux lo..hi (hi exclu).
            static bool Range(int start, int len, int frames, out int lo, out int hi, int tailMax = 0)
            {
                lo = Math.Max(0, -(start + tailMax));
                hi = Math.Min(len, frames - start);
                return hi > lo;
            }

            // Prises : écho principal, 3 répétitions de délai (3/4 de temps ≈ 363 ms, 0,55 puis 0,30 de gain) et une grappe « room ».
            void SetTaps(double delay, double room, double pan, double _, double amp)
            {
                _taps = 0;
                AddTap(0, pan, amp);
                if (delay > 0)
                {
                    int d = (int)Math.Round(0.75 * 60.0 * Rate / Bpm);
                    for (int i = 0; i < 3; i++) AddTap(d * (i + 1), Clamp01(pan + ((i & 1) == 0 ? 0.25 : -0.25)), amp * delay * DelayGain[i]);
                }
                if (room > 0)
                    for (int i = 0; i < RoomOff.Length; i++)
                        AddTap(RoomOff[i], Clamp01(0.5 + ((i & 1) == 0 ? 0.3 : -0.3)), amp * room * RoomGain[i] * 0.5);
            }

            void AddTap(int off, double pan, double amp)
            {
                double a = pan * Math.PI * 0.5;
                _tapOff[_taps] = off;
                _tapL[_taps] = (float)(amp * Math.Cos(a) * 1.4142135);
                _tapR[_taps] = (float)(amp * Math.Sin(a) * 1.4142135);
                _taps++;
            }

            static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

            // Ajoute la voix (scratch local lo..hi) à chaque prise, restreinte à la fenêtre.
            void Mix(float[] dest, int frames, int start, int lo, int hi)
            {
                for (int t = 0; t < _taps; t++)
                {
                    int off = _tapOff[t];
                    float gl = _tapL[t], gr = _tapR[t];
                    int k0 = Math.Max(lo, -(start + off));
                    int k1 = Math.Min(hi, frames - start - off);
                    for (int k = k0; k < k1; k++)
                    {
                        float v = _scratch[k - lo];
                        int idx = (start + off + k) * 2;
                        dest[idx] += v * gl;
                        dest[idx + 1] += v * gr;
                    }
                }
            }

            // ——— voix ———

            void FillPad(Part p, int[] chord, int gate, int rel, double lvl, int lo, int hi)
            {
                int w = Math.Max(0, lo - Warm);
                int voices = p.Wave == Wave.Saw ? 3 : 1;
                int n = chord.Length * voices;
                var inc = _inc;                                               // tableaux de travail réutilisés : aucune allocation
                var ph = _ph;
                for (int c = 0; c < chord.Length; c++)
                    for (int v = 0; v < voices; v++)
                    {
                        double cents = voices == 1 ? 0 : (v - 1) * 12.0;
                        double f = Hz(chord[c]) * Math.Pow(2.0, cents / 1200.0);
                        int i = c * voices + v;
                        inc[i] = f / Rate;
                        ph[i] = ((inc[i] * w) + 0.173 * i) % 1.0;
                    }
                double a = 1.0 - Math.Exp(-2.0 * Math.PI * p.Lpf / Rate);
                double y1 = 0, y2 = 0;
                double norm = 1.0 / (chord.Length * voices) * 1.6;
                bool saw = p.Wave == Wave.Saw;
                double attS = p.Att * Rate;
                for (int k = w; k < hi; k++)
                {
                    double s = 0;
                    for (int i = 0; i < n; i++)
                    {
                        double x = ph[i];
                        s += saw ? 2.0 * x - 1.0 : 4.0 * Math.Abs(x - 0.5) - 1.0;
                        x += inc[i]; if (x >= 1.0) x -= 1.0;
                        ph[i] = x;
                    }
                    y1 += a * (s * norm - y1);
                    y2 += a * (y1 - y2);
                    if (k < lo) continue;
                    double env = k < gate ? Math.Min(1.0, k / attS) : Math.Max(0.0, lvl * (1.0 - (k - gate) / (double)rel));
                    _scratch[k - lo] = (float)(y2 * env);
                }
            }

            void FillVoice(Part p, int step, int gate, int len, int lo, int hi, int absStart)
            {
                uint seed = (uint)absStart * 2654435761u + (uint)p.Kind * 40503u;
                switch (p.Kind)
                {
                    case Kind.Note: FillNote(p, p.StepMidi[step], gate, len, lo, hi); break;
                    case Kind.Kick:
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            double ph = 2.0 * Math.PI * (45.0 * t + 65.0 * 0.03 * (1.0 - Math.Exp(-t / 0.03)));
                            double v = Math.Exp(-t / 0.11) * Math.Sin(ph) + 0.25 * Math.Exp(-t / 0.002) * Noise(seed, k);
                            _scratch[k - lo] = (float)(Math.Min(1.0, k / (Rate * 0.001)) * v);
                        }
                        break;
                    case Kind.Clap:
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            double burst = Math.Exp(-(t % 0.011) / 0.004) * (t < 0.033 ? 1.0 : 0.0);
                            double env = burst + 0.7 * Math.Exp(-Math.Max(0.0, t - 0.033) / 0.06) * (t >= 0.033 ? 1.0 : 0.0);
                            double x = 0.5 * (Noise(seed, k) + Noise(seed, k - 1) - Noise(seed, k - 2) - Noise(seed, k - 3));
                            _scratch[k - lo] = (float)(env * x * 0.9 * Math.Min(1.0, k / (Rate * 0.001)));
                        }
                        break;
                    case Kind.Hat:
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            _scratch[k - lo] = (float)(0.8 * Math.Exp(-t / 0.028) * (Noise(seed, k) - Noise(seed, k - 1)) * Math.Min(1.0, k / (Rate * 0.0005)));
                        }
                        break;
                    case Kind.Shaker:
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            double env = Math.Min(1.0, t / 0.008) * Math.Exp(-t / 0.05);
                            _scratch[k - lo] = (float)(0.6 * env * (Noise(seed, k) - Noise(seed, k - 1)));
                        }
                        break;
                    case Kind.Rim:
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            double nz = 0.5 * (Noise(seed, k) + Noise(seed, k - 1));
                            double v = 0.7 * Math.Exp(-t / 0.015) * nz + 0.5 * Math.Exp(-t / 0.012) * Math.Sin(2.0 * Math.PI * 1700.0 * t);
                            _scratch[k - lo] = (float)(Math.Min(1.0, k / (Rate * 0.002)) * v);
                        }
                        break;
                }
            }

            void FillNote(Part p, int midi, int gate, int len, int lo, int hi)
            {
                double f = Hz(midi);
                double w1 = 2.0 * Math.PI * f / Rate;
                int parts = 1;
                var amp = _partAmp;
                amp[0] = 1.0;
                if (p.Wave == Wave.Tri)
                {
                    parts = 0;
                    for (int h = 1; h <= 9 && h * f < Rate * 0.45; h += 2)
                    {
                        double sign = ((h - 1) / 2) % 2 == 0 ? 1.0 : -1.0;
                        amp[parts] = sign / (h * h) * 0.81 / Math.Sqrt(1.0 + (h * f / p.Lpf) * (h * f / p.Lpf));
                        parts++;
                    }
                }
                else amp[0] = 1.0 / Math.Sqrt(1.0 + (f / p.Lpf) * (f / p.Lpf));
                double attS = Math.Max(1.0, p.Att * Rate);
                double relS = Math.Max(1.0, p.Rel * Rate);
                for (int k = lo; k < hi; k++)
                {
                    double env = Math.Min(1.0, k / attS);
                    if (k > gate) env *= Math.Max(0.0, 1.0 - (k - gate) / relS);
                    double v = 0;
                    for (int q = 0; q < parts; q++)
                    {
                        int h = p.Wave == Wave.Tri ? 2 * q + 1 : 1;
                        v += amp[q] * Math.Sin(w1 * h * k);
                    }
                    _scratch[k - lo] = (float)(env * v);
                }
            }

            readonly double[] _partAmp = new double[8], _inc = new double[16], _ph = new double[16];
        }

        // Échelles par famille : équilibre des couches (Strudel normalise ses échantillons autrement), puis gain général.
        static double KindScale(Kind k)
        {
            switch (k)
            {
                case Kind.Kick: return 0.85;
                case Kind.Clap: return 0.9;
                case Kind.Hat: return 0.8;
                case Kind.Rim: return 0.8;
                case Kind.Shaker: return 0.35;
                default: return 1.0;
            }
        }

        const double PadScale = 1.0;
        /// <summary>Gain général avant le limiteur doux (réglé avec le test de niveau : crête ≈ 0,43).</summary>
        public const double MasterGain = 0.55;

        static double Hz(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

        // Bruit sans état : hachage entier de (graine, index), valeurs dans [-1, 1).
        static double Noise(uint seed, int k)
        {
            uint x = seed + (uint)k * 0x9E3779B1u;
            x ^= x >> 15; x *= 0x2C1B3C6Du; x ^= x >> 12; x *= 0x297A2D39u; x ^= x >> 15;
            return (x >> 8) / (double)(1u << 23) - 1.0;
        }
    }
}
