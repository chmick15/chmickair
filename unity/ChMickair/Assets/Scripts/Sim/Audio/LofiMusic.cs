using System;

// Musique d'accompagnement en vol (v25) : boucle lo-fi synthétisée hors ligne, sans aucun fichier audio.
// 90 BPM à 48 kHz (une noire = 32 000 échantillons), quatre sections de quatre mesures (16 mesures, environ 42,7 s).
// Chaque section a sa grille d'accords, sa basse, sa batterie légère et sa mélodie (graine fixe, donc toujours la même
// boucle). Tous les sons sont écrits modulo la longueur de la boucle : la fin se raccorde au début sans clic.
// Fonction pure (aucun nœud Unity) : testée dans sim-tests (boucle, pics, sauts d'échantillons, sections).
namespace ChMickair.Sim.Audio
{
    public static class LofiMusic
    {
        public const int Rate = 48000;
        public const int BeatSamples = 32000;            // 90 BPM exactement
        public const int BeatsPerBar = 4;
        public const int BarsPerSection = 4;
        public const int Sections = 4;
        public const int BarSamples = BeatSamples * BeatsPerBar;
        public const int LoopSamples = BarSamples * BarsPerSection * Sections;   // 2 048 000 (42,67 s)
        public const float Peak = 0.45f;

        // Accords (notes MIDI) par section : quatre mesures chacune, puis la section suivante.
        static readonly int[][] Chords =
        {
            new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 60, 64, 67, 71 }, new[] { 55, 59, 62, 65 },   // A : Am7 Fmaj7 Cmaj7 G
            new[] { 50, 53, 57, 60 }, new[] { 58, 62, 65, 69 }, new[] { 55, 59, 62, 66 }, new[] { 57, 62, 64, 67 },   // B : Dm7 Bbmaj7 Gmaj7 A7
            new[] { 52, 55, 59, 62 }, new[] { 60, 64, 67, 71 }, new[] { 57, 60, 64, 67 }, new[] { 59, 64, 66, 69 },   // C : Em7 Cmaj7 Am7 Bsus
            new[] { 53, 57, 60, 64 }, new[] { 52, 55, 59, 62 }, new[] { 50, 53, 57, 60 }, new[] { 48, 52, 55, 59 },   // D : Fmaj7 Em7 Dm7 Cmaj7
        };

        // Basse : note fondamentale de chaque accord (octave grave).
        static readonly int[] BassRoot = { 45, 41, 48, 43, 38, 46, 43, 45, 40, 48, 45, 47, 41, 40, 38, 36 };

        public static float[] Render(int seed = 20261117)
        {
            var buf = new double[LoopSamples];
            var rng = new Lcg((uint)seed);
            for (int bar = 0; bar < BarsPerSection * Sections; bar++)
            {
                int section = bar / BarsPerSection;
                int barStart = bar * BarSamples;
                var chord = Chords[bar];
                AddPad(buf, barStart, chord, 0.040);
                AddBass(buf, barStart, BassRoot[bar], section, 0.12);
                AddDrums(buf, barStart, section, rng);
                AddMelody(buf, barStart, chord, section, rng);
            }
            // Mise à l'échelle sur le pic voulu (le même pour toute la boucle) et contrôle des valeurs.
            double max = 0;
            for (int i = 0; i < buf.Length; i++) max = Math.Max(max, Math.Abs(buf[i]));
            double g = max > 0 ? Peak / max : 1.0;
            var outp = new float[LoopSamples];
            for (int i = 0; i < outp.Length; i++) outp[i] = (float)(buf[i] * g);
            return outp;
        }

        /// <summary>Ajoute un son à `start` (dans la boucle, modulo sa longueur).</summary>
        static void Put(double[] buf, int start, int k, double value)
        {
            int idx = (start + k) % LoopSamples;
            if (idx < 0) idx += LoopSamples;
            buf[idx] += value;
        }

        static double Hz(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

        static void AddPad(double[] buf, int barStart, int[] notes, double amp)
        {
            int len = BarSamples + Rate / 2;                  // la nappe déborde sur la mesure suivante (fondu)
            int attack = Rate / 20, release = Rate / 2;
            foreach (var n in notes)
            {
                double w = 2 * Math.PI * Hz(n) / Rate;
                for (int k = 0; k < len; k++)
                {
                    double env = k < attack ? k / (double)attack : 1.0;
                    if (k > BarSamples) env *= Math.Max(0, 1.0 - (k - BarSamples) / (double)release);
                    if (env <= 0) break;
                    double v = Math.Sin(w * k) + 0.25 * Math.Sin(2 * w * k);
                    Put(buf, barStart, k, amp * env * v);
                }
            }
        }

        static void AddBass(double[] buf, int barStart, int root, int section, double amp)
        {
            // Croche sur la fondamentale, puis octave sur le temps fort (section B) ou ostinato simple (autres sections).
            for (int beat = 0; beat < BeatsPerBar; beat++)
            {
                for (int half = 0; half < 2; half++)
                {
                    int note = root;
                    if (section == 1 && half == 1) note = root + 12;
                    if (section == 3 && beat == 3) note = root + 7;
                    int start = barStart + beat * BeatSamples + half * (BeatSamples / 2);
                    double w = 2 * Math.PI * Hz(note) / Rate;
                    int len = BeatSamples / 2 + Rate / 10;
                    double a = section == 3 ? amp * 0.7 : amp;
                    for (int k = 0; k < len; k++)
                    {
                        double env = Math.Exp(-k / (Rate * 0.22));
                        Put(buf, start, k, a * env * (Math.Sin(w * k) + 0.15 * Math.Sin(2 * w * k)));
                    }
                }
            }
        }

        static void AddDrums(double[] buf, int barStart, int section, Lcg rng)
        {
            // Section D (pause) : pas de caisse claire, charleston au quart seulement.
            for (int beat = 0; beat < BeatsPerBar; beat++)
            {
                int bs = barStart + beat * BeatSamples;
                if (beat == 0 || beat == 2) AddKick(buf, bs, 0.30);
                if (section == 1 && beat == 3) AddKick(buf, bs + BeatSamples / 2, 0.18);
                if (section != 3 && (beat == 1 || beat == 3)) AddSnare(buf, bs, 0.085, rng);
                for (int half = 0; half < 2; half++)
                {
                    if (section == 3 && half == 1) continue;
                    AddHat(buf, bs + half * (BeatSamples / 2), half == 0 ? 0.035 : 0.022, rng);
                }
            }
        }

        static void AddKick(double[] buf, int start, double amp)
        {
            int len = Rate / 4;
            double phase = 0;
            for (int k = 0; k < len; k++)
            {
                double t = k / (double)Rate;
                double f = 45 + 65 * Math.Exp(-t / 0.03);
                phase += 2 * Math.PI * f / Rate;
                Put(buf, start, k, amp * Math.Exp(-t / 0.09) * Math.Sin(phase));
            }
        }

        static void AddSnare(double[] buf, int start, double amp, Lcg rng)
        {
            int len = Rate / 5;
            double prev = 0;
            for (int k = 0; k < len; k++)
            {
                double t = k / (double)Rate;
                double n = rng.Next();
                double lp = 0.5 * (n + prev);                    // bruit adouci (passe-bas à deux points : son feutré)
                prev = n;
                double ramp = Math.Min(1.0, k / (Rate * 0.002));   // attaque de 2 ms : pas de saut à l'onset
                Put(buf, start, k, ramp * amp * Math.Exp(-t / 0.05) * lp);
            }
        }

        static void AddHat(double[] buf, int start, double amp, Lcg rng)
        {
            int len = Rate / 25;
            double prev = 0;
            for (int k = 0; k < len; k++)
            {
                double t = k / (double)Rate;
                double n = rng.Next();
                double ramp = Math.Min(1.0, k / (Rate * 0.002));   // attaque de 2 ms
                Put(buf, start, k, ramp * amp * Math.Exp(-t / 0.012) * 0.5 * (n + prev));   // feutré, comme la caisse claire
                prev = n;
            }
        }

        // Mélodie : notes de la gamme de l'accord (tierce, quinte, septième), rythme de croches syncopées.
        static readonly int[][] Rhythm =
        {
            new[] { 0, 3, 6, 10 }, new[] { 0, 4, 8, 12 }, new[] { 2, 5, 9, 12 }, new[] { 0, 6, 10, 14 },
        };

        static void AddMelody(double[] buf, int barStart, int[] chord, int section, Lcg rng)
        {
            if (section == 3) return;                            // pause : la mélodie se tait
            var onsets = Rhythm[section];
            foreach (int slot in onsets)
            {
                int note = chord[(int)((rng.Next() + 1.0) * 0.5 * chord.Length) % chord.Length] + 12;
                int start = barStart + slot * (BeatSamples / 4);
                double w = 2 * Math.PI * Hz(note) / Rate;
                int len = BeatSamples / 2 + Rate / 8;
                for (int k = 0; k < len; k++)
                {
                    double t = k / (double)Rate;
                    double env = Math.Min(1.0, t / 0.01) * Math.Exp(-t / 0.55);
                    double v = Math.Sin(w * k) + 0.2 * Math.Sin(2 * w * k);
                    Put(buf, start, k, 0.045 * env * v);
                }
            }
        }

        /// <summary>Générateur pseudo-aléatoire déterministe (LCG 32 bits), valeurs dans [-1, 1].</summary>
        sealed class Lcg
        {
            uint _s;
            public Lcg(uint seed) { _s = seed == 0 ? 1u : seed; }
            public double Next()
            {
                _s = _s * 1664525u + 1013904223u;
                return ((_s >> 8) / (double)(1u << 24)) * 2.0 - 1.0;
            }
        }
    }
}
