using ChMickair.Sim.Audio;

// « Volt » en lecture continue : 2 blocs de 8 mesures (≈ 6 Mo stéréo chacun), voir BlockStreamer.
namespace ChMickair.Game.Audio
{
    public sealed class VoltStreamer : BlockStreamer
    {
        public VoltStreamer(bool threaded)
            : this(new VoltMusic.Renderer(), threaded) { }

        VoltStreamer(VoltMusic.Renderer r, bool threaded)
            : base("Ambiance Volt", VoltMusic.Rate, VoltMusic.TotalSamples, VoltMusic.Blocks, VoltMusic.MaxBlockFrames, r.RenderBlock, threaded) { }
    }
}
