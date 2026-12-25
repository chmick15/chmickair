using System;
using UnityEngine;

// Banque de sons : transforme les échantillons de Synth en AudioClip, une seule fois (Build).
// Tous les sons sont générés au chargement : aucun fichier audio n'est livré.
// Bip de vario et tonalité de chute : pas en clip, mais oscillateur temps réel (ProceduralTone).
namespace ChMickair.Game.Audio
{
    public static class SoundBank
    {
        public static bool Built { get; private set; }

        public static AudioClip Wind { get; private set; }
        public static AudioClip Inflate { get; private set; }
        /// <summary>Froissement de tissu du pliage et de l'étalage (v23) : boucle douce, suit l'action.</summary>
        public static AudioClip Rustle { get; private set; }
        public static AudioClip LineHum { get; private set; }
        public static AudioClip[] Creaks { get; private set; }
        public static AudioClip[] Flaps { get; private set; }
        public static AudioClip[] Breaths { get; private set; }
        public static AudioClip[][] Steps { get; private set; }   // [GroundCover][variante]
        public static AudioClip[] Birds { get; private set; }
        public static AudioClip[] Bells { get; private set; }
        static AudioClip[] _ui;

        public static AudioClip Ui(UiSound s) => _ui[(int)s];

        public static void Build()
        {
            if (Built) return;
            Built = true;
            Wind = Make("Souffle", Synth.Loop(Synth.WindBed(4f, 1), 0.25f));
            Inflate = Make("GonflageVoile", Synth.Loop(Synth.Flapping(2f, 2), 0.1f));
            Rustle = Make("Froissement", Synth.Rustle(2f, 31));

            LineHum = Make("SifflementSuspentes", Synth.Loop(Synth.LineHum(5f, 41), 0.5f));
            Creaks = new[] { Make("Grincement1", Synth.Creak(640f, 0.24f, 51)), Make("Grincement2", Synth.Creak(520f, 0.30f, 52)), Make("Grincement3", Synth.Creak(760f, 0.20f, 53)) };
            Flaps = new[] { Make("Claquement1", Synth.Flap(11)), Make("Claquement2", Synth.Flap(12)), Make("Claquement3", Synth.Flap(13)) };
            Breaths = new[] { Make("Souffle1", Synth.Breath(1.4f, 21)), Make("Souffle2", Synth.Breath(1.4f, 22)) };

            int covers = Enum.GetValues(typeof(GroundCover)).Length;
            Steps = new AudioClip[covers][];
            for (int c = 0; c < covers; c++)
            {
                var cover = (GroundCover)c;
                Steps[c] = new AudioClip[3];
                for (int v = 0; v < 3; v++)
                    Steps[c][v] = Make("Pas" + cover + (v + 1), Synth.Footstep(cover, 100 * (c + 1) + v));
            }

            Birds = new[]
            {
                Make("Oiseau1", Synth.Phrase((3400f, 4600f, 0.07f, 0.03f), (3800f, 5000f, 0.06f, 0f))),
                Make("Oiseau2", Synth.Phrase((2600f, 3200f, 0.10f, 0.04f), (2900f, 3500f, 0.08f, 0.05f), (3300f, 2600f, 0.09f, 0f))),
                Make("Oiseau3", Synth.Phrase((4200f, 4800f, 0.05f, 0.05f), (4200f, 4800f, 0.05f, 0.05f), (4200f, 4800f, 0.05f, 0f))),
                Make("Oiseau4", Synth.Phrase((3000f, 2400f, 0.12f, 0f))),
            };
            Bells = new[] { Make("Clochette1", Synth.Bell(1250f, 1.2f)), Make("Clochette2", Synth.Bell(1480f, 1.0f)) };

            _ui = new AudioClip[Enum.GetValues(typeof(UiSound)).Length];
            _ui[(int)UiSound.Click] = Make("UiClic", Synth.Notes(0.5f, (1800f, 0.025f)));
            _ui[(int)UiSound.Purchase] = Make("UiAchat", Synth.Notes(0.9f, (1320f, 0.07f), (1760f, 0.09f), (2640f, 0.18f)));
            _ui[(int)UiSound.Coin] = Make("UiPiece", Synth.Notes(0.7f, (1975f, 0.05f), (2637f, 0.12f)));
            _ui[(int)UiSound.Pickup] = Make("UiObjet", Synth.Notes(0.6f, (660f, 0.06f), (880f, 0.06f), (1320f, 0.1f)));
            _ui[(int)UiSound.Deny] = Make("UiRefus", Synth.Notes(0.7f, (220f, 0.12f), (196f, 0.18f)));
            _ui[(int)UiSound.FocusTick] = Make("UiTick", ChMickair.Sim.Audio.FocusTick.Render(Synth.Rate));   // bloc 5 : oscillateur Tone, 14 ms
            _ui[(int)UiSound.Special] = Make("UiPieceSpeciale", Synth.Notes(0.8f, (1319f, 0.06f), (1760f, 0.06f), (2349f, 0.06f), (3136f, 0.2f)));
        }

        static AudioClip Make(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, Synth.Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
