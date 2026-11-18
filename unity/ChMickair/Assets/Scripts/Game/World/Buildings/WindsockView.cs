using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Manche à air : la manche s'oriente selon le vent local de la simulation (Weather.WindAt, à la hauteur de
// la manche), se gonfle avec la force du vent et bat légèrement. Sans vent, elle pend le long du mât.
//
// Explication
// -----------
// Le mât est un objet fixe ; la manche est un pivot enfant placé à son attache (5,9 m). Son sens (world) est
// celui du vent : son ouverture pointe sous le vent. Sa pente va de « pendante » (−80°, calme) à « étirée »
// (≈ 8°, vent de 6 m/s et plus). Sa section (y, z) va de 60 % à 100 % de sa taille. Le battement est une
// oscillation sinusoïdale, plus ample avec le vent. Le vent est lu quatre fois par seconde.
namespace ChMickair.Game.Buildings
{
    public sealed class WindsockView : MonoBehaviour
    {
        /// <summary>Pivot de la manche (enfant du mât, origine à l'attache).</summary>
        public Transform Sleeve;

        const float SleeveHeight = 5.5f;      // hauteur de lecture du vent (m au-dessus du sol)
        const float WindLimp = 0.5f, WindFull = 6f;   // m/s : pendante … étirée
        const float ReadInterval = 0.25f;

        static readonly List<WindsockView> All = new List<WindsockView>();

        float _k;          // force du vent lissée (0 calme … 1 vent fort)
        float _readTimer;
        Vector3 _dirWorld = Vector3.right;
        float _sleeveTime;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Met à jour toutes les manches (appelé à chaque image du jeu et des captures).</summary>
        public static void RefreshAll(Weather w, float dt)
        {
            if (w == null) return;
            for (int i = 0; i < All.Count; i++) All[i].Refresh(w, dt);
        }

        void Refresh(Weather w, float dt)
        {
            if (Sleeve == null) return;
            _readTimer -= dt;
            if (_readTimer <= 0f)
            {
                _readTimer = ReadInterval;
                var s = Conv.ToSim(transform.position);
                SN.Vector3 wind = w.WindAt(new SN.Vector3(s.X, s.Y + SleeveHeight, s.Z));
                float speed = new Vector2(wind.X, wind.Z).magnitude;
                _k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WindLimp, WindFull, speed));
                // Sous le vent : l'ouverture suit le vent qui souffle (sim → Unity : z inversé).
                var dir = new Vector3(wind.X, 0f, -wind.Z);
                if (dir.sqrMagnitude > 1e-6f) _dirWorld = dir.normalized;
            }
            _sleeveTime += dt;
            float t = _sleeveTime;
            float pitch = Mathf.Lerp(-80f, 8f, _k) + Mathf.Sin(t * 2.3f) * (1.5f + 3f * _k);
            float sway = Mathf.Sin(t * 1.7f) * (2f + 5f * _k);
            var yaw = Quaternion.FromToRotation(Vector3.right, _dirWorld);
            Sleeve.rotation = Quaternion.Euler(0f, sway, 0f) * yaw * Quaternion.Euler(0f, 0f, pitch);
            float s2 = Mathf.Lerp(0.6f, 1f, _k) * (1f + 0.03f * _k * Mathf.Sin(t * 5.1f));
            Sleeve.localScale = new Vector3(1f, s2, s2);
        }
    }
}
