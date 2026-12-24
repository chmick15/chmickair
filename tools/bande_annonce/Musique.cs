using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

// Musique de la bande-annonce, entièrement synthétisée (composition originale, aucun échantillon) : la mineur, un temps = 28 images à
// 60 i/s (128,57 BPM), 34 mesures. Usage : dotnet run --project tools/bande_annonce -- sortie.wav [dossier des pistes séparées]
//   0-3 vario et nappe, montée · 4-11 couplet (la vallée) · 12-13 montée, dernier temps muet · 14-21 drop (voltige)
//   22-25 multijoueur · 26-29 final · 30-33 logo.
static class Musique
{
    const int R = 48000;
    const double Beat = 28.0 / 60.0, Bar = 4 * Beat, S16 = Beat / 4;
    const int Bars = 34;
    static readonly int N = (int)(Bars * Bar * R);

    sealed class Bus
    {
        public readonly double[] L = new double[N], Rr = new double[N];
        public void Add(int i, double l, double r) { if (i >= 0 && i < N) { L[i] += l; Rr[i] += r; } }
    }

    static double Hz(double midi) => 440.0 * Math.Pow(2, (midi - 69) / 12);
    static double B(int bar, double beat = 0) => bar * Bar + beat * Beat;

    // ---- briques
    static double Blep(double t, double dt)
    {
        if (t < dt) { t /= dt; return t + t - t * t - 1; }
        if (t > 1 - dt) { t = (t - 1) / dt; return t * t + t + t + 1; }
        return 0;
    }

    struct Svf   // filtre à variable d'état (TPT)
    {
        double a, b;
        public double Lp, Bp, Hp;
        public void Run(double x, double fc, double q)
        {
            double g = Math.Tan(Math.PI * Math.Min(fc, 20000) / R), k = 1 / q, h = 1 / (1 + g * (g + k));
            Hp = (x - (g + k) * a - b) * h; double v = g * Hp; Bp = v + a; a = Bp + v; v = g * Bp; Lp = v + b; b = Lp + v;
        }
    }

    /// <summary>Accord ou note de scies désaccordées, large en stéréo ; coupure = fonction du temps écoulé.</summary>
    static void Saw(Bus bus, double t0, double dur, double midi, double gain, int voices, double detune, double width, Func<double, double> cut, double q = 0.8, double att = 0.004, double rel = 0.08, int seed = 1)
    {
        var rng = new Random(seed * 7919 + (int)(midi * 100));
        int i0 = (int)(t0 * R), n = (int)((dur + rel) * R);
        var ph = new double[voices]; var inc = new double[voices]; var pan = new double[voices];
        for (int v = 0; v < voices; v++)
        {
            double x = voices == 1 ? 0 : 2.0 * v / (voices - 1) - 1;
            ph[v] = rng.NextDouble(); inc[v] = Hz(midi + x * detune) / R; pan[v] = x * width * (v % 2 == 0 ? 1 : -1);
        }
        Svf fl = default, fr = default; double g0 = gain / Math.Sqrt(voices);
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)R, l = 0, r = 0;
            for (int v = 0; v < voices; v++)
            {
                double p = ph[v], s = 2 * p - 1 - Blep(p, inc[v]);
                ph[v] = p + inc[v] >= 1 ? p + inc[v] - 1 : p + inc[v];
                l += s * (1 - pan[v]) * 0.7071; r += s * (1 + pan[v]) * 0.7071;
            }
            double e = t < att ? t / att : t < dur ? 1 : Math.Max(0, 1 - (t - dur) / rel); e *= e;
            double fc = cut(t); fl.Run(l, fc, q); fr.Run(r, fc, q);
            bus.Add(i0 + i, fl.Lp * e * g0, fr.Lp * e * g0);
        }
    }

    static void Sine(Bus bus, double t0, double dur, double midi, double gain, double att = 0.005, double rel = 0.05, double second = 0, double pan = 0)
    {
        int i0 = (int)(t0 * R), n = (int)((dur + rel) * R); double p = 0, inc = Hz(midi) / R;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)R, e = t < att ? t / att : t < dur ? 1 : Math.Max(0, 1 - (t - dur) / rel);
            double s = (Math.Sin(2 * Math.PI * p) + second * Math.Sin(4 * Math.PI * p) + second * 0.4 * Math.Sin(6 * Math.PI * p)) * e * gain; p += inc;
            bus.Add(i0 + i, s * (1 - pan), s * (1 + pan));
        }
    }

    static void Kick(Bus bus, double t0, double gain, bool big)
    {
        int i0 = (int)(t0 * R), n = (int)(0.42 * R); double p = 0; var rng = new Random(3);
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)R, f = 47 + 190 * Math.Exp(-t * 42) + 900 * Math.Exp(-t * 330); p += f / R;
            double e = Math.Exp(-t * (big ? 7.5 : 10)) * Math.Min(1, (0.42 - t) * 30);
            double s = Math.Tanh(Math.Sin(2 * Math.PI * p) * e * (big ? 2.4 : 1.8)) + (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 700) * 0.35;
            bus.Add(i0 + i, s * gain, s * gain);
        }
    }

    static void Noise(Bus bus, double t0, double dur, double gain, Func<double, double> env, Func<double, double> fc, double q, int mode, int seed, double width = 1, Func<double, double> pan = null)
    {
        int i0 = (int)(t0 * R), n = (int)(dur * R); var rng = new Random(seed); Svf a = default, b = default;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)R, m = rng.NextDouble() * 2 - 1, d = rng.NextDouble() * 2 - 1, f = fc(t);
            a.Run(m + d * width, f, q); b.Run(m - d * width, f, q);
            double l = mode == 0 ? a.Lp : mode == 1 ? a.Bp : a.Hp, r = mode == 0 ? b.Lp : mode == 1 ? b.Bp : b.Hp, e = env(t) * gain, x = pan == null ? 0 : pan(t);
            bus.Add(i0 + i, l * e * (1 - x), r * e * (1 + x));
        }
    }

    static void Clap(Bus dry, Bus wet, double t0, double g, int seed)
    {
        Func<double, double> env = t => { double e = 0; foreach (double o in new[] { 0, 0.011, 0.022 }) if (t >= o) e = Math.Max(e, Math.Exp(-(t - o) * 190)); return e * 0.7 + (t >= 0.022 ? Math.Exp(-(t - 0.022) * 17) * 0.8 : 0); };
        Noise(dry, t0, 0.32, g, env, _ => 1500, 0.9, 1, seed, 0.6); Noise(dry, t0, 0.2, g * 0.35, env, _ => 5200, 0.7, 2, seed + 1, 0.8); Noise(wet, t0, 0.3, g * 0.5, env, _ => 1700, 0.8, 1, seed + 2, 1);
    }

    static void Snare(Bus dry, double t0, double g, double pitch, int seed)
    {
        Noise(dry, t0, 0.16, g, t => Math.Exp(-t * 26), _ => 1900 + pitch * 60, 0.7, 2, seed, 0.6); Sine(dry, t0, 0.03, 55 + pitch * 0.5, g * 0.5, 0.001, 0.06);
    }

    static void Hat(Bus b, double t0, double g, bool open, int seed) => Noise(b, t0, open ? 0.24 : 0.06, g, t => Math.Exp(-t * (open ? 15 : 75)), _ => 8600, 0.9, 2, seed, 0.7);
    static void Crash(Bus b, double t0, double g, double decay, int seed) => Noise(b, t0, 3.6, g, t => Math.Exp(-t * decay) * Math.Min(1, t * 900), t => 4200 + 2500 * Math.Exp(-t * 2), 0.6, 2, seed, 1);

    /// <summary>Coup de titre : chute de grave, souffle, claquement.</summary>
    static void Boom(Bus dry, Bus wet, double t0, double g)
    {
        int i0 = (int)(t0 * R), n = (int)(2.6 * R); double p = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)R; p += (31 + 62 * Math.Exp(-t * 4.5)) / R;
            double s = Math.Tanh(Math.Sin(2 * Math.PI * p) * 1.7) * Math.Exp(-t * 2.0) * g; dry.Add(i0 + i, s, s);
        }
        Noise(wet, t0, 1.2, g * 0.8, t => Math.Exp(-t * 6), t => 300 + 2600 * Math.Exp(-t * 7), 0.7, 0, 77, 1);
    }

    static void Riser(Bus b, Bus wet, double t0, double dur, double g, int seed)
    {
        Noise(b, t0, dur, g, t => Math.Pow(t / dur, 2.2), t => 350 * Math.Pow(26, t / dur), 1.6, 1, seed, 1);
        int i0 = (int)(t0 * R), n = (int)(dur * R); double p = 0, p2 = 0;
        for (int i = 0; i < n; i++)
        {
            double x = i / (double)n, f = Hz(57 + 24 * x * x); p += f / R; p2 += f * 1.007 / R;
            double e = Math.Pow(x, 1.7) * g * 0.22, l = (2 * (p % 1) - 1) * e, r = (2 * (p2 % 1) - 1) * e; wet.Add(i0 + i, l, r);
        }
    }

    /// <summary>Souffle d'un passage ou d'une coupe, centré sur `at`, d'un côté à l'autre.</summary>
    static void Whoosh(Bus b, double at, double g, bool toRight, int seed, double dur = 0.75)
    {
        double c = dur * 0.6;
        Noise(b, at - c, dur, g, t => t < c ? Math.Pow(t / c, 2.6) : Math.Exp(-(t - c) * 13), t => 260 + 3200 * Math.Exp(-Math.Pow((t - c) / (dur * 0.24), 2)), 1.1, 1, seed, 0.5, t => (toRight ? 1 : -1) * 0.75 * (2 * t / dur - 1));
    }

    static void Swell(Bus b, double at, double dur, double g, int seed) => Noise(b, at - dur, dur, g, t => Math.Pow(t / dur, 4), _ => 5200, 0.6, 2, seed, 1);

    static void Reverb(Bus src, Bus dst, double g, double room, double damp)
    {
        int[] cl = { 1557, 1617, 1491, 1422, 1277, 1356, 1188, 1116 }, al = { 225, 556, 441, 341 };
        for (int ch = 0; ch < 2; ch++)
        {
            var x = ch == 0 ? src.L : src.Rr; var y = ch == 0 ? dst.L : dst.Rr; int o = ch * 29;
            var cb = new double[8][]; var cs = new double[8]; var ci = new int[8]; var ab = new double[4][]; var ai = new int[4];
            for (int k = 0; k < 8; k++) cb[k] = new double[(int)((cl[k] + o) * 1.088 * 1.25)];
            for (int k = 0; k < 4; k++) ab[k] = new double[(int)((al[k] + o) * 1.088)];
            var pre = new double[(int)(0.018 * R)]; int pi = 0;
            for (int i = 0; i < N; i++)
            {
                double inp = pre[pi]; pre[pi] = x[i] * 0.03; if (++pi == pre.Length) pi = 0;
                double s = 0;
                for (int k = 0; k < 8; k++) { double v = cb[k][ci[k]]; cs[k] = v * (1 - damp) + cs[k] * damp; cb[k][ci[k]] = inp + cs[k] * room; if (++ci[k] == cb[k].Length) ci[k] = 0; s += v; }
                for (int k = 0; k < 4; k++) { double v = ab[k][ai[k]]; double w = -s + v; ab[k][ai[k]] = s + v * 0.5; if (++ai[k] == ab[k].Length) ai[k] = 0; s = w; }
                y[i] += s * g;
            }
        }
    }

    static void PingPong(Bus b, double time, double fb, double mix)
    {
        int d = (int)(time * R); var l = new double[N]; var r = new double[N]; double lp = 0, rp = 0;
        for (int i = 0; i < N; i++)
        {
            double il = i >= d ? r[i - d] : 0, ir = i >= d ? l[i - d] : 0; lp += (il - lp) * 0.35; rp += (ir - rp) * 0.35;
            l[i] = (b.L[i] + b.Rr[i]) * 0.5 + lp * fb; r[i] = rp * fb / Math.Max(0.01, fb) * fb;
        }
        for (int i = 0; i < N; i++) { b.L[i] += (i >= d ? r[i - d] : 0) * mix + 0; b.Rr[i] += (i >= d ? l[i - d] : 0) * mix; }
    }

    // ---- partition
    static readonly int[][] Chord = { new[] { 57, 60, 64, 71 }, new[] { 53, 57, 60, 67 }, new[] { 55, 60, 64, 67 }, new[] { 55, 59, 62, 69 } };   // Am(9), F(9), C/G, G(9)
    static readonly int[] Root = { 33, 29, 36, 31 };
    static readonly (double T, double D, int N)[][] Lead =
    {
        new[] { (0.0, 0.7, 76), (0.75, 0.7, 81), (1.5, 0.45, 84), (2.0, 0.7, 83), (2.75, 0.7, 81), (3.5, 0.45, 76) },
        new[] { (0.0, 0.7, 77), (0.75, 0.7, 81), (1.5, 0.45, 84), (2.0, 0.7, 81), (2.75, 0.7, 79), (3.5, 0.45, 77) },
        new[] { (0.0, 0.7, 79), (0.75, 0.7, 84), (1.5, 0.45, 88), (2.0, 0.7, 86), (2.75, 0.7, 84), (3.5, 0.45, 79) },
        new[] { (0.0, 0.7, 79), (0.75, 0.7, 83), (1.5, 0.45, 86), (2.0, 0.7, 88), (2.75, 0.7, 86), (3.5, 0.45, 83) },
    };

    static void Main(string[] args)
    {
        Bus drums = new(), hats = new(), bass = new(), sub = new(), chords = new(), pad = new(), arp = new(), lead = new(), vario = new(), fx = new(), send = new(), sendDuck = new();
        var kicks = new List<double>();
        void K(double t, bool big) { kicks.Add(t); Kick(drums, t, big ? 0.62 : 0.52, big); }

        var jobs = new List<Action>
        {
            // Vario : les bips d'une ascendance, de plus en plus serrés et aigus, calés sur la grille.
            () =>
            {
                void Bip(double t, double m, double g, double d = 0.09) { Sine(vario, t, d, m, g, 0.004, 0.03, 0.22); Sine(send, t, d, m, g * 0.9, 0.004, 0.03, 0.1); }
                for (int b = 0; b < 4; b++) Bip(B(0, b), 81, 0.10 + 0.012 * b);
                for (int b = 0; b < 8; b++) Bip(B(1, b * 0.5), b < 4 ? 81 : 83, 0.13);
                for (int b = 0; b < 8; b++) Bip(B(2, b * 0.5), b < 4 ? 84 : 86, 0.13);
                for (int b = 0; b < 14; b++) Bip(B(3, b * 0.25), 88 + (b >= 8 ? 1 : 0) + (b >= 12 ? 2 : 0), 0.12, 0.06);
                Bip(B(13, 3), 88, 0.16, 0.07); Bip(B(13, 3.5), 88, 0.16, 0.07);                       // seul dans le silence, juste avant le drop
                foreach (var (o, m) in new[] { (0.0, 81), (0.5, 84), (1.0, 88), (1.5, 93) }) Bip(B(31, o), m, 0.10, 0.12);
                Bip(B(32, 2), 88, 0.07); Bip(B(32, 2.5), 93, 0.07);
            },
            () =>   // nappe
            {
                for (int b = 0; b < 4; b++)
                    foreach (int n in new[] { 45, 57, 60, 64, 71 }) { int bb = b; Saw(pad, B(b), Bar, n - (b >= 2 && n == 71 ? 2 : 0), 0.05, 5, 0.12, 0.9, t => 260 + 90 * bb + 1500 * Math.Pow((bb + t / Bar) / 4, 3), 0.7, 0.35, 0.5, b + 1); }
                for (int b = 4; b < 12; b++) foreach (int n in Chord[b % 4]) Saw(pad, B(b), Bar, n + 12, 0.022, 5, 0.14, 1, _ => 1300, 0.7, 0.08, 0.2, b);
                for (int b = 12; b < 14; b++) foreach (int n in Chord[b == 12 ? 1 : 3]) { int bb = b - 12; Saw(pad, B(b), b == 13 ? Beat * 2.95 : Bar, n + 12, 0.045, 7, 0.16, 1, t => 700 * Math.Pow(9, (bb + t / Bar) / 2), 0.9, 0.05, 0.03, b); }
                foreach (int n in new[] { 33, 45, 57, 60, 64, 71, 76 }) Saw(pad, B(30), Bar * 1.6, n, 0.06, 7, 0.13, 1, t => 5200 * Math.Exp(-t * 1.1) + 350, 0.7, 0.004, 2.2, 90);
            },
            () =>   // batterie
            {
                Boom(fx, send, 0, 0.42); Boom(fx, send, B(2), 0.34);
                for (int b = 4; b < 30; b++)
                {
                    bool build = b == 12 || b == 13, drop = b >= 14, last = b == 29;
                    for (int q = 0; q < 4; q++)
                    {
                        if (build && (b == 13 || q > 2)) continue;
                        if (last && q == 3) continue;
                        if (b == 22 && q >= 2) continue;                                              // respiration à l'entrée du multijoueur
                        K(B(b, q), drop);
                        if (!build && q % 2 == 1) Clap(drums, send, B(b, q), drop ? 0.42 : 0.33, b * 10 + q);
                        if (!build) Hat(hats, B(b, q + 0.5), drop ? 0.15 : 0.11, true, b * 40 + q);
                    }
                    if (!build)
                        for (int s = 0; s < 16; s++) if (!(last && s >= 12)) Hat(hats, B(b, s * 0.25), (s % 4 == 2 ? 0.03 : s % 2 == 0 ? 0.055 : 0.038) * (drop ? 1.35 : 1), false, b * 100 + s);
                    if (b >= 26 && !last) for (int q = 0; q < 8; q++) Noise(hats, B(b, q * 0.5), 0.3, 0.05, t => Math.Exp(-t * 11), _ => 6200, 1.2, 1, 5000 + b * 8 + q, 0.6);
                }
                // Roulements
                for (int s = 0; s < 8; s++) Snare(drums, B(12, s * 0.5), 0.10 + 0.012 * s, s, 300 + s);
                for (int s = 0; s < 12; s++) Snare(drums, B(13, s * 0.25), 0.18 + 0.012 * s, 8 + s, 330 + s);
                foreach (double f in new[] { 3.0, 3.25, 3.5, 3.75 }) { Snare(drums, B(7, f), 0.17, 4, 350); Snare(drums, B(17, f), 0.22, 4, 351); Snare(drums, B(21, f), 0.24, 8 * (f - 3), 352); Snare(drums, B(25, f), 0.24, 8 * (f - 3), 353); }
                for (int s = 0; s < 6; s++) Snare(drums, B(29, 1.5 + s * 0.25), 0.2 + 0.02 * s, 6 + s, 370 + s);
                foreach (var (b, g) in new[] { (4, 0.30), (8, 0.16), (14, 0.42), (18, 0.30), (22, 0.26), (26, 0.36), (30, 0.42) }) Crash(hats, B(b), g, b == 30 ? 1.2 : 2.0, 900 + b);
            },
            () =>   // basses
            {
                for (int b = 4; b < 12; b++)
                {
                    int r = Root[b % 4] + 12;
                    for (int s = 0; s < 8; s++) if (s % 2 == 1 || (b % 2 == 1 && s == 6)) { Saw(bass, B(b, s * 0.5), Beat * 0.4, r + (s == 7 ? 12 : 0), 0.24, 3, 0.09, 0.25, t => 260 + 1500 * Math.Exp(-t * 14), 1.3, 0.003, 0.03, b); Sine(sub, B(b, s * 0.5), Beat * 0.42, r - 12, 0.22, 0.006, 0.03); }
                }
                for (int b = 14; b < 30; b++)
                {
                    int c = b >= 26 ? new[] { 1, 3, 0, 0 }[b - 26] : (b - 14) % 4, r = Root[c] + 12; bool stop = b == 29;
                    foreach (var (o, d) in new[] { (0.0, 0.7), (0.75, 0.7), (1.5, 0.45), (2.0, 0.7), (2.75, 0.7), (3.5, 0.45) })
                    {
                        if (stop && o >= 2.75) continue;
                        Saw(bass, B(b, o), d * Beat, r, 0.30, 5, 0.16, 0.35, t => 320 + 2300 * Math.Exp(-t * 9), 1.5, 0.003, 0.03, b); Sine(sub, B(b, o), d * Beat, r - 12, 0.30, 0.006, 0.03);
                    }
                }
                Sine(sub, B(30), Bar, 33, 0.30, 0.004, 1.2);
            },
            () =>   // accords du drop : 3-3-2
            {
                for (int b = 14; b < 30; b++)
                {
                    if (b == 22) continue;
                    int c = b >= 26 ? new[] { 1, 3, 0, 0 }[b - 26] : (b - 14) % 4; bool soft = b >= 22 && b < 26;
                    foreach (var (o, d) in new[] { (0.0, 0.62), (0.75, 0.62), (1.5, 0.4), (2.0, 0.62), (2.75, 0.62), (3.5, 0.4) })
                    {
                        if (b == 29 && o >= 2.75) continue;
                        foreach (int n in Chord[c]) foreach (int oct in new[] { 0, 12 })
                            Saw(chords, B(b, o), d * Beat, n + oct, (soft ? 0.050 : 0.078) * (oct == 0 ? 1 : 0.8), 7, 0.17, 1, t => (soft ? 1400 : 2600) + 5500 * Math.Exp(-t * 8), 0.75, 0.003, 0.06, b + n);
                    }
                }
            },
            () =>   // arpège
            {
                int[] pat = { 0, 2, 1, 3, 2, 0, 3, 1, 0, 2, 3, 1, 2, 3, 1, 2 };
                for (int b = 2; b < 30; b++)
                {
                    if (b == 13 || (b >= 14 && b < 18)) continue;
                    int c = b < 4 ? 0 : b == 12 ? 1 : b >= 26 ? new[] { 1, 3, 0, 0 }[b - 26] : b >= 14 ? (b - 14) % 4 : b % 4;
                    for (int s = 0; s < 16; s++)
                    {
                        if (b == 29 && s >= 12) continue;
                        double open = b < 4 ? 500 + 900 * (b - 2 + s / 16.0) : b < 12 ? 1500 + 260 * (b - 4) : 3400;
                        Saw(arp, B(b, s * 0.25), S16 * 0.55, Chord[c][pat[s]] + 12 + (s % 8 == 7 ? 12 : 0), (b < 4 ? 0.05 : 0.075) * (s % 4 == 0 ? 1.15 : 0.9), 3, 0.08, 0.8, t => 200 + open * Math.Exp(-t * 16), 1.6, 0.002, 0.05, s);
                    }
                }
            },
            () =>   // thème
            {
                void Phrase(int from, int bars, int shift, double g, Func<int, int> chord)
                {
                    for (int b = 0; b < bars; b++) foreach (var (t, d, n) in Lead[chord(b)])
                    {
                        if (from + b == 29 && t >= 2.75) continue;
                        Saw(lead, B(from + b, t), d * Beat, n + shift, g, 5, 0.11, 0.6, x => 2600 + 4200 * Math.Exp(-x * 6), 1.0, 0.006, 0.09, n);
                    }
                }
                Phrase(8, 4, -12, 0.055, b => b % 4);                      // esquissé dans le couplet
                Phrase(14, 4, 0, 0.115, b => b % 4); Phrase(18, 4, 0, 0.115, b => b % 4); Phrase(18, 4, 12, 0.045, b => b % 4);
                Phrase(23, 3, 0, 0.085, b => (b + 1) % 4);
                Phrase(26, 4, 0, 0.115, b => new[] { 1, 3, 0, 0 }[b]); Phrase(26, 4, 12, 0.05, b => new[] { 1, 3, 0, 0 }[b]);
            },
            () =>   // effets de montage
            {
                Riser(fx, send, B(2), Bar * 2, 0.30, 501); Swell(fx, B(4), 1.2, 0.30, 502); Boom(fx, send, B(4), 0.5);
                Riser(fx, send, B(12), Bar + Beat * 3, 0.42, 503); Boom(fx, send, B(14), 0.62); Swell(fx, B(14), 0.42, 0.24, 504);
                Riser(fx, send, B(25), Bar, 0.24, 505); Boom(fx, send, B(26), 0.40); Riser(fx, send, B(28), Bar + Beat * 3, 0.24, 506);
                Boom(fx, send, B(30), 0.68); Boom(fx, send, B(22), 0.34);
                for (int b = 5; b < 12; b++) Whoosh(fx, B(b), 0.17, b % 2 == 0, 600 + b);
                for (int b = 15; b < 22; b++) Whoosh(fx, B(b), 0.30, b % 2 == 0, 620 + b, 0.9);
                for (int b = 23; b < 26; b++) Whoosh(fx, B(b), 0.22, b % 2 == 0, 640 + b);
                for (int s = 1; s < 14; s++) Whoosh(fx, B(26, s), 0.13, s % 2 == 0, 660 + s, 0.45);
                Noise(fx, 0, B(4), 0.05, t => Math.Min(1, t) * (0.7 + 0.3 * Math.Sin(t * 1.7)), t => 420 + 160 * Math.Sin(t * 0.9), 0.8, 1, 700, 1);   // vent de l'ouverture
                Noise(fx, B(30), B(4), 0.05, t => Math.Min(1, t * 0.5) * Math.Min(1, (B(4) - t) * 0.6), t => 420 + 160 * Math.Sin(t * 0.9), 0.8, 1, 701, 1);
            },
        };
        // Chaque rôle écrit dans ses propres pistes ; seul l'envoi de réverbération est partagé : rendu en série pour rester reproductible.
        foreach (var j in jobs) j();

        // Pompage : les nappes s'effacent sous la grosse caisse.
        kicks.Sort(); var duck = new double[N]; Array.Fill(duck, 1.0);
        foreach (double k in kicks) { int i0 = (int)(k * R), n = (int)(Beat * R); for (int i = 0; i < n && i0 + i < N; i++) { double t = i / (double)R; duck[i0 + i] = Math.Min(duck[i0 + i], 1 - 0.82 * Math.Exp(-t * 9.5) * Math.Min(1, t * 500 + 0.4)); } }
        PingPong(arp, S16 * 3, 0.42, 0.5); PingPong(lead, S16 * 3, 0.35, 0.28); PingPong(vario, S16 * 3, 0.5, 0.45);
        for (int i = 0; i < N; i++) { sendDuck.L[i] = chords.L[i] * 0.5 + lead.L[i] * 0.9 + arp.L[i] * 0.6 + pad.L[i] * 0.7; sendDuck.Rr[i] = chords.Rr[i] * 0.5 + lead.Rr[i] * 0.9 + arp.Rr[i] * 0.6 + pad.Rr[i] * 0.7; }
        Bus rv = new(), rd = new();
        Parallel.Invoke(() => Reverb(send, rv, 1.5, 0.90, 0.25), () => Reverb(sendDuck, rd, 0.9, 0.84, 0.3));

        var mix = new Bus();
        var parts = new (string Name, Bus B, double G, double Duck)[]
        {
            ("batterie", drums, 0.82, 0), ("charleys", hats, 0.85, 0.25), ("basse", bass, 0.72, 0.9), ("sub", sub, 0.95, 1.0), ("accords", chords, 1.5, 0.85), ("nappe", pad, 1.3, 0.7),
            ("arpege", arp, 1.55, 0.55), ("theme", lead, 2.1, 0.45), ("vario", vario, 1.0, 0), ("effets", fx, 0.9, 0), ("reverb", rv, 0.8, 0.2), ("reverb2", rd, 1.25, 0.8),
        };
        foreach (var (name, b, g, d) in parts)
            for (int i = 0; i < N; i++) { double k = g * (1 - d + d * duck[i]); mix.L[i] += b.L[i] * k; mix.Rr[i] += b.Rr[i] * k; }
        if (args.Length > 1) { Directory.CreateDirectory(args[1]); foreach (var (name, b, g, d) in parts) Write(Path.Combine(args[1], name + ".wav"), b, 0.8); }

        // Sortie : silence net du temps muet, grave en mono, saturation douce puis limiteur à anticipation.
        double mute0 = B(13, 3), mute1 = B(14);
        double lpL = 0, lpR = 0, a = 1 - Math.Exp(-2 * Math.PI * 110 / R);
        for (int i = 0; i < N; i++)
        {
            double t = i / (double)R, m = t > mute0 && t < mute1 ? 0.18 + 0.82 * Math.Exp(-(t - mute0) * 14) : 1;
            if (t > B(29, 3) && t < B(30)) m = 0.12 + 0.88 * Math.Exp(-(t - B(29, 3)) * 14);
            double l = (mix.L[i] - vario.L[i]) * m + vario.L[i], r = (mix.Rr[i] - vario.Rr[i]) * m + vario.Rr[i];
            lpL += (l - lpL) * a; lpR += (r - lpR) * a; double lo = (lpL + lpR) * 0.5; l += lo - lpL; r += lo - lpR;
            mix.L[i] = Math.Tanh(l * 1.05) / 1.02; mix.Rr[i] = Math.Tanh(r * 1.05) / 1.02;
        }
        int look = R / 300; double gain = 1; var peak = new double[N];
        for (int i = 0; i < N; i++) peak[i] = Math.Max(Math.Abs(mix.L[i]), Math.Abs(mix.Rr[i]));
        var o = new Bus(); const double ceil = 0.80;
        for (int i = 0; i < N; i++)
        {
            double pk = 0; for (int j = i; j < Math.Min(N, i + look); j += 4) pk = Math.Max(pk, peak[j]);
            double want = pk > ceil ? ceil / pk : 1; gain = want < gain ? gain + (want - gain) * 0.05 : gain + (want - gain) * 0.00012;
            double fade = Math.Min(1, (N - i) / (0.9 * R)); o.L[i] = Math.Clamp(mix.L[i] * gain, -ceil, ceil) * fade; o.Rr[i] = Math.Clamp(mix.Rr[i] * gain, -ceil, ceil) * fade;
        }
        Write(args[0], o, 1.0);
        Console.WriteLine($"{args[0]} : {N / (double)R:F3} s, {Bars} mesures");
    }

    static void Write(string path, Bus b, double g)
    {
        using var w = new BinaryWriter(File.Create(path)); int bytes = N * 4;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(R); w.Write(R * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
        for (int i = 0; i < N; i++) { w.Write((short)(Math.Clamp(b.L[i] * g, -1, 1) * 32767)); w.Write((short)(Math.Clamp(b.Rr[i] * g, -1, 1) * 32767)); }
    }
}
