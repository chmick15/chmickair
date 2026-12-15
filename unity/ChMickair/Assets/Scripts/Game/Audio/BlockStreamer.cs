using System;
using System.Threading.Tasks;
using ChMickair.Sim.Audio;
using UnityEngine;

// Lecture continue d'une piste rendue par blocs (chantier 6 : « Dale » 84 mesures, « Volt » 16 mesures) : on ne garde que deux blocs
// en mémoire, celui qu'on lit et le suivant, rendu en tâche de fond (≈ 0,6 s de calcul pour ≈ 20 s de musique). Le fil audio ne fait que copier ; si le bloc suivant n'était pas prêt
// (ne devrait jamais arriver), il joue du silence et attend, sans jamais calculer. Boucle sans clic (rendu avec retour
// arrière dans le moteur de la piste). Sur le Web (pas de fil), le bloc suivant est rendu à l'instant du besoin.
namespace ChMickair.Game.Audio
{
    public class BlockStreamer
    {
        readonly Func<int, float[], int> _render;       // (bloc, tampon) → nombre d'images rendues
        readonly string _name;
        readonly int _rate, _totalSamples, _blocks;
        float[] _cur, _next;
        readonly bool _threaded;
        volatile bool _curReady, _nextReady;
        int _curBlock, _nextBlock, _curFrames, _nextFrames, _pos;
        readonly object _gate = new object();

        public BlockStreamer(string name, int rate, int totalSamples, int blocks, int maxBlockFrames,
            Func<int, float[], int> renderBlock, bool threaded)
        {
            _name = name; _rate = rate; _totalSamples = totalSamples; _blocks = blocks; _render = renderBlock;
            _cur = new float[maxBlockFrames * 2];
            _next = new float[maxBlockFrames * 2];
            _threaded = threaded;
            Prepare(0, true);
        }

        /// <summary>Clip en flux, 2 canaux, à lire en boucle.</summary>
        public AudioClip CreateClip()
            => AudioClip.Create(_name, _totalSamples, 2, _rate, true, OnRead, OnSetPosition);

        void Prepare(int block, bool intoCurrent)
        {
            void Work()
            {
                var buf = intoCurrent ? _cur : _next;
                int n = _render(block, buf);
                lock (_gate)
                {
                    if (intoCurrent) { _curBlock = block; _curFrames = n; _pos = 0; _curReady = true; }
                    else { _nextBlock = block; _nextFrames = n; _nextReady = true; }
                }
            }
            if (_threaded) Task.Run(Work); else Work();
        }

        // Fil audio : copie seulement.
        void OnRead(float[] data)
        {
            int written = 0;
            lock (_gate)
            {
                while (written < data.Length)
                {
                    if (!_curReady) break;
                    int availFloats = (_curFrames - _pos) * 2;
                    if (availFloats <= 0)
                    {
                        if (!_nextReady) break;                        // bloc suivant pas prêt : silence (jamais de calcul ici)
                        var t = _cur; _cur = _next; _next = t;
                        _curBlock = _nextBlock; _curFrames = _nextFrames; _pos = 0; _nextReady = false;
                        // Le rendu du suivant démarre hors verrou, dans une tâche (ou tout de suite sur le Web).
                        int following = (_curBlock + 1) % _blocks;
                        if (_threaded) Task.Run(() => RenderNext(following)); else RenderNext(following);
                        continue;
                    }
                    int n = System.Math.Min(availFloats, data.Length - written);
                    System.Array.Copy(_cur, _pos * 2, data, written, n);
                    _pos += n / 2;
                    written += n;
                }
            }
            for (int i = written; i < data.Length; i++) data[i] = 0f;
            // Premier tour : une fois le bloc 0 prêt, lancer le bloc 1.
            if (_curReady && !_nextReady && !_nextStarted) { _nextStarted = true; Prepare(1, false); }
        }

        bool _nextStarted;

        void RenderNext(int block)
        {
            int n = _render(block, _next);
            lock (_gate) { _nextBlock = block; _nextFrames = n; _nextReady = true; }
        }

        // Le clip boucle sur ses durée de la piste exactement comme le flux : la position demandée ne change rien (le départ est à 0).
        void OnSetPosition(int newPosition) { }
    }
}
