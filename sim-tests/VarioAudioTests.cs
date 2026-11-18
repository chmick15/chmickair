using System;
using System.Collections.Generic;
using System.IO;
using ChMickair.Sim.Audio;
using NUnit.Framework;

// Son du vario et du vent (couche pure, sans Unity) : loi du bip (hauteur, cadence, durée), filtre et
// hystérésis, tonalité de chute, bornes du vent. Le banc écrit trois .wav d'exemple (montée 1 m/s,
// montée 3 m/s, descente −3 m/s) dans un dossier temporaire et mesure leur fréquence et leur cadence
// sur le signal lui-même (pas seulement sur les paramètres). Dossier : variable CHM_AUDIO_BENCH_DIR,
// sinon <temp>/chmickair-audio-bench.
namespace ChMickair.Sim.Tests
{
    [Category("Audio")]
    public class VarioAudioTests
    {
        const double Rate = 44100.0;
        const double Frame = 1.0 / 60.0;   // pas de mise à jour du son, comme une image à 60 IPS

        // ---------- loi ----------

        [Test]
        public void Law_BeepPitchRisesFrom700HzToTheCap()
        {
            Assert.AreEqual(700f, VarioLaw.BeepHz(0f), 0.01f);
            Assert.AreEqual(820f, VarioLaw.BeepHz(1f), 0.01f);
            Assert.AreEqual(1300f, VarioLaw.BeepHz(5f), 0.01f);
            Assert.That(VarioLaw.BeepHz(10f), Is.InRange(1499f, 1501f), "plafond ≈ 1 500 Hz");
            Assert.AreEqual(1060f, VarioLaw.BeepHz(3f), 0.01f);
        }

        [Test]
        public void Law_CadenceAcceleratesAndBeepsShortenWithClimb()
        {
            Assert.AreEqual(1.0f, VarioLaw.BeepPeriod(0f), 0.001f);
            Assert.Greater(VarioLaw.BeepPeriod(0.5f), VarioLaw.BeepPeriod(2f));
            Assert.Greater(VarioLaw.BeepPeriod(2f), VarioLaw.BeepPeriod(4f));
            Assert.AreEqual(VarioLaw.PeriodMinS, VarioLaw.BeepPeriod(9f), 0.001f, "cadence plafonnée");

            Assert.AreEqual(0.20f, VarioLaw.BeepOnTime(0f), 0.001f);
            Assert.Greater(VarioLaw.BeepOnTime(0.5f), VarioLaw.BeepOnTime(4f));
            Assert.AreEqual(VarioLaw.OnTimeMinS, VarioLaw.BeepOnTime(9f), 0.001f, "durée plafonnée");
            // Le silence entre deux bips diminue aussi avec la montée.
            float silence1 = VarioLaw.BeepPeriod(1f) - VarioLaw.BeepOnTime(1f);
            float silence4 = VarioLaw.BeepPeriod(4f) - VarioLaw.BeepOnTime(4f);
            Assert.Greater(silence1, silence4);
        }

        [Test]
        public void Law_SinkToneIsLowAndLowersWithTheSink()
        {
            Assert.AreEqual(360f, VarioLaw.SinkHz(-2.5f, -2.5f), 0.01f);
            Assert.AreEqual(330f, VarioLaw.SinkHz(-4f, -2.5f), 0.01f);
            Assert.AreEqual(VarioLaw.SinkHzMin, VarioLaw.SinkHz(-10f, -2.5f), 0.01f, "borne grave");
            foreach (float v in new[] { -2.5f, -3f, -4f, -6f })
                Assert.That(VarioLaw.SinkHz(v, -2.5f), Is.InRange(300f, 380f), "300 à 400 Hz à " + v);
        }

        [Test]
        public void Settings_SinkAlarmIsBoundedAndDefaultsToMinus2Point5()
        {
            var v = new VarioSound();
            Assert.AreEqual(-2.5f, v.SinkAlarm, 0.0001f);
            v.SinkAlarm = -10f;
            Assert.AreEqual(VarioLaw.SinkAlarmMin, v.SinkAlarm, 0.0001f);
            v.SinkAlarm = 0f;
            Assert.AreEqual(VarioLaw.SinkAlarmMax, v.SinkAlarm, 0.0001f);
        }

        // ---------- état : filtre, seuils, hystérésis ----------

        [Test]
        public void Filter_StepReachesAboutSixtyThreePercentAfterTau()
        {
            var v = new VarioSound();
            for (double t = 0; t < VarioLaw.FilterTauS - 1e-9; t += 0.001) v.Step(3f, 0.001f);
            Assert.That(v.Filtered, Is.InRange(3f * 0.62f, 3f * 0.65f), "63 % à une constante de temps");
        }

        [Test]
        public void Filter_IsIndependentOfTheStepSize()
        {
            var fine = new VarioSound();
            var coarse = new VarioSound();
            for (int i = 0; i < 60; i++) fine.Step(2f, 1f / 60f);
            for (int i = 0; i < 10; i++) coarse.Step(2f, 0.1f);
            Assert.AreEqual(fine.Filtered, coarse.Filtered, 0.001f, "même réponse à 1 s quel que soit le pas");
        }

        [Test]
        public void Threshold_NoBeepBelowOnAndNoBeepInTheSilentZone()
        {
            foreach (float vz in new[] { -0.5f, -0.2f, 0f, 0.1f, 0.12f })
            {
                var v = new VarioSound();
                int starts = 0;
                for (int i = 0; i < 600; i++)
                {
                    v.Step(vz, 1f / 60f);
                    if (v.BeepStarted) starts++;
                }
                Assert.AreEqual(0, starts, "pas de bip à " + vz + " m/s");
                Assert.IsFalse(v.Sinking, "pas de chute à " + vz + " m/s");
            }
        }

        [Test]
        public void Threshold_HysteresisKeepsBeepingUntilTheLowerMark()
        {
            var v = new VarioSound();
            for (int i = 0; i < 180; i++) v.Step(0.3f, 1f / 60f);
            Assert.IsTrue(v.Climbing);
            // Une légère baisse (0,12 m/s) ne coupe pas les bips : il faut passer sous 0,10 m/s.
            for (int i = 0; i < 600; i++) v.Step(0.12f, 1f / 60f);
            Assert.IsTrue(v.Climbing, "hystérésis : toujours en montée à 0,12 m/s");
            for (int i = 0; i < 600; i++) v.Step(0.02f, 1f / 60f);
            Assert.IsFalse(v.Climbing, "arrêt sous 0,10 m/s");
            Assert.IsFalse(v.Gate);
        }

        [Test]
        public void Sink_TurnsOnBelowAlarmAndOffWithHysteresis()
        {
            var v = new VarioSound();
            for (int i = 0; i < 300; i++) v.Step(-3f, 1f / 60f);
            Assert.IsTrue(v.Sinking);
            Assert.AreEqual(VarioLaw.SinkHz(v.Filtered, -2.5f), v.SinkHz, 0.01f);
            for (int i = 0; i < 300; i++) v.Step(-2.4f, 1f / 60f);
            Assert.IsTrue(v.Sinking, "−2,4 m/s : encore dans l'hystérésis (seuil −2,5 + 0,2 m/s)");
            for (int i = 0; i < 300; i++) v.Step(-1f, 1f / 60f);
            Assert.IsFalse(v.Sinking);
        }

        [Test]
        public void Sink_UsesTheAlarmSetting()
        {
            var v = new VarioSound { SinkAlarm = -1.5f };
            for (int i = 0; i < 300; i++) v.Step(-2f, 1f / 60f);
            Assert.IsTrue(v.Sinking, "avec un seuil à −1,5 m/s, −2 m/s déclenche l'alarme");
        }

        [Test]
        public void Vario_NaNInputIsIgnored()
        {
            var v = new VarioSound();
            v.Step(float.NaN, 0.1f);
            Assert.IsFalse(float.IsNaN(v.Filtered));
        }

        [Test]
        public void Tone_FadesInAndOutWithoutAStep()
        {
            var t = new Tone(Rate, 800f) { Gate = true };
            for (int i = 0; i < 4; i++) t.Next();
            Assert.Less(t.Level, 0.1f, "pas de saut d'enveloppe à l'ouverture");
            for (int i = 0; i < 1000; i++) t.Next();
            Assert.That(t.Level, Is.EqualTo(1f).Within(0.001f));
            t.Gate = false;
            for (int i = 0; i < 700; i++) t.Next();
            Assert.That(t.Level, Is.EqualTo(0f).Within(0.001f), "extinction en 15 ms (≈ 660 échantillons)");
        }

        // ---------- vent ----------

        [Test]
        public void Wind_LoudnessGrowsWithAirspeedAndIsSilentAtRest()
        {
            Assert.AreEqual(0f, WindLaw.Loudness(0f, 0f), 0.0001f, "à l'arrêt au sol : silence");
            Assert.Less(WindLaw.Loudness(5f, 0f), WindLaw.Loudness(10f, 0f));
            Assert.Less(WindLaw.Loudness(10f, 0f), WindLaw.Loudness(16f, 0f));
            Assert.That(WindLaw.Loudness(40f, 1f), Is.LessThanOrEqualTo(1f), "borné");
            Assert.Greater(WindLaw.Loudness(8f, 0.5f), WindLaw.Loudness(8f, 0f), "une voile qui se replie claque plus fort");
        }

        [Test]
        public void Wind_BrightnessAndFlutterRiseAtHighSpeed()
        {
            Assert.Less(WindLaw.CutoffHz(4f), WindLaw.CutoffHz(15f));
            Assert.AreEqual(0f, WindLaw.FlutterDepth(8f), 0.0001f, "pas de flottement en dessous de 9 m/s");
            Assert.Greater(WindLaw.FlutterDepth(15f), 0.35f);
            float min = 1f, max = 0f;
            for (int i = 0; i < 2000; i++)
            {
                float g = WindLaw.Flutter(i / 200.0, 0.4f);
                min = Math.Min(min, g);
                max = Math.Max(max, g);
            }
            Assert.That(min, Is.GreaterThanOrEqualTo(0.6f - 1e-3f), "gain ≥ 1 − profondeur");
            Assert.That(max, Is.LessThanOrEqualTo(1f + 1e-6f));
            Assert.AreEqual(1f, WindLaw.Flutter(0.3, 0f), 1e-6f, "sans flottement, gain 1");
        }

        [Test]
        public void Ambient_FollowsTheWeatherAndTheAltitude()
        {
            Assert.AreEqual(0f, WindLaw.AmbientLoudness(0f, 2500f), 0.0001f, "pas de vent libre, pas de souffle");
            Assert.Less(WindLaw.AmbientLoudness(3f, 1500f), WindLaw.AmbientLoudness(9f, 1500f));
            Assert.Less(WindLaw.AmbientLoudness(9f, 800f), WindLaw.AmbientLoudness(9f, 2300f), "plus fort en altitude");
        }

        // ---------- banc : fichiers .wav et analyse du signal ----------

        /// <summary>Rendu d'un profil de vitesse verticale : le vario et les deux tons, à 44,1 kHz, pas de 60 Hz.</summary>
        static float[] Render(Func<double, float> vzAt, double seconds, out VarioSound vario)
        {
            vario = new VarioSound();
            var beep = new Tone(Rate, VarioLaw.BaseHz) { Peak = 0.6f };
            var sink = new Tone(Rate, VarioLaw.SinkBaseHz) { Peak = 0.5f, AttackS = 0.3f, ReleaseS = 0.3f, GlideS = 0.2f };
            int frames = (int)Math.Round(seconds / Frame);
            var x = new List<float>(frames * (int)(Rate * Frame) + 8);
            for (int f = 0; f < frames; f++)
            {
                double t = f * Frame;
                vario.Step(vzAt(t), (float)Frame);
                beep.Hz = VarioLaw.BeepHz(vario.Filtered);
                beep.Gate = vario.Gate;
                sink.Hz = vario.SinkHz;
                sink.Gate = vario.Sinking;
                int n = (int)Math.Round(Rate * Frame);
                for (int i = 0; i < n; i++) x.Add(beep.Next() + sink.Next());
            }
            return x.ToArray();
        }

        static void WriteWav(string path, float[] x)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int dataBytes = x.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataBytes);
                w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);               // PCM
                w.Write((short)1);               // mono
                w.Write((int)Rate);
                w.Write((int)Rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataBytes);
                foreach (float s in x)
                    w.Write((short)Math.Round(Math.Max(-1f, Math.Min(1f, s)) * 32767f));
            }
        }

        /// <summary>Segments sonores (bips) : fenêtres de 10 ms au-dessus de 0,02 de RMS, avec début et durée (s).</summary>
        static List<(double start, double dur)> Segments(float[] x)
        {
            int win = (int)(0.01 * Rate);
            var segs = new List<(double, double)>();
            bool on = false;
            double start = 0;
            for (int w0 = 0; w0 + win <= x.Length; w0 += win)
            {
                double s = 0;
                for (int i = w0; i < w0 + win; i++) s += x[i] * x[i];
                bool loud = Math.Sqrt(s / win) > 0.02;
                double t = w0 / Rate;
                if (loud && !on) { on = true; start = t; }
                else if (!loud && on) { on = false; segs.Add((start, t - start)); }
            }
            if (on) segs.Add((start, x.Length / Rate - start));
            return segs;
        }

        /// <summary>Fréquence moyenne par passages à zéro dans un segment (le tiers central, à éviter les fondus).</summary>
        static double Hz(float[] x, double start, double dur)
        {
            int a = (int)((start + dur / 3) * Rate), b = (int)((start + 2 * dur / 3) * Rate);
            int crossings = 0;
            for (int i = a + 1; i < b && i < x.Length; i++)
                if ((x[i - 1] < 0 && x[i] >= 0) || (x[i - 1] >= 0 && x[i] < 0)) crossings++;
            double span = (b - a) / Rate;
            return crossings / (2.0 * span);
        }

        static string BenchDir()
        {
            string dir = Environment.GetEnvironmentVariable("CHM_AUDIO_BENCH_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Path.GetTempPath(), "chmickair-audio-bench");
            Directory.CreateDirectory(dir);
            return dir;
        }

        [Test]
        public void Bench_Climb1MsBeepsAtTheLawPitchAndCadence()
        {
            float[] x = Render(t => 1f, 14.0, out _);
            string path = Path.Combine(BenchDir(), "vario_montee_1ms.wav");
            WriteWav(path, x);
            TestContext.WriteLine("Écrit : " + path);

            var starts = new List<(double start, double dur)>();
            foreach (var s in Segments(x)) if (s.start > 4.0) starts.Add(s);   // après le filtre (4 s)
            // Cadence : 1 m/s → un bip toutes les 0,86 s ; 10 s d'analyse → ~11-12 bips.
            Assert.That(starts.Count, Is.InRange(10, 13), "nombre de bips en 10 s à 1 m/s");
            double gap = (starts[starts.Count - 1].start - starts[0].start) / (starts.Count - 1);
            Assert.That(gap, Is.InRange(0.82, 0.90), "intervalle moyen entre bips (s)");
            // Hauteur : 820 Hz (700 + 120 × 1).
            double hz = Hz(x, starts[1].start, starts[1].dur);
            TestContext.WriteLine($"1 m/s : {starts.Count} bips en 10 s, intervalle {gap:0.00} s, hauteur {hz:0} Hz");
            Assert.That(hz, Is.InRange(790, 850), "hauteur du bip à 1 m/s");
        }

        [Test]
        public void Bench_Climb3MsBeepsFasterAndHigher()
        {
            float[] x = Render(t => 3f, 14.0, out _);
            string path = Path.Combine(BenchDir(), "vario_montee_3ms.wav");
            WriteWav(path, x);
            TestContext.WriteLine("Écrit : " + path);

            var segs = Segments(x);
            var starts = new List<(double start, double dur)>();
            foreach (var s in segs) if (s.start > 4.0) starts.Add(s);
            // 3 m/s → intervalle 0,58 s, bip de 0,14 s, hauteur 1060 Hz.
            Assert.That(starts.Count, Is.InRange(15, 19), "nombre de bips en 10 s à 3 m/s");
            double gap = (starts[starts.Count - 1].start - starts[0].start) / (starts.Count - 1);
            Assert.That(gap, Is.InRange(0.54, 0.62), "intervalle moyen entre bips (s)");
            Assert.That(starts[1].dur, Is.InRange(0.12, 0.19), "durée du bip à 3 m/s (loi 0,14 s ; mesure à 10 ms près, fondus compris)");
            double hz = Hz(x, starts[1].start, starts[1].dur);
            TestContext.WriteLine($"3 m/s : {starts.Count} bips en 10 s, intervalle {gap:0.00} s, bip {starts[1].dur:0.000} s, hauteur {hz:0} Hz");
            Assert.That(hz, Is.InRange(1030, 1090), "hauteur du bip à 3 m/s");
        }

        [Test]
        public void Bench_Sink3MsGivesAContinuousLowToneAndNoBeeps()
        {
            float[] x = Render(t => -3f, 14.0, out var vario);
            string path = Path.Combine(BenchDir(), "vario_chute_3ms.wav");
            WriteWav(path, x);
            TestContext.WriteLine("Écrit : " + path);

            var segs = Segments(x);
            // Un seul segment sonore, de la chute établie jusqu'à la fin : la tonalité ne s'arrête pas, aucun bip.
            Assert.AreEqual(1, segs.Count, "tonalité continue, pas de bip");
            Assert.That(segs[0].dur, Is.GreaterThan(12.5), "elle dure jusqu'à la fin");
            double hz = Hz(x, 4.0, 9.0);   // après l'établissement du filtre et du fondu
            TestContext.WriteLine($"−3 m/s : aucun bip ; tonalité continue {segs[0].dur:0.0} s, hauteur {hz:0} Hz");
            // −3 m/s : 360 + 20 × (−3 + 2,5) = 350 Hz.
            Assert.That(hz, Is.InRange(340, 360), "tonalité grave à −3 m/s");
            Assert.IsTrue(vario.Sinking);
        }
    }
}
