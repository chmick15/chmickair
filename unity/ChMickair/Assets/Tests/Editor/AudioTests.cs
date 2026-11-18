using System;
using ChMickair.Game;
using ChMickair.Game.Audio;
using ChMickair.Sim.Audio;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

// Tests du son : les échantillons produits par les générateurs (et lus dans les AudioClip de la
// banque) ont la bonne amplitude et la bonne fréquence ; le mixeur expose ses groupes et ses
// volumes ; la scène de jeu a un AudioListener actif. La loi du vario et du vent (bips, cadence,
// filtre, seuils) est testée hors Unity : sim-tests/VarioAudioTests.cs.
//   tools/unity_batch.sh --nographics -runTests -testPlatform EditMode -testResults <fichier.xml>
namespace ChMickair.Tests
{
    public sealed class AudioTests
    {
        // ---------- outils de mesure ----------

        static float Peak(float[] x)
        {
            float m = 0f;
            foreach (float v in x) m = Mathf.Max(m, Mathf.Abs(v));
            return m;
        }

        static float Rms(float[] x)
        {
            double s = 0;
            foreach (float v in x) s += v * v;
            return (float)Math.Sqrt(s / x.Length);
        }

        static float[] ClipData(AudioClip clip)
        {
            var buf = new float[clip.samples];
            Assert.IsTrue(clip.GetData(buf, 0), "lecture des échantillons de " + clip.name);
            return buf;
        }

        // ---------- générateurs ----------

        [Test]
        public void Vent_EstAudibleEtFiltreEnPasseBas()
        {
            float[] x = Synth.Loop(Synth.WindBed(4f, 1), 0.25f);
            Assert.That(Rms(x), Is.GreaterThan(0.05f), "souffle audible");
            float high = Rms(Synth.HighPass(x, 2000f));
            Assert.That(high, Is.LessThan(0.5f * Rms(x)), "le vent est surtout grave");
        }

        [Test]
        public void Pas_SontCourtsEtDuTimbreDeLaCouche()
        {
            int covers = Enum.GetValues(typeof(GroundCover)).Length;
            Assert.AreEqual(4, covers, "herbe, gravier, neige, roche");
            var highRatio = new float[covers];
            for (int c = 0; c < covers; c++)
            {
                float[] x = Synth.Footstep((GroundCover)c, 7 + c);
                Assert.That(x.Length / (float)Synth.Rate, Is.InRange(0.215f, 0.225f), "durée du pas " + (GroundCover)c);
                Assert.That(Peak(x), Is.InRange(0.2f, 0.8f), "crête du pas " + (GroundCover)c);
                highRatio[c] = Rms(Synth.HighPass(x, 2000f)) / Rms(x);
            }
            // Gravier et roche crissent ou claquent plus que la neige ; l'herbe est sourde.
            Assert.That(highRatio[(int)GroundCover.Gravel], Is.GreaterThan(highRatio[(int)GroundCover.Snow]), "gravier plus aigu que neige");
            Assert.That(highRatio[(int)GroundCover.Rock], Is.GreaterThan(highRatio[(int)GroundCover.Grass]), "roche plus aiguë que l'herbe");
        }

        [Test]
        public void ClaquementEtGonflage_SontAudibles()
        {
            Assert.That(Peak(Synth.Flap(3)), Is.InRange(0.5f, 0.75f), "crête du claquement");
            float[] inflate = Synth.Loop(Synth.Flapping(2f, 2), 0.1f);
            Assert.That(Rms(inflate), Is.GreaterThan(0.05f), "gonflage audible");
        }

        // ---------- banque (AudioClip) ----------

        [Test]
        public void BanqueDeSons_LesClipsContiennentLesSignaux()
        {
            SoundBank.Build();
            Assert.That(Peak(ClipData(SoundBank.Wind)), Is.GreaterThan(0.2f), "souffle du clip");
            foreach (UiSound s in Enum.GetValues(typeof(UiSound)))
            {
                AudioClip c = SoundBank.Ui(s);
                Assert.IsNotNull(c, s.ToString());
                Assert.That(Peak(ClipData(c)), Is.InRange(0.3f, 1f), "crête du son " + s);
            }
            Assert.AreEqual(Enum.GetValues(typeof(GroundCover)).Length, SoundBank.Steps.Length, "un jeu de pas par couche");
            Assert.That(SoundBank.Birds.Length, Is.GreaterThan(0));
            Assert.That(SoundBank.Bells.Length, Is.GreaterThan(0));
        }

        [Test]
        public void Vario_ReglagesBornesEtParDefaut()
        {
            Assert.AreEqual(-2.5f, VarioLaw.SinkAlarmDefault, 0.0001f);
            Assert.AreEqual(VarioLaw.SinkAlarmMin, VarioLaw.ClampSinkAlarm(-9f), 0.0001f);
            Assert.AreEqual(700f, VarioLaw.BaseHz, 0.0001f, "hauteur de base du bip");
        }

        // ---------- mixeur et scène ----------

        [Test]
        public void Mixeur_GroupesEtVolumesExposes()
        {
            var mixer = Resources.Load<AudioMixer>("Audio/ChMickairMixer");
            Assert.IsNotNull(mixer, "mixeur dans Resources/Audio");
            foreach (string g in new[] { "Vario", "Ambiance", "Effets", "Interface" })
                Assert.AreEqual(1, mixer.FindMatchingGroups(g).Length, "groupe " + g);
            // Paramètres exposés lisibles (SetFloat n'agit qu'en mode Play : vérifié dans le journal du jeu).
            foreach (string n in new[] { "VolVario", "VolAmbiance", "VolEffets", "VolInterface" })
                Assert.IsTrue(mixer.GetFloat(n, out _), "paramètre exposé " + n);
        }

        [Test]
        public void Scene_Vallee_AUnSeulAudioListenerActifSurLaCamera()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            Assert.IsNotNull(boot, "ValleyBootstrap dans la scène Vallee");
            boot.EnsureInit();
            Assert.IsNotNull(boot.Cam, "caméra de jeu");
            var listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
            Assert.AreEqual(1, listeners.Length, "un seul AudioListener");
            Assert.AreSame(boot.Cam.gameObject, listeners[0].gameObject, "le listener est sur la caméra du jeu");
            Assert.IsTrue(listeners[0].enabled, "listener actif");
        }

        [Test]
        public void Play_SansSceneDeJeu_NeFaitRien()
        {
            Assert.DoesNotThrow(() => GameAudio.Play(UiSound.Click));
        }
    }
}
