using System;
using System.IO;
using ChMickair.Sim.Audio;
using NUnit.Framework;

namespace SimTests
{
    /// <summary>Bande-son de la vidéo de promotion : la piste « Volt » du jeu, écrite en WAV. Lancée à la demande seulement :
    /// PROMO_WAV=/chemin/volt.wav dotnet test sim-tests --filter Name=ExportVolt (voir tools/promo_video3.sh).</summary>
    public class PromoMusicExport
    {
        /// <summary>Mesures de la piste, dans l'ordre du montage : montée, basse, beat, drop, drop, sortie.</summary>
        static readonly (int From, int Count)[] Order = { (2, 14), (12, 4), (0, 2) };

        [Test, Explicit("écrit un fichier pour la vidéo de promotion")]
        public void ExportVolt()
        {
            string path = Environment.GetEnvironmentVariable("PROMO_WAV");
            Assert.That(path, Is.Not.Null.And.Not.Empty, "PROMO_WAV : fichier à écrire");
            var r = new VoltMusic.Renderer();
            using var w = new BinaryWriter(File.Create(path));
            // PROMO_ORDER=0:4,4:4,… : mesures de la piste dans l'ordre du montage (départ:nombre).
            var order = Order;
            string o1 = Environment.GetEnvironmentVariable("PROMO_ORDER");
            if (!string.IsNullOrEmpty(o1)) order = Array.ConvertAll(o1.Split(','), x => (int.Parse(x.Split(':')[0]), int.Parse(x.Split(':')[1])));
            int total = 0;
            foreach (var o in order) total += VoltMusic.BarStartSample(o.From + o.Count) - VoltMusic.BarStartSample(o.From);
            int bytes = total * 4;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(VoltMusic.Rate); w.Write(VoltMusic.Rate * 4); w.Write((short)4); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var (from, count) in order)
            {
                int n = VoltMusic.BarStartSample(from + count) - VoltMusic.BarStartSample(from);
                var buf = new float[n * 2];
                r.RenderBars(from, count, buf);
                for (int i = 0; i < n * 2; i++) w.Write((short)(Math.Clamp(buf[i] * 1.6f, -1f, 1f) * 32767f));
            }
        }
    }
}
