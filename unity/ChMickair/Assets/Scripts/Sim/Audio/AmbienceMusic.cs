using System;

// Musiques d'ambiance (v27) : quatre pistes synthétisées hors ligne, sans aucun fichier audio, composées d'après
// des maquettes Strudel validées avec le client (strudel.cc). Deux mondes tonaux :
//   - « Ciel Bémol » (Si bémol mineur) : calme, mélancolique — menu et vol tranquille. Version « Montée » : même
//     thème, nappe plus basse, pulsation très douce (grosse caisse sourde sur le temps 1) et arpège clairsemé.
//   - « Vallée » (La mineur, les accords du thème du titre Am–F–C–G) : accompagnement du vol. Version « Montée » :
//     même thème + pulsation douce et arpège, pour le cross et la vitesse.
// Règles de composition (validées) : au plus trois à quatre éléments simultanés, discrétion constante en vol
// (aucune variation réactive au gameplay), filtres lents uniquement, aucune saturation.
// Boucle de 16 mesures (64 temps), tous les événements écrits modulo la longueur de la boucle (Put) : la fin se
// raccorde au début sans clic. Fonction pure (aucun nœud Unity) : testée dans sim-tests (V27).
namespace ChMickair.Sim.Audio
{
    /// <summary>Les quatre ambiances validées. Les noms acceptés par TryParse découlent de ces identifiants.</summary>
    public enum AmbienceTrack
    {
        CielBemol,
        CielBemolMontee,
        Vallee,
        ValleeMontee,
    }

    public static class AmbienceMusic
    {
        public const int Rate = 48000;
        public const float Peak = 0.45f;
        public const int BeatsPerBar = 4;
        public const int Bars = 16;
        public const int TotalBeats = Bars * BeatsPerBar;    // 64 temps par boucle

        public static double Bpm(AmbienceTrack track)
        {
            switch (track)
            {
                case AmbienceTrack.CielBemol: return 69;     // demi-tempo de la référence Matrix (69 BPM)
                case AmbienceTrack.CielBemolMontee: return 94;
                case AmbienceTrack.Vallee: return 84;
                default: return 104;
            }
        }

        /// <summary>Nombre d'échantillons par temps (arrondi : le tempo réel reste à moins d'un centième de BPM).</summary>
        public static int BeatSamples(AmbienceTrack track) => (int)Math.Round(Rate * 60.0 / Bpm(track));

        public static int BarSamples(AmbienceTrack track) => BeatSamples(track) * BeatsPerBar;

        public static int LoopSamples(AmbienceTrack track) => BeatSamples(track) * TotalBeats;

        /// <summary>Reconnaît les noms de pistes (« ciel-bemol », « vallee-montee », …). Inconnu : faux, piste par défaut.</summary>
        public static bool TryParse(string name, out AmbienceTrack track)
        {
            var key = (name ?? string.Empty).ToLowerInvariant().Replace("-", string.Empty).Replace(" ", string.Empty).Replace("_", string.Empty)
                .Replace("é", "e").Replace("è", "e").Replace("ê", "e");   // vallée → vallee
            switch (key)
            {
                case "cielbemol": track = AmbienceTrack.CielBemol; return true;
                case "cielbemolmontee": track = AmbienceTrack.CielBemolMontee; return true;
                case "vallee": track = AmbienceTrack.Vallee; return true;
                case "valleemontee": track = AmbienceTrack.ValleeMontee; return true;
                default: track = AmbienceTrack.Vallee; return false;
            }
        }

        // Accords (notes MIDI) : un par mesure, grille de quatre mesures répétée quatre fois.
        // Ciel Bémol : B♭m9 – G♭maj7 – D♭maj7 – F♯m7 (Si bémol mineur).
        static readonly int[][] ChordsBemol =
        {
            new[] { 58, 61, 65, 68 }, new[] { 54, 58, 61, 65 }, new[] { 49, 53, 56, 60 }, new[] { 53, 56, 60, 63 },
        };
        // Vallée : Am7 – Fmaj7 – C – G (les accords du thème du titre, TitleMusic).
        static readonly int[][] ChordsVallee =
        {
            new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 65 }, new[] { 48, 52, 55, 60 }, new[] { 43, 47, 50, 55 },
        };

        // Basse : fondamentale de chaque accord, une octave plus grave.
        static readonly int[] BassBemol = { 34, 30, 37, 29 };
        static readonly int[] BassVallee = { 33, 29, 36, 31 };

        // Thème de Ciel Bémol : deux phrases de 16 temps (32 temps), jouées deux fois pour couvrir la boucle.
        // { midi, temps de départ, durée en temps } — Sib4–Réb5–Fa5 puis Lab4–Do5–Sib4, très espacé, chantant.
        static readonly int[][] ThemeBemol =
        {
            new[] { 70, 0, 6 }, new[] { 73, 6, 2 }, new[] { 77, 8, 8 },
            new[] { 68, 16, 6 }, new[] { 72, 22, 2 }, new[] { 70, 24, 8 },
        };
        // Thème de Vallée : quatre phrases de 16 temps (64 temps, la boucle entière), dans la gamme de La mineur.
        static readonly int[][] ThemeVallee =
        {
            new[] { 69, 0, 4 }, new[] { 72, 4, 2 }, new[] { 71, 6, 2 }, new[] { 69, 8, 8 },
            new[] { 64, 16, 2 }, new[] { 67, 18, 2 }, new[] { 69, 20, 4 }, new[] { 72, 24, 8 },
            new[] { 72, 32, 2 }, new[] { 71, 34, 2 }, new[] { 69, 36, 2 }, new[] { 67, 38, 2 }, new[] { 64, 40, 8 },
            new[] { 69, 48, 4 }, new[] { 72, 56, 2 }, new[] { 71, 58, 6 },
        };

        public static float[] Render(AmbienceTrack track, int seed = 20261119)
        {
            bool bemol = track == AmbienceTrack.CielBemol || track == AmbienceTrack.CielBemolMontee;
            bool montee = track == AmbienceTrack.CielBemolMontee || track == AmbienceTrack.ValleeMontee;
            bool vallee = track == AmbienceTrack.Vallee || track == AmbienceTrack.ValleeMontee;

            var chords = bemol ? ChordsBemol : ChordsVallee;
            var bass = bemol ? BassBemol : BassVallee;
            var theme = bemol ? ThemeBemol : ThemeVallee;
            int themeBeats = bemol ? TotalBeats / 2 : TotalBeats;   // thème Ciel Bémol joué deux fois

            int beat = BeatSamples(track);
            int bar = beat * BeatsPerBar;
            int loop = beat * TotalBeats;
            var buf = new double[loop];
            var rng = new Lcg((uint)seed);

            double padAmp = montee ? 0.028 : 0.040;                 // en montée, la nappe s'efface derrière la pulsation
            double themeAmp = montee ? 0.062 : 0.070;
            double bassAmp = 0.10;

            for (int b = 0; b < Bars; b++)
            {
                int barStart = b * bar;
                var chord = chords[b % chords.Length];

                AddPad(buf, barStart, chord, bar, padAmp);
                AddBassBar(buf, barStart, bass[b % bass.Length], beat, bassAmp);
                if (montee && b % 2 == 1) AddArp(buf, barStart, chord[3] + 12, beat, 0.030);
                if (vallee)
                {
                    double tick = montee ? 0.045 : 0.050;           // en montée, les pas s'effacent devant la pulsation
                    AddTick(buf, barStart + beat, tick, rng);       // « pas du pilote » : deux claquements discrets par mesure
                    AddTick(buf, barStart + 3 * beat, tick, rng);
                }
                if (montee) AddKick(buf, barStart, 0.20);           // pulsation douce : temps 1 seulement, jamais devant la mélodie
                if (bemol && b % 4 == 2) AddBreath(buf, barStart, beat * 3, 0.030, rng);   // souffle du vent, une fois par ligne d'accords
            }

            for (int rep = 0; rep < TotalBeats / themeBeats; rep++)
                foreach (var n in theme)
                    AddThemeNote(buf, (n[1] + rep * themeBeats) * beat, n[0], n[2] * beat, themeAmp);

            double max = 0;
            for (int i = 0; i < buf.Length; i++) max = Math.Max(max, Math.Abs(buf[i]));
            double g = max > 0 ? Peak / max : 1.0;
            var outp = new float[loop];
            for (int i = 0; i < outp.Length; i++) outp[i] = (float)(buf[i] * g);
            return outp;
        }

        /// <summary>Ajoute un son à `start` (modulo la longueur de la boucle : les queues débordantes se raccordent au début).</summary>
        static void Put(double[] buf, int start, int k, double value)
        {
            int idx = (start + k) % buf.Length;
            if (idx < 0) idx += buf.Length;
            buf[idx] += value;
        }

        static double Hz(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

        // Nappe : deux voix désaccordées par note (comme TitleMusic), filtre lent simulé par l'harmonique douce.
        static void AddPad(double[] buf, int start, int[] notes, int barLen, double amp)
        {
            int len = barLen + Rate / 2;                         // déborde sur la mesure suivante (fondu)
            int attack = Rate / 5, release = Rate;
            foreach (var n in notes)
            {
                double w = 2 * Math.PI * Hz(n) / Rate;
                for (int k = 0; k < len; k++)
                {
                    double env = k < attack ? k / (double)attack : 1.0;
                    if (k > barLen) env *= Math.Max(0, 1.0 - (k - barLen) / (double)release);
                    if (env <= 0) break;
                    double v = Math.Sin(w * k) + 0.22 * Math.Sin(2 * w * k) + 0.9 * Math.Sin(w * 1.0022 * k);
                    Put(buf, start, k, amp * env * v / 2.1);
                }
            }
        }

        // Basse : deux valeurs par mesure (temps 1 et 3), sine grave à l'enveloppe lente — pulsation sans batterie.
        static void AddBassBar(double[] buf, int start, int root, int beat, double amp)
        {
            for (int i = 0; i < 2; i++)
            {
                int s = start + i * 2 * beat;
                double w = 2 * Math.PI * Hz(root) / Rate;
                int len = 2 * beat + Rate / 10;
                double a = i == 0 ? amp : amp * 0.8;
                for (int k = 0; k < len; k++)
                {
                    double t = k / (double)Rate;
                    double env = Math.Min(1.0, t / 0.02) * Math.Exp(-t / 0.9);
                    Put(buf, s, k, a * env * (Math.Sin(w * k) + 0.12 * Math.Sin(2 * w * k)));
                }
            }
        }

        // Thème : piano électrique mélancolique (sine + harmoniques douces), attaque discrète, longue extinction.
        static void AddThemeNote(double[] buf, int start, int midi, int dur, double amp)
        {
            double w = 2 * Math.PI * Hz(midi) / Rate;
            int len = dur + Rate / 2;
            for (int k = 0; k < len; k++)
            {
                double t = k / (double)Rate;
                double env = Math.Min(1.0, t / 0.012);
                if (k > dur) env *= Math.Exp(-(k - dur) / (Rate * 0.30));
                double v = Math.Sin(w * k) + 0.20 * Math.Sin(2 * w * k) + 0.08 * Math.Sin(3 * w * k);
                Put(buf, start, k, amp * env * v);
            }
        }

        // Arpège clairsemé (versions Montée) : une note aiguë par deux mesures, avec un écho plus faible.
        static void AddArp(double[] buf, int start, int midi, int beat, double amp)
        {
            int s = start + (beat * 5) / 2;                      // sur le « et » du temps 3
            AddPluck(buf, s, midi, amp);
            AddPluck(buf, s + (beat * 3) / 8, midi + 7, amp * 0.5);
        }

        static void AddPluck(double[] buf, int start, int midi, double amp)
        {
            double w = 2 * Math.PI * Hz(midi) / Rate;
            int len = Rate / 2;
            for (int k = 0; k < len; k++)
            {
                double t = k / (double)Rate;
                double env = Math.Min(1.0, t / 0.008) * Math.Exp(-t / 0.18);
                Put(buf, start, k, amp * env * (Math.Sin(w * k) + 0.15 * Math.Sin(2 * w * k)));
            }
        }

        // Grosse caisse sourde des versions Montée (pitch qui retombe, enveloppe courte : jamais intrusive).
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

        // Claquement de rim (versions Vallée) : bruit feutré très court + tonique haute, comme un pas.
        static void AddTick(double[] buf, int start, double amp, Lcg rng)
        {
            int len = Rate / 20;
            double prev = 0;
            for (int k = 0; k < len; k++)
            {
                double t = k / (double)Rate;
                double n = rng.Next();
                double lp = 0.5 * (n + prev);
                prev = n;
                double ramp = Math.Min(1.0, k / (Rate * 0.002));
                double w = 2 * Math.PI * 1700.0 / Rate;
                Put(buf, start, k, ramp * amp * (0.7 * Math.Exp(-t / 0.015) * lp + 0.3 * Math.Exp(-t / 0.012) * Math.Sin(w * k)));
            }
        }

        // Souffle (versions Ciel Bémol) : longue respiration de bruit adouci, montée et descente très lentes.
        static void AddBreath(double[] buf, int start, int len, double amp, Lcg rng)
        {
            int rise = Rate * 6 / 5, fall = Rate * 3 / 2;
            double prev = 0;
            for (int k = 0; k < len; k++)
            {
                double n = rng.Next();
                double lp = 0.02 * (n + prev);                   // passe-bas très fermé : souffle lointain
                prev = n;
                double env;
                if (k < rise) env = k / (double)rise;
                else if (k > len - fall) env = Math.Max(0, (len - k) / (double)fall);
                else env = 1.0;
                Put(buf, start, k, amp * env * lp);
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
