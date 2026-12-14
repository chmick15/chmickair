using ChMickair.Sim.Audio;

// « Dale Tiempo al Tiempo » en lecture continue : 7 blocs de 12 mesures (≈ 9 Mo stéréo chacun), voir BlockStreamer.
namespace ChMickair.Game.Audio
{
    public sealed class DaleStreamer : BlockStreamer
    {
        public DaleStreamer(bool threaded)
            : this(new DaleMusic.Renderer(), threaded) { }

        DaleStreamer(DaleMusic.Renderer r, bool threaded)
            : base("Ambiance Dale", DaleMusic.Rate, DaleMusic.TotalSamples, DaleMusic.Blocks, DaleMusic.MaxBlockFrames, r.RenderBlock, threaded) { }
    }
}
