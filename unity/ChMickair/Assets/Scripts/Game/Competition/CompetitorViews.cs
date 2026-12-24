using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;

// Voiles des IA (jalon 6) : à moins de 500 m du joueur, la voile est dessinée en entier (ParagliderView, la même que le
// joueur) ; au-delà, un repère simple (une plaque de la couleur de la voile, orientée selon le cap), pour tenir la
// cadence. Le passage d'une vue à l'autre suit le modèle de vol (Competitor.IsFull).
namespace ChMickair.Game.Competition
{
    /// <summary>Temps CPU cumulé des épreuves (tics de Stopwatch), lu par le banc (JeuBench) : physique de la manche
    /// (pas à 120 Hz, IA comprises) et mise à jour des vues des IA (voiles, repères).</summary>
    public static class CompetitionTiming
    {
        public static long Sim, Views;
        /// <summary>Allocations managées (octets, hausse du tas géré) dans la manche et dans les vues, par mesure.</summary>
        public static long SimAlloc, ViewsAlloc;
        /// <summary>Allocations hors Frame : forêt (soumission au rendu) et voiles (LateUpdate de ParagliderView).</summary>
        public static long ForestAlloc, WingAlloc;
        public static void Reset() { Sim = 0; Views = 0; SimAlloc = 0; ViewsAlloc = 0; ForestAlloc = 0; WingAlloc = 0; }
    }

    public sealed class CompetitorViews
    {
        /// <summary>Hauteur du repère au-dessus du pilote (m) : la voile est au-dessus de lui.</summary>
        const float CanopyAboveM = 5f;

        readonly Dictionary<Competitor, ParagliderView> _full = new Dictionary<Competitor, ParagliderView>();
        readonly Dictionary<Competitor, KinematicWing> _kin = new Dictionary<Competitor, KinematicWing>();
        readonly Transform _root = new GameObject("Concurrents").transform;
        // Réserve (v26) : les voiles ne sont ni détruites ni reconstruites à chaque passage d'une vue à l'autre ni d'une manche
        // à la suivante ; elles sont masquées et reprises par modèle (la forme et le dessin ne dépendent que du modèle).
        readonly Dictionary<string, Stack<ParagliderView>> _spareFull = new Dictionary<string, Stack<ParagliderView>>();
        readonly Dictionary<string, Stack<KinematicWing>> _spareKin = new Dictionary<string, Stack<KinematicWing>>();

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

        /// <summary>Met à jour les vues : voile complète ou repère, selon le modèle de vol de chaque IA. Une vue masquée est
        /// reprise (réserve par modèle) plutôt que recréée (v26).</summary>
        public void Update(CompetitionRun run, RegionData region, Paraglider player)
        {
            int phase = 0;
            foreach (var e in run.Entrants)
            {
                if (e.IsPlayer || e.Ai == null) continue;
                var ai = e.Ai;
                string model = ai.Entry.WingModel;
                if (run.AheadOfSchedule(e))
                {
                    // Hike & fly : le classement dit « à pied » ou « en vol » selon l'horaire ; la voile, simulée en avance, ne se montre pas.
                    if (_kin.TryGetValue(ai, out var hk)) { hk.Hide(); _kin.Remove(ai); Spare(_spareKin, model, hk); }
                    if (_full.TryGetValue(ai, out var hf)) { _full.Remove(ai); if (hf != null) { hf.gameObject.SetActive(false); Spare(_spareFull, model, hf); } }
                    continue;
                }
                if (ai.IsFull && ai.Full != null)
                {
                    if (_kin.TryGetValue(ai, out var kw)) { kw.Hide(); _kin.Remove(ai); Spare(_spareKin, model, kw); }
                    if (!_full.ContainsKey(ai))
                    {
                        var v = Take(_spareFull, model);
                        if (v != null) v.Rebind(ai.Full);
                        else
                        {
                            v = ParagliderView.Create(null, ai.Full, DesignOf(model));
                            v.GroundHeight = (x, z) => region.GroundAt(x, -z);   // repère Unity : z inversé
                        }
                        v.gameObject.SetActive(true);
                        _full[ai] = v;
                    }
                    // LOD (v26) : la voile d'une IA se met à jour moins souvent que celle du joueur, d'autant plus qu'elle est loin.
                    // v28 : cadence selon la distance et l'écran (la voile hors champ n'est mise à jour que toutes les 8 images),
                    // décalée d'une IA à l'autre pour lisser le coût par image.
                    var fv = _full[ai];
                    fv.UpdateEvery = LodEvery(Conv.ToUnity(e.Position), player, fv.VisibleLastFrame);
                    fv.UpdatePhase = phase++;
                    // Un seul sous-pas de tissu par mise à jour (le tissu d'une IA est lu de loin ; le coût suit les sous-pas).
                    fv.Wing.Soft.SubstepCap = 1;
                }
                else
                {
                    // Modèle simplifié (polaire) : voile et pilote mis en scène d'après la trajectoire.
                    if (_full.TryGetValue(ai, out var v)) { _full.Remove(ai); if (v != null) { v.gameObject.SetActive(false); Spare(_spareFull, model, v); } }
                    if (!_kin.TryGetValue(ai, out var k))
                    {
                        k = Take(_spareKin, model) ?? new KinematicWing(e.Name, ColorOf(model), _root);
                        k.Reset();
                        k.Show();
                        _kin[ai] = k;
                    }
                    var pos = Conv.ToUnity(e.Position);
                    float agl = e.Position.Y - region.GroundAt(e.Position.X, e.Position.Z);
                    k.Update(pos, ai.HeadingDeg, ai.Polar.AirspeedMs, agl, ai.Landed, (float)run.RaceS);
                }
            }
        }

        /// <summary>Images entre deux mises à jour d'une voile d'IA : une image sur deux près du joueur, une sur quatre au-delà
        /// de 300 m (la voile du joueur reste à chaque image).</summary>
        /// <summary>v28 : à l'écran et près (< 300 m) : une image sur deux ; à l'écran et loin : une sur quatre ; hors champ : une
        /// sur huit (la voile n'est pas vue : seul le pilote reste juste à la reprise).</summary>
        /// <summary>Tournage des vidéos (PromoCaptures) : toutes les voiles à chaque image, sans allègement. Faux en jeu.</summary>
        public static bool FullRate;
        public static int LodEvery(Vector3 aiUnity, Paraglider player, bool visible)
        {
            if (FullRate) return 1;
            if (!visible) return 8;
            if (player == null) return 2;
            var p = player.PilotWorldPosition();
            float dx = aiUnity.x - Conv.ToUnity(p).x, dz = aiUnity.z - Conv.ToUnity(p).z;
            return dx * dx + dz * dz > LodFarM * LodFarM ? 4 : 2;
        }

        /// <summary>Distance (m) au-delà de laquelle une voile d'IA est mise à jour une image sur quatre.</summary>
        public const float LodFarM = 300f;

        /// <summary>Préchargement (v26, écran de chargement) : une voile et un pilote de réserve par modèle du plateau, construits
        /// avant le départ. Une IA reprend ensuite une voile de réserve (Rebind) au lieu d'en construire une sous les yeux.</summary>
        public void Prewarm(IList<AiEntry> roster, RegionData region, Heightfield hf, Atmosphere air)
        {
            // v27 : une réserve par IA, pas par modèle : deux IA sur la même voile en gardent chacune une (la j-ième occurrence
            // d'un modèle se voit donner la réserve j, si elle manque ; sinon la réserve existante sert).
            var seen = new Dictionary<string, int>();
            foreach (var a in roster)
            {
                string model = a.WingModel;
                int j = seen.TryGetValue(model, out int n) ? n : 0;
                seen[model] = j + 1;
                if (Spares(_spareFull, model) <= j)
                {
                    var sim = new Paraglider(WingRange.SpecOf(model, a.Size), hf, air) { IncidentsEnabled = false };
                    var v = ParagliderView.Create(null, sim, DesignOf(model));
                    v.GroundHeight = (x, z) => region.GroundAt(x, -z);
                    v.gameObject.SetActive(false);
                    Spare(_spareFull, model, v);
                }
                if (Spares(_spareKin, model) <= j)
                {
                    var k = new KinematicWing(a.Name, ColorOf(model), _root);
                    k.Hide();
                    Spare(_spareKin, model, k);
                }
            }
        }

        /// <summary>Nombre de réserves (masquées) d'un modèle.</summary>
        static int Spares<T>(Dictionary<string, Stack<T>> pool, string model) =>
            pool.TryGetValue(model, out var st) ? st.Count : 0;

        /// <summary>Retire toutes les voiles et pilotes de la scène (fin de manche) : elles restent en réserve, masquées.</summary>
        public void Clear()
        {
            foreach (var kv in _full)
                if (kv.Value != null) { kv.Value.gameObject.SetActive(false); Spare(_spareFull, kv.Key.Entry.WingModel, kv.Value); }
            _full.Clear();
            foreach (var kv in _kin)
            {
                kv.Value.Hide();
                Spare(_spareKin, kv.Key.Entry.WingModel, kv.Value);
            }
            _kin.Clear();
        }

        static void Spare<T>(Dictionary<string, Stack<T>> pool, string model, T item)
        {
            if (!pool.TryGetValue(model, out var st)) { st = new Stack<T>(); pool[model] = st; }
            st.Push(item);
        }

        static T Take<T>(Dictionary<string, Stack<T>> pool, string model) where T : class
        {
            if (!pool.TryGetValue(model, out var st)) return null;
            while (st.Count > 0)
            {
                var item = st.Pop();
                if (item == null || (item is UnityEngine.Object uo && uo == null)) continue;   // détruit entre-temps
                return item;
            }
            return null;
        }
    }
}
