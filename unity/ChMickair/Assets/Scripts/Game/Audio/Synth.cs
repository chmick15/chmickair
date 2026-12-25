using System;

// Générateurs de sons du jeu : échantillons mono (−1..1) calculés par code, sans fichier audio.
// Fonctions pures (aucun objet Unity) : SoundBank les transforme en AudioClip, les tests les vérifient.
namespace ChMickair.Game.Audio
{
    /// <summary>Couche du sol sous les pieds : herbe, gravier (sentier), neige (au-dessus de la limite).</summary>
    public enum GroundCover { Grass, Gravel, Snow, Rock }

    public static class Synth
    {
        public const int Rate = 44100;

        const float Tau = 2f * MathF.PI;

        public static int Samples(float seconds) => Math.Max(1, (int)MathF.Round(seconds * Rate));

        /// <summary>Bruit blanc uniforme (−1..1), à graine fixe.</summary>
        public static float[] Noise(float seconds, int seed)
        {
            var rng = new Random(seed);
            var x = new float[Samples(seconds)];
            for (int i = 0; i < x.Length; i++) x[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            return x;
        }

        /// <summary>Passe-bas à un pôle (`passes` fois) de fréquence de coupure `hz`.</summary>
        public static void LowPass(float[] x, float hz, int passes = 1)
        {
            float a = 1f - MathF.Exp(-Tau * hz / Rate);
            for (int p = 0; p < passes; p++)
            {
                float y = 0f;
                for (int i = 0; i < x.Length; i++)
                {
                    y += a * (x[i] - y);
                    x[i] = y;
                }
            }
        }

        /// <summary>Passe-haut approché : signal − passe-bas(signal). Rend une nouvelle table.</summary>
        public static float[] HighPass(float[] x, float hz)
        {
            var low = (float[])x.Clone();
            LowPass(low, hz);
            var y = new float[x.Length];
            for (int i = 0; i < x.Length; i++) y[i] = x[i] - low[i];
            return y;
        }

        /// <summary>Met la crête (|x| max) à `peak`.</summary>
        public static void Normalize(float[] x, float peak)
        {
            float m = 0f;
            for (int i = 0; i < x.Length; i++) m = MathF.Max(m, MathF.Abs(x[i]));
            if (m <= 0f) return;
            float k = peak / m;
            for (int i = 0; i < x.Length; i++) x[i] *= k;
        }

        /// <summary>Boucle sans couture : les `fadeSeconds` finales fondues dans le début (longueur réduite d'autant).</summary>
        public static float[] Loop(float[] x, float fadeSeconds)
        {
            int f = Math.Min(Samples(fadeSeconds), x.Length / 2);
            int len = x.Length - f;
            var y = new float[len];
            Array.Copy(x, y, len);
            for (int i = 0; i < f; i++)
            {
                float w = i / (float)f;
                y[i] = x[i] * w + x[len + i] * (1f - w);
            }
            return y;
        }

        /// <summary>Souffle de vent : bruit passe-bas (deux pôles), crête 0,6.</summary>
        public static float[] WindBed(float seconds, int seed)
        {
            var x = Noise(seconds, seed);
            LowPass(x, 900f, 2);
            Normalize(x, 0.6f);
            return x;
        }

        /// <summary>Claquement de tissu pendant le gonflage : bruit grave modulé à 4 Hz (2 s = 8 cycles exacts).</summary>
        public static float[] Flapping(float seconds, int seed)
        {
            var x = Noise(seconds, seed);
            LowPass(x, 700f, 2);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate;
                x[i] *= 0.5f + 0.5f * MathF.Sin(Tau * 4f * t);
            }
            Normalize(x, 0.5f);
            return x;
        }

        /// <summary>Pas sur le sol (0,22 s) : herbe sourde, gravier crissant (clics), neige feutrée.</summary>
        public static float[] Footstep(GroundCover cover, int seed)
        {
            const float dur = 0.22f;
            var rng = new Random(seed);
            var x = Noise(dur, seed);
            switch (cover)
            {
                case GroundCover.Grass:
                    LowPass(x, 1000f, 2);
                    Envelope(x, 0.004f, 0.05f);
                    Normalize(x, 0.5f);
                    break;
                case GroundCover.Gravel:
                    x = HighPass(x, 1500f);
                    Envelope(x, 0.001f, 0.025f);
                    int clicks = Samples(0.004f);
                    for (int k = 0; k < 6; k++)
                    {
                        int at = rng.Next(0, Samples(0.12f));
                        float amp = 0.5f + 0.5f * (float)rng.NextDouble();
                        for (int j = 0; j < clicks && at + j < x.Length; j++)
                            x[at + j] += amp * MathF.Exp(-j / (float)clicks * 3f) * (j % 2 == 0 ? 1f : -1f);
                    }
                    Normalize(x, 0.6f);
                    break;
                case GroundCover.Rock:
                    // Pierre : claquement sec et aigu, avec un petit tac qui sonne et s'éteint vite.
                    x = HighPass(x, 1200f);
                    Envelope(x, 0.001f, 0.02f);
                    for (int i = 0; i < x.Length; i++)
                    {
                        float t = i / (float)Rate;
                        x[i] += 0.6f * MathF.Exp(-t / 0.008f) * MathF.Sin(Tau * 1100f * t);
                    }
                    Normalize(x, 0.6f);
                    break;
                default:
                    LowPass(x, 450f, 2);
                    Envelope(x, 0.02f, 0.09f);
                    Normalize(x, 0.45f);
                    break;
            }
            return x;
        }

        /// <summary>Souffle de respiration (1,4 s) : bruit médium en cloche.</summary>
        public static float[] Breath(float seconds, int seed)
        {
            var x = Noise(seconds, seed);
            var low = (float[])x.Clone();
            LowPass(x, 1400f, 2);
            LowPass(low, 250f);
            for (int i = 0; i < x.Length; i++)
                x[i] = (x[i] - low[i]) * MathF.Sin(MathF.PI * i / (x.Length - 1));
            Normalize(x, 0.35f);
            return x;
        }

        /// <summary>Filtre résonant à deux pôles (bande étroite autour de `hz`, largeur `bw` Hz) ; rend une nouvelle table.</summary>
        public static float[] Resonate(float[] x, float hz, float bw)
        {
            float r = MathF.Exp(-MathF.PI * bw / Rate), a1 = 2f * r * MathF.Cos(Tau * hz / Rate), a2 = -r * r, g = 1f - r;
            var y = new float[x.Length];
            float y1 = 0f, y2 = 0f;
            for (int i = 0; i < x.Length; i++) { float v = g * x[i] + a1 * y1 + a2 * y2; y2 = y1; y1 = v; y[i] = v; }
            return y;
        }

        /// <summary>Sifflement des suspentes (lot 4) : trois bandes étroites de bruit, qui battent lentement l'une contre l'autre ; crête 0,4.</summary>
        public static float[] LineHum(float seconds, int seed)
        {
            var n = Noise(seconds, seed);
            var a = Resonate(n, 610f, 28f); var b = Resonate(n, 935f, 34f); var c = Resonate(n, 1480f, 60f);
            Normalize(a, 1f); Normalize(b, 0.7f); Normalize(c, 0.35f);
            for (int i = 0; i < n.Length; i++) n[i] = a[i] + b[i] + c[i];
            Normalize(n, 0.4f);
            return n;
        }

        /// <summary>Grincement de sangle ou de mousqueton (lot 4) : petites accroches de plus en plus espacées, dans un corps qui résonne ; 0,2 à 0,3 s, crête 0,45.</summary>
        public static float[] Creak(float hz, float seconds, int seed)
        {
            var rng = new Random(seed);
            var x = new float[Samples(seconds)];
            double t = 0.004;
            while (t < seconds * 0.85)
            {
                double k = t / seconds;
                x[(int)(t * Rate)] = (float)(Math.Sin(Math.PI * k) * (0.6 + 0.4 * rng.NextDouble()));
                t += (0.006 + 0.010 * k) * (0.8 + 0.4 * rng.NextDouble());
            }
            var a = Resonate(x, hz, 110f); var b = Resonate(x, hz * 2.37f, 220f);
            Normalize(a, 1f); Normalize(b, 0.45f);
            for (int i = 0; i < x.Length; i++) x[i] = a[i] + b[i];
            LowPass(x, 3200f);
            int f = Samples(0.02f);
            for (int i = 0; i < f; i++) x[x.Length - 1 - i] *= i / (float)f;
            Normalize(x, 0.45f);
            return x;
        }

        /// <summary>Froissement de tissu (v23) : bruissement doux du pliage et de l'étalage, sans claquement. Bruit passe-bande
        /// (≈ 400 Hz – 3 kHz) dont l'amplitude est faite de petits plis : des grains de 20 à 60 ms, à enveloppe en cloche
        /// (aucune attaque sèche, donc aucun clic), tirés à graine fixe et répartis au hasard. Boucle sans couture de `seconds`
        /// s (fondu de 0,1 s au raccord), crête 0,35.</summary>
        public static float[] Rustle(float seconds, int seed)
        {
            var rng = new Random(seed);
            var x = Noise(seconds, seed + 1);
            LowPass(x, 3000f, 2);
            x = HighPass(x, 400f);
            int n = x.Length;
            var env = new float[n];
            for (double t = 0.0; t < seconds;)
            {
                float dur = 0.02f + 0.04f * (float)rng.NextDouble();
                float amp = 0.3f + 0.7f * (float)rng.NextDouble();
                int start = (int)(t * Rate), len = Samples(dur);
                for (int j = 0; j < len; j++)
                {
                    float u = j / (float)len;
                    float g = MathF.Sin(MathF.PI * u);
                    env[(start + j) % n] += amp * g * g;   // cloche : départ et arrivée à zéro
                }
                t += 0.012 + 0.03 * rng.NextDouble();
            }
            for (int i = 0; i < n; i++) x[i] *= 0.15f + env[i];
            x = Loop(x, 0.1f);
            Normalize(x, 0.35f);
            return x;
        }

        /// <summary>Claquement de voile qui ferme (0,2 s) : bruit aigu sec et petit coup grave.</summary>
        public static float[] Flap(int seed)
        {
            const float dur = 0.2f;
            var x = HighPass(Noise(dur, seed), 2200f);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate;
                float attack = MathF.Min(t / 0.002f, 1f);
                x[i] = x[i] * attack * MathF.Exp(-t / 0.035f)
                       + 0.5f * attack * MathF.Exp(-t / 0.03f) * MathF.Sin(Tau * 150f * t);
            }
            Normalize(x, 0.7f);
            return x;
        }

        /// <summary>Gazouillis : suite de glissandos (f0 → f1 Hz sur `dur` s, suivis de `gap` s de silence).</summary>
        public static float[] Phrase(params (float f0, float f1, float dur, float gap)[] notes)
        {
            float total = 0f;
            foreach (var n in notes) total += n.dur + n.gap;
            var x = new float[Samples(total)];
            int pos = 0;
            foreach (var n in notes)
            {
                int len = Samples(n.dur);
                float phase = 0f;
                for (int j = 0; j < len && pos + j < x.Length; j++)
                {
                    float u = j / (float)len;
                    float f = n.f0 + (n.f1 - n.f0) * u;
                    f *= 1f + 0.03f * MathF.Sin(Tau * 25f * j / Rate);   // léger vibrato
                    phase += Tau * f / Rate;
                    float env = MathF.Min(j / (0.005f * Rate), 1f) * MathF.Exp(-3f * u);
                    x[pos + j] = MathF.Sin(phase) * env;
                }
                pos += len + Samples(n.gap);
            }
            Normalize(x, 0.3f);
            return x;
        }

        /// <summary>Clochette de vache : trois partiels inharmoniques qui s'éteignent à des vitesses différentes.</summary>
        public static float[] Bell(float baseHz, float seconds)
        {
            var x = new float[Samples(seconds)];
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate;
                float attack = MathF.Min(t / 0.001f, 1f);
                x[i] = attack * (MathF.Exp(-t / 0.35f) * MathF.Sin(Tau * baseHz * t)
                                 + 0.5f * MathF.Exp(-t / 0.12f) * MathF.Sin(Tau * 2.76f * baseHz * t)
                                 + 0.25f * MathF.Exp(-t / 0.06f) * MathF.Sin(Tau * 5.4f * baseHz * t));
            }
            Normalize(x, 0.4f);
            return x;
        }

        /// <summary>Suite de notes (fréquence Hz, durée s) à enveloppe percussive, comme game/src/core/ui_sounds.gd.</summary>
        public static float[] Notes(float peak, params (float hz, float dur)[] notes)
        {
            float total = 0f;
            foreach (var n in notes) total += n.dur;
            var x = new float[Samples(total)];
            int pos = 0;
            foreach (var n in notes)
            {
                int len = Samples(n.dur);
                for (int j = 0; j < len && pos + j < x.Length; j++)
                {
                    float t = j / (float)Rate;
                    float env = MathF.Min(t / 0.004f, 1f) * MathF.Exp(-t / (n.dur * 0.45f));
                    x[pos + j] = (MathF.Sin(Tau * n.hz * t) + 0.3f * MathF.Sin(2f * Tau * n.hz * t)) * env;
                }
                pos += len;
            }
            Normalize(x, peak);
            return x;
        }

        /// <summary>Enveloppe d'attaque `attack` s et de décroissance exponentielle `tau` s, appliquée sur place.</summary>
        static void Envelope(float[] x, float attack, float tau)
        {
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate;
                x[i] *= MathF.Min(t / attack, 1f) * MathF.Exp(-t / tau);
            }
        }
    }
}
