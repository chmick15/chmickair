using System;
using System.Collections.Generic;

// « Volt » (chantier 6 a) : mélodic techno 124 BPM, La mineur, boucle de 16 mesures (≈ 31 s). Composition originale, transcrite de la
// maquette Strudel validée par le client (docs/fr/musique-ambiances.md, section « Volt ») : aucun fichier audio, aucune œuvre existante.
// Même architecture que DaleMusic : rendu PAR BLOCS (Renderer.RenderBars), chaque son porte sa queue (release, délais, « room »),
// un bloc rend aussi les sons commencés dans les LookbackBars mesures précédentes (bouclage 16 → 0), déterministe (bruit par
// hachage entier, phases analytiques, filtres amorcés avant la fenêtre), aucune allocation pendant le rendu, limiteur doux.
// Structure : intro (0-3 : mélodie épiano + nappe supersaw + arpège) → basse + sub (4-7) → beat (8-11 : kick 4 temps, charleys,
// clap, texture de bruit) → drop (12-15 : lead supersaw). Un cycle Strudel = une mesure ; les balayages « sine.slow(32) » de la
// maquette sont ramenés à 16 mesures (et « slow(16) », « slow(8) » conservés) pour que la boucle se raccorde sans saut de filtre.
namespace ChMickair.Sim.Audio
{
    public static class VoltMusic
    {
        public const int Rate = 48000;
        public const double Bpm = 124.0;
        public const int BeatsPerBar = 4;
        public const int Bars = 16;
        public const int BlockBars = 8;
        public const int Blocks = Bars / BlockBars;               // 2 blocs de 8 mesures (≈ 15,5 s, ≈ 6 Mo stéréo)
        public const float Peak = 0.45f;                           // plafond doux (limiteur), comme les autres pistes
        public const int LookbackBars = 4;                         // queue la plus longue : ≈ 3,5 s ≈ 1,8 mesure
        public const int MaxBlockFrames = 750000;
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

        enum Kind { Melody, Pad, Arp, Bass, Sub, Kick, Hat, OpenHat, Clap, Rim, Noise, Lead }

        sealed class Layer
        {
            public Kind Kind;
            public int From, To;                           // mesures actives (incluses)
            public double Gain;
            public double[] T, D;                          // pas de la mesure : début et durée (fractions de mesure)
            public double LfoLo, LfoHi, LfoPeriod;         // coupure du filtre balayé (Hz, période en mesures)
            public double Att = 0.004, Rel = 0.06;
            public double Delay, DelayTime = 0.25, Feedback = 0.5, Room;
        }

        static double[] Ts(params double[] v) => v;

        static readonly int[][] Chords =                    // Am7, Fmaj7, C, G : une mesure chacun
        {
            new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 55, 60, 64, 67 }, new[] { 55, 59, 62, 67 },
        };
        static readonly int[] MelodyNotes = { 69, 72, 71, 69 };                       // a4@4 c5@2 b4@2 a4@8
        static readonly int[] ArpNotes = { 69, 72, 76, 79, 76, 72 };                  // <a4 c5 e5 g5 e5 c5>
        static readonly int[] BassNotes = { 33, 33, 33, 33, 29, 29, 29, 29, 36, 36, 36, 36, 31, 31, 31, 31 };
        static readonly int[] SubNotes = { 21, 17, 24, 19 };                          // <a0 f0 c1 g0>
        static readonly int[] LeadNotes = { 69, 76, 72, 71, 69, 67, 76, 72 };         // <a4 e5 c5 b4 a4 g4 e5 c5>

        static readonly Layer[] Layers = BuildLayers();

        static Layer[] BuildLayers()
        {
            var one = Ts(0.0); var oneD = Ts(1.0);
            return new[]
            {
                new Layer { Kind = Kind.Melody, From = 0, To = 15, Gain = .28, T = Ts(0, .25, .375, .5), D = Ts(.25, .125, .125, .5),
                    LfoLo = 250, LfoHi = 1800, LfoPeriod = 16, Delay = .7, DelayTime = .75, Feedback = .55, Room = .95, Rel = .3 },
                new Layer { Kind = Kind.Pad, From = 0, To = 15, Gain = .16, T = one, D = oneD,
                    LfoLo = 250, LfoHi = 2200, LfoPeriod = 16, Delay = .4, Room = .95, Att = .08, Rel = .5 },
                new Layer { Kind = Kind.Arp, From = 0, To = 15, Gain = .16, T = one, D = oneD,
                    LfoLo = 500, LfoHi = 5000, LfoPeriod = 16, Delay = .5, DelayTime = .375, Feedback = .45, Room = .8, Rel = .08 },
                new Layer { Kind = Kind.Bass, From = 4, To = 15, Gain = .4, T = one, D = oneD, Att = .006, Rel = .05 },
                new Layer { Kind = Kind.Sub, From = 4, To = 15, Gain = .55, T = one, D = oneD, Att = .006, Rel = .05 },
                new Layer { Kind = Kind.Kick, From = 8, To = 15, Gain = .9, T = Ts(0, .25, .5, .75), D = Ts(.25, .25, .25, .25) },
                new Layer { Kind = Kind.Hat, From = 8, To = 15, Gain = .16, T = Ts(0, .125, .25, .375, .5, .625, .75, .875),
                    D = Ts(.125, .125, .125, .125, .125, .125, .125, .125) },
                new Layer { Kind = Kind.OpenHat, From = 8, To = 15, Gain = .18, T = Ts(.25, .75), D = Ts(.25, .25), Room = .4 },
                new Layer { Kind = Kind.Clap, From = 8, To = 15, Gain = .22, T = Ts(.25, .75), D = Ts(.25, .25), Room = .5 },
                new Layer { Kind = Kind.Rim, From = 10, To = 15, Gain = .2, T = Ts(.25, .375, .75, .875), D = Ts(.125, .125, .125, .125), Delay = .25 },
                new Layer { Kind = Kind.Noise, From = 8, To = 15, Gain = .06, T = one, D = oneD,
                    LfoLo = 300, LfoHi = 9000, LfoPeriod = 8, Room = .8, Att = .05, Rel = .05 },
                new Layer { Kind = Kind.Lead, From = 12, To = 15, Gain = .3, T = one, D = oneD,
                    LfoLo = 1200, LfoHi = 9000, LfoPeriod = 8, Delay = .3, Feedback = .3, Room = .8, Att = .01, Rel = .15 },
            };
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
            static readonly int[] RoomOff = { 1800, 2900, 4300, 6300, 8700, 11600 };
            static readonly double[] RoomGain = { .30, .26, .22, .18, .14, .10 };
            readonly double[] _partAmp = new double[24], _inc = new double[24], _ph = new double[24];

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
                    bool fadeIn = p.Kind == Kind.Noise && wb == p.From;
                    bool fadeOut = p.Kind == Kind.Noise && wb == p.To;
                    int len = VoiceLength(p, gate, fadeOut);
                    double pan = 0.5;
                    if (p.Kind == Kind.Rim) pan = 0.5 + 0.3 * ((i & 1) == 0 ? -1 : 1) * 0.5;
                    SetTaps(p, pan, p.Gain * KindScale(p.Kind));
                    int tailMax = 0;
                    for (int q = 0; q < _taps; q++) tailMax = Math.Max(tailMax, _tapOff[q]);
                    if (!Range(start, len, frames, out int lo, out int hi, tailMax)) continue;
                    Fill(p, wb, i, gate, len, lo, hi, absStart, fadeIn, fadeOut);
                    Mix(dest, frames, start, lo, hi);
                }
            }

            static int VoiceLength(Layer p, int gate, bool noiseFadeOut)
            {
                switch (p.Kind)
                {
                    case Kind.Kick: return Rate * 45 / 100;
                    case Kind.Clap: return Rate * 25 / 100;
                    case Kind.Hat: return Rate * 12 / 100;
                    case Kind.OpenHat: return Rate * 35 / 100;
                    case Kind.Rim: return Rate * 8 / 100;
                    case Kind.Noise: return noiseFadeOut ? gate + (int)(p.Rel * Rate) : gate;   // barres jointives : pas de recouvrement
                    default: return Math.Min(ScratchLen, gate + (int)(p.Rel * Rate));
                }
            }

            static bool Range(int start, int len, int frames, out int lo, out int hi, int tailMax)
            {
                lo = Math.Max(0, -(start + tailMax));
                hi = Math.Min(len, frames - start);
                return hi > lo;
            }

            // Prises : écho principal, 3 répétitions de délai (temps propre à la couche, gain feedback^n) et une grappe « room » de 6 échos.
            void SetTaps(Layer p, double pan, double amp)
            {
                _taps = 0;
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

            void Fill(Layer p, int wb, int step, int gate, int len, int lo, int hi, int absStart, bool fadeIn, bool fadeOut)
            {
                uint seed = (uint)absStart * 2654435761u + (uint)p.Kind * 40503u;
                switch (p.Kind)
                {
                    case Kind.Melody: FillFiltered(p, Kind.Melody, MelodyNotes[step], null, gate, lo, hi, absStart, seed, false, false); break;
                    case Kind.Pad: FillFiltered(p, Kind.Pad, 0, Chords[wb % 4], gate, lo, hi, absStart, seed, false, false); break;
                    case Kind.Arp: FillFiltered(p, Kind.Arp, ArpNotes[wb % ArpNotes.Length], null, gate, lo, hi, absStart, seed, false, false); break;
                    case Kind.Lead: FillFiltered(p, Kind.Lead, LeadNotes[wb % LeadNotes.Length], null, gate, lo, hi, absStart, seed, false, false); break;
                    case Kind.Noise: FillFiltered(p, Kind.Noise, 0, null, gate, lo, hi, absStart, seed, fadeIn, fadeOut); break;
                    case Kind.Bass: FillBass(p, BassNotes[wb], gate, lo, hi); break;
                    case Kind.Sub:
                    {
                        double w = 2.0 * Math.PI * Hz(SubNotes[wb % 4]) / Rate;
                        double attS = Math.Max(1.0, p.Att * Rate), relS = Math.Max(1.0, p.Rel * Rate);
                        for (int k = lo; k < hi; k++)
                            _scratch[k - lo] = (float)(Env(k, gate, attS, relS) * Math.Sin(w * k));
                        break;
                    }
                    case Kind.Kick:
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            // hauteur 120 → 40 Hz (constante 30 ms), intégrée analytiquement : 40 t + 80 τ (1 − e^(−t/τ))
                            double ph = 2.0 * Math.PI * (40.0 * t + 80.0 * 0.03 * (1.0 - Math.Exp(-t / 0.03)));
                            double v = Math.Exp(-t / 0.13) * Math.Sin(ph) + 0.25 * Math.Exp(-t / 0.002) * Noise(seed, k);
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
                    case Kind.OpenHat:
                        for (int k = lo; k < hi; k++)
                        {
                            double t = k / (double)Rate;
                            _scratch[k - lo] = (float)(0.8 * Math.Exp(-t / 0.09) * (Noise(seed, k) - Noise(seed, k - 1)) * Math.Min(1.0, k / (Rate * 0.0005)));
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

            static double Env(int k, int gate, double attS, double relS)
            {
                double env = Math.Min(1.0, k / attS);
                if (k > gate) env *= Math.Max(0.0, 1.0 - (k - gate) / relS);
                return env;
            }

            // Basse « sawtooth.lpf(180) » en synthèse additive : partiels 1/n affaiblis par un passe-bas du 2ᵉ ordre à 180 Hz (sans état).
            void FillBass(Layer p, int midi, int gate, int lo, int hi)
            {
                double f = Hz(midi);
                int parts = 0;
                for (int h = 1; h <= 20 && h * f < 1000.0; h++)
                {
                    double r = h * f / 180.0;
                    _partAmp[parts++] = (1.0 / h) / Math.Sqrt(1.0 + r * r * r * r) * (h % 2 == 0 ? -1.0 : 1.0) * 0.9;
                }
                double w1 = 2.0 * Math.PI * f / Rate;
                double attS = Math.Max(1.0, p.Att * Rate), relS = Math.Max(1.0, p.Rel * Rate);
                for (int k = lo; k < hi; k++)
                {
                    double v = 0;
                    for (int q = 0; q < parts; q++) v += _partAmp[q] * Math.Sin(w1 * (q + 1) * k);
                    _scratch[k - lo] = (float)(Env(k, gate, attS, relS) * v);
                }
            }

            // Voix à filtre balayé (passe-bas 2 pôles dont la coupure suit « sine.slow » en temps absolu : périodique, donc identique d'un
            // bloc à l'autre et d'un tour de boucle à l'autre). Le filtre est amorcé Warm échantillons avant la fenêtre.
            void FillFiltered(Layer p, Kind kind, int midi, int[] chord, int gate, int lo, int hi, int absStart, uint seed, bool fadeIn, bool fadeOut)
            {
                bool noise = kind == Kind.Noise;
                int w = noise ? lo - Warm : Math.Max(0, lo - Warm);
                int n = 0;
                bool saw = kind == Kind.Pad || kind == Kind.Lead;
                if (saw)
                {
                    int nn = kind == Kind.Pad ? chord.Length : 1;
                    for (int c = 0; c < nn; c++)
                        for (int v = 0; v < 5; v++)
                        {
                            double f = Hz(kind == Kind.Pad ? chord[c] : midi) * Math.Pow(2.0, (v - 2) * 9.0 / 1200.0);
                            int i = n++;
                            _inc[i] = f / Rate;
                            _ph[i] = ((_inc[i] * w) + 0.173 * i) % 1.0;
                            if (_ph[i] < 0) _ph[i] += 1.0;
                        }
                }
                double fe = Hz(midi);
                double wE = 2.0 * Math.PI * fe / Rate;
                double triPh = ((fe / Rate) * w) % 1.0, triInc = fe / Rate;
                double norm = saw ? 1.0 / n * (kind == Kind.Pad ? 1.6 : 1.4) : 1.0;
                double attS = Math.Max(1.0, p.Att * Rate), relS = Math.Max(1.0, p.Rel * Rate);
                double barLen = BarSamplesExact;
                double a = 0, y1 = 0, y2 = 0;
                for (int k = w; k < hi; k++)
                {
                    if (((k - w) % Block) == 0)
                    {
                        double fc = SweepAt((absStart + k) / barLen, p.LfoPeriod, p.LfoLo, p.LfoHi);
                        a = 1.0 - Math.Exp(-2.0 * Math.PI * fc / Rate);
                    }
                    double s;
                    switch (kind)
                    {
                        case Kind.Pad:
                        case Kind.Lead:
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
                        case Kind.Arp:
                            s = 4.0 * Math.Abs(triPh - 0.5) - 1.0;
                            triPh += triInc; if (triPh >= 1.0) triPh -= 1.0;
                            break;
                        case Kind.Melody:
                        {
                            // Piano électrique : fondamental + octave et partiel « tine » qui s'éteignent plus vite.
                            double t = Math.Max(0.0, k) / Rate;
                            s = 0.9 * Math.Exp(-t / 0.9) * Math.Sin(wE * k)
                              + 0.30 * Math.Exp(-t / 0.35) * Math.Sin(2.0 * wE * k)
                              + 0.10 * Math.Exp(-t / 0.05) * Math.Sin(5.04 * wE * k);
                            break;
                        }
                        default:   // Noise : bruit blanc légèrement passe-haut (différence première)
                            s = 0.7 * (Noise(seed, k + absStart) - Noise(seed, k + absStart - 1));
                            break;
                    }
                    y1 += a * (s - y1);
                    y2 += a * (y1 - y2);
                    if (k < lo) continue;
                    double env;
                    if (noise)
                    {
                        env = 1.0;
                        if (fadeIn) env = Math.Min(1.0, k / attS);
                        if (fadeOut && k > gate) env *= Math.Max(0.0, 1.0 - (k - gate) / relS);
                    }
                    else env = Env(k, gate, attS, relS);
                    _scratch[k - lo] = (float)(y2 * env);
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
                case Kind.OpenHat: return 0.8;
                case Kind.Rim: return 0.8;
                case Kind.Sub: return 0.35;    // fondamentales de 17 à 24 Hz (a0 f0 c1 g0) : presque inaudibles, elles ne doivent pas manger la marge
                case Kind.Bass: return 0.6;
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
