using ChMickair.Sim.Audio;

// « Veridis Futura » en lecture continue : 10 blocs de 16 mesures (≈ 31 s, ≈ 12 Mo stéréo chacun), deux en mémoire, voir BlockStreamer.
namespace ChMickair.Game.Audio
{
    public sealed class VeridisStreamer : BlockStreamer
    {
        public VeridisStreamer(bool threaded)
            : this(new VeridisMusic.Renderer(), threaded) { }

        VeridisStreamer(VeridisMusic.Renderer r, bool threaded)
            : base("Ambiance Veridis", VeridisMusic.Rate, VeridisMusic.TotalSamples, VeridisMusic.Blocks, VeridisMusic.MaxBlockFrames, r.RenderBlock, threaded) { }
    }
}
