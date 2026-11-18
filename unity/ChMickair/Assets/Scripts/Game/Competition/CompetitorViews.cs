using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;

// Voiles des IA (jalon 6) : à moins de 500 m du joueur, la voile est dessinée en entier (ParagliderView, la même que le
// joueur) ; au-delà, un repère simple (une plaque de la couleur de la voile, orientée selon le cap), pour tenir la
// cadence. Le passage d'une vue à l'autre suit le modèle de vol (Competitor.IsFull).
namespace ChMickair.Game.Competition
{
    public sealed class CompetitorViews
    {
        /// <summary>Hauteur du repère au-dessus du pilote (m) : la voile est au-dessus de lui.</summary>
        const float CanopyAboveM = 5f;

        readonly Dictionary<Competitor, ParagliderView> _full = new Dictionary<Competitor, ParagliderView>();
        readonly Dictionary<Competitor, KinematicWing> _kin = new Dictionary<Competitor, KinematicWing>();
        readonly Transform _root = new GameObject("Concurrents").transform;

        /// <summary>Couleur principale d'une voile du catalogue (premier coloris propre au modèle).</summary>
        public static Color ColorOf(string model)
        {
            var m = WingRange.Find(model);
            if (m == null || m.Unique.Length == 0) return Color.white;
            var c = m.Unique[0].Main;
            return new Color(c.X, c.Y, c.Z, 1f);
        }

        /// <summary>Dessin de la voile d'une IA : son coloris propre (motif compris), comme les voiles de la boutique.</summary>
        public static WingDesign DesignOf(string model)
        {
            var m = WingRange.Find(model);
            if (m == null || m.Unique.Length == 0) return WingDesign.Default;
            var c = m.Unique[0];
            var main = ColorOf(model);
            return new WingDesign
            {
                LeadingEdge = Color.Lerp(main, Color.white, 0.22f),
                Middle = main,
                TrailingEdge = Color.Lerp(main, Color.black, 0.55f),
                Tips = Color.Lerp(main, Color.black, 0.68f),
                Swoosh = new Color(0.96f, 0.96f, 0.94f),
                UndersideDarken = 0.12f,
                Pattern = (int)c.Pattern,
                Accent = new Color(c.Accent.X, c.Accent.Y, c.Accent.Z, 1f),
                Rep = c.Rep,
            };
        }

        /// <summary>Met à jour les vues : voile complète ou repère, selon le modèle de vol de chaque IA.</summary>
        public void Update(CompetitionRun run, RegionData region, Paraglider player)
        {
            foreach (var e in run.Entrants)
            {
                if (e.IsPlayer || e.Ai == null) continue;
                var ai = e.Ai;
                if (ai.IsFull && ai.Full != null)
                {
                    if (_kin.TryGetValue(ai, out var kw)) kw.Hide();
                    if (!_full.ContainsKey(ai))
                    {
                        var v = ParagliderView.Create(null, ai.Full, DesignOf(ai.Entry.WingModel));
                        v.GroundHeight = (x, z) => region.GroundAt(x, -z);   // repère Unity : z inversé
                        _full[ai] = v;
                    }
                }
                else
                {
                    // Modèle simplifié (polaire) : voile et pilote mis en scène d'après la trajectoire.
                    if (_full.TryGetValue(ai, out var v)) { if (v != null) Object.Destroy(v.gameObject); _full.Remove(ai); }
                    if (!_kin.TryGetValue(ai, out var k))
                    {
                        k = new KinematicWing(e.Name, ColorOf(ai.Entry.WingModel), _root);
                        _kin[ai] = k;
                    }
                    var pos = Conv.ToUnity(e.Position);
                    float agl = e.Position.Y - region.GroundAt(e.Position.X, e.Position.Z);
                    k.Update(pos, ai.HeadingDeg, ai.Polar.AirspeedMs, agl, ai.Landed, (float)run.RaceS);
                }
            }
        }

        /// <summary>Retire toutes les voiles et pilotes (fin de manche).</summary>
        public void Clear()
        {
            foreach (var v in _full.Values) if (v != null) Object.Destroy(v.gameObject);
            _full.Clear();
            foreach (var k in _kin.Values) k.Destroy();
            _kin.Clear();
        }
    }
}
