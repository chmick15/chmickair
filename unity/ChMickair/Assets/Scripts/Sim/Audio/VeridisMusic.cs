using System;
using System.Collections.Generic;

// « Veridis Futura » (chantier 6 b) : longue forme 124 BPM, La mineur sur Am7 – Fmaj7 – C – G, 160 mesures (≈ 5 min 20 s), pour le
// lobby / la salle d'attente du multijoueur. Composition originale, transcrite de la maquette Strudel validée par le client
// (docs/fr/musique-ambiances.md, section « Veridis Futura ») : aucun fichier audio, aucune œuvre existante.
// Arrangement (arrange de la maquette, en mesures) : intro 0-31 · build 32-63 · break 64-79 et 80-95 · drop 96-127 · sortie 128-159.
// Dix couches : épiano, nappe supersaw, chœur robotique (voix additive à formants, voyelles a/o/e), basse french touch (scie filtrée
// + saturation), sub, kick, charleys, clap, arpège triangle, lead supersaw saturé ; chaque couche a ses gains/filtres par section.
//
// RENDU PAR BLOCS (⚠️ perf, P3 du doc) : 160 mesures en stéréo flottant ≈ 120 Mo, jamais rendues d'un coup en jeu. Blocks = 10 blocs de
// 16 mesures (≈ 31 s, ≈ 12 Mo stéréo) ; le flux (BlockStreamer) n'en garde que deux en mémoire. (Des blocs de 32 mesures coûtaient
// ≈ 1,2 s de CPU en moyenne et jusqu'à 1,6 s au drop : au-dessus du budget de 1,5 s, d'où la moitié.) Même moteur que « Volt » et « Dale » :
// Renderer.RenderBars(débutMesure, nbMesures, tampon), chaque son porte sa queue (délais, « room », release), un bloc rend aussi les
// sons commencés dans les LookbackBars mesures précédentes (bouclage 160 → 0), donc rendu identique quel que soit le découpage et
// raccord de boucle sans clic. Déterministe (bruit par hachage entier, phases analytiques, filtres amorcés avant la fenêtre), aucune
// allocation pendant le rendu, limiteur doux tanh. Les balayages « sine.slow(n) » ont une période (4, 8, 16) qui divise 160 : la
// boucle se raccorde sans saut de filtre.
namespace ChMickair.Sim.Audio
{
    public static class VeridisMusic
    {
        public const int Rate = 48000;
        public const double Bpm = 124.0;
        public const int BeatsPerBar = 4;
        public const int Bars = 160;
        public const int BlockBars = 16;
        public const int Blocks = Bars / BlockBars;               // 10 blocs de 16 mesures
        public const float Peak = 0.45f;                           // plafond doux (limiteur), comme les autres pistes
        public const int LookbackBars = 3;                         // queue la plus longue : release 0,5 s + délais ≈ 1,2 s ≈ 1 mesure
        public const int MaxBlockFrames = 1500000;
        /// <summary>Gain général avant le limiteur doux (réglé avec le test de niveau).</summary>
        public const double MasterGain = 0.30;

        public static double BarSamplesExact => BeatsPerBar * 60.0 * Rate / Bpm;
        public static int BarStartSample(int bar) => (int)Math.Round(bar * BarSamplesExact);
        public static int TotalSamples => BarStartSample(Bars);
        public static int BlockStartBar(int block) => block * BlockBars;
        public static int BlockFrames(int block) => BarStartSample((block + 1) * BlockBars) - BarStartSample(block * BlockBars);
        public static double DurationSeconds => TotalSamples / (double)Rate;

        /// <summary>« sine.slow(period).range(lo, hi) » à l'instant donné (en mesures) : toujours dans [lo, hi].</summary>
        public static double SweepAt(double bars, double periodBars, double lo, double hi)
            => lo + (hi - lo) * (0.5 + 0.5 * Math.Sin(2.0 * Math.PI * bars / periodBars));

        // ————————————————————————————————————— partition —————————————————————————————————————

        /// <summary>Débuts des six sections de l'arrangement : intro, build, break 1, break 2, drop, sortie.</summary>
        public static readonly int[] SectionStart = { 0, 32, 64, 80, 96, 128 };
        public static readonly string[] SectionName = { "intro", "build", "break1", "break2", "drop", "sortie" };
        public static int SectionOf(int bar)
        {
            int s = 0;
            for (int i = 0; i < SectionStart.Length; i++) if (bar >= SectionStart[i]) s = i;
            return s;
        }

        enum Kind { Melody, Pad, Choir, Bass, Sub, Kick, Hat, Clap, Arp, Lead }

        sealed class Layer
        {
            public Kind Kind;
            public int From, To;                           // mesures actives (incluses)
            public double Gain;
            public int Pat;                                // variante de motif de la couche
            public double[] T, D;                          // pas de la mesure : début et durée (fractions de mesure)
            public double LfoLo = 9000, LfoHi = 9000, LfoPeriod = 16;   // coupure du filtre (balayé si Lo ≠ Hi), période en mesures
            public double Att = 0.004, Rel = 0.06;
            public double Delay, DelayTime = 0.363, Feedback = 0.5, Room;
            public double Dist;                            // « distort(x) »
            public int Vowel;                              // chœur : 0 « a » fixe, 1 « <a o e> », 2 « <a e o> »
        }

        static double[] Ts(params double[] v) => v;
        static readonly double[] One = { 0.0 }, OneD = { 1.0 };
        static readonly double[] Q = { 0, .25, .5, .75 }, QD = { .25, .25, .25, .25 };
        static readonly double[] E8 = { 0, .125, .25, .375, .5, .625, .75, .875 }, E8D = { .125, .125, .125, .125, .125, .125, .125, .125 };

        static readonly int[][] Chords =                    // Am7, Fmaj7, C, G : une mesure chacun
        {
            new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 55, 60, 64, 67 }, new[] { 55, 59, 62, 67 },
        };
        static readonly int[] MelodyNotes = { 69, 72, 71, 69 };                       // a4@4 c5@2 b4@2 a4@8
        static readonly int[] BassRoots = { 45, 41, 48, 43 };                         // <a2 f2 c3 g2>
        static readonly int[] SubNotes = { 33, 29, 36, 31 };                          // <a1 f1 c2 g1>
        static readonly int[] ChoirP0 = { 57, 64 };                                   // a3 ~ e4 ~
        static readonly int[] ChoirP1 = { 57, 64, 67 };                               // a3 e4 g4 ~
        static readonly int[] ChoirP2 = { 57, 64, 60, 67 };                           // <a3 e4 c4 g4>
        static readonly int[] ArpP0 = { 69, 72, 76, 79 };                             // a4 c5 e5 g5
        static readonly int[] ArpP1 = { 69, 72, 76, 79, 76, 72 };                     // a4 c5 e5 g5 e5 c5
        static readonly int[] LeadNotes = { 69, 76, 72, 71, 69, 67, 76, 72 };         // <a4 e5 c5 b4 a4 g4 e5 c5>
        static readonly double[] ArpSix = { 0, 1 / 6.0, 2 / 6.0, .5, 4 / 6.0, 5 / 6.0 };
        static readonly double[] ArpSixD = { 1 / 6.0, 1 / 6.0, 1 / 6.0, 1 / 6.0, 1 / 6.0, 1 / 6.0 };
        // Voyelles : deux formants (Hz). a, o, e.
        static readonly double[] F1 = { 800, 450, 400 }, F2 = { 1200, 830, 2000 };
        static readonly int[] VowelSeq1 = { 0, 1, 2 }, VowelSeq2 = { 0, 2, 1 };

        static readonly Layer[] Layers = BuildLayers();

        static Layer[] BuildLayers()
        {
            var ls = new List<Layer>();
            // 1. épiano (mélodie) — gains / coupure / reverb / délai par section (maquette)
            double[] mGain = { .25, .3, .3, .3, .22, .2 }, mLpf = { 650, 1400, 1200, 9000, 9000, 900 };
            double[] mRoom = { .95, .8, 1, .8, .65, .9 }, mDelay = { .7, .5, .8, 0, 0, 0 };
            // 2. nappe supersaw
            double[] pGain = { .12, .16, .13, .2, .24, .13 }, pRoom = { 1, .9, 1, .8, .65, 1 };
            double[] pLo = { 450, 500, 900, 500, 1800, 1200 }, pHi = { 450, 1800, 900, 5000, 8000, 1200 }, pPer = { 16, 16, 16, 4, 8, 16 };
            for (int s = 0; s < 6; s++)
            {
                int a = SectionStart[s], z = (s + 1 < 6 ? SectionStart[s + 1] : Bars) - 1;
                ls.Add(new Layer { Kind = Kind.Melody, From = a, To = z, Gain = mGain[s], T = Ts(0, .25, .375, .5), D = Ts(.25, .125, .125, .5),
                    LfoLo = mLpf[s], LfoHi = mLpf[s], Delay = mDelay[s], Room = mRoom[s], Rel = .3 });
                ls.Add(new Layer { Kind = Kind.Pad, From = a, To = z, Gain = pGain[s], T = One, D = OneD,
                    LfoLo = pLo[s], LfoHi = pHi[s], LfoPeriod = pPer[s], Room = pRoom[s], Delay = 0, Att = .08, Rel = .5 });
            }
            // 3. chœur robotique : build (a), break 1 (<a o e>), break 2 (a e g), drop (note par mesure) ; muet intro et sortie
            ls.Add(new Layer { Kind = Kind.Choir, From = 32, To = 63, Gain = .09, Pat = 0, T = Ts(0, .5), D = Ts(.25, .25), Vowel = 0, Delay = .6, Room = 1, Att = .05, Rel = .4 });
            ls.Add(new Layer { Kind = Kind.Choir, From = 64, To = 79, Gain = .17, Pat = 0, T = Ts(0, .5), D = Ts(.25, .25), Vowel = 1, Delay = .8, Room = 1, Att = .05, Rel = .4 });
            ls.Add(new Layer { Kind = Kind.Choir, From = 80, To = 95, Gain = .2, Pat = 1, T = Ts(0, .25, .5), D = Ts(.25, .25, .25), Vowel = 2, Room = .9, Att = .05, Rel = .4 });
            ls.Add(new Layer { Kind = Kind.Choir, From = 96, To = 127, Gain = .12, Pat = 2, T = One, D = OneD, Vowel = 2, Room = .8, Att = .1, Rel = .4 });
            // 4. basse french touch (scie + lpf) : motif syncopé (build, drop) ou une note par mesure (break 2, sortie)
            var syn = Ts(0, .375, .5, .75); var synD = Ts(.25, .125, .25, .125);
            ls.Add(new Layer { Kind = Kind.Bass, From = 32, To = 63, Gain = .3, Pat = 0, T = syn, D = synD, LfoLo = 350, LfoHi = 350, Att = .006, Rel = .05 });
            ls.Add(new Layer { Kind = Kind.Bass, From = 80, To = 95, Gain = .25, Pat = 1, T = One, D = OneD, LfoLo = 500, LfoHi = 500, Att = .006, Rel = .05 });
            ls.Add(new Layer { Kind = Kind.Bass, From = 96, To = 127, Gain = .4, Pat = 0, T = syn, D = synD, LfoLo = 1400, LfoHi = 1400, Dist = .2, Att = .006, Rel = .05 });
            ls.Add(new Layer { Kind = Kind.Bass, From = 128, To = 159, Gain = .25, Pat = 1, T = One, D = OneD, LfoLo = 450, LfoHi = 450, Att = .006, Rel = .05 });
            // 5-8. sub, kick, charleys, clap : build, break 2, drop, sortie (muets en intro et en break 1)
            int[][] act = { new[] { 32, 63 }, new[] { 80, 95 }, new[] { 96, 127 }, new[] { 128, 159 } };
            double[] sub = { .5, .55, .7, .45 }, kick = { .8, .85, 1, .7 }, hat = { .12, .2, .23, .12 }, clap = { .16, .25, .3, .16 };
            for (int i = 0; i < 4; i++)
            {
                int a = act[i][0], z = act[i][1];
                bool eight = i == 1 || i == 2;
                ls.Add(new Layer { Kind = Kind.Sub, From = a, To = z, Gain = sub[i], T = One, D = OneD, Att = .006, Rel = .05 });
                ls.Add(new Layer { Kind = Kind.Kick, From = a, To = z, Gain = kick[i], T = Q, D = QD });
                ls.Add(new Layer { Kind = Kind.Hat, From = a, To = z, Gain = hat[i], T = eight ? E8 : Q, D = eight ? E8D : QD });
                ls.Add(new Layer { Kind = Kind.Clap, From = a, To = z, Gain = clap[i], T = Ts(.25, .75), D = Ts(.25, .25), Room = .3 });
            }
            // 9. arpège triangle : build, break 2, drop
            ls.Add(new Layer { Kind = Kind.Arp, From = 32, To = 63, Gain = .12, Pat = 0, T = Q, D = QD, LfoLo = 1200, LfoHi = 1200, Delay = .4, Room = .7, Rel = .08 });
            ls.Add(new Layer { Kind = Kind.Arp, From = 80, To = 95, Gain = .17, Pat = 0, T = Q, D = QD, LfoLo = 1000, LfoHi = 6000, LfoPeriod = 4, Delay = .5, Room = .2, Rel = .08 });
            ls.Add(new Layer { Kind = Kind.Arp, From = 96, To = 127, Gain = .2, Pat = 1, T = ArpSix, D = ArpSixD, LfoLo = 6000, LfoHi = 6000, Delay = .4, Room = .7, Rel = .08 });
            // 10. lead du drop (supersaw saturé), puis lead assagi en sortie
            ls.Add(new Layer { Kind = Kind.Lead, From = 96, To = 127, Gain = .3, T = One, D = OneD, LfoLo = 1800, LfoHi = 8000, LfoPeriod = 8, Delay = .3, Feedback = .3, Room = .7, Dist = .15, Att = .01, Rel = .15 });
            ls.Add(new Layer { Kind = Kind.Lead, From = 128, To = 159, Gain = .22, T = One, D = OneD, LfoLo = 2500, LfoHi = 2500, Delay = .3, Feedback = .3, Room = .8, Att = .01, Rel = .15 });
            return ls.ToArray();
        }

        /// <summary>Nombre de couches actives à la mesure donnée (utile aux tests d'énergie par section).</summary>
        public static int ActiveLayers(int bar)
        {
            int n = 0;
            foreach (var l in Layers) if (bar >= l.From && bar <= l.To) n++;
            return n;
        }

        // ————————————————————————————————————— moteur —————————————————————————————————————

        public sealed class Renderer
        {
            const int Warm = 6144;                  // amorçage des filtres avant la fenêtre demandée
            const int ScratchLen = 150000;          // plus longue voix : une mesure + release 0,5 s ≈ 117 000
            const int Block = 32;                   // pas de mise à jour de la coupure des filtres balayés
            readonly float[] _scratch = new float[ScratchLen + Warm + 16];
            readonly int[] _tapOff = new int[12];
            readonly float[] _tapL = new float[12], _tapR = new float[12];
            int _taps;
            double _tapFloor;
            static readonly int[] RoomOff = { 1800, 2900, 4300, 6300, 8700, 11600 };
            static readonly double[] RoomGain = { .30, .26, .22, .18, .14, .10 };
            readonly double[] _inc = new double[24], _ph = new double[24];
            readonly double[] _amp = new double[48], _c = new double[48], _s = new double[48], _rc = new double[48], _rs = new double[48];

            /// <summary>Rend `nBars` mesures à partir de `startBar` en stéréo entrelacée (L R L R…) dans `dest`, renvoie le nombre d'images.</summary>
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
                    for (int li = 0; li < Layers.Length; li++)
                    {
                        var p = Layers[li];
                        if (wb < p.From || wb > p.To) continue;
                        Emit(p, b, wb, origin, frames, dest, barLen);
                    }
                }
                for (int i = 0; i < frames * 2; i++)
                    dest[i] = (float)(Peak * Math.Tanh(dest[i] * MasterGain / Peak));
                return frames;
            }

            public int RenderBlock(int block, float[] dest) => RenderBars(BlockStartBar(block), BlockBars, dest);

            void Emit(Layer p, int b, int wb, int origin, int frames, float[] dest, double barLen)
            {
                for (int i = 0; i < p.T.Length; i++)
                {
                    int start = (int)Math.Round((b + p.T[i]) * barLen) - origin;
                    int absStart = (int)Math.Round((wb + p.T[i]) * barLen);
                    int gate = Math.Max(1, (int)Math.Round((b + p.T[i] + p.D[i]) * barLen) - (int)Math.Round((b + p.T[i]) * barLen));
                    int len = VoiceLength(p, gate);
                    SetTaps(p, 0.5, p.Gain * KindScale(p.Kind));
                    int tailMax = 0;
                    for (int q = 0; q < _taps; q++) tailMax = Math.Max(tailMax, _tapOff[q]);
                    if (!Range(start, len, frames, out int lo, out int hi, tailMax)) continue;
                    Fill(p, wb, i, gate, len, lo, hi, absStart);
                    Mix(dest, frames, start, lo, hi);
                }
            }

            static int VoiceLength(Layer p, int gate)
            {
                switch (p.Kind)
                {
                    case Kind.Kick: return Rate * 45 / 100;
                    case Kind.Clap: return Rate * 25 / 100;
                    case Kind.Hat: return Rate * 12 / 100;
                    default: return Math.Min(ScratchLen, gate + (int)(p.Rel * Rate));
                }
            }

            static bool Range(int start, int len, int frames, out int lo, out int hi, int tailMax)
            {
                lo = Math.Max(0, -(start + tailMax));
                hi = Math.Min(len, frames - start);
                return hi > lo;
            }

            // Prises : écho principal, 3 répétitions de délai (gain feedback^n) et une grappe « room » de 6 échos.
            void SetTaps(Layer p, double pan, double amp)
            {
                _taps = 0;
                _tapFloor = amp * 0.02;
                AddTap(0, pan, amp);
                if (p.Delay > 0)
                {
                    int d = (int)Math.Round(p.DelayTime * Rate);
                    double g = 1.0;
                    for (int i = 0; i < 3; i++)
                    {
                        AddTap(d * (i + 1), Clamp01(pan + ((i & 1) == 0 ? 0.25 : -0.25)), amp * p.Delay * g);
                        g *= p.Feedback;
                    }
                }
                if (p.Room > 0)
                    for (int i = 0; i < RoomOff.Length; i++)
                        AddTap(RoomOff[i], Clamp01(0.5 + ((i & 1) == 0 ? 0.3 : -0.3)), amp * p.Room * RoomGain[i] * 0.5);
            }

            void AddTap(int off, double pan, double amp)
            {
                if (off > 0 && amp < _tapFloor) return;      // écho inaudible (< −34 dB du son direct) : on ne le mixe pas
                double a = pan * Math.PI * 0.5;
                _tapOff[_taps] = off;
                _tapL[_taps] = (float)(amp * Math.Cos(a) * 1.4142135);
                _tapR[_taps] = (float)(amp * Math.Sin(a) * 1.4142135);
                _taps++;
            }

            static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

            void Mix(float[] dest, int frames, int start, int lo, int hi)
            {
                for (int t = 0; t < _taps; t++)
                {
                    int off = _tapOff[t];
                    float gl = _tapL[t], gr = _tapR[t];
                    int k0 = Math.Max(lo, -(start + off));
                    int k1 = Math.Min(hi, frames - start - off);
                    int idx = (start + off + k0) * 2;
                    for (int k = k0; k < k1; k++)
                    {
                        float v = _scratch[k - lo];
                        dest[idx] += v * gl;
                        dest[idx + 1] += v * gr;
                        idx += 2;
                    }
                }
            }

            // ——— voix ———

            void Fill(Layer p, int wb, int step, int gate, int len, int lo, int hi, int absStart)
            {
                uint seed = (uint)absStart * 2654435761u + (uint)p.Kind * 40503u;
                switch (p.Kind)
                {
                    case Kind.Melody: FillFiltered(p, MelodyNotes[step], null, gate, lo, hi, absStart); break;
                    case Kind.Pad: FillFiltered(p, 0, Chords[wb % 4], gate, lo, hi, absStart); break;
                    case Kind.Arp: FillFiltered(p, (p.Pat == 0 ? ArpP0 : ArpP1)[step], null, gate, lo, hi, absStart); break;
                    case Kind.Lead: FillFiltered(p, LeadNotes[wb % LeadNotes.Length], null, gate, lo, hi, absStart); break;
                    case Kind.Bass:
                    {
                        int root = BassRoots[wb % 4];
                        int midi = p.Pat == 1 ? root : (step == 1 ? 52 : step == 3 ? 40 : root);   // [~ e3] et [e2 ~] : notes de passage
                        FillFiltered(p, midi, null, gate, lo, hi, absStart);
                        break;
                    }
                    case Kind.Choir:
                    {
                        int[] notes = p.Pat == 0 ? ChoirP0 : p.Pat == 1 ? ChoirP1 : ChoirP2;
                        int midi = p.Pat == 2 ? notes[wb % 4] : notes[step];
                        int vowel = p.Vowel == 0 ? 0 : (p.Vowel == 1 ? VowelSeq1 : VowelSeq2)[wb % 3];
                        FillChoir(p, midi, vowel, gate, lo, hi);
                        break;
                    }
                    case Kind.Sub:
                    {
                        double w = 2.0 * Math.PI * Hz(SubNotes[wb % 4]) / Rate;
                        double attS = Math.Max(1.0, p.Att * Rate), relS = Math.Max(1.0, p.Rel * Rate);
                        double rc = Math.Cos(w), rs = Math.Sin(w), c = Math.Cos(w * lo), sn = Math.Sin(w * lo);
                        for (int k = lo; k < hi; k++)
                        {
                            _scratch[k - lo] = (float)(Env(k, gate, attS, relS) * sn);
                            double nc = c * rc - sn * rs; sn = sn * rc + c * rs; c = nc;
                        }
                        break;
                    }
                    case Kind.Kick:
                    {
                        // hauteur 120 -> 40 Hz (constante 30 ms), integree analytiquement : 40 t + 80 tau (1 - e^(-t/tau)) ;
                        // les exponentielles avancent par multiplication (e^(-1/(Rate tau)) a chaque echantillon).
                        double t0 = lo / (double)Rate;
                        double ePitch = Math.Exp(-t0 / 0.03), eBody = Math.Exp(-t0 / 0.13), eClick = Math.Exp(-t0 / 0.002);
                        double dPitch = Math.Exp(-1.0 / (Rate * 0.03)), dBody = Math.Exp(-1.0 / (Rate * 0.13)), dClick = Math.Exp(-1.0 / (Rate * 0.002));
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            double ph = 2.0 * Math.PI * (40.0 * t + 80.0 * 0.03 * (1.0 - ePitch));
                            double v = eBody * Math.Sin(ph) + (eClick > 1e-4 ? 0.25 * eClick * Noise(seed, k) : 0.0);
                            _scratch[k - lo] = (float)(Math.Min(1.0, k / (Rate * 0.001)) * v);
                            ePitch *= dPitch; eBody *= dBody; eClick *= dClick;
                        }
                        break;
                    }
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
                    {
                        double e = Math.Exp(-(lo / (double)Rate) / 0.028), d = Math.Exp(-1.0 / (Rate * 0.028));
                        for (int k = lo; k < hi; k++)
                        {
                            _scratch[k - lo] = (float)(0.8 * e * (Noise(seed, k) - Noise(seed, k - 1)) * Math.Min(1.0, k / (Rate * 0.0005)));
                            e *= d;
                        }
                        break;
                    }
                }
            }

            static double Env(int k, int gate, double attS, double relS)
            {
                double env = Math.Min(1.0, k / attS);
                if (k > gate) env *= Math.Max(0.0, 1.0 - (k - gate) / relS);
                return env;
            }

            // Chœur robotique : synthèse additive (harmoniques d'une scie pondérées par deux formants gaussiens de la voyelle, plus un
            // souffle de fondamentale), oscillateurs par rotation (peu coûteux), enveloppe lente. Sans état hors fenêtre : phases analytiques.
            void FillChoir(Layer p, int midi, int vowel, int gate, int lo, int hi)
            {
                double f = Hz(midi), w = 2.0 * Math.PI * f / Rate;
                int parts = 0;
                double sq = 0;
                for (int h = 1; h <= 40 && h * f < 5500.0; h++)
                {
                    double fh = h * f;
                    double g1 = Math.Exp(-Math.Pow((fh - F1[vowel]) / 130.0, 2));
                    double g2 = 0.6 * Math.Exp(-Math.Pow((fh - F2[vowel]) / 220.0, 2));
                    double a = (g1 + g2 + 0.04) / h;
                    _amp[parts] = a;
                    double th = w * h * lo;
                    _c[parts] = Math.Cos(th); _s[parts] = Math.Sin(th);
                    _rc[parts] = Math.Cos(w * h); _rs[parts] = Math.Sin(w * h);
                    sq += a * a;
                    parts++;
                }
                // Élagage : les harmoniques sous 6 % de la plus forte sont inaudibles (coût divisé par ≈ 2,5).
                double maxA = 0; for (int q = 0; q < parts; q++) maxA = Math.Max(maxA, _amp[q]);
                int kept = 0; sq = 0;
                for (int q = 0; q < parts; q++)
                    if (_amp[q] >= 0.06 * maxA)
                    {
                        _amp[kept] = _amp[q]; _c[kept] = _c[q]; _s[kept] = _s[q]; _rc[kept] = _rc[q]; _rs[kept] = _rs[q];
                        sq += _amp[q] * _amp[q]; kept++;
                    }
                parts = kept;
                double norm = 0.9 / Math.Sqrt(sq + 1e-9);
                double attS = Math.Max(1.0, p.Att * Rate), relS = Math.Max(1.0, p.Rel * Rate);
                for (int k = lo; k < hi; k++)
                {
                    double v = 0;
                    for (int q = 0; q < parts; q++)
                    {
                        v += _amp[q] * _s[q];
                        double c = _c[q], s = _s[q];
                        _c[q] = c * _rc[q] - s * _rs[q];
                        _s[q] = s * _rc[q] + c * _rs[q];
                    }
                    _scratch[k - lo] = (float)(Env(k, gate, attS, relS) * v * norm);
                }
            }

            // Voix à filtre (passe-bas 2 pôles dont la coupure suit « sine.slow » en temps absolu : périodique, donc identique d'un bloc à
            // l'autre et d'un tour de boucle à l'autre). Le filtre est amorcé Warm échantillons avant la fenêtre.
            // Pad / Lead : supersaw (5 scies désaccordées par note) ; Bass : une scie ; Arp : triangle ; Melody : épiano additif.
            void FillFiltered(Layer p, int midi, int[] chord, int gate, int lo, int hi, int absStart)
            {
                Kind kind = p.Kind;
                int w = Math.Max(0, lo - Warm);
                int n = 0;
                bool saw = kind == Kind.Pad || kind == Kind.Lead || kind == Kind.Bass;
                if (saw)
                {
                    int nn = kind == Kind.Pad ? chord.Length : 1;
                    int det = kind == Kind.Bass ? 1 : (kind == Kind.Pad ? 3 : 5);   // nappe : 3 scies par note (12 voix), lead : 5
                    for (int c = 0; c < nn; c++)
                        for (int v = 0; v < det; v++)
                        {
                            double f = Hz(kind == Kind.Pad ? chord[c] : midi) * (det == 1 ? 1.0 : Math.Pow(2.0, (v - det / 2) * 9.0 / 1200.0));
                            int i = n++;
                            _inc[i] = f / Rate;
                            _ph[i] = ((_inc[i] * w) + 0.173 * i) % 1.0;
                            if (_ph[i] < 0) _ph[i] += 1.0;
                        }
                }
                double fe = Hz(midi);
                double wE = 2.0 * Math.PI * fe / Rate;
                double triPh = ((fe / Rate) * w) % 1.0, triInc = fe / Rate;
                double norm = saw ? 1.0 / n * (kind == Kind.Pad ? 1.6 : kind == Kind.Lead ? 1.4 : 1.0) : 1.0;
                double attS = Math.Max(1.0, p.Att * Rate), relS = Math.Max(1.0, p.Rel * Rate);
                double barLen = BarSamplesExact;
                bool sweep = p.LfoLo != p.LfoHi;
                double a = 1.0 - Math.Exp(-2.0 * Math.PI * p.LfoLo / Rate);
                double drive = 1.0 + 8.0 * p.Dist;
                double y1 = 0, y2 = 0;
                double tw = w / (double)Rate;
                double eA = Math.Exp(-tw / 0.9), eB = Math.Exp(-tw / 0.35), eC = Math.Exp(-tw / 0.05);
                double dA = Math.Exp(-1.0 / (Rate * 0.9)), dB = Math.Exp(-1.0 / (Rate * 0.35)), dC = Math.Exp(-1.0 / (Rate * 0.05));
                double w3 = 5.04 * wE;
                double c1 = Math.Cos(wE * w), s1 = Math.Sin(wE * w), r1c = Math.Cos(wE), r1s = Math.Sin(wE);
                double c2 = Math.Cos(2 * wE * w), s2 = Math.Sin(2 * wE * w), r2c = Math.Cos(2 * wE), r2s = Math.Sin(2 * wE);
                double c3 = Math.Cos(w3 * w), s3 = Math.Sin(w3 * w), r3c = Math.Cos(w3), r3s = Math.Sin(w3);
                for (int k = w; k < hi; k++)
                {
                    if (sweep && ((k - w) % Block) == 0)
                    {
                        double fc = SweepAt((absStart + k) / barLen, p.LfoPeriod, p.LfoLo, p.LfoHi);
                        a = 1.0 - Math.Exp(-2.0 * Math.PI * fc / Rate);
                    }
                    double s;
                    switch (kind)
                    {
                        case Kind.Arp:
                            s = 4.0 * Math.Abs(triPh - 0.5) - 1.0;
                            triPh += triInc; if (triPh >= 1.0) triPh -= 1.0;
                            break;
                        case Kind.Melody:
                        {
                            // Piano electrique : fondamental + octave et partiel "tine" qui s'eteignent plus vite (oscillateurs par rotation).
                            s = 0.9 * eA * s1 + 0.30 * eB * s2 + 0.10 * eC * s3;
                            eA *= dA; eB *= dB; eC *= dC;
                            double nc1 = c1 * r1c - s1 * r1s; s1 = s1 * r1c + c1 * r1s; c1 = nc1;
                            double nc2 = c2 * r2c - s2 * r2s; s2 = s2 * r2c + c2 * r2s; c2 = nc2;
                            double nc3 = c3 * r3c - s3 * r3s; s3 = s3 * r3c + c3 * r3s; c3 = nc3;
                            break;
                        }
                        default:   // Pad, Lead, Bass : scies
                            s = 0;
                            for (int i = 0; i < n; i++)
                            {
                                double x = _ph[i];
                                s += 2.0 * x - 1.0;
                                x += _inc[i]; if (x >= 1.0) x -= 1.0;
                                _ph[i] = x;
                            }
                            s *= norm;
                            break;
                    }
                    y1 += a * (s - y1);
                    y2 += a * (y1 - y2);
                    if (k < lo) continue;
                    double o = y2;
                    if (p.Dist > 0) o = Math.Tanh(o * drive) / Math.Sqrt(drive);   // « distort(x) » : saturation douce
                    _scratch[k - lo] = (float)(o * Env(k, gate, attS, relS));
                }
            }
        }

        static double KindScale(Kind k)
        {
            switch (k)
            {
                case Kind.Kick: return 1.3;
                case Kind.Clap: return 1.1;
                case Kind.Hat: return 0.8;
                case Kind.Sub: return 0.6;
                case Kind.Bass: return 0.9;
                default: return 1.0;
            }
        }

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
