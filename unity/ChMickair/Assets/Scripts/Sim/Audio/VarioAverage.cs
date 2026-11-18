using System;

// Vario de poignet (v19) : chiffre moyenné sur 20 s (intégrateur). Le vario de base (sans achat) affiche la vitesse
// verticale presque brute (VarioLaw.FilterTauS, 0,4 s) ; le vario de poignet acheté montre la moyenne des 20 dernières
// secondes, donc un chiffre qui ne saute pas au passage d'un bulle. Pur (aucun objet Unity) ; testé dans sim-tests.
//
// Implémentation : fenêtre glissante de 20 s découpée en tranches de 0,5 s ; chaque tranche garde l'intégrale de la vitesse
// verticale et sa durée. La moyenne est la somme des intégrales sur la somme des durées (pondérée par le temps).
namespace ChMickair.Sim.Audio
{
    public sealed class VarioAverage
    {
        /// <summary>Durée de la moyenne (s).</summary>
        public const float WindowS = 20f;
        /// <summary>Durée d'une tranche (s) : 40 tranches pleines couvrent les 20 s.</summary>
        public const float SliceS = 0.5f;
        // 41 tranches : 40 pleines (les 20 s) plus la tranche en cours, qui se remplit ; la plus ancienne sort à chaque tour.
        const int Slices = 41;

        readonly float[] _integral = new float[Slices];
        readonly float[] _time = new float[Slices];
        int _cur;
        float _sliceFill;

        /// <summary>Moyenne courante de la vitesse verticale sur la fenêtre (m/s). 0 avant la première mesure.</summary>
        public float Value
        {
            get
            {
                float sum = 0f, t = 0f;
                for (int i = 0; i < Slices; i++) { sum += _integral[i]; t += _time[i]; }
                return t > 0f ? sum / t : 0f;
            }
        }

        /// <summary>Ajoute une mesure vz (m/s) tenue pendant dt (s).</summary>
        public void Add(float vz, float dt)
        {
            if (!(dt > 0f)) return;
            if (float.IsNaN(vz) || float.IsInfinity(vz)) vz = 0f;
            // Une mesure peut couvrir plusieurs tranches : on remplit la tranche courante, puis on passe à la suivante.
            while (dt > 0f)
            {
                float room = SliceS - _sliceFill;
                float take = Math.Min(room, dt);
                _integral[_cur] += vz * take;
                _time[_cur] += take;
                _sliceFill += take;
                dt -= take;
                if (_sliceFill >= SliceS - 1e-6f)
                {
                    _cur = (_cur + 1) % Slices;
                    _integral[_cur] = 0f;
                    _time[_cur] = 0f;
                    _sliceFill = 0f;
                }
            }
        }

        /// <summary>Remet la moyenne à zéro (après un saut de scène, un test ou une pause longue).</summary>
        public void Reset()
        {
            Array.Clear(_integral, 0, Slices);
            Array.Clear(_time, 0, Slices);
            _cur = 0;
            _sliceFill = 0f;
        }
    }
}
